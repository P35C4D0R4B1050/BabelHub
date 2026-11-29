---
id: web-ficha-ampliada
titulo: Detalles del libro en la ficha
estado: InProgress
aprobado_por: Claude (delegado por Diego Amiquero)
aprobado_en: 2026-11-29
plan_aprobado_por: Claude (delegado por Diego Amiquero)
plan_aprobado_en: 2026-11-29
servicio: E-commerce
prefijo: FIC
origen: [RF01, RF02, RF10, RNF08, RNF13, RNF25, RC01]
calidad: [AC04, AC06]
depende: [web-base, ecommerce-catalogo, transversal-auditoria, transversal-seguridad]
---

# Spec — Detalles del libro en la ficha

> **Qué y por qué, nunca cómo.** Datos adicionales y opcionales de cada edición, registrados por la administración y mostrados en la ficha.

## 1. Propósito

Que quien compra conozca cómo es el libro (tamaño, páginas, idioma, año) antes de pedirlo, con datos que registra la administración del catálogo y sin inventar los que faltan.

## 2. Alcance

| Dentro | Fuera |
| :--- | :--- |
| Registrar y editar los datos adicionales de cada edición y mostrarlos en la ficha, en el bloque «Detalles del libro». | Completarlos desde la carga inicial (`transversal-carga-inicial`). |
| | Buscar, filtrar u ordenar por estos datos y mostrarlos en tarjetas, carrito, pedidos o comprobantes. |

## 3. Requisitos (EARS)

| ID | Patrón | Requisito | Origen |
| :--- | :--- | :--- | :--- |
| FIC-01 | Ubicuo | El sistema deberá permitir a la administración central registrar, al dar de alta y al editar una edición, los datos adicionales opcionales de la sección 5: idioma, año de publicación y colección en cualquier edición, y además páginas, encuadernación, alto, ancho y peso en la impresa. | RF10 |
| FIC-02 | No deseado | Si un dato adicional no cumple los límites de la sección 5, entonces el sistema deberá rechazar la operación completa indicando el campo, sin crear ni cambiar nada. | RF10 |
| FIC-03 | No deseado | Si una edición digital recibe un dato propio de un libro impreso, entonces el sistema deberá rechazar la operación completa indicando el campo. | RF10 |
| FIC-04 | Evento | Cuando se editan los datos adicionales de una edición, el sistema deberá guardar los que se envían, borrar los que se dejan vacíos y registrar el cambio en la auditoría con los nombres de los campos cambiados, como las demás ediciones del catálogo (CAT-19). | RF10, RNF08 |
| FIC-05 | Evento | Cuando se edita el precio, la licencia o el archivo de una edición sin enviar sus datos adicionales, el sistema deberá conservarlos. | RF10 |
| FIC-06 | Evento | Cuando se abre la ficha de una obra, el sistema deberá mostrar en «Detalles del libro», por cada edición que la ficha muestra, su formato, su ISBN, la editorial de la obra y cada dato adicional registrado, con su etiqueta y su unidad. | RF01, RF02 |
| FIC-07 | No deseado | Si un dato adicional no está registrado, entonces el sistema no deberá mostrar en la ficha su etiqueta, un valor vacío ni un valor inventado. | RF02, RNF13 |
| FIC-08 | Ubicuo | El sistema no deberá mostrar datos propios de un libro impreso en el detalle de una edición digital. | RF02 |
| FIC-09 | Ubicuo | El sistema deberá presentar «Detalles del libro» como una lista de pares dato y valor, con el texto tal como se registró y sin interpretarlo como marcado, legible sin guiones, en ambos temas y a 375 píxeles según WCAG 2.2 nivel AA. | RNF25, RC01 |

## 4. Criterios de aceptación

| ID | Cubre | Escenario |
| :--- | :--- | :--- |
| AC-FIC-01 | FIC-01, FIC-04 | **Dado** un administrador, **cuando** da de alta una edición impresa con los ocho datos y luego la edita cambiando las páginas y vaciando la colección, **entonces** se guardan las páginas nuevas, la colección queda vacía, los demás se conservan y la auditoría nombra los dos campos cambiados; y quien no es administración central es rechazado sin cambiar nada. |
| AC-FIC-02 | FIC-02 | **Dado** páginas 0 y 5 001, un año 1449 y uno dos años posterior al actual, un alto sin ancho, un ancho de 100,1, un alto de 10,25, un peso de 20 001, una colección de 101 caracteres y un idioma con un carácter de control, **cuando** se envía cada uno, **entonces** se rechaza nombrando el campo y nada cambia; y los valores de los extremos válidos se aceptan. |
| AC-FIC-03 | FIC-03 | **Dado** una edición digital, **cuando** se le envían páginas, **entonces** se rechaza nombrando el campo; con idioma, año y colección se acepta. |
| AC-FIC-04 | FIC-05 | **Dado** una edición con datos adicionales, **cuando** se cambia solo su precio, **entonces** los datos no cambian. |
| AC-FIC-05 | FIC-06, FIC-07, FIC-08 | **Dado** una obra con una edición impresa con todos los datos y una digital solo con idioma, y otra obra sin datos adicionales, **cuando** se abren sus fichas, **entonces** la primera muestra cada dato con su etiqueta y unidad, la digital solo formato, ISBN, editorial e idioma, y la segunda solo formato, ISBN y editorial, sin etiquetas vacías. |
| AC-FIC-06 | FIC-09 | **Dado** la ficha sin guiones, a 375 píxeles y en ambos temas, con una colección que contiene caracteres de marcado, **cuando** se recorre, **entonces** el bloque se lee completo, sin desplazamiento horizontal ni incumplimientos críticos o serios de accesibilidad, y el texto aparece literal. |

## 5. Reglas e invariantes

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

- Las ediciones registradas antes de esta feature no tienen datos adicionales.
- Dos ediciones simultáneas de la misma obra siguen la regla de concurrencia vigente del catálogo: la segunda se rechaza.

## 7. Preguntas abiertas

- [x] ¿Qué datos se agregan? Resuelto el 2026-11-29 por la persona responsable (DD-209): páginas, encuadernación, dimensiones y peso en los impresos; idioma, año de publicación y colección en cualquier edición; todos opcionales. Los límites de la sección 5 son cifras delegadas.
