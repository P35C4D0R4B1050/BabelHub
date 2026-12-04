# Necesidad del negocio

## 1. Contexto y problema

El libro impreso sigue generando más del 91 % de los ingresos editoriales en el Perú, mientras la venta en línea crece (PwC). Cadenas como Librerías Crisol, con más de 35 tiendas, ya ofrecen "recojo en tienda", y Buscalibre reporta que sus ventas en provincias duplican el promedio nacional. Esto confirma que hay demanda fuera de Lima y que la ventaja competitiva depende de la logística.

**Problema central:** una librería con varias sucursales no sabe, en tiempo real, cuántos ejemplares de cada título tiene en cada tienda, ni desde cuál conviene atender o trasladar un pedido. El riesgo es vender en línea un libro que ya no existe (sobreventa) o perder ventas por no usar el stock de otra sucursal.

**Justificación del planteamiento:** BabelHub se define como **dos sistemas independientes pero interoperables** (E-commerce e Inventario Multi-Sucursal) y no como una tienda en línea con inventario embebido. El inventario tiene reglas propias (reservas, traslados, auditoría) y un patrón de uso distinto (personal interno, alta escritura), por lo que conviene diseñarlo, probarlo y escalarlo por separado. Para el inventario se adopta el patrón *Multi-Source Inventory* (MSI) de Adobe Commerce: cada sucursal es una **fuente** de stock y el **stock vendible = stock físico − reservas activas**.

**Libros digitales.** La librería también vende libros digitales (EPUB y PDF). Un libro digital no tiene stock ni sucursal: se entrega de inmediato y no depende de la logística. Por eso vive en el E-commerce, no en el Inventario, y se trata como una **edición** distinta del mismo título, con su propio ISBN. A cambio, exige algo que el libro impreso no pide: una **licencia del titular de derechos** (autor o editorial) para venderlo, y medidas para que el archivo no circule fuera de quien lo compró. El marco legal se resume en el [marco legal](03-marco-legal.md).

## 2. Objetivos del negocio

| ID | Objetivo | Justificación |
| :--- | :--- | :--- |
| **OB01** | Mostrar al cliente únicamente stock realmente disponible. | Evita la sobreventa, que es el principal riesgo de vender con varias tiendas. |
| **OB02** | Atender pedidos desde la sucursal más conveniente y trasladar mercadería cuando sea necesario. Desde el 2026-11-27 (venta por sucursal) la sucursal conveniente la elige el cliente al comprar y los traslados mueven mercadería entre sucursales sin que una compra los genere. | Aprovecha todo el stock de la red y mejora el servicio en provincias. |
| **OB03** | Dar a cada sucursal control sobre su propio inventario, y a la administración central visibilidad nacional. | Responsabilidad local con supervisión central. |
| **OB04** | Soportar una red inicial de 5 a 10 sucursales, con margen hasta unas 20, sin rediseñar. | MSI opera eficientemente de 1 a 20 fuentes (Adobe). |
| **OB05** | Operar con costo mínimo de infraestructura, sin servicios administrados de pago. | El proyecto debe ser viable con recursos gratuitos o propios. |
| **OB06** | Vender libros digitales en la misma tienda, sin inventario físico y respetando los derechos de autor. | Amplía la oferta y llega a clientes sin depender de la logística de las sucursales; exige licencia de cada titular. |
| **OB07** | Operar de forma segura y confiable. | Las fallas de seguridad destruyen la confianza que el producto necesita (OB01). |
| **OB08** | Ofrecer una experiencia accesible y usable para todas las personas usuarias. | Reduce el abandono y respeta el derecho de acceso. |

## 3. Alcance

| Dentro del alcance | Fuera del alcance |
| :--- | :--- |
| Catálogo, carrito, checkout, pagos, pedidos y asistente de compra (E-commerce). | Código a nivel de clases y contratos OpenAPI completos. |
| Fuentes por sucursal, stock vendible, reservas, selección de fuente, traslados y ajustes (Inventario). | Costeo y licenciamiento comercial detallado. |
| Identidad, roles y control de acceso por sucursal. | Aplicación móvil nativa (Android/iOS): extensión posterior; el alcance inicial es web responsiva. |
| Diseño de la arquitectura y del despliegue en Oracle Cloud. | Analítica avanzada y autoservicio de reportes: fase posterior. |
| Libros digitales (EPUB y PDF): catálogo, compra, biblioteca personal y descarga protegida. | Lector en línea con DRM comercial, audiolibros, suscripciones, préstamo digital y liquidación de regalías a editoriales. |
| Registro de la licencia de cada libro digital (titular, territorio y vigencia) y Libro de Reclamaciones virtual. | Emisión de comprobantes electrónicos ante la SUNAT y contratos reales con los titulares: el proyecto es académico (ver [marco legal](03-marco-legal.md)). |
| Seguridad de la aplicación (autenticación, límites de uso, protección de datos, respaldo y recuperación), accesibilidad y usabilidad medida. | Certificación ISO, auditorías de terceros y pruebas de penetración externas: se toman los estándares como referencia, sin certificar. |

## 4. Actores

| Actor | Rol | Qué necesita realizar |
| :--- | :--- | :--- |
| **Cliente** | Persona que compra libros en línea. | Buscar libros, ver disponibilidad, armar el carrito, pagar, elegir despacho o recojo y seguir su pedido; si compra libros digitales, leerlos y descargarlos desde su biblioteca. |
| **Encargado de sucursal** | Personal de una tienda; solo accede a **su sucursal**. | Consultar y ajustar el stock local, preparar pedidos de recojo y gestionar traslados. |
| **Administrador central** | Personal de administración con visión nacional. | Gestionar el catálogo (incluida la licencia de cada libro digital), usuarios, roles y sucursales; revisar auditoría e indicadores. |
| **Personal de logística** | Responsable de mover productos. | Dar seguimiento a traslados y generar guías de envío a domicilio. |
| **Pasarela de pago** *(externo)* | Mercado Pago (Perú). | Procesar pagos con Yape y tarjetas. |
| **Servicio de envío** *(externo)* | Operador logístico (courier). | Gestionar la entrega y el seguimiento de los despachos a domicilio. |
| **Proveedor de LLM** *(externo)* | Modelo de lenguaje (por ejemplo, la API de Claude). | Generar las respuestas del asistente de compra. |
| **Servicio de notificaciones** *(propio, autoalojado)* | n8n y Evolution API, que envían los avisos por WhatsApp. | Avisar a clientes y sucursales de los cambios de estado. |
| **Almacén de archivos digitales** *(externo)* | Oracle Object Storage. | Guardar los EPUB y PDF fuera de las VMs y entregarlos con enlaces firmados. |
| **Almacén de respaldos** *(externo)* | Cloudflare R2 (provisional, 2026-11-25). | Guardar cifrados los respaldos y el archivo de cambios de las bases fuera de las VMs. |
| **Titular de derechos** *(externo, contractual)* | Autor o editorial. | Autorizar la venta de cada título digital, con territorio y vigencia. No usa el sistema; se relaciona por contrato. |
| **Soporte** | Atiende las ayudas del cliente (límite de descargas, accesos, solicitudes sobre sus datos). | Hoy lo cubre la administración central; se separa si la operación crece. |
| **Actor malicioso** *(modelo, no usa el sistema de forma legítima)* | Persona o programa que abusa del sistema: acapara stock con reservas, adivina contraseñas, intenta descargar sin comprar o manipular al asistente. | Sirve para modelar casos de abuso y amenazas en la documentación de seguridad. |

## 5. Necesidades del negocio

Prioridad: **Alta** (núcleo del problema), **Media**, **Baja** (puede diferirse).

| ID | Actor | Necesidad | Prioridad | Justificación |
| :--- | :--- | :--- | :---: | :--- |
| **NN01** | Cliente | Buscar libros y conocer su disponibilidad real, consolidada y por sucursal. | Alta | Una tienda en línea solo funciona si el stock mostrado es real (OB01). |
| **NN02** | Cliente | Comprar eligiendo despacho a domicilio o recojo en sucursal, y pagar de forma segura con Yape o tarjeta. | Alta | El recojo en tienda ya es un modelo validado por Crisol. |
| **NN03** | Cliente | Seguir el estado de su pedido y recibir avisos, incluso cuando está en tránsito entre sucursales. | Alta | Reduce consultas y da confianza durante el traslado. |
| **NN04** | Cliente | Recibir orientación de un asistente (recomendaciones y dudas frecuentes). | Media | Apoya la decisión de compra sin atención humana permanente. |
| **NN05** | Cliente | Solicitar la devolución de un pedido y su reembolso. | Baja | Necesario en una operación completa, pero no es el núcleo. |
| **NN06** | Encargado de sucursal | Conocer y mantener el stock exacto de su tienda (físico, reservado y vendible) con ajustes auditables. | Alta | El stock exacto es la base de todo el sistema (OB01, OB03). |
| **NN07** | Encargado de sucursal / Logística | Abastecer pedidos desde otra sucursal mediante traslados trazables (desde el 2026-11-27 el traslado repone stock a pedido del personal; la compra del cliente no lo genera). | Alta | Es la respuesta al problema central (OB02). |
| **NN08** | Administrador central | Mantener un catálogo único y consistente para toda la red. | Alta | Evita títulos duplicados o con datos distintos por tienda. |
| **NN09** | Administrador central | Controlar quién accede a qué (usuarios, roles y sucursales) y auditar las operaciones sensibles. | Alta | Cada encargado solo debe ver su sucursal; se manejan datos personales y pagos. |
| **NN10** | Administrador central | Consultar indicadores de venta, inventario y traslados por sucursal y región. | Baja | Aporta valor de gestión (OB03). Se preveía para una fase posterior y se adelantó a la versión 0.1.4 (2026-11-28, DD-179). |
| **NN11** | Personal de logística | Generar guías de envío y seguir los despachos a domicilio. | Media | Completa el ciclo de entrega fuera de la tienda. |
| **NN12** | Organización | Operar la plataforma con costo mínimo y sin depender de servicios administrados de pago. | Alta | Restricción económica del proyecto (OB05); condiciona el despliegue. |
| **NN13** | Cliente | Comprar libros digitales y acceder a ellos de inmediato desde su biblioteca personal, sin esperar despacho. | Media | Amplía la oferta y elimina la espera para quien no necesita el libro impreso (OB06). |
| **NN14** | Administrador central | Publicar un libro digital solo con licencia vigente del titular de derechos y retirarlo de la venta cuando esa licencia termine. | Alta | Vender contenido sin licencia expone a la librería a responsabilidad por derechos de autor. |
| **NN15** | Organización | Cumplir las obligaciones legales de una tienda en línea: Libro de Reclamaciones, datos personales, derechos de autor y política de devoluciones. | Alta | Son obligaciones, no mejoras; ver [marco legal](03-marco-legal.md). |
| **NN16** | Cliente | Usar la tienda con comodidad desde un celular con conexión variable y sin barreras de accesibilidad. | Alta | La demanda fuera de Lima llega desde el celular; la accesibilidad es parte de servir a todos (OB08). |
| **NN17** | Cliente | Descubrir lecturas con orientación y sorpresa: el asistente, «Sorpréndeme» y El índice infinito. | Baja | Aporta identidad de marca y respalda NN04. |
| **NN18** | Organización | Proteger su información y su operación frente a abusos, fallos y pérdida de datos. | Alta | Se manejan datos personales, pagos y contenido con licencia (OB07). |

## 6. Diagrama de contexto

```mermaid
flowchart LR
CLI["Cliente"]
ENC["Encargado de sucursal"]
ADM["Administrador central"]
LOG["Personal de logística"]

subgraph BH["BABELHUB"]
ECO["Sistema de E-commerce"]
INV["Sistema de Inventario Multi-Sucursal"]
end

PAG["Pasarela de pago"]
ENV["Servicio de envío"]
LLM["Proveedor de LLM"]
NOT["Notificaciones<br/>n8n + Evolution API (WhatsApp)"]
ALM["Almacén de archivos digitales"]

CLI --> ECO
ADM --> ECO
ADM --> INV
ENC --> INV
LOG --> INV
ECO <-->|"REST"| INV
ECO --> PAG
ECO --> ENV
ECO --> LLM
ECO --> NOT
INV --> NOT
ECO --> ALM
CLI -.->|"descarga con enlace firmado"| ALM

style BH fill:#222,stroke:#fff,stroke-width:2px,color:#fff
style CLI fill:#222,stroke:#fff,color:#fff
style ENC fill:#222,stroke:#fff,color:#fff
style ADM fill:#222,stroke:#fff,color:#fff
style LOG fill:#222,stroke:#fff,color:#fff
style ECO fill:#222,stroke:#fff,color:#fff
style INV fill:#222,stroke:#fff,color:#fff
style PAG fill:#222,stroke:#fff,color:#fff
style ENV fill:#222,stroke:#fff,color:#fff
style LLM fill:#222,stroke:#fff,color:#fff
style NOT fill:#222,stroke:#fff,color:#fff
style ALM fill:#222,stroke:#fff,color:#fff
```

## 7. Referencias

- Librerías Crisol: *Recojo en Tienda* y *Tiendas Crisol a nivel nacional* (crisol.com.pe).
- Adobe Developer: documentación del módulo *Multi-Source Inventory*.
- Gestión (2025): *Así crece Buscalibre Perú en provincias*.
- PwC (2025): *Global Entertainment & Media Outlook 2025-2029*, sección Libros, Perú.
