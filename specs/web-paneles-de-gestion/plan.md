---
spec: web-paneles-de-gestion
estado: Draft
---

# Plan — Pantallas de gestión de sucursal, traslados, sucursales y rutas

> Parte de la spec Approved. No agrega comportamiento. Decisiones en [`decisions.md`](decisions.md). Antes de programar, lee también `progress/ajustes-al-implementar.md`.

## 1. Resumen técnico

El Inventario ya decide todo; le faltan unas ampliaciones de consulta (§4). El E-commerce gana un puerto de gestión del Inventario, dos lecturas nuevas de otros módulos y una capa de composición en el módulo `Web`; las pantallas son vistas con formularios normales (funcionan sin guiones). Sin tablas ni migraciones. El contrato cambia solo de forma aditiva: parámetros, campos y dos operaciones que el Inventario ya atiende y faltan en el catálogo v1.

## 2. Capas afectadas

| Capa | Piezas nuevas o modificadas |
| :--- | :--- |
| **Dominio** | Inventario `Fuentes`: calculadora pura de unidades vendidas por fuente y edición (FUE-21, SEL-46), extraída de `ConsultarUnidadesVendidas` (D03). E-commerce `Web`: plantillas de borrador nuevas en `PlantillasDeBorrador` (§6). |
| **Aplicación** (Inventario) | `Fuentes`: `ConsultarFuente` admite al encargado de esa fuente y le omite el contacto; existencias con unidades vendidas por edición y filtro «con físico». `Ajustes`: historial por motivo y nota solo para la administración central; el rechazo por conteo informa el total de pedidos. `Reservas`: `PedidosQueApartan` ya devuelve el total y deja de descartarse en la Api. `Traslados`: lista por origen, destino y orden de más antiguos; el traslado devuelve su número. |
| **Aplicación** (E-commerce) | `Plataforma`: puerto `IClienteDeGestionDelInventario` (archivo propio). `Catalogo`: contrato `IEdicionesParaLaGestion`. `Pedidos`: contrato `IPedidosParaPanelesDeSucursal`. `Web`: casos de uso de composición `IResumenDeSucursal`, `IInventarioEnPantalla`, `IAjustesEnPantalla`, `ITrasladosEnPantalla`, `ISucursalesEnPantalla` y `IRutasEnPantalla` (D01) y el menú. |
| **Infraestructura** | E-commerce: `HttpClienteDeGestionDelInventario` (plazo, cortacircuitos y token del usuario como `HttpClienteDelInventario`); consulta del Catálogo con las dadas de baja; consultas de Pedidos; registro en la composición de cada módulo. Inventario: consultas EF de existencias con físico, historial por motivo y traslados por origen, destino y orden. |
| **Api** (Inventario) | Parámetros y campos de §4. |
| **Web** | Controladores y vistas de §7, destino por rol, composición en `AnfitrionDelEcommerce`. Sin reglas: cada controlador llama a un contrato. |
| **Shared** | `ExistenciaDto.Vendidas30`, `TrasladoDto.Numero` (vinculado se deduce de `pedidoId`), `ProblemaDeConteoDto.TotalDePedidos`, `OrigenesPosiblesDto` (movido desde la Api del Inventario) y las dos altas del catálogo. Todo campo nuevo es opcional y con valor por omisión, para no romper los dobles existentes. |

## 3. Modelo de datos

Sin tablas, columnas ni migraciones. Comprobar con `EXPLAIN` el listado de traslados por origen o destino y estado, y el historial por fuente y motivo; solo si hace falta, una migración de índice en el mismo cambio.

## 4. Contratos

Cambios aditivos al catálogo v1 (`CatalogoDeOperaciones.V1`) y a `docs/03-diseno-de-software/08-contratos-entre-servicios-v1.md` (§2, §4, §6, §7 y la tabla de parámetros de §13, que una prueba compara con el catálogo). Cada fila declara **todos** sus parámetros:

| Operación | Parámetros de consulta | Cambio | Errores |
| :--- | :--- | :--- | :--- |
| `inventario.fuentes.consultar` | — | El encargado de esa fuente la consulta; `contactoDeNotificacion` nulo para él. | `INV-PROHIBIDO` fuera de alcance (evento). |
| `inventario.fuentes.existencias` | `edicionId` (hasta 50), `estado`, `conFisico`, `pagina`, `tamano` | Cada elemento trae `vendidas30`. | `INV-VALIDACION-INVALIDA`. |
| `inventario.ajustes.historial` (**alta**: `GET /ajustes`) | `codigoDeFuente`, `motivo`, `pagina`, `tamano` | `nota` solo para la administración central. | Los que hoy devuelve. |
| `inventario.ajustes.registrar` | — | `INV-CONTEO-MENOR-QUE-RESERVAS` suma `totalDePedidos`. | — |
| `inventario.traslados.listar` | `estado`, `codigoDeFuente`, `codigoDeOrigen`, `codigoDeDestino`, `vinculado`, `demoraMinimaHoras`, `orden=antiguos`, `pagina`, `tamano` | Origen, destino y orden son nuevos; `vinculado` y `demoraMinimaHoras` ya se atienden. Para el encargado el resultado se interseca siempre con «origen o destino es mi sucursal». | `INV-PROHIBIDO` con evento si `codigoDeFuente` nombra otra sucursal, o si vienen origen o destino y ninguno es la suya. |
| `inventario.traslados.origenes-posibles` (**alta**) | `codigoDeDestino` | Sin cambios de comportamiento; `operacion-de-usuario` con token. | Los que hoy devuelve. |
| Todas las que devuelven un traslado | — | `numero`. | — |

Las demás operaciones usadas ya existen y no cambian: disponibilidad, unidades vendidas, sucursales, fuentes (listar, registrar, editar, recepción), rutas, y solicitar, aprobar, rechazar, cancelar, despachar, recibir, guía y detalle de traslados.

«Demorados» (PNL-19) es `estado=solicitado`, `vinculado=true`, `demoraMinimaHoras=48`. Los nombres de sucursal para filtros y selectores salen de `inventario.sucursales.listar` (logística no puede usar `fuentes.listar`).

**Contratos del E-commerce (raíz de cada módulo):**

- `IClienteDeGestionDelInventario`: una operación por llamada; devuelve `ResultadoDelInventario<T>` y distingue rechazo con su código, límite y «sin respuesta» (una falla nunca es excepción). Las escrituras no se reintentan salvo las que llevan clave.
- `IEdicionesParaLaGestion`: `Buscar(texto, maximo ≤ 50)` → impresas por título, autor o ISBN, dadas de baja incluidas, ordenadas por título, con `HayMas`; `Describir(ids ≤ 50)` (la composición pide por lotes). Solo personal. Una búsqueda sin coincidencias no consulta existencias.
- `IPedidosParaPanelesDeSucursal`: `ContarPorPreparar(codigo)` y `NumerosVisibles(codigo, ids ≤ 20)`; solo el encargado de esa sucursal o la administración. `NumerosVisibles` omite en silencio los que no puede ver (sin evento, PNL-28) y solo devuelve números.

## 5. Concurrencia, transacciones e idempotencia

- No hay transacciones nuevas. Las carreras de stock y de traslado las resuelve el Inventario (TRA-23, AJU-08); la pantalla muestra el 409 y vuelve a consultar el estado (PNL-16).
- **Ajuste (PNL-18, PNL-24, AJU-22).** El formulario lleva en el campo oculto `envio` una clave aleatoria de 128 bits que viaja como `Idempotency-Key`. La clave **se cambia solo** ante un rechazo de regla de negocio que garantiza que nada se aplicó (el Inventario comprueba antes la repetición), de esta lista cerrada: `INV-STOCK-INSUFICIENTE`, `INV-CONTEO-MENOR-QUE-RESERVAS`, `INV-SIN-CAMBIOS`, `INV-EDICION-NO-IMPRESA` e `INV-NO-ENCONTRADO`. En cualquier otro caso (validación, del Inventario o de la web, porque se comprueba antes que la repetición; sesión, permiso, límite, en curso, conflicto, servicio no disponible, error inesperado, desconocido o respuesta perdida) se conserva. Tras un conflicto se remite al historial y solo un formulario abierto de nuevo trae clave nueva. El borrador de sesión vencida conserva `envio`, así reenviar sigue siendo seguro.
- **Traslados:** sin clave (contrato vigente). Tras cada `POST`, redirección 303; ante respuesta perdida, aviso de «no confirmado» con enlace a la lista (PNL-24).
- **Llamadas.** Solo las llamadas al Inventario van en paralelo (máximo 8); las de Catálogo, Pedidos e Identidad van en serie en el mismo alcance. Cada bloque falla por separado (PNL-23). Presupuesto: resumen, hasta 8 llamadas; Sucursales, una lista, una de unidades vendidas de la red y una consulta por fuente (22 con 20 fuentes, dentro de las 100 por minuto de SEG-05), con el 429 mostrado por bloque y su espera. La lista de encargados sigue el cursor de Identidad.

## 6. Seguridad y alcance

- **Dos capas.** Los casos de uso de `Web` comprueban el rol y que la sucursal pedida sea la del encargado (`IdentificadorDeSucursal` frente al actor) **antes** de llamar a nadie; si falla, un solo evento de acceso denegado y ninguna llamada (PNL-03). El campo `destino` de una solicitud se admite en el esquema también para el encargado y lo comprueba el caso de uso, para que un destino forjado quede como acceso denegado y no como dato inválido. Lo que solo el Inventario sabe (traslado entre terceros, origen forjado) lo rechaza y registra el Inventario, y la web no registra otro. Un recurso ajeno responde igual que uno inexistente. Una prueba comprueba que área, caso de uso e Inventario nunca registran dos veces.
- El token del usuario viaja solo del servidor al Inventario (regla 9). Ningún DTO del Inventario llega al navegador.
- Formularios `POST` con antifalsificación (WEB-05) y esquema estricto; **todas** las respuestas de estas pantallas, también las `GET`, con `Cache-Control: no-store`.
- Registros: ni notas, motivos, guías, contacto ni nombres (PNL-26). La advertencia «No escribas datos de clientes» va junto a nota y motivo.
- Identidad: el nombre del encargado sale de `IAdministracionDeUsuarios.Listar` (solo administración).
- Límites: los vigentes (SEG-05, SEG-30); la pantalla muestra la espera (WEB-24).

**Borrador (WEB-25).** La captura usa la plantilla literal de la ruta del **envío** (POST) que llegó sin sesión. Esas rutas se declaran sin restricciones en sus parámetros y entran tal cual en la lista cerrada `PlantillasDeBorrador`, que desde ahora admite pantallas de sucursal, logística y administración. Los nombres de campo evitan «codigo» y «clave», que el dominio rechaza. `recurso` identifica a qué se refiere lo escrito (sucursal o traslado): la pantalla restaura solo si coincide con el que muestra y, en un ajuste o una solicitud, además solo si coincide `edicion`; si no, lo descarta.

| Plantilla capturada (POST) | Se recupera en (GET) | Campos conservados |
| :--- | :--- | :--- |
| `/sucursal/{codigo}/ajustes/nuevo` | la misma ruta | `recurso`, `edicion`, `motivo`, `cantidad`, `conteo`, `nota`, `envio` |
| `/administracion/sucursales/{codigo}/ajustes/nuevo` | la misma ruta | los mismos |
| `/sucursal/{codigo}/traslados/nuevo` | la misma ruta | `recurso`, `edicion`, `origen`, `destino`, `cantidad`, `motivo` |
| `/administracion/traslados/nuevo` | la misma ruta | los mismos |
| `/sucursal/{codigo}/traslados/{id}/{accion}` | `/sucursal/{codigo}/traslados` | `recurso`, `accion`, `motivo` |
| `/logistica/traslados/{id}/guia` | `/logistica/traslados` | `recurso`, `guia` |
| `/administracion/traslados/{id}/{accion}` (guía incluida) | `/administracion/traslados` | `recurso`, `accion`, `motivo`, `guia` |
| `/administracion/sucursales/nueva` | la misma ruta | `identificador`, `nombre`, `region` (nunca el contacto) |
| `/administracion/sucursales/editar` | la misma ruta | `recurso`, `nombre`, `region` (nunca el contacto) |
| `/administracion/sucursales/recepcion` | la misma ruta | `recurso` |
| `/administracion/rutas` | la misma ruta | `origen`, `destino`, `dias` |

## 7. Pantallas

Referencia: `prototype/ui-v3/` (pantallas de sucursal, logística y administración; si falta alguna, `prototype/ui-v2/`), sistema de diseño de `docs/06-experiencia-de-usuario/` y estados estándar.

| Ruta | Pantalla |
| :--- | :--- |
| `GET /sucursal` | Redirige al resumen de la sucursal propia (destino del encargado al ingresar, PNL-01). |
| `GET /sucursal/{codigo}` | Resumen y alertas. |
| `GET /sucursal/{codigo}/inventario` | Inventario con búsqueda, estado y página. |
| `GET /sucursal/{codigo}/ajustes`; `GET` y `POST /sucursal/{codigo}/ajustes/nuevo` | Historial y formulario (`?edicion=`). |
| `GET /sucursal/{codigo}/traslados`; `GET` y `POST /sucursal/{codigo}/traslados/nuevo`; `POST /sucursal/{codigo}/traslados/{id}/{accion}` | Entrantes, salientes, solicitud en dos pasos (elegir libro; origen, cantidad y motivo; sin origen posible lo dice) y acciones. |
| `GET /logistica/traslados`; `POST /logistica/traslados/{id}/guia` | Red para logística. |
| `GET /administracion/traslados`; `GET` y `POST /administracion/traslados/nuevo`; `POST /administracion/traslados/{id}/{accion}` | Red con todas las acciones y la guía para la administración. |
| `GET /administracion/sucursales`; `GET` y `POST` de `/nueva`, `/editar` (`?sucursal=`) y `/recepcion` bajo esa ruta | Sucursales y total de la red. |
| `GET /administracion/sucursales/{codigo}/inventario` y `/ajustes`; `GET` y `POST …/ajustes/nuevo` | Las mismas vistas de inventario y ajustes para la administración. |
| `GET/POST /administracion/rutas` | Rutas. |

Las tablas usan filtros por consulta (`GET`) que `web-busqueda-en-listas` extenderá; parámetros `q`, `estado`, `motivo`, `origen`, `destino`, `pagina`.

## 8. Estrategia de pruebas

| Criterio | Tipo de prueba | Dónde |
| :--- | :--- | :--- |
| AC-PNL-05, AC-PNL-09, AC-PNL-12, AC-PNL-14, AC-PNL-19 | Unitaria e integración del Inventario | `tests/unit/BabelHub.Inventario.UnitTests`, `tests/integration` |
| AC-PNL-04, AC-PNL-06, AC-PNL-23, AC-PNL-28 | Unitaria de la composición con dobles que fallan por separado; integración de Pedidos y Catálogo | `tests/unit/BabelHub.Ecommerce.UnitTests`, `tests/integration` |
| AC-PNL-01, AC-PNL-02, AC-PNL-03, AC-PNL-26 | Integración de la Api web: destino, menú, envíos forjados con un solo evento, centinelas en registros y borrador, recuperación sin cruce entre recursos | `tests/integration` |
| AC-PNL-07, AC-PNL-08, AC-PNL-10, AC-PNL-11, AC-PNL-13, AC-PNL-15 a AC-PNL-18, AC-PNL-20 a AC-PNL-22, AC-PNL-24, AC-PNL-29 | Integración de la Api web contra un Inventario real; la clave del ajuste por cada resultado de §5 | `tests/integration` |
| AC-PNL-25 | E2E Playwright sin guiones, teclado, 375 px y accesibilidad en ambos temas | `tests/e2e/sucursal` |

Además se prueban los casos de §5 y §6 de la spec: orden y enlaces de las alertas, ediciones dadas de baja en la elección de libro y pérdida de acceso al cambiar de sucursal (T25).

## 9. Riesgos

| Riesgo | Mitigación |
| :--- | :--- |
| R01. El carril de identidad visual toca destino por rol, menú y vistas comunes a la vez. | El carril de pantallas (el único que toca menú y destino) empieza cuando ese carril esté fundido; antes avanzan Inventario y E-commerce. |
| R02. Sucursales suma una llamada por fuente. | Presupuesto de §5 y prueba con 20 fuentes. |
| R03. El título no está en el Inventario: la búsqueda se limita a 50 ediciones. | Es el comportamiento de la spec (PNL-08). |
| R04. Un cliente viejo del contrato ignora los campos nuevos. | Campos aditivos y opcionales; los dos servicios se publican juntos. |

## 10. Verificación contra AGENTS.md

- [x] Dominio sin dependencias externas.
- [x] Puertos en Aplicación; adaptadores solo en Infraestructura.
- [x] Sin referencias entre servicios; módulos solo por contrato público; la interfaz web llama a contratos y al Inventario por REST desde el servidor. Las dependencias y contratos nuevos se declaran en `docs/03-diseno-de-software/04-modulos-y-contratos.md` §1.1.
- [x] Alcance por sucursal comprobado en la Aplicación de cada servicio.
- [x] Sin secretos ni archivos digitales en repositorio o base de datos.
