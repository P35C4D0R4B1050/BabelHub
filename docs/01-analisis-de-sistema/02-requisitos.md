# Requisitos

Los requisitos derivan de las necesidades del documento [necesidad del negocio](01-necesidad-del-negocio.md) (columna **Origen**). Se dividen en funcionales (qué hace el sistema), no funcionales (qué tan bien debe hacerlo) y restricciones (condiciones impuestas).

## 1. Requisitos funcionales

Prioridad: **Alta**, **Media**, **Baja**.

### 1.1 Sistema de E-commerce

| ID | Requisito funcional | Prioridad | Origen |
| :--- | :--- | :---: | :--- |
| **RF01** | El sistema debe permitir buscar libros por título, autor, editorial, categoría, formato (impreso o digital) y rango de precio, y filtrar por disponibilidad. | Alta | NN01, NN13 |
| **RF02** | El sistema debe permitir consultar la información de un libro y su disponibilidad: consolidada y por sucursal para el impreso; inmediata para el digital mientras su licencia esté vigente. | Alta | NN01, NN13 |
| **RF03** | El sistema debe permitir agregar, modificar y eliminar libros del carrito, que puede mezclar impresos y digitales, conservándolo entre sesiones y dispositivos. | Alta | NN02 |
| **RF04** | El sistema debe permitir generar un pedido a partir del carrito. Si hay libros impresos, el cliente elige la sucursal que atiende cada libro impreso (venta por sucursal, 2026-11-27) y despacho a domicilio o recojo en esa sucursal, y se valida su disponibilidad real (stock vendible en la sucursal elegida) antes de confirmar el pago. Un carrito solo con libros digitales no pide entrega ni consulta al Inventario. | Alta | NN02, NN13 |
| **RF05** | El sistema debe procesar el pago del pedido una sola vez mediante la pasarela de pago, sin almacenar datos de tarjeta. | Alta | NN02 |
| **RF06** | El sistema debe permitir consultar los pedidos realizados, su detalle y su estado (confirmado, en preparación, en tránsito entre sucursales, despachado o listo para recojo, entregado, no recogido, anulado; una devolución posterior no cambia el estado de la línea). El cliente puede cancelar un pedido de impresos mientras todas sus líneas estén confirmadas. Cada libro digital pasa a «disponible en tu biblioteca» cuando se aprueba el pago. | Alta | NN03, NN13 |
| **RF07** | El sistema debe notificar por WhatsApp al cliente y a la sucursal responsable ante cada cambio de estado del pedido, sin que una falla del envío bloquee la operación. | Alta | NN03 |
| **RF08** | El sistema debe ofrecer un asistente de compra que recomiende libros y responda sobre disponibilidad y estado de pedidos usando datos reales del catálogo e inventario, e indique cuando no tenga información suficiente. *(Cubierto en parte: el estado de pedidos queda diferido a una versión posterior; por ahora el asistente enlaza «Mis pedidos», ASI-04.)* | Media | NN04 |
| **RF09** | El sistema debe permitir solicitar una devolución, gestionar su reembolso con trazabilidad y reingresar el stock en la sucursal receptora (solo libros impresos); el impreso se reembolsa después de confirmada su recepción. Para libros digitales aplica la política definida en el [marco legal](03-marco-legal.md); un reembolso revoca el acceso y no reingresa stock. | Baja | NN05, NN15 |
| **RF10** | El sistema debe permitir registrar, actualizar y dar de baja libros en el catálogo. Cada edición (impresa o digital) tiene su propio ISBN, que debe ser único. Un libro digital incluye además formato, archivo, titular de derechos, territorios autorizados y vigencia de la licencia. Al dar de alta una edición impresa se puede indicar un stock inicial, que se registra como su primer ingreso de mercadería; un título sin stock en toda la red se muestra como agotado y no se da de baja. | Alta | NN08, NN14 |
| **RF11** | El sistema debe generar guías de envío y consultar el seguimiento con el servicio de envío en los despachos a domicilio. Cada sucursal que atiende un pedido a domicilio cobra su costo de envío, incluida la primera: fijo por sucursal, S/ 30,00 por defecto y configurable por la administración central con registro en auditoría (venta por sucursal, 2026-11-27). | Media | NN11 |
| **RF29** | El sistema debe ofrecer funciones de descubrimiento separadas de la compra: elegir un libro disponible al azar y explorar páginas generadas, aclarando que no son libros reales. | Baja | NN17 |
| **RF30** | El sistema debe emitir por cada pedido pagado una boleta o factura de demostración, sin valor tributario, guardada junto al pedido, imprimible y con un código QR que lleve a su verificación. La boleta pide DNI o carné de extranjería; la factura, RUC, razón social y dirección fiscal. No se envía a la autoridad tributaria. *(Versión 0.1.4, decisiones de la persona responsable del 2026-11-28, DD-182 a DD-185 y DD-188.)* | Media | NN03, NN15 |

### 1.2 Sistema de Inventario Multi-Sucursal

| ID | Requisito funcional | Prioridad | Origen |
| :--- | :--- | :---: | :--- |
| **RF12** | El sistema debe registrar cada sucursal como una fuente independiente, con su contacto de notificación, y permitir consultar su stock físico, reservado y vendible por título. Exactamente una fuente es la fuente de recepción de la mercadería nueva (por defecto Lima), y se pueden consultar las unidades vendidas por sucursal en los últimos 30 días, atribuidas a la que despacha o entrega el pedido. | Alta | NN06 |
| **RF13** | El sistema debe calcular el stock vendible como *stock físico − reservas activas* y exponerlo mediante una API REST consultable por el E-commerce (el asistente la obtiene a través del Catálogo). | Alta | NN01, NN06 |
| **RF14** | El sistema debe crear reservas a solicitud del E-commerce, confirmarlas al aprobarse el pago y liberarlas si el pedido se cancela o expira. | Alta | NN02, NN06 |
| **RF15** | El sistema debe atender cada libro impreso desde la sucursal que el cliente eligió al comprarlo, mostrando el stock de cada sucursal, sin dividir ni reasignar una línea sin que la persona lo elija y sin generar traslados por compras de clientes (venta por sucursal, 2026-11-27). La selección automática por cercanía y disponibilidad queda solo para las reservas que no declaran sucursal, anteriores a ese cambio. | Alta | NN07 |
| **RF16** | El sistema debe generar, aprobar, despachar, recibir y dar seguimiento a traslados entre sucursales, notificando a origen y destino, y actualizando el stock de ambas. | Alta | NN07 |
| **RF17** | El sistema debe registrar ajustes de inventario con motivo (merma, daño, corrección de conteo o ingreso de mercadería) y usuario responsable, por sucursal. El ingreso de mercadería solo lo registra la administración central, solo en la fuente de recepción, con una cantidad de 1 a 5 000 y la referencia opcional de la guía o factura. La merma y el daño solo descuentan y nunca más que el stock vendible; la corrección de conteo se expresa como conteo físico real, que no puede ser menor que las unidades reservadas. | Alta | NN06 |
| **RF28** | El sistema debe limitar las reservas temporales pendientes por cliente y por origen de red, y rechazar con un mensaje claro las que excedan el límite. Una reserva temporal pendiente por cliente, hasta 5 reservas iniciadas por hora por cliente y hasta 10 por origen. | Alta | NN02, NN18 |

### 1.3 Seguridad, administración y analítica

| ID | Requisito funcional | Prioridad | Origen |
| :--- | :--- | :---: | :--- |
| **RF18** | El sistema debe autenticar a los usuarios y emitir tokens que incluyan su rol y la sucursal a la que pueden acceder. | Alta | NN09 |
| **RF19** | El sistema debe permitir registrar, actualizar y desactivar usuarios, y asignarles rol (cliente, encargado de sucursal, administrador central, logística) y sucursal. Para clientes, registrar el número de contacto y su consentimiento para recibir avisos por WhatsApp. | Alta | NN09 |
| **RF20** | El sistema debe registrar en auditoría las operaciones sensibles: cambios de precio, anulaciones de pedido, ajustes de inventario y aprobación de traslados. | Media | NN09 |
| **RF21** | El sistema debe ofrecer indicadores de venta, inventario y traslados por sucursal y consolidados nacionales: la administración central consulta toda la red y cada encargado solo su sucursal, por periodos de 7, 30 y 90 días, con descarga de los datos en CSV. *(Adelantado a la versión 0.1.4 por decisión de la persona responsable del 2026-11-28, DD-179.)* | Baja | NN10 |
| **RF26** | El sistema debe permitir al usuario recuperar el acceso a su cuenta mediante un código de un solo uso y vigencia corta, enviado por correo electrónico al correo verificado de su cuenta. El personal restablece su acceso mediante el administrador central. | Alta | NN09, NN18 |
| **RF27** | El sistema debe permitir al cliente gestionar su cuenta: datos personales, consentimientos y solicitudes de acceso, rectificación, cancelación y oposición. | Alta | NN15 |

### 1.4 Libros digitales y cumplimiento legal

| ID | Requisito funcional | Prioridad | Origen |
| :--- | :--- | :---: | :--- |
| **RF22** | El sistema debe conceder acceso al libro digital a la cuenta del cliente en cuanto se apruebe el pago, sin reservar stock ni pedir entrega, y mostrarlo en su biblioteca personal. | Media | NN13 |
| **RF23** | El sistema debe permitir descargar un libro digital solo a quien lo compró, mediante enlaces firmados de corta duración, con un límite de descargas por compra y con registro de cada descarga. | Media | NN13, NN15 |
| **RF24** | El sistema debe impedir la venta de un libro digital cuya licencia haya vencido o no cubra el territorio del comprador. Los accesos ya concedidos se mantienen, salvo reembolso u orden legal. | Alta | NN14 |
| **RF25** | El sistema debe exhibir de forma permanente un enlace al Libro de Reclamaciones virtual, registrar cada reclamo, permitir imprimir una copia gratuita al consumidor y conservarlo al menos dos años. | Alta | NN15 |

**Justificación:** los requisitos se agrupan por sistema porque cada uno se implementa en un servicio distinto (ver [decisiones arquitectónicas](../02-arquitectura-de-software/02-decisiones-arquitectonicas.md)). RF04, RF13 y RF14 forman el camino crítico del problema: validar, calcular y reservar el stock antes de cobrar. RF22 y RF23 forman el camino del libro digital, que no pasa por el Inventario y por eso no se ve afectado por sus caídas.

## 2. Requisitos no funcionales

Las metas numéricas son **propuestas iniciales** para una red de 5 a 10 sucursales y deben validarse con pruebas de carga (k6) en la etapa de implementación.

| ID | Categoría | Requisito no funcional | Meta | Atributo |
| :--- | :--- | :--- | :--- | :---: |
| **RNF01** | Consistencia | El stock vendible nunca debe ser negativo, ni siquiera ante solicitudes simultáneas sobre la última unidad. | 0 casos de sobreventa en las pruebas de concurrencia. | AC01 |
| **RNF02** | Rendimiento | La consulta de disponibilidad y las operaciones del carrito deben responder rápido en picos de tráfico. | p95 < 500 ms con hasta 50 usuarios concurrentes; confirmación de checkout p95 < 3 s (sin contar la pasarela). | AC02 |
| **RNF03** | Disponibilidad | La instancia pública debe estar disponible a cualquier hora y recuperarse sola de fallos de contenedores. | ≥ 99 % mensual (sin SLA contratado); reinicio automático en menos de 2 minutos; catálogo consultable desde caché si Inventario no responde. | AC03 |
| **RNF04** | Escalabilidad | Incorporar sucursales debe ser una operación de datos, no de código. | Hasta 20 fuentes sin cambios de código ni de esquema. | AC05 |
| **RNF05** | Seguridad: acceso | Cada encargado solo puede acceder al inventario y pedidos de su propia sucursal. | 100 % de accesos fuera de alcance rechazados (HTTP 403) y registrados. | AC04 |
| **RNF06** | Seguridad: transporte y secretos | Todo el tráfico externo debe viajar cifrado; las bases de datos no deben ser accesibles desde Internet; las claves (pagos, LLM) no deben estar en el repositorio. | TLS en el 100 % del tráfico externo; 0 puertos de BD expuestos; paneles de n8n y Evolution API sin acceso desde Internet; 0 secretos en Git. | AC04 |
| **RNF07** | Seguridad: datos y pagos | No se almacenan datos de tarjeta, y los datos personales se tratan conforme a la normativa peruana. | Cumplimiento de la Ley N.° 29733 (incluido el consentimiento para WhatsApp); datos de pago solo en la pasarela. | AC04 |
| **RNF08** | Auditabilidad | Las operaciones sensibles y los movimientos de stock deben ser trazables y no modificables. | 100 % de operaciones sensibles con usuario, fecha y detalle. | AC04 |
| **RNF09** | Mantenibilidad | Los cambios (nueva regla de selección de fuente, otra pasarela) deben quedar aislados. | Cambio localizado en una capa de un servicio, sin tocar el dominio ni otros servicios. | AC05 |
| **RNF10** | Testabilidad | La lógica de negocio debe poder probarse sin base de datos ni servicios externos. | Cada criterio de aceptación con al menos una prueba (unitaria, de integración o E2E). | AC05 |
| **RNF11** | Portabilidad | El sistema debe ejecutarse igual en ARM64 y x86_64. | Imágenes Docker multi-arch; despliegue con un comando por VM. | AC05 |
| **RNF12** | Eficiencia de recursos | El sistema completo debe operar con los recursos gratuitos de una cuenta de Oracle (dos VMs ARM y dos AMD micro). | Uso sostenido de memoria < 70 % por VM; CPU sostenida < 70 % en la prueba de carga; sin costo mensual (presupuesto y alerta de 1 USD); para los respaldos, el cupo gratuito de Cloudflare R2 con un aviso de facturación (decisión del 2026-11-25). | AC02 |
| **RNF13** | Usabilidad | La interfaz debe ser responsiva y mostrar estados claros (vacío, cargando, error, con datos). | Compra completada en no más de 5 pasos desde el catálogo. | AC06 |
| **RNF14** | Seguridad: contenido digital | Los archivos digitales solo se entregan al titular de la compra; nunca se publican en rutas abiertas ni se guardan en el repositorio o en la base de datos. | 0 descargas no autorizadas en pruebas; enlaces válidos 5 minutos como máximo; descargas limitadas por compra. | AC04 |
| **RNF15** | Seguridad: autenticación y sesión | Las credenciales deben protegerse y la sesión controlarse. | Contraseña de 10 o más caracteres fuera de listas comunes o filtradas, sin reglas de composición; bloqueo temporal tras 5 fallos en 15 minutos; cookie `HttpOnly`, `Secure` y `SameSite`; credencial de 15 minutos con renovación de 7 días (8 horas para el personal); MFA TOTP obligatoria para el personal (encargado, logística y administrador central) y opcional para el cliente. | AC04 |
| **RNF16** | Seguridad: validación y salida | Toda entrada debe validarse y toda salida codificarse, con cabeceras de seguridad. | 0 hallazgos de inyección y XSS en las pruebas; CSP, HSTS, `X-Content-Type-Options` y `Referrer-Policy` presentes; la CSP admite el script de la pasarela. | AC04 |
| **RNF17** | Seguridad: límites de uso | El sistema debe limitar el uso por usuario y por origen en las operaciones sensibles. | Ingreso: 5 por 15 min; API: 100 solicitudes por minuto por usuario; descargas: 10 por hora; asistente: 10 consultas por minuto y 100 en 24 horas por cliente; respuesta uniforme con espera sugerida. | AC04 |
| **RNF18** | Seguridad: criptografía y reposo | Los datos deben protegerse en tránsito y en reposo. | TLS 1.2 o superior hacia el exterior; volúmenes y respaldos cifrados; contraseñas con función de resumen robusta y sal. | AC04 |
| **RNF19** | Seguridad: cadena de suministro y configuración | Las dependencias y las imágenes deben controlarse y los contenedores endurecerse. | 0 vulnerabilidades críticas o altas conocidas al liberar; versiones fijas; contenedores sin privilegios; SBOM generado en CI. | AC04 |
| **RNF20** | Seguridad: registro, alertas y fallo seguro | Los eventos de seguridad deben registrarse con alertas mínimas, y ante errores el sistema debe negar y no filtrar. | Registro de ingresos fallidos, accesos denegados, límites excedidos y cambios de rol; alerta ante más de 10 accesos denegados o 20 ingresos fallidos en 5 minutos; mensajes genéricos; logs sin datos sensibles. | AC04 |
| **RNF21** | Seguridad: integridad de integraciones | Las integraciones deben autenticarse y sus respuestas tratarse como no confiables. | Webhooks con secreto o firma verificada; respuestas validadas contra un esquema; tiempos de espera; credenciales de servicio a servicio. | AC04 |
| **RNF22** | Seguridad: asistente de compra | El asistente debe ser de solo lectura y su salida tratarse como no confiable. | Sin herramientas de escritura; salida como texto sin HTML ejecutable; sin revelar instrucciones internas; datos personales mínimos; tope de consumo por consulta. | AC04 |
| **RNF23** | Privacidad | El tratamiento de datos personales debe ser mínimo, documentado y con retención definida. | Inventario de datos y base legal; plazos de retención (2 años para auditoría y hojas de reclamación; el residuo anonimizado de la auditoría se conserva sin plazo, AUD-11); procedimiento de incidentes; transferencias fuera del país documentadas. | AC04 |
| **RNF24** | Continuidad | Debe existir respaldo y recuperación probados. | RPO ≤ 24 h con el respaldo diario y 15 minutos con el archivado continuo; RTO ≤ 4 h; respaldo diario y archivado continuo de WAL en un almacén de objetos fuera de la VM de datos (Cloudflare R2, provisional, decisión del 2026-11-25; antes Oracle Object Storage); no hay una segunda copia en otro proveedor (B13, riesgo aceptado); restauración probada antes de cada despliegue (cada versión que se despliega en producción). | AC03 |
| **RNF25** | Accesibilidad | La interfaz debe conformar WCAG 2.2 nivel AA. | 0 incumplimientos AA críticos en revisión automática; lista manual de teclado y lector de pantalla superada. | AC06 |
| **RNF26** | Rendimiento percibido | Las pantallas clave deben cargar rápido en móvil. | LCP ≤ 2,5 s (p75) en 4G simulada, INP ≤ 200 ms, CLS ≤ 0,1 en inicio, catálogo y detalle. | AC02, AC06 |
| **RNF27** | Usabilidad medible | La compra debe ser fácil de completar sin ayuda. | ≥ 90 % de personas de prueba completan una compra con recojo sin ayuda; SUS ≥ 68; menos de 1 error por tarea en promedio; rondas de 5 personas. | AC06 |
| **RNF28** | Evolucionabilidad | Los contratos deben evolucionar sin romper clientes y el diseño mantenerse verificable. | Contratos versionados en la ruta; reglas de dependencia verificadas automáticamente; cobertura de líneas informada por módulo en cada cambio frente a una referencia orientativa, no obligatoria (decisión de la persona responsable, 2026-11-27). Módulos críticos, con referencia de 85 % en Dominio y Aplicación y 70 % en el total del módulo: Reservas, Fuentes, Traslados, Ajustes, Auditoría y Plataforma del Inventario; Pagos, Pedidos, Identidad, Interfaz web, Biblioteca digital, Auditoría, Libro de Reclamaciones y Plataforma del E-commerce. No críticos, con referencia de 60 % y 40 %: Catálogo, Carrito y checkout, Envíos, Devoluciones, Notificaciones y Asistente. Un módulo sin clasificar toma la referencia de crítico. | AC05 |

### 2.1 Verificación y estándares de referencia (RNF15 a RNF28)

| ID | Verificación | Spec | Estándar |
| :--- | :--- | :--- | :--- |
| **RNF15** | Pruebas automatizadas e inspección | `identidad-seguridad`, `web-base` | ASVS 5.0 (autenticación, sesión), Top 10:2025 (fallas de autenticación) |
| **RNF16** | SAST, ZAP baseline y prueba E2E de cabeceras | `transversal-seguridad`, `web-base` | ASVS, Top 10:2025 (inyección, configuración) |
| **RNF17** | Pruebas de integración y carga | `transversal-seguridad`, `ecommerce-biblioteca-digital`, `asistente-compra-ia` | API Top 10:2023 (consumo y flujos de negocio), LLM10 |
| **RNF18** | Inspección y pruebas | `identidad-seguridad` | Top 10:2025 (fallas criptográficas) |
| **RNF19** | Escaneo en CI | `transversal-plataforma` | Top 10:2025 (A02, A03) |
| **RNF20** | Pruebas e inspección | `transversal-seguridad`, `transversal-auditoria` | Top 10:2025 (A09, A10) |
| **RNF21** | Pruebas de integración | `transversal-seguridad`, `transversal-notificaciones` | Top 10:2025 (A08), API10 |
| **RNF22** | Pruebas con casos de abuso | `asistente-compra-ia` | Top 10 para LLM 2025 |
| **RNF23** | Inspección documental | `identidad-seguridad`, `transversal-auditoria` | Ley 29733 y DS 016-2024-JUS |
| **RNF24** | Prueba de restauración | `transversal-plataforma` | ISO 27002 (continuidad) |
| **RNF25** | axe en E2E e inspección manual | `web-base` | WCAG 2.2 |
| **RNF26** | Lighthouse en CI | `web-base` | Core Web Vitals |
| **RNF27** | Prueba de usabilidad | `web-base` | ISO 9241-210 |
| **RNF28** | Pruebas de arquitectura e informe de cobertura | `transversal-plataforma` y todas | Refina RNF09 y RNF10 |

## 3. Restricciones

| ID | Restricción | Descripción | Justificación |
| :--- | :--- | :--- | :--- |
| **RC01** | Aplicación web | El sistema se accede desde un navegador, con diseño responsivo. | Alcance inicial; la app móvil queda como extensión. |
| **RC02** | Control de versiones | El código se gestiona con Git en un repositorio compartido. | Requisito del curso y del trabajo en equipo. |
| **RC03** | API REST | La comunicación entre frontend y servicios, y entre E-commerce e Inventario, es por REST. | Es simple y uniforme; no se justifica un bus de eventos para 5–10 sucursales. |
| **RC04** | Pasarela de pago | Integración con Mercado Pago para Yape y tarjetas (Culqi retirado, 2026-12-01), con comisión por transacción (porcentaje más S/ 1,00 fijo). | Decisión de la persona responsable; la comisión fija supera el «sin costo fijo» original: queda registrado frente a NN12, que la persona acepta al elegirla. |
| **RC05** | Servicio de envío | Integración con un servicio externo de envío para despachos a domicilio. | La entrega no es parte del dominio del sistema. |
| **RC06** | Tecnologías base | Backend en .NET 10 (ASP.NET Core), interfaz en ASP.NET Core MVC con Razor, PostgreSQL, Redis y Docker con Docker Compose. | Decisión del proyecto; Compose basta para 2–4 VMs (Kubernetes no se justifica). |
| **RC07** | Infraestructura | Despliegue en Oracle Cloud Free Tier, en **una sola cuenta**: 2 VMs ARM (en total 2 OCPU y 12 GB de RAM) y 2 VMs x86 micro (1/8 OCPU y 1 GB cada una), con 200 GB de almacenamiento en bloque; sin VMs de pago ni segunda cuenta. | Recursos gratuitos vigentes; Oracle permite una cuenta gratuita por persona. Ver [despliegue](../02-arquitectura-de-software/05-despliegue.md). |
| **RC08** | Sistema operativo | Linux en instalación mínima, sin entorno gráfico, en todas las VMs. | Reduce el consumo de RAM, que es el recurso más escaso. |
| **RC09** | Borde de red | Se usa el plan gratuito de Cloudflare (DNS, proxy, TLS y WAF básico); requiere un dominio propio. | Protege el origen sin costo de infraestructura. |
| **RC10** | LLM externo | El asistente usa un modelo de lenguaje de terceros y consulta los datos solo mediante las API del sistema. | Mantiene el aislamiento de las bases de datos. |
| **RC11** | Documentación | Se documenta con el modelo C4 e IEEE 1016, y el desarrollo posterior sigue Spec-Driven Development. | Marco de la propuesta original. |
| **RC12** | Notificaciones | Los avisos salen por WhatsApp mediante Evolution API orquestada por n8n, ambos autoalojados en Docker. | Costo cero y control propio; Evolution API no es un canal oficial de WhatsApp, por lo que se trata como riesgo (ver [drivers arquitectónicos](../02-arquitectura-de-software/01-drivers-arquitectonicos.md)). |
| **RC13** | Archivos digitales | Los EPUB y PDF se guardan en un almacenamiento de objetos compatible con S3 (Oracle Object Storage, dentro de su capa gratuita), no en las VMs, la base de datos ni el repositorio. | El disco de las VMs es escaso y los archivos no deben viajar por una VM de 1 OCPU; ver AD19. |
| **RC14** | Navegadores y dispositivos | Se soportan las dos últimas versiones estables de Chrome, Edge, Firefox y Safari, y Chrome en Android y Safari en iOS recientes. | Define el alcance de las pruebas de compatibilidad. |
| **RC15** | Herramientas de seguridad gratuitas | Las pruebas y los escaneos usan herramientas gratuitas (CodeQL, Dependabot, ZAP, Trivy y detección de secretos). | Respeta el presupuesto (NN12). |
| **RC16** | Estándares de referencia | OWASP Top 10:2025, API Security Top 10:2023, Top 10 para LLM 2025, ASVS 5.0 (nivel 1 completo y nivel 2 selectivo), WCAG 2.2 AA e ISO/IEC 25010:2023 como modelo de calidad; ISO/IEC 27002:2022 y NIST SSDF como referencia. Sin certificación. | Da criterios objetivos sin el costo de una certificación. |
| **RC17** | Transferencias de datos | Los proveedores fuera del Perú (almacén de archivos, Cloudflare, WhatsApp, correo y proveedor de LLM) se documentan con los datos que reciben y su base legal. | DS 016-2024-JUS y minimización. |
| **RC18** | Correo transaccional | Los códigos de seguridad (verificación del correo y recuperación de acceso), la respuesta a las hojas del Libro de Reclamaciones, las alertas de seguridad a la administración y los avisos de un pago pendiente de confirmación salen por correo electrónico mediante el envío SMTP de una cuenta de correo gratuita y sencilla (no institucional ni corporativa), sin dominio propio por ahora. No se usa para publicidad. | Respeta el presupuesto (NN12) y evita depender de un canal no oficial para la seguridad de las cuentas. |

## 4. Trazabilidad necesidad → requisitos

| Necesidad | Requisitos funcionales | Requisitos no funcionales |
| :--- | :--- | :--- |
| NN01 | RF01, RF02, RF13 | RNF01, RNF02 |
| NN02 | RF03, RF04, RF05, RF14, RF28 | RNF01, RNF02, RNF07 |
| NN03 | RF06, RF07, RF30 | RNF03 |
| NN04 | RF08 | RNF03 |
| NN05 | RF09 | — |
| NN06 | RF12, RF13, RF14, RF17 | RNF01, RNF08 |
| NN07 | RF15, RF16 | RNF01, RNF04 |
| NN08 | RF10 | RNF09 |
| NN09 | RF18, RF19, RF20, RF26 | RNF05, RNF06, RNF08 |
| NN10 | RF21 | — |
| NN11 | RF11 | — |
| NN12 | — | RNF11, RNF12 (y RC07, RC09) |
| NN13 | RF01, RF02, RF04, RF06, RF22, RF23 | RNF14 (y RC13) |
| NN14 | RF10, RF24 | — |
| NN15 | RF09, RF23, RF25, RF27 | RNF07, RNF23 (y [marco legal](03-marco-legal.md)) |
| NN16 | — | RNF25, RNF26, RNF27 (y RC14) |
| NN17 | RF29 | — |
| NN18 | RF26, RF28 | RNF15 a RNF24 (y RC15, RC16, RC17, RC18) |
