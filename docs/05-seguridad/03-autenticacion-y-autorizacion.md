# Autenticación y autorización

Describe cómo se identifica a las personas y a los servicios, cómo viaja la identidad y cómo se decide qué puede hacer cada uno. Desarrolla AD22 y los requisitos RNF05 y RNF15; el comportamiento exacto está en `identidad-seguridad` (IDE) y `transversal-seguridad` (SEG).

## 1. Modelo

```mermaid
sequenceDiagram
participant N as Navegador
participant W as Web (servidor)
participant I as Identidad
participant S as Servicio de negocio
N->>W: Formulario de ingreso (TLS)
W->>I: Credenciales
I-->>W: Credencial de acceso (15 min) y renovación (7 días)
W-->>N: Cookie de sesión (HttpOnly, Secure, SameSite)
N->>W: Solicitud con cookie
W->>S: Solicitud con la credencial de acceso (solo servidor)
S->>S: Verifica firma, vigencia, rol y alcance
S-->>W: Respuesta
W-->>N: Página
```

La credencial **nunca llega al navegador** (AGENTS.md, regla 9). El navegador solo guarda una cookie de sesión opaca. Los servicios validan la firma y la vigencia por sí mismos, sin consultar a Identidad en cada solicitud (IDE-10).

## 2. Credenciales de las personas

| Elemento | Decisión | Fuente |
| :--- | :--- | :--- |
| Credencial de acceso | Firmada, de **15 minutos**, con rol y sucursal. | AD22, IDE-02 |
| Renovación | De **7 días** para el cliente y **8 horas** para el personal, revocable; también se revoca al cambiar la contraseña, el correo o el segundo factor (IDE-44); se invalida al cerrar sesión, al desactivar al usuario y al restablecer la contraseña. | AD22, IDE-08, IDE-14, IDE-18 |
| Contraseña | Mínimo 10 caracteres, fuera de listas comunes o filtradas, sin reglas de composición (guía NIST 800-63B); resumen robusto con sal. | IDE-09, IDE-15, RNF15 |
| Clave de firma | Solo el módulo Identidad posee la clave de firma y publica la de verificación; la credencial lleva el identificador de la clave y el algoritmo es fijo. Rota cada 90 días o ante sospecha; la clave comprometida y sus renovaciones se dejan de aceptar en 5 minutos como máximo: cada servicio renueva su caché de claves y revocaciones al menos cada 5 minutos y rechaza toda credencial si no puede renovarla. | IDE-35, IDE-36, IDE-61 |
| Protección del segundo factor | El secreto TOTP se guarda cifrado y los códigos de respaldo solo como resumen; un código ya usado en su ventana se rechaza y se acepta un desfase de una ventana; hasta presentar el segundo factor solo se puede configurarlo o presentarlo. El bloqueo por fallos es por cuenta y origen. | IDE-40 a IDE-42, SEG-20 |
| Aviso de cambio | Al cambiar o restablecer la contraseña llega un aviso al correo, sin la contraseña. | IDE-45 |
| Renovación | Opaca, validada en el módulo Identidad; hereda el vencimiento absoluto del ingreso (7 días cliente, 8 horas personal) y no lo extiende. Si Identidad la rechaza, la interfaz web cierra la sesión. | IDE-46, WEB-32 |
| Reto del segundo factor | Entre la contraseña y el código hay 5 minutos; además del bloqueo por cuenta y origen, 10 códigos incorrectos por hora en la cuenta la bloquean 15 minutos. Un código TOTP no se reutiliza en su ventana y se acepta un desfase de una ventana. | IDE-41, IDE-42, IDE-51, SEG-29 |
| Cambio de correo según riesgo | Para un usuario de cualquier rol, el cambio exige la contraseña actual y, si tiene el segundo factor activo, un código; el correo anterior sigue vigente hasta verificar el nuevo con un código. Desde un dispositivo reconocido y una región habitual se aplica al verificarlo, revoca las demás sesiones y se avisa en la cuenta, al correo nuevo y al anterior (una alerta crítica, sin enlaces ni el correo nuevo: es la única señal para quien no hizo el cambio). Desde un dispositivo o región no reconocidos no se aplica, se congelan los cambios sensibles de ese dispositivo y se alerta por el correo anterior y con un aviso en la cuenta (WhatsApp no se usa); el titular lo confirma o rechaza en 24 horas desde un dispositivo reconocido. | IDE-97, IDE-53 a IDE-55, IDE-94 |
| Cancelación de cuenta | Con pendientes se aplaza hasta cerrarlos, con aviso por correo, reconfirmación con contraseña en 7 días, tope de 30 días desde la solicitud y posibilidad de desistir; exige contraseña y segundo factor; revoca renovaciones y cancela avisos. | IDE-27, IDE-28, IDE-47, IDE-68 |
| Textos legales | Identidad guarda la versión vigente y valida la aceptación; sin aceptar la nueva no se pagan ni se hacen cambios sensibles. | IDE-43, IDE-57, IDE-58 |
| Contexto de lectura del asistente | 5 minutos, sin renovación, con el único alcance de leer los pedidos del cliente en el módulo de pedidos. Sin consumidor en esta versión: el estado de pedidos del asistente queda diferido a una versión posterior y el asistente no lo pide (ASI-04). | IDE-33 |
| Bloqueo | 5 fallos en 15 minutos bloquean temporalmente el ingreso; la respuesta no distingue si la cuenta existe. | IDE-03, SEG-06 |
| Segundo factor | TOTP obligatorio para el personal (encargado, logística y administrador central) y opcional para el cliente; recuperar la contraseña no lo desactiva; la administración puede restablecerlo. | IDE-20, IDE-37, IDE-38 |
| Verificación del correo | Código de un solo uso por correo al registrarse o cambiar el correo; el correo sin verificar no permite recuperar el acceso ni iniciar un pago (frena el registro masivo para acaparar stock). | IDE-01, IDE-16, IDE-29, CAR-21 |
| Registro | Máximo 3 cuentas nuevas por hora por origen; se aceptan los términos y la privacidad con su versión y fecha. | SEG-24, IDE-34 |
| Sesión web | 30 minutos de inactividad renovables con cada interacción; máximo absoluto de 7 días (clientes) u 8 horas (personal); identificador nuevo al ingresar e invalidado al cerrar o vencer. La sesión vive en el servidor; la cookie solo lleva un identificador opaco. | WEB-27, WEB-28, WEB-19 |
| Recuperación del cliente | Código de un solo uso (10 minutos, 5 intentos, 3 solicitudes por hora) enviado al correo verificado; al restablecer se revocan todas las renovaciones. | IDE-17 a IDE-19, SEG-19 |
| Recuperación del personal | La restablece el administrador central con una contraseña temporal de un solo uso, auditada. | IDE-23 |
| Segundo factor de la única administración | Si perdió el dispositivo y los códigos y ninguna otra administración puede ingresar, quien opera la instalación lo restablece con una orden de consola en la VM: sin tocar la contraseña, con las sesiones cerradas, auditoría y aviso por correo. | RSF-01 a RSF-16 |
| Códigos de respaldo | 8 códigos de un solo uso del segundo factor, para el personal y para el cliente que lo active. | IDE-21, IDE-22, IDE-37 |

**Riesgo conocido:** quien controle el correo de una cuenta puede recuperarla (AM03, riesgo residual medio). Se mitiga con el código corto, el límite de intentos y solicitudes, el aviso de cambio de contraseña y el cambio de correo que exige la contraseña actual y, con segundo factor, un código (IDE-97). El correo sale por una cuenta de Gmail sencilla con MailKit (B08, cerrado el 2026-11-12).

## 3. Identidades de servicio y contextos entre módulos

| Caso | Mecanismo |
| :--- | :--- |
| E-commerce → Inventario | Se reenvía la credencial del usuario para acciones del usuario; para tareas de fondo (expiración de reservas, reintentos) se usa una credencial de servicio de mínimo privilegio. |
| Inventario → E-commerce (aviso de traslado recibido) | Credencial de servicio de mínimo privilegio. |
| Módulo → módulo (mismo proceso) | Contexto del actor que origina la llamada; no hay credenciales por la red y la autorización se vuelve a comprobar en cada módulo. |
| Asistente → catálogo e Identidad | Contexto del cliente con sesión, de solo lectura, en el mismo proceso: obras y disponibilidad por el contrato público del Catálogo, y estado de la cuenta y textos aceptados por el de Identidad. No usa Pedidos: el contexto de 5 minutos limitado al propio cliente (IDE-33) queda sin consumidor mientras el estado de pedidos del asistente esté diferido. |
| Asistente → disponibilidad | Por el contrato público del Catálogo, que consulta al Inventario; el asistente no tiene cliente propio del Inventario ni acceso a las bases de datos. |
| Credenciales de servicio | Son secretos estáticos por alcance (uno por tarea y par de servicios), guardados como secretos del entorno de cada contenedor y rotados a mano (PLA-43 las rota al restaurar); cada servicio valida el alcance de la que recibe. Identidad no las emite: IDE-30 se ajusta en el plan de identidad. |
| Origen reenviado | La Web reenvía al Inventario la dirección del cliente final solo con una credencial de servicio de alcance «origen reenviado», además de la credencial del usuario cuando existe; sin ella el Inventario la ignora, usa la huella de la dirección directa en un cubo propio sin los límites por origen, incluido el de reservas (SEL-19), le aplica un **tope general propio de 120 solicitudes por minuto** por esa huella (`solicitudes-por-huella-directa`, configurable; nunca se omite, de modo que otro cliente de la Web con credencial de origen no se ve afectado) y registra un evento sin la dirección reenviada (SEG-17, SEG-32). La réplica de gestión, que es la misma imagen del E-commerce, usa la misma credencial. |
| Alcances de la credencial de servicio | Cada credencial es un secreto estático de al menos 32 bytes, distinto por alcance, enviado en `X-Credencial-De-Servicio` (el origen reenviado, en `X-Credencial-De-Origen`), comparado en tiempo constante contra la actual y la anterior (sin cortar al primer acierto) y con rotación en dos pasos (ver abajo). La llamada va por **HTTPS** (la credencial viaja en una cabecera); una llamada sin credencial, con una de otro alcance o a una operación cuyo alcance no está en la matriz recibe el mismo 401 uniforme y deja un evento de seguridad, sin ejecutar nada. Una operación de usuario exige además, ya autenticada, el contexto de un usuario real: una cabecera de actor no lo reemplaza. Alcances: `operacion-de-usuario`, `lectura-de-disponibilidad`, `expiracion-de-reservas`, `consulta-de-pendientes`, `baja-de-titular`, `lectura-alertas`, `consulta-de-auditoria`, `marcar-alerta`, `historial`, `solicitar-aviso`, `lectura-de-contacto` y `origen-reenviado`; `expiracion-de-reservas` cubre el ciclo de reservas del sistema (confirmar, extender, liberar y expirar, sin token de usuario) y `solicitar-aviso` cubre los avisos y los estados de traslado que el Inventario entrega al E-commerce (`docs/03-diseno-de-software/08-contratos-entre-servicios-v1.md` §10); rechazo por defecto y una prueba falla si un endpoint de servicio no declara su alcance (`transversal-seguridad`, D18). |
| Notificador ↔ servicios | Secreto compartido o firma verificada en ambos sentidos. |
| Pasarela → E-commerce (aviso) | Firma o secreto del aviso; el estado se confirma además consultando a la pasarela. |

Las credenciales de servicio viven en el entorno de cada contenedor (SEG-11), nunca en el repositorio, y se rotan al cambiar de integrante del equipo o ante sospecha de filtración.

**Rotación en dos pasos** (credenciales de servicio, secretos de firma de integraciones y clave de huellas). (1) Se despliega primero el servicio que **valida** con el secreto nuevo en `BABELHUB__Seguridad__Credenciales__<Alcance>` y el viejo en `…<Alcance>Anterior`: acepta ambos. (2) Se despliega el que **envía** con el nuevo. (3) Se retira la variable `…Anterior` y se redespliega, dentro de las 24 horas siguientes. Mientras dura, cada uso de la credencial anterior se acepta y genera la alerta técnica `credencial-de-servicio-anterior-en-uso` (como máximo una por minuto y alcance), de modo que se ve quién no migró. La clave de huellas se rota igual con `…ClaveDeHuella` y `…ClaveDeHuellaAnterior` (SEG-25). Las claves de sesiones del módulo `Web` se rotan igual, una por host: `…Web__ClaveDeSesionesTienda` y `…Web__ClaveDeSesionesGestion` con su `…Anterior`; mientras dura el paso intermedio el servicio descifra con la anterior y re-cifra con la vigente solo cuando la versión de la fila difiere, y al retirar la anterior las filas que no se re-cifraron dejan de poder usarse (sesión inválida: la persona ingresa de nuevo).

**Rotación al restaurar en producción** (PLA-43). Distinta de la anterior: no deja la credencial vieja vigente. `scripts/rotar-credenciales.sh` (corre desde el equipo de la persona responsable, sobre los archivos de entorno de cada VM, que no están en el repositorio) cambia cada `BABELHUB__Seguridad__Credenciales__<Alcance>` por un valor aleatorio nuevo **igual en el E-commerce y en el Inventario** y borra su `…Anterior`; cambia las contraseñas de los roles de base de datos indicados (`ALTER ROLE` y la variable, con vuelta atrás si alguno falla) y los secretos de las integraciones internas. Los que emite un proveedor (almacén de objetos, pasarela, Turnstile) los lista como pendientes de rotar a mano, por nombre. La clave de firma y las sesiones las rota Identidad en su paso de restauración; el módulo `Web` vacía sus sesiones y borradores en el suyo (orden `Web`, después de Identidad y antes de abrir al público) y `rotar-credenciales.sh` cambia además las dos claves de sesiones; el Inventario se reinicia en modo `Restauracion` (lo que vacía su caché de claves de 5 minutos) y se comprueba que la credencial anterior se rechaza.

**Fuera de la rotación: la clave de bajas del Inventario.** `BABELHUB__Inventario__ClaveDeBajas` (HMAC del identificador anónimo, `inventario-seleccion-fuente` D09) no se rota ni en dos pasos ni al restaurar: un identificador anónimo calculado con otra clave sería otro valor, así que repetir una baja ya procesada no se reconocería como repetición, la unicidad de la idempotencia de las reservas se rompería. `scripts/rotar-credenciales.sh` no la modifica. El residuo es que quien tenga la clave y los identificadores del E-commerce puede recalcular el vínculo.

**Límites de entrada de la Api del E-commerce** (valores iniciales, configurables; en este orden y antes de cualquier regla de negocio): un tope previo de **600 solicitudes por minuto por huella de origen** (3000 para el origen desconocido, valor provisional), que corta antes de autenticar para que una cookie falsa no cueste una búsqueda de sesión; después de autenticar, **100 por minuto por usuario** (SEG-05) o, solo cuando no hay sesión válida, **60 por minuto por origen** (SEG-18), de modo que los usuarios de una red compartida no se perjudican entre sí. Un rechazo responde siempre `429` con `Retry-After`; con el almacén de contadores caído, las políticas críticas (ingreso, registro, códigos) responden `503` y las generales siguen con un contador local por instancia (SEG-26). El Inventario aplica solo el límite por usuario y el tope de 120 por minuto de la dirección directa descrito arriba. **La entrada de avisos de la pasarela de pagos** (`POST /api/ecommerce/v1/integraciones/pasarela/avisos`, PAG-19, T29) no tiene sesión pero queda **fuera** del tope previo de 600 por minuto y del límite de 60 por minuto sin sesión (la exención es por segmento de ruta, sin distinguir mayúsculas, y cubre la barra final y las subrutas con cualquier método; el middleware de la ráfaga cuenta exactamente lo que la exención deja pasar): tiene su propia política de ráfaga, `avisos-de-la-pasarela-por-origen` (**120 por minuto por origen**, con respaldo local por instancia, SEG-26), que corre **antes** de verificar la firma, para que la entrada pública no agote el cómputo y la pasarela, que envía desde pocas direcciones, no se bloquee a sí misma. La huella de origen sale solo del proxy de confianza (SEG-17). El 120 es un valor inicial: se revisa en la prueba E2E de pago (T36).

## 4. Autorización

1. **Rol:** viene en la credencial. Define qué funciones existen para el usuario (menús, rutas, casos de uso).
2. **Alcance de sucursal:** viene en la credencial del encargado. Cada caso de uso de la **Aplicación** compara la sucursal del usuario con la del recurso. Los controladores solo verifican el rol, nunca el alcance.
3. **Propiedad:** un cliente solo accede a lo propio (pedidos, biblioteca, cuenta). La comprobación usa el identificador de la credencial, no un identificador recibido en la solicitud.
4. **Denegación:** todo acceso fuera de alcance se rechaza, se registra como evento de seguridad (AUD-05) y suma al umbral de alerta (SEG-09).
5. **Por defecto se niega:** una ruta o una función sin política explícita no está disponible.

### Matriz de verificación

| Escenario | Resultado esperado | Prueba |
| :--- | :--- | :--- |
| Encargado de Ayacucho pide el inventario de Cusco | Rechazo y registro de acceso denegado. | AC-AUD-04 |
| Cliente A pide la biblioteca del cliente B | Rechazo. | AC-BIB-10 |
| Cliente consulta pedidos | Solo ve los suyos. | PED-07 |
| Encargado abre una pantalla de administración | Pantalla de sin permiso. | AC-WEB-02 |
| Personal ingresa sin segundo factor | No recibe credencial. | AC-IDE-18 |

## 5. Cierre de sesión y cambios de rol

Cerrar sesión invalida la renovación. Desactivar a un usuario impide su ingreso y su renovación (IDE-08). Cambiar el rol hace que las credenciales vigentes dejen de servir en la siguiente renovación (como máximo 15 minutos de desfase); esa ventana se acepta porque una credencial más corta aumentaría la carga sobre Identidad.

## 6. Decisiones pendientes

- ~~Custodia de la clave de firma~~ Decidida el 2026-11-13 y fijada al implementar (identidad-seguridad T50, 2026-11-19; CTL-29). **Dónde vive cada pieza:** la clave privada de firma ES256 vive en `identidad.claves_de_firma`, **cifrada con AES-GCM** (clave derivada con HKDF para el propósito «clave de firma», con el `kid` como dato asociado) y nunca en claro, en el repositorio ni en el almacén de objetos; la clave que la descifra es una **variable de entorno** (`BABELHUB__Identidad__ClaveDeCifradoDeClaves`, formato `versión:base64`, al menos 32 bytes) que se entrega **por separado** a cada VM que ejecuta Identidad en su archivo de secretos (`ecommerce.env` y `ecommerce-gestion.env`, listados en `infra/secretos-requeridos.txt`, que `scripts/desplegar.sh` exige antes de desplegar) (VM de ventas y réplica de gestión) y que no se escribe en ninguna base ni respaldo. **Qué incluye el respaldo:** el de la base (cifrado con `age`) contiene la privada **cifrada**, por lo que un respaldo robado no sirve sin la clave de entorno; los dos secretos nunca viajan juntos. **Quién la custodia:** la persona responsable guarda la clave de entorno fuera de línea, con dos copias en lugares distintos, y la registra (solo datos públicos: titular, ubicaciones y fecha de la última prueba) en `infra/respaldos/custodia.md`, §3. **Rotación:** la clave de firma se rota a los 90 días (IDE-36). La clave de entorno se cambia por redespliegue a una versión nueva y la anterior pasa a `BABELHUB__Identidad__ClavesDeCifradoAnteriores`, que **solo sirve para descifrar**; lo ya guardado (la clave privada de firma y los secretos del segundo factor) sigue cifrado con la versión con que se escribió hasta que se vuelva a cifrar, y ese **recifrado todavía no existe** (hallazgo pendiente en `progress/hallazgos.md`): hasta entonces la clave anterior debe conservarse mientras existan datos cifrados con ella. **Si se compromete:** el administrador central declara comprometida la clave de firma (revocación publicada en `/.well-known/revocaciones`, caché de los servicios de 5 minutos con falla cerrada, IDE-61); si lo comprometido es la clave de entorno, no basta con cambiarla (descifra todo lo ya guardado): hay que declarar comprometida la clave de firma, pedir a las personas que vuelvan a configurar el segundo factor y recifrar lo guardado cuando exista esa tarea. La **pimienta** de las huellas (`BABELHUB__Identidad__Pimienta`) es otra variable, distinta de la anterior, con la misma entrega y custodia.
- Cuenta de Gmail para el correo transaccional, con su credencial de aplicación en una variable de entorno (B08, AM23).
- ~~Si se extiende el segundo factor al encargado de sucursal~~ Resuelto el 2026-10-16: obligatorio para todo el personal y opcional para el cliente.

## Excepción acotada: la identidad de operación de la carga inicial (DD-72)

`transversal-carga-inicial` agrega dos órdenes de operación del servicio (`cargar-catalogo` y `cargar-stock`, como `migrar`) que ejecutan los casos de uso de administración con la **identidad de operación «carga inicial»** (rol de administración central), **sin sesión ni segundo factor** (excepción a IDE-20 y CTL-26). No es una cuenta ni tiene credencial: solo la construyen esas dos órdenes, que ya exigen el acceso a las cuentas de base del servicio; ninguna Api la acepta (una credencial con ese identificador se trata como anónima) y una prueba de arquitectura exige que ningún otro tipo la use. Amenaza residual: quien tiene las cuentas de base ya podría escribir en ellas; la carga no amplía ese poder y deja cada alta en la auditoría con ese identificador y un registro por corrida.

Desde el 2026-11-29 (CIN-22), `cargar-catalogo` además **edita** ediciones ya cargadas, solo para completar datos adicionales vacíos, por el mismo caso de uso de la administración y con su auditoría.
