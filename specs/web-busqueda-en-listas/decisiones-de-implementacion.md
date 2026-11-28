# Decisiones de implementación — web-busqueda-en-listas

Decisiones menores tomadas al implementar que el plan no fija. No cambian el comportamiento de la spec.

| Tarea | Decisión | Motivo |
| :--- | :--- | :--- |
| T01 | Los parámetros repetidos se declaran como `edicionId:guid[1-50]` y `sucursalCoincidente:texto[1-20]`; la respuesta de las sugerencias es `SugerenciasDeNumeroDto` (`numeros`). | Notación vigente del catálogo de contratos. |
| T01 | La operación nueva se publica ya con su ruta, que falla cerrado: el rechazo de alcance de la lista o «servicio no disponible», nunca un número, hasta T02. | Las pruebas de contrato exigen una ruta por operación. |
