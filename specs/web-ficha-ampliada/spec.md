---
id: web-ficha-ampliada
titulo: Ficha del libro: pestañas, compra y detalles
estado: Done
aprobado_por: Claude (delegado por Diego Amiquero)
aprobado_en: 2026-12-02
plan_aprobado_por: Claude (delegado por Diego Amiquero)
plan_aprobado_en: 2026-12-02
servicio: E-commerce
prefijo: FIC
origen: [RF01, RF02, RF10, RNF08, RNF13, RNF25, RC01]
calidad: [AC04, AC06]
depende: [web-base, ecommerce-catalogo, ecommerce-carrito-checkout, transversal-auditoria, transversal-seguridad]
---

# Spec — Ficha del libro: pestañas, compra y detalles

> **Qué y por qué, nunca cómo.** Datos adicionales y opcionales de cada edición, registrados por la administración y mostrados en la ficha; y, desde la v0.1.6, la organización de la ficha: pestañas por formato, compra sobre el pliegue y detalles plegados.

## 1. Propósito

Que quien compra conozca cómo es el libro (tamaño, páginas, idioma, año) antes de pedirlo, con datos que registra la administración del catálogo y sin inventar los que faltan, y que pueda elegir el formato y comprar sin recorrer una ficha larga: la compra queda a la vista y los detalles, a un clic.

## 2. Alcance

| Dentro | Fuera |
| :--- | :--- |
| Registrar y editar los datos adicionales de cada edición y mostrarlos en la ficha, en el bloque «Detalles del libro». | Completarlos desde la carga inicial (`transversal-carga-inicial`). |
| Organizar la ficha de una obra: pestañas «Libro físico» y «Libro digital», estado de cada una, compra sobre el pliegue y detalles plegados (decisiones de la persona responsable del 2026-12-01). | Buscar, filtrar u ordenar por estos datos y mostrarlos en tarjetas, carrito, pedidos o comprobantes. |
| | Cambiar los datos de disponibilidad, el stock, el carrito o las tarjetas del catálogo (`ecommerce-catalogo`, `ecommerce-carrito-checkout`). En la ficha, FIC-16, FIC-17 y FIC-22 reemplazan solo la presentación de CAT-10, CAT-24 y AC-CAT-07 en la ficha: una edición por vez con pestañas, «Disponible en N sucursales» (cuenta sucursales, no unidades) y el dato por sucursal en el selector. |

## 3. Requisitos (EARS)

| ID | Patrón | Requisito | Origen |
| :--- | :--- | :--- | :--- |
| FIC-01 | Ubicuo | El sistema deberá permitir a la administración central registrar, al dar de alta y al editar una edición, los datos adicionales opcionales de la sección 5: idioma, año de publicación y colección en cualquier edición, y además páginas, encuadernación, alto, ancho y peso en la impresa. | RF10 |
| FIC-02 | No deseado | Si un dato adicional no cumple los límites de la sección 5, entonces el sistema deberá rechazar la operación completa indicando el campo, sin crear ni cambiar nada. | RF10 |
| FIC-03 | No deseado | Si una edición digital recibe un dato propio de un libro impreso, entonces el sistema deberá rechazar la operación completa indicando el campo. | RF10 |
| FIC-04 | Evento | Cuando se editan los datos adicionales de una edición, el sistema deberá guardar los que se envían, borrar los que se dejan vacíos y registrar el cambio en la auditoría con los nombres de los campos cambiados, como las demás ediciones del catálogo (CAT-19). | RF10, RNF08 |
| FIC-05 | Evento | Cuando se edita el precio, la licencia o el archivo de una edición sin enviar sus datos adicionales, el sistema deberá conservarlos. | RF10 |
| FIC-06 | Evento | Cuando se abre la ficha de una obra, el sistema deberá mostrar, dentro del bloque plegable (FIC-18), de la edición mostrada, su formato, su ISBN, la editorial de la obra y cada dato adicional registrado, con su etiqueta y su unidad. | RF01, RF02 |
| FIC-07 | No deseado | Si un dato adicional no está registrado, entonces el sistema no deberá mostrar en la ficha su etiqueta, un valor vacío ni un valor inventado. | RF02, RNF13 |
| FIC-08 | Ubicuo | El sistema no deberá mostrar datos propios de un libro impreso en el detalle de una edición digital. | RF02 |
| FIC-09 | Ubicuo | El sistema deberá presentar «Detalles del libro» como una lista de pares dato y valor, con el texto tal como se registró y sin interpretarlo como marcado, legible sin guiones, en ambos temas y a 375 píxeles según WCAG 2.2 nivel AA, con el bloque desplegado. | RNF25, RC01 |
| FIC-10 | Evento | Cuando se abre la ficha de una obra, el sistema deberá mostrar entre las migas de pan y la portada dos pestañas, «Libro físico» y «Libro digital», con la de la edición mostrada distinguida y anunciada como actual, con la pestaña de la otra edición llevando a ella, y sin ofrecer junto al precio otro control para elegir el formato. | RF01, RF02, RNF25 |
| FIC-11 | Estado | Mientras la obra no tenga edición de un formato, el sistema deberá mostrar su pestaña desactivada, anunciada como no disponible, sin llevar a ningún lado y con la posibilidad de enfocarla con el teclado. | RF02, RNF25 |
| FIC-12 | Ubicuo | El sistema deberá indicar el estado de cada pestaña con un punto de color, sin texto ni icono a la vista, con contraste mínimo de 3:1 contra el fondo en ambos temas, y con el rótulo de la pestaña que no es la actual con contraste mínimo de 4,5:1. | RF02, RNF13, RNF25 |
| FIC-13 | Ubicuo | El sistema deberá determinar el estado de cada pestaña así: en la impresa, «con stock» (verde) si la disponibilidad conocida, reciente (de menos de 10 minutos, con el aviso de desactualizada si no es vigente, CAT-12), muestra stock vendible en alguna sucursal, «sin stock» (rojo) si la muestra y no hay en ninguna, y «sin confirmar» (ámbar) si no hay disponibilidad utilizable. | RF02, RNF13 |
| FIC-20 | Ubicuo | El sistema deberá determinar el estado de una edición que no se puede estimar por stock así: en la digital, «se ofrece» (verde) si se ofrece a la venta (licencia vigente que incluye Perú, CAT-07, y no retirada de la venta, CAT-08) y «no se ofrece» (rojo) si no; y en cualquier pestaña sin edición, «sin edición» (rojo). | RF02, RNF13 |
| FIC-14 | Evento | Cuando la persona pasa el cursor por una pestaña, la enfoca con el teclado o toca una pestaña que no lleva a otra página (la actual o la desactivada), el sistema deberá mostrar una leyenda breve con el estado («Con stock», «Sin stock», «Sin confirmar», «Se ofrece», «No se ofrece» o «Sin edición»). | RNF25, RC01 |
| FIC-21 | Ubicuo | El sistema deberá mantener la leyenda de una pestaña mientras el cursor está sobre la pestaña o sobre la leyenda, descartarla con la tecla Escape y no ocultar con ella la pestaña vecina; y descartarla también al quitar el foco o tocar fuera. | RNF25, RC01 |
| FIC-15 | Ubicuo | El sistema deberá dar a cada pestaña un nombre accesible compuesto por el formato y su estado: «Libro físico, con stock», «Libro físico, sin stock», «Libro físico, sin confirmar», «Libro digital, no se ofrece» (la retirada), «Libro digital, se ofrece», «Libro digital, no se ofrece», o «Libro físico, sin edición» y «Libro digital, sin edición». | RNF25, RC01 |
| FIC-16 | Ubicuo | El sistema deberá mostrar junto al precio de una impresa con stock según FIC-13 el texto con icono «Disponible en N sucursales» («Disponible en 1 sucursal»), y no mostrarlo cuando la impresa está sin stock o sin confirmar. | RF02, RNF13 |
| FIC-17 | Ubicuo | El sistema no deberá mostrar en la ficha la tabla «Disponibilidad por sucursal» ni un enlace a ella: la disponibilidad por sucursal se ve solo en las opciones del selector «Sucursal que atenderá tu pedido» (por ejemplo «Lima Centro — 25 disponibles»), que no muestra cantidades cuando no se puede consultar el Inventario (CAR-43). | RF02, RF15 |
| FIC-18 | Ubicuo | El sistema deberá mostrar «Detalles de la edición física» o «Detalles de la edición digital» como un bloque plegado de forma predeterminada que se abre con el ratón, el teclado y el toque, y dejar visibles sin abrirlo la portada, el título, el autor y la sinopsis cuando la obra la tiene. | RF01, RNF25 |
| FIC-22 | Ubicuo | El sistema deberá dejar visibles, sin abrir los detalles, según la edición mostrada, lo que corresponda a su estado: si se puede comprar, el precio y la compra (en la impresa, el selector de sucursal, la cantidad y el botón de comprar; en la digital, el botón de comprar y «Disponible al instante en tu biblioteca»). | RF01, RNF25 |
| FIC-24 | Estado | Mientras la edición mostrada no se puede comprar, el sistema deberá dejar visibles, sin abrir los detalles, el motivo o el aviso vigente (CAT-07, CAT-12, CAT-21): en la impresa agotada, su aviso y el botón de comprar desactivado sin selector; en la digital que no se ofrece, su motivo y ningún precio ni botón de comprar (CAT-24). | RF01, RNF25 |
| FIC-23 | Estado | Mientras la edición mostrada es la impresa y su estado es «sin confirmar» o su disponibilidad lleva el aviso de desactualizada, el sistema deberá mostrar ese aviso con texto e icono (CAT-12) y, si no se pudieron cargar las sucursales, «Reintentar» (CAR-43). | RF02, RNF13 |
| FIC-19 | Evento | Cuando se abre la ficha de una obra con título de hasta 60 caracteres y sin avisos, a 1366×768 y a 375×812, el sistema deberá dejar a la vista, sin desplazar la página, la portada, el título, el autor, el precio y el botón de comprar («Agregar impreso al carrito» o «Comprar digital») de la edición mostrada si se puede comprar. | RNF25, RF01 |

## 4. Criterios de aceptación

| ID | Cubre | Escenario |
| :--- | :--- | :--- |
| AC-FIC-01 | FIC-01, FIC-04 | **Dado** un administrador, **cuando** da de alta una edición impresa con los ocho datos y luego la edita cambiando las páginas y vaciando la colección, **entonces** se guardan las páginas nuevas, la colección queda vacía, los demás se conservan y la auditoría nombra los dos campos cambiados; y quien no es administración central es rechazado sin cambiar nada. |
| AC-FIC-02 | FIC-02 | **Dado** páginas 0 y 5 001, un año 1449 y uno dos años posterior al actual, un alto sin ancho, un ancho de 100,1, un alto de 10,25, un peso de 20 001, una colección de 101 caracteres y un idioma con un carácter de control, **cuando** se envía cada uno, **entonces** se rechaza nombrando el campo y nada cambia; y los valores de los extremos válidos se aceptan. |
| AC-FIC-03 | FIC-03 | **Dado** una edición digital, **cuando** se le envían páginas, **entonces** se rechaza nombrando el campo; con idioma, año y colección se acepta. |
| AC-FIC-04 | FIC-05 | **Dado** una edición con datos adicionales, **cuando** se cambia solo su precio, **entonces** los datos no cambian. |
| AC-FIC-05 | FIC-06, FIC-07, FIC-08 | **Dado** una obra con una edición impresa con todos los datos y una digital solo con idioma, y otra obra sin datos adicionales, **cuando** se abre la ficha de cada edición y se despliega «Detalles de la edición», **entonces** la impresa de la primera muestra cada dato con su etiqueta y unidad, su digital solo formato, ISBN, editorial e idioma, y la segunda obra solo formato, ISBN y editorial, sin etiquetas vacías. |
| AC-FIC-06 | FIC-09 | **Dado** la ficha sin guiones, a 375 píxeles y en ambos temas, con una colección que contiene caracteres de marcado, **cuando** se recorre, **entonces** el bloque se lee completo, sin desplazamiento horizontal ni incumplimientos críticos o serios de accesibilidad, y el texto aparece literal. |
| AC-FIC-07 | FIC-10, FIC-11, FIC-12 | **Dado** una obra con las dos ediciones, otra solo impresa y otra solo digital, **cuando** se abren sus fichas en ambos temas, **entonces** cada una muestra las dos pestañas entre las migas y la portada, la de la edición mostrada con `aria-current`; en la obra de dos ediciones, la otra pestaña lleva a su edición; la pestaña de la edición inexistente figura desactivada, sin enlace y alcanzable con el teclado; junto al precio no hay botón «Impreso» ni «Digital»; el punto tiene contraste de al menos 3:1, el rótulo de la pestaña no actual de al menos 4,5:1 y no hay incumplimientos críticos ni serios de accesibilidad. |
| AC-FIC-08 | FIC-13, FIC-15, FIC-20, FIC-23 | **Dado** una impresa con stock reciente, una agotada, una con datos de 5 minutos y el Inventario sin respuesta, una con datos de 10 minutos o más o sin datos, una digital retirada de la venta, una digital con licencia vigente, una con licencia vencida y una edición inexistente, **cuando** se abren las fichas, **entonces** el punto es verde, rojo, verde (con el aviso de desactualizada), ámbar, rojo, verde, rojo y rojo, sin texto a la vista, y los nombres accesibles son «Libro físico, con stock», «Libro físico, sin stock», «Libro físico, con stock», «Libro físico, sin confirmar», «Libro digital, se ofrece», «Libro digital, no se ofrece» y «Libro físico, sin edición» (o «Libro digital, sin edición» según el formato ausente); en la de 5 minutos y en la sin confirmar se ve el aviso de desactualizada o de que no se puede confirmar, con texto e icono (y «Reintentar» si no se pudieron cargar las sucursales); y la pestaña no actual muestra su propio punto, por ejemplo el de la impresa en la ficha de la digital. |
| AC-FIC-11 | FIC-14, FIC-21 | **Dado** la ficha de una obra con dos ediciones y la de una obra con una sola, **cuando** se pasa el cursor por cada pestaña, se enfoca con el teclado y se toca la actual o la desactivada, **entonces** aparece la leyenda con el estado («Con stock», «Sin stock», «Sin confirmar», «Se ofrece», «No se ofrece» o «Sin edición»), se mantiene mientras el cursor está sobre la pestaña o la leyenda, la tecla Escape, quitar el foco o tocar fuera la ocultan y no tapa la pestaña vecina; y **cuando** se toca la pestaña de la otra edición, **entonces** se navega a ella sin mostrar leyenda y, ya allí, su pestaña actual muestra la leyenda solo al pasar el cursor, enfocarla o tocarla. |
| AC-FIC-09 | FIC-16, FIC-17 | **Dado** una impresa con stock en 3 sucursales, otra con stock en 1, una agotada y una sin confirmar, **cuando** se abren sus fichas, **entonces** junto al precio se lee, con icono, «Disponible en 3 sucursales» y «Disponible en 1 sucursal», y en las dos últimas no aparece ese texto; no existe la tabla «Disponibilidad por sucursal» ni el enlace «Ver disponibilidad por sucursal»; y el selector muestra cada sucursal con sus unidades disponibles. |
| AC-FIC-10 | FIC-18, FIC-19, FIC-22, FIC-09 | **Dado** una obra con título de 60 caracteres o menos, con sinopsis y las dos ediciones, **cuando** se abre su ficha, sin avisos y con una edición que se puede comprar, a 1366×768 y a 375×812 con la cabecera de la página, **entonces** se ven sin desplazar la página el botón de comprar y la portada, el título, el autor y el precio, la sinopsis está visible sin abrir ningún bloque, «Detalles de la edición física» (o «digital») está plegado y, al abrirlo con el teclado, muestra los datos de la edición. |
| AC-FIC-12 | FIC-22, FIC-24 | **Dado** una impresa agotada, una digital con licencia vencida y una digital vigente, **cuando** se abren sus fichas, **entonces** la agotada muestra su aviso y el botón de comprar desactivado sin selector, la vencida muestra el motivo y ningún precio ni botón de comprar, y la vigente muestra su precio, «Disponible al instante en tu biblioteca» y el botón «Comprar digital». |

## 5. Reglas e invariantes

- **Excepción de accesibilidad** (decidida por la persona responsable el 2026-12-01 y aplicada en `AGENTS.md` §6, `docs/06` y WEB-13): el punto de color de las pestañas (FIC-12) no muestra texto ni icono a la vista; la leyenda (FIC-14) y el nombre accesible (FIC-15) dicen el estado. Es la única. En una pestaña que lleva a otra edición el toque navega, así que su leyenda se ve con el cursor y el teclado y, tras navegar, esa edición muestra su estado como pestaña actual; la persona responsable ratificó la excepción el 2026-12-02.

| Dato | Límite |
| :--- | :--- |
| Páginas | Entero de 1 a 5 000. |
| Encuadernación | Texto de 1 a 40 caracteres. |
| Alto y ancho (centímetros) | De 1,0 a 100,0 con a lo más un decimal; van los dos o ninguno. |
| Peso (gramos) | Entero de 1 a 20 000. |
| Idioma | Texto de 1 a 40 caracteres. |
| Año de publicación | Entero de 1450 al año actual más uno, según la fecha de Lima. |
| Colección | Texto de 1 a 100 caracteres. |

- Todos son opcionales. Un texto se recorta; si queda vacío, el dato no existe. No admite caracteres de control, saltos de línea ni caracteres de dirección de texto.
- Solo la administración central los registra o cambia (CAT-01); el rechazo de otro rol sigue las reglas vigentes de acceso denegado.
- Son datos de la edición: una obra con impreso y digital puede declarar valores distintos en cada una.

## 6. Casos límite y errores

- Un impreso con disponibilidad de menos de 10 minutos pero con el Inventario sin respuesta usa ese dato y conserva el aviso «La disponibilidad puede estar desactualizada»; sin dato utilizable su pestaña va en ámbar y no se muestra «Disponible en N sucursales».
- Una impresa nunca sale de la venta (CAT-21): su estado es siempre el de FIC-13.
- Una obra con una sola edición muestra las dos pestañas; la ausente va desactivada.
- Sin la edición pedida, o con un valor no válido en la dirección, se muestra la impresa si existe y, si no, la digital, sin repetir el valor recibido.
- Una obra con las dos ediciones sin ofrecer muestra ambas pestañas y el motivo de la edición mostrada (CAT-07, CAT-21); una edición dada de baja no existe para la ficha.
- Quien ya posee la digital ve lo que dicta `ecommerce-biblioteca-digital`; esta spec no lo cambia.
- Las ediciones registradas antes de esta feature no tienen datos adicionales.
- Dos ediciones simultáneas de la misma obra siguen la regla de concurrencia vigente del catálogo: la segunda se rechaza.

## 7. Preguntas abiertas

- [x] ¿Cómo se organiza la ficha? Resuelto el 2026-12-01 por la persona responsable con la maqueta 6 (`progress/relevos/v016-referencias/`): pestañas con punto de color y leyenda, «Disponible en N sucursales» junto al precio, sin la tabla por sucursal ni su enlace, y detalles plegados. El punto ámbar «Sin confirmar», las leyendas de la digital y la regla de la disponibilidad de menos de 10 minutos (FIC-13) son cifras delegadas del agente.
- [x] ¿Qué datos se agregan? Resuelto el 2026-11-29 por la persona responsable (DD-209): páginas, encuadernación, dimensiones y peso en los impresos; idioma, año de publicación y colección en cualquier edición; todos opcionales. Los límites de la sección 5 son cifras delegadas.
