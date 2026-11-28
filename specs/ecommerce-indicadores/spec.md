---
id: ecommerce-indicadores
titulo: Indicadores de venta, inventario, traslados y reembolsos
estado: InProgress
aprobado_por: Claude (delegado por Diego Amiquero)
aprobado_en: 2026-11-28
plan_aprobado_por: Claude (delegado por Diego Amiquero)
plan_aprobado_en: 2026-11-28
servicio: Transversal
prefijo: KPI
origen: [RF20, RF21, RNF04, RNF05, RNF08, RNF13, RNF15, RNF17, RNF23, RNF25, RC01, NN10]
calidad: [AC03, AC04, AC06]
depende: [web-base, web-paneles-de-gestion, ecommerce-pedidos, ecommerce-pagos, ecommerce-devoluciones, ecommerce-catalogo, inventario-fuentes, inventario-seleccion-fuente, inventario-traslados, identidad-seguridad, transversal-auditoria, transversal-seguridad]
---

# Spec — Indicadores de venta, inventario, traslados y reembolsos

> **Qué y por qué, nunca cómo.** Esta spec describe comportamiento observable. Resume datos que ya registran las ventas, el inventario y los pagos; no cambia sus reglas ni registra compras o costos.

## 1. Propósito

Que la administración central vea cómo va la red y cada encargado cómo va su sucursal, y puedan llevarse las cifras (RF21, NN10).

## 2. Alcance

| Dentro | Fuera |
| :--- | :--- |
| Los seis grupos de cifras de la sección 5: ventas, pedidos por estado, títulos más vendidos, stock, traslados y reembolsos. | Compras, costos, utilidad o cualquier egreso distinto de los reembolsos. |
| Toda la red y cada sucursal para la administración central; solo la propia para el encargado. | Indicadores para logística o clientes; desglose por región, comparación con periodos anteriores, rangos de fechas libres, metas y avisos. |
| Periodos de 7, 30 y 90 días y descarga en CSV. | Descargas programadas o enviadas por correo y otros formatos. |

## 3. Requisitos (EARS)

| ID | Patrón | Requisito | Origen |
| :--- | :--- | :--- | :--- |
| KPI-01 | Ubicuo | El sistema deberá ofrecer en el menú los indicadores a la administración central, para toda la red con desglose por sucursal y la elección de una sola, y a cada encargado únicamente para su sucursal. | RF21, RNF05 |
| KPI-02 | No deseado | Si un encargado pide los indicadores o una descarga de otra sucursal o de la red, o los pide cualquier otra persona, entonces el sistema deberá rechazarlo en la lógica de cada servicio que aporta cifras, sin entregarlas, y registrarlo como acceso denegado. | RNF05, AC04 |
| KPI-03 | Ubicuo | El sistema deberá ofrecer los periodos de 7, 30 y 90 días, como días de calendario de Lima que terminan hoy, con 30 por omisión, y mostrar las fechas que abarca y la hora en que se calcularon las cifras. | RF21 |
| KPI-04 | Evento | Cuando se consultan las ventas, el sistema deberá mostrar el importe de las líneas de los pedidos cuyo pago se aprobó en el periodo, sin las líneas anuladas y sin el costo de envío, y las unidades de esas líneas nombradas como vendidas sin descontar devoluciones. | RF21 |
| KPI-20 | Evento | Cuando la administración central consulta las ventas de la red, el sistema deberá mostrar aparte el costo de envío de esos pedidos y las ventas y unidades por formato impreso y digital. | RF21 |
| KPI-05 | Ubicuo | El sistema deberá atribuir cada línea impresa a la sucursal que la atiende, a recojo o a domicilio, las digitales solo a la red y las impresas sin sucursal registrada a un grupo «sin sucursal» de la red, de modo que el total sea la suma de sucursales, digitales y sin sucursal, sin contar nada dos veces. | RF21 |
| KPI-07 | Evento | Cuando se consultan los pedidos por estado, el sistema deberá contar los creados en el periodo según su estado actual y, para una sucursal, los que tienen líneas impresas suyas según el estado que resulta solo de esas líneas, como lo deriva PED-20. | RF21, RNF05 |
| KPI-08 | Evento | Cuando se consultan los títulos más vendidos, el sistema deberá mostrar hasta 20 obras del periodo, sumando sus formatos en la red y solo sus impresos en una sucursal, ordenadas por unidades, luego por importe y luego por título, con el título copiado en su venta más reciente, sus unidades y su importe. | RF21 |
| KPI-09 | Evento | Cuando se consulta el stock, el sistema deberá mostrar el físico, el reservado y el vendible actuales de cada sucursal consultada y su total, indicando que no dependen del periodo. | RF21 |
| KPI-10 | Evento | Cuando se consultan los traslados, el sistema deberá mostrar cuántos solicitados en el periodo están hoy en cada estado y, por sucursal, cuántos la tienen como origen y como destino. | RF21 |
| KPI-11 | Evento | Cuando se consultan los reembolsos, el sistema deberá mostrar cuántos se completaron en el periodo y su importe, contando en la red todos, también los de pagos sin pedido, y para una sucursal los que incluyen líneas impresas suyas, solo por el importe de esas líneas, sin envío. | RF21 |
| KPI-24 | Ubicuo | El sistema deberá repartir en la red el importe reembolsado en las filas por sucursal, digitales, sin sucursal, envío y sin pedido, cuya suma es el total, mostrando el total de reembolsos contados una vez y avisando que los conteos por fila pueden repetir un reembolso. | RF21 |
| KPI-12 | No deseado | Si el origen de un grupo de cifras no responde, entonces el sistema deberá mostrar ese grupo como no disponible, sin ceros ni cifras parciales, y mostrar los demás. | RNF13, AC03 |
| KPI-21 | No deseado | Si la lista de sucursales no puede obtenerse, entonces el sistema deberá mostrar las ventas, pedidos y reembolsos con el código de las sucursales que tengan cifras, avisando que faltan las que no las tienen y los nombres, y ofrecer elegir solo entre las que tengan cifras. | RNF13, AC03 |
| KPI-13 | Estado | Mientras no hay datos en el periodo, el sistema deberá mostrar ceros, también en cada sucursal sin movimiento, y decir que no hubo movimiento, distinto de no disponible. | RNF13, RNF04 |
| KPI-14 | Evento | Cuando una persona autorizada descarga un grupo, el sistema deberá entregarle un archivo CSV con las columnas de la sección 5, calculado al descargar con las mismas reglas, alcance y periodo que la pantalla, con encabezados en español y con el periodo, la sucursal o la red y la hora de cálculo. | RF21 |
| KPI-15 | Ubicuo | El sistema deberá neutralizar en los archivos todo texto que una hoja de cálculo pueda interpretar como fórmula o que abra otra celda, también en el nombre del archivo, sin alterar las cifras. | AC04, RNF15 |
| KPI-16 | Evento | Cuando se entrega una descarga, el sistema deberá registrarla en la auditoría con quién, el grupo, la sucursal o la red y el periodo, y no entregar el archivo si no puede registrarla. | RNF08, RF20 |
| KPI-17 | Ubicuo | El sistema deberá no incluir en las pantallas ni en los archivos ningún dato personal, no registrar más dato personal que el actor y el origen que exige la auditoría y la seguridad, y prohibir que las respuestas se guarden en caché. | RNF23 |
| KPI-18 | No deseado | Si un grupo no puede descargarse porque no está disponible, entonces el sistema deberá decirlo sin entregar un archivo. | RNF13 |
| KPI-22 | No deseado | Si el periodo, la sucursal o el grupo pedidos no son válidos, entonces el sistema deberá rechazarlo como dato inválido sin calcular cifras. | AC04 |
| KPI-23 | Ubicuo | El sistema deberá aplicar a las pantallas y descargas de indicadores los límites generales de solicitudes y un plazo máximo de cálculo por grupo de 10 segundos, el de SEG-14, tras el cual el grupo se muestra como no disponible sin afectar la venta. | RNF17, AC03 |
| KPI-19 | Ubicuo | El sistema deberá presentar cada grupo con sus cifras en texto o tabla, sin depender de gráficos ni de color, utilizable sin que el navegador ejecute guiones, con teclado y a 375 píxeles según WCAG 2.2 nivel AA. | RNF25, RC01 |

## 4. Criterios de aceptación

| ID | Cubre | Escenario |
| :--- | :--- | :--- |
| AC-KPI-01 | KPI-01 | **Dado** ventas en dos sucursales y digitales, **cuando** la administración abre los indicadores desde el menú y elige una sucursal, y un encargado abre los suyos, **entonces** ella ve la red con desglose y luego solo la elegida, y el encargado solo la suya. |
| AC-KPI-02 | KPI-02 | **Dado** un encargado de Ayacucho, uno sin sucursal, logística, un cliente y un visitante, **cuando** el primero pide pantalla y descarga de Cusco y de la red y los demás cualquiera, también directamente a cada servicio, **entonces** ninguno recibe cifras y cada intento queda como acceso denegado. |
| AC-KPI-03 | KPI-03 | **Dado** pedidos de hoy, de hace 6, 7, 29, 30, 89 y 90 días en hora de Lima, uno cerca de la medianoche, **cuando** se consulta cada periodo, **entonces** 7 incluye hoy y hace 6, 30 hasta hace 29 y 90 hasta hace 89, se ven las fechas y la hora de cálculo y sin elegir se usan 30. |
| AC-KPI-04 | KPI-04 | **Dado** en el periodo un pedido de 100 más 10 de envío con una devolución posterior, otro con una línea de 40 anulada y otra de 60, y una compra sin pago aprobado, **cuando** se consultan las ventas, **entonces** son 160 con las unidades de esas líneas, nombradas sin descontar devoluciones. |
| AC-KPI-20 | KPI-20 | **Dado** 3 unidades impresas, 2 digitales y 10 de envío, **cuando** la administración consulta la red, **entonces** ve el envío aparte e importe y unidades por formato; el encargado no ve digitales ni el envío. |
| AC-KPI-05 | KPI-05 | **Dado** un pedido con líneas de dos sucursales y una digital, uno a domicilio, uno de recojo anterior a la venta por sucursal y uno antiguo sin sucursal en una línea, **cuando** se consulta la red y cada sucursal, **entonces** cada línea cuenta una vez, el recojo antiguo cuenta en su sucursal (PED-43) y el total es la suma de sucursales, digitales y sin sucursal. |
| AC-KPI-07 | KPI-07 | **Dado** un pedido con una línea de Ayacucho entregada y otra de Cusco confirmada, y uno a domicilio de Ayacucho, **cuando** se consultan, **entonces** Ayacucho cuenta el primero como entregado y también el de domicilio, Cusco como confirmado, y la red cuenta cada pedido una vez con su estado. |
| AC-KPI-08 | KPI-08 | **Dado** 25 obras vendidas con empates, una en impreso y digital y con el título editado entre dos ventas, **cuando** se consultan, **entonces** hay 20 en el orden de KPI-08, esa obra en una sola fila con el título de la venta más reciente y, en una sucursal, solo sus impresos. |
| AC-KPI-09 | KPI-09 | **Dado** stock en dos sucursales, **cuando** se consulta con cada periodo, **entonces** las cifras son las actuales, iguales en los tres, con su total. |
| AC-KPI-10 | KPI-10 | **Dado** traslados solicitados dentro y fuera del periodo en varios estados, **cuando** se consultan, **entonces** cuentan solo los del periodo, por estado y por origen y destino, y el encargado solo ve los suyos. |
| AC-KPI-11 | KPI-11 | **Dado** un reembolso completado de líneas de dos sucursales con envío, uno de una compensación sin pedido, uno pendiente y uno completado antes del periodo, **cuando** se consultan, **entonces** la red cuenta dos con su importe, y cada sucursal uno solo por sus líneas. |
| AC-KPI-24 | KPI-24 | **Dado** un reembolso con líneas de dos sucursales, una digital, una sin sucursal y envío, y una compensación sin pedido, **cuando** la administración consulta la red, **entonces** cada importe está en su fila, las filas suman el total, el total cuenta dos reembolsos y se avisa que las filas pueden repetirlos. |
| AC-KPI-12 | KPI-12 | **Dado** el origen del stock caído, **cuando** se abren los indicadores, **entonces** stock y traslados dicen no disponible sin cifras y ventas, pedidos y reembolsos se ven. |
| AC-KPI-21 | KPI-21 | **Dado** la lista de sucursales no disponible, **cuando** se abren las ventas y se descargan, **entonces** aparecen por código las que tienen cifras con el aviso, y el total de la red es correcto. |
| AC-KPI-13 | KPI-13 | **Dado** un periodo sin movimiento y una sucursal recién registrada, **cuando** se consulta, **entonces** hay ceros, incluida la nueva, y el aviso de sin movimiento. |
| AC-KPI-14 | KPI-14 | **Dado** cada grupo de la sección 5, **cuando** se descarga como administración y como encargado, **entonces** el CSV abre con tildes correctas, tiene las columnas de su fila, periodo, sucursal o red y hora, coincide con la pantalla si no hubo cambios y no trae datos fuera del alcance. |
| AC-KPI-15 | KPI-15 | **Dado** títulos y sucursales que empiezan con `=`, `+`, `-`, `@`, tabulador, retorno de carro, espacios o sus formas de ancho completo, y otros con comas, comillas y saltos de línea, **cuando** se descargan, **entonces** una hoja de cálculo los muestra como texto en su celda, las cifras siguen siendo números y el nombre del archivo no usa texto sin sanear. |
| AC-KPI-16 | KPI-16 | **Dado** una descarga, **cuando** se entrega, **entonces** queda un registro con los datos de KPI-16; y con la auditoría caída no se entrega nada. |
| AC-KPI-17 | KPI-17 | **Dado** pedidos con datos de clientes sembrados, **cuando** se revisan pantallas, archivos, registros y cabeceras, **entonces** no aparece ningún dato de clientes, solo la auditoría y la seguridad guardan actor y origen, y las respuestas prohíben la caché. |
| AC-KPI-18 | KPI-18 | **Dado** el origen del stock caído, **cuando** se pide la descarga de stock, **entonces** se explica y no se entrega archivo ni se registra una descarga. |
| AC-KPI-22 | KPI-22 | **Dado** un periodo de 15 días, una sucursal inexistente pedida por la administración y un grupo desconocido, **cuando** se piden, **entonces** cada uno se rechaza como dato inválido. |
| AC-KPI-23 | KPI-23 | **Dado** un cálculo que tarda más de 10 segundos y un usuario que supera el límite, **cuando** consultan, **entonces** el grupo dice no disponible, el exceso muestra su espera y una compra simultánea se completa. |
| AC-KPI-19 | KPI-19 | **Dado** la pantalla sin guiones, con teclado, a 375 píxeles y en ambos temas, **cuando** se recorre y descarga, **entonces** todas las cifras se leen y no hay incumplimientos críticos ni serios ni desplazamiento horizontal de la página. |

## 5. Reglas e invariantes

| Grupo | Origen | Red (administración) | Sucursal | Columnas del archivo |
| :--- | :--- | :--- | :--- | :--- |
| Ventas | Pedidos | por sucursal, digitales, sin sucursal, envío y por formato | sus impresos | sucursal o fila, formato, unidades, importe |
| Pedidos por estado | Pedidos | todos | con líneas impresas suyas | estado, pedidos |
| Títulos más vendidos | Pedidos y Catálogo | todos los formatos | impresos suyos | puesto, título, unidades, importe |
| Stock | Inventario | por sucursal y total | la suya | sucursal, físico, reservado, vendible |
| Traslados | Inventario | por estado y por sucursal | los de su origen o destino | sucursal, estado, como origen, como destino |
| Reembolsos | Pagos y Pedidos | por sucursal, digitales, sin sucursal, envío, sin pedido y total (KPI-24) | por sus líneas | sucursal o fila, reembolsos, importe |

- Las ventas son brutas: una devolución posterior no las reduce; lo devuelto en dinero se ve en reembolsos. Los reembolsos incluyen los de líneas anuladas, así que ventas menos reembolsos no es una utilidad ni se presenta como tal.
- Las unidades de estos indicadores son distintas de las «vendidas en 30 días» del inventario (FUE-21), que descuentan lo devuelto.
- El importe es el cobrado por la línea (precio por cantidad), en soles, con dos decimales.
- Los estados de pedido y de traslado son los de sus specs.
- Solo se agregan cifras: ninguna fila identifica un pedido ni una persona.

## 6. Casos límite y errores

- Un título dado de baja sigue contando.
- Un encargado que cambia de sucursal ve solo la actual (WEB-32).
- Un límite de uso se muestra con su espera (WEB-24).

## 7. Preguntas abiertas

- [x] ¿Quién ve qué y con qué periodos? Resuelto el 2026-11-28 por la persona responsable (DD-179): administración central toda la red, encargado solo su sucursal; 7, 30 y 90 días; descarga en CSV; sin compras ni costos; sin más egresos que los reembolsos.
- [x] ¿Qué son las ventas? Resuelto el 2026-11-28 por la persona responsable (DD-186): el importe de las líneas de pedidos pagados en el periodo, sin líneas anuladas ni envío; envío y reembolsos aparte; el encargado solo los impresos de su sucursal.
