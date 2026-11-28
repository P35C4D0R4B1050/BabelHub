---
spec: web-muestrario-de-portada
estado: Draft
---

# Plan — Muestrario automático de la portada

> Parte de la spec Approved. No agrega comportamiento. Decisiones en [`decisions.md`](decisions.md). Antes de programar, lee también `progress/ajustes-al-implementar.md`.

## 1. Resumen técnico

Una consulta nueva del Catálogo devuelve en una sola llamada el muestrario ya armado: la serie de las 50 obras ofrecibles más recientes, una sola consulta de disponibilidad con plazo corto y las categorías con su número. La portada solo la pinta. Sin tablas, migraciones, cookies ni cambios en el Inventario.

## 2. Capas afectadas

| Capa | Piezas nuevas o modificadas |
| :--- | :--- |
| **Dominio** (`Catalogo`) | `SerieDeLaPortada`: de la lista ordenada de obras ofrecibles y su disponibilidad confirmada, reparte destacado, estante, «Nuevos y destacados» y «Disponibles al instante» (reglas puras). «Ofrecible» reutiliza las reglas vigentes de venta (baja, licencia, territorio). |
| **Aplicación** (`Catalogo`) | Contrato público `IMuestrarioDeLaPortada` (archivo propio): `Obtener()` → destacado, estante, nuevos, al instante, colecciones; estados `Disponible`, `Vacio` y `NoDisponible`. Puerto de lectura: obras ofrecibles más recientes (hasta 50) y categorías con su número. |
| **Infraestructura** (`Catalogo`) | Consultas de lectura en `LecturasDelCatalogoPostgres` (o clase propia) con las condiciones de ofrecible en la propia consulta. |
| **Api** | Sin endpoints nuevos. |
| **Web** | `InicioController` llama al contrato; vista de la portada con las secciones, el estado vacío y el aviso con reintento. |
| **Shared** | Nada. |

## 3. Modelo de datos

Sin cambios. Comprobar con `EXPLAIN` la consulta de la serie (orden por fecha de registro y título, filtro de ofrecible) y la de categorías; si hace falta un índice, migración en el mismo cambio.

## 4. Contratos

Solo el contrato público del Catálogo de §2. Al Inventario se le llama con la operación vigente `inventario.disponibilidad.consultar-varias` (hasta 50 ediciones) a través del mismo resolutor y memoria que usa el catálogo (CAT-12).

## 5. Concurrencia, transacciones e idempotencia

Solo lecturas. Plazos (D02): 1 s para las lecturas del Catálogo (si vence o falla, `NoDisponible`, MUE-09) y 800 ms para la disponibilidad, una sola llamada (si vence o falla, las impresas se tratan como sin confirmar o con el dato anterior de CAT-12, y no cuentan para «al instante», MUE-10 y MUE-15). La memoria de disponibilidad de 30 s evita repetir la llamada entre cargas; la selección no se guarda en memoria, así una baja se ve en la carga siguiente (MUE-11).

## 6. Seguridad y alcance

Página pública sin datos personales ni cookies nuevas. Límites vigentes (SEG-18, WEB-24); las portadas se sirven por la ruta vigente `/portadas/{huella}` (el cupo por imagen es el hallazgo abierto del 2026-11-14, con medición en T05). Títulos, autores y categorías salen codificados (SEG-02). La falla se registra con `traceId`, sin datos prohibidos (MUE-17). Amenaza AM50.

## 7. Pantallas

`GET /`, según `prototype/ui-v3/pantallas/tienda-inicio.html` y el sistema de diseño. El destacado y el estante son portadas enlazadas con nombre accesible; las otras dos secciones usan la tarjeta de libro con precio; colecciones como tarjetas con enlace a `/catalogo?categoria=…`; «Todos los digitales» a `/catalogo?formato=digital`.

## 8. Estrategia de pruebas

| Criterio | Tipo de prueba | Dónde |
| :--- | :--- | :--- |
| AC-MUE-01 a AC-MUE-06, AC-MUE-08, AC-MUE-09, AC-MUE-15, AC-MUE-16 | Unitaria de las reglas y del caso de uso con dobles; integración de las consultas con PostgreSQL | `tests/unit/BabelHub.Ecommerce.UnitTests/Catalogo`, `tests/integration` |
| AC-MUE-07, AC-MUE-10, AC-MUE-17 | Integración de la Api web con catálogo e Inventario caídos o lentos | `tests/integration` |
| AC-MUE-11 | E2E Playwright sin guiones, teclado, movimiento reducido, 375 px, ambos temas | `tests/e2e/catalogo` |
| AC-MUE-12 | Medición de la portada con 200 obras e Inventario lento (Lighthouse como en WEB-21) | `tests/load` o el informe de web-base |

## 9. Riesgos

| Riesgo | Mitigación |
| :--- | :--- |
| R01. La vista de la portada la está cambiando el carril de identidad visual. | La tarea de pantalla empieza cuando ese carril esté fundido; la del servidor avanza antes. |
| R02. Muchas portadas en la primera carga consumen el cupo de un visitante. | A lo sumo 13 imágenes distintas, carga diferida bajo el pliegue y medición. |
| R03. Con muchas obras, la consulta de ofrecibles se encarece. | Tope de 50 en la serie e índice si el plan de consulta lo pide. |

## 10. Verificación contra AGENTS.md

- [x] Dominio sin dependencias externas.
- [x] Puertos en Aplicación; adaptadores solo en Infraestructura.
- [x] Sin referencias entre servicios; la web llama al contrato público del Catálogo; el Inventario solo desde el servidor.
- [x] Sin datos de sucursal con alcance (página pública).
- [x] Sin secretos ni archivos digitales en repositorio o base de datos.
