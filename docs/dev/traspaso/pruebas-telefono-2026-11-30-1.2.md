# Prueba de la 1.2.0 en el teléfono (2026-11-30)

Prueba grande de la 1.2.0 antes del paso a producción: el Plan de diversión (D-071), Compartir el Reto (D-070) y la regresión.

- **Build:** `dev.apk` compilada desde `main` = `integracion-fase1-fase2` = `8f36b325`.
  - Está en el worktree `.claude/worktrees/hud-engranaje` (`Builds/Android/dev.apk`, 68,6 MB, 2026-11-30 14:47).
  - Paquete `com.amazonfill.dev`, Unity 6000.3.25f1, IL2CPP, Development.
- **Teléfono:** SM-S918B (S23 Ultra), Android 17 (API 37), 1080 × 2316 px, densidad 420.
- **Conexión:**
  - por cable (`R5CW21JE1VR`) de 15:07 a 15:14, hasta que se cayó (observación 3);
  - desde las 15:20, por wifi (`192.168.1.6:5555`) hasta el final, sin más cortes.
- **Versión de Play:** `com.parallext.tintalu` no está instalada en este teléfono, así que no se pudo comprobar su arranque.
- **Registros:** capturas y logcat en `Logs/device/v12/` (fuera de git).
  - `logcat-full.txt`: de 15:07 a 15:14, por cable.
  - `logcat-full-2.txt`: de 15:20 a 16:45, por wifi.
    - La captura se cortó una vez a las 16:42:56 y se reanudó enseguida.
    - Lo que se perdió está en `logcat-hueco-1642.txt` y no tiene líneas del juego.
  - `hoja-en.png` y `hoja-pt.png`: los tres paneles nuevos, en inglés y en portugués.
- **Método:**
  - El juego se manejó con `adb shell input tap`, leyendo `AF_LAYOUT` y `AF_STATE`.
  - Los tableros los resolvió un solver propio, con la capacidad de cada cuia sacada de la altura que da `AF_LAYOUT`.
  - El perfil se preparó con los extras de desarrollo: `af_max_level`, `af_level`, `af_seeds` y `af_dev_push`.
  - Cada caso de prueba empezó con `pm clear`, «18 o más» y «Rechazar todo».

## Resumen

| # | Caso | Resultado |
|---|---|---|
| 1 | Instalar la APK sobre la dev que había | **FALLO de entorno**, no del juego (firma distinta; observación 4) |
| 2 | Arranque e intro de la marca | **OK** |
| 3 | Perfil limpio: edad y privacidad | **OK** |
| 4 | Tutorial 1-10 con perfil limpio | **OK** (1-7 en el primer perfil; 8-10 en otro, con `af_max_level` 7) |
| 5 | Encargos: el avance cuenta en la campaña (sellar, ganar, victoria limpia) | **OK** |
| 6 | Encargos: el regalo de Capi del nivel 8 no rompe la victoria limpia | **OK** |
| 7 | Encargos: Deshacer (Marea) rompe la victoria limpia | **OK** |
| 8 | Encargos: el Reto no suma sellos; suma `MakePours` y `PlayDailyChallenge` | **OK** (sellos). **NO PROBADO** (los otros dos; el tramo y el sorteo del día no los ofrecían) |
| 9 | Encargos: cobrar los 3 (+20 cada uno), la Bolsita y que no cobre dos veces | **OK** |
| 10 | Encargos: el estado sobrevive a un force-stop | **OK** |
| 11 | Artesanías: comprar las 6 con la cartera y cobrar lo justo | **OK** |
| 12 | Artesanías: sin saldo, el botón responde con un aviso y no cobra | **FALLO** (no cobra, pero no avisa; observación 5) |
| 13 | Artesanías: equipar y verlas en la canoa del Mapa y en el sello | **OK** (farol y canasto bien; el toldo, dudoso: observación 7) |
| 14 | Cuaderno de Expedición: 4 filas con k/N | **OK** |
| 15 | Compartir el Reto: hoja de Android, texto, enlace y `af_share` | **OK** (sin enviar nada) |
| 16 | Fase A y B: vista previa de la Bitácora, Río crecido, combo al sellar, degradado y sin pulso | **OK** con matices: el brillo y el combo, sin medir por captura (detalle) |
| 17 | Atrás de Android en Encargos, Artesanías y Cuaderno | **OK** |
| 18 | Textos de los paneles nuevos en es-419, en y pt-BR | **OK** |
| 19 | Mundos 1-3 y la curva 2 (451-452), con mecánicas | **OK** con matiz: el 452 no lo terminé (detalle) |
| 20 | Comodines: Deshacer, regalo +1 cuia, bandeja con contadores | **OK** (Pista, Barajar y comprar comodines con semillas, sin usar) |
| 21 | Mercado: abre, pestañas, Artesanías (sin compras de pago) | **OK** con fallo menor (observación 6) |
| 22 | Mapa del río v2: viaje de Capi, tripulación, cambio de mundo en el 40 | **OK** |
| 23 | Reto del río y Bitácora | **OK** |
| 24 | Liga apagada: no se ve | **OK** |
| 25 | Ajustes: música, sonido e idioma | **OK** |
| 26 | Notificaciones: pre-prompt, permiso, aviso y abrir desde el aviso | **OK** |
| 27 | Atrás en el nivel, la pausa y el inicio | **OK** |
| 28 | Salir y volver (force-stop): estado conservado | **OK** |
| 29 | Anuncios de prueba entre niveles (desde el 30) | **OK** |
| 30 | Play Games: sin hoja de inicio de sesión fuera de un toque del jugador | **FALLO** (observación 2) |
| 31 | Memoria (`AF_PERF` y `dumpsys meminfo`) | **OK** con aviso (observación 8) |
| 32 | Logcat sin crashes ni excepciones nuevas | **OK** |
| 33 | Arranque de la versión de Play (`com.parallext.tintalu`) | **NO PROBADO** (no está instalada) |

**Total:** 33 casos.

| Resultado | Casos | Cuáles |
|---|---|---|
| OK | 29 | Incluye seis con matiz: 8, 13, 16, 19, 21 y 31 |
| FALLO | 3 | 1 de entorno (caso 1) y 2 del juego (casos 12 y 30) |
| NO PROBADO | 1 | El caso 33. Además, parte del caso 8 |

**Lo encontrado, por gravedad** (ninguna excepción del juego en logcat; ningún crash ni ANR):

| Gravedad | Observación | ¿Bloquea el paso a producción? |
|---|---|---|
| Media | 2. La hoja «Selecciona un perfil de Play Games» sale sola tras una victoria | No con la evidencia de esta build: es la dev con firma de depuración (`ApiException: 10`). Hay que comprobarlo con la de Play |
| Media-baja | 1. Al reinstalar, Android restaura el perfil anterior (copia automática) | No. Decisión del dueño |
| Baja | 5. Artesanías sin saldo: botón gris sin aviso | No |
| Baja | 6. El saldo del Mercado no se refresca al volver de Artesanías | No |
| Baja | 7. El toldo de palma en la canoa no se distingue | No |
| Baja | 8. El montón de Mono sube a 116 MiB tras cambiar dos veces de idioma | No |

## Detalle

### Arranque, perfil limpio y tutorial

- **Primer arranque tras instalar** (`01-intro-1.png`, `01-arranque.png`):
  - `am start -W` da `TotalTime` 551 ms.
  - `brand_intro`: `anim_ms` 3500, `frame_p95_ms` 17,2, `motion_pauses` 0.
  - `levels_load`: 9 paquetes y 700 niveles en 107 ms, con «curva 2 desde el 1».
  - Ese arranque abrió un perfil restaurado (observación 1).
- **Perfil limpio** (`02-limpio-1.png` a `02-limpio-3.png`):
  - «¿Cuántos años tienes?»: se eligió «18 o más».
  - «Tu privacidad»: «Rechazar todo». `consent` sale con `analytics` false y `npa` true.
  - Entra en el nivel 1 con la mano del tutorial.
- **Tutorial 1-10:**
  - Todos con «¡Perfecto!» y +20 de cosecha.
  - En el 10, la Canasta da +50.
  - Después, la Bitácora se abre sola. Tras sellar la página y elegir «+60», el Mapa abre con el viaje del 10 (`10-bitacora-sello.png` a `13-mapa-tras-viaje.png`).

### Encargos de TiTino

Perfil limpio con `--ei af_max_level 7 --ei af_level 8`: el tramo es 0, con `start_level` 7 y luego 8. Los encargos del 30 de noviembre:

- «Sella 12 cuias»;
- «Gana 2 niveles»;
- «Gana sin ayudas».

Las semillas son las del perfil (`wallet.seeds`); el avance de los encargos se leyó en `daily_quests.progress`.

| Paso | Semillas | Encargos (sellar · ganar · limpia) | Nota |
|---|---|---|---|
| Nivel 8 ganado con el «+1 cuia» regalado por Capi | 20 | 5 · 1 · **1** | El regalo no rompe la victoria limpia (`GiftedExtraCuias`) |
| Nivel 9 ganado tras un vertido y **Deshacer** | 20 | 5 · 1 · **0** | Deshacer rompe la victoria limpia |
| Nivel 10 ganado limpio (perfil anterior, con `start_level` 8) | 90 (+20 cosecha y +50 Canasta) | 10 · 2 · 1 | — |
| Reto del río ganado (23 vertidos) | — | 10 · 2 · 1 | El Reto no suma sellos, como dice el código |
| Nivel 11 | — | 12 · 2 · 1 | — |

En el paso del nivel 9, el saldo no cambia: es otro perfil limpio, recién creado con `af_max_level` 8.

Cobros y saldos:

- **Encargos 2 y 3:** el saldo pasa de 150 a 170 y a 190 (+20 cada uno).
  - Con el encargo 1 aún sin cumplir, su botón está gris; tocarlo no cobra nada (`16-encargos.png`, `17-encargos-cobrados.png`).
- **Force-stop y vuelta a abrir:**
  - el perfil conserva `claimed_mask` 6 y el avance;
  - el panel abre igual (`27-encargos-tras-forcestop.png`);
  - al completar el encargo 1, el saldo pasa de 270 a 290.
- **Bolsita** (`27b-bolsita-lista.png`, `28-bolsita-cobrada.png`):
  - lista, cobrada da **+1 Morpho** (`stock.hint` de 0 a 1) y queda `bonus_claimed` true;
  - un segundo toque no cobra.

**Sin probar:** «Haz 20 vertidos», el encargo «Juega el Reto» y su conteo en el Reto.

- El sorteo del día dio «sellar», no «vertidos».
- El encargo del Reto solo sale desde el tramo 1, con el nivel 10 o más al empezar el día, y este perfil empezó el día en el 8.
- Para probarlos: otro día, o un perfil limpio con `af_max_level` ≥ 10 (≥ 40 para el tramo alto, 15/30/3).

### Artesanías

- **Comprar:** con `--ei af_seeds 30000`, el saldo pasa por 27.500, 24.000, 19.000, 16.000, 11.500 y 5.500.
  - Cobra exactamente 2.500, 3.500, 5.000, 3.000, 4.500 y 6.000 (`32-artesania-comprada.png`, `33-artesanias-todas.png`).
  - El perfil guarda las 6 en `entitlements.crafts`, con `canoe_ornament_equipped` y `seal_lid_equipped`.
  - Cada compra deja la pieza puesta, con «Puesta» en gris, y las demás de su tipo pasan a «Poner».
- **Sin saldo** (`af_seeds` 2000; `31-artesania-sin-saldo.png`):
  - los seis precios salen en gris;
  - tocarlos no cobra (el saldo sigue en 2.000) y no dice nada (observación 5).
- **En la canoa de Capi** (Mapa, recortes `38-zoom-canoa.png`, `39-zoom-farol.png` y `39-zoom-canasto.png`):
  - el farol (un frasco ámbar en la popa) y el canasto (un cesto en la popa) se ven;
  - el toldo de palma es un rectángulo verde pequeño, que no se reconoce (observación 7).
- **En el sello:** la tapa de madera tallada sale en la cuia sellada del nivel 12, un tapón marrón redondeado (`40-zoom-tapa.png`).

### Cuaderno de Expedición

Se abre desde «Cuaderno» en la Bitácora (`19-cuaderno.png`, `hoja-en.png`, `hoja-pt.png`). Cuatro filas con barra y k/N:

| Fila | Valor |
|---|---|
| Frutas del río | 7/14 |
| Fauna avistada | 0/14 |
| Artesanías | 6/6 |
| Marcos de país | 0/13 |

### Compartir el Reto (D-070)

- **Flujo:**
  - El Reto del 30 de noviembre (banda 1) se ganó en 23 vertidos, sin ayudas.
  - El calendario muestra «Compartir» (`22-reto-ganado.png`).
  - Al pulsarlo se abre la hoja de Android (`com.android.intentresolver/.ChooserActivityLauncher`; `23-compartir-hoja.png`).
  - **No se envió nada ni se eligió ninguna app**: se cerró con Atrás y el juego quedó delante.
- **Texto en es-419** (leído con `uiautomator`), cuatro líneas:
  1. «Tintalú · Reto del río · 30 nov 🌊»
  2. 🟫🟥🟥🟦🟫🟩🟨
  3. «✅ 23 vertidos · sin ayudas»
  4. «tintalu.com/r»
- **En otros idiomas:**
  - en: «River Challenge · Nov 30» y «23 pours · no aids»;
  - pt-BR: «Desafio do Rio · 30 nov» y «23 despejos · sem ajudas».
  - Los cuadros son los mismos en los tres.
- **Enlace:** sale `tintalu.com/r`, el valor compilado de `ui_share_daily_url`. El build de desarrollo no lee Remote Config.
- **Analítica:** `af_share {surface: daily, date: 2026-11-30, band: 1, result: win, pours: 23, aids: 0}` sale una sola vez, al abrir la hoja.
  - Al reabrir el día sellado y abrir otra vez la hoja (en inglés y en portugués) sale el mismo texto.
- **Sin racha en el texto:** la racha era 0, y solo se muestra desde 2.

### Fase A y B

- **Vista previa de la Bitácora:** las casillas futuras enseñan su premio (semillas, Marea, Morpho, +1 cuia y Canasta en el 7, 14, 21 y 30; `70-en-bitacora-crop.png`).
- **Río crecido:**
  - tras 10 victorias seguidas (nivel 39), `streak_state` da `river_full` true, `hits` [3, 6, 10] y `free_double_next` true;
  - la victoria del 39 dice «Crecida 10/10» con la barra llena (`50-victoria-39.png`);
  - la del 40 da la cosecha doblada sin anuncio: +60 de difícil y +60 de `double_harvest`, 120 en total (`56-inicio-mundo3.png`);
  - los medallones de hito de la barra de racha salen en el nivel: tres hitos, el último con Canasta (`47-zoom-barra.png`).
  - **Sin medir:** el brillo ambiental es sutil y una captura fija no lo distingue con seguridad.
- **Combo al sellar:**
  - 64 `sfx_seal` sin errores de audio en logcat;
  - `sfx_seal` no lleva el paso del combo, así que el tono no se pudo verificar por log (solo se oye).
- **Degradado del panel:** se ve en el tablero (`54-n40-tablero.png`).
- **Sin pulso en el bloqueador:** no se vio pulso en ninguna cuia bloqueada (Brote y Aguapé del 452, `90-desde-aviso.png`).
  - `idle_hint` `pulse` sigue saliendo como pista por inactividad, pero eso es otra ayuda (Ajustes › `idle_hint`).

### Atrás de Android

| Dónde | Qué hace Atrás |
|---|---|
| Encargos | Vuelve a la Bitácora (`18-atras-encargos.png`) |
| Cuaderno | Vuelve a la Bitácora (`19b-atras-cuaderno.png`) |
| Artesanías | Vuelve al Mercado (`34-atras-artesanias.png`) |
| Mercado | Vuelve al inicio |
| Bitácora | Vuelve al inicio |
| Calendario del Reto | Vuelve al inicio |
| Hoja de compartir | La cierra |
| Nivel | Abre la pausa |
| Pausa | Vuelve al nivel (`82-atras-nivel.png`, `83-atras-pausa.png`) |
| Inicio sin nada encima | La app pasa a segundo plano sin diálogo (D-063) |

Ningún Atrás sacó la app de forma inesperada.

### Textos (es-419, en, pt-BR)

Se cambió el idioma en Ajustes, sin reiniciar (`62b-en.png`, `63-pt-ajustes.png`). Ninguna clave sin traducir, ningún texto cortado ni palabras partidas.

| Elemento | es-419 | en | pt-BR |
|---|---|---|---|
| Panel de encargos | Encargos de TiTino | TiTino's Quests | Tarefas do TiTino |
| Encargo de sellar | Sella 12 cuias | Seal 12 cuias | Sele 12 cuias |
| Encargo de ganar | Gana 2 niveles | Win 2 levels | Vença 2 níveis |
| Encargo limpio | Gana sin ayudas | Win without aids | Vença sem ajudas |
| Botón ya cobrado | Sellado | Sealed | Selado |
| Cuaderno | Cuaderno de Expedición | Expedition Notebook | Caderno de Expedição |
| Filas del Cuaderno | Frutas del río · Fauna avistada · Artesanías · Marcos | River Fruits · Wildlife spotted · Crafts · Country frames | Frutas do Rio · Fauna avistada · Artesanato · Molduras do país |
| Artesanías | Artesanías | Crafts | Artesanato |

- **Nombres de las piezas en inglés:** Firefly lantern · Fruit basket · Palm canopy · Water lily lid · Marajoara lid · Carved wood lid.
- **Equipar:** «Puesta/Poner» en es-419, «Equipped/Equip» en en, «Em uso/Usar» en pt-BR.
- **Mercado en inglés:** las 4 pestañas (Seeds · Boosters · Cuias · No ads) caben sin partir palabras.
- Se volvió a «Automático» al acabar.

### Regresión

- **Mundos:** se jugaron, sin un solo fallo, los niveles 1-12, 30-41 y 451, y se empezó el 452.
  - El 40 es «Difícil · Aguas bravas · Premio 60 ×3» (`53-n40-crecido.png`).
  - Tras el 40 llega el banner «Mundo 3: Manaos» (`81-atras-pausa.png`).
  - Los niveles con cuias de 5 y de 2 se resolvieron con su capacidad real.
- **Curva 2:**
  - con `af_max_level` 450, `level_start` del 451 da `m08_v1_n0451_c2`, `curve` 2 y `pressure` 2;
  - el 451, con la Piraña (`pirana;k=4`; el contador del HUD baja de 4 a 2), se ganó en 19 vertidos (`85-n451.png`);
  - el 452 carga con Brote, tres Aguapé y la Piraña (`90-desde-aviso.png`, `91-n452.png`). No lo terminé: mi solver no modela las cuias bloqueadas del Aguapé. No hay ningún indicio de fallo del juego: los toques se rechazan como debe.
- **Comodines:**
  - Deshacer funciona (`sfx_undo`, `07-n9-deshacer.png`);
  - el regalo de Capi da «+1 cuia» con la mano del tutorial (`05-n8-regalo.png`);
  - la bandeja muestra «3» en Deshacer, «+2/+3» en +1 cuia y «+5» en Pista, y los precios 150 y 300 (`47-estado.png`);
  - no se gastó Pista ni Barajar.
- **Mercado:**
  - abre con «Mercado», el saldo y «Artesanías»;
  - pestañas Semillas · Comodines · Cuias, y desde el 30 también «Sin anuncios» (`29-mercado.png`, `36-mercado-comodines.png`, `73b-crop.png`);
  - **no se pulsó ningún precio en COP.** La oferta «Sin anuncios» del inicio se cerró con «Ahora no» (`51-inicio-rio-crecido.png`).
- **Mapa del río v2:**
  - viaje del 10 en Santarém;
  - viaje del 30 al 40 en 4,5 s: `map_journey` `ms` 4500, `per_buoy_ms` 450 y `elapsed_ms` 4515;
  - cambio al mundo 3 con el tucán y la bota a bordo, «Manaos · faltan 10 niveles» y la bandera de Brasil (`57-viaje-2.png`);
  - `map_frames`: p95 16,7 ms y 53,5 fps.
- **Reto del río:**
  - jugado desde la tarjeta del inicio (`21-reto.png`);
  - el calendario muestra «1/7» y «Sellado» en el inicio (`42-inicio-30-racha.png`).
- **Bitácora:**
  - abre sola al ganar el 10: «Página 1 de 30», premio a elegir entre +60 y Marea ×3, y «Sellada hoy» (`11-bitacora-premio.png`).
  - Después, la libreta enseña «Página 2 de 30 · Ciclo 1» con la casilla 1 sellada (ya anotado en la jornada 6).
- **Liga:** en el inicio no hay ningún botón de la Liga (botones: Mercado, la tarjeta del Reto, la Bitácora y el cántaro).
- **Ajustes** (`60-ajustes.png`):
  - Música y Sonido se apagan y se encienden con un toque (`settings_change` y `settings` en el perfil);
  - el idioma, ya probado arriba.
- **Notificaciones:**
  - tras el 451 sale el pre-prompt (`87-push-preprompt.png`) y después el diálogo del sistema (`88-permiso-sistema.png`). Se aceptó, solo en la app de pruebas.
  - `push_prompt` da `native` `granted` y `push_plan` programa 18 avisos, el primero `daily_ready` el 1 de diciembre a las 09:30.
  - Con `--ei af_dev_push 2` y la app en segundo plano, a los 60 s llega «TiTino · El Reto del río de hoy ya está listo. TiTino te espera en su rama.» (`89-notificacion-titino.png`).
  - Al tocarlo, la app vuelve al nivel en curso: `push_open` `daily_ready` con `dest` none, coherente porque el Reto de hoy ya estaba sellado.
- **Salir y volver:**
  - tras un force-stop, el saldo, los encargos y las artesanías siguen igual;
  - el nivel en curso se retoma.
- **Anuncios:**
  - desde el 30, intersticial de prueba de AdMob tras algunos niveles (`ad_check` `allowed`, `ad_impression`);
  - el botón «Close» lo cierra y el juego sigue.
  - Un toque mío sobre el anuncio abrió una vez el navegador. Eso es del arnés de la prueba, no del juego.

## Observaciones

1. **Al reinstalar, Android restaura el perfil anterior con la copia de seguridad automática.**
   - **Pasos:** `adb uninstall com.amazonfill.dev`, `adb install dev.apk` y abrir.
   - **Esperado:** si no se quiere la copia automática de Android, un perfil nuevo con la edad y la privacidad.
   - **Visto** (`01-arranque.png`):
     - abre en el inicio con «Jugar · Nivel 58», 950 semillas, sesión 5 y `first_open` false;
     - no pregunta la edad ni la privacidad.
   - **Causa:** el manifiesto de la dev no declara `android:allowBackup` (`aapt2 dump xmltree`), así que vale `true`, y el teléfono tiene «Auto-restore is enabled». No encontré ninguna decisión sobre la copia de Android en `docs/`.
   - **El regalo de vuelta de 200 semillas: es lo previsto por la regla, aplicada a un perfil restaurado.**
     - La regla es 06 §9: el jugador «Dormido» (7-13 días fuera) recibe el regalo de regreso, con 200 semillas, 1 Cuia extra, canoas 5/5 y la Hoja escudo.
     - Está en `live_comeback_gift` (08 §9), con el default `{"days":7,"seeds":200,"extra_cuia":1,"refill_canoes":true}` (`Assets/_Project/Scripts/LiveOps/ComebackConfig.cs`).
     - El perfil restaurado se había visto por última vez el 22 de noviembre. `session` dio `away_s` 689.720 (≈ 8 días), así que `comeback_gift` salió con `days_away` 7, `segment` dormant, 200 semillas y 1 cuia.
     - No es un fallo del regalo. Lo que hay que decidir es si la copia automática de Android debe restaurar el perfil, que incluye la firma de integridad, el consentimiento y la sesión, junto al guardado en la nube y la Liga.
   - **Gravedad:** media-baja. No bloquea. Hay que comprobarlo en el AAB de release y que lo decida el dueño.
2. **La hoja «Selecciona un perfil de Play Games» sale sola tras una victoria.**
   - **Pasos:** perfil con `af_max_level` 29. Ganar el 30, cerrar la Canasta y el dato y rechazar el pre-prompt de avisos.
   - **Esperado:** nada de Play Games sin un toque del jugador. 08 §2.3: «nunca `ManuallyAuthenticate` (sin botón)», en `PlayGamesSavedGamesPort.cs`.
   - **Visto** (`run-4-noscreen.png`; tiene el nombre y el correo de la cuenta del teléfono, así que no se comparte fuera):
     - a las 15:53:35, justo después de abrir el intersticial, el juego lanza `com.google.android.gms.games.internal.v2.resolution.GamesResolutionActivity`;
     - y este, `games.ui.signinflow.SignInActivity`: la hoja de Google «Selecciona un perfil de Play Games», con «Cancelar» y «Continuar».
     - Se canceló. Debajo seguía el anuncio de prueba.
   - **Contexto:**
     - en todos los arranques, `Authentication failed - ApiException: 10`: la firma de la dev no está registrada en Play Games;
     - puede ser el flujo de resolución de PGS v2 al reintentar la sesión silenciosa con esa firma, y no darse en la versión de Play.
   - **Gravedad:** media. No bloquea con lo visto aquí, pero antes de subir hay que comprobar en la versión de Play (o en un ensayo firmado) que la hoja no sale sola.
3. **El teléfono se cae de `adb` por cable** (15:14:22, sin volver en 4 minutos). Por wifi aguantó una hora y media seguida.
4. **La APK no se instala encima de la dev que había (firma distinta).**
   - `INSTALL_FAILED_UPDATE_INCOMPATIBLE`: la dev anterior la firmó otra máquina.
   - Se desinstaló y se instaló limpia. Solo afecta a las pruebas.
5. **Artesanías sin saldo: el botón no responde.**
   - **Pasos:** `--ei af_seeds 2000`, Mercado › Artesanías y tocar «2.500» (`31-artesania-sin-saldo.png`).
   - **Esperado** (encargo de la prueba y D-061, observación 5 de la jornada 5: los botones grises responden sin saldo): un aviso, por ejemplo «Te faltan 500 semillas», o el Mercado de semillas, y sin cobrar.
   - **Visto:**
     - los seis precios salen grises;
     - el toque solo da `sfx_ui_tap`, sin aviso, y no cobra.
     - En `CraftsPanel.cs`, `UiBuilder.SetEnabled(..., Seeds >= PriceSeeds)` deja el botón desactivado.
   - **Gravedad:** baja. No bloquea.
6. **El saldo del Mercado no se actualiza al volver de Artesanías.**
   - **Pasos:** comprar artesanías y cerrar el panel con Atrás.
   - **Visto:** la píldora del Mercado sigue en «30.000» con el HUD en «5.500» (`34-atras-artesanias.png`). Al cerrar y abrir el Mercado sale «5.500» (`35-mercado-reabierto.png`).
   - **Gravedad:** baja, solo visual. No bloquea.
7. **El toldo de palma no se distingue en la canoa.**
   - Es un rectángulo verde pequeño delante de Capi (`38-zoom-canoa.png`), mientras que el farol y el canasto sí se leen.
   - Por 5.000 semillas, la pieza más cara de la canoa, se espera algo reconocible.
   - **Gravedad:** baja, de arte. No bloquea.
8. **Memoria: el montón de Mono sube con los cambios de idioma en una sesión larga.**
   - En el inicio, `AF_PERF mem` da `mono_heap_mib`:
     - 68,0 antes de cambiar de idioma;
     - 100,0 tras pasar a inglés;
     - 116,3 tras pasar a portugués.
   - El sistema (`sys_mib`) no sube, y tras el force-stop el arranque vuelve a 53 MiB.
   - En el nivel 452 (12 cuias), `dumpsys meminfo` da TOTAL PSS 590 MB y GL mtrack 92 MB.
   - Es lo esperable si el cambio de idioma reconstruye la UI y el GC de Unity no devuelve el montón; se anota por si se quiere vigilar.
   - **Gravedad:** baja. No bloquea.

## Logcat

Revisado entero, `logcat-full.txt` y `logcat-full-2.txt`:

- **Sin problemas:** ni `FATAL EXCEPTION`, ni `Fatal signal`, ni `ANR in com.amazonfill`, ni `E/Unity`.
- **Sin excepciones propias.** Lo único que sale es ruido conocido:
  - `FileNotFoundException: GoogleMobileAdsNative.Common`, una vez por arranque con anuncios (`docs/dev/anuncios-admob.md` §8 ter);
  - Play Games `ApiException: 10`, en cada arranque, por la firma de la dev (ver la observación 2);
  - `AF_EVENT_UNSENT` (43 y 274 líneas): la dev no lleva Firebase.

## Sin probar

- Los encargos «Haz N vertidos» y «Juega el Reto», con su conteo en el Reto: hacen falta otro día o un perfil que empiece el día en el nivel 10 o más.
- El brillo de «Río crecido» y el tono del combo pentatónico: hay que verlo y oírlo en persona.
- Terminar un nivel de la curva 2 con Aguapé (el 452).
- Pista y Barajar, y comprar comodines con semillas.
- El arranque de la versión de Play: no está instalada en este teléfono.
