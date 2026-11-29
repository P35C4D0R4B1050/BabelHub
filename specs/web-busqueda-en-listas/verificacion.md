---
spec: web-busqueda-en-listas
fecha: 2026-11-28
---

# Verificación — Búsqueda con autocompletado y filtros en las tablas y listas

> La produce la skill `spec-verify` al terminar las tareas. Una spec solo pasa a `Done` si el resultado es **Converge**.

## Resultado: Converge

Batería completa de la coordinación (2026-11-28, `dotnet test BabelHub.sln --filter "Categoria!=Lanzamiento&Categoria!=Guiones"` sobre `610f12c5`): unitarias 6310 y 2580, arquitectura 307, SpecCheck 23, cobertura 31 e integración 5786 de 5793 (4 omitidas) con 3 fallos: la copia de `ContratosDeAlertas.cs` del Inventario, corregida en `3f90d04f`, y dos pruebas sensibles a la carga; repetidas las tres clases, 39 de 39. Las categorías `Guiones` y `Lanzamiento` corren en la integración continua antes de publicar (DD-154). Lo que sigue describe el cierre previo a esa corrida.

**Los 28 requisitos cumplen y no quedan hallazgos Bloqueantes ni Importantes abiertos. Falta solo la batería completa (la corre la coordinación) y regenerar la matriz.** Para cerrar: batería completa en verde sobre la rama fundida, `dotnet run --project tools/SpecCheck -- --write-matrix`, cambiar este resultado a `Converge` y pasar la spec a `Done`.

## 1. Comprobaciones automáticas

| Comprobación | Comando | Resultado |
| :--- | :--- | :--- |
| Compilación sin advertencias | `dotnet build BabelHub.sln -warnaserror` | 0 errores, 0 advertencias en `008e8376`. |
| Pruebas unitarias | `dotnet test tests/unit/…` | E-commerce 6295/6295 en `008e8376`; Inventario 2580/2580 en `9d0e6dee` (sin cambios después). |
| Prueba de arquitectura | `dotnet test tests/architecture` | 307/307. |
| Integración (dirigida) | Filtros por área | En `008e8376`: `Web`, `Gestion`, pantallas, anfitrión y logística 1608/1608. Antes, en los arreglos de las revisiones: 2335 de 2336 (la restante, `CargaDelAcumuladoTests`, inestable bajo carga y ya anotada; sola pasa) y `NginxDelBordeTests` 37/37. |
| Batería completa | La de la coordinación | En verde (ver el resultado). |
| E2E | `tests/e2e` con los dos servicios reales en un entorno aislado, en `a6fe5bf2` | `busqueda-del-catalogo` 16/16 y `busqueda-en-listas` 26/26 en escritorio; en teléfono, 21 de 26 con 5 omitidas por fijar su ancho; los siete recorridos que cambiaron (paneles 17, ingreso del personal 2, acceso y cuenta 12, administración 8, envíos 2, pedidos 4, reclamaciones 6) en verde, dos de ellos al repetirlos (ver §4). No se repitieron tras `008e8376` (traslados de la red y cuenta forzada, cubiertos por integración). |
| Revisión visual (`ui-review`) | Capturas a 375 px en tema oscuro y 1280 px en claro | Traslados de la red, pedidos sin coincidencias y usuarios con el embudo abierto: sin desbordes; coherentes con el sistema de diseño. |
| Specs, planes, tareas y trazabilidad | `dotnet run --project tools/SpecCheck` | Único error: `specs/TRACEABILITY.md` desactualizada (la regenera la coordinación al fundir). |
| Búsqueda de secretos | `git grep -nIiE "password\s*=\|api[_-]?key\s*=\|secret\s*=" -- src` | 2 coincidencias que no son secretos (dirección `otpauth` y asignación de una variable). |
| Archivos ajenos al repositorio | `git diff --name-only` | Sin `.env`, archivos digitales ni datos personales. |

## 2. Requisito por requisito

Rutas bajo `src/BabelHub.Ecommerce/`: App = `BabelHub.Ecommerce.Application/`, Api = `BabelHub.Ecommerce.Api/`, Dom = `BabelHub.Ecommerce.Domain/`, Infra = `BabelHub.Ecommerce.Infrastructure/`; Inv = `src/BabelHub.Inventario/`.

| Requisito | Evidencia en código | Criterio y prueba | Estado |
| :--- | :--- | :--- | :--- |
| BUS-01 | Dom `Web/ListaBuscable.cs`; Api `Views/Shared/Busqueda/_Buscador.cshtml` | AC-BUS-01 · pruebas de cada pantalla y repositorio, `busqueda-en-listas.spec.ts` | Cumple |
| BUS-02 | Repositorios de Infra (`Pedidos/RepositorioDePedidosPostgres.cs`, `Catalogo/LecturasDelCatalogoPostgres.cs`) | AC-BUS-02 · `BusquedaDePedidosPostgresTests`, `BusquedaDePedidosTests` | Cumple |
| BUS-03 | Dom `Plataforma/TextoDeBusqueda.cs` | AC-BUS-03 · `TextoDeBusquedaTests`, pruebas con PostgreSQL | Cumple (ejemplo de la spec anotado) |
| BUS-04 | Api `Views/Shared/Busqueda/` | AC-BUS-04 · pruebas de pantalla, E2E | Cumple |
| BUS-05 | Api `Web/Busqueda/BuscadorVista.cs` | AC-BUS-05 · pruebas de pantalla, `busqueda-del-catalogo.spec.ts` | Cumple («Reintentar» pierde lo buscado en algunas listas: Menor) |
| BUS-06 | Api `Web/Busqueda/BuscadorVista.cs` y vistas | AC-BUS-06 · pruebas de pantalla, E2E | Cumple |
| BUS-07 | Api `wwwroot/js/buscador.js`; Dom `Web/ListaBuscable.cs` (`OrdenDeSugerencias`) | AC-BUS-07 · `ListasBuscablesTests`, `SugerenciasWebTests`, E2E del catálogo | Cumple |
| BUS-08 | App `Web/Interno/SugerenciasDeLaBusqueda.cs` | AC-BUS-08 · `SugerenciasDeBusquedaTests`, `BusquedaDelCatalogoTests` | Cumple (reportes: clave compartida, Menor) |
| BUS-09 | `_Buscador.cshtml`, `buscador.js` | AC-BUS-09 · E2E sin guiones en las dos pruebas | Cumple |
| BUS-10 | `buscador.js`; App `Web/Interno/CargarSesionWeb.cs` | AC-BUS-10 · `CargarSesionWebTests`, `SesionesWebPostgresTests`, `SugerenciasWebTests`, E2E | Cumple |
| BUS-11 | Dom `Web/ListaBuscable.cs`; consultas de cada dueño | AC-BUS-11 · `BusquedaDeUsuariosTests`, `RepositorioDeHojasPostgresTests` | Cumple |
| BUS-12 | App `Identidad/Interno/AdministracionDeUsuarios.cs` | AC-BUS-12 · `BusquedaDeUsuariosTests`, `RepositoriosDeIdentidadTests` | Cumple |
| BUS-13 | Api `Areas/Admin/Controllers/UsuariosController.cs` | AC-BUS-13 · `BusquedaDeUsuariosPantallaTests`, `busqueda-en-listas.spec.ts` | Cumple |
| BUS-14 | App `Pedidos/Interno/ConsultasDePedidos.cs`, `Devoluciones/Interno/ConsultasDeDevoluciones.cs` | AC-BUS-14 · pruebas de ambos servicios | Cumple |
| BUS-15 | App `Plataforma/Busqueda.cs`, `Web/Interno/TrasladosDeLaGestion.cs`, `RutasDeLaGestion.cs`; Api (filtros desconocidos) | AC-BUS-15 · pruebas de pantalla, `BusquedaDeLasListasDeGestionTests` | Cumple |
| BUS-16 | App `Web/Interno/BusquedaDeLaGestion.cs` | AC-BUS-16 · `BusquedaDeLasListasDeGestionTests`, contratos | Cumple |
| BUS-17 | App `Catalogo/Interno/OrquestadorDeIngresos.cs`, `Auditoria/Interno/ConsultasDeAlertasEHistorial.cs`, consultas de gestión | AC-BUS-17 · `BusquedaDelCatalogoTests`, `FiltrosDeAlertasTests`, pruebas de pantalla | Cumple |
| BUS-18 | `_Buscador.cshtml` y el conteo con `role="status"` de cada lista | AC-BUS-18 · E2E con teclado, axe, dos temas y 375 px; pruebas de pantalla | Cumple (estados estándar a medias en algunas pantallas: Menor) |
| BUS-19 | Filtros de área de Api y autorizadores de App e Inv | AC-BUS-19 · `AnfitrionDelEcommerceTests`, pruebas de cada dueño y del Inventario | Cumple (pedir sugerencias a una lista que no sugiere responde validación sin anotar denegación: Menor) |
| BUS-20 | Dom `Plataforma/TextoDeBusqueda.cs`; consultas parametrizadas | AC-BUS-20 · `TextoDeBusquedaTests`, pruebas con PostgreSQL | Cumple |
| BUS-21 | Proveedores de sugerencias de cada dueño; Inv `…Application/Traslados/Interno/SugerirNumerosDeTraslado.cs` | AC-BUS-21 · `DuenosDeVentaDeLasSugerenciasTests`, `SugerirNumerosDeTrasladoTests` | Cumple |
| BUS-22 | Api `Plataforma/LimitesDeSugerenciasHttp.cs`; App `Web/Interno/CupoDeSugerencias.cs`; Inv `…Application/Traslados/Interno/EntradaYPresupuestoDeTraslados.cs` | AC-BUS-22 · `SugerenciasWebTests` (textos pendientes y paso del ingreso), `SugerenciasDeBusquedaTests`, `ApiDeBusquedaDeTrasladosTests` | Cumple |
| BUS-23 | `infra/nginx/nginx.conf`; registros de Api sin consulta | AC-BUS-23 · `NginxDelBordeTests`, `SugerenciasWebTests` y pruebas de ambos servicios | Cumple |
| BUS-24 | Api `Carrito/EntradasHttpDelCarrito.cs` (`RegistrarAlcanceForzado`), `Gestion/ControladorDeGestion.cs`; App (alcance por sucursal) | AC-BUS-24 · pruebas de pedidos, devoluciones, envíos, biblioteca, gestión y traslados | Cumple |
| BUS-25 | App `Biblioteca/Interno/ConsultasDeBiblioteca.cs` | AC-BUS-25 · `BusquedaEnLaBibliotecaTests`, `PantallasDeBibliotecaTests` | Cumple |
| BUS-26 | Api `Web/CabecerasDeSeguridad.cs` y `no-store` en las acciones | AC-BUS-26 · pruebas de pantalla | Cumple |
| BUS-27 | App `Identidad/Interno/AdministracionDeUsuarios.cs` | AC-BUS-27 · `AdministracionDeUsuariosTests`, `BusquedaDeUsuariosPantallaTests` | Cumple |
| BUS-28 | Ídem | AC-BUS-28 · ídem | Cumple |

### Casos límite (spec §6)

| Caso | Prueba | Estado |
| :--- | :--- | :--- |
| Un texto solo con espacios equivale a no buscar | `TextoDeBusquedaTests.UnTextoVacioOSoloConEspaciosNoEsUnaBusqueda` | Cumple |
| Una obra dada de baja se encuentra por su título en las listas históricas | `BusquedaDelCatalogoPostgresTests` (ediciones de la gestión, también dadas de baja) | Cumple |
| Sugerencia con la sesión vencida: se rechaza, no redirige ni renueva, y la siguiente acción sigue WEB-25 | `SugerenciasWebTests`, `CargarSesionWebTests`, `SesionesWebPostgresTests` | Cumple |

## 3. Revisiones

Sobre las pantallas (T15 a T20) hubo 3 hallazgos Importantes de seguridad y 2 de arquitectura, corregidos con prueba primero (`7c273661` a `df33d78a`). La segunda pasada de `security-reviewer` y `arch-reviewer` sobre esos arreglos no halló Bloqueantes ni Importantes. De sus Menores, `008e8376` corrige la cuenta forzada en las listas de gestión (y, de la primera pasada, el origen y destino de traslados validados tras buscar); el resto está en `progress/hallazgos.md`. `008e8376` no volvió a pasar por los revisores.

## 4. Diferencias y observaciones

- Pendiente: batería completa y matriz de trazabilidad.
- La paginación sin guiones se recorre de punta a punta solo en el catálogo; en las demás listas la cubren las pruebas de sus pantallas (el entorno E2E no tiene filas suficientes).
- En la primera tanda E2E, el Inventario rechazó con 401 durante unos segundos tras arrancar y la gestión entró en un bucle de redirecciones; al repetir, en verde. Anotado como Menor heredado.
- Los Menores abiertos de esta spec están en `progress/hallazgos.md`.
