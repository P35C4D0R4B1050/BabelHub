---
spec: web-busqueda-en-listas
estado: Draft
---

# Plan — Búsqueda con autocompletado y filtros en las tablas y listas

> Parte de la spec Approved. No agrega comportamiento. Decisiones en [`decisions.md`](decisions.md). Antes de programar, lee también `progress/ajustes-al-implementar.md`.

## 1. Resumen técnico

Un componente de interfaz común (campo, embudo y sugerencias) que funciona con un formulario normal y mejora con un guion propio; cada caso de uso de lista admite criterios de texto y filtros y los aplica en su módulo, antes de paginar y dentro de su alcance. Las sugerencias las compone el módulo `Web` pidiendo a cada dueño. Sin tablas nuevas, sin motor de búsqueda externo y sin módulo nuevo.

## 2. Capas afectadas

| Capa | Piezas nuevas o modificadas |
| :--- | :--- |
| **Dominio** | `Plataforma`: `TextoDeBusqueda` (recorte, vacío, mínimo y topes, comparación sin tildes ni mayúsculas, ISBN sin guiones, número por comienzo, texto literal) y `NumeroCorto` (los 8 primeros hexadecimales que hoy muestran las listas de envíos y devoluciones, definido una sola vez). Está en `Plataforma` porque todos los módulos pueden usarlo sin ciclos. `Web`: `ListaBuscable` (describe campos, filtros y tipos sugeridos; no autoriza) y orden de sugerencias. |
| **Aplicación** | `Plataforma`: contrato público con esas reglas y la política de límite `sugerencias`. `Web`: `ISugerenciasDeBusqueda`, que compone; y los casos de composición de las pantallas de gestión (`IInventarioEnPantalla`, `IAjustesEnPantalla`, `ITrasladosEnPantalla`, `ISucursalesEnPantalla`, `IRutasEnPantalla`) con texto y filtros; para reembolsos, resuelve el número de pedido a identificadores por `Pedidos`, pide a `Pagos` filtrados y añade el número a las filas, antes de paginar. Cada módulo amplía el filtro de sus listas y **autoriza él mismo** (`Pedidos`, `Devoluciones`, `Envios`, `Pagos`, `Reclamaciones`, `Identidad`, `Biblioteca`, `Catalogo`, `Carrito`, `Auditoria`). `Devoluciones` busca por título con las líneas de `Pedidos` (dependencia vigente) sin tope; `Identidad` audita en su caso de uso de la lista de usuarios la consulta de clientes (§6); `Biblioteca` resuelve el título sobre las ediciones propias del cliente, sin truncar. `Catalogo`: ISBN y texto único sobre título, autor y editorial en la tienda, y sugerencias del catálogo. Inventario: `Traslados` y `Ajustes` filtran por ediciones, número y sucursales; `Traslados` sugiere números. |
| **Infraestructura** | Condiciones de búsqueda con parámetros y comparación literal en cada esquema; cada módulo define su normalización con la función de la base ya compartida o la propia (no llama a la de otro esquema); índices de apoyo. El cliente de gestión del Inventario envía lo nuevo sin registrar su consulta. |
| **Api** | Inventario: parámetros y operación de §4 y su límite. |
| **Web** | Componente común y guion, ruta de sugerencias, límite propio y registro sin consulta. |
| **Despliegue** | `infra/nginx/nginx.conf`: registro de acceso sin la cadena de consulta ni referente y errores sin la línea de la solicitud en las rutas con búsqueda. |
| **Shared** | Parámetros y operación nuevos de §4. |

**Requisito previo (sin ciclos).** Hoy `Carrito` referencia dos contratos de `Web` (`ITextosLegales` e `IPreferenciaDeSucursal`) y `Web` pasa a usar contratos de módulos que dependen de `Carrito`. Antes de agregar esas flechas, `Carrito` declara sus propios puertos para ambas cosas y `Web` los implementa; lo hace el primer commit del carril E de `web-paneles-de-gestion` (`progress/ajustes-al-implementar.md`, sección 22). T05 fija con una prueba de arquitectura que `Carrito` no referencia a `Web` y declara en `docs/03` §1.1 las flechas de `Web`; si el cambio aún no estuviera, T05 lo hace primero.

## 3. Modelo de datos

Sin tablas ni columnas. Antes de cada consulta nueva, `EXPLAIN` con volumen sembrado; donde haga falta, índice de trigramas o por prefijo en la migración del módulo dueño, cada esquema crea su propia función sin tildes sobre `unaccent`, como la del Catálogo.

## 4. Contratos

**Inventario** (aditivo, en `docs/03-diseno-de-software/08-contratos-entre-servicios-v1.md` §6, §7 y §13; `ajustes.historial` lo da de alta `web-paneles-de-gestion`):

| Operación | Entrada nueva | Notas |
| :--- | :--- | :--- |
| `inventario.traslados.listar` | `edicionId` (hasta 50), `numero` (hasta 100 caracteres; comienzo de la forma visible «TR-0042» sin distinguir mayúsculas), `sucursalCoincidente` (hasta 20 códigos; coincide por origen o destino) | Los tres se combinan como «cualquiera de ellos» y el resultado se interseca con el alcance y con los filtros vigentes (estado, origen, destino). |
| `inventario.ajustes.historial` | `edicionId` (hasta 50) | Con `motivo`. |
| `inventario.traslados.sugerir-numeros` (**nueva**, `GET /traslados/sugerencias`, con token) | `numero` (de 3 a 100 caracteres, comparado igual) | Devuelve solo hasta 8 números visibles según el alcance de la lista. Tiene su propio límite de 20 por minuto y usuario y **no** cuenta para el límite general; el tope previo por origen se mantiene. |

**E-commerce** (raíz de cada módulo):

- Cada filtro de lista gana `Texto` y sus filtros de la tabla §5 de la spec. En las listas del Inventario el texto de título o ISBN se resuelve a lo sumo a 50 ediciones con el aviso de BUS-16, y el de sucursal a sus códigos con la lista pública (memoria de la aplicación). Ninguna lista del E-commerce trunca en silencio.
- Si hay texto y no resuelve ninguna edición, sucursal ni número, no se llama al Inventario y la lista muestra «sin coincidencias»; nunca se pide la lista sin criterio. En el inventario de la sucursal y de la administración el texto busca también por autor, como las demás búsquedas de ediciones.
- «Número» es el que la lista muestra: en envíos y devoluciones, `NumeroCorto`; en pedidos, el número del pedido; en traslados, el del Inventario; en reembolsos, el número del pedido, que pasa a mostrarse.
- Sugerencias: `GET /sugerencias?lista=<clave>&q=`. Se reserva primero el cupo, luego el módulo dueño comprueba el acceso a esa lista (un rechazo se registra) y se piden solo los tipos que admite; hasta 8; mínimo 3 caracteres comprobado en el servidor.
- Usuarios: búsqueda y paginación por `POST`, campo sin autocompletar del navegador, fuera de la lista de borradores, cursor opaco cifrado sin correo ni nombre legible.

## 5. Concurrencia, transacciones e idempotencia

Solo lecturas, salvo las escrituras que ya hace una consulta (REC-22, REC-29, BIB-12), que no cambian (BUS-25). El guion espera 300 ms sin pulsaciones antes de pedir sugerencias, cancela la petición anterior y deja de pedir tras un rechazo hasta la espera indicada.

## 6. Seguridad y alcance

- Alcance en la Aplicación de cada servicio; el texto solo filtra lo visible (BUS-14); un parámetro de alcance forzado se rechaza y registra una vez (BUS-24).
- Límite `sugerencias`: 20 por minuto, con una política por usuario y otra por origen sin sesión (incluido el origen desconocido, SEG-23) y respaldo local si el almacén de contadores no responde (SEG-26). Las rutas de sugerencias, por coincidencia exacta y no por prefijo, se evalúan contra esa política en lugar de SEG-05 y SEG-18 en ambos servicios; el tope previo por origen y el de Nginx siguen. Pruebas: 20 sugerencias no restan cupo general a un visitante ni a un usuario del personal en ninguno de los dos servicios, y el exceso responde y registra según SEG-07 y SEG-08.
- Sesión: la ruta de sugerencias es consulta automática (no renueva la inactividad). En una lista que exige sesión, una cookie vencida responde no autenticado con su evento, sin degradar a anónimo, sin redirigir y conservando lo que WEB-25 necesita; en el catálogo público se atiende como visitante.
- `Cache-Control: no-store` en búsquedas y sugerencias no públicas (BUS-26). El texto buscado no entra en registros ni métricas: registro de solicitudes de ambos servicios y del cliente saliente sin consulta, y Nginx según §2, con prueba sobre la configuración (BUS-23). Residual: el servicio de borde ve las direcciones; se anota en AM51.
- Sugerencias codificadas al pintarse; el guion no usa HTML sin codificar y respeta la política de contenido.
- Usuarios: clientes solo por correo exacto. La forma de correo es la de la regla de la spec §5: se evalúa en `Identidad` con la misma normalización del registro de cuentas (la que ya usa su lista de usuarios), sin los espacios de los extremos, y solo entonces se consultan clientes. El mismo caso de uso, en una unidad de trabajo, consulta y audita cada una de esas consultas (primera página, siguientes, con filtros y la lista que se vuelve a mostrar tras una acción o un error): actor, resultado exitoso con la clave de detalle declarada «coincidencia» (sí o no) y, si coincidió aunque el filtro la oculte, el identificador de la cuenta como objeto afectado de tipo usuario, para que AUD-19 lo anonimice (sin coincidencia no hay objeto); nunca el correo. Si no puede auditar, devuelve servicio no disponible sin ningún resultado, también del personal; un texto sin esa forma no consulta clientes ni audita (BUS-27, BUS-28). La web no decide ni audita. Acción nueva en el catálogo de `Auditoria`, en sus dos copias, que hoy son iguales. Amenaza AM51.

## 7. Pantallas

Las listas de la tabla §5 de la spec, con el componente común según `prototype/ui-v3/` y `docs/06-experiencia-de-usuario/`: campo con etiqueta, sugerencias como lista con teclado (patrón combobox), embudo con `<details>` que funciona sin guiones, contador de filtros, «Quitar filtros», número de resultados anunciado y estados vacíos.

## 8. Estrategia de pruebas

| Criterio | Tipo de prueba | Dónde |
| :--- | :--- | :--- |
| AC-BUS-27, AC-BUS-28 | Unitaria de Aplicación de `Identidad` e integración con PostgreSQL y auditoría caída | `tests/unit`, `tests/integration` |
| AC-BUS-03, AC-BUS-15, AC-BUS-20 | Unitaria de Dominio (texto en `Plataforma`, orden en `Web`) | `tests/unit/BabelHub.Ecommerce.UnitTests` (carpetas `Plataforma` y `Web`) |
| AC-BUS-01, AC-BUS-02, AC-BUS-11, AC-BUS-12, AC-BUS-14, AC-BUS-16, AC-BUS-17, AC-BUS-24, AC-BUS-25 | Unitaria de cada caso de uso e integración con PostgreSQL, una fila de la tabla cada una | `tests/unit`, `tests/integration` |
| AC-BUS-08, AC-BUS-19, AC-BUS-21, AC-BUS-22, AC-BUS-23, AC-BUS-26 | Integración de la Api web: alcance, límites, registros y cabeceras | `tests/integration` |
| AC-BUS-04 a AC-BUS-07, AC-BUS-09, AC-BUS-10, AC-BUS-13, AC-BUS-18 | E2E Playwright con y sin guiones, teclado, 375 px, ambos temas | `tests/e2e` (carpeta de cada área) |

Además: sugerencias con 2 caracteres, con 101 y nunca más de 8 resultados en peticiones directas; sesión vencida solo en listas que exigen sesión; la excepción del límite probada en ambos servicios, también para el personal en el Inventario; y el embudo de Auditoría conserva sus filtros sin campo de búsqueda ni sugerencias.

## 9. Riesgos

| Riesgo | Mitigación |
| :--- | :--- |
| R01. Toca muchas listas y se solapa con paneles, indicadores e identidad visual. | Empieza cuando los carriles de los tres estén fundidos; contratos primero y las listas por grupos. |
| R02. Búsquedas parciales costosas. | Texto mínimo para sugerir, topes, índices y comprobación de planes. |
| R03. Volumen de trabajo para la 0.1.4. | Cada grupo de listas queda funcionando por sí solo. |

## 10. Verificación contra AGENTS.md

- [x] Dominio sin dependencias externas.
- [x] Puertos en Aplicación; adaptadores solo en Infraestructura.
- [x] Sin referencias entre servicios; módulos solo por contrato público; dependencias nuevas de `Web` en `docs/03-diseno-de-software/04-modulos-y-contratos.md` §1.1.
- [x] Alcance por sucursal comprobado en la Aplicación.
- [x] Sin secretos ni archivos digitales en repositorio o base de datos.
