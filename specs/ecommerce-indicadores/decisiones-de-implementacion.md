# Decisiones de implementación — ecommerce-indicadores

Decisiones menores tomadas al implementar que el plan no fija. No cambian el comportamiento de la spec.

| Tarea | Decisión | Motivo |
| :--- | :--- | :--- |
| T01 | El resumen trae solo las filas con algún traslado, por sucursal y estado; los ceros los pone quien compone la pantalla. | KPI-13 es de la composición. |
| T02 | `Resumir` es una operación nueva de la matriz de permisos (administración central y encargado). El encargado se comprueba contra su sucursal antes de validar el periodo; un código que no existe da un resumen vacío a la administración. | KPI-02; los errores del contrato no incluyen «no encontrado». |
| T02 | Índice nuevo `ix_traslados_solicitado` sobre `traslados (solicitado_en)`. | Plan §3 y R02: los periodos de 7 y 30 días no recorren toda la tabla. |
| T02 | Un token de encargado sin sucursal no llega al caso de uso: la cadena de credenciales responde 401; el rechazo del caso de uso queda probado con unitarias. | Comportamiento vigente de la verificación del token. |
| T03 | El periodo, la sucursal y el grupo llegan a `IIndicadores` como texto de la dirección: la validez se decide en un solo lugar. El método del resumen del puerto de gestión tiene una implementación por omisión que falla cerrado hasta T10. | KPI-22. |
| T03 | Los respaldos se registran con `ComposicionDeLosIndicadores.AgregarContratosPendientesDeLosIndicadores(esProduccion)`, después de las composiciones reales; el puerto para calcular cada grupo en su propio alcance llega con su adaptador en T11. | Plan §5; hallazgo del 2026-11-28. |
| T04 | El envío de las ventas es el de los pedidos pagados en el periodo con alguna línea sin anular (uno anulado entero no es una venta). Un pedido con dos cobros en el periodo cuenta una vez, con el primero. | KPI-04, KPI-20; lectura de «esos pedidos». Conviene confirmarlo con la persona responsable. |
| T07 | Los cobros se leen de la intención (una fila por compra, con su primer instante de aprobación): un cobro sobrante no añade ventas. Un encargado sin sucursal también se rechaza en Pagos. Índices nuevos `intenciones_por_aprobacion` y `reembolsos_completados`. | Plan §3 y §6. |
| T08 | Las cifras no consumen el límite de consultas de Pedidos (la composición clasifica por lotes y la pantalla ya tiene los límites generales). Se leen los pedidos por su identificador, hasta 50 000 cobros y sin contacto; no hizo falta índice nuevo. | KPI-23, KPI-17. |
| T09 | Índice nuevo `pedidos_por_creacion`. El estado por sucursal se deriva en memoria con las reglas del Dominio. | Plan §3, D06. |
| T11 | Un cálculo por grupo en su propio ámbito (`IAlcanceDeCalculo`, en otro hilo); el actor, el origen y la credencial viajan con el flujo de la petición. El plazo también corta la espera de lo que no atiende la cancelación. | Plan §5, D03; hallazgo del 2026-11-28. |
| T11 | Un límite de un módulo del E-commerce deja su grupo «no disponible» (no informa la espera); un límite del Inventario, «limitado» con ella. | WEB-24. |
| T11 | Sin la lista de sucursales, si la administración pide una sin ninguna cifra en ventas, pedidos ni reembolsos, todos los grupos que dependen del periodo quedan «no disponibles»; el stock depende de lo que responda el Inventario. El stock de la red exige la lista. | Plan §8, KPI-12, KPI-21. |
| T11 | La composición real se registra con `AgregarIndicadoresDeLaWeb`, que el anfitrión (carril P) llama antes de `AgregarContratosPendientesDeLosIndicadores`. | R01. |
| T12 | La acción de auditoría se llama `IndicadoresDescargados` (la convención del catálogo), con `grupo`, `alcance` (código o `red`), `dias`, `desde` y `hasta`; vive en el catálogo compartido, así que también la declara el Inventario. Sin auditoría, la descarga responde «servicio no disponible». | KPI-16, plan §2. |
| T12 | Un límite del Inventario llega como error de límite con la espera en el campo `esperaEnSegundos`. El archivo de ventas agrega filas de total, por formato y de envío; el de reembolsos avisa en su fila de total que las filas pueden repetirlos. | KPI-23, KPI-24, spec §5. |
| Cierre E | El plazo de 10 segundos es uno para toda la consulta o descarga: la lista de sucursales espera como mucho la quinta parte y los grupos, lo que quede. | Plan §5: la página tarda como máximo el plazo de un grupo. |
| Cierre E | Entre todas las peticiones, solo 3 cálculos que leen la base de datos corren a la vez (la mitad de las 6 conexiones del pozo de gestión); el resto espera dentro de su plazo. Stock y traslados, que solo llaman al Inventario, no esperan turno. | KPI-23: las consultas no frenan una compra. |
| Cierre E | Sin la lista de sucursales, la descarga de una sucursal pedida usa la regla de la pantalla (alguna venta, pedido o reembolso suyo); el stock se entrega si el Inventario lo reconoce. | KPI-18, KPI-21. |
