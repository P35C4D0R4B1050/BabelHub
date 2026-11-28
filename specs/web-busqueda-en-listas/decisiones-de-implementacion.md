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
| T12 | La tienda admite cualquier texto de hasta 100 caracteres: se retira el mínimo de 2 que fijaba el plan de `ecommerce-catalogo` (D10). Los caracteres de control se siguen rechazando como entrada inválida. | AC-BUS-20 pide buscar cada carácter suelto sin errores y la spec prevalece sobre un plan; SEG-01. |
| T12 | El ISBN se busca por el comienzo de lo escrito y además por el ISBN-13 de un ISBN completo. | «9786120000» es a la vez un comienzo y un ISBN-10 válido; solo convertirlo perdería el comienzo (BUS-03). |
| T12 | El patrón se normaliza en la base y sus comodines se escapan después; índice nuevo `ediciones_isbn13_prefijo`. | La normalización puede convertir un carácter en comodín (BUS-20); el índice único no sirve para buscar por comienzo. |
| T12 | En el catálogo nacional se deja de buscar por editorial y, sin las dadas de baja, el ISBN y el formato miran solo ediciones no dadas de baja. Una categoría inexistente no encuentra nada (no hay lista cerrada de categorías). | Spec §5 y BUS-02. |
| T12 | En los ingresos de una edición, lo que llega del Inventario cuenta como registrado y el filtro se aplica a las filas propias antes de quedarse con las últimas 50. | El Inventario no envía estado (CAT-22); BUS-02. |
| T13 | Los filtros de las bibliotecas y de las ayudas se publican como sobrecargas con `FiltroDeBiblioteca` y el número de acceso; los de las hojas, como parámetros opcionales. Mientras la web no las use, nada cambia. | Los controladores son del carril P. |
| T13 | La biblioteca busca sobre todos los libros de la cuenta (título y formato del Catálogo) y pagina o aplica el tope de 200 después; el Catálogo se consulta por lotes de 50. | BUS-02; antes una biblioteca de más de 50 ediciones respondía «no disponible». |
| T13 | Las sugerencias de la biblioteca de un cliente cuentan como consulta de la administración: se auditan y fallan cerradas. | BIB-12 y BUS-25: muestran sus títulos. |
| T13 | El número de acceso se busca por el comienzo de los 8 hexadecimales que muestra la lista de ayudas; un texto que no puede serlo no encuentra nada. Las hojas descartadas siguen ocultas en la lista de la administración salvo al filtrar por ellas. | Spec §5 y REC-12. |
