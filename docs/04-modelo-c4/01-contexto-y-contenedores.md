# Contexto y contenedores (niveles 1 y 2)

## 1. Nivel 1: contexto del sistema

BabelHub es un sistema de software formado por dos servicios (E-commerce e Inventario) que usan personas de cuatro roles y que se apoya en servicios externos.

```mermaid
flowchart LR
CLI["Cliente<br/>compra libros impresos y digitales y usa el asistente"]
VIS["Visitante<br/>navega y registra reclamos"]
ENC["Encargado de sucursal<br/>gestiona el stock y los pedidos de su sucursal"]
LOG["Personal de logística<br/>traslados y guías de envío"]
ADM["Administrador central<br/>catálogo, usuarios, auditoría y reclamos"]

BH(["BabelHub<br/>tienda en línea e inventario multi-sucursal"])

PAG["Mercado Pago<br/>pagos con Yape y tarjeta"]
ENV["Operador logístico<br/>guías y seguimiento"]
LLM["Proveedor de LLM<br/>respuestas del asistente"]
WA["WhatsApp<br/>vía n8n y Evolution API"]
COR["Proveedor de correo<br/>códigos, respuestas y alertas"]
ALM["Almacén de archivos<br/>libros digitales (Oracle)"]
RESP["Almacén de respaldos<br/>Cloudflare R2"]

CLI --> BH
VIS --> BH
ENC --> BH
LOG --> BH
ADM --> BH
BH --> PAG
BH --> ENV
BH --> LLM
BH --> WA
BH --> COR
BH --> ALM
BH --> RESP
CLI -.->|"descarga con enlace firmado"| ALM

classDef n fill:#222,stroke:#fff,color:#fff
classDef s fill:#444,stroke:#fff,stroke-width:3px,color:#fff
class CLI,VIS,ENC,LOG,ADM,PAG,ENV,LLM,WA,COR,ALM,RESP n
class BH s
```

| Actor o sistema | Relación | Fuente |
| :--- | :--- | :--- |
| Cliente y visitante | Compran, consultan pedidos y biblioteca y registran reclamos; solo el cliente con sesión usa el asistente (el visitante ve la invitación a ingresar). | `docs/01-analisis-de-sistema/05-actores-y-permisos.md` |
| Encargado, logística y administración | Operan el inventario, los traslados, los envíos, el catálogo y la auditoría según su rol y alcance. | Ídem |
| Mercado Pago | Cobra y reembolsa; su estado se consulta por la referencia del intento (los avisos firmados quedan deshabilitados sin secreto). | AD17, RC04 |
| Operador logístico | Genera guías de envío. | RC05 |
| Proveedor de LLM | Genera las respuestas del asistente; está fuera del país y recibe solo datos mínimos, sin datos de cuenta ni de pedidos. | RC10, RC17 |
| WhatsApp (n8n + Evolution API) | Avisos de pedidos y traslados con consentimiento. | AD16, RC12 |
| Proveedor de correo | Códigos de seguridad, respuestas a reclamos y alertas a la administración. | AD30, RC18 |
| Almacén de archivos | Guarda los EPUB y PDF (Oracle); entrega con URL firmada. | AD19 |
| Almacén de respaldos | Copias y archivo de cambios cifrados de las bases (Cloudflare R2, provisional). | AD27 |

## 2. Nivel 2: contenedores

Un contenedor es una aplicación o un almacén de datos desplegable por separado. El diagrama muestra los dos servicios, sus bases y la herramienta de avisos, dentro de las dos VMs gratuitas en uso (VM-AUX está aplazada; despliegue §6.2). Las VMs, los límites de memoria y la red están en el [despliegue](../02-arquitectura-de-software/05-despliegue.md).

```mermaid
flowchart TD
NAV["Navegador<br/>cliente, sucursal, administración"]
CF["Cloudflare<br/>DNS, TLS, WAF, límites y túnel"]

subgraph VEN["VM-VENTAS - ARM"]
NGX["cloudflared y Nginx<br/>entrada y enrutamiento por host"]
ECO["Servicio E-commerce<br/>ASP.NET Core - monolito modular<br/>web, 10 módulos"]
RED[("Redis<br/>caché y contadores")]
N8N["n8n + Evolution API<br/>avisos por WhatsApp"]
end

subgraph INVM["VM-INVENTARIO - ARM"]
INV["Servicio Inventario<br/>ASP.NET Core - monolito modular<br/>4 módulos"]
GES["E-commerce en perfil gestión<br/>sirve Sucursal y Admin"]
BDE[("PostgreSQL<br/>base ecommerce<br/>esquema por módulo")]
BDI[("PostgreSQL<br/>base inventario")]
end

subgraph EXT["Sistemas externos"]
PAG["Mercado Pago"]
ENV["Operador logístico"]
LLM["Proveedor de LLM"]
COR["Proveedor de correo"]
ALM[("Almacén de archivos")]
RESP[("Almacén de respaldos<br/>Cloudflare R2")]
WA["WhatsApp"]
end

NAV -->|"HTTPS"| CF
CF --> NGX
NGX -->|"tienda"| ECO
NGX -->|"gestión"| GES
ECO -->|"REST"| INV
GES -->|"REST"| INV
INV -.->|"aviso: traslado recibido<br/>y avisos de traslado (D10)"| ECO
ECO --> BDE
GES --> BDE
INV --> BDI
ECO --> RED
ECO -->|"webhook"| N8N
N8N --> WA
ECO --> PAG
ECO --> ENV
ECO -->|"sube y firma URLs"| ALM
BDE -->|"respaldo cifrado"| RESP
BDI -->|"respaldo cifrado"| RESP
ECO -->|"códigos, reclamos y alertas"| COR
ECO --> LLM
NAV -.->|"descarga con URL firmada"| ALM

classDef n fill:#222,stroke:#fff,color:#fff
class NAV,CF,NGX,ECO,INV,GES,RED,N8N,BDE,BDI,PAG,ENV,LLM,COR,ALM,RESP,WA n
```

| Contenedor | Tecnología | Responsabilidad | Specs principales |
| :--- | :--- | :--- | :--- |
| **Servicio E-commerce** | ASP.NET Core, EF Core, MVC con Razor, htmx, Tailwind y daisyUI | Interfaz por áreas (Tienda, Sucursal, Admin) y los módulos Catálogo, Carrito y checkout, Pagos, Pedidos, Envíos, Devoluciones, Biblioteca digital, Libro de Reclamaciones, Identidad y Asistente. Sesión del lado del servidor en la base. | `ecommerce-*`, `identidad-seguridad`, `asistente-compra-ia`, `web-*` |
| **Servicio Inventario** | ASP.NET Core, EF Core | Fuentes y rutas, stock vendible, unidades vendidas, reservas y selección de fuente, traslados, ajustes e ingreso de mercadería. Sin entrada pública. | `inventario-*` |
| **Réplica de gestión** | La misma imagen del E-commerce | Áreas Sucursal y Admin; desde el 2026-11-25 es el único proceso que las sirve (DD-102). | AD11, AD15 |
| **Redis** | Redis | Caché de disponibilidad y catálogo, y contadores de límites. | AD06 |
| **n8n + Evolution API** | n8n, Evolution API | Plantillas y envío de avisos por WhatsApp. | AD16 |
| **PostgreSQL** (bases `ecommerce` e `inventario`) | PostgreSQL | Una instancia con una base por servicio, un esquema por módulo y un rol por esquema; sin acceso desde Internet. | AD03, AD18 |
| **Nginx y Cloudflare** | Nginx, Cloudflare | Entrada única, TLS, WAF, límites en el borde y enrutamiento por host (tienda y gestión). | AD13, AD14 |

Los elementos transversales (**auditoría** y **seguridad**: límites, errores y eventos) no son contenedores: se implementan en cada servicio con el mismo contrato (`transversal-auditoria`, `transversal-seguridad`).

## 3. Fronteras de confianza

Se dibujan sobre este nivel en el [modelo de amenazas](../05-seguridad/01-modelo-de-amenazas.md) §2: Internet → borde, borde → servicios, servicio → datos, entre las VMs y servicios ↔ proveedores externos.
