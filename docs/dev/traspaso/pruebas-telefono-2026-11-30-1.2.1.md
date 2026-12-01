# Prueba de la 1.2.1 de Play en el teléfono (2026-11-30)

Prueba de la versión de Play 1.2.1 (10201) en la prueba interna, con la dev de los arreglos para preparar casos.

- **Versión de Play:** `com.parallext.tintalu` 1.2.1 (10201), instalada desde Play Store («Eres verificador interno»), `installerPackageName=com.android.vending`.
  - Unity dice `Min API Level '32'` y `dumpsys` da `minSdk=32`; CLAUDE.md fija minSdk 26. No lo he tocado: se anota (observación 6).
- **Dev:** dos `dev.apk` (`com.amazonfill.dev`, firma de depuración):
  - la de `.claude/worktrees/fix-12-backup` (`695dac06`, con D-072 y la GC del idioma, sin los arreglos de Artesanías ni del toldo), para el paso de actualizar encima;
  - una nueva compilada en esta sesión desde `integracion-fase1-fase2` = `937a9284` (`scripts/unity-build.ps1 -Method Dev -Architecture x86_64` por el semáforo; veredicto del log `[AF.BuildDev] OK: Builds/Android/dev.apk`, 68,6 MB, 22:50). Lleva todos los arreglos de la 1.2.1.
- **Teléfono:** SM-S918B (S23 Ultra), Android 17 (API 37), 1080 × 2316. Por wifi (`192.168.1.6:5555`) toda la prueba; el cable (`R5CW21JE1VR`) también estaba conectado.
- **Registros:** capturas y logcat en `Logs/device/v121/` (fuera de git).
  - `logcat-full.txt`: 22:07-22:50 (se cortó cuando el servidor de `adb` se reinició al cambiar de shell).
  - `logcat-full-2.txt`: desde 22:50 hasta el final.
- **Método:**
  - la de Play se jugó con capturas y toques, con un solver propio sobre los JSON de los niveles (`Assets/_Project/Data/Levels/`) y las posiciones de las cuias medidas en las capturas;
  - la dev, con `AF_LAYOUT`, `AF_STATE` y los extras `af_seeds`, `af_max_level` y `af_fake_store` (la dev instalada por `adb` no tiene precios de Play, así que sin `af_fake_store` no enseña el Mercado: es lo previsto por D-046).
- **Lo que vio la cuenta del teléfono:** las capturas `00-play.png` y `44-play-reinstalar.png` (Play Store) llevan la foto de la cuenta; `43-almacenamiento.png` es de Ajustes de Android. Ninguna lleva el correo ni el nombre. No se comparten fuera de todos modos.

## Resumen

| # | Caso | Resultado |
|---|---|---|
| 1 | Hoja de Play Games: arranque en frío, niveles con intersticiales, vuelta de segundo plano (Play) | **OK** (no salió ninguna hoja de Google sin tocar) con aviso (observación 2) |
| 2a | Copia de Android (D-072) en la de Play: `bmgr backupnow`, desinstalar, reinstalar desde Play | **FALLO** (no hubo copia: `Size quota exceeded`; observación 1) |
| 2b | Copia de Android (D-072) en la dev: edad y consentimiento otra vez, con el progreso intacto | **OK** |
| 2c | Actualizar encima no pregunta nada | **OK** en la dev (`adb install -r` de la 1.2 con D-072 sobre la 1.2.0). **NO PROBADO** en la de Play (no había actualización que forzar) |
| 3a | Artesanías sin saldo: «Te faltan N semillas» con latido, sin cobrar | **OK** (dev) |
| 3b | Saldo del Mercado al comprar o cerrar Artesanías | **OK** (dev, con `af_fake_store`; cerrar con «Cerrar» y con Atrás) |
| 3c | Toldo de palma en la canoa del Mapa | **OK** con matiz (observación 4) |
| 4 | Memoria: cambiar de idioma dos veces (`mono_heap_mib`) | **FALLO leve** (sigue subiendo 16 MiB por cambio; observación 3) |
| 5a | Encargo «Juega el Reto» | **OK** (dev, perfil que empieza el día en el 12) |
| 5b | Encargo «Haz N vertidos» | **NO PROBADO** (el sorteo de hoy no lo ofreció en los perfiles del 12 ni del 45) |
| 6 | Regresión rápida en la de Play | **OK** con aviso: anuncios que se cierran mal (observación 5) |
| 7 | Logcat sin crashes ni excepciones del juego | **OK** |

**Total:** 14 casos (con sus partes): 9 OK, 2 FALLO, 1 FALLO leve, 2 NO PROBADO.

**Lo encontrado, por gravedad:**

| Gravedad | Observación | ¿Bloquea el paso a producción? |
|---|---|---|
| Alta | 1. La copia de Android de la de Play no se hace: `Size quota exceeded` (82 MB de datos) | No bloquea la 1.2.1 (no es peor que la 1.2.0), pero D-072 no se cumple en la de Play: un jugador que reinstala o cambia de teléfono pierde el progreso. Decisión del dueño |
| Media | 2. Play Games falla con `ApiException: 10` en los arranques en frío de la versión de Play | No bloquea (el juego sigue sin Play Games), pero el guardado en la nube y la Liga no se conectan en el arranque. Revisar la consola de Play Games tras la migración de cuenta |
| Media-baja | 5. Los intersticiales de prueba interna (Unity Ads, «Magic Sort» y «Water Sort Puzzle» jugables) no muestran botón de cerrar en más de 2 minutos | No bloquea; hay que mirarlo en la consola de AdMob/Unity Ads |
| Baja | 3. El montón de Mono sigue subiendo 16 MiB por cambio de idioma | No |
| Baja | 4. El delfín acompañante se posa sobre el toldo | No |
| Baja | 6. minSdk 32 en la 1.2.1 de Play (CLAUDE.md dice 26) | No sé si es a propósito: pregunta |

## Detalle

### 1. Hoja de Play Games (versión de Play)

- **Instalación:** Play Store › «Instalar» (no estaba instalada). `versionCode=10201`, `versionName=1.2.1`.
- **Arranque en frío** (`am start -W`: `TotalTime` 394 ms; luego 257 ms): intro, «¿Cuántos años tienes?» › «18 o más», «Tu privacidad» › «Rechazar todo», nivel 1 con la mano (`01-arranque.png` a `03-nivel1.png`).
- **Niveles jugados:** tutorial 1-10 (Bitácora con «+60», Mapa con el viaje de Santarém), 11 (banner del mundo 2), y con el perfil restaurado por Play Games (observación 2) los niveles 68-77, con Matapi y Hoja.
- **Anuncios vistos** (todos de producción, «bloques de producción»):
  1. 22:18:25, recompensado de Unity Ads (cosecha doble del 11; jugable «Magic Sort»);
  2. 22:25:10, intersticial de Unity Ads tras el 68 («Water Sort Puzzle»);
  3. 22:32:30, intersticial de Unity Ads tras el 71 («Magic Sort»);
  4. 22:37:52, intersticial de AdMob tras el 73 («Wool Connect»; «Skip» lo cerró, el segundo toque abrió la hoja de Play del anunciante, cerrada con Atrás sin instalar nada);
  5. 22:41:49, intersticial de AdMob tras el 76 (Farfetch).
- **Vuelta de segundo plano:** Inicio de Android con el anuncio y con el nivel (22:21:54, 22:28, 22:34, 22:42 con 30 s fuera, 22:48): el juego vuelve donde estaba.
- **Hoja de Play Games:** **no salió** «Selecciona un perfil de Play Games» ni ninguna otra ventana de Google sin tocar nada en toda la sesión. En logcat no hay `GamesResolutionActivity` ni `signinflow.SignInActivity` (0 apariciones en los dos logcat). Las únicas actividades que arrancó el juego son las de los anuncios.
- **Pero** ver la observación 2: Play Games no se conecta en el arranque y, durante el primer anuncio, GMS registró `shouldShowWelcomePopup` true (la tarjeta «Bienvenido» de Play Games). Si salió, lo tapó el anuncio: no la vi en ninguna captura.

### 2. Copia de seguridad (D-072)

**En la de Play (FALLO; observación 1):**

- Con el perfil jugado (nivel 77, 3.540 semillas), `adb shell bmgr backupnow com.parallext.tintalu` dio:
  `Package com.parallext.tintalu with result: Size quota exceeded`.
- Ajustes de Android › Tintalú › Almacenamiento: aplicación 121 MB, **datos 82,51 MB**, caché 15,93 MB (`43-almacenamiento.png`).
- `adb uninstall com.parallext.tintalu` y reinstalación desde Play (22:47:41): `restoreAtInstall pkg=com.parallext.tintalu token=1e restoreSet=0`, es decir, sin copia que restaurar.
- Al abrir: edad, consentimiento y **nivel 1 con 0 semillas** (`45-reinstalada.png`, `46-tras-consent.png`). El progreso se perdió.
- La edad y el consentimiento sí salen (como en una instalación nueva), pero no por D-072: por no haber copia.

**En la dev (OK):**

1. Dev 1.2.0 instalada desde las 15:07 (perfil del nivel 452, 6.330 semillas).
2. **Actualizar encima:** `adb install -r` del `dev.apk` de `fix-12-backup` (con D-072). Al abrir, **no pregunta nada**: sigue en el 452 con 6.330 semillas (`51-dev-actualizada.png`) y `consent` sale con `step` done. OK.
3. `bmgr backupnow com.amazonfill.dev`: `Success` (21,6 MB, cerca del tope de 25 MB).
4. `adb uninstall com.amazonfill.dev` y `adb install` del `dev.apk` nuevo (`937a9284`): `restoreAtInstall ... restoreSet=394d7152c2405198` (hubo restauración).
5. Al abrir: **«¿Cuántos años tienes?» otra vez** (`52-dev-restaurada.png`); `consent` pasa por `age` (con `age_band` null), `choices` y `done`.
6. Tras «18 o más» y «Rechazar todo»: **nivel 452 y 6.330 semillas**, con sus cuias, el Aguapé y la Piraña (`54-dev-tras-restaurar.png`). Progreso y semillas intactos. OK.
- **Sin probar en la de Play:** actualizar encima (no había versión nueva que instalar) y la restauración (por la cuota).

### 3. Arreglos de la 1.2.1 (dev `937a9284`)

**Artesanías sin saldo** (perfil limpio, `af_max_level` 12, `af_seeds` 2000, `af_fake_store`):

- Los seis precios en gris (`67-artesanias-sin-saldo.png`).
- Tocar «2.500» (farol): sale en rojo **«Te faltan 500 semillas»** bajo el saldo y el panel se mueve (el latido) (`68-falta-semillas.png`). Tocar «6.000»: **«Te faltan 4.000 semillas»** (`69-tapa-tallada-sin.png`).
- El saldo sigue en 2.000: no cobra. OK.

**Saldo del Mercado** (`af_seeds` 30000):

- Comprar el toldo (5.000): el panel dice 25.000 y «Puesta» (`71-toldo-comprado.png`). «Cerrar»: la píldora del Mercado dice **25.000** (`72-mercado-tras-compra.png`). OK.
- Comprar el farol (2.500) y cerrar **con Atrás**: la píldora dice **22.500** (`73-mercado-tras-atras.png`). OK.
- No se pulsó ningún precio en COP (tienda simulada o no).

**Toldo de palma en la canoa** (perfil restaurado del 452, toldo puesto; Mapa, `63-mapa-toldo.png` y el recorte `64-zoom-toldo.png`):

- Dos varas de madera que bajan hasta la borda, una delante y otra detrás de Capi, y una techumbre verde de hojas con el borde dentado.
- La techumbre queda por encima de la cabeza de Capi, sin taparla. Se lee como un toldo. OK.
- Matiz (observación 4): el delfín rosado del acompañante se dibuja encima de la techumbre.

### 4. Memoria (dev `937a9284`)

`AF_PERF mem` en el inicio (`at` lobby), mismo proceso, perfil limpio:

| Momento | `mono_used_mib` | `mono_heap_mib` | `sys_mib` |
|---|---|---|---|
| Arranque (22:59:34) | 42,8 | 43,8 | 455,6 |
| Tras pasar a inglés (23:01:09) | 41,4 | 60,0 | 554,9 |
| Tras pasar a portugués (23:01:42) | 58,4 | 76,0 | 581,7 |
| Tras volver a Automático (23:02:10) | 80,1 | 92,2 | 610,5 |

- Antes (1.2.0): 68 → 100 → 116 MiB (+32 y +16). Ahora: +16,2, +16,0 y +16,2 MiB por cambio, y `mono_used_mib` también sube en los dos últimos.
- Mejora el primer salto, pero no lo corta: cada cambio deja unos 16 MiB (observación 3).

### 5. Encargos sin probar (dev)

- **Perfil del 12** (`af_max_level` 12, día empezado en el 12): «Sella 12 cuias», «Gana 2 niveles», **«Juega el Reto del río»** (`79-encargos.png`).
  - Se jugó el Reto del 30 de noviembre (`d1_n0333`, banda 1) en 23 vertidos con el solver: +60 (`81-reto-fin.png`).
  - Encargos: **«Juega el Reto del río» 1/1** con el botón verde, y «Sella 12 cuias» sigue en 0/12 (el Reto no suma sellos, como debe) (`82-encargos-tras-reto.png`).
  - Cobrado: el saldo pasa de 22.560 a 22.580 y el botón dice «Sellado» (`83-encargo-reto-cobrado.png`). OK.
- **Perfil del 45** (`af_max_level` 45): «Sella 15 cuias», «Gana 3 niveles» y «Juega el Reto del río» (`84-encargos-45.png`).
- **«Haz N vertidos»:** no salió en ninguno de los dos sorteos de hoy. NO PROBADO.
- El pre-prompt de avisos salió tras el Reto; se eligió «Ahora no».

### 6. Regresión rápida (versión de Play)

- **Tutorial** 1-10 dos veces (antes y después de reinstalar): todos con «¡Perfecto!», la mano del tutorial en el 1, la Canasta en el 10.
- **Bitácora:** se abre sola tras el 10, «+60» elegido (`24-bitacora-sello.png`, `25-tras-bitacora.png`).
- **Mapa:** viaje del 10 a Santarém tras la Bitácora (`26-mapa.png`).
- **Liga:** tras volver del primer anuncio salió «¡Llegó la Liga del río!» (`37-vuelta.png`); «Luego». En el inicio, la tarjeta «Liga · Nueva» (`38-inicio-nube.png`). La Liga está encendida en la de Play (Remote Config).
- **Perfil de Play Games:** tras la vuelta, el inicio enseñaba «Jugar · Nivel 68» con 2.670 semillas: el guardado en la nube de otra instalación de esta cuenta se fusionó (22:22:00-22:22:01: `ReadBinaryData` y `CommitUpdate`). No es un fallo: es la nube de Play Games de la cuenta del teléfono.
- **Niveles 68-77:** Matapi (69, 72, 78), Hoja (72, 74), cuia alta (71, 75, 78) y cuia chica (71, 75): todos ganados con «¡Perfecto!», salvo el 78, que mi solver no terminó (no modela bien el Matapi con la cuia de 5; el juego aceptó los toques como debe).
- **Crecida:** 7/10 → 10/10 en el 71 y vuelta a 1/10 con «+300» en el 72 (`n68-fin.png` a `n72-fin.png`).
- **Comodines:** bandeja con Deshacer, +1 cuia, Pista y Barajar (300) y sus contadores (`n68-ini.png`). No se gastó ninguno.
- **Mercado (Play):** el botón «Mercado» del inicio sale con precios de Play. No se abrió en la de Play para no pulsar nada de pago; el Mercado y Artesanías se probaron en la dev.
- **Ajustes, idioma y Atrás:** en la dev (Ajustes en inglés, `75-en.png`; Atrás en la pausa, el Mercado y Artesanías).
- **Anuncios:** se mostraron sin cuelgues ni cierres del juego; ver la observación 5 por los que no se dejan cerrar.
- **Reto en la de Play:** NO PROBADO (la tarjeta del Reto sale en el inicio, «Reto del río · 30 nov · Jugar»).

### 7. Logcat

Revisados `logcat-full.txt` y `logcat-full-2.txt`:

- Ningún `FATAL EXCEPTION`, `Fatal signal` ni `ANR` del juego. El único `FATAL EXCEPTION` es de `UiAutomation` (22:26:25), el `uiautomator dump` que usé yo.
- `E Unity` solo con lo conocido: `DebugAppCheckProviderFactory not found` (el release no lleva la clase de depuración, a propósito: D-033 punto 9).
- Play Games: `Authentication failed - ApiException: 10` en cada arranque en frío, también en la de Play (observación 2).

## Observaciones

1. **La copia de Android de la versión de Play no se hace: `Size quota exceeded`.**
   - **Pasos:** jugar con la de Play, `adb shell bmgr backupnow com.parallext.tintalu`, desinstalar y reinstalar desde Play.
   - **Esperado (D-072):** el progreso y la cartera vuelven; la edad y el consentimiento se preguntan otra vez.
   - **Visto:** `bmgr` dice `Size quota exceeded`; la reinstalación no restaura nada (`restoreSet=0`) y el juego empieza en el nivel 1 con 0 semillas.
   - **Causa probable:** la copia automática tiene un tope de 25 MB por app, y los datos de la de Play ocupan 82,5 MB (Ajustes de Android). La dev ocupaba 12,9 MB (`run-as`: `no_backup` 8,4 MB, `cache` 3,6 MB, `app_webview` 0,3 MB) y su copia fue de 21,6 MB, ya cerca del tope. En la de Play, con anuncios de producción y Firebase, crecen las cachés de WebView y de los anuncios. `AfBackupRules` excluye solo dos `shared_prefs`; no excluye `app_webview`, `files/UnityAdsCache`, `files/unityAdsDatastore` ni otras cachés de los SDK (no pude listar los archivos de la de Play: no es depurable).
   - **Consecuencia:** en la práctica, la copia de Android no sirve para la versión de Play con esta configuración: quien reinstala o cambia de teléfono sin Play Games pierde todo.
   - **Gravedad:** alta para D-072, aunque no es una regresión. Propuesta, para que la decida el dueño: excluir de las reglas de la copia las carpetas de WebView y de los SDK de anuncios (o incluir solo el perfil y `PlayerPrefs`), y comprobar el tamaño en una build de release.
2. **Play Games falla con `ApiException: 10` en el arranque en frío de la versión de Play.**
   - **Visto:** `*** [Play Games Plugin 2.1.0] ERROR: Authentication failed - com.google.android.gms.common.api.ApiException: 10` en los arranques de la de Play (22:08:51, 22:43:19, 22:48:19, 22:48:45). El 10 es `DEVELOPER_ERROR`: lo normal cuando la huella de la firma no está en la consola de Play Games.
   - **Pero** a las 22:18:25, al abrirse el primer anuncio, GMS sí dio la sesión (`GamesConnectSignInOp ... Returning SUCCESS`, `Successfully found player`) y a las 22:22:00 el juego leyó y escribió la partida de la nube (`ReadBinaryData`, `CommitUpdate`), y el perfil saltó al nivel 68. Así que la configuración funciona a veces: puede ser que el primer intento silencioso falle y un reintento posterior sí entre.
   - A la vez, GMS anotó `returning true for shouldShowWelcomePopup` (22:18:27): la tarjeta de bienvenida de Play Games. Si salió, quedó debajo del anuncio y no la vi.
   - **Ninguna hoja de selección de perfil salió sola** en toda la prueba (observación 2 de la 1.2.0: no se repite en la de Play).
   - **Gravedad:** media. Revisar en la consola de Play Games (tras la migración a la cuenta de Parallext Studio, `docs/dev/migracion-cuenta-play.md`) que la credencial OAuth de Android tiene la huella SHA-1 de la clave de firma de apps de Play.
3. **El montón de Mono sigue subiendo con cada cambio de idioma.**
   - Con la GC antes de reconstruir (`c09baedb`): 43,8 → 60,0 → 76,0 → 92,2 MiB en tres cambios; `mono_used_mib` también sube (41,4 → 58,4 → 80,1), así que no parece solo montón sin devolver: algo de la UI anterior se queda vivo.
   - **Gravedad:** baja (pocos jugadores cambian de idioma varias veces seguidas), pero el arreglo no lo resuelve.
4. **El delfín acompañante se pinta sobre el toldo de palma** (`64-zoom-toldo.png`). El toldo se lee bien; el delfín queda encima de la techumbre. Gravedad baja, de arte.
5. **Intersticiales de Unity Ads que no se dejan cerrar.**
   - Tres anuncios jugables de Unity Ads (22:18, 22:25 y 22:32; «Magic Sort» y «Water Sort Puzzle») estuvieron más de 2 minutos sin botón de cerrar: `uiautomator` solo encontraba «Abrir tienda» y «Privacy». Atrás no hace nada. Salí con Inicio de Android y al volver el juego seguía (`37-vuelta.png`, `n69-vuelta.png`, `n72-vuelta.png`), con el nivel siguiente en pantalla.
   - Los de AdMob sí tenían «Skip» (el segundo, una tarjeta final con «Instalar»; su «Skip» abrió la hoja de Play del anunciante, que cerré con Atrás).
   - En el recompensado (22:18) no supe si dio la recompensa: el saldo no cambió de forma visible antes de la nube.
   - **Gravedad:** media-baja. Puede ser el formato jugable, que pide interactuar para que salga la X; hay que mirarlo en la mediación (Unity Ads dentro de AdMob) y en el tope de duración de los intersticiales.
   - Además: son anuncios de juegos de ordenar agua (la competencia directa). Se puede bloquear la categoría o esas apps en AdMob.
6. **minSdk 32 en la 1.2.1 de Play.** `dumpsys` da `minSdk=32` y Unity, `Min API Level '32'`. CLAUDE.md y `ProjectSetup` dicen 26. No encontré la decisión en `docs/dev/decisiones.md` con `grep`; si es a propósito (por ejemplo, por un SDK), hay que anotarlo en CLAUDE.md; si no, deja fuera a Android 8-11.

## Lo que se cambió en el teléfono

- **Instalada** la versión de Play `com.parallext.tintalu` 1.2.1 desde Play Store, **desinstalada** (`adb uninstall`) y **reinstalada** desde Play. Queda instalada con un perfil nuevo: tutorial 1-10 jugado otra vez (250 semillas, Bitácora abierta tras el 10), «18 o más» y «Rechazar todo».
- La copia de Android de la de Play se intentó (`bmgr backupnow`): no se subió nada (cuota).
- **Dev:** actualizada a la 1.2 con D-072 (`fix-12-backup`), copiada con `bmgr backupnow` (sube a la copia de Google de la cuenta del teléfono), desinstalada e instalada la nueva (`937a9284`). Luego `pm clear` dos veces para perfiles limpios. Queda con un perfil del nivel 46, 0 semillas, idioma Automático.
- Ninguna compra con dinero real, nada enviado, ninguna sesión iniciada, ningún permiso nuevo concedido. El pre-prompt de avisos de la dev se respondió «Ahora no».
- Se tocaron anuncios de producción: en uno de AdMob, «Skip» abrió la hoja de Play del anunciante (cerrada con Atrás). Esos toques pueden contar como clics en AdMob.

## Sin probar

- «Haz N vertidos» (el sorteo de hoy no lo ofreció).
- Actualizar la de Play encima de otra versión de Play, y la restauración de la copia en la de Play (por la cuota).
- El Reto, el Mercado y los Ajustes dentro de la versión de Play (se probaron en la dev).
