---
spec: asistente-compra-ia
estado: Planned
---

# Plan — Asistente de compra (v0.1.8)

> **Cómo se construye.** Parte de la spec `asistente-compra-ia` aprobada el 2026-12-08 (35 requisitos, 34 criterios) para desplegar en la v0.1.8. Retoma lo que seguía valiendo del plan anterior (archivado en `progress/borradores-de-plan/asistente-compra-ia-2026-12-03/`) y lo reemplaza. Aplica `docs/05-seguridad/06-seguridad-del-asistente.md` (OWASP LLM Top 10), AD07 y AD28. Decisiones locales en [`decisions.md`](decisions.md). Niveles de rigor de `docs/07-proceso-de-desarrollo/05-desarrollo-por-bloques.md` §2: el bloque es crítico (`C`) por el proveedor externo, los datos personales, el gasto y la salida no confiable.

## 1. Resumen técnico

- **Qué es.** Un módulo `Asistente` del E-commerce, de solo lectura, sin tablas ni cadena de conexión propia, que habla con un modelo de lenguaje de un tercero tras el puerto `IProveedorDeLenguaje`. El modelo es **no confiable**: no tiene herramientas, recibe datos como contenido delimitado y devuelve una salida estructurada que el servidor valida; precios, disponibilidad y enlaces los pone siempre el servidor (D01).
- **Recuperación (D02, D03).** Sin embeddings. El `system` lleva solo las instrucciones fijas; el primer bloque del mensaje, marcado para caché y delimitado como datos, lleva la **ayuda publicada** (D10) y el **catálogo compacto** (identificador, título, autor, categoría y descripción de las obras que el catálogo ofrece, sin precio ni stock), que el Asistente obtiene por el contrato aditivo `IObrasParaElAsistente.ListarOfrecidas` del Catálogo y refresca en memoria a lo más cada 10 minutos (ASI-23). El modelo elige hasta 5 obras por tema, autor o parecido; el servidor lee **en ese momento** su vigencia, precio y disponibilidad con `IConsultaDeCatalogo.ObtenerObra` (ASI-10, ASI-02, regla 12).
- **Flujo de una consulta.** *En la Api (`POST /asistente/consultas`):* (1) sesión de **cliente**; un visitante o una cuenta del personal recibe la invitación a ingresar (ASI-19); (2) textos legales al día: la acción no lleva `[PermitidaConTextosPendientes]` (WEB-41); (3) verificación de persona: `IExigenciaDeVerificacionDePersona.Exigir(AccionProtegida.Asistente, token)` (primer paso tras el rol y los textos); `Requerida` o `Fallida` → el panel enlaza a `GET /asistente` (ASI-33); `NoDisponible` → `ECO-SERVICIO-NO-DISPONIBLE`. *En el orquestador `ConsultarAlAsistente` (actor de `IActorActual`, D17):* (4) defensa en profundidad: rol cliente y `IEstadoDeCuenta.Consultar` (ASI-19, ASI-32); (5) apagado (`Asistente:Activo`, ASI-25); (6) validación de la consulta (500 caracteres; si no, `ECO-ASI-CONSULTA-DEMASIADO-LARGA` sin consultar ni contar); si hay más de 2 previas, alguna de más de 500, identificadores mal formados o la Api indica que no son de esta sesión, **se descartan todas las previas y sus obras** y la consulta sigue (ASI-14, ASI-30); (7) redacción de datos personales con falla cerrada si una expresión agota su tiempo (D05, ASI-08); (8) patrones evidentes de pedir las instrucciones o ignorar las reglas: negativa fija sin modelo, con el evento de D14 cuando piden información interna (ASI-13, ASI-05); (9) límites 10 por minuto y 100 en 24 horas (D09, ASI-09); (10) turno del limitador, 5 globales y 2 por sujeto (D04, ASI-20); (11) reserva del costo máximo en el contador diario (D08, ASI-24); (12) solicitud: instrucciones en `system`, bloque cacheado con ayuda y catálogo, y un bloque con delimitador por consulta con las previas redactadas, las obras previas vueltas a buscar por identificador (solo título y autor) y la consulta; (13) una llamada por `IDependenciasExternas` (`ProveedorDeLlm`, 30 s) con plazo total de 45 s; (14) validación de la salida estructurada y ajuste del gasto con el consumo real; (15) por intención: `pedidos` → texto fijo y enlace a «Mis pedidos» (ASI-04); `accion_no_permitida` → texto fijo y enlace a la `pantalla` elegida de la lista cerrada, o a la ficha de la obra si la hay (ASI-11); `datos_ajenos_o_internos` → negativa y evento de D14 (ASI-05); `fuera_de_tema` → texto fijo; `sin_datos` → «no tengo información suficiente» (ASI-03); `ayuda` sin secciones aplicables → «no tengo esa información» con enlace a `/contacto` (ASI-21); `recomendar`, `disponibilidad` y `ayuda` siguen; (16) fichas vivas de las obras elegidas (ASI-01, ASI-02, ASI-10) y secciones de ayuda con su pantalla (ASI-21); aclaración fija de ASI-31 cuando hay `tituloExterno`; (17) verificador (D06: ASI-17, ASI-35, ASI-13); (18) salida: texto plano, sin URL ni secuencias largas de dígitos ajenas, tope de 1500 del total (ASI-12, ASI-16); (19) respuesta: texto, fichas, enlaces de lista cerrada, origen y la versión redactada de la pregunta para la conversación del navegador; nada se guarda (D14).
- **Proveedor (D07, D16).** `ClaudeProveedorDeLenguaje` con el SDK oficial `Anthropic` fijado, modelo `claude-haiku-5-5`, salida estructurada, caché del bloque de datos, sin herramientas ni `metadata`, cliente explícito creado por una fábrica interna con el `HttpClient` de `AgregarClienteDeProveedorExterno` (nuevo en Plataforma: plazo y cortacircuitos **sin** la credencial interna, sin redirecciones, 64 KiB). Simulado y nulo para desarrollo y pruebas. Activación real tras la compuerta de D12 (B06).
- **Gasto (D08).** Contador diario en microdólares en el almacén de contadores con la clave `lim:asistente-gasto:{fecha}` (dentro del permiso actual), con reserva previa del máximo al precio más alto y ajuste posterior; falla cerrada ante `NOPERM` o sin conexión; una alerta técnica al alcanzar el tope; contador en memoria solo en Desarrollo y Pruebas sin Redis.
- **Interfaz (D13).** Botón flotante y panel según la maqueta aprobada, solo en el área de la tienda, con `asistente.js` propio y conversación en `sessionStorage` ligada a una marca de la sesión; oculto en checkout, pago, ingreso y contacto; `GET /asistente` a página completa con la verificación de persona.
- **Textos (D10, D15).** La ayuda del asistente (redactada por el equipo, aprobada por la persona) y la nueva política de privacidad de la v0.1.8 (asistente, WhatsApp y corrección del apartado 5).

## 2. Capas afectadas

| Capa | Piezas nuevas o modificadas |
| :--- | :--- |
| **Dominio** (`Asistente`) | `ConsultaDelCliente` (500 caracteres; previas y obras previas que se descartan si no cumplen), `RedactorDeDatosPersonales` (D05), `IntencionDeConsulta`, `SalidaDelModelo` (validación del esquema de D01 sin límite de largo del texto), `VerificadorDeRespuesta` (D06), `PoliticaDeSalida` (texto plano, URL y secuencias largas de dígitos omitidas, 1500 del total, sin partir pares sustitutos), `PatronesDeManipulacion` y `DetectorDeFiltracion` (con tiempo máximo de evaluación), `CatalogoCompacto` (tope, recorte y neutralización de D02), `CostoDeConsulta` (precios por millón, microdólares, cota superior y costo real). Solo tipos del lenguaje. |
| **Dominio** (`Plataforma`) | Valores por defecto de `asistente-por-cliente-minuto` y `asistente-por-cliente-dia` (D09). |
| **Aplicación** (`Asistente`) | Contrato público en la raíz: `IAsistenteDeCompra.Consultar(ConsultaAlAsistente)` → `RespuestaDelAsistente` (texto, fichas con disponibilidad, enlaces, origen, pregunta redactada) o error estable; sin tipos de otros módulos de presentación (D17). Puertos propios: `IProveedorDeLenguaje` (`Responder` con modelos propios y consumo), `IAyudaDelAsistente` (versión publicada y secciones) e `IContadorDeGastoDelAsistente` (reservar y ajustar). `Interno`: el orquestador `ConsultarAlAsistente` (en dos piezas: entrada y flujo), `ConstruirLaSolicitud`, `ArmarLasFichas`, `CatalogoCompactoDelAsistente` (caché de 10 minutos), `LimitadorDeConsultasAlModelo`, los textos fijos por intención y la lista cerrada de enlaces. Usa solo contratos públicos: `IObrasParaElAsistente` e `IConsultaDeCatalogo` (Catálogo), `IEstadoDeCuenta.Consultar` (Identidad), y de Plataforma y Auditoría `IActorActual`, `IDependenciasExternas`, `IControlDeLimites`, `IValidadorDeRespuestaExterna`, `IPublicadorDeAlertasTecnicas`, `IDenegacionDeAcceso` e `IReloj`. |
| **Aplicación** (`Catalogo`) | Contrato aditivo `IObrasParaElAsistente.ListarOfrecidas` con su modelo `ObraParaElAsistente` (D03), como lectura (no `ICasoDeUso`). |
| **Aplicación** (`Plataforma`) | Claves `PoliticasDeLimite.AsistentePorClienteMinuto` y `AsistentePorClienteDia` en `Generales`; el nombre `Asistente:Credencial:Llave` y el patrón `sk-ant-…` en `RedactorDeDatosProhibidos` (`DatosProhibidos.cs`, con su copia idéntica en el Inventario). |
| **Infraestructura** (`Asistente`) | `ClaudeProveedorDeLenguaje` y su fábrica del cliente (D07), `SimuladoProveedorDeLenguaje` (guionizado, lento, caído, inválido, `refusal`, manipulado), `NuloProveedorDeLenguaje`, `RedisContadorDeGastoDelAsistente` (guion con `GET`, `SET … PX` y `PEXPIRE`), `MemoriaContadorDeGastoDelAsistente` (solo Desarrollo y Pruebas), `AyudaEmbebidaDelAsistente` y el recurso `Ayuda/ayuda-del-asistente.md` (D10). Solo esta carpeta usa el espacio de nombres `Anthropic`. |
| **Infraestructura** (`Catalogo`, `Plataforma`, `Composicion`) | La lectura de `ListarOfrecidas`; `AgregarClienteDeProveedorExterno` (D16, con su copia en el Inventario); el registro de la conexión del almacén de contadores como singleton perezoso en `ComposicionDeLaPlataformaDelEcommerce`; `ComposicionDelAsistente` (D11). |
| **Api** (Presentación) | `AsistenteController`: `GET /asistente` (página completa, `[VerificacionDePersona(AccionProtegida.Asistente)]`) y `POST /asistente/consultas` (fragmento HTML; cliente, WEB-41, SEG-31, antifalsificación, `Cache-Control: no-store`, cuerpo de hasta 16 KiB, errores `problem+json`); el descriptor `IAdaptadorSaliente`, las guardas de arranque y el `Nulo` forzado en `Restauracion` y `Ensayo` (D11); `rutasDeSecretos` con la llave. |
| **Web** (vistas en la Api) | Parcial `_Asistente` en `_Layout` solo para el área de la tienda (botón y panel, estados de la maqueta, aviso permanente de ASI-28, marca de la sesión), vista de la página `/asistente`, fragmento `_RespuestaDelAsistente` y `wwwroot/js/asistente.js`. |
| **Textos** | `Infrastructure/Web/Textos/privacidad.txt` (nueva versión, D15), sus versiones de referencia y la guía de publicación. |
| **Shared** | Sin cambios. |

## 3. Modelo de datos

**Sin tablas ni migraciones.** El Asistente no guarda consultas, respuestas ni conversaciones (ASI-18). Sus únicos estados son: los contadores de límites de Plataforma (claves con la huella del sujeto), el contador de gasto diario `lim:asistente-gasto:{AAAAMMDD}` en el almacén de contadores (microdólares, vence a las 48 horas, `noeviction` y con AOF, D08), el catálogo compacto en memoria (10 minutos) y los turnos del limitador en memoria. En el navegador, `sessionStorage` guarda hasta 2 preguntas ya redactadas y los identificadores de las obras mostradas, ligados a la marca de la sesión (D13). `docs/03-diseno-de-software/05-modelo-de-datos.md` §4.1 se actualiza en T23.

## 4. Contratos

La web usa el contrato del módulo; **no se publica una API JSON**.

| Operación | Ruta | Entrada | Salida | Errores |
| :--- | :--- | :--- | :--- | :--- |
| Abrir el asistente a página completa | `GET /asistente` | — | panel completo con la verificación de persona y el aviso | `ECO-TEXTOS-PENDIENTES` |
| Consultar | `POST /asistente/consultas` | `consulta` (≤ 500), `previas[0..1]`, `obras[]` (GUID), `marca` de la sesión, token de verificación opcional; cuerpo ≤ 16 KiB | fragmento HTML: texto plano codificado, fichas, enlaces, origen y la pregunta redactada | `ECO-ASI-CONSULTA-DEMASIADO-LARGA` (422, sin consultar al modelo), `ECO-ASI-CUERPO-DEMASIADO-GRANDE` (413), `ECO-VALIDACION-INVALIDA` (400, solo para campos mal formados de la consulta; unas previas inválidas se descartan sin error), `ECO-ASI-SOLO-CLIENTES` (403), `ECO-TEXTOS-PENDIENTES` (403), `ECO-VERIFICACION-REQUERIDA` y `ECO-VERIFICACION-FALLIDA` (403), `ECO-SERVICIO-NO-DISPONIBLE` (503, verificación de persona caída), `ECO-LIMITE-EXCEDIDO` (429 con `Retry-After`), `ECO-ASI-OCUPADO` (503), `ECO-ASI-NO-DISPONIBLE` (503, motivo estable `proveedor`, `plazo`, `tope-diario`, `apagado` o `gasto-no-medible`) |

Los errores son `application/problem+json` con `code` y `traceId` y **nunca** repiten el texto de la consulta; `asistente.js` muestra el estado que corresponde a cada `code` (textos de la maqueta).

| Contrato | Lo define | Lo implementa | Para qué |
| :--- | :--- | :--- | :--- |
| `IObrasParaElAsistente.ListarOfrecidas` (nuevo, aditivo) | Catálogo | Catálogo | Catálogo compacto (D03). |
| `IConsultaDeCatalogo.ObtenerObra` | Catálogo | Catálogo (existe) | Fichas vivas con vigencia, precio y disponibilidad con frescura. |
| `IEstadoDeCuenta.Consultar` | Identidad | Identidad (existe) | Textos legales al día (ASI-32); el Asistente no invoca `AceptarLosTextos` (D17). |
| `IProveedorDeLenguaje`, `IAyudaDelAsistente`, `IContadorDeGastoDelAsistente` | Asistente | Infraestructura del Asistente | D07, D10, D08. |

## 5. Concurrencia, transacciones e idempotencia

No hay transacciones ni escrituras de negocio. El limitador de 5 turnos (2 por sujeto) es de intento inmediato y se libera en `finally` (D04); cada llamada tiene 30 s y la consulta 45 s, con un `CancellationTokenSource` propio que distingue su vencimiento de la cancelación del cliente. El gasto es atómico en el almacén de contadores: el guion reserva solo si el total más la cota superior no pasa del tope, y el ajuste resta la diferencia sobre la misma clave (D08); como la reserva usa la cota superior al precio más alto, el total real nunca pasa del tope. El catálogo compacto se reemplaza entero de forma atómica al refrescarse (una referencia inmutable con su delimitador). Sin idempotencia: no hay estado que repetir.

| Situación | Garantía y prueba |
| :--- | :--- |
| 50 clientes consultan a la vez con el proveedor lento mientras otros compran (AC-ASI-19) | Entran 5, el resto recibe «ocupado» al instante, ninguna llamada pasa de 30 s y el checkout no queda detrás del asistente (integración con el simulado lento, T20; el percentil 95 lo mide k6, T24). |
| Varias consultas cerca del tope de gasto | La reserva atómica con cota superior impide pasar el tope; prueba con Testcontainers y la ACL real (T10). |
| El almacén de contadores cae o niega el permiso | Falla cerrada: «no disponible» (`gasto-no-medible`); la tienda sigue. |
| El proveedor cae, tarda o responde inválido | «No disponible» y la tienda sigue; el cortacircuitos de Plataforma deja de insistir (T02). |

## 6. Seguridad y alcance

- **Solo clientes y textos al día (ASI-19, ASI-32).** La Api atiende solo a una sesión con rol cliente y aplica WEB-41; el orquestador vuelve a comprobar el rol con `IActorActual` y los textos con `IEstadoDeCuenta.Consultar` (D17; `web-base` §145-146).
- **Inyección y salida (ASI-12, ASI-13, ASI-15, ASI-17, ASI-35; LLM01, LLM04, LLM05, LLM07, LLM09).** El `system` tiene solo instrucciones fijas sin secretos; la ayuda y el catálogo van en un bloque de datos con un delimitador aleatorio por refresco y campos neutralizados; las previas y la consulta, en otro bloque con un delimitador aleatorio por consulta; sin herramientas; salida estructurada validada; verificador de D06; texto plano codificado por Razor (sin `Html.Raw`); enlaces solo de la lista cerrada (ficha `/catalogo/obras/{obraId}`, `/carrito`, `/cuenta`, `/cuenta/pedidos`, `/cuenta/devoluciones`, la biblioteca, `/reclamaciones`, `/contacto`, `/legal/*` y las pantallas que declara cada sección de la ayuda; el arranque verifica cada ruta contra las acciones mapeadas). Pruebas de regresión con una descripción que contiene el delimitador, etiquetas de cierre e instrucciones hostiles.
- **Datos personales y proveedor (ASI-08, ASI-18, ASI-28, ASI-29; LLM02).** Solo va al proveedor lo de §1, redactado y con falla cerrada si la redacción no termina; nada de cuenta ni de pedidos; nada se conserva (D14); la llave solo en el entorno como `ValorSecreto`; el redactor de registros reconoce el nombre y el patrón de la llave; aviso permanente; nueva política (D15) y compuerta (D12).
- **Contexto que reenvía el navegador (ASI-30).** Las previas se validan, se redactan y se delimitan; si algo no cumple, se descartan todas; las obras previas son GUID que el servidor vuelve a buscar; ninguna previa valida cifras ni títulos. La conversación guarda la pregunta ya redactada y se liga a la marca de la sesión, que calcula y compara la Api (D13).
- **Consumo (ASI-09, ASI-14, ASI-16, ASI-20, ASI-24, ASI-25; LLM10, AM15).** 10 por minuto y 100 en 24 horas por cliente, 500 caracteres de consulta y 2 previas, `max_tokens` 1024, bloque de datos con tope de D02, 5 simultáneas y 2 por sujeto, 30 s por llamada y 45 s por consulta, tope diario de US$ 2 con reserva, alerta al llegar y apagado por configuración. Riesgo aceptado: agotar el tope deja el asistente sin servicio hasta el día siguiente (spec §6).
- **Verificación de persona (ASI-33, SEG-31).** Solo en `GET /asistente` (WEB-40); el `POST` la exige tras el rol y los textos; el widget se reinicia tras cada consulta. Con T15 y T19 se cierra la verificación S1 de `transversal-seguridad` (SEG-31 en el asistente, AC-SEG-28).
- **Eventos.** El acceso denegado de ASI-05 con el motivo `recurso-ajeno`, que cuenta para SEG-09 (D14), y el evento de límite de SEG-08; ninguno lleva texto.

| Amenaza o control | Cómo lo cubre el plan |
| :--- | :--- |
| AM13 inyección | D01, D02 (delimitadores y neutralización), D05, D06; sin herramientas |
| AM14 filtración de datos personales | D05, D13, D14; sin datos de cuenta ni pedidos; D12 y D15 |
| AM15 consumo abusivo | D04, D08, D09; SEG-31 |
| CTL-20, CTL-38 secretos e integraciones | D07, D11, D16 |
| CTL-32, CTL-35, CTL-37 sin datos sensibles; eventos | D14; prueba de siembra |

## 7. Pantallas

Referencia aprobada por la persona el 2026-12-08: `prototype/ui-v2/tienda/asistente.html` (13 estados), que se versiona con este plan. Se construye con `ui-screen` y se revisa con `ui-review` (claro, oscuro, teléfono, teclado).

| Pantalla | Estados que cubre | Prototipo |
| :--- | :--- | :--- |
| Botón y panel flotante en la tienda (oculto en `/checkout*`, `/ingreso*`, `/registro*`, `/recuperacion*`, `/verificacion*`, `/textos/aceptar` y `/contacto`) | vacío con sugerencias, conversación con fichas y origen, buscando (ASI-34), visitante y personal, textos pendientes, verificación requerida, ocupado, no disponible, tope del día, apagado, límite, consulta demasiado larga | `tienda/asistente.html` |
| Página `/asistente` | los mismos, con la verificación de persona y la conversación de la pestaña | `tienda/asistente.html` |

## 8. Estrategia de pruebas

| Criterio | Tipo de prueba | Dónde |
| :--- | :--- | :--- |
| AC-ASI-01, AC-ASI-02, AC-ASI-03, AC-ASI-23, AC-ASI-31 | Unitaria del orquestador y de `ArmarLasFichas` con Catálogo y proveedor simulados | `tests/unit/BabelHub.Ecommerce.UnitTests/Asistente/` |
| AC-ASI-04, AC-ASI-05, AC-ASI-10, AC-ASI-12 | Unitaria de las intenciones fijas, la negativa con su evento sin texto y los patrones | `tests/unit/.../Asistente/` |
| AC-ASI-06, AC-ASI-14 | Arquitectura: contratos permitidos y solo sus lecturas (miembros), sin cadena de conexión; `Anthropic` solo en `Infrastructure.Asistente` | `tests/architecture/` |
| AC-ASI-07 | Unitaria e integración con el proveedor caído, lento, inválido y con `refusal` (simulado y servidor HTTP local) | `tests/unit/...`, `tests/integration/.../Asistente/` |
| AC-ASI-08, AC-ASI-17 | Unitaria del redactor (incluido el tiempo agotado) e integración de siembra | `tests/unit/...`, `tests/integration/...` |
| AC-ASI-09, AC-ASI-24, AC-ASI-25 | Integración con Testcontainers y la ACL real del almacén de contadores | `tests/integration/.../Asistente/` |
| AC-ASI-11, AC-ASI-13, AC-ASI-15, AC-ASI-16 | Unitaria del verificador, la política de salida y `ConstruirLaSolicitud` con el simulado manipulado | `tests/unit/.../Asistente/` |
| AC-ASI-18, AC-ASI-32, AC-ASI-33 | Integración HTTP de `POST /asistente/consultas` | `tests/integration/.../Asistente/` |
| AC-ASI-19 | Integración con el simulado lento (T20) y escenario k6 (T24) | `tests/integration/...`, `tests/load/` |
| AC-ASI-20, AC-ASI-21 | Unitaria de la ayuda (secciones, pantallas, versión fijada; un borrador no se carga) | `tests/unit/...` |
| AC-ASI-22 | Unitaria del catálogo compacto con reloj simulado y del orquestador (baja leída al responder) | `tests/unit/.../Asistente/` |
| AC-ASI-26, AC-ASI-27, AC-ASI-28, AC-ASI-30, AC-ASI-33, AC-ASI-34 | E2E con Playwright y `ui-review` | `tests/e2e/asistente/` |
| AC-ASI-29 | Integración de los textos legales: nueva versión de referencia y nueva aceptación | `tests/integration/.../Web/` |

## 9. Riesgos

| Riesgo | Mitigación |
| :--- | :--- |
| R01. Aún no hay llave ni base legal firmada. | Nulo por defecto; compuerta de D12 (B06); todo se prueba con el simulado. |
| R02. El verificador es heurístico. | Las fichas del servidor muestran siempre el dato verdadero; descarte ante la duda (D06). |
| R03. El catálogo crece por encima del tope del bloque de datos. | Recorte de descripciones y alerta (D02); pasar a embeddings sería otra decisión con `security-review`. |
| R04. El modelo elige mal las obras para «tramas parecidas». | Evaluación manual antes de activar (T22); modelo configurable. |
| R05. El límite de 5 simultáneas es por proceso. | Hay una instancia de la tienda; documentado. |
| R06. Agotar el tope deja el asistente sin servicio todo el día. | Aceptado en la spec §6; alerta técnica; límites por cliente. |
| R07. La caché de prompt no se aprovecha con poco tráfico. | Sin caché la consulta cuesta ~US$ 0,002 (D02), dentro del tope; el consumo se registra. |
| R08. La redacción de datos personales es heurística. | Aviso permanente de ASI-28; lista de lo que se redacta en D05. |

## 10. Verificación contra AGENTS.md

- [x] Dominio sin dependencias externas.
- [x] Puertos en Aplicación; adaptadores en Infraestructura; el SDK solo en `Infrastructure/Asistente` (prueba de arquitectura).
- [x] Sin referencias entre servicios; módulos solo por contrato público (regla 13): Catálogo, Identidad (`Consultar`), Plataforma y Auditoría; sin tipos de `Web` (D17).
- [x] La interfaz web solo llama al contrato del módulo; el JWT no llega al navegador y el Inventario no se llama desde él (regla 9).
- [x] Sin secretos en el repositorio: la llave en el entorno, opcional (el asistente arranca apagado sin ella).
- [x] Una falla del proveedor, del gasto o del almacén nunca afecta la compra (regla 10 en espíritu).
- [x] Sin tablas ni archivos digitales; no consulta al Inventario por su cuenta (reglas 11 y 12).
- [x] `Shared` sin cambios.
