# Línea de producción de vídeos de Tintalú (2026-11-05)

Pedido del dueño: con lo que funciona en el mercado (cualquier género), dar forma a los primeros vídeos y fijar una línea clara para toda la producción, diciendo qué herramienta falta y cómo suplirla.

- **Base:** `tendencias/guiones-que-funcionan.md`, con 19 anuncios desmontados y sus cifras, y `tendencias/2026-45-ampliado.md`.
- **Marco:** `estrategia.md` (la parrilla semanal y los KPIs), `fabrica.md` y el plan de tomas (`C:\AI\marketing\plan\plan-tomas-y-videos.md`).
- **§0 sigue mandando:**
  - solo juego real;
  - ni personas ni dramas falsos;
  - sin cifras sin fuente;
  - sin «gratis», «sin anuncios», «#1» ni «el mejor».

## 1. Las seis reglas de montaje (de lo que funciona)

1. **Premio antes de 2 s.** El primer vertido que sella, o el primer cambio de color, cae entre 0,3 y 2 s. Nunca abre un logotipo ni la intro de la marca.
2. **Un solo eje por vídeo:** medidor, transformación, escala, reto o microhistoria. Se elige uno y se nombra en el brief (`eje`).
3. **Toma larga y pocos cortes.** Juego continuo de 8 a 25 s. Solo hay cortes entre el antegancho, el juego y el cierre, o al cambiar de fase cada 4-5 s.
4. **Un medidor a la vista:** la cuia que se llena, el número de nivel o un contador de vertidos o de cuias selladas.
5. **Texto mínimo y en su sitio.** Un rótulo de gancho de 2 s como mucho, o subtítulos de una palabra al ritmo. Los textos del propio juego («¡Sellada!», victoria) valen como subtítulos.
6. **Cierre corto:** 2-4 s de tarjeta final. En orgánico, a veces sin cierre (bucle o final abierto).

## 1 bis. La duración (pregunta del dueño del 2026-11-05: «¿30 s es lo mejor?»)

**No.** La investigación no apoya 30 s como base para el orgánico. Datos de los 33 anuncios con cifra de la semilla 2026-45b: el alcance en la UE para Meta y los «me gusta» para TikTok, que no son comparables entre sí, así que solo sirven como orientación.

| Duración | Anuncios | Mediana | Máximo |
|---|---|---|---|
| ≤ 30 s | 13 | ~130 k | Water Sort 1,05 M (29 s) y Attack Hole 748 k (30 s) |
| 31-45 s | 7 | ~550 k | Block Blast TikTok 1,02 M (37 s) |
| 46-64 s | 13 | ~210 k | Magic Sort 2,15 M (56 s) y Royal Match 1,17 M (60 s) |

Qué significa:
- **Los largos (37-60 s) son anuncios pagados.** Ahí la red reparte por coste y el anunciante paga cada impresión. Además, la mitad de ese tiempo es una sola toma de juego en bucle. Por D-067 no hay pago hasta tener iOS, así que no son nuestro caso hoy.
- **En orgánico** (lo que vamos a publicar), los que funcionan van de **8 a 30 s**:
  - el meme de Block Blast dura 15 s y consiguió 2,25 M;
  - Party Bus, 8 s y 1,37 M;
  - el reto de Coloring Match, 22 s y 319 k.
  El algoritmo premia el porcentaje visto y la repetición, y un vídeo corto lo gana más fácil.
- **La duración la pide el formato, no una base fija:**
  - bucle (F2), 8-12 s;
  - reto (F4), 10-15 s;
  - meme (F7), 8-15 s;
  - atasco (F5), 15-20 s;
  - premio y cambio de fase (F1 y F3), 18-25 s.
- **Lo decide la medición, no la suposición:** con H10, a las 2 semanas se compara la retención de cada duración. Cuando haya pago (después de iOS), se cortan versiones de 30-45 s de los formatos que ganen.

Por eso se descartan los 30 s del himno (F8) como base.

## 2. Los formatos de Tintalú

Cada formato tiene su referencia medida, su eje y su material del banco de tomas (`C:\AI\marketing\tomas\2026-11-04`).

| # | Formato | Referencia (cifra) | Eje | Material real | Duración | Pilar y día |
|---|---|---|---|---|---|---|
| F1 | **Premio a los 2 s** | Block Blast 596 k e Ivy 549 k en la UE | medidor | `s1-llegada-*` (niveles enteros con victoria) | 20-25 s | Satisfying · lunes |
| F2 | **Sumergir y teñir** (antegancho de transformación) | Royal Match 1,17 M (0-6 s de limpieza) | transformación | `s2-sellado-lento-l42`, `af_capture_slowmo` y el nivel 42 sin HUD | 8-12 s, en bucle | Satisfying · jueves |
| F3 | **El río sube** (cambio de fase) | Block Blast TikTok 1,02 M; Attack Hole 748 k | escala o fase | `s1-banner-*` de 4-5 mundos, cortes cada 4-5 s y el Mapa al final | 20-25 s | Viaje · miércoles |
| F4 | **¿Lo resuelves?** (reto estático) | Candy Crush 585 k; Block Blast «easiest-looking move» 605 k | reto | `s2-reto-l46`, `s2-reto-l60` y `af_capture_stop_before 1`; la solución en la parte 2 | 10-15 s | Reto · martes |
| F5 | **Más difícil de lo que parece** (atasco real) | Coloring Match 319 k; Stacky Dash 948 k | reto | `atasco.py` (jugada obvia que bloquea) + `resolver.py` (la buena), con `director.py` | 15-20 s | Reto · viernes |
| F6 | **Mismo río, dos jugadas** (pantalla partida) | sortingsim 144 k en Instagram | reto | el Reto del río del día dos veces: solución larga y la mínima del solver | 15-20 s | Reto o comunidad · sábado |
| F7 | **Microhistoria de un personaje** (meme o rótulos) | Cuenta de Block Blast 2,25 M; Rent Please 239 k | microhistoria | TiTino en casa, Capi remando, Rosa río arriba, con un rótulo «relatable» por golpe | 8-15 s | Personajes · sábado (impares) |
| ~~F8~~ | ~~**Viaje sobre el himno**~~: **descartado por el dueño el 2026-11-05** (los 5 montados no se publican) | Merge and Dig 403 k | progreso | — | — | el miércoles pasa a F3 |
| F9 | **El nivel enorme** (una toma sin cortes; semana 46) | Magic Sort 2,91 M, 2,04 M y 1,98 M en la UE (el más visto del género) | medidor | `s2-grande-l303` (90 s, 22 vertidos) sin la intro y con H1 en «quedan»; plantilla 6 de `guiones-que-funcionan.md` | 40-60 s | Satisfying · domingo (sustituye a «F1 lento») |
| F10 | **El espejo del juego** (antegancho de una sola cuia y corte al nivel enorme; semana 47) | Magic Sort 4,33 M y 3,45 M en la UE (su espejo es una estantería física con gente: nosotros, la cuia del propio juego) | medidor | `s2-sellado-lento-l42` (0-3 s) + `s2-grande-l303`; plantilla 8 | 40-60 s | Satisfying · domingo, alterna con F9 |
| F11 | **Solución del nivel N** (serie numerada para la búsqueda de YouTube; semana 47) | «Magic Sort Level 359 Solution» 24 k; series numeradas de bloques hasta 14,5 M | reto | `director.py` con la secuencia de `resolver.py`, toques (H8) y H1; plantilla 9 | 20-40 s | Reto · solo YouTube, sin día fijo (1-2 por semana) |
| F12 | **Tres niveles, medio minuto** (el ciclo completo que se repite; semana 48) | Merge and Dig 404 k y 278 k «me gusta» en TikTok (un bucle de 12 s, dos veces) | progreso | `s1-llegada-l30`, `l40` y `l50` enteros, con la marea H2 entre ellos y H1 en «quedan»; plantilla 10 | 28-30 s | Satisfying · lunes, alterna con F1 |
| F13 | **El Reto del río de hoy** (serie diaria de plano fijo; semana 48) | Serie diaria de tetris físico en YouTube: 1,40 M en 2 días y 723 k en 14 horas | reto | la pantalla del Reto (`af_capture_screen daily`) y los tres primeros vertidos del día; plantilla 12 | 10-12 s | Comunidad · diario, cuando exista H15 |
| F14 | **Arreglando un nivel atascado** (abre en el atasco y sale con una ayuda real; semana 51) | «Fixed All 3D Tetris Mistakes», 320 k en 5 días en YouTube | reto | `s4-atasco-marea-l39` y `s4-atasco-rescate-l39`; plantilla 14 | 15-20 s | Mecánicas · viernes, alterna con F5 |
| F15 | **Río abajo, nivel N** (serie de plano fijo con el banco de tomas; semana 51) | Serie diaria de tetris físico: 5,2 M en 2 semanas y 896 k en 2 días | progreso | los 12-15 primeros segundos de `s1-llegada-l30` … `l300` (nueve niveles); plantilla 15 | 12-15 s | Viaje · diario durante 9 días; cubre el hueco de F13 hasta H15 |
| F16 | **La fruta que suelta la liana** (la regla del nivel en un rótulo fijo; semana 52) | Arrow Jam «purple frees all!» 2,18 M e «I can't free green!» 2,11 M en la UE (54-58 % hombres) | reto | `s2-mec-liana-l83` sin la intro, con toques H8; la fruta y su color, leídos de la toma; plantilla 16 | 20-30 s; final abierto, 12-15 s | Mecánicas · miércoles, alterna con F3 |
| F17 | **En directo desde el río** (partida real, vertical, sin voz; semana 53) | «LIVE water sort, No Talking»: 351 k en 5 días con 2.600 suscriptores en YouTube | relajación | una partida real en el teléfono, desde el nivel 40; plantilla 21 | 45-60 min | Comunidad · piloto de 4 directos, cuando exista H20 y lo abra el dueño |
| F18 | **Que no se atasque** (medidor de peligro; semana 53) | Tasty Travels, la cinta «21/50 → 36/50 → 13/50»: 3,49 M en la UE | medidor | `s4-atasco-marea-l39` con las cuias libres contadas; plantilla 20 | 18-22 s | Mecánicas · viernes, alterna con F14 |

**Antegancho de revelado (semana 46), variante de F2:**
- Royal Match (1,25 M) y Block Blast P07 (790 k) abren con 2-4 s de algo que se revela o se limpia.
- Nosotros lo hacemos con una mecánica propia: la Luciérnaga sobre aguas turbias (`s3-luciernaga-l100`) o el Barro (`s2-mec-barro-l123`), con un corte seco al tablero.
- Es la plantilla 7. Para probar, se cambia solo el antegancho.

**El antegancho decide el público (semana 47):** con la misma toma, Magic Sort llega a un 69-87 % de mujeres con el antegancho de la calle y a un 73 % de hombres sin antegancho y en paleta oscura (386 k). Para el público de hombres, F9 puede ir con un mundo de paleta oscura y sin antegancho.

**El tablero apagado que se despeja (semana 48), variante de F2 para el público de hombres:** Candy Crush en gris llega a un 65 % de hombres (622 k en la UE) y Block Blast en gris a 764 k «me gusta». Nosotros: el Barro (`s2-mec-barro-l123`) desde el fotograma 0, sin antegancho, hasta que vuelve el color.

**La rotación (semana 48):** Magic Sort apagó a los 40 días su anuncio de 4,69 M y lo relanzó con el mismo antegancho sobre otro nivel. Cada formato nuestro que funcione se refresca cada 5 o 6 semanas con otra toma (para F9 y F10, H14).

**Varios niveles con un rótulo fijo (semana 51), versión larga de F12:** Take Off Bolts llega a 1,82 M (82 % mujeres) con cuatro objetos de 12-15 s bajo un rótulo de beneficio que no cambia. Nosotros: los niveles 30, 40, 50 y 60 enteros con «Un nivel antes de dormir» arriba (plantilla 13), 50-55 s, para YouTube, Instagram y Facebook; en TikTok sigue F12.

**El contador que sube (semana 51), variante de F4:** Block Blast Lite cuenta hacia arriba con cada pieza (257 k, 74 % hombres). Nosotros: cuias selladas «1 de N» sobre el reto del nivel 60, sin cifra de «IQ». Necesita H16.

**Alargar antes de rotar (semana 51):** Magic Sort mantiene 54 días su espejo del 21 de octubre (2,37 M) metiendo tandas nuevas de la misma pieza. La pieza nuestra que funcione se vuelve a publicar antes de cambiarle la toma; la rotación de 5 o 6 semanas es el mínimo.

**La regla en un rótulo y el final abierto (semana 52), F16:** Arrow Jam suma 4,30 M con dos piezas de 60 s que solo dicen la regla («purple frees all!», «I can't free green!») sobre un tablero de dos colores; la que acaba sin liberar la pieza alcanza lo mismo que la que la libera. Nosotros: la Liana con fruta del nivel 83 (se suelta al sellar una cuia de su fruta), con el rótulo de la regla real. La versión de final abierto lleva la solución en la parte 2 (F11).

**Cierres nuevos (semana 52), para todos los formatos:** la barra de búsqueda con el nombre del juego (Bus Crowd, 1,51 M; Block Blast Lite) y «¿Cuál juegas mañana?» con dos miniaturas de niveles (Royal Match, 1,02 M en 5 días). En orgánico no hay botón: se prueban contra la tarjeta final de siempre, una pieza cada vez (plantillas 17 y 18; H18 y H19).

**El encuadre fijo con fases (semana 53), variante de F2:** Hotel Legacy va de ruina a palacio en 7 s sin mover la cámara (3,61 M y 3,35 M en la UE, 88-89 % mujeres). Nosotros: el nivel 123 cortado en las cuias selladas, siempre con el mismo encuadre (plantilla 19). Ojo: el tablero del 123 no está apagado; solo lo parece durante el aviso de estreno.

**La paleta como prueba (semana 53), descartada por ahora:** Tile Explorer publica la misma partida en blanco y en colores (CTR 0,27 y 0,35 en TikTok). Nosotros no tenemos cómo: las skins del banco (`s3-skin-m02` a `m04`) solo cambian el corcho y la base.

**El número grande que baja (semana 53), refuerza F9:** Hole.io abre con un contador que cae de 8.564 a 82. En el vídeo 8, «Quedan» va grande. La toma del nivel 303 dura unos 35 s de juego, no 40-60.

**Público:** el agua llega a mujeres de 35-64; el flujo y los rescates, a hombres de 25-44.
- Para el público de mujeres: F1, F2 y F3.
- Para el de hombres: F4, F5 y F6, con más reto y velocidad.
- Lo medimos con los KPIs de `estrategia.md` §6 en lugar de suponerlo.

## 3. Los primeros vídeos a publicar (lote 1, en es-419)

Orden pensado para salir con lo que ya existe y sumar formatos según lleguen las herramientas.

| Orden | Vídeo | Formato | Estado | Herramienta |
|---|---|---|---|---|
| — | ~~Los 5 del viaje (F8, 30 s)~~ | — | **descartados por el dueño** (2026-11-05); quedan en `C:\AI\marketing\revision\viaje-es` solo como archivo | — |
| 1 | **«Sella a los 2 s»**: nivel 50 desde el primer vertido que sella (a los 0,9 s) hasta la victoria; contador «Quedan», toques y «¡Sella!»; 24,7 s | F1 | **montado, `calidad_ok`** (`piezas/n1-01-sella`); espera tu visto bueno | `montar_himno.py` con `audio_juego` |
| 2 | **«De gris a color»**: sellado lento del nivel 42, 10 s, en bucle | F2 | por montar | `montar.py` y el bucle sin costura (H4) |
| 3 | **«¿Lo resuelves?»**: el nivel 46 del reto, 3 vertidos con toques y parado a 1 del final; «Quedan 1» y «¿Cuál es el último vertido?»; 11,5 s | F4 | **montado, `calidad_ok`** (`piezas/n1-03-lo-resuelves`); falta la parte 2 con la solución | `montar_himno.py` |
| 4 | **«Más difícil de lo que parece»**: tablero real con atasco, 18 s, con el toque dibujado | F5 | por grabar (`director.py` con la secuencia de `atasco.py`) | ya existe; H8 |
| 5 | **«El río sube»**: niveles 30, 70, 130, 160 y 220, 4 s cada uno y cada uno acaba en su vertido ganador; marea, palabras y toques; 22,2 s | F3 | **montado, `calidad_ok`** (`piezas/n1-05-el-rio-sube`) | `montar_himno.py` |
| 6 | **«Mismo río, dos jugadas»**, 18 s | F6 | por montar | falta la pantalla partida (H3) |
| 7 | **TiTino «Yo esperando a que vuelvas…»**, 10 s, tono ligero | F7 | por grabar | tomas de personajes (H6); voz narrada opcional (H7) |
| 8 | **«El nivel enorme»**: el nivel 303 entero en una toma, del primer vertido a la victoria, con «Quedan» bajando; 40-60 s (propuesto en la semana 46) | F9 | por montar (la toma es-ES ya existe; faltan en y pt) | `montar_himno.py` con una sola toma larga y `contador` en «quedan» |
| 9 | **«Se aclara el río»**: la Luciérnaga ilumina la cuia turbia (0-3 s) y corte seco a los vertidos del nivel 100; 20-25 s (semana 46) | F2 (antegancho de revelado) | por montar | `montar_himno.py`; la toma `s3-luciernaga-l100` ya existe en los tres idiomas |
| 10 | **«Una cuia, cuarenta»**: la cuia del nivel 42 sellándose a cámara lenta (0-3 s) y corte seco al nivel 303 entero con «Quedan»; 45-60 s (semana 47) | F10 | por montar (las dos tomas existen en es; l303 falta en en y pt, H11) | `montar_himno.py` con dos planos y `contador` en «quedan» |
| 11 | **«Solución del nivel 46»**: el reto del 46 resuelto por el solver con toques y contador; 20-30 s, solo YouTube (semana 47) | F11 | por grabar (`director.py` con la secuencia de `resolver.py`) | ya existe; es la parte 2 del vídeo 3 |
| 12 | **«Tres niveles, medio minuto»**: los niveles 30, 40 y 50 enteros, uno tras otro, con la marea y «Quedan»; 28-30 s (semana 48) | F12 | por montar (las tres tomas existen en los tres idiomas) | `montar_himno.py` con tres planos, `contador` en «quedan» y `entrada` de marea |
| 13 | **«El barro se va»**: el nivel 123 del Barro desde el fotograma 0 hasta que queda limpio; sin antegancho ni rótulo; 20-25 s (semana 48) | F2 (tablero apagado) | por montar (`s2-mec-barro-l123` existe) | `montar_himno.py` |
| 14 | **«El nivel 39, en tres partes»**: el atasco, el rescate y la solución, en tres días seguidos; 12-25 s cada uno (semana 48) | F5 + F11 | partes 1 y 2 por montar (`s4-atasco-marea-l39` y `s4-atasco-rescate-l39` existen); la parte 3, por grabar con `director.py` | `montar_himno.py`; `resolver.py` |
| 15 | **«Respira y ordena»**: los niveles 30, 40, 50 y 60 enteros, con la marea entre ellos y el rótulo fijo «Un nivel antes de dormir»; 50-55 s (semana 51) | F12 largo | por montar (las cuatro tomas existen en los tres idiomas) | `montar_himno.py` con cuatro planos y `entrada` de marea; sin contador |
| 16 | **«Arreglando un nivel atascado»**: el nivel 39 desde el atasco, la Marea y los vertidos que lo cierran; 15-20 s (semana 51) | F14 | por montar (`s4-atasco-marea-l39` existe en los tres idiomas); comparte toma con la parte 1 del vídeo 14: se hace uno u otro primero | `montar_himno.py`; toques H8 |
| 17 | **«Río abajo, nivel 30»** y los ocho siguientes (40, 50, 60, 70, 80, 100, 130 y 300): mismo encuadre y mismo título, 12-15 s cada uno, uno al día (semana 51) | F15 | por montar (tomas `s1-llegada-*` en los tres idiomas) | `momentos.py` para cortar en el primer sellado; un brief por nivel, generado en lote |
| 18 | **«Cinco de cinco»**: el reto del nivel 60 con el contador de cuias selladas que sube; 22-25 s (semana 51) | F4 (contador que sube) | espera H16 | `montar_himno.py` con `contador` en modo `selladas` |
| 19 | **«Sella el [fruta] y se suelta»**: el nivel 83 de la Liana con la regla en un rótulo fijo, hasta que la Liana se suelta y la victoria; 20-30 s (semana 52) | F16 | por montar (`s2-mec-liana-l83` existe en los tres idiomas); antes, leer en la toma qué fruta suelta la Liana | `montar_himno.py` con un rótulo fijo y toques H8 |
| 20 | **«Falta el [fruta]»**: la misma toma cortada justo antes de sellar la cuia que suelta la Liana; 12-15 s, con la parte 2 en el vídeo 19 (semana 52) | F16 (final abierto) | por montar; se publica uno o dos días antes que el 19 | `momentos.py` para el corte; `montar_himno.py` |
| 21 | **Prueba de cierre**: el vídeo 12 o el 15 publicado dos veces, una con la tarjeta final de siempre y otra con la barra de búsqueda «Tintalú» o con «¿Cuál juegas mañana?» (semana 52) | plantillas 17 y 18 | espera H18 y H19 | `plantillas.py`; se compara con H10 |
| 22 | **«Antes · Después»**: el nivel 123 con encuadre fijo, cortado en cada cuia sellada; 12-15 s (semana 53) | F2 (encuadre fijo) | por montar (`s2-mec-barro-l123` existe en los tres idiomas); releva al 13 | `momentos.py` para los cortes; `montar_himno.py` |
| 23 | **«Que no se atasque»**: el nivel 39 con las cuias libres contadas, el atasco y la Marea; 18-22 s (semana 53) | F18 | espera H21 y una toma con eventos; sin ellas, sale como el vídeo 16 | `montar_himno.py` con `contador` en modo `libres` |
| 24 | **«Seis segundos»**: el nivel 46 a un vertido del final, con «¿Cuál es el último vertido?», en bucle; 6 s (semana 53) | F4 (corto) | por montar (`s2-reto-l46` existe); la respuesta, en el vídeo 11 | `montar_hf.py` con `"bucle"` |
| 25 | **Directo n.º 1** (semana 53) | F17 | espera H20 y al dueño | teléfono y programa de emisión |

pt-BR y en, cuando apruebes los de español (decisión del 2026-11-04). Cada vídeo, una vez montado, pasa por tu visto bueno antes de ir a la cola. Nada se publica sin él.

## 4. La parrilla de cada semana

| Día | Formato | Pilar |
|---|---|---|
| Lunes | F1 | Satisfying |
| Martes | F4 | Reto |
| Miércoles | F3 | Viaje |
| Jueves | F2 | Satisfying |
| Viernes | F5 | Reto |
| Sábado | F7 (semanas impares) o F6 (pares) | Personajes o comunidad |
| Domingo | F9 (el nivel enorme) o F2 largo | Satisfying |

- **Lunes:** el informe de tendencias pone al día las cifras y los guiones. Si un formato de fuera sube, se prueba como variación la semana siguiente.
- **A las 2 semanas,** cada formato se compara por la tasa de gancho y la retención (`estrategia.md` §6.3). El peor pierde su día en favor del mejor.

## 5. Herramientas: lo que hay y lo que falta

| Necesidad (de los guiones) | Hoy | Falta | Cómo suplirlo | Esfuerzo |
|---|---|---|---|---|
| Tomas reales a medida (nivel, mundo, piel, cámara lenta, parar antes del último vertido, Mapa) | `tomar.py`, `director.py` y los extras `af_capture_*` | — | — | — |
| Encontrar el «premio» y cortar en él | `momentos.py` y los eventos `AF_CAPTURE pour` | — | — | — |
| Montaje sobre el himno, rótulos y tarjeta final | `montar.py`, `montar_himno.py` y `plantillas.py` | — | — | — |
| Control de calidad y aprobación | `calidad.py`, `vision.py`, `cola.py` y `hoja_lote.py` | — | — | — |
| **H1. Contador en pantalla** (vertidos o cuias selladas) | **hecho 2026-11-05** (`efectos.py`, `"contador"` en el brief) | — | Rótulo animado en `plantillas.py`, alimentado por los eventos `pour` de la toma | pequeño |
| **H2. Transición por cambio de color** (barrido o fundido de paleta entre mundos) | **hecho 2026-11-05**: la «marea» (`"entrada"` de un plano) | — | Filtro de ffmpeg (`xfade` con `wipe`/`fade` y un tinte del color del mundo) en `montar_himno.py` | pequeño |
| **H3. Pantalla partida** (dos tomas sincronizadas con contadores) | no | sí | Modo `partida` en `montar.py`: dos tomas escaladas a media pantalla, alineadas por el primer `pour` | medio |
| **H4. Bucle sin costura** | **hecho** (`montar_hf.py`, `cerrar_bucle`: funde el final con el principio, imagen y audio; `"bucle"` en el brief) | — | Si el fundido se nota, buscar antes con `momentos.py` un fotograma final parecido al inicial | pequeño |
| **H5. Subtítulos cinéticos de una palabra** al ritmo del himno o de la voz | **hecho 2026-11-05** (`efectos.py`, `"palabras"` en el brief) | — | Plantilla de palabra grande (Baloo 2 ExtraBold) con un «pop» de escala, colocada en los golpes del himno (tiempos ya conocidos) | pequeño |
| **H6. Tomas de personajes** (TiTino, Capi, Rosa) para F7 | solo el muelle y el viaje de Capi en el Mapa | sí | 1) Grabar el inicio (muelle) y el Mapa con `af_capture_screen`. 2) Si hace falta más, un extra nuevo de E1 para poner a un personaje en primer plano: es un cambio del juego y lo decide el integrador | medio, con dependencia del juego |
| **H7. Voz narrada** para microhistorias (estilo Hole and Fill) | voz s33 de marca; Qwen3-TTS VoiceDesign en la 5080, sin integrar | parcial | Integrar Qwen3-TTS en la fábrica con una voz de diseño propia y etiqueta de IA. Antes, la decisión Q-MK-S0-1 por escrito | medio |
| **H8. Toque dibujado** (Bus Fever, Attack Hole) | **hecho 2026-11-05** (`efectos.py`, `"toques": true` en el brief) | — | Icono de toque dibujado (no una mano real) en las coordenadas de `AF_LAYOUT` en cada `pour`. **Necesita tu visto bueno**, porque §0 prohíbe personas y un dedo dibujado es dudoso | pequeño |
| **H9. Sonido del juego en la toma** | se reponen los efectos con los eventos `pour` | — | — | — |
| **H10. Medir lo publicado** (tasa de gancho y retención por formato) | la tabla `Post` de Postiz; sin analítica de vuelta | sí | S7 (`cola.py` con la API de Postiz) y lectura semanal de la analítica de cada red, a mano las dos primeras semanas | medio |
| **H11. Toma larga del nivel grande en los tres idiomas** (F9, semana 46) | solo `s2-grande-l303-es` | sí | Grabar `l303` en en y pt con `tomar.py`/`director.py` (las mismas opciones que la de es); `calidad.py` exige una toma por idioma | pequeño |
| **H12. Elegir los niveles de «Solución del nivel N»** (F11, semana 47) | no | sí | Mientras no haya analítica, los retos 46 y 60 y el primer nivel de cada mecánica; después, los niveles con más abandonos (evento de la analítica del juego, 08 §8) | pequeño |
| **H13. Toma del nivel grande en un mundo de paleta oscura** (F9 para el público de hombres, semana 47) | no | sí | Grabar un nivel grande de un mundo oscuro (noche o aguas turbias) con `tomar.py`; si no hay nivel grande en ese mundo, se queda en F9 normal | pequeño |
| **H14. Segundo nivel grande** para refrescar F9 y F10 (semana 48) | solo `l303` | sí | Grabar otro nivel de 3 filas (por ejemplo, el mayor del último mundo) con `tomar.py`, en los tres idiomas; se alterna con `l303` cada 5 o 6 semanas | pequeño |
| **H15. Toma diaria del Reto del río** (F13, semana 48) | `s3-reto` y `s4-reto`, grabadas a mano | sí | Tarea diaria que lance `tomar.py` con `af_capture_screen daily` y los tres primeros vertidos de la solución de `resolver.py`, y deje la pieza en la cola (`cola.py`) para tu visto bueno. Depende de H10 para saber si la serie rinde | medio |
| **H16. Contador que sube** (cuias selladas «N de T»; semana 51) | `contador` solo tiene los modos `vertidos` y `quedan` | sí | Modo `selladas` en `efectos.py` (y su entrada en `montar_himno.py` y `montar_hf.py`): cuenta los sellados de la toma y escribe «N de T» con el T del nivel | pequeño |
| **H17. Lote de la serie numerada** (F15, semana 51) | un brief a mano por pieza | sí | Un guion que genere los nueve briefs de «Río abajo, nivel N» desde `indice.md` del banco, con el corte de `momentos.py` en el primer sellado | pequeño |
| **H18. Tarjeta final con barra de búsqueda** (plantilla 17, semana 52) | la tarjeta final de siempre (`plantillas.py`) | sí | Una variante de la tarjeta en `plantillas.py`: una barra redondeada con lupa donde «Tintalú» se escribe letra a letra en 1,5 s, encima del icono; `"cierre": "busqueda"` en el brief | pequeño |
| **H19. Cierre con dos miniaturas** (plantilla 18, semana 52) | no | sí | Sacar con ffmpeg un fotograma de dos tomas del banco (por ejemplo, `s2-mec-lluvia-l143` y `s2-mec-brote-l163`), ponerlos uno al lado del otro con «¿Cuál juegas mañana?» en `plantillas.py`; `"cierre": "elige"` en el brief | pequeño |
| **H20. Emitir en directo en vertical** (F17, semana 53) | no | sí | Lo más simple es emitir desde la app de YouTube del teléfono, compartiendo la pantalla. La alternativa es `scrcpy` con un programa de emisión en el PC, que hay que instalar. **Lo decide el dueño:** hace falta su cuenta, comprobar los requisitos de YouTube para directos y quién juega | medio |
| **H21. Contador de cuias libres** (F18, semana 53) | `contador` solo tiene `vertidos` y `quedan` | sí | Modo `libres` en `efectos.py`, junto a `selladas` (H16): cuenta las cuias vacías tras cada vertido y cambia de color al llegar a 0. La toma `s4-atasco-marea-l39` no trae eventos de vertido: hay que regrabarla con `director.py` o apuntar los cambios a mano mirando la toma | medio |

**Revisión del 2026-12-28:**
- **Sin cambios en la fábrica** desde el 2026-11-09: siguen hechas H1, H2, H4, H5 y H8.
- **H3, H11 y H14 a H19:** siguen sin hacer.
- **Nuevas:** H20 (emitir en directo) y H21 (contador de cuias libres). Los vídeos 22 y 24 no esperan ninguna herramienta, y el 8 ya se puede montar en español.

**Revisión del 2026-12-21:**
- **Sin cambios en la fábrica** desde el 2026-11-09 (`C:\AI\marketing\fill-game-marketing\fabrica`, mismas fechas de archivo): siguen hechas H1, H2, H4, H5 y H8. `contador` sigue con los modos `vertidos` y `quedan` (H16 por hacer).
- **H3, H11, H14, H16 y H17:** siguen sin hacer.
- **Nuevas:** H18 (tarjeta con barra de búsqueda) y H19 (cierre con dos miniaturas). Los vídeos 19 y 20 (F16) no esperan ninguna herramienta.

**Revisión del 2026-12-14:**
- **Sin cambios en la fábrica** desde el 2026-11-09 (`C:\AI\marketing\fill-game-marketing\fabrica`): siguen hechas H1, H2, H4, H5 y H8.
- **H3 (pantalla partida):** sigue sin hacer. **H11 y H14:** el banco solo tiene `s2-grande-l303` en es.
- **Nuevas:** H16 (contador que sube) y H17 (lote de la serie numerada). Los vídeos 15, 16 y 17 no esperan ninguna herramienta.
**Revisión del 2026-11-23:**
- **Hechas** (están en `C:\AI\marketing\fill-game-marketing\fabrica`): H1, H2, H5 y H8 (`efectos.py`), H4 (`montar_hf.py`) y la detección de atascos (`atasco.py`, con las tomas `s4-atasco-marea-l39` y `s4-atasco-rescate-l39` ya grabadas).
- **H3 (pantalla partida):** sigue sin hacer; no hay modo `partida` en `montar.py` ni en `montar_himno.py`.
- **H11:** sigue faltando `s2-grande-l303` en en y pt.
- **Nuevas:** H14 (segundo nivel grande) y H15 (toma diaria del Reto del río).

**Revisión del 2026-11-16:**
- **H4 (bucle sin costura):** hecho en `montar_hf.py` (`cerrar_bucle`); el vídeo 2 ya no espera herramienta.
- **H3 (pantalla partida):** sigue sin hacer.
- **H11:** sigue faltando `s2-grande-l303` en en y pt.

**Revisión del 2026-11-09:**
- **H3 (pantalla partida):** sigue sin hacer; no hay modo `partida` en `montar.py` ni en `montar_himno.py`.
- **H4 (bucle sin costura):** parcial. `montar_himno.py` admite `"bucle"` en el audio (sin fundidos), pero aún no busca el fotograma final parecido al inicial ni funde las imágenes.

**Prioridad (actualizada el 2026-11-05 con las decisiones del dueño):**
1. ~~H5, H1 y H2~~: hechas el 2026-11-05 (`fabrica.md` §3.1).
2. ~~H8~~ (hecho el 2026-11-05) y ~~H4~~, el bucle (hecho en `montar_hf.py`; vídeo 2).
3. H3 (vídeo 6).
4. H6 y H7 (vídeo 7). Ya no dependen de decisiones.
5. H10 antes de la semana 3.

## 6. Decisiones del dueño (todas tomadas el 2026-11-05; registro en `decisiones.md`, añadido de D-066)

1. **Toque dibujado (H8):** sí, como icono estilizado (un círculo que pulsa o un puntero plano), nunca una mano realista.
2. **Q-MK-S0-1:** voz y música de IA permitidas, siempre con la etiqueta de cada red. La voz es diseñada y no clona a nadie.
3. **Memes de personajes (F7):** sí, con tono ligero, sin burla ni presión para volver.
4. **Lote 1:** los 5 del viaje quedan descartados. Se rehace con los formatos F1-F7 y con la duración de §1 bis.
