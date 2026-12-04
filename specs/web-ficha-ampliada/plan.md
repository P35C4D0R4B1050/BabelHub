---
spec: web-ficha-ampliada
estado: Draft
---

# Plan — Ficha del libro: pestañas, compra y detalles

> Parte de la spec. No agrega comportamiento. Decisiones en [`decisions.md`](decisions.md). Antes de programar, lee también `progress/ajustes-al-implementar.md`.

## 1. Resumen técnico

Dos partes. (a) Los datos adicionales de cada edición (FIC-01 a FIC-09): un objeto de valor `DatosDeEdicion` en `Edicion`; ya implementado (T01 a T04). (b) La organización de la ficha (FIC-10 a FIC-24): solo presentación; la vista de la ficha ordena pestañas, compra y detalles con los datos que ya calcula, sin casos de uso, rutas, contratos, migraciones ni dependencias nuevas.

## 2. Capas afectadas

| Capa | Piezas nuevas o modificadas |
| :--- | :--- |
| **Dominio** (`Catalogo`) | `DatosDeEdicion` con su fábrica validadora (el año máximo llega como argumento, calculado con `IReloj` en hora de Lima); `Edicion` y `Obra` lo guardan, informan los campos cambiados y rechazan datos físicos en digitales. (Parte a, hecha.) |
| **Aplicación** (`Catalogo`) | Entrada opcional en el alta y la edición, validación, auditoría y los datos en los modelos de lectura. (Parte a, hecha.) La parte b no cambia la Aplicación. |
| **Infraestructura** | Columnas anulables en la tabla de ediciones y migración. (Parte a, hecha.) Nada en la parte b. |
| **Api** | Los campos en las entradas de administración (parte a, hecha). |
| **Web** | Parte a: campos en la administración. Parte b: en `Areas/Tienda`, la vista `Obra.cshtml` y `FichaVista` (estado de cada pestaña según FIC-13 y FIC-20, y el texto «Disponible en N sucursales» con icono; la regla vive en el modelo de la vista, no en el Razor), un componente de pestaña de formato, estilos en `app.css` (pestañas superpuestas, punto y leyenda con los tokens del tema, sin colores sueltos) y en `bh.js` el cierre con Escape y, si hace falta, el conmutador táctil de D13. |
| **Shared** | Nada. |

## 3. Modelo de datos

Sin cambios en la parte b. La parte a ya agregó las columnas anulables de `DatosDeEdicion`.

## 4. Contratos

Ninguno nuevo. La parte b usa lo que `IConsultaDeCatalogo` ya entrega: ediciones, ofrecimiento de la digital, stock por fuente y su frescura.

## 5. Concurrencia, transacciones e idempotencia

Sin escrituras nuevas. La ficha es una lectura; comprar sigue siendo `POST /carrito/lineas`.

## 6. Seguridad y alcance

Solo presentación. Los textos de las leyendas son constantes del servidor; los datos de la obra se siguen escapando; `?edicion=` sigue siendo una lista cerrada y su valor no se refleja. Sin atributos `style` ni manejadores o guiones en línea (la política de seguridad no admite guiones en línea sin nonce ni atributos `style`): el punto y la leyenda salen de clases de `app.css` y Escape y, solo si WebKit no enfoca al tocar, un conmutador mínimo de la leyenda (D13), de `bh.js`. La excepción de FIC-12 (punto sin texto a la vista) se sostiene con nombre accesible y leyenda; la persona responsable la aprobó el 2026-12-02 y está aplicada en `AGENTS.md` §6 y `docs/06`. Sin datos personales ni secretos.

## 7. Pantallas

Ficha (`ui-screen`; referencia visual de la persona: la maqueta 6 en `progress/relevos/v016-referencias/` del repositorio principal, solo para pestañas, portada y caja de compra; la maqueta aún muestra el enlace «Ver disponibilidad por sucursal», que FIC-17 quita): migas; pestañas «Libro físico» y «Libro digital» superpuestas con un punto de estado y su leyenda; portada grande a la izquierda; categoría, título, autor, precio y «Disponible en N sucursales»; caja de compra (selector, cantidad, comprar); sinopsis; «Detalles de la edición …» plegado. A 375 píxeles la portada pasa a una columna angosta junto al título y el precio, como en la maqueta. Estados de pantalla: el aviso de disponibilidad desactualizada y el de agotado se conservan.

Orden: T06 espera a que `web-base` (WEB-13) esté reaprobada.

## 8. Estrategia de pruebas

| Criterio | Tipo de prueba | Dónde |
| :--- | :--- | :--- |
| AC-FIC-01 a AC-FIC-04 | Unitaria de dominio y aplicación | `tests/unit/BabelHub.Ecommerce.UnitTests/Catalogo` (hecho) |
| AC-FIC-01, AC-FIC-05, AC-FIC-06 | Integración con la base y la web (hecho) | `tests/integration` |
| AC-FIC-07, AC-FIC-08, AC-FIC-09, AC-FIC-10, AC-FIC-12 | Prueba sin anfitrión del estado en `FichaVista` (dentro de `tests/integration/.../Web`, con `[Trait("Criterio", ...)]`) e integración de la pantalla con el anfitrión web (HTML: pestañas, punto, nombre accesible, texto, ausencia de tabla y enlace, `details`) | `tests/integration/.../Web` |
| AC-FIC-07, AC-FIC-08, AC-FIC-10, AC-FIC-11, AC-FIC-06 | Navegador: leyenda con cursor, teclado y toque; Escape; a 375 y 1366 píxeles; ambos temas; axe | `tests/e2e/catalogo` y sesión de implementación |
| AC-CAT-07 (ajustado) | Se actualizan las pruebas de integración y E2E que citaban la tabla y el botón «Impreso» | `PantallasDelCatalogoTests.cs`, `catalogo-publico.spec.ts` |

## 9. Riesgos

| Riesgo | Mitigación |
| :--- | :--- |
| R01. Un formulario que no envía el grupo borra datos. | Ausente conserva, presente reemplaza (AC-FIC-04). |
| R02. El punto sin texto se lee mal con lector o teclado. | Nombre accesible con el estado y leyenda en foco (AC-FIC-08), más la revisión con teclado. |
| R06. WebKit no siempre enfoca al tocar, así que `:focus-within` puede no mostrar la leyenda. | Pruebas en WebKit y con emulación táctil (T08). |
| R04. La pestaña desactivada o el punto fallan axe o el contraste (opacidad, rol faltante, ámbar en el tema claro). | Rol explícito (D09), atenuado sin `opacity` y colores de los tokens; se mide en ambos temas (AC-FIC-07). |
| R05. El anillo de foco de una pestaña queda recortado por la vecina superpuesta. | Se revisa con teclado en T08. |
| R03. El botón de comprar no cabe a 375×812 (FIC-19). | Portada angosta junto al título y precio; se mide antes de aprobar y, si no cabe, se consulta a la persona. |

## 10. Verificación contra AGENTS.md

- [x] Dominio sin dependencias externas.
- [x] Persistencia solo en Infraestructura; la web llama a los contratos del módulo.
- [x] Sin referencias entre servicios.
- [x] Auditoría en la misma transacción (parte a).
- [x] Sin secretos ni archivos en el repositorio.
- [x] §6: la excepción de FIC-12 está aprobada por la persona responsable (2026-12-02) y aplicada.
