# Backend de Tintalú en la Mac mini

Decisión del dueño del 2026-12-07: «vamos a migrar todo lo que tenemos de tintalu a mac mini … luego que tengamos aprobación de google play y app store nos migramos». La web va a Cloudflare Pages. Base de datos: **DynamoDB Local** (elegida por el dueño el mismo día): el código de las funciones no cambia y volver a AWS es copiar tablas. Hay usuarios reales en prod, así que la mudanza lleva una ventana corta y un reenvío en AWS para las versiones ya instaladas.

Diseño general: `docs/dev/plan-backend-portable.md` (fase 0 y §3). Esta guía es lo concreto.

## 1. Qué hay en el repositorio

| Pieza | Dónde | Qué hace |
|---|---|---|
| Servidor | `infra/server/` | `node:http` que hace de API Gateway para las funciones de `infra/functions/`: rutas y autorización desde `contracts/v1/index.json`; ID token de Firebase con `jose` (emisor y audiencia del proyecto, como el autorizador de AWS); límites por ruta (50/100 y 2/5 en el borrado); CORS solo para `https://tintalu.com` y `https://www.tintalu.com` en las 2 rutas del borrado por web; `GET /healthz` (sin detalles: es público). Con el job diario a las 03:00 UTC (2 reintentos), el barrido horario de filas caducadas (DynamoDB Local no aplica TTL) y la copia diaria a las 04:00 UTC (14 días) |
| Secretos en archivo | `functions/shared/secrets.ts` (`FileSecretSource`) | Con `AF_SECRET_SOURCE=file`, `AF_SECRET_PLAY` y `AF_SECRET_FIREBASE_ADMIN` son rutas de archivo |
| Herramienta de datos | `infra/server/ddb-copy.ts` (en la imagen, `ddb-copy.mjs`) | `dump`, `load [--only-missing]`, `delta` (lo que cambió entre dos volcados: filas nuevas, modificadas y borradas) y `copy` entre AWS, DynamoDB Local y archivos `.jsonl.gz` |
| Imagen y compose | `infra/deploy/mac-mini/` | `Dockerfile` (Node 24.23.0, ~250 MB) y `compose.yaml`: `dynamodb` (DynamoDB Local 3.3.2, solo red interna, JVM con 512 MB), `api` y `tunnel` (cloudflared 2025.11.1). Versiones fijadas por etiqueta y digest; sin puertos publicados; logs con tope de 30 MB por contenedor |
| Reenvío en AWS | `-c forwardApiTo=https://api.tintalu.com` (`lib/api-stack.ts`) | Las rutas de la API de AWS pasan la petición tal cual al servidor nuevo y el job de AWS se apaga |

Comprobado el 2026-12-07 en la Mac mini con la imagen construida allí (entorno `tintalu-e2e`, ya borrado):
- `/healthz` → 200;
- rutas con sesión sin token → 401 `{"message":"Unauthorized"}`, como API Gateway;
- `/v1/ssv` → 403 `bad_signature`;
- borrado por web → 404 `code_not_found` (lee y escribe en DynamoDB Local) y 429 al pasar la ráfaga de 5;
- preflight CORS → 204;
- los datos sobreviven a un reinicio;
- `dump` y `load --only-missing` funcionan.

## 2. Preparar la Mac mini (dueño; una vez)

Todo en la Mac, como el usuario de siempre. Colima y `cloudflared` ya están instalados.

1. **Carpeta:** `~/tintalu/` con un clon del repositorio (`git clone` del repositorio privado) y, por entorno, la carpeta de despliegue: `cd ~/tintalu/fill-game/infra/deploy/mac-mini`. Crea `backups/` antes de arrancar (`mkdir backups`): si la crea Docker, nace de root y el contenedor no puede escribir.
2. **Túnel** (creados el 2026-12-07: `tintalu-api-dev` → `api-dev.tintalu.com` y `tintalu-api-prod` → `api.tintalu.com`, en Cloudflare › Networking › Tunnels). Dos formas de conectar cada uno:
   - **Servicio del sistema** (así quedó dev): `sudo cloudflared service install <token>` en la Mac. La ruta del túnel apunta a `http://localhost:<AF_HOST_PORT>`, y el compose publica la API solo en `127.0.0.1:<AF_HOST_PORT>` (dev 8081, prod 8082). En macOS solo cabe un servicio, así que **sirve para un único túnel**.
   - **Contenedor** (el otro entorno; para prod, porque el servicio del sistema ya lo ocupa dev): el token en `secrets/tunnel-token`, la ruta del túnel apunta a `http://api:8080` y se arranca con `docker compose --profile tunel-contenedor up -d`.
   Cada entorno en su propia carpeta (por ejemplo `~/tintalu/fill-game` para dev y `~/tintalu/prod/fill-game` para prod), cada una con su `.env` y su `secrets/`.
3. **Secretos** (`infra/deploy/mac-mini/secrets/`, carpeta 700, archivos 600; nunca en git ni en el chat). Mientras falten, el arranque pone rellenos: con ellos, las compras reales y el borrado de cuenta fallan cerrados:
   - `play.json`: clave de la cuenta de servicio de Play (la de AWS o, mejor, una nueva);
   - `firebase-admin.json`: la de Firebase Admin;
   - `tunnel-token` (solo con el conector en contenedor).
   **De dónde salen y cómo se guardan** (Infisical de la Mac, `http://127.0.0.1:8090`, como fuente; `secrets-sync.sh` los baja a archivos):
   - **`PLAY_SERVICE_ACCOUNT_JSON`** (prod; dev no la necesita, porque usa el verificador falso): Google Cloud › proyecto `tintalu` › IAM y administración › Cuentas de servicio › `af-prod-play-verifier` (la de `publicar-play-console.md` §11.1, ya invitada en Play Console) › Claves › Agregar clave › JSON. Es una clave **nueva**: no se lee de vuelta la de AWS. Cuando la Mac esté en prod, se borra la clave vieja en esa misma pantalla.
   - **`FIREBASE_ADMIN_JSON`**: en prod, la cuenta `af-prod-account-deleter` del mismo proyecto `tintalu` (§11.2), Claves › Agregar clave › JSON. En dev, una cuenta equivalente en el proyecto de Firebase de dev, con el rol «Firebase Authentication Admin». No uses la clave «firebase-adminsdk» de la consola de Firebase: tiene demasiados permisos.
   - **`CLOUDFLARE_TUNNEL_TOKEN`** (solo con el conector en contenedor, es decir, prod): Cloudflare › Networking › Tunnels › `tintalu-api-prod` › Overview › «Tunnel token».
   - En Infisical: un proyecto «Tintalú» con los entornos `dev` y `prod`. Pega cada JSON completo como valor del secreto y borra el archivo descargado. Crea una identidad de máquina (Universal Auth) con **solo lectura** en ese proyecto y guarda su client id y su client secret en el llavero de la Mac (`security add-generic-password -a "$USER" -s tintalu-infisical-client-id -w` y lo mismo con `tintalu-infisical-client-secret`). En `.env`, `INFISICAL_PROJECT_ID=<id del proyecto>`.
   - Después, `./secrets-sync.sh` en la carpeta del entorno: escribe los archivos (600), sin imprimir ningún valor, y reinicia la API. Repetirlo al rotar una clave.
4. **`.env`** (no lleva secretos):
   ```
   AF_ENV=prod
   AF_HOST_PORT=8082
   AF_FIREBASE_PROJECT_ID=tintalu
   AF_PACKAGE_NAME=com.parallext.tintalu
   AF_APPCHECK_APP_IDS=<id de la app Android de Firebase de prod>
   AF_ADMOB_AD_UNITS=1317339022,1182085615
   ```
   En dev: `AF_ENV=dev`, `AF_HOST_PORT=8081`, `AF_FIREBASE_PROJECT_ID=amazon-fill-dev` (el de dev), `AF_PACKAGE_NAME=com.amazonfill.dev`, `AF_ADMOB_AD_UNITS=5224354917,1317339022,1182085615` y, si se quiere el verificador falso, `AF_FAKE_PLAY_VERIFIER=1` (el servidor lo rechaza en prod).
5. **Cloudflare delante de `api.tintalu.com`:** en la zona `tintalu.com`, Security › Bots: **Bot Fight Mode apagado**, y ninguna regla de WAF ni desafío que afecte a `api.` (o una regla que lo salte para ese nombre). La app, el reenvío desde AWS y los callbacks del SSV de Google no pasan un desafío de navegador, y fallarían sin que se note.
6. **Arrancar:** `docker compose up -d --build`. `docker compose ps`: los tres en marcha y `api` *healthy*. `curl -i https://api-dev.tintalu.com/healthz` → 200.
7. **Copias fuera de casa:** `backups/` recibe un archivo al día. Hay que subirlo a otro sitio (decisión pendiente: Cloudflare R2, recomendado). Hasta entonces, como mínimo, copiarlo a otra máquina. **Lleva UID seudónimos: es un dato personal.**

## 3. Ensayo con dev (dueño + agente, 1-2 días)

1. Preparar dev (sección 2) con `api-dev.tintalu.com`.
2. Copiar los datos de dev: en tu equipo, desde `infra/` (con `npm ci` hecho) y con tu sesión de AWS, `AWS_PROFILE=af-dev AWS_REGION=sa-east-1 node server/ddb-copy.ts dump --prefix af-dev --out dev.jsonl.gz`. Después `scp` a la Mac, a `backups/`, y allí `docker compose exec api node ddb-copy.mjs load --prefix af-dev --endpoint http://dynamodb:8000 --in /backups/dev.jsonl.gz`. Borra el archivo de tu equipo.
3. Agente: build de desarrollo con `BackendEndpoints.Dev = https://api-dev.tintalu.com` (rama de prueba, sin fusionar) en el teléfono: compra `fake-…`, restaurar, código de borrado, Liga y borrado por web.

## 4. Mudanza de prod (ventana de 30-60 min; dueño + agente)

Antes:
- el PR #6 (la app con `https://api.tintalu.com`) listo para publicar;
- prod preparado en la Mac (sección 2) con `api.tintalu.com` en el túnel;
- la web en Pages (sección 5);
- la política de privacidad al día (sección 7).

La idea: dos volcados de AWS, uno antes y otro después de poner el reenvío. Lo que cambió entre los dos (filas nuevas, modificadas **y borradas**, como una cuenta eliminada) se aplica a la Mac con `delta`. Así no se pierde nada aunque muchos teléfonos sigan llamando a AWS durante la ventana. Remote Config no sirve para cortarlos a tiempo: el cliente lo relee como mucho cada 12 h.

Desde `infra/` en tu equipo, con `AWS_PROFILE=af-prod AWS_REGION=sa-east-1`:

1. **Primer volcado:** `node server/ddb-copy.ts dump --prefix af-prod --out prod-1.jsonl.gz`.
2. **Carga en la Mac:** `scp` a `backups/` y, en la Mac, `docker compose exec api node ddb-copy.mjs load --prefix af-prod --endpoint http://dynamodb:8000 --in /backups/prod-1.jsonl.gz`. Comprueba que los recuentos de `dump_ok` y `load_ok` coinciden.
3. **Reenvío en AWS:** `cdk deploy AfProdApi` con los contextos reales de prod **más** `-c forwardApiTo=https://api.tintalu.com`. Lo esperado en el `cdk diff`: las integraciones pasan a HTTP_PROXY, las rutas quedan sin autorizador y desaparece el Scheduler. Desde aquí, todo lo que llega a AWS (las versiones instaladas y el SSV) se escribe en la Mac.
4. **AdMob:** la URL del SSV de los dos bloques recompensados pasa a `https://api.tintalu.com/v1/ssv`.
5. **Segundo volcado y delta:** `dump` a `prod-2.jsonl.gz`, `scp` de los dos archivos a la Mac y allí `docker compose exec api node ddb-copy.mjs delta --prefix af-prod --endpoint http://dynamodb:8000 --base /backups/prod-1.jsonl.gz --new /backups/prod-2.jsonl.gz`. `delta_ok` dice cuántas filas escribió y borró. Si una misma fila cambió en AWS y en la Mac en esos pocos minutos, gana la de AWS. Después, borra `prod-1` y los volcados de la Mac; guarda `prod-2` cifrado hasta descartar la vuelta atrás. Llevan datos personales.
6. **Comprobar:**
   - `curl -i https://api.tintalu.com/healthz` → 200;
   - `/v1/ssv` → 403;
   - `POST /v1/purchases/verify` → 401;
   - lo mismo por `https://vsublt4swh.execute-api.sa-east-1.amazonaws.com/v1/...` (el reenvío);
   - **[NV] la consulta y el Host pasan por el reenvío:** `GET …execute-api…/v1/league?scope=global` → 401 con `{"message":"Unauthorized"}` (de la Mac) y no un error de Cloudflare;
   - botón de prueba del SSV en AdMob → `200 ignored`;
   - un recompensado real en el teléfono → `ssv_ok` en `docker compose logs api`.

   Si el paso [NV] falla, el reenvío no sirve: vuelve atrás (abajo) antes de seguir.
7. Vigilar 24 h y publicar el AAB con el PR #6.

**Vuelta atrás** en las primeras horas, con el mismo método al revés:
1. `cdk deploy AfProdApi` sin `forwardApiTo` (vuelven las Lambdas) y la URL del SSV de vuelta a `execute-api`.
2. En la Mac, `docker compose exec api node ddb-copy.mjs dump --prefix af-prod --endpoint http://dynamodb:8000 --out /backups/mac.jsonl.gz` y `scp` a tu equipo.
3. Desde tu equipo, `delta` hacia AWS, sin `--endpoint`: `node server/ddb-copy.ts delta --prefix af-prod --base prod-2.jsonl.gz --new mac.jsonl.gz`. La base es el estado que se llevó a la Mac (`prod-2`, que hay que guardar hasta descartar la vuelta atrás). Así solo viaja a AWS lo que cambió en la Mac desde la mudanza.

## 5. Web en Cloudflare Pages

Va en su propia tarea (la web, `app-ads.txt`, `/r` y el borrado por web contra `https://api.tintalu.com`; el servidor ya admite CORS desde `https://tintalu.com`). Cuando esté en Pages, `tintalu.com` y `www` pasan de CloudFront a Pages en Cloudflare, y el stack `AfProdWeb` se puede borrar.

## 6. Después: bajar AWS y volver a AWS

- **Bajar AWS:** cuando casi toda la base use la versión con `api.tintalu.com`, subir `biz_min_app_version` a esa versión (las viejas muestran «Actualiza Tintalú» y no compran) y borrar los stacks de prod y dev. Las tablas, buckets, secretos y logs de prod tienen retención y se borran a mano. Antes, un último `dump` cifrado de AWS.
- **Volver a AWS** (tras las aprobaciones de las tiendas): el mismo método de la sección 4, al revés.
  1. Desplegar el CDK en la cuenta que toque con `-c domainExtras=api`.
  2. Primer `dump` en la Mac y `load` sin `--endpoint` con el perfil de AWS.
  3. Cambiar `api.tintalu.com` del túnel al CNAME de API Gateway.
  4. Segundo `dump` en la Mac y `delta` hacia AWS.

  La app no cambia.

## 7. Riesgos

- **Un solo punto de fallo:** si la Mac o la conexión caen, la API cae. La app aguanta horas (cola de compras de 48 h y Liga en silencio). Pero si AdMob no reintenta los callbacks del SSV [NV], esas recompensas se revocan a las 24 h. Avisos: un chequeo de `https://api.tintalu.com/healthz` (Cloudflare o un servicio de latidos); decisión pendiente.
- **Imágenes nuevas en la Mac**, que aprueba el dueño (regla dura 4):
  - `node:24.23.0-alpine`;
  - `alpine:3.22.8` (solo para dar permisos al volumen);
  - `amazon/dynamodb-local:3.3.2`;
  - `cloudflare/cloudflared:2025.11.1` (la misma que ya usan otros proyectos de la Mac).
- **DynamoDB Local no es un producto de producción de AWS.** Vale para este volumen; las copias diarias y `ddb-copy` son la red de seguridad.
- **Privacidad:** la política dice «AWS, São Paulo». Hay que actualizarla (servidor propio + Cloudflare como encargado) antes de la ventana de prod; lo revisa el abogado.
