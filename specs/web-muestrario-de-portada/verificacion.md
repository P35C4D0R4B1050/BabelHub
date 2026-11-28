---
spec: web-muestrario-de-portada
fecha: 2026-11-28
---

# Verificación — Muestrario automático de la portada

## Resultado: No converge

El comportamiento de la portada cumple. Faltan la meta de carga fuera de la condición de diseño (MUE-14), el rechazo por límite según WEB-24, la batería completa y la revisión de seguridad en contexto aislado. La spec sigue en `InProgress`.

Código verificado: rama `claude/great-davinci-62299a` en `1bbdf5b9` (con `claude/v014` en `73756da0` fundida). Verificó quien implementó; no se usaron agentes revisores.

## 1. Comprobaciones automáticas

| Comprobación | Comando | Resultado |
| :--- | :--- | :--- |
| Compilación sin advertencias | `dotnet build BabelHub.sln -warnaserror` | Correcta |
| Pruebas unitarias | `dotnet test tests/unit/…` | E-commerce 5609/5609; Inventario 2528/2528 |
| Integración del área y pantallas | `dotnet test tests/integration/…` filtrado a Web, Catálogo, Api, copias de adaptadores y repositorios de alertas | 1599/1599; tras los últimos cambios de pruebas, Catálogo y portada 211/211 |
| Batería completa | `dotnet test BabelHub.sln --filter "Categoria!=Lanzamiento&Categoria!=Guiones"` | **No ejecutada**: la corre la coordinación una vez, tras fundir |
| Prueba de arquitectura | `dotnet test tests/architecture` | 284/284 |
| Specs, planes, tareas y trazabilidad | `dotnet run --project tools/SpecCheck` | 1 error: `specs/TRACEABILITY.md` desactualizada (la regenera la coordinación) |
| Búsqueda de secretos | `git grep -nIiE "password\s*=\|api[_-]?key\s*=\|secret\s*=" -- src` | 2 coincidencias, ninguna en archivos de esta feature |
| Archivos del cambio | `git diff --stat 230926c0 e63cd5ef` | Sin `.env`, archivos digitales ni datos personales; los datos de prueba son ficticios |
| E2E (antes de fundir `73756da0`) | `tests/e2e/catalogo/portada.spec.ts`, entorno propio con 200 obras e Inventario que tarda 5 s | Accesibilidad en escritorio, teléfono y WebKit (sin teclado en WebKit); límite y percentil 75 en escritorio y teléfono |

## 2. Requisito por requisito

Rutas de código relativas a `src/BabelHub.Ecommerce/`. `Serie` = `BabelHub.Ecommerce.Domain/Catalogo/SerieDeLaPortada.cs`; `Caso` = `…Application/Catalogo/Interno/MuestrarioDeLaPortadaDeLaAplicacion.cs`; `Lecturas` = `…Infrastructure/Catalogo/LecturasDelCatalogoPostgres.cs`; `Vista` = `…Api/Areas/Tienda/Views/Inicio/Index.cshtml`; `Inicio` = `…Api/Areas/Tienda/Controllers/InicioController.cs`. Pruebas: `U` unitarias de `Catalogo`, `I` integración, `E` `tests/e2e/catalogo/portada.spec.ts`.

| Requisito | Evidencia en código | Criterio y prueba | Estado |
| :--- | :--- | :--- | :--- |
| MUE-01 | `Serie:31`, `Lecturas:103` | AC-MUE-01 · U `SerieDeLaPortadaTests`, I `LecturasDeLaPortadaPostgresTests` | Cumple |
| MUE-02 | `Serie:50`, `Vista:15,36` | AC-MUE-02 · U `SerieDeLaPortadaTests`, I `PantallaDeInicioTests`, I (orden y empate en la base) | Cumple |
| MUE-03 | `Serie:50`, `Vista:63` | AC-MUE-02 · U `SerieDeLaPortadaTests` | Cumple |
| MUE-04 | `Serie:50`, `Caso:90` | AC-MUE-03 · U `SerieDeLaPortadaTests` | Cumple |
| MUE-15 | `Serie:19,37`, `Caso:114` | AC-MUE-15 · U `MuestrarioDeLaPortadaTests` (una sola consulta de 50) | Cumple |
| MUE-05 | `Lecturas:121`, `Caso:102`, `Inicio:60` | AC-MUE-04 · I base y pantalla, U orden, E abre una colección | Cumple |
| MUE-06 | `…Views/Shared/_CeldaDeObra.cshtml` | AC-MUE-05 · I `PantallaDeInicioTests` | Cumple |
| MUE-07 | `Vista:66,82` | AC-MUE-04 · I pantalla, E «Todos los digitales» | Cumple |
| MUE-08 | `Vista` (cada sección condicionada) | AC-MUE-06 · I pantalla, U listas cortas | Cumple |
| MUE-16 | `Caso:78`, `Inicio:50` | AC-MUE-16 · U y I pantalla | Cumple |
| MUE-09 | `Caso:73`, `Inicio:47` | AC-MUE-07 · I pantalla con catálogo caído y lento, y su recuperación | Cumple |
| MUE-17 | `Caso:72,87`, `…Infrastructure/Catalogo/RegistroDeFallasDeLaPortada.cs:19` | AC-MUE-17 · I `RegistroDeFallasDeLaPortadaTests`, pantalla, y alerta guardada con la composición real (`ComposicionDelCatalogoTests`) | Cumple |
| MUE-10 | `Caso:87,90`, `Inicio:62` | AC-MUE-08 · U y I | Cumple |
| MUE-11 | `Caso:133`, `Inicio:44`, sin memoria de la selección | AC-MUE-09 · U edición que no se ofrece, I lectura siguiente tras vencer y dar de baja | Cumple |
| MUE-12 | Contrato sin parámetro de persona (`IMuestrarioDeLaPortada`) | AC-MUE-10 · I misma selección con y sin sesión de cliente, sin cookies nuevas | Cumple |
| MUE-13 | `Vista`, `…Api/Web/Estilos/app.css` | AC-MUE-11 · E sin guiones, teclado, movimiento reducido, 375 y 1280 px, dos temas, imagen caída, axe sin críticos ni serios; I sin guiones ni estilos en línea | Cumple |
| MUE-14 | `Caso:38`, `Inicio:40` | AC-MUE-12 · E percentil 75 de 8 visitas | **Parcial** (diferencia 1) |

Casos límite (§6): menos obras que las secciones (U y AC-MUE-06) e imagen que no carga (E): probados.

Reglas de §5: stock confirmado con la respuesta reutilizada dentro de su vigencia, número de la colección, subtítulo sin promesa de entrega inmediata y precios del catálogo: cumplen. Límites de SEG-18: probado (E, la solicitud 61 se rechaza con `Retry-After` y vuelve al pasar); su presentación según WEB-24, **parcial** (diferencia 2).

Reglas transversales: capas y referencias (arquitectura en verde); página pública sin alcance por sucursal; solo lecturas, sin auditoría de operaciones; fallas simultáneas acotadas (200 registros concurrentes dan una publicación por motivo); estados vacío y no disponible; paridad con `tienda-inicio.html` revisada en capturas a 1280 px (claro) y 375 px (oscuro).

## 3. Diferencias encontradas

| # | Diferencia | Qué se hizo |
| :--- | :--- | :--- |
| 1 | MUE-14: el percentil 75 del LCP cumple con compresión en el borde (2,03 s escritorio, 2,26 s teléfono; CLS 0,002; INP ≤ 56 ms). Sin compresión, en local, sale entre 2,9 y 3,0 s (medido con la espera de 800 ms). `infra/nginx` no comprime. | Corregido lo propio: espera de disponibilidad a 500 ms (R04), sin esperar la lista de sucursales y destacado sin entrada transparente. Queda configurar o confirmar la compresión en el despliegue y volver a medir (hallazgo, `transversal-plataforma`). |
| 2 | §5: al superar el límite de visitante, el navegador recibe el `application/problem+json` en crudo; trae motivo y espera, pero no es la pantalla de WEB-24. Es anterior a esta feature. | Hallazgo para `web-base` y `transversal-seguridad`. |
| 3 | Cambios que la spec no pide: aviso de disponibilidad dudosa (CAT-12), celda compartida con el catálogo, etiqueta de disponibilidad en varias líneas, y motivos de alerta también en `Shared` y en el Inventario. | Anotados en `decisiones-de-implementacion.md`. |
| 4 | Observado una vez: una lectura del catálogo superó 1 s en una ráfaga de 60 cargas en el equipo de desarrollo. | Hallazgo Menor para la prueba de carga. |

## 4. Conclusión

No converge todavía: faltan la batería completa y regenerar la matriz (coordinación), la compresión en el borde con su nueva medición (diferencia 1), la pantalla del límite (diferencia 2) y `security-review` en contexto aislado antes de pasar a `Done`.
