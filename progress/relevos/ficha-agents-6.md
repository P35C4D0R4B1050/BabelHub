# Propuesta de cambio a `AGENTS.md` §6 y a `docs/06-experiencia-de-usuario/` (para que la persona responsable la apruebe)

**Estado: aprobada por la persona responsable el 2026-12-02 en el chat de la sesión de la ficha («Sí, aprobada») y aplicada en `AGENTS.md` §6, `docs/06` y `web-base`.**

**Origen:** decisión de la persona responsable del 2026-12-01 para la ficha del libro: el estado de cada pestaña «Libro físico» / «Libro digital» se indica solo con un punto de color (verde, rojo; ámbar si no se puede confirmar), con una leyenda breve al pasar el cursor, al enfocar con el teclado y al tocar. Contradice la regla anterior de mostrar la disponibilidad con texto e icono. Aplicado el 2026-12-02 tras su confirmación en el chat; el matiz «salvo la pestaña inactiva, que al tocarla navega a su edición y allí la pestaña activa muestra la leyenda» fue aprobado por la persona responsable el 2026-12-02 («Sí, solo navega») y escrito en §6 y docs/06 (D03). La persona debe confirmar la aprobación al commitear `AGENTS.md`.

## 1. `AGENTS.md` §6, últimas dos viñetas

Texto actual:

> - Accesibilidad: contraste AA, foco visible, teclado, `prefers-reduced-motion`, y el estado nunca depende solo del color.
> - La disponibilidad se muestra con texto e icono. No se simula stock.

Texto aplicado:

> - Accesibilidad: contraste AA, foco visible, teclado, `prefers-reduced-motion`, y el estado nunca depende solo del color: todo punto o color de estado tiene una leyenda de texto que se muestra al pasar el cursor, al enfocar con el teclado y al tocar, y un nombre accesible que dice el estado.
> - La disponibilidad se muestra con texto e icono. No se simula stock. **Única excepción** (decidida el 2026-12-01): el estado de las pestañas «Libro físico» y «Libro digital» de la ficha se ve como un punto de color, sin texto ni icono a la vista, con su leyenda y su nombre accesible como arriba.

## 2. Documentos de `docs/06-experiencia-de-usuario/` y specs que citan la regla

| Archivo | Cambio propuesto |
| :--- | :--- |
| `01-identidad-y-sistema-de-diseno.md` (fila «Stock real, a la vista») | Añadir: «salvo el punto de color de las pestañas de formato de la ficha, que lleva leyenda al pasar el cursor, al enfocar y al tocar, y nombre accesible». |
| `03-estados-accesibilidad-y-criterios.md` §5 (casilla «El stock y el formato nunca dependen solo del color») | Añadir: «(el punto de las pestañas de la ficha se acepta porque su leyenda y su nombre accesible dicen el estado)». |
| `06-accesibilidad-wcag.md` (fila «Uso del color (1.4.1)») | Añadir la excepción y el criterio que la sostiene: nombre accesible que incluye el estado y leyenda descartable con Escape (1.4.13). |
| `10-lista-manual-de-accesibilidad.md` (L4) | Añadir una comprobación: «En la ficha, el lector anuncia “Libro físico, con stock” (o “sin stock”, “sin edición”, “sin confirmar”)». |
| `02-pantallas-y-recorridos.md` (fila `web-ficha-ampliada`) | Describir pestañas, compra sobre el pliegue y detalles plegados. |
| `specs/web-base/spec.md` WEB-13 y AC-WEB-09 | Citar la excepción (cambia comportamiento: vuelve a Draft y se reaprueba). Hoy la excepción solo está en `FIC-13` de `web-ficha-ampliada`. |

## 3. Por qué es razonable

El punto va acompañado de nombre accesible con el estado (lector de pantalla), leyenda de texto al pasar el cursor, al enfocar y al tocar (WCAG 1.4.13: descartable, persistente mientras hay foco o cursor, y sin tapar contenido) y el contraste de los puntos contra el fondo es de 3:1 (1.4.11). El estado de fondo «agotado» sigue con texto e icono en el selector de sucursal y en el aviso «Impreso agotado».
