---
id: web-muestrario-de-portada
titulo: Muestrario automático de la portada
estado: InProgress
aprobado_por: Claude (delegado por Diego Amiquero)
aprobado_en: 2026-11-29
plan_aprobado_por: Claude (delegado por Diego Amiquero)
plan_aprobado_en: 2026-11-29
servicio: E-commerce
prefijo: MUE
origen: [RF01, RF02, RF24, RNF13, RNF20, RNF23, RNF25, RNF26, RC01, NN01, NN13]
calidad: [AC02, AC03, AC04, AC06]
depende: [web-base, ecommerce-catalogo, inventario-fuentes, transversal-seguridad]
---

# Spec — Muestrario automático de la portada

> **Qué y por qué, nunca cómo.** Esta spec describe comportamiento observable. La portada muestra libros reales del catálogo elegidos por reglas, sin que nadie los cure.

## 1. Propósito

Que quien llega a la tienda vea libros que puede comprar y por dónde empezar a explorar, sin trabajo manual de la administración.

## 2. Alcance

| Dentro | Fuera |
| :--- | :--- |
| Libro destacado, estante «Últimos libros» y las secciones «Nuevos y destacados», «Disponibles al instante» y «Colecciones» de la portada. | Pantallas de curaduría, destacados a mano, recomendaciones personalizadas, orden por ventas y publicidad. |
| | El resto de la portada: sus textos y accesos fijos, «Sorpréndeme» (WEB-17) y el acceso al índice infinito. |

## 3. Requisitos (EARS)

| ID | Patrón | Requisito | Origen |
| :--- | :--- | :--- | :--- |
| MUE-01 | Ubicuo | El sistema deberá elegir los libros de la portada solo entre las obras ofrecibles definidas en la sección 5, sin intervención de nadie. | RF01, NN01 |
| MUE-02 | Evento | Cuando se abre la portada, el sistema deberá mostrar como libro destacado la primera obra de la serie de la sección 5 y en el estante «Últimos libros» las 4 siguientes, cada una como su portada enlazada a su ficha y con un nombre accesible con su título y autor. | RF01 |
| MUE-03 | Evento | Cuando se abre la portada, el sistema deberá mostrar en «Nuevos y destacados» las 8 obras de la serie que siguen a las del estante. | RF01 |
| MUE-04 | Evento | Cuando se abre la portada, el sistema deberá mostrar en «Disponibles al instante» las primeras 8 obras de la serie que tengan una edición digital en venta o una impresa con stock vendible confirmado. | RF02, NN13 |
| MUE-15 | Ubicuo | El sistema deberá elegir «Disponibles al instante» examinando solo las 50 primeras obras de la serie, con a lo más una consulta de disponibilidad por carga, aunque resulten menos de 8. | RNF26, AC02 |
| MUE-05 | Evento | Cuando se abre la portada, el sistema deberá mostrar en «Colecciones» cada categoría con al menos una obra ofrecible, en orden alfabético, con su nombre, su número de obras ofrecibles y un enlace al catálogo filtrado por ella. | RF01 |
| MUE-06 | Ubicuo | El sistema deberá mostrar en cada tarjeta de «Nuevos y destacados» y «Disponibles al instante» portada, título, autor, el menor precio entre las ediciones en venta y por cada una su formato y disponibilidad con texto e icono, con un enlace a la ficha. | RF02, RNF13 |
| MUE-07 | Ubicuo | El sistema deberá ofrecer junto a «Nuevos y destacados» el enlace «Ver todo el catálogo» y junto a «Disponibles al instante» el enlace «Todos los digitales», al catálogo filtrado por el formato digital. | RF01 |
| MUE-08 | Estado | Mientras una sección o el destacado no tiene ningún libro que mostrar y otra sí, el sistema deberá omitirlo sin dejar huecos ni texto inventado. | RNF13 |
| MUE-16 | Estado | Mientras no hay ninguna obra ofrecible, el sistema deberá mostrar en lugar del muestrario un único estado vacío con un acceso al catálogo. | RNF13 |
| MUE-09 | No deseado | Si el catálogo no responde a tiempo, entonces el sistema deberá mostrar los textos y accesos fijos y, en lugar del muestrario, un único aviso de servicio no disponible con la acción de reintentar, sin datos inventados ni detalles técnicos. | RNF13, AC03 |
| MUE-17 | No deseado | Si el catálogo o la disponibilidad fallan al armar la portada, entonces el sistema deberá registrarlo como falla técnica, agrupando las repetidas según AUD-29, sin datos internos en la página ni datos prohibidos en el registro. | RNF20 |
| MUE-10 | No deseado | Si la disponibilidad de una edición impresa no se confirma a tiempo, entonces el sistema deberá mostrarla según CAT-12 y no contarla para «Disponibles al instante», aunque haya un dato anterior. | RF02, AC03 |
| MUE-11 | Evento | Cuando una obra o edición se da de baja, se retira de la venta o vence su licencia, el sistema deberá dejar de ofrecerla en las cargas siguientes de la portada. | RF24, RF01 |
| MUE-12 | Ubicuo | El sistema deberá mostrar la misma selección a cualquier persona, sin usar datos personales, historial ni cookies nuevas. | RNF23 |
| MUE-13 | Ubicuo | El sistema deberá presentar la portada completa sin que el navegador ejecute guiones, con teclado, con movimiento reducido, en ambos temas y a 375 píxeles según WCAG 2.2 nivel AA. | RNF25, RC01 |
| MUE-14 | Ubicuo | El sistema deberá mantener en la portada con el muestrario las metas de carga de WEB-21, sin esperar a un servicio lento más de lo que esas metas permiten. | RNF26, AC02 |
| MUE-18 | Ubicuo | El sistema deberá presentar «Nuevos y destacados» y «Disponibles al instante» cada una como una fila que se desplaza en horizontal, que muestra a la vez a lo más 4 obras y deja alcanzar las demás con el dedo, el puntero o el teclado, sin que la página se desplace en horizontal. | RNF25, RC01 |
| MUE-19 | Opcional | Donde el navegador ejecute guiones, el sistema deberá ofrecer en cada fila con obras fuera de la vista los controles «anterior» y «siguiente», operables con teclado, con nombre accesible e inactivos en su extremo; sin guiones no deberá mostrar controles que no funcionen. | RNF25 |

## 4. Criterios de aceptación

| ID | Cubre | Escenario |
| :--- | :--- | :--- |
| AC-MUE-01 | MUE-01 | **Dado** obras en venta, una dada de baja, una solo digital con licencia vencida, una solo digital sin Perú, una solo digital retirada, una con una edición de baja y otra en venta y una solo impresa agotada, **cuando** se abre la portada, **entonces** solo pueden aparecer las dos últimas y las que están en venta. |
| AC-MUE-02 | MUE-02, MUE-03 | **Dado** 15 obras ofrecibles registradas en fechas distintas, dos con la misma, **cuando** se abre la portada, **entonces** el destacado es la 1.ª de la serie, el estante tiene de la 2.ª a la 5.ª y «Nuevos y destacados» de la 6.ª a la 13.ª, sin repetir, con el empate ordenado por título; cada portada del destacado y del estante enlaza a su ficha con un nombre accesible de título y autor, y al registrar otra pasa a ser el destacado. |
| AC-MUE-03 | MUE-04 | **Dado** 10 obras que cumplen y, intercaladas, una impresa agotada, **cuando** se abre la portada, **entonces** «Disponibles al instante» muestra las 8 primeras de la serie que cumplen, con digital o stock, y no la agotada. |
| AC-MUE-15 | MUE-15 | **Dado** 60 obras en las que solo cumplen la 2.ª y la 55.ª, **cuando** se abre la portada, **entonces** la sección muestra solo la 2.ª y hubo a lo más una consulta de disponibilidad. |
| AC-MUE-04 | MUE-05, MUE-07 | **Dado** tres categorías con obras ofrecibles y una sin ninguna, **cuando** se abre la portada, **entonces** hay tres colecciones en orden alfabético con su número de ofrecibles y su enlace al catálogo filtrado; «Ver todo el catálogo» abre el catálogo y «Todos los digitales» el catálogo en formato digital, ninguno con error. |
| AC-MUE-05 | MUE-06 | **Dado** una obra con impreso en venta y una digital con licencia vencida más barata, y otra con impreso y digital en venta, **cuando** se muestran sus tarjetas, **entonces** cada una tiene portada, título, autor y el enlace a la ficha; la primera muestra solo el formato impreso y su precio; y la segunda el menor de sus dos precios y ambos formatos con su disponibilidad en texto e icono. |
| AC-MUE-06 | MUE-08 | **Dado** un catálogo con una sola obra, que es digital, **cuando** se abre la portada, **entonces** se ven el destacado, «Disponibles al instante» y su colección, sin estante, sin «Nuevos y destacados» y sin huecos. |
| AC-MUE-16 | MUE-16 | **Dado** un catálogo sin obras ofrecibles, **cuando** se abre la portada, **entonces** se ven los textos fijos y un solo estado vacío con acceso al catálogo. |
| AC-MUE-07 | MUE-09 | **Dado** el catálogo caído y otro que tarda más del plazo, **cuando** se abre la portada, **entonces** responde con sus textos y accesos fijos y un solo aviso de servicio no disponible con reintento, sin detalles técnicos; y al reintentar con el catálogo sano se ve el muestrario. |
| AC-MUE-17 | MUE-17 | **Dado** el catálogo caído y luego el Inventario caído, **cuando** se abre la portada, **entonces** cada falla queda registrada como técnica, sin datos internos en la página ni datos prohibidos en el registro. |
| AC-MUE-08 | MUE-10 | **Dado** el Inventario caído, primero con un dato de hace 5 minutos y luego sin dato reciente, **cuando** se abre la portada, **entonces** las impresas se muestran como dice CAT-12 en cada caso y «Disponibles al instante» solo tiene obras con digital en venta. |
| AC-MUE-09 | MUE-11 | **Dado** una obra mostrada con impreso y digital, **cuando** vence la licencia de la digital y se recarga, **entonces** sigue sin esa edición; y al darla de baja entera desaparece. |
| AC-MUE-10 | MUE-12 | **Dado** un visitante y un cliente con compras, **cuando** abren la portada, **entonces** ven la misma selección y no se crea ninguna cookie por el muestrario. |
| AC-MUE-11 | MUE-13 | **Dado** la portada sin guiones, con teclado, con movimiento reducido, a 375 píxeles y en ambos temas, **cuando** se recorre, **entonces** todo se ve y se usa, sin desplazamiento horizontal de la página ni incumplimientos críticos o serios; y una portada cuya imagen no carga muestra su texto alternativo. |
| AC-MUE-12 | MUE-14 | **Dado** la portada con 200 obras y el Inventario respondiendo más tarde de lo que se le espera, **cuando** se mide en 4G simulada, **entonces** cumple las metas de WEB-21. |
| AC-MUE-18 | MUE-18, MUE-19 | **Dado** las dos secciones con 8 obras, **cuando** se abren en pantalla ancha y a 375 píxeles, con y sin guiones, **entonces** se ven a lo más 4 obras a la vez, las 8 se alcanzan con teclado y desplazamiento, la página no se desplaza en horizontal, con guiones «siguiente» avanza y «anterior» empieza inactivo, sin guiones no hay controles, y una fila cuyas obras caben todas a la vista no muestra controles; y una primera visita sin memoria del navegador que recorre ambas filas y abre después el catálogo no recibe ningún rechazo del límite de visitante (SEG-18). |

## 5. Reglas e invariantes

- **Obra ofrecible:** publicada, no dada de baja y con al menos una edición que hoy se ofrece a la venta (CAT-07, CAT-13, CAT-18); una impresa agotada sigue ofrecida (CAT-21).
- **Serie:** las obras ofrecibles de la más recientemente registrada en el catálogo a la más antigua; en empate, por título.
- «Stock vendible confirmado» es una respuesta actual de disponibilidad con vendible mayor que cero. Es actual también la que el catálogo reutiliza dentro de su vigencia sin avisar de que puede estar desactualizada; el dato anterior que CAT-12 muestra con aviso no cuenta.
- Cuánto se espera a cada servicio («a tiempo») lo fija el plan, sin superar lo que permiten WEB-21 y SEG-14.
- El número de obras de una colección cuenta las ofrecibles; el catálogo filtrado por esa categoría puede listar además obras que hoy no se ofrecen (CAT-07).
- Una obra de «Disponibles al instante» puede aparecer además en otra sección. La sección no promete entrega inmediata ni sin envío para un libro impreso.
- Precios en soles (WEB-14), con el tratamiento del catálogo para las ediciones digitales; nunca el de una edición que no se ofrece.
- La disponibilidad es la del catálogo (CAT-10, CAT-12); nunca se simula.
- La portada cuenta para los límites vigentes de solicitudes de un visitante (SEG-18) y su rechazo se muestra según WEB-24.

## 6. Casos límite y errores

- Con menos obras de las que piden las secciones, cada una muestra las que haya.
- Si la imagen de portada de un libro no carga, se muestra su texto alternativo sin romper la composición.

## 7. Preguntas abiertas

- [x] ¿Curado a mano o automático? Resuelto el 2026-11-28 por la persona responsable (DD-178): automático, con los últimos publicados, los libros con stock o digitales y las categorías del catálogo; sin pantallas de curaduría.
- [x] ¿Cuántos libros y qué composición? Resuelto el 2026-11-28 (DD-177): la del prototipo `prototype/ui-v3/`, cuyas propuestas se aceptaron.
- [x] ¿Cómo se reparten los últimos publicados? Resuelto el 2026-11-28 por la persona responsable (DD-189): sin repetir; destacado el primero, estante del segundo al quinto y «Nuevos y destacados» del sexto al noveno.
- [x] ¿«Disponibles al instante» repite y entre cuántas obras se elige? Resuelto el 2026-11-28 por la persona responsable (DD-196): puede repetir libros ya mostrados arriba y se elige entre las 50 obras más recientes.
- [x] ¿Cuántas obras y cómo se presentan las dos secciones? Resuelto el 2026-11-29 por la persona responsable (DD-207): carrusel horizontal como el de una librería, con cantidad limitada visible y flechas, usable sin guiones; hasta 8 obras por sección con a lo más 4 a la vista (cifras delegadas). Sustituye el reparto de 4 de DD-189 en esas dos secciones.
