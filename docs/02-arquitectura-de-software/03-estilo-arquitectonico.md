# Estilo arquitectónico

## 1. Estilo seleccionado

**Arquitectura basada en servicios (*Service-Based*) de granularidad gruesa, con dos servicios**: el sistema de **E-commerce** y el sistema de **Inventario Multi-Fuente**. Cada servicio es un **monolito modular** con **Clean Architecture** en cuatro capas.

- **Estructura global:** dos sistemas independientes e interoperables. Cada uno se construye, versiona y despliega por separado, tiene su propia base de datos y se integra con el otro por **REST síncrono** y un contrato estrecho (disponibilidad, reservar, confirmar, liberar y el aviso de traslado recibido).
- **Estructura de cada servicio:** un monolito modular. Los módulos corresponden a las specs, tienen un contrato público y un interior privado, y se hablan en el mismo proceso por esos contratos.
  - **E-commerce** (11 módulos): Catálogo, Carrito y checkout, Pagos, Pedidos, Envíos, Devoluciones, Biblioteca digital, Libro de Reclamaciones, Identidad, Asistente y la interfaz web (Tienda, Sucursal y Admin). La web es la capa de presentación del E-commerce, no un servicio aparte (AD15).
  - **Inventario** (4 módulos): Fuentes (incluye las unidades vendidas), Selección de fuente y reservas, Traslados y Ajustes (incluye el ingreso de mercadería).
- **Estructura interna:** cuatro capas (Presentación, Aplicación, Dominio, Infraestructura) cuyas dependencias apuntan siempre hacia el dominio. Los módulos son carpetas y espacios de nombres dentro de cada capa.
- **Unidad de despliegue:** cada servicio tiene su propia imagen, versión y configuración. En qué VM corre cada uno es una decisión de despliegue (AD11), no del estilo: ver [despliegue](05-despliegue.md).

**Justificación:** la red prevista es de 5 a 10 sucursales, hay un solo equipo y los recursos gratuitos son 2 OCPU y 12 GB de RAM ARM más dos VMs AMD micro (DA09). Con ese presupuesto, más servicios agregarían coordinación y consumo sin ventaja real de escalamiento, y un monolito único mezclaría el inventario con la venta. La separación que sí vale su costo es la que protege el problema central: el **Inventario** se aísla del resto porque (1) lo usa personal de sucursal y no el público, (2) debe poder operar aunque la tienda esté caída o en despliegue, y (3) su regla de oro, el stock nunca negativo, se prueba y asigna recursos por separado (DA01). Dentro de cada sistema, los módulos con límites verificados dan el orden de los servicios sin su costo de red (DA08).

## 2. Diagrama de arquitectura

```mermaid
flowchart TD
subgraph CLIENTES["CLIENTES"]
Nav["Navegador - cliente, sucursal, administración"]
end
subgraph BORDE["BORDE DE RED"]
CF["Cloudflare - DNS, TLS, WAF, límites y túnel"]
NGX["Nginx - enrutamiento por host"]
end
subgraph ECO["SERVICIO E-COMMERCE - monolito modular, 4 capas"]
WEB["Interfaz web<br/>Tienda, Sucursal y Admin"]
MCAT["Catálogo"]
MCAR["Carrito y checkout"]
MPAG["Pagos"]
MPED["Pedidos"]
MENV["Envíos"]
MDEV["Devoluciones"]
MBIB["Biblioteca digital"]
MREC["Libro de Reclamaciones"]
MIDE["Identidad"]
MASI["Asistente"]
end
subgraph INV["SERVICIO INVENTARIO - monolito modular, 4 capas"]
MFUE["Fuentes y vendidos"]
MSEL["Selección y reservas"]
MTRA["Traslados"]
MAJU["Ajustes e ingreso"]
end
subgraph DATOS["DATOS"]
BDE[("BD ecommerce<br/>esquema por módulo")]
BDI[("BD inventario")]
RED[("Caché Redis")]
end
subgraph EXTERNOS["SISTEMAS EXTERNOS"]
PAG["Mercado Pago"]
ENV["Operador logístico"]
LLM["Proveedor de LLM"]
NOT["n8n + Evolution API<br/>WhatsApp"]
ALM[("Almacén de archivos<br/>libros digitales (Oracle)<br/>respaldos (Cloudflare R2)")]
end

Nav -->|"HTTPS"| CF
CF --> NGX
NGX --> WEB
WEB --> MCAT
WEB --> MCAR
WEB --> MPED
WEB --> MBIB
WEB --> MIDE
WEB --> MASI
MCAR --> MPAG
MCAR --> MPED
MENV --> MPED
MDEV --> MPED
MPED --> MBIB
MASI --> MCAT
MASI --> MIDE
MCAR -->|"REST + credencial de servicio"| MSEL
MCAT -->|"REST"| MFUE
WEB -->|"REST - gestión de sucursal"| MFUE
WEB -->|"REST - gestión de sucursal"| MTRA
WEB -->|"REST - gestión de sucursal"| MAJU
MENV -->|"REST"| MSEL
MDEV -->|"REST"| MAJU
MTRA -.->|"REST: traslado recibido"| MPED
MIDE -.->|"clave pública de verificación"| INV

MCAT --> BDE
MCAR --> BDE
MPED --> BDE
MIDE --> BDE
MFUE --> BDI
MSEL --> BDI
MTRA --> BDI
MAJU --> BDI
ECO --> RED

MPAG -->|"pagos"| PAG
MENV -->|"envíos"| ENV
ECO -->|"avisos"| NOT
MTRA -.->|"REST: solicitar aviso de traslado"| ECO
MBIB -->|"archivos digitales"| ALM
Nav -.->|"descarga con URL firmada"| ALM
MASI -->|"consultas"| LLM

style Nav fill:#222,stroke:#fff,color:#fff
style NOT fill:#222,stroke:#fff,color:#fff
style ALM fill:#222,stroke:#fff,color:#fff
style CLIENTES fill:#222,stroke:#fff,stroke-width:2px,color:#fff
style BORDE fill:#222,stroke:#fff,stroke-width:2px,color:#fff
style ECO fill:#222,stroke:#fff,stroke-width:2px,color:#fff
style INV fill:#222,stroke:#fff,stroke-width:2px,color:#fff
style DATOS fill:#222,stroke:#fff,stroke-width:2px,color:#fff
style EXTERNOS fill:#222,stroke:#fff,stroke-width:2px,color:#fff
style WEB fill:#222,stroke:#fff,color:#fff
style CF fill:#222,stroke:#fff,color:#fff
style NGX fill:#222,stroke:#fff,color:#fff
style MCAT fill:#222,stroke:#fff,color:#fff
style MCAR fill:#222,stroke:#fff,color:#fff
style MPAG fill:#222,stroke:#fff,color:#fff
style MPED fill:#222,stroke:#fff,color:#fff
style MENV fill:#222,stroke:#fff,color:#fff
style MDEV fill:#222,stroke:#fff,color:#fff
style MBIB fill:#222,stroke:#fff,color:#fff
style MREC fill:#222,stroke:#fff,color:#fff
style MIDE fill:#222,stroke:#fff,color:#fff
style MASI fill:#222,stroke:#fff,color:#fff
style MFUE fill:#222,stroke:#fff,color:#fff
style MSEL fill:#222,stroke:#fff,color:#fff
style MTRA fill:#222,stroke:#fff,color:#fff
style MAJU fill:#222,stroke:#fff,color:#fff
style BDE fill:#222,stroke:#fff,color:#fff
style BDI fill:#222,stroke:#fff,color:#fff
style RED fill:#222,stroke:#fff,color:#fff
style PAG fill:#222,stroke:#fff,color:#fff
style ENV fill:#222,stroke:#fff,color:#fff
style LLM fill:#222,stroke:#fff,color:#fff
```

> Las flechas entre módulos del diagrama muestran el **flujo de la operación** (quién inicia el caso de uso), no la dependencia de código: la dependencia la fijan la columna `depende` de las specs y la tabla de §3.1 y de `docs/03` §1.1 (por ejemplo, Envíos y Devoluciones dependen de Pedidos aunque el diagrama dibuje el flujo inverso).

La vista de despliegue sobre las VMs de Oracle está en [despliegue](05-despliegue.md). Las llamadas entre módulos del mismo servicio se dibujan solo donde importan; en el nivel 3 de C4 están completas.

## 3. Componentes y responsabilidades

| Componente | Responsabilidad | Decisión |
| :--- | :--- | :--- |
| **Servicio E-commerce** | Todo lo que ve el cliente y la administración de la venta: catálogo (impresos y digitales), carrito, checkout, pagos, pedidos, envíos, devoluciones, biblioteca digital, Libro de Reclamaciones, identidad y asistente, con la interfaz web de Tienda, Sucursal y Admin. Único sistema con el que interactúa el cliente final. | AD01, AD02, AD15 |
| **Interfaz web** | Capa de presentación del E-commerce (MVC con Razor y htmx): tres áreas por rol. La Presentación no contiene reglas de negocio; las de la sesión web (plazos, renovación, cierre, borrador y área por rol) son del módulo `Web`. Llama a los módulos en el mismo proceso y al Inventario por REST, solo desde el servidor. Se sirve en dos hosts: la tienda y la gestión del personal. | RC01, RC03, AD15 |
| **Módulo Identidad** | Autentica usuarios (con segundo factor para el personal), emite credenciales con rol y sucursal, firma con una clave propia que rota, y emite el contexto de lectura del asistente (sin consumidor en esta versión: el estado de pedidos del asistente queda diferido). Su esquema tiene un rol aparte. | AD05, AD18, AD22 |
| **Módulo Asistente** | Recomienda libros y responde dudas de clientes con sesión con datos del catálogo (que incluye la disponibilidad del Inventario), de su ayuda propia publicada y un LLM externo. Solo lectura; su caída no afecta la compra. | AD07, AD28 |
| **Servicio Inventario** | Fuentes por sucursal, stock vendible (físico − reservas), reservas, selección de fuente, traslados, ajustes, ingreso de mercadería y unidades vendidas. Sin entrada pública. | AD01, AD08 |
| **Bases `ecommerce` e `inventario`** | Una base por servicio, con un esquema por módulo y un rol por esquema; Identidad queda aislada por rol. No hay llaves foráneas ni consultas entre bases. | AD03, AD12, AD18 |
| **Cloudflare y Nginx** | Cloudflare protege, cifra y limita el acceso; Nginx enruta por host (tienda y gestión). | AD13, AD14 |
| **Notificaciones (n8n + Evolution API)** | Reciben avisos por webhook del E-commerce (el Inventario le pide los suyos por REST, D10 de `transversal-notificaciones`) y los envían por WhatsApp; su falla no bloquea ninguna operación. | AD16 |
| **Almacén de archivos** | Guarda los EPUB y PDF en un bucket privado (Oracle); el cliente descarga con URL firmada de corta duración. Los respaldos cifrados van a un almacén aparte (Cloudflare R2, desde el 2026-11-25). | AD19, AD20, AD27 |
| **Caché Redis** | Disponibilidad (corta duración), catálogo (mayor duración) y contadores de límites; vive en la VM del E-commerce. | AD06 |

### 3.1 Módulos de cada servicio

Cada módulo es una carpeta dentro de las capas del servicio (no un proyecto aparte), con un contrato público en la raíz y un interior privado `Interno` (regla 13 de `AGENTS.md`). La tabla resume su responsabilidad y su spec; las dependencias completas, sin ciclos, y los contratos están en [módulos y contratos](../03-diseno-de-software/04-modulos-y-contratos.md) §1.1 y el comportamiento exacto en cada spec.

**Servicio E-commerce (11 módulos)**

| Módulo | Responsabilidad | Spec | Depende de |
| :--- | :--- | :--- | :--- |
| **Catálogo** | Obras, ediciones impresas y digitales, licencias, portadas y archivos; muestra la disponibilidad y registra el stock inicial y el ingreso de mercadería en el Inventario. Un título agotado no se da de baja. | `ecommerce-catalogo` | Cliente del Inventario |
| **Carrito y checkout** | Carrito del cliente, validación de la compra, costo de envío y reserva previa al cobro. | `ecommerce-carrito-checkout` | Catálogo, Identidad, cliente del Inventario, interfaz web (contrato de la sucursal preferida) |
| **Pagos** | Cobro con la pasarela (Yape y tarjeta), idempotencia, pago pendiente de confirmación y reembolsos. No guarda datos de tarjeta. | `ecommerce-pagos` | Carrito y checkout, Identidad, cliente del Inventario |
| **Pedidos** | Ciclo de vida del pedido, sus líneas impresas y digitales, y su anulación o no recogido. | `ecommerce-pedidos` | Pagos, Biblioteca digital, Identidad, cliente del Inventario; define un puerto de despacho (crear y cancelar envíos) que implementa Envíos, sin depender de él |
| **Envíos** | Despacho a domicilio con operador logístico, guía y estados; descuenta el stock al pasar a en reparto. | `ecommerce-envios` | Pedidos (y su puerto de despacho, que Envíos implementa), Identidad, cliente del Inventario |
| **Devoluciones** | Solicitud, aprobación y reingreso de stock de los impresos, y reembolso. | `ecommerce-devoluciones` | Pedidos, Pagos, Biblioteca digital, Identidad, cliente del Inventario |
| **Biblioteca digital** | Acceso del titular a sus libros digitales y descargas con URL firmada de corta duración y límite por compra. Nunca consulta al Inventario. | `ecommerce-biblioteca-digital` | Catálogo, Carrito y checkout, Pagos, Identidad |
| **Libro de Reclamaciones** | Hoja de reclamación, su respuesta y su conservación. | `ecommerce-libro-reclamaciones` | Identidad |
| **Identidad** | Registro, sesión, segundo factor, usuarios y roles, derechos ARCO y firma de las credenciales; esquema aislado por rol. | `identidad-seguridad` | Ninguno (todos usan su contexto de actor) |
| **Asistente** | Recomendaciones, disponibilidad y respuestas de su ayuda propia con un LLM externo, solo para clientes con sesión; solo lectura. El estado de pedidos queda diferido a una versión posterior (enlaza «Mis pedidos»). | `asistente-compra-ia` | Catálogo, Identidad |
| **Interfaz web** | Áreas Tienda, Sucursal y Admin, sesión del servidor (módulo `Web`), estados estándar e índice infinito; la Presentación sin reglas de negocio y el módulo `Web` con las reglas de la sesión y el generador puro del índice infinito (`Web/Indice`, sin estado ni base de datos; contrato público `IIndiceInfinito`). | `web-base`, `web-indice-infinito` | Todos los módulos, cliente del Inventario |

**Servicio Inventario (4 módulos)**

| Módulo | Responsabilidad | Spec | Depende de |
| :--- | :--- | :--- | :--- |
| **Fuentes** | Sucursales como fuentes, stock físico, reservado y vendible, rutas entre fuentes, fuente de recepción y unidades vendidas. | `inventario-fuentes` | Ninguno |
| **Selección y reservas** | Consulta previa y reservas en la sucursal elegida por línea (la selección automática queda para solicitudes sin sucursal), con expiración, atómicas e idempotentes. | `inventario-seleccion-fuente` | Fuentes |
| **Traslados** | Solicitud, aprobación, despacho y recepción de traslados entre sucursales, vinculados o no a un pedido. | `inventario-traslados` | Fuentes, Selección y reservas |
| **Ajustes** | Merma, daño, corrección de conteo, ingreso de mercadería (solo en la fuente de recepción) y reingreso por devolución. | `inventario-ajustes` | Fuentes |

**Transversales** (no son módulos propios; cada servicio los cumple con el mismo contrato): auditoría (`transversal-auditoria`), seguridad (`transversal-seguridad`), notificaciones (`transversal-notificaciones`) y calidad de la plataforma (`transversal-plataforma`).


## 4. Reglas de comunicación

| Origen | Destino | Tipo | Propósito |
| :--- | :--- | :--- | :--- |
| Navegador | Cloudflare → Nginx → interfaz web | HTTPS | Enviar todas las solicitudes de la interfaz. |
| Módulos del E-commerce | Otros módulos del E-commerce | Llamada en el mismo proceso, por el contrato público del módulo | Orquestar la compra y consultar datos; nunca el interior de otro módulo ni su esquema. |
| E-commerce | Inventario | REST síncrono (red privada), con credencial de servicio y la identidad del actor | Consultar disponibilidad real, reservar, confirmar y liberar; gestión de sucursal. |
| Inventario | E-commerce | REST (aviso) | Informar que un traslado vinculado a un pedido fue recibido. |
| Asistente | Catálogo e Identidad | Contrato público de solo lectura | Obtener las obras y su disponibilidad (el Catálogo consulta al Inventario) y el estado de la cuenta, sin acceder a las bases; no usa Pedidos ni el contexto de lectura del cliente en esta versión. |
| Inventario | Módulo Identidad | Clave pública de verificación | Validar credenciales sin consultar en cada solicitud. |
| Servicios | Proveedor de correo | API externa | Códigos de seguridad, respuestas a reclamos, alertas y avisos de pago pendiente. |
| E-commerce e Inventario | Su base | SQL | Persistir; el E-commerce además usa Redis. |
| E-commerce | Mercado Pago y operador logístico | API externa | Cobrar y gestionar entregas. |
| E-commerce | n8n | Webhook (asíncrono, tolerante a fallos) | Pedir el envío de un aviso por WhatsApp (los del Inventario llegan antes al E-commerce por REST, D10 de `transversal-notificaciones`). |
| n8n | Evolution API → WhatsApp | API interna y externa | Armar y enviar el mensaje. |
| E-commerce | Almacén de archivos | API S3 (HTTPS) | Subir archivos digitales y firmar URLs de descarga (los respaldos los sube PostgreSQL a su almacén, no el E-commerce). |
| Navegador | Almacén de archivos | HTTPS con URL firmada | Descargar el libro; el servicio no transporta el archivo. |
| Asistente | Proveedor de LLM | API externa | Generar respuestas. |

## 5. Alternativas descartadas

| Alternativa | Motivo del descarte |
| :--- | :--- |
| **Monolito único** (el inventario como un módulo más) | Es la opción técnicamente más simple, pero uniría la tienda pública con la gestión de stock en un solo proceso y una sola base: el personal no podría operar el inventario si la tienda cae o se despliega, y se reescribirían los requisitos de degradación (CAR-06, CAT-12, ENV-12). Se descarta de forma consciente; el límite entre módulos de cada servicio permite reunirlos si hiciera falta. |
| **Cuatro o más servicios** (identidad, asistente y web aparte) | Cinco aplicaciones .NET sobre 1 OCPU por VM no caben ni aportan aislamiento real: compartirían VM y base. Son módulos del E-commerce con límites verificados. |
| **Microservicios finos** | Añaden coordinación, comunicación y despliegue innecesarios para 5–10 sucursales y 12 GB de RAM. |
| **SOA clásica con ESB** | Un bus de integración con orquestación central es un componente pesado que contradice AD04; la integración es REST directo con un contrato estrecho. |
| **Arquitectura orientada a eventos** | Su complejidad operativa no se justifica con el volumen previsto; REST síncrono basta. |
| **SPA que llama a las API desde el navegador** | Expone el JWT al navegador, exige CORS y añade otro stack al proyecto. |
| **Guardar los archivos digitales en la VM o en PostgreSQL** | El disco es escaso, los archivos pasarían por una VM de 1 OCPU y inflarían los respaldos. Ver AD19. |
| **Capas tradicionales** | El dominio quedaría atado a la base de datos y a los proveedores externos, y sería más difícil de probar. |

## 6. Ventajas y limitaciones

| Ventajas | Limitaciones |
| :--- | :--- |
| Aísla el inventario, la parte más crítica, de la tienda pública y de su ciclo de despliegue. | La comunicación síncrona hace que el E-commerce dependa de la disponibilidad del Inventario para vender impresos. |
| Dos aplicaciones .NET en lugar de cinco: menos memoria, menos latencia y menos piezas que operar. | La interfaz de gestión vive en el E-commerce: si cae su VM, el personal pierde la pantalla (se mitiga con la réplica de gestión). **Desde el 2026-11-25 (dos VMs, DD-100 a DD-102):** esa mitigación no alcanza si cae la VM de ventas entera, porque la entrada vive en ella. |
| Transacciones ACID dentro de cada servicio: pedido, pago y auditoría en una sola transacción. | Los límites entre módulos solo se sostienen con pruebas de arquitectura; sin ellas el monolito se degrada. |
| Reglas de negocio aisladas por módulo y fáciles de probar. | Identidad y Asistente comparten proceso con la venta: se compensa con base y rol aparte, límites de concurrencia y tiempos de espera. |
| Se adapta a recursos gratuitos limitados. | Clean Architecture agrega interfaces y proyectos, lo que implica más código base para un sistema pequeño. |
| Cada sucursal nueva es una fuente, no un cambio de código. | Si la red superara ampliamente las 20 sucursales, habría que revisar el estilo. |
| La caída de un servicio no arrastra al otro: la matriz de fallos está en [despliegue](05-despliegue.md) §6. | Las bases separadas exigen mantener la coherencia entre ventas e inventario mediante llamadas REST y reservas, no con transacciones entre servicios. |

## 7. Alineación con el estilo basado en servicios

En su formulación habitual (M. Richards y N. Ford, *Fundamentals of Software Architecture*), el estilo se reconoce por las características de la tabla. Esta tabla muestra cómo las cumple BabelHub y dónde se aparta, para que el estilo declarado coincida con lo que se construye.

| Característica del estilo | Cómo se cumple en BabelHub | Evidencia |
| :--- | :--- | :--- |
| Pocos servicios de dominio y de grano grueso (habitualmente entre 4 y 12) | **Dos** servicios muy gruesos: E-commerce e Inventario. Está por debajo del rango habitual; se declara y se justifica en §1. Cada servicio agrupa muchas capacidades. | AD01, AD02 |
| Cada servicio es una unidad de despliegue independiente | Imagen, versión y configuración propias. El E-commerce y el Inventario no referencian el Dominio, la Aplicación ni la Infraestructura del otro; solo se hablan por REST. `BabelHub.Shared` contiene únicamente contratos. | AGENTS.md §3; `tests/architecture` |
| La interfaz se separa de los servicios o va en uno de ellos | La interfaz es la capa de presentación del E-commerce y llama al Inventario solo desde el servidor. | AD15 |
| Cada servicio tiene estructura interna propia | Monolito modular con Clean Architecture en cuatro capas; los módulos tienen contrato público e interior privado. | AD09, AD02 |
| La base de datos suele ser **compartida**; dividirla por dominio es una variante válida | Una base por servicio, con esquema por módulo y rol por esquema. No hay tablas ni consultas entre bases. | AD03, AD18; [despliegue](05-despliegue.md) §5 |
| Comunicación remota síncrona, sin mensajería obligatoria | REST síncrono; sin bus de eventos. | AD04 |
| Transacciones ACID dentro de cada servicio; entre servicios, coordinación | La reserva con expiración, las claves de idempotencia y la validación definitiva contra la base sustituyen las transacciones distribuidas. | AD08, AD23 |
| Los fallos y el escalamiento se acotan por servicio | Cada servicio puede reiniciarse, actualizarse o moverse de VM por separado; la matriz de fallos define el efecto de cada caída. | [despliegue](05-despliegue.md) §3 y §6 |
| *Una VM por servicio no es un requisito del estilo* | El reparto en VMs responde a capacidad y riesgo, no al estilo. | AD11; [despliegue](05-despliegue.md) §2 |

**Dónde se aproxima o se aparta (a conciencia):**
- **Dos servicios**, en el extremo bajo del rango habitual: la escala y el presupuesto no justifican más; Richards describe los servicios de este estilo como grandes y parecidos a un monolito. Una descripción igual de exacta es «dos monolitos modulares integrados por API».
- **Base por servicio** en lugar de una compartida: más aislamiento a cambio de no poder cruzar datos con una consulta; por eso las reservas y los pedidos se coordinan por REST.
- **Dependencia síncrona E-commerce → Inventario**: es el costo de REST sin eventos; se acota con caché, tiempos de espera y el mensaje de «no se puede validar el stock».
- **Identidad y Asistente dentro del E-commerce**: menos aislamiento que como servicios; se mitiga con rol y esquema propios, contextos de lectura de 5 minutos y bulkheads.

**Cuándo revisar el estilo:** más de unas 20 sucursales; un módulo que necesite escalar de forma muy distinta al resto (por ejemplo, el catálogo, que podría separarse del E-commerce); o un requisito de procesamiento asíncrono masivo que justifique mensajería.

## 8. Relación con SOA y con el ESB

El estilo basado en servicios y la SOA clásica son estilos distintos (en *Fundamentals of Software Architecture* se tratan en capítulos separados). En sentido amplio ambos son «orientados a servicios»; la diferencia está en la topología.

| Elemento de la SOA clásica | BabelHub |
| :--- | :--- |
| Servicios con contrato explícito | Sí: REST con contratos versionados en `BabelHub.Shared`. |
| Bajo acoplamiento y autonomía | Sí, con una dependencia síncrona E-commerce → Inventario. |
| Servicios compartidos y reutilizables | Parcial: Identidad, auditoría y notificaciones dentro de cada servicio. |
| **ESB** (mediación, transformación, enrutamiento por contenido) | **No**, a propósito (AD04). |
| Orquestación centralizada | No: el checkout orquesta dentro del E-commerce. |
| Modelo canónico, registro de servicios, taxonomía | No: DTOs en `Shared` y direcciones por configuración. |
| SOAP y WS-* | No: REST con JSON. |

**Cloudflare y Nginx no son un ESB.** Cloudflare es el borde (DNS, TLS, WAF, límites de uso y túnel) y Nginx solo reparte rutas por host. Ambos tocan únicamente el tráfico de entrada; las llamadas entre servicios van directas. Lo más parecido es un API Gateway básico.

## 9. Dominio, subdominio y actores

La interfaz es una sola aplicación con tres áreas, servida en **dos hosts**:
- **Tienda** (dominio principal): visitantes y clientes.
- **Gestión** (subdominio, por ejemplo `gestion.`): el personal que no es visitante ni cliente (encargados de sucursal, logística y administración central). Tiene cookies propias, reglas más estrictas en Cloudflare y acceso protegido con Cloudflare Access y MFA.

El corte entre público y personal **no coincide con el corte entre servicios**: el personal también opera funciones del E-commerce (catálogo, envíos, devoluciones, reclamos), por eso la gestión es una sola interfaz que usa los dos servicios.
