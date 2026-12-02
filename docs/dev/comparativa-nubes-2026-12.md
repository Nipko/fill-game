# Comparativa de nubes para el backend de Tintalú: AWS, Google Cloud y Azure (2026-12)

Fecha: 2026-12-02. Lo pidió el dueño para decidir si Tintalú se queda en AWS o se muda a la nube donde están los créditos. **Es un análisis, no un cambio:** no se ha desplegado ni tocado ningún recurso en la nube.

**Leyenda:** [E] estimación propia · [NV] sin verificar en una página oficial · [P] propuesta. Todos los precios están en USD y se consultaron el 2026-12-02. La lista de fuentes está en el §9.

---

## 0. Resumen y recomendación

**Recomendación: quedarse en AWS.** Lo que hay que hacer es abaratarlo, no mudarlo:

- **Bajar la factura de ~5,4 USD al mes a ~1-2 USD:** dejar las alarmas en las 10 gratuitas.
- **Pagar la deuda de noviembre (42,81 USD).**
- **Pedir AWS Activate Founders:** desde 1.000 USD de créditos, que también pagan Claude en Bedrock.
- **Usar los créditos de Azure y Google para IA y experimentos**, no para alojar el backend.

Los motivos:

1. **El backend casi no cuesta.** Con el tráfico de hoy, la factura de Tintalú en AWS es de 5,41 USD al mes, y 4,56 de esos son alarmas. Después del ajuste se queda en 1-2 USD al mes, y no pasa de unos 40 USD ni con 100 veces más tráfico. Ninguna de las tres nubes es claramente más barata a ese volumen; las diferencias son de unos pocos dólares al mes (§3).
2. **Mudarse cuesta mucho más de lo que ahorra:**
   - hay que reescribir unas 1.900 líneas de CDK y adaptar unas 3.600 de las funciones y unas 5.900 de tests;
   - hay que migrar los datos;
   - **hay que sacar una versión nueva de la app**, porque la URL de la API de prod está compilada en el cliente (`BackendSetup.Prod`, una URL `execute-api` de AWS);
   - AWS tiene que seguir encendido mientras queden jugadores con builds antiguos (§6).
3. **Los créditos de Azure y Google no tapan el problema:**
   - los de Azure caducan: 200 USD hasta el 2027-03-01 y 4.800 USD durante 180 días tras la verificación. Tintalú gastaría como mucho unos 10-60 USD de ellos antes de que caduquen;
   - los 300 USD de la prueba de Google duran 90 días y **ya no pagan Gemini**, ni en Vertex AI ni en AI Studio;
   - Google for Startups pide financiación de Pre-Seed a Series A.

   Donde sí valen los créditos es en la IA:
   - **los de Azure pagan Azure OpenAI (GPT)**;
   - los de AWS Activate pagan Bedrock, Claude incluido.
4. **Google sigue en el sistema de todos modos:** Firebase (Auth, Analytics, Crashlytics, Remote Config y App Check) se queda donde está, en cualquiera de las tres opciones.

---

## 1. Inventario: qué usa Tintalú hoy

Fuentes: `infra/lib/*.ts`, `infra/README.md`, `infra/LEAGUE.md` y `docs/dev/plan-backend-aws.md`; decisiones D-035, D-044, D-046 y D-049.

| Pieza | Servicio de AWS | Detalle |
|---|---|---|
| API | API Gateway **HTTP API** (sa-east-1) | Autorizador JWT de Firebase Auth (`securetoken.google.com/<proyecto>`). Límite general de 50 rps (ráfaga de 100) y de 2 rps en el borrado. Rutas `/v1/...` de `infra/contracts/v1/index.json`. Logs de acceso de 30 días. Sin dominio propio: el cliente llama a `https://vsublt4swh.execute-api.sa-east-1.amazonaws.com` |
| Funciones | 8 **Lambda**: Node 24, arm64, 256 MB, 10 s (el job, 5 min) | `verify-purchase`, `restore-ledger`, `rewarded-ssv` (SSV de AdMob con firma ECDSA), `delete-account`, `voided-purchases-job`, `league-wins`, `league-board` y `league-avatar` |
| Datos | 10 tablas **DynamoDB** bajo demanda, cifradas, con PITR y protección contra borrado en prod | `purchases`, `rewards`, `integrity`, `account_codes`, `rate_limits`, `jobs`, `league_players`, `league_board`, `league_histogram` y `league_names`. Usan TTL, GSI `by_uid`, escrituras condicionales y **TransactWriteItems**, que es lo que da la idempotencia y la marca de cuenta borrada (F2c) |
| Job diario | **EventBridge Scheduler** (03:00 UTC) y **SQS** como DLQ | `voidedpurchases.list` de Google Play |
| Secretos | 2 en **Secrets Manager** | La cuenta de servicio de Play y la de Firebase Admin (`infra/README.md` dice 3: está desfasado) |
| Web | **S3 + CloudFront** con OAC, una CloudFront Function y cabeceras de seguridad | tintalu.com en es-419, en y pt-BR, con DNS en Cloudflare (D-044). Reenvía `/v1/account/delete-*` a la API |
| CDN | Otro **S3 + CloudFront** | `packs/*` inmutables y `catalog.json` con 5 min de caché. El arte va por Play Asset Delivery, no por aquí |
| Observabilidad | **CloudWatch** y **SNS** por correo | Logs de 30 días. **29 alarmas:** errores y throttles de las 8 Lambdas (16), 5xx de la API, la DLQ, throttles de las 10 tablas (con métricas combinadas de 2 métricas cada una) y la cuota de integridad |
| Coste | **AWS Budgets** (us-east-1) | 50 USD al mes en prod, con avisos al 50, 80 y 100 % |
| Regiones | sa-east-1 para datos, API y funciones; us-east-1 para ACM de CloudFront y Budgets | Motivo: la LGPD y la latencia en LatAm (Q-AWS-5) |
| Fuera de AWS | **Firebase** (Google) | Auth anónimo, Analytics, Crashlytics, Remote Config y App Check (Play Integrity) |

**Tráfico.** No hay una cifra medida de MAU en el repositorio [NV]. La factura real de noviembre (Lambda, DynamoDB y API Gateway a unos 0 USD) cuadra con unos 1.000 MAU o menos. Para los escenarios uso los supuestos del plan (§6), con margen para la Liga:

- DAU = 15 % de MAU;
- **10 peticiones por DAU al día** (el plan decía 5; se duplica para la Liga) [E];
- cada petición hace unas 4 escrituras y 4 lecturas en la base de datos, contando que las transacciones de DynamoDB cuestan el doble [E];
- unos 3 KB de logs por petición [E].

| Escenario | MAU | Peticiones al mes |
|---|---|---|
| Hoy | ~1.000 | ~45.000 |
| 10 × | ~10.000 | ~450.000 |
| 100 × | ~100.000 | ~4,5 M |

**Factura real (noviembre de 2026):** Tintalú en prod costó unos 5,41 USD. De eso, 4,56 USD son alarmas de CloudWatch y el resto, sobre todo, Secrets Manager. Cuadra con el cálculo: 19 alarmas simples más 10 de 2 métricas dan 39 métricas de alarma; quitando las 10 gratuitas quedan 29, a 0,135 USD cada una en sa-east-1 = 3,92 USD. Los 2 secretos a 0,40 USD suman 0,80 USD, y el resto son céntimos de DynamoDB, API Gateway y S3.

---

## 2. Equivalencias en Google Cloud y Azure

| Pieza (AWS) | Google Cloud (southamerica-east1) | Azure (Brazil South) |
|---|---|---|
| API Gateway HTTP API con JWT | **Cloud Run** validando el JWT de Firebase en el código, o **API Gateway** de GCP (2 M de llamadas gratis) | **API Management Consumption** con `validate-jwt` (1 M de llamadas gratis), o validar el JWT en la función |
| Lambda (8 funciones) | **Cloud Run** o **Cloud Run functions** (Node) | **Azure Functions**: Flex Consumption (recomendado), o Consumption de Windows (el de Linux se retira el 2028-09-30) |
| DynamoDB (TTL, GSI, condicionales, transacciones) | **Firestore** Standard: TTL, índices y transacciones; PITR de pago | **Cosmos DB for NoSQL**: TTL por contenedor y *transactional batch* **solo dentro de una misma clave de partición**. Hay que rediseñar las transacciones que cruzan tablas, como la marca `deleted#` junto a `purchases` |
| EventBridge Scheduler y SQS DLQ | **Cloud Scheduler** (3 trabajos gratis) con los reintentos de Cloud Run o Pub/Sub | Timer trigger de Functions, con una cola de Storage como DLQ |
| Secrets Manager | **Secret Manager** (6 versiones gratis) | **Key Vault** |
| S3 + CloudFront (web) | **Firebase Hosting** (10 GB y 360 MB al día gratis) o Cloud Storage con Cloud CDN | **Static Web Apps** gratis (dominio propio y SSL) |
| S3 + CloudFront (packs) | Firebase Hosting o Cloud Storage con Cloud CDN [precio NV] | Static Web Apps o Blob Storage. **Front Door Standard cuesta 35 USD al mes solo de base**, y el CDN clásico se retira el 2027-09-30 |
| CloudWatch y SNS | **Cloud Logging** (50 GiB gratis por proyecto) y **Cloud Monitoring**: las alertas son gratis **hasta el 2027-09-01** y luego cuestan 0,35 USD por métrica | **Azure Monitor:** 10 alertas de métrica gratis y luego 0,10 USD cada una. Log Analytics: 5 GB gratis y luego **4,60 USD por GB en Brazil South** |
| Budgets | Presupuestos de Cloud Billing (gratis) | Cost Management (gratis) |
| Firebase | Se queda igual, en la misma casa | Se queda igual, en Google |

**Lo que cambia por dentro:**

- **En GCP**, todo queda en un solo proveedor (Firebase más el backend). Firestore se parece a DynamoDB en el modelo de transacciones y el TTL.
- **En Azure**, Cosmos DB obliga a rediseñar las transacciones entre tablas, que son el núcleo de la seguridad de F2c. Es el cambio de mayor riesgo de toda la migración.

---

## 3. Coste mensual estimado [E]

Las tres columnas usan los supuestos del §1, con precios oficiales de las regiones sudamericanas y su capa gratuita.

### 3.1 AWS (sa-east-1)

| Partida | Hoy (45 k peticiones) | 10 × (450 k) | 100 × (4,5 M) |
|---|---|---|---|
| API Gateway HTTP (1,59 USD por millón) | 0,07 | 0,72 | 7,16 |
| Lambda arm64 (1 M de peticiones y 400 k GB-s gratis) | 0 | 0 | ~0,70 |
| DynamoDB (0,9375 USD por millón de escrituras, 0,1875 por millón de lecturas, 25 GB gratis, PITR a 0,30 USD por GB) | ~0,2 | ~2,1 | ~20,6 |
| CloudFront (pago por uso: 1 TB y 10 M de peticiones gratis) y S3 | ~0 | ~0 | ~0,1 |
| Secrets Manager (2 × 0,40 USD) | 0,80 | 0,80 | 0,80 |
| Alarmas de CloudWatch (39 métricas, 10 gratis, a 0,135 USD) | 3,92 | 3,92 | 3,92 |
| CloudWatch Logs (5 GB gratis y luego 0,90 USD por GB) | 0 | 0 | ~7,7 |
| **Total tal como está** | **≈ 5** (la factura real: 5,41) | **≈ 7,5** | **≈ 41** |
| **Total tras el ajuste** (≤ 10 alarmas) | **≈ 1** | **≈ 3,5** | **≈ 37** |

### 3.2 Google Cloud (southamerica-east1, Tier 2)

| Partida | Hoy | 10 × | 100 × |
|---|---|---|---|
| Cloud Run (2 M de peticiones, 180 k vCPU-s y 360 k GiB-s gratis; CPU a 0,0000336 USD por vCPU-s) | 0 | 0 | ~3-10 |
| Firestore (cuota gratis diaria de 50 k lecturas y 20 k escrituras; 0,135 USD por 100 k escrituras y 0,045 USD por 100 k lecturas; el TTL y el PITR, sin capa gratis) | 0 | ~2 | ~32 |
| Secret Manager, Scheduler, Logging (dentro de lo gratis) y Firebase Hosting | 0 | 0 | ~0-1 |
| Alertas de Monitoring | 0 hasta el 2027-09 | 0 hasta el 2027-09 | 0 hasta el 2027-09 |
| **Total** | **≈ 0** | **≈ 2** | **≈ 35-43** |
| Desde septiembre de 2027 (unas 30 métricas en alertas × 0,35 USD) | +10 | +10 | +10 |

El 100 × es más caro que en DynamoDB porque las escrituras de Firestore son más caras: 1,35 USD por millón frente a 0,94 USD por millón.

### 3.3 Azure (Brazil South)

| Partida | Hoy | 10 × | 100 × |
|---|---|---|---|
| Functions Flex Consumption (250 k ejecuciones y 100 k GB-s gratis; 0,000037 USD por GB-s y 0,40 USD por millón de ejecuciones) | 0 | ~0-3 | ~10 |
| Cosmos DB con capa gratis (1.000 RU/s y 25 GB, una cuenta por suscripción, rendimiento aprovisionado; el promedio a 100 × es de unas 50 RU/s) [E] | 0 | 0 | 0 |
| API Management Consumption (1 M gratis y luego 0,0425 USD por 10 k), o nada si el JWT se valida en la función | 0 | 0 | 0-15 |
| Static Web Apps (web y packs) y Key Vault | 0 | 0 | ~0 |
| Alertas (29 − 10 gratis) × 0,10 USD | 1,90 | 1,90 | 1,90 |
| Log Analytics (5 GB gratis y luego 4,60 USD por GB) | 0 | 0 | 0-40 (con muestreo, ~0) |
| **Total** | **≈ 2** | **≈ 2-5** | **≈ 12-65** |

**Lectura de las tres tablas:**

- Con el tráfico de hoy y el de 10 ×, las tres nubes cuestan entre 0 y 8 USD al mes; AWS, tras el ajuste, entre 1 y 3,5.
- Con 100 ×, las tres andan entre 35 y 45 USD si se cuidan los logs. Azure podría bajar a ~12 USD gracias a la capa gratis de Cosmos DB, a cambio de rediseñar las transacciones.
- **Ninguna mudanza ahorra más de unos 5 USD al mes** con el tráfico realista de los próximos meses.

---

## 4. Créditos: cuánto cubren y cuánto duran

| Nube | Créditos disponibles | Condiciones | Con Tintalú en ella |
|---|---|---|---|
| **AWS** | **0 USD hoy.** Los 100 USD de la capa gratis se agotaron el 2026-11-01 y los 20 USD de Explore caducaron el 2026-10-21 | **Activate Founders: "up to $5,000", empieza en 1.000 USD**, para startups autofinanciadas. Pide estar en el plan de pago (Paid Tier), una web o perfil de la empresa, haberse fundado en los últimos 10 años, ser anterior a la Serie B y ser nuevo en Activate (los créditos de la capa gratis no son de Activate). Respuesta en 5-10 días hábiles. Si se puede pedir con la factura vencida, y en qué cuenta de la Organización se aplican (la pagadora o la miembro), está [NV]: **conviene pagar primero los 42,81 USD**. Los créditos de Activate pagan **Bedrock, incluidos los modelos de terceros como Claude**. Excluyen el registro de dominios, el Marketplace general, el pago por adelantado de RI y Savings Plans y el soporte Enterprise | Con 1.000 USD y ~1-5 USD al mes, **cubre el backend hasta que caduquen**. La caducidad de Activate suele ser de 1-2 años [NV]. Lo que sobre puede ir a IA en Bedrock |
| **Google Cloud** | **300 USD de la prueba gratis**, 90 días desde el alta | En la prueba no hay GPU, ni Marketplace, ni aumentos de cuota. Al pasar al plan de pago se conserva el crédito restante, pero sigue caducando a los 90 días. **Google for Startups Cloud:** el nivel con créditos ("Grow & Scale", hasta 350.000 USD en 2 años) pide financiación de Pre-Seed a Series A, una fundación de hace 3-5 años o menos, un MVP, un dominio verificado y no haber recibido más de 5.000 USD en créditos. El nivel sin financiación ("Build your prototype") **no da créditos**, solo acceso gratis a Gemini en AI Studio. El antiguo nivel "Start" de 2.000 USD ya no aparece [NV] | Tintalú gastaría ~0-2 USD al mes: **la prueba caducaría casi entera sin usarse.** Google for Startups: Parallext, LLC no tiene financiación, así que hoy no encaja en el nivel con créditos |
| **Azure** | **200 USD** hasta el 2027-03-01, más **4.800 USD** durante **180 días** tras la verificación (en revisión, ~7 días hábiles), en total 5.000 USD | Oferta Azure Sponsorship: 100 % de descuento sobre el precio de pago por uso. Excluye los planes de soporte, los productos de terceros y el Marketplace (Anthropic incluido). Lo no usado se pierde, sin prórrogas. El siguiente hito (25.000 USD, válido dos años) exige requisitos adicionales. Programa: hasta 150.000 USD | Tintalú gastaría ~2-5 USD al mes: de 5.000 USD usaría **unos 30-60 USD antes de que caduquen**. Al terminar el patrocinio, la suscripción pasa a pago por uso |

**Conclusión sobre los créditos:**

- Para alojar el backend, ningún crédito cambia la decisión: el backend cuesta lo mismo que un café al mes.
- El valor real de los créditos está en **la IA** (§5) y en experimentar sin gastar dinero.

---

## 5. Créditos para IA (verificado en la documentación oficial)

### 5.1 Google: ¿pagan Gemini los 300 USD de la prueba? **No.**

- **Vertex AI (Gemini platform):** «The $300 credit can't pay for Gemini platform (formerly … Vertex AI) services … if you sign up for a free trial or upgrade to a paid account on or after November 16, 2026.» La cuenta de facturación de Parallext se creó después de esa fecha, así que **no cubre Gemini en Vertex AI**. Tampoco cubre los modelos de socios.
- **Gemini Developer API / AI Studio:** «The $300 credit can't pay for Gemini API in AI Studio costs.» La página de facturación de AI Studio lo repite: el crédito de la prueba de Google Cloud no se puede usar para el Gemini API ni para AI Studio, y quedan excluidos desde marzo de 2026.
- **Más restricciones:**
  - una cuenta de facturación en prueba no puede usar el nivel de pago de AI Studio sin activar la facturación;
  - el nivel de pago funciona con **Prepay** (mínimo 5 USD), y los créditos de Cloud que sí apliquen solo se descuentan después de haber comprado crédito prepago;
  - los niveles de uso de AI Studio tienen topes mensuales: 250 USD el Tier 1, 2.000 USD el Tier 2 y más en el Tier 3.
- **Lo que sí hay gratis:** el **nivel gratuito del Gemini API**, con límites de uso. Si algún día entra Parallext en Google for Startups, esos créditos sí cubren Gemini y Gemma, pero no los modelos de terceros, como Anthropic.

### 5.2 Azure: ¿pagan los créditos Azure OpenAI y los modelos de Azure AI Foundry? **Sí, los que vende Azure.**

- Política oficial de Microsoft for Startups: «Startup credits apply to Microsoft Foundry models that are sold and billed directly by Azure. Models billed by third‑party providers (including Anthropic), partner services, or available through the Microsoft Marketplace are not eligible.»
- Los «Models sold directly by Azure» incluyen **todos los modelos de Azure OpenAI** (gpt-5, gpt-4.1, la serie o, etc.). **Claude en Foundry no está cubierto**, porque se factura por el Marketplace.
- **Cuotas y acceso:**
  - Azure OpenAI tiene niveles de cuota, del Tier 0 (gratis) al 6. El nivel depende del uso, del historial de pagos y **del tipo de oferta de la suscripción**;
  - el Tier 0 no puede pedir aumentos;
  - algunos modelos piden registro (computer-use-preview, grok-4) o una solicitud de cuota (los GPT más nuevos en algunos niveles);
  - en las suscripciones de prueba o de estudiante no hay Batch.
  - **Qué nivel de cuota recibe una suscripción de patrocinio para startups no está documentado [NV].** Hay reportes no oficiales de 0 TPM en algunas suscripciones de startups. Antes de contar con ello, hay que crear un despliegue y comprobar la cuota en el portal.

### 5.3 ChatGPT y la API de OpenAI (openai.com): **no los cubren los créditos de Azure**

- Los créditos de Azure (Sponsorship) **no pagan** la facturación de platform.openai.com ni las suscripciones de ChatGPT. La oferta excluye «non-Azure products» y «products otherwise sold separately from Microsoft Azure».
- No hay ninguna página oficial que los incluya. Microsoft no tiene una frase que nombre a openai.com en concreto; la exclusión sale de esos términos generales.
- Los antiguos créditos de OpenAI de Founders Hub **ya no se ofrecen**. Esto viene de una respuesta en Microsoft Q&A, no de la documentación [NV].
- Para usar GPT con créditos, la vía es **Azure OpenAI**, con otro endpoint y otra clave que la API de openai.com.

---

## 6. Esfuerzo y riesgo de la migración

| Tarea | GCP | Azure |
|---|---|---|
| Infraestructura como código (hoy 1.913 líneas de CDK y tests de stacks con cdk-nag) | Reescribir en Terraform o Pulumi. CDK no sirve para GCP. **Se pierde validar sin credenciales**: `terraform plan` las necesita (plan §3) | Reescribir en Bicep o Terraform. Bicep valida sin cuenta solo en parte |
| Funciones (3.572 líneas) | Cambiar el adaptador HTTP y la capa de datos (`shared/ddb.ts`, `rateLimit.ts`, `integrity.ts`, `secrets.ts` y las transacciones de `verify-purchase`, `delete-account`, `rewarded-ssv` y `league/service.ts`). La lógica de negocio se conserva | Lo mismo, más **rediseñar las transacciones entre tablas** para que vivan en una sola clave de partición de Cosmos DB, o aceptar compensaciones. Es el mayor riesgo para F2c y Q-IAP-4 |
| Tests (5.865 líneas) | Rehacer los mocks (`aws-sdk-client-mock`) y los tests de stacks | Igual |
| SSV de AdMob | La URL del callback está en la consola de AdMob, por bloque: **se cambia sin sacar app**. La verificación ECDSA no cambia | Igual |
| Cliente Unity | **Hace falta sacar una app nueva:** `BackendSetup.Prod` lleva la URL `execute-api` de AWS compilada. Los builds antiguos seguirán llamando a AWS | Igual |
| Datos | Exportar las 10 tablas (`purchases` es el libro mayor fiscal) e importarlas a Firestore, con una ventana de solo lectura o una doble escritura | A Cosmos DB, con el rediseño de claves |
| Tiempo de inactividad | Casi nulo si se corta por DNS, pero **no hay DNS que cortar**: no existe `api.tintalu.com`. Hace falta una versión puente con un dominio propio, o mantener AWS hasta que mueran los builds viejos, lo que suele llevar meses | Igual |
| Esfuerzo [E] | ~2-4 semanas de agentes, más el despliegue y la prueba del dueño, más una release | ~3-5 semanas, por el rediseño de Cosmos DB |

**Dependencia y operación:**

- **AWS:** hay dependencia de DynamoDB y CDK, pero la lógica está separada en `functions/shared`. Ya está desplegado, probado en el teléfono y con alarmas.
- **GCP:** se concentra todo en un proveedor (Firebase más el backend). Eso simplifica la identidad (sin claves de cuenta de servicio en otra nube; Workload Identity nativo) pero aumenta la dependencia de Google. Firestore también es propietario.
- **Azure:** Cosmos DB es propietario y obliga a un modelo de partición distinto. Front Door es caro si hiciera falta un CDN.
- **La migración no tiene sentido económico:** amortizar 3-4 semanas de trabajo, una release y meses con dos backends a la vez ahorrando unos 0-5 USD al mes es inviable. Solo tendría sentido si hubiera otra razón, como una exigencia legal o un cambio de producto que encaje mejor en Firebase.

**Cómo reducir la dependencia sin mudarse** [P]: dar a la API un dominio propio (`api.tintalu.com`, con `-c domainExtras=api` y DNS en Cloudflare) y usarlo en el próximo build. Así, cualquier mudanza futura sería un cambio de DNS y no una release.

---

## 7. Recomendación

**Quedarse en AWS sa-east-1 y abaratarlo.**

- Es la opción más barata en términos reales: ~1-3,5 USD al mes tras el ajuste.
- No tiene riesgo ni tiempo de inactividad.
- Conserva la validación de la infraestructura sin credenciales que usan los agentes.
- Los créditos de Azure y Google se aprovechan mejor en IA que en mudanzas.

### Plan de pasos

| # | Qué | Quién |
|---|---|---|
| 1 | Pagar la factura de noviembre (42,81 USD) para dejar la cuenta al día | Dueño |
| 2 | **Recortar el CloudWatch:** dejar ≤ 10 alarmas, por ejemplo una alarma de errores agregada para todas las Lambdas, una de throttles agregada para las tablas, Api5xx, la DLQ y la cuota de integridad. Ahorro: ~4 USD al mes | Agentes (`infra/lib/ops-stack.ts` y `api-stack.ts`); despliega el dueño |
| 3 | Pedir **AWS Activate Founders** (desde 1.000 USD) en la cuenta pagadora, con la web de Parallext | Dueño |
| 4 | Usar los **créditos de Azure** (200 USD y, tras la verificación, 4.800 USD durante 180 días) para **Azure OpenAI (GPT)**, por ejemplo para las herramientas de marketing o de traducción. Comprobar antes la cuota del despliegue | Dueño |
| 5 | Google: terminar de **mover el proyecto de Firebase "tintalu"** a la organización parallext.com. Usar la prueba de 300 USD solo para lo que sí cubre (no Gemini); para Gemini, el nivel gratuito o Prepay. Pedir Google for Startups solo si llega una ronda Pre-Seed | Dueño |
| 6 | [P] Dar a la API un dominio propio (`api.tintalu.com`) en el próximo build, para que una mudanza futura no exija una release | Agentes y dueño |
| 7 | Revisar esta decisión si el tráfico pasa de ~100.000 MAU o si cambian los créditos. Para entonces, `api.tintalu.com` haría barata la mudanza | Dueño |

---

## 8. Supuestos y lo que no se verificó

- **Tráfico:** no hay MAU medido en el repositorio. Los escenarios usan los supuestos del plan (§1).
- **Secretos:** el código crea 2 (`infra/lib/api-stack.ts`); `infra/README.md` dice 3 y está desfasado.
- [NV] Si Activate se puede pedir con la factura vencida y en qué cuenta de la Organización se aplica; la caducidad de los créditos de Activate.
- [NV] El precio de Cloud CDN (no se extrajo); el tamaño de la capa gratuita de Log Analytics por cuenta.
- [NV] La cuota de Azure OpenAI de una suscripción de patrocinio para startups.
- [NV] Que una alarma con 2 métricas se cobre como 2 métricas de alarma. La cifra cuadra con la factura real.
- Las capas gratuitas de Cosmos DB y de Firestore valen para una cuenta o base de datos por suscripción o proyecto. Con dev y prod, la de dev pagaría.

---

## 9. Fuentes (consultadas el 2026-12-02)

**AWS**
- Listas de precios oficiales de sa-east-1 (en vigor desde el 2026-11-01): `https://pricing.us-east-1.amazonaws.com/offers/v1.0/aws/{AmazonApiGateway,AWSLambda,AmazonDynamoDB,AWSSecretsManager,AmazonCloudWatch,AmazonS3}/current/sa-east-1/index.csv`
- https://aws.amazon.com/lambda/pricing/ · https://aws.amazon.com/api-gateway/pricing/ · https://aws.amazon.com/secrets-manager/pricing/
- https://aws.amazon.com/cloudfront/pricing/ · https://aws.amazon.com/cloudfront/faqs/ (capa gratis de 1 TB y planes de tarifa plana)
- https://docs.aws.amazon.com/awsaccountbilling/latest/aboutv2/free-tier.html · https://aws.amazon.com/free/free-tier-faqs/
- https://aws.amazon.com/activate/credits/ · https://aws.amazon.com/activate/terms/ · https://aws.amazon.com/awscredits/ · https://startups.aws.com/faq
- https://aws.amazon.com/blogs/startups/aws-activate-credits-now-accepted-for-third-party-models-on-amazon-bedrock/

**Google Cloud y Firebase**
- https://cloud.google.com/run/pricing · https://cloud.google.com/firestore/pricing · https://cloud.google.com/secret-manager/pricing
- https://cloud.google.com/scheduler/pricing · https://cloud.google.com/api-gateway/pricing · https://cloud.google.com/stackdriver/pricing
- https://firebase.google.com/pricing · https://cloud.google.com/identity-platform/pricing
- https://docs.cloud.google.com/free/docs/free-cloud-features (prueba de 300 USD y exclusión de Gemini)
- https://aistudio.google.com/docs/billing (antes ai.google.dev/gemini-api/docs/billing)
- https://startup.google.com/cloud/

**Azure**
- Retail Prices API: https://prices.azure.com/api/retail/prices
- https://azure.microsoft.com/en-us/pricing/details/functions/ · https://learn.microsoft.com/en-us/azure/azure-functions/consumption-plan
- https://azure.microsoft.com/en-us/pricing/details/cosmos-db/serverless/ · https://learn.microsoft.com/en-us/azure/cosmos-db/free-tier
- https://learn.microsoft.com/en-us/azure/cosmos-db/time-to-live · https://learn.microsoft.com/en-us/azure/cosmos-db/transactional-batch
- https://azure.microsoft.com/en-us/pricing/details/api-management/ · https://learn.microsoft.com/en-us/azure/api-management/validate-jwt-policy
- https://azure.microsoft.com/en-us/pricing/details/app-service/static/ · https://learn.microsoft.com/azure/cdn/classic-cdn-retirement-faq
- https://learn.microsoft.com/en-us/startups/microsoft-for-startups/mfs-faqs · https://learn.microsoft.com/en-us/startups/microsoft-for-startups/overview
- https://azure.microsoft.com/en-us/pricing/offers/ms-azr-0036p/ (Azure Sponsorship)
- https://learn.microsoft.com/en-us/startups/build/getting-started/foundry-model-sponsorship-coverage · https://learn.microsoft.com/en-us/startups/build/getting-started/use-startup-credits
- https://learn.microsoft.com/en-us/azure/foundry/foundry-models/concepts/models-sold-directly-by-azure · https://learn.microsoft.com/en-us/azure/foundry/openai/quotas-limits
- https://learn.microsoft.com/en-us/answers/questions/2275712/is-openai-credits-available-as-part-of-startup-ben (no oficial)
