# Seguridad de las API y de las integraciones

Cómo se protegen las interfaces entre servicios, la que expone la Web y las que conectan con terceros. Se apoya en el **OWASP API Security Top 10:2023** y en RNF16, RNF17, RNF21 y AD24 a AD26.

## 1. Principios

1. **Cada servicio protege su propia puerta.** Que otro servicio ya haya validado algo no exime de volver a validarlo.
2. **Nada que venga de fuera es confiable:** ni la entrada del usuario, ni la respuesta de un tercero, ni un aviso entrante.
3. **El contrato es estrecho.** Los esquemas aceptan solo los campos esperados; el resto se rechaza.
4. **Por defecto se niega.** Un error o una dependencia caída nunca abren un acceso (SEG-04).
5. **Los límites existen en dos niveles:** el borde frena el ruido y la Aplicación aplica reglas de negocio (AD24).

## 2. Riesgos de API aplicados a BabelHub

| Riesgo (API Top 10:2023) | Dónde aplica | Control |
| :--- | :--- | :--- |
| **API1 Autorización de objeto** | Pedidos, biblioteca, cuenta, inventario por sucursal | Propiedad y alcance comprobados en la Aplicación con la identidad de la credencial, no con identificadores recibidos (CTL-24). |
| **API2 Autenticación rota** | Ingreso, recuperación, segundo factor | Bloqueo temporal, respuesta uniforme, códigos de un solo uso (IDE-03, IDE-17 a IDE-19). |
| **API3 Autorización de propiedades** | Respuestas con datos de usuarios o de costos | DTOs específicos por rol; no se devuelven entidades de dominio; asignación masiva prohibida (CTL-11). |
| **API4 Consumo de recursos sin límite** | Todas las rutas, búsquedas, asistente | 100 solicitudes por minuto por usuario; paginación con tope; tamaño máximo de cuerpo y de consulta (SEG-05, ASI-14). |
| **API5 Autorización de función** | Funciones administrativas | Rol en la credencial y segundo factor del personal (IDE-20). |
| **API6 Flujos de negocio sensibles sin protección** | Reservas, descargas, recuperación | Una reserva activa por cliente y 5 por hora; 10 solicitudes de descarga por hora; límites en la recuperación (SEL-13, SEL-14, BIB-15, IDE-19). |
| **API7 Falsificación de solicitudes del servidor** | Cualquier llamada que reciba una URL | El sistema no consulta direcciones indicadas por el usuario. Si se agregara, se permite solo una lista de destinos. |
| **API8 Configuración incorrecta** | Cabeceras, CORS, errores, puertos | Cabeceras de seguridad (WEB-18), errores uniformes (SEG-03), bases sin puertos publicados (RNF06). |
| **API9 Gestión inadecuada del inventario de API** | Versiones y rutas | Rutas versionadas (`/api/<servicio>/v1/...`); cada servicio publica su contrato; las versiones retiradas se apagan, no se dejan activas. |
| **API10 Consumo inseguro de API de terceros** | Mercado Pago, WhatsApp, almacén, proveedor de LLM | Tiempos de espera, validación de formato, tratamiento de la respuesta como no confiable (SEG-13, SEG-14). |

## 3. Reglas para las rutas

| Tema | Regla |
| :--- | :--- |
| Autenticación | Toda ruta, salvo catálogo público, Libro de Reclamaciones, ingreso, registro y recuperación, exige credencial válida. |
| CORS | Los servicios no se exponen al navegador; la Web llama desde el servidor. No se habilita CORS abierto. |
| Contenido | Solo `application/json` en las API; la Web usa formularios con protección CSRF. |
| Tamaño | Límite de cuerpo por ruta; las portadas se validan por tipo y tamaño (CTL-14). |
| Paginación | Tope máximo de elementos por página; ordenamiento sobre campos permitidos. |
| Errores | `application/problem+json` con `code` estable e identificador de seguimiento; nunca trazas (SEG-03). |
| Idempotencia | Las operaciones con efectos externos (cobros, reservas, reembolsos) llevan clave de idempotencia persistida (AD23). |
| Registro | Se registra el identificador de la solicitud, la ruta, el usuario y el resultado; no se registran cuerpos con datos sensibles (SEG-10). |

## 4. Límites de uso (RNF17, AD24)

| Operación | Límite | Nivel | Spec |
| :--- | :--- | :--- | :--- |
| API en general | 100 solicitudes por minuto por usuario | Borde y Aplicación | SEG-05 |
| Ingreso | 5 fallos en 15 minutos por combinación de cuenta y origen; bloqueo de 15 minutos | Aplicación | SEG-06 |
| Reservas | 1 temporal pendiente y 5 por hora por cliente; 10 por hora por origen; 30 líneas y 20 unidades por línea | Aplicación | SEL-13, SEL-14, SEL-19, SEL-40 |
| Descargas | 10 solicitudes de enlace por hora | Aplicación | BIB-15 |
| Asistente | Solo clientes con sesión; 10 consultas por minuto y 100 en 24 horas por cliente; 5 consultas simultáneas al proveedor y 30 segundos por llamada; tope de gasto estimado de US$ 2 por día (hora de Lima), que alcanzado o sin poder medirse deja el asistente no disponible hasta el día siguiente; apagado de emergencia por configuración (rige al reiniciar); verificación de persona en la página del asistente ante un origen automatizado | Aplicación | ASI-09, ASI-19, ASI-20, ASI-24, ASI-25, ASI-33, SEG-31 |
| Códigos de un solo uso | 3 solicitudes por hora por correo y por origen; 5 intentos por código | Aplicación | SEG-19, IDE-19 |
| Segundo factor | 5 códigos incorrectos en 15 minutos por cuenta y origen, y 10 por hora por cuenta desde cualquier origen, bloquean 15 minutos | Aplicación | SEG-20, SEG-29 |
| Sugerencias del buscador | 20 peticiones por minuto por usuario u origen; no cuentan para los límites generales | Aplicación | BUS-22, DD-195 |
| Libro de Reclamaciones | 3 hojas por hora por origen | Aplicación | REC-11 |
| Envíos | 60 consultas y 30 operaciones por usuario y minuto; 30 solicitudes de guía por minuto al operador en total (compartido) | Aplicación | SEG-05, SEG-07 |
| Libro de Reclamaciones | 3 hojas por hora por origen (la clave del formulario es la idempotencia: repetirla no cuenta); 60 consultas de hojas por usuario y minuto | Aplicación | REC-11, REC-14 |
| Cobro (`POST /checkout/pago`) | 5 intentos por intención y hora, 10 por cuenta y hora y 20 por origen y hora (valores iniciales y configurables; el intento repetido con la misma clave no consume cupo); **falla cerrada** si el almacén de contadores no está disponible: una operación de dinero no depende de un contador local | Aplicación | PAG-17, SEG-05, SEG-07, SEG-26 (AM38) |
| Avisos de la pasarela (`POST /api/ecommerce/v1/integraciones/pasarela/avisos`) | 120 por origen y minuto, **antes** de verificar la firma; cuerpo de hasta 16 KiB; la entrada no existe mientras no haya un esquema de firma verificable | Aplicación y borde | PAG-19, SEG-05 |
| Registro de cuentas | 3 cuentas nuevas por hora por origen | Aplicación | SEG-24 |
| Corrección del nombre | 5 por hora y cuenta, de cualquier rol (confirmado por la persona el 2026-11-21, configurable; acota el inflado de la auditoría) | Aplicación | IDE-98 |
| Origen no determinable | Un «origen desconocido» único con los mismos límites por origen | Aplicación | SEG-23 |
| Caída del almacén de contadores | Ingreso, registro, códigos, reservas y descargas se rechazan; las demás operaciones usan un límite local | Aplicación | SEG-26 (los límites de Envíos tienen respaldo local: con el almacén caído caen al límite local y solo fallan cerrado con «no disponible» si tampoco responde) |

**Respuesta uniforme:** al exceder un límite la respuesta tiene siempre la misma forma, incluye una espera sugerida y no revela información de cuentas. Cada exceso se registra como evento de seguridad (SEG-08).

## 5. Integraciones con terceros

| Integración | Dirección | Autenticación | Validación | Falla |
| :--- | :--- | :--- | :--- | :--- |
| **Almacén de objetos (subidas del Catálogo)** | Saliente: guardar y leer portadas y libros por el servidor (el navegador nunca recibe una credencial ni una URL del almacén para subir). | Credencial `catalogo-archivos` del entorno, distinta de la de la Biblioteca. | El tipo real se detecta por los primeros bytes **antes** de escribir (EPUB y PDF hasta 50 MiB; JPEG, PNG y WebP hasta 2 MiB y con dimensiones máximas); el cuerpo se limita por ruta (413). Un máximo de 4 subidas simultáneas (2 por usuario), cada una de hasta 15 minutos. | `ECO-SERVICIO-NO-DISPONIBLE` (503); la fila pendiente se descarta a las 24 horas. |
| **Mercado Pago (pago)** | Saliente (`MercadoPagoPasarelaDePago`): crear la orden (API de Orders) con el `intentoId` como `X-Idempotency-Key` y `external_reference`, consultar por `external_reference` (`/v1/payments/search`) y, conocido el id, la orden, y crear reembolsos con el `reembolsoId` como clave de idempotencia, con `Authorization: Bearer` del Access Token, 10 s por llamada, cortacircuito y **sin reintentar el cobro ni el reembolso**. Un rechazo llega como HTTP 402 con la orden en el cuerpo. Entrante: la entrada de avisos **queda deshabilitada mientras no haya secreto configurado** (no se registran webhooks por ahora, PAG-60); con secreto, solo adelanta la consulta si la cabecera `x-signature` (HMAC-SHA256 del manifiesto con `data.id`, `x-request-id` y la marca) es válida y de menos de 5 minutos. | Access Token en el entorno (`BABELHUB__Pagos__LlavePrivada`), Public Key (`BABELHUB__Pagos__LlavePublica`, la única que llega al navegador) y ambiente declarado (`BABELHUB__Pagos__Ambiente`: `pruebas` solo en `Development` y `Test`, `produccion` solo en `Production`); el prefijo de la credencial ya no distingue el ambiente (las de prueba de Perú también empiezan con `APP_USR-`); secreto de avisos en `BABELHUB__Integraciones__mercadopago__Secreto`; un aviso nunca da por aprobado un pago: siempre se confirma por consulta (PAG-19, PAG-60). | El importe lo calcula el servidor; la respuesta se trata como no confiable (tope de 256 KiB, id con forma exacta, importe, moneda y referencia opaca del intento comparados antes de aprobar); a Mercado Pago solo viajan importe, moneda, correo de la cuenta, token y referencia opaca, más el documento y el celular de Yape si los exige (PAG-30); el OTP de Yape nunca sale del navegador (PAG-56). | El pago queda pendiente de confirmación y se consulta cada minuto (PAG-07, PAG-18); un cobro con datos divergentes que la pasarela confirma cobrado queda «por conciliar» (PAG-58, PAG-67); un reembolso dudoso queda pendiente y visible (DD-97). |
| **n8n y Evolution API (WhatsApp)** | Saliente: enviar mensaje. Entrante: estado de entrega. | Secreto compartido; paneles no expuestos a Internet. | Se ignoran mensajes sin firma o fuera de formato. | Reintentos con esperas crecientes; nunca interrumpe un caso de uso (NOT-04). |
| **Almacén de archivos** | Saliente: generar URL firmada; entrante: ninguna (el navegador descarga directo). | Llave del almacén en el entorno; permisos solo de lectura para firmar. | La URL firmada caduca en 5 minutos como máximo. | Se informa el problema, no se consume una descarga (BIB-13). |
| **Servicio de envío (operador logístico)** | Saliente: crear u obtener la guía con una **clave de solicitud** (idempotente: repetirla devuelve la misma guía). **No consulta el seguimiento**: logística marca en reparto y entregado a mano y no hay fecha estimada (ecommerce-envios D11). | Llave en el entorno cuando se elija un operador. Hoy no hay operador real: el operador nulo (por defecto) falla cerrado y el simulador corre en `Development`, `Test`, `Staging` y `Production` (no hay operador real: DD-22, DD-88; la tienda ya no lo anuncia desde el 2026-12-04: `ecommerce-pagos` PAG-42 y D36). La guarda de arranque por `Envios:Operador` existe y está probada, pero **se conecta al anfitrión con COMP-1**; el plazo, el cuerpo sin registro y el contacto solo en el cuerpo son **obligaciones del adaptador real** (T14b). | Número de guía de 6 a 40 caracteres alfanuméricos y guion; plazo de 10 segundos; el contacto del destinatario (nombre, dirección y teléfono) solo va en el cuerpo y no se registra; un número repetido de otro envío se trata como falla y se alerta. | El envío sigue pendiente de guía y **el reintento está a cargo de logística** (la misma clave recupera la guía si se perdió la respuesta, ENV-18); no hay reintento automático. Tope de 30 solicitudes por minuto en total. |
| **Proveedor de correo** | Saliente: enviar el código de un solo uso o la respuesta a una hoja de reclamación. | Credencial de aplicación de la cuenta de Gmail en el entorno; sin dominio propio por ahora. | Se valida la aceptación del servidor SMTP y el tiempo de espera; el mensaje de seguridad solo lleva el código. | Código: la persona reintenta, sin cola ni almacenamiento fuera de Identidad (AD30). Respuesta a un reclamo: queda guardada y la administración reintenta (REC-13). |
| **Proveedor de LLM** (Anthropic) | Saliente: consulta, con 30 segundos por llamada y 5 simultáneas (ASI-20). | Llave en el entorno, `BABELHUB__Asistente__Credencial__Llave` (opcional: sin ella el asistente queda con el adaptador nulo y dice «no disponible»). | La respuesta se trata como texto no confiable (RNF22): se muestra como texto plano, los enlaces los pone el servidor y se descarta una cifra, un plazo, una dirección web o un título que no está en la fuente (ASI-12, ASI-17, ASI-35). | El asistente informa que no está disponible (ASI-07). |

## 6. Webhooks entrantes

Un aviso entrante debe: (1) venir de una ruta que no se anuncie públicamente, (2) llevar un secreto o una firma que se verifique en tiempo constante, (3) tener un formato validado, (4) ser idempotente (repetirlo no duplica el efecto) y (5) registrarse. Si falla cualquier paso, se rechaza y se registra (SEG-12). Un aviso de pago nunca basta por sí solo para entregar un libro digital: el estado se confirma con la pasarela.
