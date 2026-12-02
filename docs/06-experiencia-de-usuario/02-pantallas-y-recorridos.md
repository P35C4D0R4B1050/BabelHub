# Pantallas y recorridos

## 1. Mapa de pantallas por rol

| Área | Rol | Pantallas |
| :--- | :--- | :--- |
| **Tienda** | Visitante y cliente | Inicio, catálogo, detalle del libro, carrito, checkout (con estado de pago pendiente), confirmación, mi biblioteca, mis pedidos y seguimiento (con cancelación antes de la preparación), devolución, mi cuenta (datos, consentimientos, segundo factor opcional y solicitudes sobre datos), inicio de sesión, registro con verificación del correo y declaración de mayoría de edad, recuperación de acceso, Libro de Reclamaciones, páginas legales con versión y *El índice infinito* (opcional). |
| **Sucursal** | Encargado de sucursal | Resumen con alertas, inventario, ajustes y su historial, pedidos de recojo (incluidos los no recogidos), traslados (entrantes, salientes y nueva solicitud), configuración del segundo factor. |
| **Sucursal** | Personal de logística | Traslados a nivel nacional, guías de envío y seguimiento de despachos, configuración del segundo factor. |
| **Admin** | Administrador central | Resumen, catálogo (ediciones impresas y digitales con su licencia, ingreso de mercadería), sucursales y rutas entre ellas como datos, traslados, inventario y ajustes de cualquier sucursal, usuarios y roles (con restablecimiento de contraseña y de segundo factor), pedidos, anulaciones y no recogidos, reclamos (con descarte de spam), solicitudes sobre datos personales con fechas límite, auditoría unificada y alertas de seguridad, e indicadores. |

La sucursal que atiende cada impreso se elige en la ficha del libro; la cabecera no tiene selector de sucursal (venta por sucursal, 2026-11-27). La administración central define el costo de envío de cada sucursal. El menú y las acciones visibles dependen del rol y del alcance del token (RNF05): quien no tiene permiso no ve la acción, y si llega por URL recibe la pantalla de «sin permiso».

**Dos hosts.** La misma interfaz se sirve en la **tienda** (dominio principal: visitante y cliente) y en la **gestión** (subdominio, por ejemplo `gestion.`: encargados, logística y administración central). La gestión usa cookies propias y está protegida por Cloudflare Access con MFA; el personal también opera funciones del E-commerce (catálogo, envíos, devoluciones, reclamos), por eso es una sola interfaz para los dos servicios.

### Pantallas por especificación

| Spec | Pantallas principales |
| :--- | :--- |
| `ecommerce-catalogo` | Catálogo con filtros (categoría, formato, precio, disponibilidad), detalle con selector de edición. Admin: alta (con stock inicial opcional en la fuente de recepción), edición y baja con licencia, **«Registrar ingreso» en cada edición impresa** (cantidad, referencia, nota), historial de ingresos y chip «Agotado en la red» (sin baja automática). |
| `ecommerce-carrito-checkout` | Carrito mixto y checkout adaptable (sección 2). |
| `ecommerce-pagos` | Paso de pago con Yape y tarjeta; errores de pago; estado «estamos confirmando tu pago». |
| `ecommerce-pedidos` | Mis pedidos, seguimiento con estados por línea, cancelación antes de la preparación. Admin: pedidos, anulación y no recogidos. |
| `ecommerce-biblioteca-digital` | Mi biblioteca, descarga y sus estados. |
| `ecommerce-envios` | Guía de envío y seguimiento (Sucursal › Logística). |
| `ecommerce-devoluciones` | Solicitud de devolución con política distinta para impresos y digitales. «Mis devoluciones» se enlaza desde la cuenta del cliente y los reportes de archivos defectuosos desde las devoluciones de la administración. |
| `ecommerce-libro-reclamaciones` | Formulario (con documento, domicilio y monto), constancia imprimible con el plazo, «Mis hojas» (enlazada desde la cuenta del cliente) y listado de reclamos con filtro por estado y descarte (Admin). |
| `inventario-fuentes`, `inventario-ajustes` | Inventario de la sucursal con físico, reservado, vendible y **vendidos de los últimos 30 días**; ajustes con motivo e historial (el administrador puede ajustar cualquier sucursal). Admin: sucursales con sus vendidos y el total de la red, fuente de recepción y rutas con su plazo en días. |
| `inventario-seleccion-fuente`, `inventario-traslados` | Pedidos de recojo, traslados (solicitar, aprobar, despachar, recibir). |
| `identidad-seguridad` | Inicio de sesión (con código del segundo factor si corresponde), registro, verificación del correo, recuperación de acceso, cuenta con consentimiento de WhatsApp y segundo factor, usuarios y roles, solicitudes sobre datos personales (Admin). |
| `web-acceso` | Ayudas en los campos de contraseña (ver u ocultar en todos; ayuda de reglas, barra de seguridad y aviso de coincidencia donde se define una nueva), código QR junto a la clave al configurar el segundo factor y enlace «Acceso del personal» en el pie y el ingreso de la tienda. |
| `transversal-auditoria`, `transversal-seguridad` | Auditoría unificada de solo lectura con filtros y aviso si un servicio no responde; lista de alertas de seguridad con estado de revisión. |
| `asistente-compra-ia` | Panel de chat que no tapa precios ni acciones en pantallas pequeñas. |
| `web-base` | Estructura, sesión, errores, estados y pie con enlaces legales. La raíz de la gestión lleva al ingreso o a la pantalla del rol; quien ingresa para continuar su compra vuelve al carrito. |
| `web-indice-infinito` | Experimento aislado ([El índice infinito](03-estados-accesibilidad-y-criterios.md)). |
| `web-paneles-de-gestion` | Sucursal: resumen con alertas, inventario, ajustes con historial y traslados. Logística: traslados de la red y su guía. Admin: sucursales, fuente de recepción, rutas y traslados. |
| `web-busqueda-en-listas` | Búsqueda con sugerencias y filtros en un botón de embudo en las tablas y listas de la tienda y de la gestión. |
| `ecommerce-indicadores` | Indicadores de la red para la administración y de su sucursal para el encargado, con descarga en CSV. |
| `web-muestrario-de-portada` | Portada: destacado, «Últimos libros», «Nuevos y destacados», «Disponibles al instante» y «Colecciones». |

## 2. Recorrido de compra

El checkout se adapta al contenido del carrito. Un carrito solo con libros digitales no pide entrega ni consulta al Inventario (RF04).

```mermaid
flowchart LR
A["Revisar"] --> B{"¿Hay libros<br/>impresos?"}
B -->|"Sí"| C["Entrega<br/>recojo o domicilio"]
B -->|"No"| D["Tus datos"]
C --> D
D --> E["Pago<br/>Yape o tarjeta"]
E --> F["Listo"]

style A fill:#222,stroke:#fff,color:#fff
style B fill:#222,stroke:#fff,color:#fff
style C fill:#222,stroke:#fff,color:#fff
style D fill:#222,stroke:#fff,color:#fff
style E fill:#222,stroke:#fff,color:#fff
style F fill:#222,stroke:#fff,color:#fff
```

| Tipo de carrito | Pasos | Particularidades |
| :--- | :---: | :--- |
| Solo digital | 4 | Sin entrega; al aprobar el pago se abre «Mi biblioteca». |
| Solo impreso | 5 | Sucursal de cada línea elegida en la ficha y visible en el carrito; recojo en esas sucursales o domicilio con un envío por sucursal; reserva temporal de 15 minutos visible (AD08). |
| Mixto | 5 | Un solo cobro; en la confirmación, las líneas impresas siguen su seguimiento y las digitales se descargan al instante. |

Para iniciar el pago, la cuenta debe tener el correo verificado (CAR-21); el costo del despacho a domicilio es fijo por cada sucursal que atiende (CAR-23). Antes de pagar, el cliente acepta los términos, el tratamiento de sus datos personales (Ley N.° 29733) y, si compra libros digitales, «Cambios y devoluciones» (antes «política de reembolso»). Los avisos por WhatsApp son una opción que no se exige para pagar. Si el Inventario no responde, el checkout informa que no puede validar el stock y **no cobra** (AC03); los libros digitales siguen comprándose.

### 2.1 Tarjeta de libro

Portada protagonista; título en serif; autor en sans; insignia de **formato** («Impreso» o «Digital»); disponibilidad con texto e icono («En 3 sucursales», «Disponible al instante», «Agotado»); y precio con jerarquía clara. Bordes discretos; el elevado y la sombra se reservan para el hover.

### 2.2 Libros digitales en la interfaz

| Elemento | Comportamiento |
| :--- | :--- |
| Pestañas de formato | Entre las migas y la portada, «Libro físico» y «Libro digital» (la actual al frente) con un punto de color y su leyenda; cada edición con su ISBN y precio. Detalles de la edición plegados (`web-ficha-ampliada`). |
| Licencia | Si la edición digital no está disponible en el territorio del comprador o su licencia venció, no se ofrece y se explica el motivo. |
| Mi biblioteca | Lista de libros digitales comprados, formato, descargas restantes (de 5) y botón de descarga. |
| Estados de descarga | Disponible, enlace vencido (se genera uno nuevo), límite alcanzado, licencia retirada (el acceso ya concedido se mantiene) y archivo no disponible. |
| Reembolso | La política se muestra en el checkout y en el detalle de la compra. |
