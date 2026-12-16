# Componentes (nivel 3)

Cada diagrama abre un contenedor del [nivel 2](01-contexto-y-contenedores.md) y muestra sus **módulos** (casos de uso y reglas agrupados) y los **puertos** que usan, con la Infraestructura que los implementa. Son vistas de referencia a nivel de módulo: los nombres de clases y proyectos los fija el `plan.md` de cada spec. Convención: rectángulo = módulo; cilindro = almacén; óvalo = puerto.

## 1. Servicio de Inventario (monolito modular)

```mermaid
flowchart TD
API["Api<br/>controladores v1, credencial, límites"]

subgraph APL["Aplicación y Dominio"]
FUE["Fuentes y disponibilidad<br/>FUE-01 a FUE-11"]
RUT["Rutas entre fuentes<br/>FUE-12 a FUE-14"]
RES["Reservas y selección de fuente<br/>SEL-01 a SEL-46"]
TRA["Traslados<br/>TRA-01 a TRA-17"]
AJU["Ajustes<br/>AJU-01 a AJU-12"]
EXP["Expiración de reservas<br/>trabajo de fondo"]
AUD["Auditoría y eventos de seguridad<br/>AUD, SEG"]
end

subgraph PUE["Puertos"]
PR(["Repositorio de inventario"])
PC(["Caché"])
PN(["Buzón de avisos de traslado<br/>D10 de transversal-notificaciones"])
PA(["Registro de auditoría"])
PT(["Reloj y usuario actual"])
end

subgraph INF["Infraestructura"]
DB[("PostgreSQL<br/>base inventario")]
RE[("Redis")]
N8["Api del E-commerce<br/>REST, solicitar-aviso"]
end

API --> FUE
API --> RES
API --> TRA
API --> AJU
API --> RUT
RES -->|"stock vendible"| FUE
RES -->|"plazo y cercanía"| RUT
TRA -->|"consume y recrea la reserva"| RES
AJU -->|"stock físico"| FUE
EXP --> RES
FUE --> PR
RES --> PR
TRA --> PR
AJU --> PR
RUT --> PR
FUE --> PC
TRA --> PN
FUE --> AUD
RES --> AUD
TRA --> AUD
AJU --> AUD
RUT --> AUD
AUD --> PA
EXP --> PT
PR --> DB
PA --> DB
PC --> RE
PN --> N8

classDef n fill:#222,stroke:#fff,color:#fff
class API,FUE,RUT,RES,TRA,AJU,EXP,AUD,PR,PC,PN,PA,PT,DB,RE,N8 n
```

| Componente | Responsabilidad | Spec |
| :--- | :--- | :--- |
| Fuentes y disponibilidad | Fuente por sucursal, stock físico, reservado y vendible (nunca negativo), consulta consolidada y por fuente. | `inventario-fuentes` |
| Rutas entre fuentes | Plazo estimado en días entre dos fuentes, como dato; ordena fuentes por cercanía. | `inventario-fuentes` |
| Reservas y selección de fuente | Reservas temporales, límites por cliente y origen, selección de la fuente, consulta previa sin reservar y descuento de físico al entregar o pasar a en reparto. | `inventario-seleccion-fuente` |
| Traslados | Ciclo solicitado → recibido, cancelación al anular el pedido y movimiento de la reserva vinculada. | `inventario-traslados` |
| Ajustes | Merma, daño, corrección de conteo y reingreso por devolución. | `inventario-ajustes` |
| Expiración de reservas | Marca como expiradas las reservas vencidas; con credencial de servicio de mínimo privilegio. | `inventario-seleccion-fuente`, IDE-30 |
| Auditoría y eventos de seguridad | Contrato único de auditoría en la misma transacción, accesos denegados y límites excedidos. | `transversal-auditoria`, `transversal-seguridad` |

## 2. Servicio de E-commerce (monolito modular)

Once módulos, cada uno con su spec: Catálogo, Carrito y checkout, Pagos, Pedidos, Envíos, Devoluciones, Biblioteca digital, Libro de Reclamaciones, Identidad, Asistente e interfaz web. Los módulos Identidad, Asistente e interfaz web tienen su propio diagrama más abajo (§3 a §5). Entre módulos solo se llaman por sus contratos públicos.

```mermaid
flowchart TD
API["Api<br/>controladores v1, credencial, límites"]

subgraph APL["Aplicación y Dominio"]
CAT["Catálogo y licencias<br/>CAT"]
CAR["Carrito y checkout<br/>CAR"]
PAG["Pagos<br/>PAG"]
PED["Pedidos<br/>PED"]
BIB["Biblioteca digital<br/>BIB"]
ENV["Envíos<br/>ENV"]
DEV["Devoluciones<br/>DEV"]
REC["Libro de Reclamaciones<br/>REC"]
AUD["Auditoría y seguridad"]
end

subgraph PUE["Puertos"]
PI(["Cliente de inventario"])
PP(["Pasarela de pago"])
PE(["Servicio de envío"])
PN(["Notificador"])
PM(["Enviador de correo"])
PF(["Almacén de archivos"])
PR(["Repositorio de ventas"])
PC(["Caché"])
end

subgraph EXT["Infraestructura y externos"]
INV["Servicio de Inventario<br/>(REST de solo lectura)"]
CUL["Mercado Pago"]
OPE["Operador logístico"]
N8["n8n"]
COR["Proveedor de correo"]
ALM[("Almacén de archivos")]
DB[("PostgreSQL<br/>base ecommerce")]
RE[("Redis")]
end

API --> CAT
API --> CAR
API --> PAG
API --> PED
API --> BIB
API --> ENV
API --> DEV
API --> REC
CAR -->|"precio y licencia"| CAT
CAR -->|"consulta y reserva"| PI
PAG -->|"cobra el pedido"| CAR
PAG -->|"confirma"| PED
PED -->|"concede accesos"| BIB
PED -->|"entrega, no recogido, anulación"| PI
ENV -->|"estado de la línea"| PED
ENV -->|"descuenta al pasar a en reparto"| PI
DEV -->|"reembolso"| PAG
DEV -->|"revoca acceso"| BIB
DEV -->|"reingreso"| PI
BIB --> PF
CAT --> PF
PAG --> PP
ENV --> PE
PED --> PN
DEV --> PN
REC --> PM
CAT --> PC
CAT --> PR
CAR --> PR
PED --> PR
BIB --> PR
REC --> PR
PI --> INV
PP --> CUL
PE --> OPE
PN --> N8
PM --> COR
PF --> ALM
PR --> DB
PC --> RE
CAT --> AUD
PED --> AUD
BIB --> AUD
REC --> AUD

classDef n fill:#222,stroke:#fff,color:#fff
class API,CAT,CAR,PAG,PED,BIB,ENV,DEV,REC,AUD,PI,PP,PE,PN,PM,PF,PR,PC,INV,CUL,OPE,N8,COR,ALM,DB,RE n
```

| Componente | Responsabilidad | Spec |
| :--- | :--- | :--- |
| Catálogo y licencias | Obras, ediciones, ISBN único, licencias digitales, búsqueda y validación de archivos y portadas subidos. | `ecommerce-catalogo` |
| Carrito y checkout | Carrito persistente, validación de stock, reserva, aceptación de textos legales y correo verificado. | `ecommerce-carrito-checkout` |
| Pagos | Cobro único con idempotencia, conciliación y reembolsos; confirma pedido, reservas y accesos. | `ecommerce-pagos` |
| Pedidos | Líneas y estados, recojo, no recogido y anulación. | `ecommerce-pedidos` |
| Biblioteca digital | Accesos, descargas con enlace firmado y tope, ayuda y restitución. | `ecommerce-biblioteca-digital` |
| Envíos | Guías, seguimiento y descuento de físico al pasar a en reparto. | `ecommerce-envios` |
| Devoluciones | Solicitud, aprobación, reembolso, reingreso y revocación de accesos. | `ecommerce-devoluciones` |
| Libro de Reclamaciones | Hojas, constancia, límite por origen, descarte sin borrado y respuesta por correo. | `ecommerce-libro-reclamaciones` |
| Notificador | Contrato de aviso por WhatsApp, que nunca interrumpe un caso de uso. | `transversal-notificaciones` |

## 3. Módulo Identidad (dentro del E-commerce)

Módulo de versión reducida: Presentación y Aplicación con acceso a datos simple, sin Dominio separado. Tiene su propio esquema `identidad` y su propio rol de base de datos; los demás módulos usan su contrato público, nunca sus tablas.

```mermaid
flowchart TD
API["Api<br/>registro, ingreso, credenciales, usuarios"]

subgraph APL["Aplicación"]
REG["Registro, verificación y aceptación de textos<br/>IDE-01, IDE-16, IDE-34"]
SES["Sesión y credenciales<br/>IDE-02, IDE-08, IDE-14, IDE-33"]
REC["Recuperación de acceso<br/>IDE-17 a IDE-19"]
MFA["Segundo factor y códigos de respaldo<br/>IDE-20 a IDE-22"]
USU["Usuarios, roles y sucursal<br/>IDE-04 a IDE-07, IDE-23"]
CTA["Cuenta, consentimientos y solicitudes ARCO<br/>IDE-11, IDE-12, IDE-24 a IDE-28, IDE-32"]
CLA["Claves de firma<br/>IDE-35, IDE-36"]
AUD["Auditoría, límites y eventos de seguridad"]
end

subgraph PUE["Puertos"]
PR(["Repositorio de identidad"])
PM(["Enviador de correo"])
PA(["Registro de auditoría"])
PT(["Reloj"])
end

DB[("PostgreSQL<br/>esquema identidad<br/>de la base ecommerce")]
COR["Proveedor de correo"]

API --> REG
API --> SES
API --> REC
API --> MFA
API --> USU
API --> CTA
SES -->|"firma"| CLA
SES --> MFA
REG --> PM
REC --> PM
USU --> PM
REG --> PR
SES --> PR
REC --> PR
MFA --> PR
USU --> PR
CTA --> PR
CLA --> PR
REG --> AUD
USU --> AUD
CTA --> AUD
AUD --> PA
PR --> DB
PA --> DB
PM --> COR
REC --> PT

classDef n fill:#222,stroke:#fff,color:#fff
class API,REG,SES,REC,MFA,USU,CTA,CLA,AUD,PR,PM,PA,PT,DB,COR n
```

## 4. Módulo Asistente (dentro del E-commerce)

Módulo de versión reducida y de solo lectura (AD28), solo para clientes con sesión (ASI-19). Corre en el proceso del E-commerce con un cliente HTTP propio hacia el LLM, un límite de 5 consultas simultáneas y 30 segundos por llamada (ASI-20), para que su falla no afecte la compra.

```mermaid
flowchart TD
API["Api<br/>consulta del cliente con sesión"]

subgraph APL["Aplicación"]
CON["Consulta<br/>valida sesión de cliente, textos aceptados, tamaño,<br/>límites, tope de gasto y apagado<br/>ASI-09, ASI-14, ASI-19, ASI-24, ASI-25, ASI-32"]
REC["Recomendación y disponibilidad<br/>ASI-01, ASI-02, ASI-10, ASI-31"]
AYU["Respuestas de la ayuda y enlace a «Mis pedidos»<br/>ASI-04, ASI-21, ASI-22"]
GUA["Guardas de salida<br/>texto plano, enlaces del servidor, cifras y títulos<br/>fundados en los datos, tope<br/>ASI-12, ASI-16, ASI-17, ASI-35"]
end

subgraph PUE["Puertos"]
PC(["Catálogo y disponibilidad<br/>contratos públicos, solo lectura"])
PA(["Ayuda publicada del asistente<br/>versión aprobada"])
PL(["Proveedor de LLM"])
PG(["Contador de gasto del día<br/>ASI-24"])
end

ECO["Contratos públicos de Catálogo e Identidad<br/>(mismo proceso)"]
LLM["Proveedor de LLM"]
RE[("Redis<br/>almacén de contadores<br/>lim:asistente-gasto:")]

API --> CON
CON --> REC
CON --> AYU
CON --> GUA
CON --> ECO
REC --> PC
AYU --> PA
CON --> PL
CON --> PG
PC --> ECO
PL --> LLM
PG --> RE

classDef n fill:#222,stroke:#fff,color:#fff
class API,CON,REC,AYU,GUA,PC,PA,PL,PG,ECO,LLM,RE n
```

El asistente no tiene acceso a ninguna base de datos ni herramientas de escritura, ni un cliente propio del Inventario: la disponibilidad le llega por el contrato público del Catálogo. Del Catálogo usa dos lecturas: `IObrasParaElAsistente.ListarOfrecidas` (el catálogo compacto, sin precio ni disponibilidad, que guarda en memoria a lo más 10 minutos) e `IConsultaDeCatalogo.ObtenerObra` (vigencia, precio y disponibilidad de las obras elegidas, leídos al responder). Su único estado fuera del proceso es el contador de gasto del día en el almacén de contadores de límites (Redis), con la clave `lim:asistente-gasto:{AAAAMMDD}` dentro del permiso actual del usuario `limites`; si el almacén no responde o niega el permiso, el asistente informa que no está disponible (decisión D08 de `asistente-compra-ia`). El componente de estado de pedidos y su puerto (cliente de pedidos con el contexto de lectura de 5 minutos del cliente, IDE-33) quedan diferidos a una versión posterior; por ahora el asistente solo enlaza «Mis pedidos» (ASI-04).

## 5. Interfaz web (presentación del E-commerce)

La interfaz web es la capa de Presentación del E-commerce (AD15): la Presentación no tiene reglas de negocio, llama a los módulos en el mismo proceso por sus contratos públicos y al Inventario por REST, solo desde el servidor. Las reglas de la sesión web, del borrador de pantalla y del área por rol son del módulo `Web` (Dominio, Aplicación e Infraestructura, esquema `web`), que usa los contratos públicos de Identidad, Auditoría, Catálogo y Plataforma. Se sirve en dos hosts (tienda y gestión).

```mermaid
flowchart TD
subgraph AREAS["Áreas por rol"]
TIE["Tienda<br/>catálogo, carrito, checkout, biblioteca, cuenta, reclamos, índice infinito"]
SUC["Sucursal<br/>inventario, ajustes, pedidos de recojo, traslados, envíos"]
ADM["Admin<br/>catálogo, usuarios, pedidos, reclamos, auditoría, alertas"]
end

subgraph INF["Módulo Web y su Presentación"]
SESW["Sesión del servidor (módulo Web)<br/>WEB-04, WEB-19, WEB-27, WEB-28"]
SEGW["Cabeceras, CSRF y errores<br/>WEB-05, WEB-07, WEB-18"]
LEG["Textos legales versionados<br/>WEB-08, WEB-29"]
MEZ["Mezcla de auditoría y alertas<br/>AUD-09, AUD-17, AUD-18"]
end

subgraph CLI["Clients - HttpClient tipados"]
CE["Contratos de los módulos del E-commerce<br/>(mismo proceso)"]
CI["Cliente REST del Inventario"]
CD["Contrato del módulo Identidad"]
CA["Contrato del módulo Asistente"]
end

TIE --> SESW
SUC --> SESW
ADM --> SESW
ADM --> MEZ
TIE --> LEG
TIE --> CE
TIE --> CA
SUC --> CE
SUC --> CI
ADM --> CE
ADM --> CI
ADM --> CD
MEZ --> CE
MEZ --> CI
MEZ --> CD
SESW --> CD
AREAS --> SEGW

classDef n fill:#222,stroke:#fff,color:#fff
class TIE,SUC,ADM,SESW,SEGW,LEG,MEZ,CE,CI,CD,CA n
```

| Aspecto | Regla |
| :--- | :--- |
| Referencias | Solo a los contratos públicos de los módulos y a `BabelHub.Shared`; nunca al interior de un módulo ni al Dominio, Aplicación o Infraestructura del Inventario. |
| Llamadas | Solo desde el servidor; el navegador no ve credenciales ni llama a los servicios. |
| Descargas | La Web redirige al enlace firmado; no transporta el archivo. |
| Auditoría | Pide a cada servicio (E-commerce e Inventario) su página y mezcla por fecha; sin reglas de negocio. |

## 6. Elementos compartidos

| Elemento | Dónde vive | Regla |
| :--- | :--- | :--- |
| `BabelHub.Shared` | Referenciado por Presentación e Infraestructura de ambos servicios | Solo contratos (DTOs, constantes); no lo referencian Dominio ni Aplicación. |
| Auditoría y eventos de seguridad | En cada servicio (en el E-commerce, la de Identidad aparte en su esquema aislado), mismo contrato | Misma transacción que el cambio; si no se puede auditar, la operación falla (AUD-04). |
| Errores uniformes y límites | En cada Api | `problem+json` y respuesta única de límite excedido (SEG-03, SEG-07). |
