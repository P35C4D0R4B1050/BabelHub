# Decisiones de implementación — ecommerce-indicadores

Decisiones menores tomadas al implementar que el plan no fija. No cambian el comportamiento de la spec.

| Tarea | Decisión | Motivo |
| :--- | :--- | :--- |
| T01 | El resumen trae solo las filas con algún traslado, por sucursal y estado; los ceros los pone quien compone la pantalla. | KPI-13 es de la composición. |
| T02 | `Resumir` es una operación nueva de la matriz de permisos (administración central y encargado). El encargado se comprueba contra su sucursal antes de validar el periodo; un código que no existe da un resumen vacío a la administración. | KPI-02; los errores del contrato no incluyen «no encontrado». |
| T02 | Índice nuevo `ix_traslados_solicitado` sobre `traslados (solicitado_en)`. | Plan §3 y R02: los periodos de 7 y 30 días no recorren toda la tabla. |
| T02 | Un token de encargado sin sucursal no llega al caso de uso: la cadena de credenciales responde 401; el rechazo del caso de uso queda probado con unitarias. | Comportamiento vigente de la verificación del token. |
