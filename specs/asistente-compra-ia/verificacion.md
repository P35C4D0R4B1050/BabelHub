---
spec: asistente-compra-ia
fecha: 2026-12-16
---

# Verificación — Asistente de compra

> Producida con la skill `spec-verify` al terminar T01–T25 (carriles «base», «textos y docs» y «asistente»). Verificó Claude (delegado por Diego Amiquero) en la rama `claude/vibrant-bhaskara-0da75e`.

## Resultado: Converge

## 1. Comprobaciones automáticas

| Comprobación | Comando | Resultado |
| :--- | :--- | :--- |
| Compilación sin advertencias | `dotnet build BabelHub.sln -warnaserror` | 0 advertencias, 0 errores (sobre `4a4c9838`). |
| Pruebas (como `ci.yml`: sin `Lanzamiento` ni `Guiones`, con cobertura) | `dotnet test BabelHub.sln --filter "Categoria!=Lanzamiento&Categoria!=Guiones"` | Todas pasan: Ecommerce unitarias 6796, Inventario unitarias 2591, integración 6064 (8 omitidas por categoría o entorno), arquitectura 313, SpecCheck.Tests 23, CoverageCheck.Tests 31, GeografiaPeru 9; 0 fallas. |
| Prueba de arquitectura | `dotnet test tests/architecture` | 313 de 313. |
| Specs, planes, tareas y trazabilidad | `dotnet run --project tools/SpecCheck` | `OK: 30 specs, 0 avisos`, también con la spec en `Done` (todos los criterios con prueba). |
| Cobertura del módulo | `dotnet run --project tools/CoverageCheck -- TestResults` | Ecommerce/Asistente 94,7 % de líneas y 94,5 % de ramas (no crítico, referencial). |
| Búsqueda de secretos | `git grep -nIiE "password\s*=|api[_-]?key\s*=|secret\s*=" -- src` | 3 coincidencias, todas asignaciones desde valores del entorno o derivados (`ConfiguracionDelSegundoFactor.cs:11`, `ClaudeProveedorDeLenguaje.cs:41` con `opciones.Llave.Revelar()`, `ComposicionDeLaPlataformaDelEcommerce.cs:167`); ningún literal. |
| Archivos digitales, `.env` y datos personales en el cambio | `git diff --stat main...HEAD`, `git status` | Ninguno: código, pruebas, documentos y la evidencia de k6 (sin `setup_data`: ni cookies ni tokens). La llave de Claude solo estuvo en el entorno del proceso local. |
| E2E del panel (Playwright, simulado) | `npx playwright test asistente` | 60 de 60 en escritorio, teléfono y WebKit (Firefox no inicia en este equipo), con la CSP comprobada por el evento `securitypolicyviolation` y su prueba de sensibilidad. |
| Carga (k6) | `bash tests/load/ejecutar-tienda.sh checkout-con-asistente` | Cumple: p95 del checkout 125 ms sin y 168 ms con 50 clientes y el simulado lento; 0 % de errores; ninguna consulta pasa de 35 s (`progress/evidencias/k6/2026-12-16-asistente/`). |
| Evaluación con el modelo real | `specs/asistente-compra-ia/evaluacion-manual.md` | 20 preguntas × 5 corridas; 3 defectos corregidos; media de 163 µUS$ por consulta. |

## 2. Requisito por requisito

Las rutas son relativas a `src/BabelHub.Ecommerce/`; las pruebas, a `tests/`. Cada criterio tiene al menos una prueba con su `Trait` (SpecCheck lo exige para `Done`).

| Requisito | Evidencia en código | Criterio y prueba | Estado |
| :--- | :--- | :--- | :--- |
| ASI-01 | `…Application/Asistente/Interno/FlujoDeLaConsulta.cs:120` (fichas vivas, tope de 5 en `SalidaDelModelo`), `…Domain/Asistente/CatalogoCompacto.cs:16` | AC-ASI-01, AC-ASI-23 · `unit/…/Asistente/FlujoDeLaConsultaTests.cs`, `CatalogoYSolicitudTests.cs`, `integration/…/Catalogo/ObrasParaElAsistenteConPostgresTests.cs` | Cumple |
| ASI-02 | `…Application/Asistente/Interno/ArmarLasFichas.cs:16` (stock por sucursal y digital del catálogo, con el aviso de frescura) | AC-ASI-02 · `FlujoDeLaConsultaTests.cs`, `CatalogoYSolicitudTests.cs` | Cumple |
| ASI-03 | `FlujoDeLaConsulta.cs` (intención `sin_datos` y obras que ya no se ofrecen → texto fijo) | AC-ASI-03 · `FlujoDeLaConsultaTests.cs` | Cumple |
| ASI-04 | `FlujoDeLaConsulta.cs` (intención `pedidos` con «Mis pedidos», sin consultar pedidos) | AC-ASI-04 · `FlujoDeLaConsultaTests.cs` | Cumple |
| ASI-05 | `…Domain/Asistente/PatronesDeManipulacion.cs:23` y la negativa con `AccesoDenegado` (motivo `recurso-ajeno`) | AC-ASI-05 · `FlujoDeLaConsultaTests.cs` | Cumple |
| ASI-06 | `…Application/Asistente/Interno/CatalogoCompactoDelAsistente.cs:14` (solo `IObrasParaElAsistente`), `…Infrastructure/Asistente/AyudaEmbebidaDelAsistente.cs` | AC-ASI-06 · `architecture/…/ReglasDelAsistenteTests.cs` | Cumple |
| ASI-07 | `FlujoDeLaConsulta.cs` (dependencia `asistente-proveedor`, salida inválida, `refusal`), `…Infrastructure/Asistente/ClaudeProveedorDeLenguaje.cs` | AC-ASI-07 · `FlujoDeLaConsultaTests.cs`, `ProveedorClaudeTests.cs`, `ConsultasAlAsistenteHttpTests.cs` | Cumple |
| ASI-08 | `…Domain/Asistente/RedactorDeDatosPersonales.cs:14`; la solicitud no lleva datos de la cuenta | AC-ASI-08 · `RedactorDeDatosPersonalesTests.cs`, `ProveedorClaudeTests.cs` (carga útil real) | Cumple |
| ASI-09 | `…Infrastructure/Composicion/ComposicionDeLaPlataformaDelEcommerce.cs:33` (`OpcionesDeLimitesDelAsistente`, 10/min y 100/24 h), `…Domain/Plataforma/PoliticasDeSeguridad.cs:186` | AC-ASI-09 · `LimitesDelAsistenteTests.cs`, `ConsultasAlAsistenteHttpTests.cs` (429 con `Retry-After`) | Cumple |
| ASI-10 | `ArmarLasFichas.cs` (solo ediciones que el catálogo ofrece; impreso agotado señalado) | AC-ASI-01, AC-ASI-22 · `FlujoDeLaConsultaTests.cs` | Cumple |
| ASI-11 | Sin puertos de escritura en el módulo; intención `accion_no_permitida` con pantalla | AC-ASI-10, AC-ASI-14 · `FlujoDeLaConsultaTests.cs`, `ReglasDelAsistenteTests.cs` (Cecil) | Cumple |
| ASI-12 | `…Domain/Asistente/PoliticaDeSalida.cs:11`, `…Application/Asistente/Interno/EnlacesDelAsistente.cs:8`, `Areas/Tienda/Views/Asistente/_RespuestaDelAsistente.cshtml` (codificado) | AC-ASI-11 · `PoliticaDeSalidaTests.cs`, `FlujoDeLaConsultaTests.cs`, `e2e/asistente/panel-del-asistente.spec.ts` | Cumple |
| ASI-13 | `PatronesDeManipulacion.cs:23`, `DetectorDeFiltracion` (`PatronesDeManipulacion.cs:78`) | AC-ASI-12 · `PatronesYFiltracionTests.cs`, `FlujoDeLaConsultaTests.cs` | Cumple |
| ASI-14 | `…Domain/Asistente/ConsultaDelCliente.cs:24`, `…Api/Asistente/ProblemasDelAsistente.cs` (16 KiB) | AC-ASI-13 · `ConsultaDelClienteTests.cs`, `LimiteDeCuerpoDelAsistenteTests.cs` | Cumple |
| ASI-15 | `CatalogoCompacto.cs` (neutraliza delimitadores), bloques DATOS-/CONSULTA- con marca aleatoria | AC-ASI-15 · `CatalogoCompactoTests.cs`, `ProveedorSimuladoTests.cs` (manipulado) | Cumple |
| ASI-16 | `PoliticaDeSalida.cs` (tope de 1500 con lo agregado) | AC-ASI-13 · `PoliticaDeSalidaTests.cs` | Cumple |
| ASI-17 | `…Domain/Asistente/VerificadorDeRespuesta.cs:59` | AC-ASI-16 · `VerificadorDeRespuestaTests.cs`, `FlujoDeLaConsultaTests.cs` | Cumple |
| ASI-18 | Registro técnico solo con identificador, intención, resultado, duración, tokens y costo (`RegistroDelAsistenteEnElLog`); respuesta `no-store` | AC-ASI-17 · `ConsultasAlAsistenteHttpTests.cs` (siembra del texto en registros, auditoría y Redis), `RedactorConLaLlaveDelAsistenteTests.cs` | Cumple |
| ASI-19 | `…Application/Asistente/Interno/ConsultarAlAsistente.cs:16` (rol cliente antes del proveedor) | AC-ASI-18 · `ConsultasAlAsistenteHttpTests.cs` (visitante y personal) | Cumple |
| ASI-20 | `…Application/Asistente/Interno/LimitadorDeConsultasAlModelo.cs:8` (5), `IDependenciasExternas` (30 s) | AC-ASI-19 · `ConsultasAlAsistenteHttpTests.cs` (50 a la vez), escenario k6 `checkout-con-asistente` | Cumple |
| ASI-21 | `FlujoDeLaConsulta.cs` (secciones de ayuda y su pantalla; sin secciones → contacto) | AC-ASI-20 · `FlujoDeLaConsultaTests.cs`, `AyudaDelAsistenteTests.cs` | Cumple |
| ASI-22 | `…Infrastructure/Asistente/AyudaEmbebidaDelAsistente.cs` (solo `Publicada:`; versión fecha-huella) | AC-ASI-21 · `AyudaDelAsistenteTests.cs` | Cumple |
| ASI-23 | `CatalogoCompactoDelAsistente.cs:14` (refresco de 10 min en `OpcionesDelAsistente`) | AC-ASI-22 · `CatalogoYSolicitudTests.cs` | Cumple |
| ASI-24 | `…Infrastructure/Asistente/ContadoresDeGastoDelAsistente.cs` (reserva con cota, «no medible»), `…Domain/Asistente/CostoDeConsulta.cs:59` | AC-ASI-24 · `ContadorDeGastoTests.cs` (ACL real, concurrencia), `ConsultasAlAsistenteHttpTests.cs` | Cumple |
| ASI-25 | `…Infrastructure/Composicion/ComposicionDelAsistente.cs` (`Asistente:Activo`, nulo forzado) | AC-ASI-25 · `ComposicionDelAsistenteTests.cs`, `ConsultasAlAsistenteHttpTests.cs` | Cumple |
| ASI-26 | `Views/Shared/_Asistente.cshtml`, `…Api/Asistente/PanelDelAsistenteWeb.cs` (`RutasSinElBoton`), `Web/Estilos/app.css` (franja libre del pie) | AC-ASI-26 · `ConsultasAlAsistenteHttpTests.cs`, `panel-del-asistente.spec.ts` (escritorio y teléfono) | Cumple |
| ASI-27 | `Views/Shared/_PanelDelAsistente.cshtml` (`dialog`, `aria-live`), `wwwroot/js/asistente.js` (Escape y foco), `app.css` (`prefers-reduced-motion`) | AC-ASI-27 · `ConsultasAlAsistenteHttpTests.cs`, `panel-del-asistente.spec.ts` (teclado, axe claro y oscuro) | Cumple |
| ASI-28 | `_PanelDelAsistente.cshtml` (`asi-aviso` antes del registro y del campo) | AC-ASI-28 · `ConsultasAlAsistenteHttpTests.cs`, `panel-del-asistente.spec.ts` | Cumple |
| ASI-29 | Texto de la política de privacidad de la v0.1.8 (carril «textos y docs», T17/T18) | AC-ASI-29 · `PoliticaDePrivacidadDeLaV018Tests.cs` | Cumple |
| ASI-30 | `ConsultaDelCliente.cs` (previas y obras), `asistente.js` (`sessionStorage` ligado a la marca), marca de sesión en `PanelDelAsistenteWeb.cs` | AC-ASI-30 · `ConsultasAlAsistenteHttpTests.cs`, `CatalogoYSolicitudTests.cs`, `panel-del-asistente.spec.ts` (ficha, `/asistente`, cierre y cambio de sesión) | Cumple |
| ASI-31 | `FlujoDeLaConsulta.cs:135` (aclaración solo si el título no está en el catálogo) | AC-ASI-31 · `FlujoDeLaConsultaTests.cs`, `VerificadorDeRespuestaTests.cs` | Cumple |
| ASI-32 | `ConsultarAlAsistente.cs` (textos pendientes antes del proveedor) | AC-ASI-32 · `EntradaDeLaConsultaTests.cs`, `ConsultasAlAsistenteHttpTests.cs` | Cumple |
| ASI-33 | `Areas/Tienda/Controllers/AsistenteController.cs` (`[VerificacionDePersona(Asistente)]` en `/asistente`; exigencia antes del proveedor), `asistente.js` («Ir a verificar») | AC-ASI-33 · `ConsultasAlAsistenteHttpTests.cs`, `panel-del-asistente.spec.ts` | Cumple |
| ASI-34 | `asistente.js` (`buscando` y envío desactivado) | AC-ASI-34 · `ConsultasAlAsistenteHttpTests.cs`, `panel-del-asistente.spec.ts` (doble Enter) | Cumple |
| ASI-35 | `VerificadorDeRespuesta.cs:59` (títulos del catálogo ajenos a las fichas y textos citados) | AC-ASI-16 · `VerificadorDeRespuestaTests.cs`, `FlujoDeLaConsultaTests.cs` | Cumple |

### Casos límite (§6)

| Caso | Evidencia | Estado |
| :--- | :--- | :--- |
| Consulta ambigua (título parcial con varias coincidencias) | Regla 1 de las instrucciones; `FlujoDeLaConsultaTests.UnTituloIncompletoConVariasCoincidencias_MuestraLasObrasYPideAclarar` | Cubierto |
| Consulta fuera de tema | Intención `fuera_de_tema` con texto fijo; `FlujoDeLaConsultaTests`; evaluación real (pregunta 16) | Cubierto |
| Tope alcanzado en medio de una consulta | La consulta que ya reservó termina y ajusta el gasto sobre su clave; las siguientes ven el aviso: `ContadorDeGastoTests`, `EntradaDeLaConsultaTests` | Cubierto |
| Tope agotado deja sin servicio a todos hasta el día siguiente | Clave global por fecha de Lima; `ConsultasAlAsistenteHttpTests.ConElTopeDelDiaAlcanzado_NoEstaDisponibleYLaTiendaSigue` | Cubierto (riesgo aceptado) |

### Reglas transversales

- **Capas y módulos:** la prueba de arquitectura pasa (313), con las reglas propias del asistente (contratos y miembros permitidos con Mono.Cecil, su prueba de sensibilidad y el SDK `Anthropic` solo en `Infrastructure.Asistente`). Revisión de seguridad del carril (`security-reviewer`, dos pasadas): en la primera, un Importante (texto citado de la consulta que validaba cifras) corregido con 5 pruebas de regresión; en la segunda, sobre `f0ddca1e..bd2789f2`, «Cumple con observaciones», sin Bloqueantes ni Importantes, y sus 3 Menores corregidos en `4a4c9838` (etiquetas de la ayuda sin cifras, plazos ni direcciones; prueba positiva del detector con las instrucciones reales; número de corridas). Los Menores restantes de la primera pasada están en `progress/hallazgos.md`.
- **Alcance por sucursal:** no aplica (el asistente solo lee el catálogo público y la ayuda).
- **Auditoría:** las negativas dejan su acceso denegado y el tope diario su alerta, sin el texto de la consulta.
- **Concurrencia:** el limitador de 5 y el contador de gasto se prueban con solicitudes simultáneas (integración con Redis y la ACL real; 50 consultas a la vez).
- **Pantallas:** `ui-review` con capturas en claro, oscuro y teléfono, teclado, axe sin violaciones y CSP sin `unsafe-inline`; el botón no aparece en checkout, pago, ingreso ni contacto.

## 3. Diferencias encontradas

1. **La aclaración de ASI-31 se mostraba si el modelo marcaba como externo un título del catálogo** (evaluación real). Corregido en el código: la decide el servidor.
2. **Las etiquetas citadas en la ayuda se descartaban como títulos ajenos** (evaluación real). Corregido: cuentan como nombres permitidos solo si están en las secciones enviadas en esa consulta.
3. **Falsos positivos del detector de filtración** porque las instrucciones daban frases listas para el cliente (evaluación real). Corregido reformulando las instrucciones; el detector no cambió.
4. **El caso ambiguo de §6 no tenía regla ni prueba.** Corregido con la regla 1 de las instrucciones y su prueba.
5. **La comprobación de CSP del E2E fallaba en WebKit** (informado por el carril del informe): el motor informa `style-src-attr` sobre todo `<select>` nativo, también en una página mínima. Corregido en la prueba con el evento `securitypolicyviolation` y una prueba de sensibilidad, sin relajar la CSP.
6. **Endurecimientos de la segunda revisión de seguridad** (M1–M3). Corregidos.
7. **Pruebas intermitentes de la integración HTTP** (conexiones de PostgreSQL y contadores de Redis compartidos entre anfitriones). Corregido en las pruebas, sin debilitarlas.

Quedan abiertos, como Menores sin efecto en la convergencia (`progress/hallazgos.md`): el falso positivo conservador de una cifra de la consulta como «10 años» (ASI-17 lo exige así), el aviso de CSP de WebKit sobre `<select>` (del motor, en todas las pantallas con un `<select>`), y los heredados del 2026-12-16 (orden de patrones y límites; gasto reservado ante una caída del proveedor).

## 4. Conclusión

Converge: los 35 requisitos y los 34 criterios tienen evidencia en el código y pruebas que fallan si se rompe la regla, los casos límite de §6 están cubiertos, la batería como la de `ci.yml` pasa entera sobre `4a4c9838`, el E2E (60/60), la carga (k6) y la evaluación con el modelo real cumplen, y las diferencias encontradas se corrigieron en el código o en las pruebas sin debilitarlas; lo que queda abierto son hallazgos Menores registrados en `progress/hallazgos.md`.
