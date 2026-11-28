# Decisiones de implementación — web-paneles-de-gestion

Decisiones menores tomadas al implementar que el plan no fija. No cambian el comportamiento de la spec.

| Tarea | Decisión | Motivo |
| :--- | :--- | :--- |
| T01 | `vendidas30` y `numero` se omiten del JSON cuando faltan (como D21 de los contratos); `totalDePedidos` es un campo nulo más del problema de conteo. El tipo de parámetro `bool` se agrega al documento OpenAPI del Inventario. El orden admite un solo valor, `antiguos` (`OrdenesDeTraslados`). | Un campo ausente nunca significa cero (PNL-23). |
| T09 | Los respaldos que fallan cerrado se registran con `ComposicionDeLosPanelesDeGestion.AgregarContratosPendientesDeLosPaneles(esProduccion)`, después de las composiciones reales (usa `TryAdd`); en producción no registra ninguno y falla el arranque si falta una implementación. Esta tarea no los compone en la Api (es del carril de pantallas). | Las pantallas se construyen en paralelo y nunca se publica un respaldo. |
| T09 | Los estados de stock y de traslado y los motivos de ajuste son enumeraciones del puerto de gestión (`Plataforma`) y los contratos de `Web` las reutilizan. Un rechazo del Inventario con respuesta propia (también su 503 `INV-SERVICIO-NO-DISPONIBLE`) es `Rechazada`; sin respuesta, `NoDisponible`, que en una escritura es «sin confirmar». | PNL-24 y AC-PNL-18 distinguen «no se aplicó» de «no se sabe». |
| T02 | La calculadora es `UnidadesVendidas` (Dominio de `Fuentes`) y la lectura de la ventana, `VentasDeLaVentana` (Aplicación), que comparten la cifra de la sucursal y la de cada edición. | D03. |
| T04 | Las unidades por edición se calculan después de paginar y solo si la página tiene elementos; se leen las ventas de toda la red, como la cifra de la sucursal. | SEL-46. |
| T06 | Un encargado sin sucursal asignada recibe acceso denegado en la lista de traslados (antes, sin `codigoDeFuente`, el único filtro que quedaba era la política de filas). Un código inexistente da una página vacía, después de comprobar el alcance. | Caso límite de la spec §6 y plan §4. |
| T07 | Sin migración de índices: con 50 000 traslados y 50 000 ajustes, `EXPLAIN ANALYZE` usa `ix_traslados_origen`, `ix_traslados_destino` e `ix_ajustes_historial` y responde en unos 2 ms (listado por origen o destino y estado; historial y su conteo por fuente y motivo). Las sentencias son SQL de Npgsql, no de EF (el texto de la tarea dice «consultas EF»). | Plan §3. |
