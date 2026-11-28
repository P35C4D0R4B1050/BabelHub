---
id: web-paneles-de-gestion
titulo: Pantallas de gestión de sucursal, traslados, sucursales y rutas
estado: InProgress
aprobado_por: Claude (delegado por Diego Amiquero)
aprobado_en: 2026-11-28
plan_aprobado_por: Claude (delegado por Diego Amiquero)
plan_aprobado_en: 2026-11-28
servicio: Transversal
prefijo: PNL
origen: [RF12, RF15, RF16, RF17, RNF01, RNF04, RNF05, RNF13, RNF23, RNF25, NN06, NN07, NN09]
calidad: [AC03, AC04, AC06]
depende: [web-base, identidad-seguridad, inventario-fuentes, inventario-seleccion-fuente, inventario-ajustes, inventario-traslados, ecommerce-catalogo, ecommerce-pedidos, transversal-seguridad, transversal-auditoria]
---

# Spec — Pantallas de gestión de sucursal, traslados, sucursales y rutas

> **Qué y por qué, nunca cómo.** Esta spec describe comportamiento observable. Pone en la interfaz web lo que el Inventario ya decide (`inventario-fuentes`, `inventario-ajustes`, `inventario-traslados`) sin cambiar sus reglas de stock, de ajuste o de traslado. Amplía solo las consultas listadas en la sección 2. Complementa a `web-base`: sus reglas de estados, errores, sesión, formularios, accesibilidad y formato siguen vigentes.

## 1. Propósito

Que el encargado atienda su sucursal (qué hay, qué falta y qué espera por él), que logística vea los traslados de toda la red y que la administración central gestione sucursales y rutas, sin pedir nada fuera de la aplicación (NN06, NN07, NN09).

## 2. Alcance

| Dentro | Fuera |
| :--- | :--- |
| Encargado: resumen con alertas, inventario de su sucursal, ajustes con historial y traslados entrantes, salientes y nueva solicitud. | Pedidos de recojo y devoluciones de la sucursal, que ya tienen pantalla (`ecommerce-pedidos`, `ecommerce-devoluciones`). |
| Logística: traslados de toda la red y registro de su guía. | Envíos a domicilio y sus guías (`ecommerce-envios`). |
| Administración central: sucursales (alta, edición, fuente de recepción), rutas, inventario y ajustes de cualquier sucursal y traslados. | Indicadores y descargas (spec de indicadores). El ingreso de mercadería, que ya tiene pantalla en el catálogo (`ecommerce-catalogo`). |
| Búsqueda por título, autor o ISBN y filtro por estado de stock del inventario. | Autocompletado y búsqueda en las demás tablas (spec de búsqueda en listas). |
| | Cerrar o desactivar una sucursal; cambiar reglas de stock, de ajuste o de traslado; evitar solicitudes de traslado repetidas (el contrato vigente las admite y se cancelan). |

**Ampliaciones de consultas del Inventario** (no cambian datos ni reglas): el encargado consulta los totales de su propia sucursal, hasta ahora solo de la administración (FUE-11), apoyado en FUE-08; unidades vendidas por edición; número visible de cada traslado (TR-0042); los filtros de las listas que piden PNL-06, PNL-12, PNL-14 y PNL-19; el historial de ajustes deja de entregar la nota a quien no es la administración central; y el rechazo por conteo informa además cuántos pedidos reservan. La interfaz agrega lecturas propias: cuántos pedidos de recojo hay por preparar, los números de pedido de PNL-28, el nombre del encargado de cada sucursal y la búsqueda de ediciones dadas de baja.

## 3. Requisitos (EARS)

| ID | Patrón | Requisito | Origen |
| :--- | :--- | :--- | :--- |
| PNL-01 | Evento | Cuando un encargado completa su ingreso con sus pasos obligatorios o abre la raíz de la gestión con la sesión iniciada, y no hay una pantalla guardada a la que volver, el sistema deberá llevarlo al resumen de su sucursal. | RNF13, NN06 |
| PNL-02 | Ubicuo | El sistema deberá ofrecer en el menú, además de lo que ya ofrece, Resumen, Inventario, Ajustes y Traslados al encargado; Traslados a logística; y Sucursales, Rutas y Traslados a la administración central, y ninguna de estas opciones a otro rol. | RNF05 |
| PNL-03 | No deseado | Si alguien abre una de estas pantallas o envía una de sus acciones sin que la tabla de permisos de la sección 5 se lo permita, entonces el sistema deberá rechazarlo en el servidor sin mostrar ni cambiar datos, sin revelar si el recurso existe, y registrarlo como un único acceso denegado según AUD-05. | RNF05, AC04 |
| PNL-04 | Evento | Cuando se abre el resumen de una sucursal, el sistema deberá mostrar sus totales de stock físico, reservado y vendible, sus unidades vendidas de los últimos 30 días, sus pedidos de recojo por preparar y sus traslados por atender, según las definiciones de la sección 5. | RF12, RF16 |
| PNL-05 | Ubicuo | El sistema deberá permitir al encargado consultar los totales de stock de su propia sucursal, sin el contacto de notificación, y rechazar los de cualquier otra. | RF12, RNF05 |
| PNL-06 | Evento | Cuando se abre el resumen de una sucursal, el sistema deberá listar como alertas los traslados que esperan su aprobación, los aprobados que esperan su despacho, los que van en tránsito hacia ella, los títulos sin stock vendible que aún tienen stock físico y los títulos con stock bajo, cada alerta con su título o número y un enlace a donde se atiende. | RF12, RF16 |
| PNL-27 | Ubicuo | El sistema deberá listar en el resumen hasta 20 alertas de cada tipo, indicar cuántas más hay y decir que no hay alertas cuando no hay ninguna. | RNF13 |
| PNL-07 | Evento | Cuando se consulta el inventario de una sucursal, el sistema deberá mostrar por cada edición impresa con registro de stock en ella su título, autor, ISBN, físico, reservado, vendible, unidades vendidas de los últimos 30 días y estado de stock, en páginas de 20 con un orden estable. | RF12 |
| PNL-08 | Evento | Cuando se busca en el inventario de una sucursal por título, autor o ISBN, o se filtra por estado de stock, el sistema deberá mostrar solo las ediciones impresas que cumplen ambos criterios, incluidas las dadas de baja que conserven registro de stock; y si el texto coincide con más de 50 ediciones, buscar en las primeras 50 coincidencias por título y avisar que se afine la búsqueda. | RF12 |
| PNL-09 | Ubicuo | El sistema deberá calcular las unidades vendidas de cada edición en una sucursal con las mismas reglas y la misma ventana que la cifra de la sucursal (FUE-21, FUE-22, SEL-46), de modo que la suma de sus ediciones sea esa cifra. | RF12 |
| PNL-10 | Evento | Cuando quien puede ajustar una sucursal envía un ajuste por merma o daño con una cantidad, o por corrección de conteo con el conteo real, y una nota opcional, el sistema deberá aplicarlo según las reglas de los ajustes y mostrar el físico anterior y el nuevo. | RF17 |
| PNL-11 | No deseado | Si el ajuste se rechaza por superar el vendible, quedar por debajo de lo reservado, no cambiar nada, una edición sin stock físico, un límite de uso o un dato inválido, entonces el sistema deberá mostrar el motivo sin perder lo escrito. | RF17, RNF13 |
| PNL-28 | No deseado | Si el conteo real es menor que lo reservado, entonces el sistema deberá indicar cuántos pedidos reservan esas unidades y mostrar de hasta 20 de ellos solo el número del pedido cuando existe y quien mira puede ver ese pedido, y «compra en curso u otro pedido» en los demás, sin contar como acceso denegado los que no puede ver. | RF17, RNF05 |
| PNL-12 | Evento | Cuando se consulta el historial de ajustes de una sucursal, el sistema deberá mostrar del más reciente al más antiguo fecha, título, motivo, usuario responsable, físico anterior y posterior, en páginas de 20, permitir filtrarlo por motivo y entregar la nota solo a la administración central. | RF17 |
| PNL-13 | Ubicuo | El sistema deberá mostrar como usuario responsable el mismo identificador de cuenta que muestra la gestión en la auditoría, «tú» cuando es quien mira y «usuario anonimizado» cuando el registro ya no lo conserva, sin nombre ni correo. | RF17, RNF23 |
| PNL-14 | Evento | Cuando el encargado consulta los traslados de su sucursal, el sistema deberá separarlos en entrantes y salientes, permitir filtrarlos por estado y listarlos del más reciente al más antiguo en páginas de 20. | RF16 |
| PNL-30 | Ubicuo | El sistema deberá mostrar de cada traslado número, título, cantidad, origen, destino, estado, fecha de solicitud, motivo, motivo de rechazo o cancelación, guía y, si está vinculado a un pedido, esa marca con su fecha estimada de llegada o «por confirmar». | RF16 |
| PNL-15 | Ubicuo | El sistema deberá ofrecer sobre cada traslado únicamente las acciones que su estado, su vínculo con un pedido y la tabla de permisos de la sección 5 permiten a quien mira, exigir un motivo para rechazar o cancelar, y mostrar el resultado de la acción. | RF16, RNF05 |
| PNL-16 | No deseado | Si una acción sobre un traslado ya no es posible porque su estado cambió o el stock no alcanza, entonces el sistema deberá explicarlo y mostrar el estado actual, sin aplicar nada a medias. | RF16, RNF01 |
| PNL-17 | Evento | Cuando el encargado o la administración central prepara una solicitud de traslado, el sistema deberá permitir elegir una edición impresa buscando por título o ISBN, ofrecer como origen solo las sucursales distintas del destino con stock vendible de ella, sin mostrar sus cantidades, fijar como destino la sucursal del encargado o permitir elegirlo a la administración central, y pedir cantidad y motivo. | RF15, RF16 |
| PNL-18 | No deseado | Si el mismo formulario de ajuste se envía más de una vez, entonces el sistema deberá tratarlo según AJU-22: comprobar primero el permiso, no aplicarlo dos veces, mostrar el resultado original si el contenido es el mismo, explicar el conflicto si cambió y, si agota la espera por el primero, decir servicio no disponible sin haber aplicado ese envío. | RF17, RNF01 |
| PNL-19 | Evento | Cuando logística o la administración central consulta los traslados de la red, el sistema deberá mostrar todos con los datos de PNL-30 y la paginación de PNL-14, permitir filtrarlos por estado, origen, destino y por los vinculados a un pedido que llevan más de 48 horas sin aprobarse, y permitir registrar la guía de los aprobados o en tránsito. | RF16 |
| PNL-20 | Evento | Cuando la administración central consulta las sucursales, el sistema deberá mostrar de cada una nombre, región, el nombre de su encargado activo o «sin encargado», totales de físico, reservado y vendible, unidades vendidas de los últimos 30 días y si es la fuente de recepción, además del total de la red y un enlace a su inventario, desde el que se llega a sus ajustes. | RF12 |
| PNL-21 | Evento | Cuando la administración central registra o edita una sucursal o designa la fuente de recepción, el sistema deberá aplicarlo según las reglas de las fuentes y mostrar el contacto de notificación solo a la administración central. | RF12, RNF05 |
| PNL-22 | Evento | Cuando la administración central consulta o define rutas, el sistema deberá mostrar las definidas con origen, destino y plazo en días y permitir registrar o cambiar el plazo entre dos sucursales. | RF15, RNF04 |
| PNL-29 | No deseado | Si el Inventario rechaza una solicitud de traslado, un motivo, una guía, una sucursal, una designación o una ruta por sus reglas, por un dato inválido o por un límite de uso, entonces el sistema deberá explicar el motivo sin perder lo escrito y sin decir cuánto stock tiene otra sucursal. | RF16, RF12, RNF13 |
| PNL-23 | No deseado | Si el Inventario, Pedidos, el Catálogo o la consulta de los encargados no responden, entonces el sistema deberá mostrar como no disponible solo lo que dependa de ellos, sin cifras inventadas, en cero o guardadas de antes y sin decir «sin encargado» o «sin coincidencias», conservando lo que sí respondió. | RNF13, AC03 |
| PNL-24 | No deseado | Si no se sabe si una acción de escritura se aplicó porque la respuesta no llegó, entonces el sistema deberá decirlo, no presentarla como hecha ni como fallida e indicar dónde comprobarlo antes de repetirla. | RNF13, RNF01 |
| PNL-25 | Ubicuo | El sistema deberá permitir consultar, buscar, filtrar, paginar y ejecutar todas las acciones de estas pantallas sin que el navegador ejecute guiones, y usarlas con teclado y en un teléfono de 375 píxeles de ancho según WCAG 2.2 nivel AA. | RNF13, RNF25, RC01 |
| PNL-26 | Ubicuo | El sistema deberá no mostrar en estas pantallas datos de la cuenta de ningún cliente, advertir junto a las notas y motivos que no se escriban datos de clientes, no escribir en direcciones, errores ni registros técnicos las notas, los motivos, las guías, el contacto de notificación ni el nombre del personal, y no conservar el contacto en la interfaz, tampoco al vencer la sesión. | RNF23, AC04 |

## 4. Criterios de aceptación

| ID | Cubre | Escenario |
| :--- | :--- | :--- |
| AC-PNL-01 | PNL-01 | **Dado** un encargado de Ayacucho, **cuando** completa su ingreso en la gestión o abre su raíz con la sesión iniciada, **entonces** ve el resumen de Ayacucho; y **dado** uno con el segundo factor o los textos legales pendientes, primero va a ese paso y al completarlo, sin pantalla guardada, ve el resumen. |
| AC-PNL-02 | PNL-02 | **Dado** un encargado, una persona de logística, la administración central y un cliente, **cuando** cada uno mira el menú, **entonces** ven las opciones nuevas que PNL-02 les asigna y ninguna de las de otro rol. |
| AC-PNL-03 | PNL-03 | **Dado** cada rol, un visitante, un encargado sin sucursal y un encargado de Ayacucho, **cuando** se piden las pantallas y se envían directamente las acciones que la tabla de la sección 5 no les permite (otra sucursal; aprobar o despachar como destino; recibir como origen; actuar sobre un traslado entre terceros; un destino forjado; logística aprobando o ajustando; un no administrador guardando sucursales o rutas), **entonces** nada se muestra ni cambia, la respuesta no revela si existe, queda un solo acceso denegado por intento y el visitante es llevado al ingreso. |
| AC-PNL-04 | PNL-04 | **Dado** Ayacucho con físico 20, reservado 3 y 5 vendidas; seis pedidos de recojo con una línea suya cada uno en los estados confirmada sin traslado, recibida, en preparación, en tránsito, lista y entregada; un traslado solicitado y otro aprobado desde Ayacucho, uno en tránsito hacia ella y uno recibido, **cuando** su encargado abre el resumen, **entonces** ve 20, 3, 17, 5, 3 pedidos por preparar y 3 traslados por atender. |
| AC-PNL-05 | PNL-05 | **Dado** un encargado de Ayacucho, **cuando** se piden los totales de Ayacucho, **entonces** los recibe sin contacto de notificación; y los de Cusco se rechazan como acceso denegado, mientras la administración recibe cualquiera con su contacto. |
| AC-PNL-06 | PNL-06, PNL-27 | **Dado** una sucursal con un traslado por aprobar, uno por despachar, uno en tránsito hacia ella, un título con físico 2 y reservado 2, otro con vendible 1 y otro con físico 0, **cuando** se abre el resumen, **entonces** hay una alerta con su enlace por cada uno salvo el de físico 0; **dado** 23 títulos con stock bajo, se listan 20 y se dice que hay 3 más; y **dado** una sucursal sin ninguno, se dice que no hay alertas. |
| AC-PNL-07 | PNL-07 | **Dado** 25 ediciones impresas con stock en Ayacucho, una desconocida para el catálogo, **cuando** su encargado abre el inventario y pasa de página, **entonces** ve 20 y 5 sin repetir ni omitir, con las columnas de PNL-07, la desconocida como «título no disponible» con un identificador que la distingue, y ninguna digital. |
| AC-PNL-08 | PNL-08 | **Dado** el inventario de Ayacucho, **cuando** se busca «Catedral», un autor y un ISBN, y se combina con «stock bajo», **entonces** solo aparecen las coincidencias que cumplen ambos, también una dada de baja con stock; y **dado** un texto con 60 coincidencias, se avisa que se afine la búsqueda. |
| AC-PNL-09 | PNL-09 | **Dado** en Ayacucho una edición con un pedido pagado de 3 unidades y otro anulado de 2, otra con un pedido de 4 del que se devolvió 1, y un pedido con una edición repartida entre dos sucursales, **cuando** se consultan las unidades por edición, **entonces** la primera es 3, la segunda 3, la repartida cumple SEL-46 y la suma es la cifra de la sucursal. |
| AC-PNL-10 | PNL-10 | **Dado** una edición con físico 9 y reservado 1, **cuando** el encargado registra una merma de 2 con nota, **entonces** ve 9 → 7; **cuando** registra un conteo real de 8, ve 7 → 8; y la administración puede hacer lo mismo en cualquier sucursal. |
| AC-PNL-11 | PNL-11 | **Dado** físico 5 y reservado 5, **cuando** se envía una merma de 1, un conteo de 5, un conteo de 4 y uno por encima del límite por hora, **entonces** cada rechazo muestra su motivo conservando lo escrito y nada cambia. |
| AC-PNL-28 | PNL-28 | **Dado** unidades reservadas por 22 pedidos, entre ellos uno de recojo de la sucursal, una compra aún sin pedido y uno que el encargado no puede ver, **cuando** el encargado envía un conteo menor, **entonces** se dice que son 22, se muestran hasta 20, con número solo los que puede ver y «compra en curso u otro pedido» los demás, sin datos de clientes y sin ningún acceso denegado registrado; y con Pedidos caído se dice solo cuántos son. |
| AC-PNL-12 | PNL-12 | **Dado** 25 ajustes de Ayacucho de varios motivos, **cuando** el encargado y la administración consultan el historial y filtran por merma, **entonces** se ven del más reciente al más antiguo, 20 por página, con las columnas de PNL-12, solo las mermas al filtrar, y la nota llega a la administración y no figura en lo que se entrega al encargado. |
| AC-PNL-13 | PNL-13 | **Dado** ajustes hechos por quien mira, por otra persona y uno anonimizado, **cuando** se ve el historial, **entonces** aparecen «tú», el identificador de cuenta de la otra y «usuario anonimizado», sin nombres ni correos. |
| AC-PNL-14 | PNL-14, PNL-30 | **Dado** traslados hacia y desde Ayacucho, uno vinculado sin ruta y uno entre Lima y Cusco, **cuando** su encargado abre los traslados y filtra por estado, **entonces** ve separados entrantes y salientes con los datos de PNL-30 y su número TR, «por confirmar» en el vinculado sin ruta, sin fecha estimada en los no vinculados, y nunca el de Lima a Cusco. |
| AC-PNL-15 | PNL-15 | **Dado** un traslado solicitado y otro aprobado desde Ayacucho, uno en tránsito hacia Ayacucho y uno solicitado vinculado a un pedido, **cuando** los miran su encargado, logística y la administración, **entonces** cada quien ve solo las acciones de la tabla de la sección 5 para ese estado (la administración, también las de origen y destino), logística solo la guía, el vinculado no ofrece rechazar ni cancelar, y rechazar o cancelar sin motivo se rechaza. |
| AC-PNL-16 | PNL-16 | **Dado** un traslado que otra persona canceló, **cuando** el encargado intenta despacharlo desde una pantalla ya abierta, **entonces** ve que su estado cambió y el estado actual, y el stock no cambia; y un despacho sin stock suficiente lo explica y lo deja aprobado. |
| AC-PNL-17 | PNL-17 | **Dado** una edición con vendible en Lima, Cusco y Ayacucho, **cuando** el encargado de Ayacucho prepara la solicitud, **entonces** busca el libro por título o ISBN, solo puede elegir Lima o Cusco sin ver cuánto tienen, el destino es Ayacucho y, al enviarla, aparece como entrante solicitada; la administración elige el destino. |
| AC-PNL-18 | PNL-18 | **Dado** un formulario de ajuste, **cuando** se envía dos veces, también a la vez, luego con otra cantidad y la misma identidad, y una vez con el primero retenido más allá de la espera, **entonces** hay un solo ajuste, el reenvío igual muestra su resultado, el cambiado explica el conflicto, el que agota la espera dice servicio no disponible sin aplicar nada y quien perdió el permiso recibe sin permiso sin ver el resultado. |
| AC-PNL-19 | PNL-19 | **Dado** traslados de toda la red, uno vinculado solicitado hace 50 horas, **cuando** logística los filtra por estado, origen, destino y demorados y registra una guía en uno aprobado, **entonces** ve solo los que cumplen, de 20 en 20, el demorado entre ellos, y la guía queda sin cambiar el estado. |
| AC-PNL-20 | PNL-20 | **Dado** seis sucursales, una sin encargado activo, **cuando** la administración abre Sucursales, **entonces** ve de cada una los datos de PNL-20, «sin encargado» en esa, la fuente de recepción marcada, un total de la red igual a la suma y desde cada una llega a su inventario y sus ajustes. |
| AC-PNL-21 | PNL-21 | **Dado** la administración, **cuando** registra una sucursal, edita su contacto y designa la recepción, **entonces** los cambios se aplican y se ven; y ningún otro rol ni otra pantalla muestra el contacto. |
| AC-PNL-22 | PNL-22 | **Dado** la administración, **cuando** define una ruta de Cusco a Ayacucho de 2 días y la cambia a 3, **entonces** ve 2 y luego 3; y una sucursal recién registrada aparece para elegirla en rutas, filtros y orígenes. |
| AC-PNL-29 | PNL-29 | **Dado** una solicitud con cantidad 0, otra mayor que el vendible del origen, una por encima del límite por hora, una guía vacía, un código de sucursal repetido y una ruta con plazo 0 y otra de Lima a Lima, **cuando** se envían, **entonces** cada una se explica conservando lo escrito, nada cambia y ningún mensaje dice cuánto tiene el origen. |
| AC-PNL-23 | PNL-23 | **Dado** el Inventario, Pedidos, el Catálogo o la consulta de los encargados caídos, cada uno por separado, **cuando** se abren el resumen, el inventario, los traslados y las sucursales, **entonces** solo lo que depende del caído dice no disponible, sin ceros, «sin encargado» ni «sin coincidencias», y lo demás se ve. |
| AC-PNL-24 | PNL-24 | **Dado** un despacho, un ajuste, una solicitud de traslado y una ruta cuya respuesta se pierde, **cuando** se muestra el resultado, **entonces** dice que no se pudo confirmar y dónde comprobarlo antes de repetir. |
| AC-PNL-25 | PNL-25 | **Dado** las pantallas nuevas sin guiones, con teclado y a 375 píxeles, **cuando** se recorren consultar, buscar, filtrar, paginar y cada acción, **entonces** todo se completa, sin desplazamiento horizontal de la página y sin incumplimientos críticos ni serios en la revisión automática de accesibilidad en ambos temas. |
| AC-PNL-26 | PNL-26 | **Dado** pedidos de clientes, una nota, un motivo, una guía, un contacto de notificación y un nombre de encargado con valores únicos sembrados, **cuando** se recorren las pantallas, se provocan errores y se revisan direcciones y registros, **entonces** no aparece ningún dato de la cuenta de un cliente, junto a notas y motivos se lee la advertencia, ninguno de los valores está en direcciones, errores ni registros técnicos y, al vencer la sesión editando una sucursal, el contacto no se conserva. |

## 5. Reglas e invariantes

**Tabla de permisos** (todo lo no listado se rechaza; el alcance se comprueba en la lógica de cada servicio, AGENTS.md §5):

| Pantalla o acción | Encargado (su sucursal) | Logística | Administración central |
| :--- | :--- | :--- | :--- |
| Resumen | Sí | No | No |
| Inventario, ajustes e historial | Sí | No | Cualquier sucursal (AJU-15) |
| Traslados de la sucursal | Los que la tienen como origen o destino | No | No |
| Traslados de la red | No | Consultar | Consultar |
| Solicitar traslado | Con su sucursal como destino | No | Cualquier destino |
| Aprobar, rechazar, cancelar y despachar | Donde su sucursal es el origen | No | Cualquiera |
| Recibir | Donde su sucursal es el destino | No | Sí |
| Registrar la guía | No | Sí | Sí |
| Sucursales, recepción y rutas | No | No | Sí |

- Las reglas de TRA-09, TRA-16 y TRA-18 mandan; la tabla las resume. El estado y el vínculo no son permisos: un traslado vinculado no ofrece rechazar ni cancelar a nadie (se detiene anulando el pedido) y quien lo intente recibe el rechazo de negocio, no un acceso denegado.
- Las alertas de traslados van de la más antigua a la más reciente y enlazan a la lista de traslados; las de stock siguen el orden del inventario y enlazan al inventario filtrado.
- La elección de libro para un traslado incluye las ediciones dadas de baja que tengan stock vendible.
- **Pedidos de recojo por preparar:** pedidos de recojo con al menos una línea de la sucursal confirmada sin traslado pendiente, recibida en la sucursal o en preparación (PED-02, PED-19).
- **Traslados por atender:** los solicitados y los aprobados con la sucursal como origen más los que van en tránsito hacia ella.
- «Stock bajo» y «sin stock» son los estados de FUE-18. El número de un traslado es el correlativo que ya asigna el Inventario (TR-0042).
- Los límites por hora de ajustes y de solicitudes de traslado (SEG-30) y la protección de los formularios (WEB-05) siguen vigentes.
- Lo escrito en estos formularios al vencer la sesión se conserva según WEB-25, ligado a quien lo escribió, y queda en el inventario de datos personales. Excepción: el contacto de notificación no se conserva, porque el E-commerce no lo persiste (contratos entre servicios v1).
- Toda operación de escritura sigue auditándose donde ya lo exigen sus specs; estas pantallas no agregan acciones auditables.

## 6. Casos límite y errores

- Un encargado sin sucursal asignada ve sin permiso en las pantallas de sucursal.
- Una sucursal nueva aparece en Sucursales, Rutas, filtros y orígenes sin cambios de código (RNF04).
- Un encargado que deja de serlo o cambia de sucursal pierde el acceso según WEB-32.
- Si Identidad no responde a la comprobación de cada pantalla, rige WEB-45: no se muestra ninguna.
- Si el Catálogo no responde, las tablas siguen mostrando las cifras con «título no disponible» y la búsqueda por texto y la elección de libro dicen no disponible.

## 7. Preguntas abiertas

- [x] ¿Qué pantallas entran en la 0.1.4? Resuelto el 2026-11-28 por la persona responsable (DD-177): encargado (resumen, inventario, ajustes, traslados), traslados para logística y sucursales y rutas para la administración.
- [x] ¿Ve quien solicita un traslado cuánto tiene cada origen? Resuelto por `inventario-traslados` (TRA-02 y su plan aprobado): solo código y nombre, sin cantidades.
- [x] ¿Cómo se identifica al responsable de un ajuste? Sin decisión nueva: AJU-17 exige mostrar el usuario y se muestra su identificador de cuenta, sin nombre; la nota queda solo para la administración, como fija el inventario de datos personales.
