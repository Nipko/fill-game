# Encargo al equipo Mac: primer build de Tintalú en TestFlight (2026-12-04)

Lo escribió el integrador (escritorio) a petición del dueño. Antes de empezar, lee `CLAUDE.md`, `docs/dev/traspaso/mac-ios.md` y `docs/dev/traspaso/mac-estado.md`. Este encargo abre la fase **M5a** de `mac-ios.md` §4: TestFlight solo para el dueño, **sin enviar a revisión**.

## 1. Lo que ya está hecho (2026-12-04)

**En la cuenta de Apple Developer, que es de Parallext, LLC** (Team ID **LXFD7Q74VX**):
- La membresía está activa.
- El acuerdo de apps gratuitas está activo.
- El de apps de pago está pendiente: espera el formulario fiscal (W-8BEN; el caso está con Finanzas de Apple). TestFlight **no** lo necesita.
- El cumplimiento de la DSA está activo.
- El App ID `com.parallext.tintalu` está registrado con las capacidades por defecto.

**En App Store Connect:**
- Existe la app **«Tintalú»**: Apple ID 6843205209, SKU `tintalu-ios`, idioma principal es-MX.
- El vendedor que se ve es «Parallext Studio».

**En el código**, en `integracion-fase1-fase2`, está integrado todo M1, M2 y M3 (StoreKit 2, anuncios, ATT, Firebase y lo demás). Pero `BuildIos.ExportXcode` **solo exporta Development** con `com.amazonfill.dev`. No existe todavía un export de release.

## 2. Lo que prepara el dueño (los agentes no tocan cuentas ni secretos)

1. **Xcode › Settings › Accounts:** añadir el Apple ID **nir@parallext.com** y comprobar que aparece el equipo **Parallext, LLC (LXFD7Q74VX)**.
2. **Firebase de prod:** registrar la app de iOS `com.parallext.tintalu` en el proyecto `tintalu`.
   - Descargar su `GoogleService-Info.plist` y dejarlo en la Mac.
   - La ruta la propones tú; mientras tanto el de dev sigue en `Assets/_LocalSecrets/`.
   - Los agentes ni lo listan ni lo leen (regla dura 5).
3. **AdMob, cuenta de Parallext, LLC (D-073):** crear la app de iOS «Tintalú», sin publicar todavía, con sus bloques.
   - El App ID de iOS y los bloques **no son secretos**: van en el código, como los de Android (`anuncios-admob.md` §2).
4. **iPhone:** instalar **TestFlight** desde el App Store, con la misma cuenta de Apple con la que el dueño entra en App Store Connect.

## 3. Tareas del agente (rama `mac/m5a-testflight` desde `origin/integracion-fase1-fase2`)

1. **Export de release:** añadir `BuildIos.ExportXcodeRelease`, sin `Development` y con el `-afRehearsal` de Android si sirve.
   - **Bundle ID:** de `-afApplicationId` o de la variable `AF_RELEASE_APPLICATION_ID`, como `BuildRelease.cs` en Android.
   - **Regla dura 6:** `com.parallext.tintalu` nunca se escribe en el código. Sin ese valor, el build falla.
   - **Guarda:** que `com.amazonfill.dev` no llegue nunca a un build de release.
2. **Número de build** (`CFBundleVersion`): crece en cada subida. La versión visible (`CFBundleShortVersionString`) es la de Android.
3. **App ID real de AdMob para iOS y bloques de iOS:** los da el dueño (paso 2.3). La guarda de `BuildIos` ya impide un release con el App ID de ejemplo.
4. **Firebase de prod en release:** que `FirebaseBoot` exija el App ID y el proyecto `tintalu` en release, como en Android. También **App Attest**: añadir la capacidad `com.apple.developer.devicecheck.appattest-environment = production` a los entitlements del proyecto exportado.
5. **Requisitos para que Apple acepte la subida:**
   - `ITSAppUsesNonExemptEncryption = NO`: el juego solo usa HTTPS, que está exento. Confírmalo y anótalo con [P].
   - El `PrivacyInfo.xcprivacy` de la app, con las *required reason APIs* que use el código propio. Los SDK traen el suyo.
   - El icono de 1024 px sin canal alfa.
6. **Firma y subida:** Xcode, *Archive*, firma automática con el equipo LXFD7Q74VX y *Distribute App › App Store Connect › Upload*.
   - Lo puede lanzar el agente con `xcodebuild archive` y `-exportArchive` (`destination: upload`), usando la sesión de Xcode del dueño.
   - Si Xcode pide credenciales, las pone el dueño.
   - Sin clave `.p8` por ahora: queda para el CI.
7. **TestFlight interno:**
   - Cuando el build salga de «Processing», crear un grupo interno «Solo dueño», con el dueño como único probador.
   - Responder a la pregunta de cifrado si Apple la hace.
   - El dueño instala el build desde la app TestFlight.
8. **Prueba en el iPhone desde TestFlight:**
   - niveles 1-10, Mapa e inicio;
   - consentimiento y edad;
   - anuncios en modo de prueba (dispositivo de prueba de AdMob);
   - Firebase de prod (Analytics y Crashlytics);
   - las compras se muestran como «no disponibles» o *sandbox* sin cobrar, porque el acuerdo de pago no está activo.
   - Las capturas van en `Logs/device-ios/`.

**Lo que no se toca:** Android ni sus tests, el envío a revisión y la publicación (solo el dueño). Tampoco las claves `.p8`, los certificados exportados ni ningún secreto en el repositorio.

## 4. Cómo entregas

- **Rama:** `mac/m5a-testflight`, empujada sin force.
- **Estado:** en `mac-estado.md`, con una entrada «M5a» que lleve los comandos y sus resultados exactos (EditMode y PlayMode en la Mac, el export, el archive y la subida).
- **Enganches para el integrador**, al final de esa entrada: qué fusionar, qué valores públicos hay que llevar a `anuncios-admob.md` y a `firebase-cliente.md`, y qué decisiones van a `decisiones.md` (D-067).

## 5. Frase para pegar en Claude Code de la Mac

> Haz `git fetch` y lee `docs/dev/traspaso/mac-testflight.md` entero (con `CLAUDE.md`, `mac-ios.md` y `mac-estado.md`). Eres el equipo Mac: lleva el primer build de Tintalú a TestFlight solo para el dueño (M5a), en la rama `mac/m5a-testflight` desde `origin/integracion-fase1-fase2`. Aplica las recomendadas salvo lo que dependa del dueño, pídele lo de §2 cuando lo necesites y anota el avance en `mac-estado.md`.
