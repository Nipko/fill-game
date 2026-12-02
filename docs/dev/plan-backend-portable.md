# Backend portable: menos alarmas, API en dominio propio y la Mac mini

Propuesta del 2026-12-02 a petición del dueño: «recortar las alarmas de Tintalú y volver el API independiente para que la app no dependa directamente de un proveedor, para dejar todo montado en la Mac mini mientras toma auge y luego migrar; si mañana hay demanda, que sea muy fácil desplegar y que el cambio y la disponibilidad sean casi invisibles».

**Estado: propuesta.** Nada de esto está implementado ni desplegado. Lo que haga falta lo aprueba el dueño (sección 7) y entra como añadido de D-035 en `docs/dev/decisiones.md`. Marcas: [P] propuesta, [E] estimación, [NV] sin verificar.

Fuentes: `infra/` (CDK, `functions/`, `contracts/v1`), `infra/README.md`, `infra/LEAGUE.md`, `docs/dev/plan-backend-aws.md`, `Assets/_Project/Scripts/Backend/`, 08 §9 y §10.

---

## 0. Resumen

1. **Primera fase y prioridad del dueño: `api.tintalu.com` en el próximo build** (el AAB de la cuenta de AdMob de Parallext, D-073). El cambio de proveedor solo es invisible si la app habla con un nombre nuestro. Hoy el release lleva fija la URL `https://vsublt4swh.execute-api.sa-east-1.amazonaws.com` (`BackendEndpoints.Prod`) y cada instalación que existe llamará a ese host de AWS para siempre. El CDK ya sabe crear el dominio (`-c domainExtras=api`). Detalle paso a paso en la sección 3.2.
2. **Las alarmas se pueden bajar de 29 a 4 por entorno** sin perder nada que importe: casi todas repiten lo que ya mide el 5xx de la API. Coste: de unos 4 USD al mes por cuenta a 0 (dentro de la franquicia de 10 métricas), y un correo por incidente en lugar de varios.
3. **El código está casi listo para salir de Lambda.** Cada función es `createHandler(getDeps)` con dependencias inyectadas. Lo que ata a AWS es concreto: el autorizador JWT de API Gateway, los límites por ruta, Secrets Manager, el Scheduler y, sobre todo, **unas 44 llamadas directas a DynamoDB** (10 transacciones, el GSI `by_uid`, TTL). Ese último punto es casi todo el trabajo.
4. **Propuesta:** un servidor Node que envuelve los mismos manejadores, el almacenamiento detrás de repositorios (DynamoDB en AWS, Postgres en la Mac mini) y Cloudflare Tunnel delante de la Mac mini. Volver a una nube es levantar el mismo contenedor y restaurar la copia de Postgres. **El contrato `infra/contracts/v1` no cambia.**
5. **La verdad sobre el ahorro:** con el tráfico de hoy AWS cuesta poco [E: unos 10-15 USD al mes con las dos cuentas, casi todo alarmas y secretos]. El recorte de alarmas ya quita la mitad. La Mac mini compensa por **independencia** y por el coste **a escala** (la Liga sola se estima en ~137 USD al mes con 100.000 jugadores en AWS, `infra/LEAGUE.md`), no por lo que se gasta hoy.

---

## 1. Inventario de la dependencia de AWS

### 1.1 Stacks (por entorno; dev y prod en cuentas separadas)

| Stack | Región | Qué hay | Qué es de AWS de verdad |
|---|---|---|---|
| `Af<Env>Global` | us-east-1 | Presupuesto (10 USD dev, 50 prod; avisos al 50, 80 y 100 %) y certificados de ACM de CloudFront | Budgets, ACM |
| `Af<Env>Data` | sa-east-1 | 10 tablas de DynamoDB on-demand con PITR: `purchases`, `rewards`, `integrity`, `account_codes`, `rate_limits`, `jobs`, `league_players`, `league_board`, `league_histogram`, `league_names` | El modelo de datos (claves, GSI `by_uid`, TTL, transacciones con `ConditionCheck`) |
| `Af<Env>Api` | sa-east-1 | HTTP API con autorizador JWT de Firebase, rutas `/v1/...` desde `contracts/v1/index.json`, 8 Lambdas Node 24 arm64, límites (50 rps y ráfaga de 100; borrado 2 y 5), 2 secretos, job diario 03:00 UTC con Scheduler y DLQ, logs de acceso | API Gateway, Lambda, Secrets Manager, EventBridge Scheduler, SQS |
| `Af<Env>Web` | sa-east-1 | `tintalu.com`: S3 privado + CloudFront con OAC, cabeceras, `config.json`; reenvía `/v1/account/delete-*` a la API por el host `execute-api` (`web-stack.ts`, `HttpOrigin`) | S3, CloudFront |
| `Af<Env>Cdn` | sa-east-1 | Bucket de contenido tras CloudFront (`d2dkpz8mz2w7s9.cloudfront.net` en prod) | S3, CloudFront. **El cliente hoy no lo usa:** ningún código de `Assets/_Project/Scripts` lee la CDN; los packs van en el AAB |
| `Af<Env>Ops` | sa-east-1 | 29 alarmas y un tema SNS al correo (sección 2) | CloudWatch, SNS |

### 1.2 Funciones (`infra/functions/`)

| Función | Rutas | Dependencias externas |
|---|---|---|
| `verify-purchase` | `POST /v1/purchases/verify` | DynamoDB (`purchases`, `integrity`, `rate_limits`), Play Developer API (secreto de Play), App Check (JWKS públicas), Apple Root CA sin red |
| `restore-ledger` | `POST /v1/ledger/restore` | DynamoDB (`purchases` por `by_uid`, `rewards`) |
| `rewarded-ssv` | `GET`/`POST /v1/ssv` | DynamoDB (`rewards`, `rate_limits`), claves de AdMob en gstatic. Firma sobre la consulta **cruda** (`rawQueryString`) |
| `delete-account` | `/v1/account/code`, `/delete`, `/delete-request`, `/delete-confirm` | DynamoDB (casi todas las tablas), Identity Toolkit (secreto de Firebase Admin) |
| `voided-purchases-job` | Scheduler 03:00 UTC | DynamoDB (`jobs`, `purchases`), Play Developer API |
| `league-wins`, `league-board`, `league-avatar` | `/v1/league...` | DynamoDB (las 4 tablas de la Liga, `integrity`, `rate_limits`), App Check |

Lo que ya es portable:
- **Inyección de dependencias:** `createHandler(getDeps)` en cada manejador y `functions/shared/runtime.ts` monta las piezas reales. Los tests pasan falsos.
- **Sin SDK de AWS fuera de dos sitios:** `shared/ddb.ts` (cliente de DynamoDB) y `shared/secrets.ts` (`SecretSource`, ya una interfaz).
- **`jose` ya está:** verifica App Check y puede verificar el ID token de Firebase igual que el autorizador de API Gateway.
- **Errores propios:** `withErrors` convierte todo en respuestas del contrato. La forma del evento es el payload 2.0 de API Gateway (`HttpEvent`), fácil de construir desde `node:http`.
- **Métricas EMF:** son líneas de log JSON. Fuera de AWS se quedan como logs.

Lo que ata a AWS, de más a menos trabajo:
1. **DynamoDB dentro de los manejadores:** 10 `TransactWriteCommand`, 10 `Get`, 6 `Put`, 5 `Update`, 6 `Delete`, 5 `Query`, 1 `BatchGet`, más los nombres de error `ConditionalCheckFailedException` y `TransactionCanceledException`. La lógica de negocio y la de almacenamiento están mezcladas.
2. **El autorizador JWT** (API Gateway rellena `requestContext.authorizer.jwt.claims`; un 401 suyo devuelve `{"message":"Unauthorized"}`, no el formato de `error.schema.json`).
3. **Límites por ruta** (los fija API Gateway, no el código).
4. **Secrets Manager**, **Scheduler + DLQ** y **variables de entorno** del CDK.

### 1.3 Cómo encuentra el cliente la API

- `Assets/_Project/Scripts/Backend/Unity/BackendSetup.cs`, `BackendEndpoints`: **constantes compiladas**. `Dev` = `https://4tbucfarv9.execute-api.sa-east-1.amazonaws.com`, `Prod` = `https://vsublt4swh.execute-api.sa-east-1.amazonaws.com`. El editor y el ensayo de release no usan ninguna.
- **No viene de Remote Config, a propósito** (plan del backend §7, B7, y 08 §2.2: «la URL base va compilada por entorno, nunca en RC»): una URL en RC permitiría a quien controle RC desviar tokens de compra. Remote Config solo tiene el interruptor `biz_backend_enabled` (default `true`) y `biz_min_app_version`.
- **SSV de AdMob:** la URL de devolución de llamada se configura en la consola de AdMob, no en la app. Cambiarla es inmediato para todas las versiones.
- **Borrado por web:** `tintalu.com` llama a `/v1/account/delete-*` en su mismo origen y CloudFront lo reenvía al host `execute-api` (`web-stack.ts`).
- **Tolerancia del cliente a una caída** (importa para la disponibilidad, sección 3.6): la cola de verificación aguanta 48 h (`sec_purchase_deferred_ack_h`; Play reembolsa lo no reconocido a los 3 días); una recompensa sin confirmar por el SSV se **revoca** a las 24 h (`sec_ssv_grace_h`, 08 §10.2); la Liga falla en silencio.

---

## 2. Alarmas, presupuestos y avisos

### 2.1 Lo que hay hoy (`infra/lib/ops-stack.ts`, `global-stack.ts`, `config.ts`)

Todas avisan por un tema SNS al `alertEmail` (prod: `support@tintalu.com`). Umbral «≥» y `treatMissingData: NOT_BREACHING`.

| Alarma | Cuántas | Umbral | Métricas facturadas | Ruido y valor |
|---|---:|---|---:|---|
| `<Función>Errors` (Lambda) | 8 | ≥ 1 en 5 min | 8 | **Casi nunca salta y repite al 5xx:** `withErrors` convierte todo error en una respuesta 4xx/5xx, así que `Errors` de Lambda solo cuenta caídas, tiempos agotados y fallos de arranque. Esas también salen como 5xx de la API. El job no pasa por la API, pero tiene la alarma de la DLQ |
| `<Función>Throttles` (Lambda) | 8 | ≥ 1 en 5 min | 8 | Repite al 5xx (un throttle de Lambda llega al cliente como 5xx de API Gateway). Útil solo si la cuenta tuviera una concurrencia muy baja |
| `Api5xx` | 1 | ≥ 5 en 5 min | 1 | **La que importa.** Con poco tráfico, 5 errores pueden ser un usuario reintentando contra un Play lento (502 `upstream_error`): ruido posible |
| `VoidedJobFailed` (DLQ) | 1 | ≥ 1 mensaje | 1 | Útil: el job falló tras los reintentos. Silenciosa |
| `<Tabla>Throttles` (DynamoDB, expresión lectura + escritura) | 10 | ≥ 1 en 5 min | 20 | En on-demand casi no pasa; si pasa, sale como 5xx. Es la parte más cara: cada expresión factura 2 métricas |
| `IntegrityQuota` | 1 | ≥ 7.000 al día (70 % de 10.000) | 1 | Útil y silenciosa |
| **Total por entorno** | **29** | | **39** | |

Presupuesto: `Af<Env>Global`, un `CfnBudget` mensual con avisos al 50, 80 y 100 % del gasto real. Gratis [NV: AWS Budgets no cobra los presupuestos sin acciones].

Coste [E]: 39 métricas × 0,135 USD (sa-east-1, `infra/LEAGUE.md`), menos la franquicia de 10 por cuenta ≈ **3,9 USD al mes por cuenta, ~8 USD al mes con dev y prod**. Más los secretos: 2 × 0,40 USD por cuenta ≈ 1,6 USD al mes. Ruido: un fallo real (por ejemplo, Play caído) puede disparar a la vez `Api5xx`, varias `Errors` y `Throttles`: varios correos por un solo incidente.

### 2.2 Propuesta [P]

**Prod: 4 alarmas, 4 métricas (dentro de la franquicia: 0 USD).**

| Se queda | Cambio |
|---|---|
| `Api5xx` | Sube a ≥ 10 en 2 de 3 periodos de 5 min (`datapointsToAlarm`), para que un usuario reintentando no despierte a nadie. Cubre errores, throttles y DynamoDB de todas las rutas |
| `VoidedJobFailed` | Igual |
| `IntegrityQuota` | Igual |
| `LambdaErrors` (nueva, **una sola**) | La métrica `Errors` de AWS/Lambda sin dimensiones (todas las funciones de la cuenta), ≥ 3 en 15 min. Sustituye a las 8 por función y vigila caídas del job y de arranque |

Se quitan: las 8 `Throttles` de Lambda, las 8 `Errors` por función y las 10 de throttles de DynamoDB (25 alarmas, 35 métricas).

**Dev:** sin stack Ops (o sin `alertEmail`). Nadie tiene que enterarse de un 5xx de dev por correo.

**Presupuesto:** se queda. Avisos al 80 y al 100 % del real y uno **previsto** (`FORECASTED`) al 100 %, en lugar de 50/80/100: avisa antes y con un correo menos.

**Avisos:** un solo tema SNS por cuenta, como ahora; las alarmas no llevan datos personales.

Implementación: un cambio pequeño en `ops-stack.ts` y `global-stack.ts` con sus tests de stacks, y un `cdk diff` y `deploy` de `AfProdOps` y `AfProdGlobal` que hace el dueño. Medio día [E]. Es independiente de todo lo demás y se puede hacer ya.

**En la Mac mini** (fase 3) CloudWatch desaparece. Lo sustituyen: el chequeo de salud de Cloudflare o un servicio externo de latidos (aviso si `/healthz` deja de responder), una alarma del job por latido (si no hay ejecución correcta en 26 h) y el presupuesto de AWS, que sigue mientras quede algo allí.

---

## 3. Diseño para la portabilidad

### 3.1 La idea

```
              api.tintalu.com  (DNS en Cloudflare, nuestro)
                     │
      ┌──────────────┴───────────────┐
      ▼ hoy / respaldo                ▼ fase 3
 API Gateway + Lambda            Cloudflare Tunnel (sin puertos abiertos)
 (mismos manejadores)                 │
      │                          Mac mini: Docker Compose
 DynamoDB                         ├─ api   (servidor Node con los mismos manejadores)
                                  ├─ jobs  (voided-purchases-job a las 03:00 UTC)
                                  ├─ postgres
                                  └─ backup (WAL y volcados cifrados fuera de casa)
```

Tres reglas:
1. **La app solo conoce `api.tintalu.com`.** Lo que hay detrás se cambia en el DNS.
2. **Un solo código de negocio.** Los manejadores no saben si corren en Lambda o en un servidor ni si guardan en DynamoDB o en Postgres.
3. **El contrato v1 no se toca.** Los tests de contrato (`infra/test`) se ejecutan contra las dos variantes.

### 3.2 Fase 0: `api.tintalu.com` en el próximo build (prioridad del dueño)

**Prioridad del dueño:** entra en el AAB nuevo de la cuenta de AdMob de Parallext (D-073), que está por salir, aunque la Mac mini tarde. Así cualquier mudanza futura será un cambio de DNS y no una versión nueva de la app. Coincide con la recomendación de la comparación de nubes (PR #4). Esta fase **no depende de nada de las fases 1-5** y no mueve el backend: `api.tintalu.com` apunta a la misma API de AWS de hoy.

#### 3.2.1 Dónde lee hoy el cliente la URL

| Quién | De dónde | Valor de hoy |
|---|---|---|
| App Android (release) | **Constante compilada:** `BackendEndpoints.Prod` en `Assets/_Project/Scripts/Backend/Unity/BackendSetup.cs` | `https://vsublt4swh.execute-api.sa-east-1.amazonaws.com` |
| App Android (build de desarrollo) | Constante `BackendEndpoints.Dev` | `https://4tbucfarv9.execute-api.sa-east-1.amazonaws.com` (sin cambio en esta fase: dev no tiene dominio) |
| App (editor y ensayo `-afRehearsal`) | Ninguna: falso o sin backend | — |
| Remote Config | **No lleva la URL**, a propósito (B7; 08 §2.2): quien controle Remote Config podría desviar los tokens de compra. Solo `biz_backend_enabled` (corte) y `biz_min_app_version` | — |
| Web `tintalu.com` (borrado de cuenta) | `/config.json` = `{"deleteEnabled":true,"apiBase":""}`: base vacía, mismo origen. CloudFront reenvía `/v1/account/delete-*` al host `execute-api` (`HttpOrigin` en `infra/lib/web-stack.ts`) | El host `vsublt4swh.execute-api…` por detrás |
| SSV de AdMob | La consola de AdMob, en cada bloque recompensado | `https://vsublt4swh.execute-api.sa-east-1.amazonaws.com/v1/ssv` |

#### 3.2.2 Qué hace falta en `infra/` (sin cambiar código)

El CDK ya lo soporta: con DNS externo y `-c domainExtras=api`, `AfProdApi` crea (`lib/api-stack.ts`):
- un **certificado de ACM regional en sa-east-1** para `api.tintalu.com`, validado por DNS sin zona (el CDK no crea registros);
- un **dominio propio de API Gateway** (`DomainName`, TLS 1.2) con el `ApiMapping` al stage de hoy;
- las salidas `ApiCertificateArn`, `ApiCertificateValidation` y **`ApiDnsRecord`** (`api.tintalu.com CNAME d-xxxx.execute-api.sa-east-1.amazonaws.com`).

El endpoint `execute-api` **sigue activo** (el stack no lo desactiva): las versiones publicadas y la web siguen funcionando sin tocar nada.

Pasos del dueño (desde `infra/`, con `npm ci` hecho y los **mismos contextos reales del despliegue de prod**: `domain`, `firebaseProjectId=tintalu`, `firebaseAppIds`, `packageName=com.parallext.tintalu`, `alertEmail` y `account`; quitar uno cambia prod):

1. **Revisar:**
   ```
   npx cdk diff --all -c env=prod -c account=<prod> -c domain=tintalu.com -c domainExtras=api -c firebaseProjectId=tintalu -c firebaseAppIds=<id> -c packageName=com.parallext.tintalu -c alertEmail=<correo> --profile af-prod
   ```
   Lo esperado: **solo cambia `AfProdApi`**, con 3 recursos nuevos (`ApiCertificate`, `ApiDomain`, `ApiMapping`) y las salidas. Si aparece cualquier otro cambio (en `AfProdWeb`, en los alias de CloudFront o en las Lambdas), parar: falta o sobra un contexto.
2. **Desplegar** solo ese stack: `npx cdk deploy AfProdApi` con los mismos contextos. Se queda **esperando** con el certificado «Pendiente de validación»: no cancelarlo.
3. **CNAME de validación, mientras espera:** en la consola de ACM, **región sa-east-1** (no us-east-1, que es la de la web), o con `aws acm describe-certificate --region sa-east-1 …`. En Cloudflare › `tintalu.com` › DNS: el `_xxxx.api.tintalu.com` CNAME → `_yyyy.acm-validations.aws.`, **Solo DNS**. Si la zona tiene registros CAA, deben incluir `amazon.com`. No borrarlo nunca: ACM lo usa para renovar.
4. **El nombre:** con la salida `ApiDnsRecord`, en Cloudflare: `api` CNAME → `d-xxxx.execute-api.sa-east-1.amazonaws.com`, **Solo DNS (nube gris)**. Con proxy, Cloudflare haría su propio TLS delante de API Gateway y, en la fase 0, no hace falta. Además, para el SSV, la consulta tiene que llegar sin cambios.

#### 3.2.3 Qué cambia en el cliente

- `BackendEndpoints.Prod` = `"https://api.tintalu.com"` y su comentario; `BackendSetupTests` (EditMode) con el valor nuevo. `Dev` no cambia.
- No cambia nada más: ni el contrato, ni los tokens, ni Remote Config, ni los permisos. HSTS con `includeSubDomains` de la web no molesta: `api.` sirve HTTPS válido.
- **Orden obligatorio:** el cambio de la constante se fusiona **solo después** de que `api.tintalu.com` responda (sección 3.2.5, puntos 1-3). Un AAB con la constante y sin DNS deja sin backend a todos sus jugadores: las compras se quedan en la cola hasta 48 h y las recompensas sin confirmar.

#### 3.2.4 SSV de AdMob y borrado por web

- **SSV:** en la consola de AdMob, en cada bloque recompensado de la lista blanca (el de Parallext, LLC `ca-app-pub-6913347222770739/1317339022` y, mientras dure la transición, `ca-app-pub-2916158449453694/1182085615` de la cuenta anterior; D-073), la URL de devolución de llamada pasa a `https://api.tintalu.com/v1/ssv`. La URL **no está en la app**: el cambio vale enseguida para todas las versiones, viejas y nuevas. Se puede hacer en cuanto pase la comprobación 3.2.5, antes o después de publicar el AAB. La lista blanca `admobRewardedAdUnits` no cambia.
- **Borrado por web:** **en la fase 0 no cambia nada.** `config.json` sigue con `apiBase: ""` (mismo origen) y CloudFront sigue reenviando a `execute-api`, que sigue activo. Cuando haga falta mudar el backend (fase 4), basta con cambiar el `HttpOrigin` de `web-stack.ts` a `api.tintalu.com`, también sin tocar `config.json` ni el script de la página. No conviene poner `apiBase: "https://api.tintalu.com"`: la página haría llamadas a otro origen y la API tendría que abrir CORS y la CSP de la web `connect-src`, que hoy solo permiten el mismo origen.

#### 3.2.5 Cómo comprobarlo antes de publicar el AAB

1. **DNS y TLS:**
   ```
   nslookup api.tintalu.com                       # d-xxxx.execute-api.sa-east-1.amazonaws.com, sin IPs de Cloudflare
   curl -svo NUL https://api.tintalu.com/v1/ssv   # certificado de api.tintalu.com emitido por Amazon, TLS 1.2+
   ```
2. **Mismas respuestas que el host viejo:**
   ```
   curl -i "https://api.tintalu.com/v1/ssv"                                  # 403 bad_signature
   curl -i -X POST https://api.tintalu.com/v1/purchases/verify               # 401
   curl -i -X POST https://api.tintalu.com/v1/ledger/restore                 # 401
   curl -i "https://api.tintalu.com/v1/league?scope=global"                  # 401
   ```
   Lo mismo contra `https://vsublt4swh.execute-api.sa-east-1.amazonaws.com` tiene que dar lo mismo: las versiones viejas siguen bien.
3. **SSV real:** cambiar la URL en el bloque recompensado de Parallext y usar el botón de prueba de la consola de AdMob (espera `200 {"status":"ignored"}`). Ver un anuncio recompensado real en el teléfono con la versión publicada y buscar en los logs de `rewarded-ssv` un `ssv_ok` sin `ssv_bad_signature`. Prueba que la firma sobre la consulta cruda funciona por el dominio nuevo.
4. **Cliente:** `pwsh -NoProfile -File scripts/unity-test.ps1 -Mode EditMode` (incluye `BackendSetupTests`) y la compilación de Unity.
5. **El AAB firmado:** el ensayo `-afRehearsal` **no sirve** (con el ID provisional se queda sin backend). La prueba buena es el release firmado por la pista de prueba interna de Play, instalado en el teléfono: Ajustes › código de borrado (llama a `/v1/account/code`), restaurar compras y una compra de prueba de licencia. En logcat, el host que se llama tiene que ser `api.tintalu.com` y no debe haber errores del backend. Con eso, a producción.

Esfuerzo [E]: el dueño, unos 30 minutos más la espera de ACM; un agente, el cambio de la constante y sus tests (una hora más la tanda de EditMode).

#### 3.2.6 Las versiones viejas

Las instalaciones de la 1.2.2 y anteriores siguen llamando a `execute-api` para siempre. Mientras el backend esté en AWS, no pasa nada. Cuando se mude (fase 4), esa API se convierte en un **reenvío** (integración HTTP proxy de API Gateway hacia `https://api.tintalu.com/{proxy}`), barato y sin tocar la app. Para retirarla del todo, se sube `biz_min_app_version` en Remote Config a la primera versión con el dominio, cuando casi todos hayan actualizado.

### 3.3 Las funciones en Lambda y en un servidor Node (fase 1)

Un directorio nuevo, `infra/server/` [P], **sin paquetes npm nuevos** (`node:http`, `jose` ya está):

| Pieza | En Lambda (hoy) | En el servidor |
|---|---|---|
| Rutas | API Gateway desde `contracts/v1/index.json` | El mismo `index.json` (`loadContractIndex` de `lib/contract.ts`) monta la tabla de rutas: una sola fuente |
| Evento | Payload 2.0 de API Gateway | El adaptador construye el mismo `HttpEvent` (`rawPath`, `rawQueryString` **sin tocar**, cabeceras en minúsculas, cuerpo, `isBase64Encoded`) y escribe la respuesta |
| Autorización | Autorizador JWT de API Gateway | `jose` contra las JWKS de `securetoken@system.gserviceaccount.com`, con el mismo emisor (`https://securetoken.google.com/<proyecto>`) y audiencia; rellena `requestContext.authorizer.jwt.claims`. El 401 con el mismo cuerpo que da API Gateway hoy, para que el cliente no note nada |
| Límites | API Gateway (50/100; borrado 2/5) | Cubeta de fichas en memoria por ruta con las mismas cifras, más reglas de límite de Cloudflare delante. Los límites por UID ya viven en `rate_limits` y no cambian |
| Secretos | `SecretsManagerSource` | `FileSecretSource` (misma interfaz `SecretSource`): lee de un archivo montado como secreto de Docker, permisos 600, fuera del repositorio |
| Job | Scheduler 03:00 UTC + reintentos + DLQ | Un contenedor `jobs` con un temporizador a las 03:00 UTC que llama al mismo manejador, con reintentos y un latido externo si falla |
| Logs y métricas | CloudWatch y EMF | JSON por stdout (logs de Docker con rotación); las líneas EMF se quedan como logs |
| Cabecera `Date` | La pone API Gateway | La pone `node:http` (el cliente la usa en `IServerDate`) |
| Salud | — | `GET /healthz` (fuera del contrato, sin datos) para el túnel y los latidos |

Un `Dockerfile` (Node 24 sobre una imagen oficial) y un `compose.yaml`. Los tests de contrato se ejecutan también por HTTP contra el servidor.

### 3.4 El almacenamiento detrás de una interfaz (fase 2)

Es el grueso del trabajo. Hoy cada manejador construye sus `TransactWriteCommand`. Se separa en repositorios por dominio [P]:

| Repositorio | Tablas de hoy | Operaciones atómicas que tiene que garantizar |
|---|---|---|
| `PurchasesRepo` | `purchases` (y GSI `by_uid`) | Alta condicional con la marca de cuenta no borrada, la reserva `once#`, la reasignación de Q-IAP-4 con su sombra, `voided` y lápidas |
| `RewardsRepo` | `rewards` | Alta condicional por (UID, nonce) atada al `transaction_id`, con la marca de cuenta no borrada; caducidad a 30 días |
| `RateLimitRepo` | `rate_limits` | Contadores con ventana, anti-replay de App Check, marca `deleted#` de 2 h |
| `IntegrityRepo`, `AccountCodesRepo`, `JobsRepo` | `integrity`, `account_codes`, `jobs` | Caché de 24 h, códigos con su hash, el checkpoint del job |
| `LeagueRepo` | las 4 de la Liga | La transacción de victorias y avatar con sus contadores de tramo |

Dos implementaciones:
- **`Dynamo*`**: el código de hoy, movido sin cambiar su comportamiento (lo protegen los tests actuales con `aws-sdk-client-mock`).
- **`Postgres*`**: tablas equivalentes; las transacciones de DynamoDB pasan a transacciones SQL con `INSERT ... ON CONFLICT`, `SELECT ... FOR UPDATE` y restricciones únicas; el TTL, a una columna `expires_at` con un borrado periódico; el GSI, a un índice.

Una **batería de pruebas compartida** se ejecuta contra las dos (DynamoDB simulado como ahora y un Postgres real en un contenedor de servicio del CI). Esa batería es la garantía de que cambiar de motor no cambia el juego.

**Postgres o SQLite** (decisión 4):

| | Postgres en Docker (recomendado) | SQLite (`node:sqlite`, incluido en Node) |
|---|---|---|
| Paquete npm nuevo | Sí, un controlador (`pg` o `postgres`) | No [NV: `node:sqlite` aún no es estable en Node 24] |
| Concurrencia y transacciones | Completas, varios procesos | Un escritor; vale para este volumen |
| Volver a una nube | Postgres gestionado en cualquier proveedor (RDS, Neon, Supabase, Fly…) con un `pg_restore` | Un servidor con disco; menos opciones gestionadas |
| Copias continuas | WAL-G o pgBackRest a un almacenamiento de objetos | Litestream |
| Réplica en caliente | Réplica de streaming nativa | No nativa |

Descartados: **DynamoDB Local** (no es para producción); **ScyllaDB Alternator** (habla el API de DynamoDB, pero [NV] no soporta `TransactWriteItems`, que usamos 10 veces); **dejar DynamoDB y mover solo el cómputo** (exige claves de AWS de larga duración en la Mac mini, que el plan del backend prohíbe, y no quita la dependencia).

### 3.5 Exponer la Mac mini sin abrir puertos

**Recomendado: Cloudflare Tunnel** (decisión 3). El DNS de `tintalu.com` ya está en Cloudflare (D-044); `cloudflared` sale hacia Cloudflare y no hace falta abrir puertos ni tener IP fija; es gratis; y da delante, sin más, TLS, protección DDoS y reglas de límite y WAF.

- `api.tintalu.com` pasa a **proxy (nube naranja)** apuntando al túnel. La web sigue «Solo DNS» hacia CloudFront mientras siga en AWS.
- **SSV:** la firma de AdMob va sobre la consulta tal cual llega. Cloudflare no reescribe la consulta por defecto [NV], pero la normalización de URL hay que comprobarla con una llamada firmada de verdad en dev antes de mover prod (prueba de la fase 3).
- **HSTS con `includeSubDomains`** (la web lo envía): `api.` ya sirve HTTPS válido en los dos casos.

Alternativas: **Tailscale Funnel** (el dueño ya usa Tailscale, pero Funnel publica nombres `*.ts.net` y no un dominio propio [NV]); **ngrok** (dominio propio solo de pago); **puerto abierto con Caddy** (IP fija, router y exposición directa: no).

### 3.6 Disponibilidad: la Mac mini es un solo punto de fallo

Qué pasa si se cae, por pieza:

| Pieza | Efecto de una caída de horas | Visible para el jugador |
|---|---|---|
| Verificar compras | La cola espera hasta 48 h y reintenta | No, salvo caídas de más de 48 h |
| Restaurar | Reintenta después | No |
| **SSV de AdMob** | Si AdMob no reintenta el callback [NV], esa recompensa no se confirma y el cliente la **revoca a las 24 h** | **Sí.** Es el punto más delicado |
| Liga | No se envían victorias ni se ve la tabla | Poco (falla en silencio) |
| Borrado de cuenta | Error en la app o en la web | Sí, pero raro |

Medidas en la Mac mini: SAI, «arrancar tras un corte de luz», contenedores con `restart: unless-stopped`, actualizaciones de macOS en una ventana fija, y, si se puede, un router con respaldo 4G.

Niveles de respaldo (decisión 6):

| Nivel | Cómo | Tiempo de vuelta [E] | Coste [E] |
|---|---|---|---|
| **A. Frío** (recomendado para empezar) | Copias continuas fuera de casa; si la Mac mini cae, se levanta el mismo `compose.yaml` en una máquina en la nube, se restaura Postgres y se arranca `cloudflared` con el mismo túnel. El DNS no cambia | 30-60 min, perdiendo como mucho los últimos minutos | < 1 USD al mes (almacenamiento) |
| **B. Templado** | Una máquina pequeña en la nube con una réplica de streaming de Postgres y el contenedor parado; se promueve a mano o con un guion | 5-10 min | ~5 USD al mes |
| **C. Automático** | B + Cloudflare Load Balancing con chequeos de salud y conmutación sola | 1-2 min | ~10 USD al mes |
| D. Volver a la API de AWS con DynamoDB | Datos divergentes entre Postgres y DynamoDB | — | No como respaldo automático: solo como migración planificada (sección 3.7 al revés) |

Para que el SSV no dependa de la Mac mini hay que saber antes si AdMob reintenta [NV]. Si no reintenta, las opciones son el nivel B o C, o revisar la regla de revocación de 08 §10.2 (no revocar si el backend no respondió); eso último es un cambio del GDD y lo decide el dueño.

### 3.7 Migración de datos (fase 4)

Tablas pequeñas y la mayoría con caducidad: `integrity` (24 h) y `rate_limits` (24 h) pueden empezar vacías, salvo las marcas `deleted#` vigentes; `rewards` caduca a 30 días; lo que hay que llevar sí o sí es `purchases`, `account_codes`, `jobs` y las 4 de la Liga.

1. **Ensayo en dev:** exportar las tablas de dev (exportación de DynamoDB a S3, que usa el PITR ya activo), convertir con un guion a Postgres y comprobar la batería de contrato contra los datos migrados.
2. **Prod, en una ventana tranquila:**
   1. `biz_backend_enabled = false` en Remote Config: los clientes dejan de llamar (la cola guarda las compras 48 h).
   2. Exportar e importar.
   3. Cambiar `api.tintalu.com` al túnel (con el proxy de Cloudflare el cambio es inmediato) y el origen del borrado por web.
   4. Volver a exportar lo escrito en DynamoDB desde el paso 1 (los callbacks de SSV siguen llegando a AWS hasta el cambio) e importarlo.
   5. `biz_backend_enabled = true` y vigilar.
3. **DynamoDB se queda 30 días** con su PITR y la protección contra borrado, por si hay que volver.

Volver a AWS o a otra nube más adelante es el mismo procedimiento al revés con `pg_dump`.

### 3.8 Copias de seguridad

- **Continua:** el WAL de Postgres con WAL-G o pgBackRest a un almacenamiento de objetos fuera de casa (S3, Backblaze B2 o Cloudflare R2), cifrado en el cliente.
- **Diaria:** `pg_dump` cifrado, 30 días de retención.
- **Mensual:** restauración de prueba en una máquina limpia, cronometrada (es el ensayo del nivel A).
- Las claves de cifrado de las copias, fuera de la Mac mini (gestor de contraseñas del dueño).

### 3.9 Seguridad

- **Sin puertos abiertos:** solo sale el túnel. Postgres no se publica. La administración, por Tailscale.
- **Mac mini:** FileVault, un usuario de macOS solo para el servicio, cortafuegos activo, actualizaciones automáticas de seguridad.
- **Secretos:** las dos claves de cuentas de servicio de Google (Play y Firebase Admin) pasan de Secrets Manager a archivos montados como secretos de Docker (600, fuera del repositorio y de las copias sin cifrar). **Rotarlas al migrar**, porque salen de Secrets Manager. El token del túnel, igual. Ningún agente los ve: los carga el dueño, como hoy.
- **SSV de AdMob:** sin secreto (claves públicas de Google); se mantienen la lista blanca de `ad_unit` (`admobRewardedAdUnits`, ahora como variable del contenedor) y la consulta cruda sin reescribir.
- **Verificación de Play y App Check:** sin cambios; las llamadas salen a Google por HTTPS igual que desde Lambda.
- **Privacidad (abogado):** la política y la ficha de Data Safety nombran hoy a AWS en `sa-east-1` como encargado y dicen que los datos no salen de Brasil (plan del backend §5). Mover el backend a la Mac mini cambia el lugar del tratamiento y añade a Cloudflare como encargado. **Hay que actualizar la política y Data Safety antes de la fase 4**, y el país donde esté la Mac mini importa para la LGPD y la Ley 1581.

### 3.10 Contratos `infra/contracts/v1`

**Ningún cambio.** Mismas rutas, mismos cuerpos y mismos errores. Dos detalles operativos que el servidor respeta para que el cliente no note nada: el cuerpo del 401 del autorizador (hoy el de API Gateway) y la cabecera `Date`. `GET /healthz` queda fuera del contrato.

---

## 4. Coste comparado [E]

| | Hoy (AWS, dev + prod) | Tras la fase 0 | Mac mini (fase 3+) |
|---|---|---|---|
| Alarmas | ~8 USD | ~0 USD | 0 (latidos gratis o casi) |
| Secretos | ~1,6 USD | ~1,6 USD | 0 |
| API, Lambda, DynamoDB, logs | céntimos a pocos USD | igual | 0 marginal |
| Web y CDN (CloudFront, S3) | céntimos | igual | igual si se quedan en AWS, o 0 en Cloudflare Pages |
| Túnel, copias, respaldo | — | — | 0 (túnel) + < 1 (copias) + 0-10 (nivel de respaldo) |
| Luz de la Mac mini | — | — | ~1-3 USD |
| **Con 100.000 jugadores** (solo la Liga, `infra/LEAGUE.md`) | ~137 USD | ~137 USD | ~0 marginal, mientras la Mac mini dé abasto |

El dueño debería mirar la factura real de las dos cuentas antes de decidir la fase 3: si hoy son unos pocos dólares, la fase 0 ya resuelve el coste y el ruido, y la Mac mini es una decisión de independencia y de escala.

---

## 5. Recomendación por fases

| Fase | Qué | Quién | Esfuerzo [E] | Riesgo |
|---|---|---|---|---|
| **0a. Ya, en el próximo AAB** | `api.tintalu.com` en API Gateway, comprobado; constante del cliente; URL del SSV en AdMob (sección 3.2). La web no cambia | Dueño: 1 despliegue de `AfProdApi` y 2 CNAME. Agente: la constante y sus tests | Bajo | Bajo: `execute-api` sigue vivo; el orden de 3.2.3 evita un AAB sin backend |
| **0b. Ya** | Recorte de alarmas (sección 2.2) y dev sin Ops | Agente: medio día. Dueño: 1 despliegue | Bajo | Bajo: todo reversible |
| **1. Servidor portable** | `infra/server/`: adaptador, JWT, rutas desde el contrato, límites, `FileSecretSource`, job, `/healthz`, `Dockerfile`, `compose.yaml`; tests de contrato por HTTP. Sigue en AWS | Agente: 3-5 días | Bajo: no cambia lo desplegado | |
| **2. Repositorios y Postgres** | Interfaz de almacenamiento, `Dynamo*` sin cambio de comportamiento, `Postgres*` con migraciones, batería compartida en el CI, guion de exportación e importación | Agente: 6-9 días | Medio: toca la lógica de compras; la batería compartida lo mitiga | |
| **3. Mac mini en dev** | Docker, `cloudflared`, Postgres, copias, latidos, guía de operación; `api-dev.tintalu.com` con el build de desarrollo durante 1-2 semanas, con la prueba del SSV por el túnel y un ensayo de restauración | Dueño + agente: 2 días | Bajo (solo dev) | |
| **4. Mudanza de prod** | Política y Data Safety al día; ventana de la sección 3.7; DynamoDB 30 días de reserva; reenvío de `execute-api` para las versiones viejas | Dueño + agente: 1 día y la ventana | Medio | |
| **5. Simulacro** | Restaurar en la nube en menos de 1 h con el nivel elegido; repetirlo cada trimestre | Dueño + agente: medio día | | |

Mi recomendación: **la fase 0 ya**, porque es la que hace invisible todo lo demás y vale aunque nunca se use la Mac mini. Las fases 1 y 2 juntas, como una rama, cuando el dueño quiera tener la puerta abierta. **La fase 4 solo después de 1-2 semanas de dev en la Mac mini** y con la duda del reintento del SSV resuelta.

---

## 6. Qué se queda en AWS (propuesta)

| Pieza | Propuesta |
|---|---|
| Web `tintalu.com` (S3 + CloudFront) | Se queda: cuesta céntimos y funciona. Alternativa: Cloudflare Pages (gratis, mismo DNS); la CSP y las cabeceras de `web-stack.ts` habría que llevarlas a `_headers` |
| CDN de contenido | El cliente no la usa hoy: se puede dejar vacía o quitar el stack. Si algún día sirve packs, Cloudflare R2 no cobra la salida |
| API y DynamoDB | Hasta la fase 4, todo; después, 30 días de reserva y la ruta de reenvío de `execute-api` para las versiones viejas, hasta subir `biz_min_app_version` |
| Presupuesto | Se queda mientras quede algo en AWS |
| Firebase | Sin cambios (Auth anónimo, Analytics, Crashlytics, Remote Config, App Check) |

---

## 7. Decisiones del dueño

1. **Alarmas:** ¿aprueba el recorte de la sección 2.2 (prod con 4 alarmas, dev sin Ops, presupuesto al 80/100 % y previsto al 100 %)?
2. **Dominio de la API:** el dueño ya pidió `api.tintalu.com` en el próximo build. Queda por confirmar: el despliegue de `AfProdApi` con `-c domainExtras=api` y los 2 CNAME (sección 3.2.2), y luego el sí para fusionar la constante del cliente. ¿`api-dev.tintalu.com` para dev, más adelante?
3. **Túnel:** ¿Cloudflare Tunnel (recomendado) u otro? `cloudflared` es software nuevo en la Mac mini.
4. **Base de datos:** ¿Postgres (recomendado; añade un controlador npm a `infra/`) o SQLite?
5. **Motor de contenedores en macOS:** Colima (libre), Docker Desktop (gratis para empresas pequeñas [NV] con sus condiciones) u OrbStack (de pago para uso comercial [NV]).
6. **Nivel de respaldo:** A frío (recomendado al principio), B templado o C automático, y en qué nube.
7. **Destino de las copias:** S3, Backblaze B2 o Cloudflare R2, y la herramienta (WAL-G o pgBackRest).
8. **Dónde vive la Mac mini** (país) y la actualización de la política de privacidad y Data Safety (abogado).
9. **SSV:** si se confirma que AdMob no reintenta, ¿nivel B/C o cambiar la regla de revocación de 08 §10.2?
10. **Qué se queda en AWS:** web y CDN (sección 6) y cuándo subir `biz_min_app_version` para retirar `execute-api`.
11. **Apertura de la decisión:** si sigue adelante, un añadido de D-035 que lo recoja (y las notas de 08 §2.2, §10 y del plan del backend).

Nada de las fases 1-5 añade paquetes, software ni despliegues sin el sí del dueño (regla dura 4 de `CLAUDE.md`).
