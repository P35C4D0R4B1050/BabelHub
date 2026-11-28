# Decisiones de implementación — web-busqueda-en-listas

Decisiones menores tomadas al implementar que el plan no fija. No cambian el comportamiento de la spec.

| Tarea | Decisión | Motivo |
| :--- | :--- | :--- |
| T01 | Los parámetros repetidos se declaran como `edicionId:guid[1-50]` y `sucursalCoincidente:texto[1-20]`; la respuesta de las sugerencias es `SugerenciasDeNumeroDto` (`numeros`). | Notación vigente del catálogo de contratos. |
| T01 | La operación nueva se publica ya con su ruta, que falla cerrado: el rechazo de alcance de la lista o «servicio no disponible», nunca un número, hasta T02. | Las pruebas de contrato exigen una ruta por operación. |
| T05 | Los módulos usan `TextoBuscado`, `NumerosDeLista` y `ReglasDeBusqueda` (raíz de `Plataforma`), nunca su Dominio. Un carácter de control se lee como espacio y un sustituto suelto como el de reemplazo (la base no los admite); el largo se mide sin los espacios de los extremos. | Regla 13 de AGENTS.md; BUS-20 «sin errores». |
| T05 | Contratos para los otros carriles: `IProveedorDeSugerencias` (lo implementa cada dueño, que comprueba el acceso), `ISugerenciasDelCatalogo` (T12), `IEdicionesParaLaGestion.BuscarPorCampos` (T12; falla cerrado mientras tanto), `ClavesDeListas` y `ISugerenciasDeBusqueda` (T08). | Plan §2 y §4; hallazgo del 2026-11-28 sobre los campos de la búsqueda de ediciones. |
| T05 | El texto y los filtros de cada lista de `Pedidos`, `Envios`, `Devoluciones`, `Pagos` y las pantallas de gestión de `Web` se publican junto con su implementación (T06 a T08). Los de los módulos de E2, en sus tareas. | Un filtro publicado sin implementar devolvería la lista sin filtrar. |
| T05 | En el puerto de gestión del Inventario, una búsqueda (`FiltroDeTrasladosDeGestion.TieneBusqueda`, `ListarAjustesDeEdiciones`, `SugerirNumerosDeTraslado`) responde «sin respuesta» hasta T09: nunca la lista sin criterio. | BUS-17. |
| T05 | Los dos motivos de límite excedido nuevos se agregan a las dos copias del catálogo de eventos de seguridad; la política del Inventario llega con T02. | Las copias son idénticas. |
| T02 | El cupo de sugerencias se reserva antes de comprobar el acceso, también para quien no puede ver la lista; un carácter de control o un sustituto en `numero` es «formato inválido». La consulta compara el comienzo de la forma visible con los comodines como texto. | Plan §4; BUS-20, BUS-22. |
| T03 | Un `numero` en blanco se rechaza (no equivale a «sin criterio») y una lista vacía de ediciones no es un criterio; un código de `sucursalCoincidente` que no existe no coincide con nada. El cupo de sugerencias cuenta en una transacción propia (la consulta es de solo lectura). Sin índices nuevos: el volumen de traslados y ajustes es pequeño. | BUS-02, BUS-17, BUS-22. |
