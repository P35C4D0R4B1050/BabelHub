# Relevo del carril «Ficha del libro» (v0.1.6)

Worktree `.claude/worktrees/ficha-v016-a39382`, rama `claude/ficha-v016-a39382`. Sin commits ni push: todo está sin commitear hasta que la persona apruebe el resumen.

## Hecho (2026-12-02)
- Spec `web-ficha-ampliada` reescrita (FIC-10 a FIC-24, AC-FIC-07 a 12), plan, tareas T05 a T08 y decisiones D03 a D13. Aprobada y Planned el 2026-12-02 (5 rondas de revisión; la persona autorizó las rondas extra y que el G9 sea solo build y pruebas afectadas); hoy en `InProgress`. `web-base` reaprobada (WEB-13 y AC-WEB-09 con la excepción) y de vuelta a InProgress. Filas en `progress/aprobaciones.md`, Menores en `progress/hallazgos.md`.
- Excepción de accesibilidad: la persona la aprobó en el chat («Sí, aprobada») y también el matiz «Sí, solo navega»; escrita en `AGENTS.md` §6 y en `docs/06` (01, 02, 03, 06, 10, 12). Detalle en `progress/relevos/ficha-agents-6.md`.
- `ecommerce-catalogo` (Done) NO se reabre (D07): nota en su `decisiones-de-implementacion.md` y en su `verificacion.md`.

## Implementado: T05, T06 y T07 (sin commit)
- Código en `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api`: `Areas/Tienda/Controllers/CatalogoController.cs` (`PestanaDeFormato`, `FichaVista.Pestanas`, `Pestana(...)`), `Web/Estados/DisponibilidadVista.cs` (`DisponibleEnSucursales`), `Areas/Tienda/Views/Catalogo/Obra.cshtml` (pestañas, compra sobre el pliegue, sinopsis, detalles plegados, sin tabla ni botón de formato; se quitó el aviso global de disponibilidad dudosa porque el aviso por edición lo cubre), `Areas/Tienda/Views/Shared/_DetallesDelLibro.cshtml` (h3 solo para lectores), `Web/Estilos/app.css` (`.bh-pestana*`, `.bh-punto*`, `.bh-leyenda`) y `wwwroot/js/bh.js` (Escape y reposición de la leyenda).
- Pruebas: nuevo `tests/integration/BabelHub.IntegrationTests/Web/FichaConPestanasTests.cs` (AC-FIC-07 a 10 y 12); `PantallasDelCatalogoTests.cs` ajustado (selector con unidades y «Disponible en N sucursales» en lugar de la tabla); E2E `tests/e2e/catalogo/catalogo-publico.spec.ts` (AC-CAT-07) ajustado. 131 pruebas de integración de la ficha en verde; `dotnet build BabelHub.sln -warnaserror` en verde; `SpecCheck` con 0 avisos.
- Revisión en el navegador (CSS construido con `scripts/construir-estilos.sh` tras el permiso de la persona; `.herramientas/` y `wwwroot/css/app.css` no van a Git): escritorio 1366 y móvil 375×812 con el botón de comprar a la vista (R03 cumplida); contraste del rótulo de 12:1 o más y del punto de 5,5:1 o más en ambos temas; leyenda con foco y Escape verificada.

## Cerrado (2026-12-02, segunda sesión): T08 y verificación
- E2E contra el host real en un entorno propio (proyecto Docker `bhficha`, puertos 55470, 56470, 56471, hosts 8470, 8471 y 8472; ya apagado): `tests/e2e/catalogo/ficha-pestanas.spec.ts`, 26 superadas y 4 omitidas con motivo (Chromium de escritorio, Pixel 5 y WebKit con iPhone 13, con toque real, axe AA en ambos temas, contraste, teclado, Escape y foco).
- `specs/web-ficha-ampliada/verificacion.md` = Converge; la spec está en `Done`. Decisiones de implementación en `specs/web-ficha-ampliada/decisiones-de-implementacion.md`.
- No comprobado: lector de pantalla real, Safari de iPhone real; `dotnet test BabelHub.sln` completo no se corrió (solo unitarias, arquitectura e integración de Catálogo y Web).
- Hallazgos ajenos registrados en `progress/hallazgos.md`.
- La persona debe confirmar la edición de `AGENTS.md` §6 al commitear. Sin commit ni push.

## Decisiones propias (delegadas, a vetar)
- Punto ámbar «Sin confirmar»; leyendas de la digital «Se ofrece» / «No se ofrece»; el dato reciente (menos de 10 minutos) usa el dato con aviso.
