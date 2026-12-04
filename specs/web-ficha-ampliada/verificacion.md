---
spec: web-ficha-ampliada
fecha: 2026-12-02
---

# Verificación — Ficha del libro: pestañas, compra y detalles

## Resultado: Converge

## 1. Comprobaciones automáticas

| Comprobación | Comando | Resultado |
| :--- | :--- | :--- |
| Compilación sin advertencias | `dotnet build BabelHub.sln -warnaserror` | 0 advertencias, 0 errores |
| Pruebas unitarias | `dotnet test tests/unit/BabelHub.Ecommerce.UnitTests` | 6 315 superadas |
| Prueba de arquitectura | `dotnet test tests/architecture/BabelHub.ArchitectureTests` | 307 superadas |
| Pruebas de integración de Catálogo y Web | `dotnet test tests/integration/BabelHub.IntegrationTests --filter "IntegrationTests.Catalogo\|IntegrationTests.Web"` | 1 385 superadas (con PostgreSQL por contenedor) |
| E2E de la ficha (host real, base y Redis aislados `bhficha`) | `npx playwright test catalogo/ficha-pestanas --workers=1` contra `https://localhost:8471` | 26 superadas y 4 omitidas con motivo, en Chromium de escritorio, teléfono táctil (Pixel 5) y WebKit con iPhone 13 táctil |
| E2E de AC-CAT-07 | `npx playwright test catalogo/catalogo-publico -g AC-CAT-07` (escritorio y teléfono) | 2 superadas |
| Specs, planes, tareas y trazabilidad | `dotnet run --project tools/SpecCheck` | 0 errores y 0 avisos |
| Búsqueda de secretos | `git grep -nIiE "password\s*=\|api[_-]?key\s*=\|secret\s*=" -- src` | 2 coincidencias previas y ajenas al cambio (URI del segundo factor y opción de Redis); ningún secreto nuevo |
| Archivos digitales, `.env` o datos personales en el cambio | `git status`, `git diff --stat` | Ninguno; `.herramientas/` y `wwwroot/css/app.css` están ignorados por Git |

La batería completa de `dotnet test BabelHub.sln` no se corrió (decisión de la persona del 2026-12-02: build y pruebas afectadas); la parte b no toca Dominio, Aplicación ni Infraestructura.

## 2. Requisito por requisito

| Requisito | Evidencia en código | Criterio y prueba | Estado |
| :--- | :--- | :--- | :--- |
| FIC-01, FIC-04, FIC-05 | `Domain/Catalogo/DatosDeEdicion.cs`; `Application/Catalogo/Interno/EditarObraYEdicion.cs` | AC-FIC-01, AC-FIC-04 · `DatosDeEdicionTests.cs`, `DescripcionDeLaObraConPostgresTests.cs` | Cumple |
| FIC-02, FIC-03 | `DatosDeEdicion.cs` (límites; datos físicos en digitales) | AC-FIC-02, AC-FIC-03 · `DatosDeEdicionTests.cs` | Cumple |
| FIC-06 a FIC-09 | `Areas/Tienda/Views/Shared/_DetallesDelLibro.cshtml`; `Obra.cshtml:169` | AC-FIC-05, AC-FIC-06 · `DescripcionDeLaObraEnLaFichaTests.cs`; `ficha-pestanas.spec.ts` (axe AA, 375 px) | Cumple |
| FIC-10, FIC-11 | `Obra.cshtml:13-31` (pestañas; la actual y la desactivada con `role="link"`, enfocables y sin `href`) | AC-FIC-07 · `FichaConPestanasTests.cs`; `ficha-pestanas.spec.ts` | Cumple |
| FIC-12 | `Web/Estilos/app.css` (`.bh-punto*`) | AC-FIC-07 · E2E de contraste de los tres tonos (≥ 3:1) y del rótulo (≥ 4,5:1) en ambos temas | Cumple |
| FIC-13, FIC-20 | `CatalogoController.cs:362` (`Pestana`) y `:235-239` | AC-FIC-08 · `FichaConPestanasTests.cs` (con stock, sin stock, dato reciente con aviso, sin confirmar, digital vigente, vencida y retirada) | Cumple |
| FIC-14, FIC-21 | `app.css` (`.bh-leyenda`); `wwwroot/js/bh.js` (Escape y reposición) | AC-FIC-11 · `ficha-pestanas.spec.ts` (cursor, sobre la leyenda, foco, Escape, quitar el foco, toque real en Pixel 5 y iPhone 13) | Cumple |
| FIC-15 | `Obra.cshtml` (`aria-label` = `PestanaDeFormato.NombreAccesible`) | AC-FIC-08 · `FichaConPestanasTests.cs`; E2E con `toHaveAccessibleName` | Cumple |
| FIC-16 | `DisponibilidadVista.cs` (`DisponibleEnSucursales`); `CatalogoController.cs:235` | AC-FIC-09 · `FichaConPestanasTests.cs` | Cumple |
| FIC-17 | `Obra.cshtml` (sin tabla ni enlace) | AC-FIC-09 · `FichaConPestanasTests.cs`; `PantallasDelCatalogoTests.cs`; E2E AC-CAT-07 | Cumple |
| FIC-18, FIC-22, FIC-24 | `Obra.cshtml:84-172` | AC-FIC-10, AC-FIC-12 · `FichaConPestanasTests.cs`; E2E (agotada, digital vigente y no ofrecida) | Cumple |
| FIC-19 | `Obra.cshtml` (cuadrícula con portada angosta en móvil) | AC-FIC-10 · E2E: botón de comprar dentro de la primera pantalla en escritorio (1280×720) y Pixel 5; medido a 375×812 en el navegador | Cumple |
| FIC-23 | `Obra.cshtml` (aviso y «Reintentar» dentro de la sección de compra) | AC-FIC-08 · `FichaConPestanasTests.cs`; comprobado en el host real con el Inventario apagado (punto ámbar, aviso y «Reintentar») | Cumple |

Casos límite de la sección 6: dato de menos de 10 minutos con aviso, obra de una sola edición, valor no válido de `?edicion=` sin reflejarse y obra con las dos ediciones sin ofrecer están cubiertos en `FichaConPestanasTests.cs`; el valor `?edicion=<script>` y la ausencia de `style=` y manejadores en línea, en la misma prueba.

## 3. Diferencias encontradas

- El aviso global «La disponibilidad puede estar desactualizada…» de la ficha se quitó (I02 de `decisiones-de-implementacion.md`): el aviso por edición de FIC-23 lo cubre; no lo pide la spec.
- El nombre accesible va en `aria-label` y no en texto oculto (I01): Chromium componía «Libro físico , con stock» con el texto oculto.
- **No comprobado (límites):** lector de pantalla real (la lista manual L4 de `docs/06/10` la ejecuta una persona); Safari de iPhone real (se usó WebKit con emulación táctil); el toque fuera de la pestaña para descartar la leyenda (equivale a perder el foco, que sí se prueba); la prueba de teclado con Tab en WebKit se omite (Safari no enfoca enlaces con Tab; I03).
- Hallazgos ajenos registrados en `progress/hallazgos.md`: selector de la tarjeta (`aria-label` «Ver …») que rompía `abrirFicha` (corregido en `catalogo-publico.spec.ts`), obra sembrada sin digital para AC-CAT-17, y el paso «Pagar tu compra» del recorrido de accesibilidad.

## 4. Conclusión

Converge: cada requisito FIC-01 a FIC-24 tiene su prueba, el build, la unitaria, la de arquitectura, las de integración de Catálogo y Web y los E2E de la ficha pasan en el host real, y `SpecCheck` termina sin avisos; los límites no comprobados están listados arriba.
