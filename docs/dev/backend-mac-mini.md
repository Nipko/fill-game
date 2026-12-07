# Backend de Tintalú en la Mac mini

Decisión del dueño del 2026-12-07: «vamos a migrar todo lo que tenemos de tintalu a mac mini … luego que tengamos aprobación de google play y app store nos migramos». La web va a Cloudflare Pages. Base de datos: **DynamoDB Local** (elegida por el dueño el mismo día): el código de las funciones no cambia y volver a AWS es copiar tablas. Hay usuarios reales en prod, así que la mudanza lleva una ventana corta y un reenvío en AWS para las versiones ya instaladas.

Diseño general: `docs/dev/plan-backend-portable.md` (fase 0 y §3). Esta guía es lo concreto.

## 1. Qué hay en el repositorio

| Pieza | Dónde | Qué hace |
|---|---|---|
| Servidor | `infra/server/` | `node:http` que hace de API Gateway para las funciones de `infra/functions/`: rutas y autorización desde `contracts/v1/index.json`; ID token de Firebase con `jose` (emisor y audiencia del proyecto, como el autorizador de AWS); límites por ruta (50/100 y 2/5 en el borrado); CORS solo para `https://tintalu.com` en las 2 rutas del borrado por web; `GET /healthz`. Con el job diario a las 03:00 UTC (2 reintentos), el barrido horario de filas caducadas (DynamoDB Local no aplica TTL) y la copia diaria a las 04:00 UTC (14 días) |
| Secretos en archivo | `functions/shared/secrets.ts` (`FileSecretSource`) | Con `AF_SECRET_SOURCE=file`, `AF_SECRET_PLAY` y `AF_SECRET_FIREBASE_ADMIN` son rutas de archivo |
| Herramienta de datos | `infra/server/ddb-copy.ts` (en la imagen, `ddb-copy.mjs`) | `dump`, `load [--only-missing]` y `copy` entre AWS, DynamoDB Local y archivos `.jsonl.gz` |
| Imagen y compose | `infra/deploy/mac-mini/` | `Dockerfile` (Node 24.23.0, ~250 MB) y `compose.yaml`: `dynamodb` (DynamoDB Local, solo red interna), `api` y `tunnel` (cloudflared). Versiones fijadas por digest; sin puertos publicados |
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

1. **Carpeta:** `~/tintalu/` con un clon del repositorio (`git clone` del repositorio privado) y, por entorno, la carpeta de despliegue: `cd ~/tintalu/fill-game/infra/deploy/mac-mini`.
2. **Túnel** (Cloudflare › Zero Trust › Networks › Tunnels › Create a tunnel › Cloudflared): uno por entorno, `tintalu-dev` y `tintalu-prod`. En *Public hostname*: `api-dev.tintalu.com` (o `api.tintalu.com`) → servicio `HTTP` `api:8080`. Copia solo el token a `secrets/tunnel-token`.
3. **Secretos** (`secrets/`, carpeta 700, archivos 600; nunca en git ni en el chat):
   - `play.json`: clave de la cuenta de servicio de Play (la de AWS o, mejor, una nueva);
   - `firebase-admin.json`: la de Firebase Admin;
   - `tunnel-token`.
4. **`.env`** (no lleva secretos):
   ```
   AF_ENV=prod
   AF_FIREBASE_PROJECT_ID=tintalu
   AF_PACKAGE_NAME=com.parallext.tintalu
   AF_APPCHECK_APP_IDS=<id de la app Android de Firebase de prod>
   AF_ADMOB_AD_UNITS=1317339022,1182085615
   ```
   En dev: `AF_ENV=dev`, `AF_FIREBASE_PROJECT_ID=amazon-fill-dev` (el de dev), `AF_PACKAGE_NAME=com.amazonfill.dev`, `AF_ADMOB_AD_UNITS=5224354917,1317339022,1182085615` y, si se quiere el verificador falso, `AF_FAKE_PLAY_VERIFIER=1` (el servidor lo rechaza en prod).
5. **Arrancar:** `docker compose up -d --build`. `docker compose ps`: los tres en marcha y `api` *healthy*. `curl -i https://api-dev.tintalu.com/healthz` → 200.
6. **Copias fuera de casa:** `backups/` recibe un archivo al día. Hay que subirlo a otro sitio (decisión pendiente: Cloudflare R2, recomendado). Hasta entonces, como mínimo, copiarlo a otra máquina. **Lleva UID seudónimos: es un dato personal.**

## 3. Ensayo con dev (dueño + agente, 1-2 días)

1. Preparar dev (sección 2) con `api-dev.tintalu.com`.
2. Copiar los datos de dev: en tu equipo, con tu sesión de AWS, `AWS_PROFILE=af-dev AWS_REGION=sa-east-1 node infra/server/ddb-copy.ts dump --prefix af-dev --out dev.jsonl.gz` (desde `infra/`, con `npm ci`). Después `scp` a la Mac, a `backups/`, y allí `docker compose exec api node ddb-copy.mjs load --prefix af-dev --endpoint http://dynamodb:8000 --in /backups/dev.jsonl.gz`. Borra el archivo de tu equipo.
3. Agente: build de desarrollo con `BackendEndpoints.Dev = https://api-dev.tintalu.com` (rama de prueba, sin fusionar) en el teléfono: compra `fake-…`, restaurar, código de borrado, Liga y borrado por web.

## 4. Mudanza de prod (ventana de 30-60 min; dueño + agente)

Antes: el PR #6 (la app con `https://api.tintalu.com`) listo para publicar, prod preparado en la Mac (sección 2) con `api.tintalu.com` en el túnel, y la web en Pages (sección 5).

1. **Remote Config:** `biz_backend_enabled = false`. La app deja de llamar (las compras esperan en su cola hasta 48 h; la Liga calla).
2. **Copia completa:** `AWS_PROFILE=af-prod … ddb-copy.ts dump --prefix af-prod --out prod.jsonl.gz` → `scp` → `load` en la Mac (como en 3.2). Comprueba los recuentos de `dump_ok` y `load_ok`.
3. **Reenvío en AWS:** `cdk deploy AfProdApi` con los contextos reales de prod **más** `-c forwardApiTo=https://api.tintalu.com`. Lo esperado en el `cdk diff`: las integraciones pasan a HTTP_PROXY, las rutas sin autorizador y el Scheduler desaparece. Las versiones instaladas, que llaman a `execute-api`, llegan ahora a la Mac.
4. **AdMob:** URL del SSV de los dos bloques recompensados → `https://api.tintalu.com/v1/ssv`.
5. **Copia final:** otro `dump` de AWS y `load --only-missing` (lo que el SSV escribió en AWS durante la ventana).
6. **Comprobar:**
   - `curl -i https://api.tintalu.com/healthz` → 200;
   - `/v1/ssv` → 403;
   - `POST /v1/purchases/verify` → 401;
   - lo mismo por `https://vsublt4swh.execute-api.sa-east-1.amazonaws.com/v1/...` (el reenvío);
   - **[NV] la consulta pasa por el reenvío:** `GET …execute-api…/v1/league?scope=global` → 401 desde la Mac (sin `Not Found`);
   - botón de prueba del SSV en AdMob → `200 ignored`.
7. `biz_backend_enabled = true`. Un recompensado real en el teléfono: `ssv_ok` en `docker compose logs api`. Vigilar 24 h.
8. Publicar el AAB con el PR #6.

**Vuelta atrás** en las primeras horas: `cdk deploy AfProdApi` sin `forwardApiTo` (vuelve a las Lambdas) y la URL del SSV a `execute-api`. Lo escrito en la Mac entretanto se lleva a AWS con `ddb-copy.ts load --only-missing` sin `--endpoint`.

## 5. Web en Cloudflare Pages

Va en su propia tarea (la web, `app-ads.txt`, `/r` y el borrado por web contra `https://api.tintalu.com`; el servidor ya admite CORS desde `https://tintalu.com`). Cuando esté en Pages, `tintalu.com` y `www` pasan de CloudFront a Pages en Cloudflare, y el stack `AfProdWeb` se puede borrar.

## 6. Después: bajar AWS y volver a AWS

- **Bajar AWS:** cuando casi toda la base use la versión con `api.tintalu.com`, subir `biz_min_app_version` a esa versión (las viejas muestran «Actualiza Tintalú» y no compran) y borrar los stacks de prod y dev. Las tablas, buckets, secretos y logs de prod tienen retención y se borran a mano. Antes, un último `dump` cifrado de AWS.
- **Volver a AWS** (tras las aprobaciones de las tiendas): desplegar el CDK en la cuenta que toque con `-c domainExtras=api`; `docker compose exec api node ddb-copy.mjs dump …` en la Mac; `load` sin `--endpoint` con el perfil de AWS (o `copy`); ventana corta con `biz_backend_enabled` y cambiar `api.tintalu.com` del túnel al CNAME de API Gateway. La app no cambia.

## 7. Riesgos

- **Un solo punto de fallo:** si la Mac o la conexión caen, la API cae. La app aguanta horas (cola de compras de 48 h y Liga en silencio). Pero si AdMob no reintenta los callbacks del SSV [NV], esas recompensas se revocan a las 24 h. Avisos: un chequeo de `https://api.tintalu.com/healthz` (Cloudflare o un servicio de latidos); decisión pendiente.
- **DynamoDB Local no es un producto de producción de AWS.** Vale para este volumen; las copias diarias y `ddb-copy` son la red de seguridad.
- **Privacidad:** la política dice «AWS, São Paulo». Hay que actualizarla (servidor propio + Cloudflare como encargado) antes de la ventana de prod; lo revisa el abogado.
