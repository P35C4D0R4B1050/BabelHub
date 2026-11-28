---
id: web-busqueda-en-listas
titulo: Búsqueda con autocompletado y filtros en las tablas y listas
estado: InProgress
aprobado_por: Claude (delegado por Diego Amiquero)
aprobado_en: 2026-11-28
plan_aprobado_por: Claude (delegado por Diego Amiquero)
plan_aprobado_en: 2026-11-28
servicio: Transversal
prefijo: BUS
origen: [RF19, RNF05, RNF08, RNF13, RNF15, RNF17, RNF23, RNF25, RC01, NN03, NN06, NN08]
calidad: [AC03, AC04, AC06]
depende: [web-base, web-paneles-de-gestion, ecommerce-carrito-checkout, ecommerce-catalogo, ecommerce-pedidos, ecommerce-envios, ecommerce-devoluciones, ecommerce-pagos, ecommerce-libro-reclamaciones, ecommerce-biblioteca-digital, identidad-seguridad, inventario-fuentes, inventario-ajustes, inventario-traslados, transversal-auditoria, transversal-seguridad]
---

# Spec — Búsqueda con autocompletado y filtros en las tablas y listas

> **Qué y por qué, nunca cómo.** Esta spec describe comportamiento observable. Agrega la misma forma de buscar y filtrar a las listas que ya existen, sin cambiar qué datos ve cada persona, qué puede hacer con ellos ni qué se audita al consultarlos, salvo la búsqueda de BUS-27.

## 1. Propósito

Que cualquier persona encuentre en una lista lo que busca sin recorrer páginas, tanto en la tienda como en la gestión, y de la misma manera en todas.

## 2. Alcance

| Dentro | Fuera |
| :--- | :--- |
| Campo de búsqueda, sugerencias mientras se escribe y filtros en las listas de la tabla de la sección 5. | Búsqueda global entre listas, búsquedas recientes o guardadas, ordenar por columna y filtros por fecha nuevos. |
| Búsqueda por nombre o correo en Usuarios, solo para la administración central. | Cambiar los filtros de la auditoría (WEB-30) o buscar por datos personales en cualquier otra lista. |
| | Las tablas que no son listas de registros: líneas del carrito, del checkout y del detalle de un pedido, disponibilidad de la ficha y cifras de los indicadores. |

## 3. Requisitos (EARS)

| ID | Patrón | Requisito | Origen |
| :--- | :--- | :--- | :--- |
| BUS-01 | Ubicuo | El sistema deberá ofrecer en cada lista de la tabla de la sección 5 la búsqueda por los datos y los filtros que esa tabla le asigna, con un mismo diseño. | RNF13 |
| BUS-19 | Ubicuo | El sistema deberá entregar la búsqueda, los filtros y las sugerencias de una lista solo a quien puede ver esa lista, comprobado en la lógica de cada servicio, y rechazar y registrar como acceso denegado a los demás. | RNF05, AC04 |
| BUS-02 | Evento | Cuando una persona busca o filtra, el sistema deberá aplicar el texto y todos los filtros elegidos a la vez sobre la lista completa que esa persona puede ver, no solo sobre la página mostrada. | RNF13 |
| BUS-03 | Ubicuo | El sistema deberá encontrar los textos de título, autor, editorial, sucursal y nombre por una parte de ellos sin distinguir mayúsculas ni tildes, los ISBN por su comienzo ignorando guiones y espacios, y los números por su comienzo sin distinguir mayúsculas. | RNF13 |
| BUS-20 | Ubicuo | El sistema deberá tratar todo carácter escrito en una búsqueda como texto literal, nunca como parte de una orden o de un patrón. | AC04 |
| BUS-04 | Ubicuo | El sistema deberá reunir los filtros de cada lista en un botón con icono de embudo y su nombre que despliega la lista de opciones, indica cuántos filtros están aplicados y permite quitarlos todos. | RNF13, RNF25 |
| BUS-05 | Ubicuo | El sistema deberá conservar el texto buscado y los filtros al cambiar de página, recargar o volver atrás, salvo lo que BUS-13 exceptúa en Usuarios, y empezar en la primera página cuando cambian. | RNF13 |
| BUS-06 | No deseado | Si una búsqueda o un filtro no encuentra nada, entonces el sistema deberá decirlo de forma distinta a una lista vacía y ofrecer quitar la búsqueda y los filtros. | RNF13 |
| BUS-07 | Estado | Mientras el navegador ejecuta los guiones de la página y la persona escribe 3 o más caracteres en la búsqueda de una lista con sugerencias, el sistema deberá ofrecer, tras una pausa al escribir y sin pedirlas por cada pulsación, hasta 8 sugerencias elegibles con teclado o puntero, primero las que empiezan por lo escrito, y buscar la elegida. | RNF13, RNF25 |
| BUS-08 | Ubicuo | El sistema deberá sugerir solo datos de los tipos por los que busca esa lista entre títulos, autores, ISBN, sucursales y números de pedido, traslado o devolución, tomando los tres primeros del catálogo (en la tienda, solo de obras publicadas) y las sucursales de su lista pública, y nunca datos de personas. | RNF23, RNF05 |
| BUS-21 | Ubicuo | El sistema deberá sugerir un número de pedido, traslado o devolución solo si quien escribe puede verlo en esa lista, con el mismo alcance por rol, dueño y sucursal. | RNF05, RNF23 |
| BUS-09 | No deseado | Si el navegador no ejecuta los guiones de la página, entonces el sistema deberá permitir buscar, filtrar, quitar filtros y paginar enviando el formulario, sin mostrar controles que no funcionen. | RNF13 |
| BUS-10 | No deseado | Si las sugerencias fallan o se rechazan por el límite de BUS-22, entonces el sistema deberá dejar de pedirlas hasta que pase la espera, sin mostrar un error, conservando lo escrito y con la búsqueda disponible. | RNF13, RNF17 |
| BUS-22 | Estado | Mientras una misma persona o, sin sesión, un mismo origen supera 20 peticiones de sugerencias en una ventana deslizante de un minuto, el sistema deberá rechazar las siguientes peticiones de sugerencias, con la respuesta y el registro de límite excedido (SEG-07, SEG-08), contando esas peticiones solo para este límite y no para los generales, como excepción a SEG-05 y SEG-18. | RNF17, AC04 |
| BUS-11 | Ubicuo | El sistema deberá buscar solo por los datos que la tabla de la sección 5 asigna a cada lista, y por nombre o correo únicamente en Usuarios y para la administración central. | RNF23 |
| BUS-12 | Evento | Cuando la administración central busca en Usuarios, el sistema deberá encontrar las cuentas del personal por una parte de su nombre o de su correo y las cuentas de cliente solo por su correo exacto, sin que ningún filtro, búsqueda vacía o paginación liste ni cuente clientes. | RF19, RNF23 |
| BUS-13 | Ubicuo | El sistema deberá llevar un nombre o correo buscado en Usuarios solo dentro del propio formulario al paginar o filtrar, sin guardarlo en el servidor, tampoco al vencer la sesión como excepción a WEB-25, sin ponerlo en la dirección, los marcadores de página, los registros o las sugerencias del navegador y sin poner ningún correo en la dirección al paginar esa lista. | RNF23, RNF15 |
| BUS-27 | Evento | Cuando la administración central busca en Usuarios con un correo como texto (sección 5), el sistema deberá registrar en la auditoría, en la misma operación, quién buscó y qué cuenta de cliente coincidió, aunque los filtros la oculten, o que no coincidió ninguna, sin guardar el correo. | RNF08, RNF23 |
| BUS-28 | No deseado | Si no puede registrar esa búsqueda, entonces el sistema deberá responder que el servicio no está disponible, sin mostrar ninguna cuenta ni decir si existe. | RNF08, AC04 |
| BUS-26 | Ubicuo | El sistema deberá prohibir que se guarden en caché las respuestas de búsquedas y sugerencias de listas que no sean públicas. | RNF23, RNF15 |
| BUS-23 | Ubicuo | El sistema deberá no escribir el texto de ninguna búsqueda ni de sus sugerencias en registros técnicos, de auditoría o de seguridad. | RNF23 |
| BUS-14 | No deseado | Si un texto buscado solo coincide con datos que quien busca no puede ver, entonces el sistema deberá responder como cuando no hay coincidencias, sin registrar un acceso denegado y sin comparar con líneas o registros fuera de su alcance. | RNF05, AC04 |
| BUS-24 | No deseado | Si un filtro o parámetro fuerza una sucursal, una cuenta o una lista fuera del alcance de quien busca, entonces el sistema deberá rechazarlo y registrarlo como acceso denegado según AUD-05. | RNF05, AC04 |
| BUS-15 | No deseado | Si el texto buscado supera 100 caracteres, 254 en Usuarios, o un filtro trae un valor que no existe en la lista, entonces el sistema deberá explicarlo sin buscar y sin repetir el valor rechazado. | RNF13, AC04 |
| BUS-16 | No deseado | Si en una lista del Inventario un texto de título, autor o ISBN coincide con más de 50 ediciones, entonces el sistema deberá buscar con las primeras 50 coincidencias por título y avisar que se afine la búsqueda. | RNF13 |
| BUS-17 | No deseado | Si un servicio necesario para buscar no responde, entonces el sistema deberá mostrar servicio no disponible, no un resultado vacío ni parcial presentado como completo, salvo en el catálogo de la tienda, que sigue CAT-12. | RNF13, AC03 |
| BUS-25 | Ubicuo | El sistema deberá cumplir al buscar, filtrar o paginar las mismas reglas de auditoría y de registro de consultas que cumple la lista al consultarse (BIB-12, AUD-21, REC-22, REC-29), fallando igual si no puede cumplirlas. | RNF08 |
| BUS-18 | Ubicuo | El sistema deberá permitir usar la búsqueda, las sugerencias y los filtros con teclado y lector de pantalla y en un teléfono de 375 píxeles de ancho según WCAG 2.2 nivel AA, anunciando cuántos resultados hay. | RNF25, RC01 |

## 4. Criterios de aceptación

| ID | Cubre | Escenario |
| :--- | :--- | :--- |
| AC-BUS-01 | BUS-01 | **Dado** cada fila de la tabla de la sección 5 y una persona con su rol, **cuando** busca por cada dato y usa cada filtro de la fila con registros sembrados que coinciden y que no, **entonces** ve solo los que coinciden. |
| AC-BUS-19 | BUS-19 | **Dado** un visitante, un cliente, un encargado y logística, **cuando** piden por dirección directa la búsqueda o las sugerencias de una lista que no pueden ver, también las de gestión, **entonces** no reciben datos ni sugerencias y cada intento queda como acceso denegado. |
| AC-BUS-02 | BUS-02 | **Dado** 45 pedidos de los que uno que coincide está en la tercera página, **cuando** se busca su título y se filtra por su estado, **entonces** aparece en la primera página y ninguno que no cumpla ambos. |
| AC-BUS-03 | BUS-03 | **Dado** «Conversación en La Catedral» con ISBN 978-612-00-0000-0 y un pedido con número A1B2C3D4E5, **cuando** se busca «conversacion», «catedral», «978612», «9786120000» y «a1b2», **entonces** cada búsqueda lo encuentra, y «b2c3» no encuentra el pedido. |
| AC-BUS-20 | BUS-20 | **Dado** registros con comillas, signos de porcentaje, guiones bajos y asteriscos en el título, **cuando** se buscan esos caracteres solos y combinados, **entonces** solo coinciden literalmente y no hay errores. |
| AC-BUS-04 | BUS-04 | **Dado** una lista con dos filtros aplicados, **cuando** se abre el embudo, **entonces** muestra sus opciones, dice que hay 2 aplicados y al quitar todos vuelve la lista completa. |
| AC-BUS-05 | BUS-05 | **Dado** una búsqueda de pedidos con filtros en la página 3, **cuando** se cambia de página, se recarga y se vuelve atrás, **entonces** se conservan; y al cambiar el texto o un filtro se muestra la página 1. |
| AC-BUS-06 | BUS-06 | **Dado** una lista con registros, **cuando** se busca algo inexistente, **entonces** se dice que no hay coincidencias con la acción de quitar la búsqueda; y una lista sin registros muestra su estado vacío de siempre. |
| AC-BUS-07 | BUS-07 | **Dado** guiones activos, **cuando** se escriben 2 caracteres, luego 3 con una pausa y luego varios seguidos, **entonces** con 2 no hay sugerencias, con 3 hay hasta 8, primero las que empiezan por lo escrito, se recorren con las flechas y se eligen con Intro buscando la elegida, y escribir seguido no pide una por cada letra. |
| AC-BUS-08 | BUS-08 | **Dado** clientes, usuarios y una obra dada de baja, **cuando** se piden sugerencias en la tienda, en Mi biblioteca, en Envíos y en la gestión, **entonces** ninguna contiene datos de personas, Mi biblioteca sugiere solo títulos, Envíos solo números y sucursales, la tienda no sugiere la obra dada de baja y la gestión sí. |
| AC-BUS-21 | BUS-21 | **Dado** pedidos, traslados y devoluciones de dos clientes y dos sucursales, **cuando** cada rol escribe el comienzo de números propios y ajenos, **entonces** solo se le sugieren los que ya ve en esa lista, y las listas que no buscan por número no sugieren ninguno. |
| AC-BUS-09 | BUS-09 | **Dado** el navegador sin guiones, **cuando** se busca, filtra, quita filtros y pagina en cada lista, **entonces** funciona y no hay controles de sugerencias. |
| AC-BUS-10 | BUS-10 | **Dado** las sugerencias que fallan o se rechazan por límite, **cuando** se sigue escribiendo, **entonces** no aparece un error ni se piden hasta pasada la espera, lo escrito se conserva y enviar la búsqueda funciona; y con la sesión vencida la petición se rechaza según AUD-05, no renueva la sesión, no se repite y la siguiente acción sigue WEB-25. |
| AC-BUS-22 | BUS-22 | **Dado** un visitante y un cliente que hacen 20 peticiones de sugerencias en un minuto, **cuando** hacen la 21 y luego navegan y buscan hasta su límite general, **entonces** la 21 se rechaza y las demás solicitudes se atienden sin que las 20 sugerencias les resten cupo. |
| AC-BUS-11 | BUS-11 | **Dado** un cliente con nombre y correo sembrados que tiene pedidos, devoluciones, hojas y solicitudes, **cuando** la administración busca su nombre y su correo en cada lista distinta de Usuarios, **entonces** no encuentra nada por ellos; y logística y un encargado no pueden abrir Usuarios. |
| AC-BUS-12 | BUS-12 | **Dado** una persona del personal «Ana Quispe» y un cliente «Ana Rojas», **cuando** la administración busca «quis», «Ana», «Rojas», una parte del correo del cliente y su correo exacto, y filtra por rol, estado y sucursal sin texto y paginando, **entonces** el personal aparece por su nombre o parte de su correo, el cliente solo con su correo exacto y ningún filtro ni página lista o cuenta clientes. |
| AC-BUS-13 | BUS-13 | **Dado** una búsqueda por nombre y otra por correo con más de una página, **cuando** se pagina y filtra, vence la sesión, se abre de nuevo la pantalla por su dirección y se revisan direcciones, datos guardados, registros y campo, **entonces** al paginar y filtrar se conserva, al abrir de nuevo o tras la sesión vencida no hay texto ni resultado filtrado por él, no está en ninguno de esos lugares y ninguna dirección de esa lista lleva un correo; reenviar el formulario por decisión de la persona cuenta como una búsqueda nueva. |
| AC-BUS-27 | BUS-27 | **Dado** la administración central, **cuando** busca por el correo exacto de un cliente, pagina esa búsqueda, la filtra ocultando esa cuenta, vuelve a ver la lista tras una acción o un error, busca un correo que no existe y el correo completo de una persona del personal, y busca por parte de un nombre, **entonces** cada consulta con un correo queda auditada con quién buscó y el identificador del cliente que coincidió o que no coincidió ninguno, la búsqueda por nombre no deja registro y ningún registro contiene el correo. |
| AC-BUS-28 | BUS-28 | **Dado** la auditoría caída, **cuando** se busca por el correo de un cliente existente, de uno inexistente y de una persona del personal, y después por parte de un nombre, **entonces** las tres primeras respuestas son la misma, de servicio no disponible, sin mostrar ninguna cuenta, y la búsqueda por nombre sigue funcionando. |
| AC-BUS-26 | BUS-26 | **Dado** una búsqueda y unas sugerencias de gestión y otras de la cuenta de un cliente, **cuando** se revisan sus cabeceras, **entonces** prohíben guardarse en caché. |
| AC-BUS-23 | BUS-23 | **Dado** textos con valores únicos buscados y sugeridos en varias listas, **cuando** se revisan los registros técnicos, de auditoría y de seguridad, **entonces** no aparecen. |
| AC-BUS-14 | BUS-14 | **Dado** un encargado de Ayacucho y un cliente, **cuando** escriben el número de un pedido ajeno o un título que solo está en líneas de otra sucursal de un pedido compartido, **entonces** ven «sin coincidencias» y no queda acceso denegado. |
| AC-BUS-24 | BUS-24 | **Dado** un encargado de Ayacucho y un cliente, **cuando** fuerzan en el filtro otra sucursal u otra cuenta, **entonces** se rechaza sin datos y queda un acceso denegado. |
| AC-BUS-15 | BUS-15 | **Dado** un texto de 101 caracteres, un correo de 120 en Usuarios y un estado inexistente, **cuando** se envían, **entonces** el primero y el estado se explican sin buscar y sin repetir el valor, y el correo se busca. |
| AC-BUS-16 | BUS-16 | **Dado** 60 ediciones que coinciden con un título y 60 con un autor, **cuando** se busca por título en traslados y por autor en el inventario, **entonces** se busca con las primeras 50 por título y se avisa. |
| AC-BUS-17 | BUS-17 | **Dado** el Inventario caído, **cuando** se busca en traslados, en ajustes y en el catálogo de la tienda, **entonces** las dos primeras dicen servicio no disponible y no «sin coincidencias», y el catálogo sigue como dice CAT-12. |
| AC-BUS-25 | BUS-25 | **Dado** la biblioteca de un cliente y Mis hojas, **cuando** se busca, filtra y pagina, **entonces** queda lo que BIB-12, AUD-21, REC-22 y REC-29 exigen en cada consulta; y con la auditoría caída cada lista se comporta igual que al consultarla sin buscar. |
| AC-BUS-18 | BUS-18 | **Dado** las listas en ambos temas, con teclado, lector de pantalla simulado y 375 píxeles, **cuando** se busca y filtra, **entonces** no hay incumplimientos críticos ni serios, el foco es visible, no hay desplazamiento horizontal de la página y el número de resultados se anuncia. |

## 5. Reglas e invariantes

Cada lista muestra, además, lo que ya mostraba. «Número» es el que la propia lista muestra de cada registro. Quién ve cada lista y qué registros contiene lo fija la spec dueña.

| Lista | Quién | Busca por | Filtros |
| :--- | :--- | :--- | :--- |
| Catálogo de la tienda | Todos | título, autor, editorial, ISBN | los de CAT-09 (categoría, formato, precio, disponibilidad) |
| Mis pedidos | Cliente | número, título, ISBN | estado |
| Mi biblioteca | Cliente | título | formato |
| Mis devoluciones | Cliente | número de devolución o de pedido, título | tipo |
| Mis hojas de reclamación | Cliente | número | tipo, estado |
| Mis solicitudes sobre datos | Cliente | — | tipo, estado |
| Pedidos de recojo | Encargado | número, título, ISBN | estado |
| Devoluciones de la sucursal | Encargado | número de devolución o de pedido, título | tipo |
| Envíos | Logística y administración central | número de envío o de pedido, sucursal | estado, sucursal de origen |
| Pedidos a domicilio | Logística | número, título, ISBN, sucursal | estado, sucursal |
| Pedidos | Administración central | número, título, ISBN, sucursal | estado, sucursal |
| Operaciones fallidas | Administración central | número de pedido | operación |
| Devoluciones y reportes | Administración central | número de devolución o de pedido, título | tipo |
| Reembolsos | Administración central | número de pedido, que la lista pasa a mostrar cuando el reembolso tiene pedido | estado |
| Hojas de reclamación | Administración central | número | tipo, estado |
| Solicitudes sobre datos | Administración central | — | tipo, estado |
| Usuarios | Administración central | nombre o correo (BUS-12) | rol, estado, sucursal |
| Ayudas de la biblioteca | Administración central | número de acceso | estado |
| Biblioteca de un cliente | Administración central | título | formato, estado |
| Catálogo nacional | Administración central | título, autor, ISBN | categoría, formato, dadas de baja |
| Ingresos de una edición | Administración central | — | estado |
| Costos de envío | Administración central | sucursal | — |
| Alertas de seguridad | Administración central | — | estado de revisión, servicio |
| Inventario de sucursal (PNL-08) | Encargado y administración central | título, autor, ISBN | estado de stock |
| Historial de ajustes | Encargado y administración central | título, ISBN | motivo |
| Traslados de la sucursal | Encargado | número, título, ISBN, sucursal | estado, entrante o saliente |
| Traslados de la red | Logística y administración central | número, título, ISBN, sucursal | estado, origen, destino, demorados |
| Sucursales | Administración central | sucursal | — |
| Rutas | Administración central | sucursal | origen, destino |

- La auditoría conserva sus filtros (WEB-30) y adopta solo el diseño común del embudo, sin búsqueda nueva ni sugerencias.
- Tienen sugerencias las listas que buscan por título, autor, ISBN, sucursal o número de pedido, traslado o devolución. Elegir una equivale a escribir su texto y enviar la búsqueda.
- Las búsquedas enviadas cuentan para los límites generales (SEG-05, SEG-18); las sugerencias, solo para el de BUS-22 (DD-195).
- La búsqueda no cambia datos, salvo lo que BUS-25 exige al consultar. La única acción auditable que agrega es la de BUS-27.
- En Usuarios, los clientes se consultan solo cuando el texto, sin espacios en los extremos, es un correo que el registro de cuentas admitiría, comparado con su misma regla. Toda consulta con un texto así se registra (BUS-27), aunque solo encuentre personal o nada, también al paginar, filtrar o volver a mostrar la lista. Un texto sin esa forma no consulta clientes ni se registra.
- Los mínimos y máximos de las sugerencias (BUS-07) y del texto (BUS-15) se comprueban en el servidor también ante una petición directa.

## 6. Casos límite y errores

- Un texto solo con espacios equivale a no buscar.
- Una obra dada de baja sigue encontrándose por su título en las listas históricas que la muestran.
- Una sugerencia pedida con la sesión vencida se rechaza como cualquier solicitud sin sesión (AUD-05), no redirige la pantalla, no renueva la sesión (WEB-27) y la página deja de pedirlas; la siguiente acción de la persona sigue WEB-25.

## 7. Preguntas abiertas

- [x] ¿Por qué datos se busca? Resuelto el 2026-11-28 por la persona responsable (DD-180): número, título, ISBN, sucursal y estado; nombre o correo solo en Usuarios y solo la administración central.
- [x] ¿Autocompletado y filtros en qué listas y con qué forma? Resuelto el 2026-11-28 por la persona responsable (DD-177 y su pedido): en todas las tablas, con los filtros en un botón de embudo con lista y sin depender de guiones.
- [x] ¿Qué sugiere el autocompletado? Resuelto el 2026-11-28 por la persona responsable (DD-187): desde 3 caracteres, hasta 8, títulos, autores, ISBN, sucursales y números de pedido, traslado o devolución que esa persona ya puede ver; nunca personas.
- [x] ¿Se audita la búsqueda de un cliente por su correo? Resuelto el 2026-11-28 por la persona responsable (DD-198): sí, quién y qué cuenta, sin guardar el correo; si no se puede auditar, no se muestra.
- [x] ¿Qué tope tienen las sugerencias? Resuelto el 2026-11-28 por la persona responsable (DD-195): 20 peticiones por minuto por persona u origen, aparte del cupo de navegación.
