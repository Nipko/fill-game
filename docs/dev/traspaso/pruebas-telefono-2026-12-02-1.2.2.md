# Prueba de la 1.2.2 de Play en el teléfono (2026-12-02)

Prueba de la versión de Play 1.2.2 (10202) de la prueba interna, actualizada desde Play Store encima de la 1.2.1 (10201).

- **Versión:** `com.parallext.tintalu` 1.2.2 (10202), `installerPackageName=com.android.vending`, `lastUpdateTime=2026-12-02 02:17:25`. `dumpsys` sigue dando `minSdk=32` (observación 6 de la 1.2.1, sin cambios).
- **Teléfono:** `getprop ro.product.model` dice **SM-S918B** (S23 Ultra), Android 17 (API 37), 1080 × 2316; el encargo decía SM-S938B, pero es el mismo `R5CW21JE1VR`. Por cable (`adb -s R5CW21JE1VR`) toda la prueba, sin cortes.
- **Registros:** capturas, `meminfo`, `dumpsys backup`, salida de `bmgr`, el APK de Play bajado del teléfono y logcat en `Logs/device/v122/` (fuera de git). `logcat-full.txt` va de 02:16 a 02:40.
- **Método:** el de la hoja de la 1.2.1: Play Store con `market://details?id=com.parallext.tintalu` (con `-p com.android.vending` para saltar el selector «Abrir con» de Samsung), toques con `adb shell input tap` sobre las capturas, niveles resueltos a mano a partir de la captura, `dumpsys meminfo` para la memoria (la de Play no escribe `AF_PERF`).
- **Cuenta del teléfono:** `01-play.png` (Play Store) lleva la foto de la cuenta. No se comparte fuera.

## Resumen

| # | Caso | Resultado |
|---|---|---|
| 1 | Actualizar a 10202 desde Play | **OK** (y actualizar encima no pregunta nada: perfil intacto) |
| 2 | Arranque y juego básico (niveles 11 y 12), sin crash | **OK** |
| 3 | Mapa del río: el guía sobre el toldo sin taparlo | **NO PROBADO** el toldo (el perfil de Play no lo tiene); el guía no pisa la canoa ni a Capi. Aparte, **rótulos que se pisan** en el Mapa (observación 2) |
| 4 | Memoria al cambiar de idioma | **OK** (TOTAL PSS plano: 481 → 490 MB en 7 cambios) |
| 5a | Copia de Android: `bmgr backupnow` | **FALLO** (el transporte de Google rechaza el paquete; observación 1) |
| 5b | Desinstalar, reinstalar desde Play y restaurar | **NO PROBADO** (sin copia no hay nada que restaurar; se dejó el perfil para repetir el 5a) |
| 6 | Play Games y otros errores | Play Games: `ApiException: 10` (conocido). Sin crashes. Avisos menores (observación 3) |

## Detalle

### 1. Actualizar desde Play

- Antes: 1.2.1 (10201), perfil del 2026-11-30 (tutorial jugado, nivel 11, 250 semillas, idioma Automático).
- Play Store mostraba «Desinstalar» y «Actualizar» con «Eres verificador interno» (`01-play.png`). «Actualizar» a las 02:17; a los ~20 s, `versionCode=10202`, `versionName=1.2.2`.
- **Arranque tras actualizar** (`am start -W`: `TotalTime` 295 ms): se abrió directamente en el Mapa (donde se quedó la 1.2.1, `02-arranque.png`) y luego el inicio con «Jugar · Nivel 11» y **250 semillas** (`04-inicio.png`). **No preguntó edad ni consentimiento.** OK (el caso 2c de la 1.2.1 que quedó sin probar en la de Play).

### 2. Arranque y juego básico

- **Nivel 11:** banner «Mundo 2: Tapajós» (se cierra con un toque), 8 cuias, 16 vertidos sin comodines: «¡Perfecto!», Cosecha +20, Canasta 1/10 (`07-n11-tablero.png`, `08-n11-fin.png`).
- Al pulsar «Siguiente» salió el pre-prompt de avisos («¿Te avisamos…?»): **«Ahora no»** (`09-n12.png`).
- **Nivel 12:** una cuia con los símbolos de fruta (agua, pata, piña), 18 vertidos sin comodines: ganado, 290 semillas, Canasta 2/10 (`10-n12.png`). Salió la oferta «Mochila de inicio» (COP 1.900): **«Ahora no»**, sin pulsar el precio (`11-n12-fin.png`, `12-tras-mochila.png`).
- No salió ningún intersticial tras el 11 ni el 12.
- **Logcat:** 0 `FATAL EXCEPTION`, 0 `Fatal signal`, 0 `ANR` en toda la sesión; `E/Unity` solo con el conocido `DebugAppCheckProviderFactory not found` (D-033 punto 9). Las líneas `[AF.` son las del arranque (`curva 2 desde el 1: 400 niveles…`, `[AF.Ads] proveedor: google (bloques de produccion)`).

### 3. Mapa del río

- `16-mapa.png` y `19-mapa-quieto.png` (vista Mundo, tras el 12), recorte `17-zoom-canoa-mapa.png`; también `02-arranque.png` y `03-zoom-canoa.png` (vista Cuenca).
- **El perfil de Play no tiene el toldo de palma** (cuesta 5.000 semillas y hay 290; no se compra nada), así que el arreglo del guía sobre el toldo **no se pudo ver** en la de Play. Hace falta la dev con `af_seeds`/`af_fake_store` o un perfil con el toldo.
- Lo que sí se ve: el guía (el delfín rosado) va **encima y separado** de la canoa, sin tocar a Capi ni la borda; Capi rema con la bandera de Brasil a un lado. Igual en el inicio (`15-inicio-es-final.png`): el delfín nada junto a la popa, sin taparla.
- **Visto de paso (observación 2):** en la vista Mundo, la placa «Premio del mundo · faltan 28» se pisa con la de «Alter do Chão · faltan 8 niveles» (`18-zoom-rotulos.png`). Sigue igual con el Mapa quieto.

### 4. Memoria al cambiar de idioma

`dumpsys meminfo com.parallext.tintalu` en el inicio, ~12 s después de cerrar Ajustes, mismo proceso (pid 8308). Archivos `mem-*.txt`.

| Momento | Hora | TOTAL PSS (KB) | Graphics (KB) | Native Heap (KB) |
|---|---|---|---|---|
| Inicio recién arrancado (antes de jugar) | 02:20 | 463.459 | 106.080 | 31.540 |
| Inicio tras jugar el 11 y el 12 (español, base) | 02:24 | 481.102 | 120.992 | 30.680 |
| → English | 02:25:10 | 486.773 | 118.392 | 31.848 |
| → Português | 02:25:29 | 487.478 | 118.352 | 32.108 |
| → Español | 02:25:48 | 489.387 | 118.332 | 32.424 |
| → English | 02:26:07 | 487.958 | 118.352 | 32.492 |
| → Português | 02:26:26 | 490.475 | 118.352 | 33.028 |
| → Español | 02:26:45 | 489.576 | 118.332 | 33.220 |
| → Automático | 02:27 | 487.970 | — | — |

- De la base al último cambio: **+6,9 MB en 7 cambios** (+1 MB de media) y baja en varios pasos (487,9 tras el cuarto, 488,0 al final). No hay subida acumulada.
- En la 1.2.1 (dev, `AF_PERF`) el montón de Mono subía 16 MiB por cambio y `sys_mib` 455 → 555 → 582 → 611 (+155 MB en tres cambios). No es la misma métrica (aquí PSS de la de Play), pero el salto por cambio ya no aparece. OK.
- Cada cambio de idioma reconstruye la escena: el log repite `[AF.GameBootstrap] curva 2…` y `[AF.Ads] proveedor…` una vez por cambio.
- El idioma quedó otra vez en **Automático**.

### 5. Copia y restauración (D-072)

**Progreso antes de copiar:** nivel 13 («Jugar · Nivel 13»), **290 semillas**, Canasta de Alter do Chão 2/10, Bitácora con «¡Premio de hoy!», idioma Automático, avisos «Ahora no».

**Reglas del APK de Play (OK):** bajé `base.apk` y `split_config.arm64_v8a.apk` del teléfono (`Logs/device/v122/apk/`) y pasé `ci/check-manifest.ps1 base.apk -Mode release`. La copia lleva la lista blanca: `cloud-backup/include` de `profile.json` y `profile.bak` (dominios `external` y `file`) y `sharedpref com.parallext.tintalu.v2.playerprefs.xml`. (La compuerta da FALLO por `minSdk=32` y, porque el `base.apk` partido no lleva las `.so`, por las ABI e IL2CPP: esas dos son del formato partido, no de la build.)

**Datos de la app** (`dumpsys diskstats`, puede ir algo atrasado): app 124,5 MB, datos 50,6 MB, caché 9,7 MB.

**`bmgr` (FALLO):** `bmgr enabled` dice «Backup Manager currently enabled»; transporte activo `com.google.android.gms/.backup.BackupTransportService`. No se cambió ningún ajuste.

| Hora | Comando | Resultado |
|---|---|---|
| 02:29:51 | `bmgr backupnow com.parallext.tintalu` (juego en primer plano) | `Transport rejected package because it wasn't able to process it at the time` |
| 02:30:11 | igual, tras `am force-stop` | `Backup is not allowed` (la app parada no es elegible: esperado) |
| 02:30:39 | igual, tras abrir y mandar a segundo plano | `Transport rejected package…` |
| ~02:35 | igual, 4 min después | `Transport rejected package…` |
| ~02:38 | `bmgr backupnow --non-incremental com.parallext.tintalu` | `Transport rejected package…` |

- En logcat (`PFTBT`/`GmsBackupTransport`), GMS rechaza **antes de leer ningún dato**: `Attempt to do full backup on com.parallext.tintalu` → `Using non-Folsom encrypted processor` → `Transport rejected backup of com.parallext.tintalu, skipping`, en ~50 ms. No dice `Size quota exceeded` ni da ningún tamaño.
- **Control:** `bmgr backupnow com.amazonfill.dev` (la dev vieja que hay en el teléfono, sin la lista blanca) a la misma hora: `Success`, 21.711.360 bytes. El transporte de Google funciona; el rechazo es solo de `com.parallext.tintalu`.
- `dumpsys backup` (`dumpsys-backup.txt`): `com.parallext.tintalu` está en la cola de copias completas, sin copia hecha.
- **Desinstalar y reinstalar: NO PROBADO.** Sin ninguna copia aceptada, la reinstalación no tiene nada que restaurar (el resultado sería el de la 1.2.1: nivel 1, `restoreSet=0`) y se perdería el perfil que sirve para repetir el `backupnow`. Lo dejé instalado para volver a intentarlo.

### 6. Play Games y otros errores

- Play Games: `*** [Play Games Plugin 2.1.0] … ERROR: Authentication failed - com.google.android.gms.common.api.ApiException: 10` en los dos arranques en frío (02:20:07 y 02:30:20). Conocido (SHA-1 de Play en el cliente OAuth). No salió ninguna hoja de Google sola (0 `GamesResolutionActivity`/`SignInActivity`).
- Ver la observación 3 por los avisos de Play Billing.

## Observaciones

1. **El transporte de copia de Google rechaza `com.parallext.tintalu`.**
   - **Visto:** cuatro `bmgr backupnow` en 10 minutos, con el juego en primer plano y en segundo plano, incremental y no incremental: `Transport rejected package because it wasn't able to process it at the time`. GMS rechaza en ~50 ms, antes de pedir los datos al agente de la app.
   - **Control:** la dev (`com.amazonfill.dev`) se copia bien en el mismo teléfono y a la misma hora (21,7 MB, `Success`).
   - **Causa probable (sin confirmar):** que GMS siga aplicando una espera o un veto a este paquete por el `Size quota exceeded` de la 1.2.1 del 2026-11-30. Las reglas de la lista blanca sí están en el APK de Play.
   - **Propuesta:** repetir `adb shell bmgr backupnow com.parallext.tintalu` dentro de 24-48 h (o dejar que la copia programada lo intente; luego mirar `dumpsys backup`) y, si pasa, hacer el 5b. Otra vía, si el dueño la aprueba: probar la misma build con el transporte local (`bmgr transport com.android.localtransport/.LocalTransport`), que es un ajuste del sistema y por eso no lo toqué.
   - **Gravedad:** alta para D-072 hasta comprobar que la copia pasa; no se sabe aún si es del arreglo o solo del teléfono de pruebas.
2. **En el Mapa (vista Mundo), la placa del premio del mundo se pisa con la de la parada siguiente.** «Premio del mundo · faltan 28» tapa el principio de «Alter do Chão · faltan 8 niveles» (`16-mapa.png`, `19-mapa-quieto.png`, `18-zoom-rotulos.png`). Gravedad baja; no lo arregla ni lo toca la 1.2.2, pero el Mapa v2 tenía «sin rótulos ni placas que se pisen».
3. **Play Billing se conecta dos veces en cada arranque de escena.** `W/BillingClient: Client is already in the process of connecting to billing service.` y `Reconnection failed with result: 5`, una vez por arranque y por cambio de idioma (7 veces). Los precios sí llegan (la Mochila enseña COP 1.900). Gravedad baja: ruido del log, salvo que el segundo intento pise al primero.
4. **minSdk 32** sigue en la de Play (observación 6 de la 1.2.1, sin respuesta).

## Lo que se cambió en el teléfono

- **Actualizada** la versión de Play de 1.2.1 a **1.2.2** desde Play Store. Sigue instalada con el mismo perfil: **nivel 13, 290 semillas**, idioma Automático.
- Pre-prompt de avisos: «Ahora no». Oferta «Mochila de inicio»: «Ahora no». Ninguna compra, ningún anuncio visto, nada enviado, ningún permiso nuevo.
- `am force-stop` del juego una vez (para el `bmgr`). `bmgr backupnow` de la dev como control: subió una copia de `com.amazonfill.dev` a la copia de Google de la cuenta del teléfono.
- Ningún ajuste del sistema cambiado (`bmgr` ya estaba activo y no se tocó el transporte).

## Sin probar

- El toldo de palma con el guía en la de Play (el perfil no tiene el toldo).
- La restauración tras reinstalar (sin copia aceptada).
- Anuncios (no salió ninguno en los dos niveles), el Reto, el Mercado y la Liga en la 1.2.2.
