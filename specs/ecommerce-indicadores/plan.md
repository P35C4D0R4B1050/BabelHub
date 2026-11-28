---
spec: ecommerce-indicadores
estado: Draft
---

# Plan — Indicadores de venta, inventario, traslados y reembolsos

> Parte de la spec Approved. No agrega comportamiento. Decisiones en [`decisions.md`](decisions.md). Antes de programar, lee también `progress/ajustes-al-implementar.md`.

## 1. Resumen técnico

Cada módulo dueño de datos entrega las filas de su periodo y comprueba quién las pide; las reglas de agregación son funciones puras de Dominio; el módulo `Web` compone los seis grupos y genera el CSV. El Inventario gana una sola operación de lectura (resumen de traslados). Sin tablas ni columnas nuevas, sin copias de cifras y sin librerías de gráficos.

## 2. Capas afectadas

| Capa | Piezas nuevas o modificadas |
| :--- | :--- |
| **Dominio** | `Pedidos`: `CifrasDeVentas` (atribución con `Pedido.SucursalQueAtiende`, estado por sucursal con `DerivacionDelEstadoDelPedido.Derivar` sobre solo sus líneas, sumas por sucursal y formato) sin duplicar PED-20. `Web`: `PeriodoDeIndicadores`, `RankingDeTitulos` (agrupa por obra, elige el título de la venta más reciente, ordena y toma 20), `RepartoDeReembolsos` (filas de KPI-24) y `ArchivoDeCifras`. Inventario `Traslados`: agrupación por estado, origen y destino. |
| **Aplicación** | `Pagos`: contratos `ICifrasDeCobros` (identificadores e instante de los cobros aprobados en el periodo) e `ICifrasDeReembolsos`. `Pedidos`: contrato `ICifrasDeVentas`. `Plataforma`: método de resumen de traslados en `IClienteDeGestionDelInventario`. `Web`: `IIndicadores` (composición, alcance, plazo y descarga con auditoría). `Auditoria`: acción `indicadores.descarga` en el catálogo. Inventario `Traslados`: caso de uso del resumen. |
| **Infraestructura** | Consultas de solo lectura de `Pagos`, `Pedidos` y `traslados`, cada una en su esquema; el adaptador `HttpClienteDeGestionDelInventario` implementa el resumen. |
| **Api** | Inventario: la operación nueva. E-commerce: sin endpoints de integración. |
| **Web** | Pantalla y descarga (§7), opción de menú. |
| **Shared** | `ResumenDeTrasladosDto` y el alta de `inventario.traslados.resumen`. |

## 3. Modelo de datos

Sin tablas ni columnas nuevas. Los cobros aprobados necesitan un índice nuevo por instante de aprobación (el vigente `intenciones_aprobadas` solo cubre las que siguen en estado aprobada, y las completadas con pedido quedan fuera), en la migración de Pagos (T07). Revisar además con `EXPLAIN` `pedidos.pedidos (creado_en)`, `pagos.reembolsos (resuelto_en)` y `traslados (solicitado_en)`; los índices que falten van en la migración del módulo dueño (T04, T07 a T09).

## 4. Contratos

**Inventario** (aditivo, documentado en `docs/03-diseno-de-software/08-contratos-entre-servicios-v1.md` §7 y §13):

| Operación | Método y ruta | Entrada | Salida | Errores |
| :--- | :--- | :--- | :--- | :--- |
| `inventario.traslados.resumen` (`operacion-de-usuario`, con token) | `GET /traslados/resumen` | `desde` (incluido), `hasta` (excluido), `desde` < `hasta`, a lo sumo 91 días; `codigoDeFuente` | por fuente y estado: como origen y como destino | `INV-NO-AUTENTICADO`, `INV-PROHIBIDO`, `INV-VALIDACION-INVALIDA`, `INV-LIMITE-EXCEDIDO`, `INV-SERVICIO-NO-DISPONIBLE` |

Roles: la administración central, con o sin `codigoDeFuente`; el encargado solo con el de su fuente y recibe solo sus filas; los demás, `INV-PROHIBIDO` con evento. El total por estado es la suma de «como origen» (cada traslado tiene un solo origen). El stock usa `inventario.fuentes.consultar` (la administración, por fuente; el encargado la suya, ampliación de `web-paneles-de-gestion`); `Web` descarta `contactoDeNotificacion`. Los nombres salen de `inventario.sucursales.listar`.

**E-commerce** (raíz de cada módulo; cada caso de uso comprueba el rol en su Aplicación y registra el acceso denegado):

| Contrato | Operación | Alcance y salida |
| :--- | :--- | :--- |
| `ICifrasDeCobros` (Pagos) | `Aprobados(desde, hasta)` | Administración o encargado. Solo identificador del pedido e instante de aprobación (`IntencionDePago.AprobadoEn`); sin importes ni datos de pago. Para el encargado solo alimentan `ICifrasDeVentas.Ventas` con su sucursal: ningún identificador ni instante llega a la presentación. |
| `ICifrasDeReembolsos` (Pagos) | `Completados(desde, hasta)` | Administración o encargado. Pedido, si es una compensación, importe, envío e importes por identificador de línea. Pagos no conoce sucursales: comprueba el rol; quien limita por sucursal es Pedidos al clasificar las líneas, y para el encargado `Web` descarta en su Aplicación todo lo que Pedidos no le reconozca. Nada de esto llega a la presentación sin ese filtro. |
| `ICifrasDeVentas` (Pedidos) | `Ventas(cobros, sucursal)`, `PedidosPorEstado(desde, hasta, sucursal)`, `ClasificarLineas(ids, sucursal)` | El encargado solo con su sucursal (otra: rechazo y evento). `Ventas` entrega sumas por sucursal y formato, envío (solo sin sucursal pedida) y, **por cada edición vendida**, unidades, importe, título copiado e instante de su venta más reciente. `ClasificarLineas` (lotes de 500) dice por línea si existe, su sucursal y si es digital; con sucursal pedida omite las ajenas sin evento. |

`ICifrasDeCobros` e `ICifrasDeReembolsos` entregan datos de toda la red también ante un encargado; su único consumidor es `IIndicadores` (prueba de arquitectura, T03). Los títulos se agrupan por obra con `IConsultaDeCatalogo.ObtenerEdiciones` en lotes de 50 identificadores distintos. «Sin pedido» es el reembolso de compensación: devuelve un pago que no originó un pedido (también un cobro sobrante de una compra que sí lo tiene), no lleva líneas y su importe entero va a esa fila, sin consultar si el pedido existe. Los demás reembolsos se reparten por sus líneas y su envío, y las filas suman el total.

## 5. Concurrencia, transacciones e idempotencia

Solo lecturas, sin transacción común. Cada grupo tiene un plazo de 10 segundos (KPI-23, D03) que cancela sus consultas y falla por separado (KPI-12). Cada grupo se calcula en su propio alcance de dependencias y los seis en paralelo, de modo que la página tarda como máximo el plazo de un grupo y uno lento no arrastra a los demás; dentro de un grupo, las llamadas a módulos van en serie y las del Inventario en paralelo (máximo 8). La descarga vuelve a calcular su grupo, **registra la auditoría antes de escribir la respuesta** y no entrega nada si no puede (KPI-16).

## 6. Seguridad y alcance

- `IIndicadores` comprueba rol y sucursal antes de llamar a nadie y registra un único acceso denegado (KPI-02). Cada contrato y el Inventario lo repiten ante una llamada directa, con prueba propia de un solo evento (logística, cliente, encargado sin sucursal y de otra). Una sucursal distinta de la propia se rechaza, nunca se sustituye en silencio.
- Rutas: la del encargado no admite `sucursal`; ambas rechazan parámetros desconocidos o repetidos. Se declaran con `[ParametroDeSucursal]` y en la política de acceso de la web (`web-base`).
- La descarga es un `GET`; se rechaza si el navegador declara que viene de otro sitio (`Sec-Fetch-Site: cross-site`).
- Archivo CSV: separador coma, UTF-8 con marca de orden de bytes; primeras filas con periodo, sucursal o red y hora de cálculo; texto siempre entrecomillado y comillas duplicadas; se antepone un apóstrofo al inicio de cada tramo peligroso, es decir, al comienzo del texto y justo después de cada `;` cuando, quitado todo espacio o carácter invisible inicial, ese tramo empieza por `=`, `+`, `-`, `@`, tabulador, retorno, salto de línea o su forma de ancho completo (se prueba la salida exacta de `a;=1+1`); cifras sin comillas y con punto decimal. Nombre del archivo solo con el grupo, el código de sucursal validado y las fechas.
- `Content-Disposition: attachment`, tipo CSV, `X-Content-Type-Options: nosniff` y `Cache-Control: no-store` en pantalla y descarga.
- Auditoría: actor, grupo, sucursal o red y periodo; sin cifras ni datos personales.
- Límites generales (SEG-05) en ambos servicios, mostrados con su espera. Amenaza AM52.

## 7. Pantallas

`GET /administracion/indicadores?periodo=&sucursal=` y `/administracion/indicadores/descarga?grupo=&periodo=&sucursal=`; `GET /sucursal/{codigo}/indicadores?periodo=` y `/sucursal/{codigo}/indicadores/descarga?grupo=&periodo=`. Referencia: `prototype/ui-v3/` (si no trae la pantalla, `prototype/ui-v2/admin/index.html`) y `docs/06-experiencia-de-usuario/`. Cada grupo es una sección con su tabla y su enlace de descarga; las barras, si el prototipo las tiene, son adorno de la tabla sin guiones.

## 8. Estrategia de pruebas

| Criterio | Tipo de prueba | Dónde |
| :--- | :--- | :--- |
| AC-KPI-03, AC-KPI-08, AC-KPI-15, AC-KPI-24 | Unitaria de Dominio `Web` | `tests/unit/BabelHub.Ecommerce.UnitTests/Web` |
| AC-KPI-04, AC-KPI-05, AC-KPI-07, AC-KPI-11, AC-KPI-20 | Unitaria de Dominio y Aplicación de Pedidos y Pagos e integración con PostgreSQL; incluye un cobro antes y un pedido creado después de la medianoche de Lima | `tests/unit`, `tests/integration` |
| AC-KPI-09, AC-KPI-10 | Inventario (resumen y alcance), adaptador y composición en `Web` | `tests/unit`, `tests/integration` |
| AC-KPI-02 | Petición directa a cada contrato, al Inventario y a la Api web | `tests/unit`, `tests/integration` |
| AC-KPI-12, AC-KPI-13, AC-KPI-16 a AC-KPI-18, AC-KPI-21 a AC-KPI-23 | Composición con dobles e integración de la Api web | `tests/unit`, `tests/integration` |
| AC-KPI-01, AC-KPI-14, AC-KPI-19 | E2E Playwright | `tests/e2e/administracion` |

Con la lista de sucursales caída, una sucursal sin cifras pedida por dirección se trata como no disponible (hallazgo del 2026-11-28).

## 9. Riesgos

| Riesgo | Mitigación |
| :--- | :--- |
| R01. Comparte contratos, composición `Web`, cliente de gestión y menú con `web-paneles-de-gestion`. | Cada carril empieza cuando el carril homónimo de los paneles esté fundido. |
| R02. Agregados de 90 días junto a la venta. | Índices, plazo y comprobación de planes. |
| R03. Stock con una consulta por fuente consume el límite por usuario. | Presupuesto de los paneles; el exceso se muestra con su espera. |

## 10. Verificación contra AGENTS.md

- [x] Dominio sin dependencias externas; las reglas de agregación en Dominio.
- [x] Puertos en Aplicación; adaptadores solo en Infraestructura.
- [x] Sin referencias entre servicios; módulos solo por contrato público; ningún módulo lee el esquema de otro. Dependencias nuevas de `Web` (Pagos) en `docs/03-diseno-de-software/04-modulos-y-contratos.md` §1.1.
- [x] Alcance por sucursal comprobado en la Aplicación de cada servicio.
- [x] Sin secretos ni archivos digitales en repositorio o base de datos.
