# Migración a la cuenta de Play de Parallext (2026-11-08)

Las apps pasan de la cuenta de desarrollador vieja (dueño support@parallext.com; perfil de cobros de AUTOMATION AI S A S, Colombia, que no se puede cambiar) a una **cuenta nueva de Parallext, LLC** con dueño **nir@parallext.com**. Se hace por la transferencia de apps de Google.

- **Se transfieren solas:** el paquete `com.parallext.tintalu` (y `cloud.parallly.mobile`), los usuarios, las reseñas, las estadísticas y la clave de firma de apps.
- **No se transfieren:** los vínculos de Google Cloud, Firebase, Play Games y AdMob, los usuarios con permisos (cuentas de servicio incluidas) y los testers.
- **Código y backend:** no cambian, mientras se reutilicen el proyecto de Cloud/Firebase `tintalu` y la misma app de AdMob. Ni el código, ni la CI, ni `infra/` usan el ID de la cuenta vieja ni el texto «Automation AI».

## Estado (2026-11-08)
- **Cuenta nueva creada:** **Parallext Studio**, dueño nir@parallext.com. Tiene el perfil de pagos PARALLEXT, LLC como identidad y como perfil de cobros. Están verificados la identidad, parallext.com y los teléfonos, y el estado de comerciante está declarado.
- **Nombre del desarrollador provisional:** «Parallext Studio». «Parallext, LLC» lo ocupa la cuenta vieja, y «Parallext» a secas, una cuenta ajena.
- **Transferencia de Tintalú y Parallly:** enviada desde la cuenta vieja y aceptada en la nueva el 2026-11-08. **Google la está revisando (unos 2 días hábiles).**
  - El 2026-11-09, Soporte de Play avisó a las dos cuentas de que la procesará pasados 2 días hábiles, sin forma de acelerarla. Los datos financieros y los pedidos anteriores se quedan en el perfil de pagos viejo. En 2026 los ingresos cuentan para los dos grupos de cuentas en el tope del 15 %.
  - Los ID de transacción del registro se escriben con el prefijo «PDS.», porque sin él Play los rechaza.
- **Soporte de pagos de Play (2026-11-08):** confirmó que no se puede cambiar el perfil de comerciante de la cuenta vieja y que la tasa de 25 USD de esa cuenta se reembolsa al cerrarla.
- **Cuenta nueva, ya hecho:**
  - support@ es administrador.
  - La cuenta bancaria de Mercury está agregada, a la espera del depósito de prueba.
  - El **W-8BEN** del dueño está enviado (LLC no considerada de un solo socio con dueño colombiano, según Globalfy), con PARALLEXT LLC como entidad no considerada y un comprobante de domicilio.
  - Grupo de cuentas «Parallext Studio» creado, con la cuenta vieja declarada.
- **Transferencia completada el 2026-11-11.** Tintalú y Parallly están en Parallext Studio. Comprobado ese día con nir@:
  - Play Integrity sigue vinculado al proyecto 459140125724 (`tintalu`).
  - La SHA-256 de la firma de apps sigue siendo `47:AA:70:B5:…:CC:5E`.
  - Play Games llegó con el mismo proyecto 459140125724, publicado, con los juegos guardados y sus 2 credenciales Android publicadas.
  - AdMob sigue vinculado a `com.parallext.tintalu` (verificada, «Lista»).
  - La cuenta bancaria de Mercury ya no aparece como «Sin verificar».
  - Firebase › Integraciones › Google Play no estaba vinculado antes y no se usa, así que se deja igual.
  - Testers de licencia: se creó la lista «Solo dueño» (la cuenta del dueño) con RESPOND_NORMALLY, y es también la lista de la pista interna (versión 10003, activa).
  - Cuenta de servicio de verificación de compras de `tintalu`: invitada y **activa** el 2026-11-11, solo en Tintalú, con «Ver la información de la app», «Ver los datos financieros» y «Administrar los pedidos y las suscripciones».
  - Declaración de comerciante a nivel de app:
    - Tintalú: guardada con «Sí» y `https://tintalu.com/terminos/`. El cambio está en «Cambios que aún no se enviaron a revisión» y falta que el dueño pulse «Enviar 1 cambio a revisión». Con la publicación administrada, cuando Google lo apruebe hay que pulsar también «Publicar».
    - Parallly: «Sí» y `https://parallly-chat.cloud/terms` (la página «Términos del servicio | Parallly»).
    - **Las dos, enviadas a revisión el 2026-11-11.** Tintalú tiene la publicación administrada: cuando Google la apruebe, pulsar «Publicar».
  - Cuenta bancaria verificada el 2026-11-09. El W-8BEN sigue «En revisión», enviado el 2026-11-08. La notificación «problema urgente con tu cuenta de pagos» es del 8 de noviembre.
  - **W-8BEN, 2026-11-23:** Google lo devolvió con «Acción requerida» porque los documentos no coincidían: el comprobante de domicilio no traía la dirección completa y pedían la explicación por escrito de no residente. El dueño subió un solo PDF con tres documentos: la explicación por escrito de no residente, un documento de identidad y un documento fiscal colombiano con la dirección completa. El W-8BEN volvió a «En revisión».
  - **W-8BEN, 2026-12-04: rechazado otra vez («Acción requerida»).** El motivo: «el país emisor del documento no coincide con el del perfil de pagos». El perfil de pagos es de EE. UU. y los documentos son colombianos. Google vuelve a pedir la explicación por escrito y un documento oficial, pero solo deja subir un archivo. Siguiente paso: consultarlo con Globalfy y escribir al soporte de Google Payments, siempre por escrito. Apple tiene el mismo problema: App Store Connect solo ofrece el W-9 a Parallext, LLC (Disregarded Entity, dueño no estadounidense), y el IRS pide en ese caso el W-8BEN del dueño. El W-9 no se firmó. El 2026-12-04 el dueño escribió a Globalfy por el chat de la app (respuesta en horario de oficina de Orlando, por correo) y envió a Finanzas de Apple (Reports and Payments › Tax and Banking Setup › Contact Finance) la petición del W-8BEN, citando la línea 1 de las instrucciones del W-9. Apple confirmó la recepción; según los foros, Finanzas tarda de 2 semanas a varios meses.
- **Cierre de la cuenta vieja (decisión del dueño del 2026-11-11, en lugar de borrar su grupo):**
  - No hay botón para cerrarla: una cuenta que publicó apps se cierra **respondiendo al correo de transferencia completada** (ayuda de Play, answer 13634081).
  - **Enviada por el dueño el 2026-11-11** la respuesta en inglés desde support@: pide el cierre de la cuenta vieja y el reembolso de 25 USD que confirmó Soporte de pagos. Falta la respuesta de Google.
  - La cuenta vieja no tenía informes financieros para descargar.
  - **2026-11-16:** Google pidió quitar los nombres de paquete en borrador de la cuenta vieja (Verificación de desarrolladores de Android). Se quitaron los dos, `com.parallext.tintalu` y `cloud.parallly.mobile`; en Parallext Studio siguen «Registrada» con 3 claves cada uno. La respuesta está como borrador en el Gmail de support@ y la envía el dueño.
  - Desde el 14 de noviembre, el cambio de Tintalú (la declaración de comerciante) está aprobado y falta que el dueño pulse «Publicar».
  - El nombre de la cuenta vieja se cambió a «Automation AI SAS» y Google lo está revisando. Cuando lo apruebe, «Parallext, LLC» queda libre para Parallext Studio.
  - Antes de enviar el correo, descargar de la cuenta vieja los informes financieros (Descargar informes › Financieros).
  - Con la cuenta vieja cerrada, cancelar si sigue pendiente la solicitud de grupo de Parallext Studio y pulsar «Revisar e inscribirse» en el 15 %.
- **Pendiente tras la transferencia:**
  - Borrar el grupo viejo «AUTOMATION AI S A S» y aceptar la solicitud del grupo nuevo, o cerrar directamente la cuenta vieja.
  - Inscribir la cuenta nueva en el programa del 15 %.
- **Para que la transferencia pasara, la cuenta receptora necesitó:** perfil de cobros activo (las apps tienen compras dentro de la app), verificación completa y estado de comerciante declarado.

## 0. Antes de crear la cuenta
- [ ] Iniciar sesión con nir@parallext.com en Chrome.
- [ ] En pay.google.com, con support@ y el perfil **PARALLEXT, LLC**, añadir a nir@parallext.com como administrador en **Usuarios de pagos**.
- [ ] Apuntar el **ID de transacción del registro** de la cuenta vieja: en pay.google.com › Actividad, buscar «Google Play Developer» y quitarle el prefijo.

## 1. Crear la cuenta (lo hace el dueño)
- [ ] En play.google.com/console/signup, con nir@: tipo **Organización** y elegir el perfil de pagos de PARALLEXT, LLC.
- [ ] Pagar los 25 USD y apuntar el ID de transacción.
- [ ] Nombre del desarrollador: «Parallext, LLC». Contacto público: support@parallext.com.
- [ ] Invitar a support@parallext.com como administrador.
- [ ] Declarar el estado de comerciante.
- [ ] Perfil de cobros: cuenta bancaria de Parallext y W-9.

## 2. Transferir las apps
- [ ] En play.google.com/console/developers/app-transfer, dar las dos cuentas con sus ID de transacción. Se transfieren Tintalú y Parallly.
- [ ] Antes, descargar de la cuenta vieja los informes de ingresos y de ventas, porque no se transfieren.
- [ ] Aceptar la solicitud desde la cuenta nueva. Google responde en unos 2 días hábiles.

## 3. Volver a conectar en la cuenta nueva
1. [ ] **Cuenta de servicio de la Play Developer API** (secreto de AWS `af-prod/play-service-account`, la que usan `verifyPurchase` y `voidedPurchasesJob`): en Usuarios y permisos, invitar su correo, solo con permisos sobre Tintalú: «Ver información financiera» y «Gestionar pedidos y suscripciones». Comprobar que la Google Play Android Developer API sigue activa en `tintalu`. **Crítico:** sin esto no se acredita ninguna compra, y los permisos pueden tardar hasta un día. Ver `publicar-play-console.md:417-432`.
2. [ ] **API de Play Integrity:** en Integridad de la app, vincular el proyecto de Cloud `tintalu`. **Crítico:** de él dependen las compras, el borrado de cuenta y la Liga. Ver `publicar-play-console.md:236`.
3. [ ] **Firma de apps:** comprobar que la SHA-256 de la clave de firma sigue siendo `47:AA:70:B5:…:CC:5E`. App Check no se toca.
4. [ ] **Play Games:** conectar el proyecto de juegos al **mismo** proyecto de Cloud `tintalu`, para conservar el `app_id` 459140125724. Revisar las credenciales Android y los testers, y publicar la configuración. Si el `app_id` cambiara, habría que regenerarlo con `AF.EditorTools.PlayGamesProjectSetup.Apply`. Ver `publicar-play-console.md:237-259`.
5. [ ] **Testers de licencia:** la cuenta del teléfono de pruebas, con RESPOND_NORMALLY.
6. [ ] **Pista interna:** la lista «Solo dueño».
7. [ ] **AdMob:** volver a vincular la app `ca-app-pub-2916158449453694~9925643748` a la ficha de Play y comprobar `app-ads.txt`.
8. [ ] **Firebase › Integraciones › Google Play:** vincularlo si se usa.
9. [ ] **Programa del 15 %:** crear el grupo de cuentas con la cuenta nueva o inscribirla, porque si no la comisión sube al 30 %.
10. [ ] **Declaración de las leyes de las tiendas de EE. UU.:** revisarla.
11. [ ] **Notificaciones por correo y de Android vitals.**

## 4. Comprobar y cerrar
- [ ] Repetir en la pista interna la prueba de `publicar-play-console.md` §15: compra, Play Games, «Eliminar cuenta y datos» y la Liga.
- [ ] Actualizar la documentación (`publicar-play-console.md`, `pendientes-del-dueno.md`) y los textos legales, quitando a AUTOMATION AI S.A.S como editora (D-048).
- [ ] Cerrar la cuenta vieja y pedir el reembolso de sus 25 USD.
