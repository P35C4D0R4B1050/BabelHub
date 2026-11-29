# Tablero de coordinación de los carriles

Lo mantiene **el coordinador** (la sesión raíz «BabelHub documentación y specs»); los carriles lo **leen al empezar cada turno** y no lo editan: lo que necesiten de otro carril lo dejan en su informe de bloque y en `progress/hallazgos.md`, y el coordinador lo traslada aquí. Complementa `progress/bloques.md` (qué bloques hay) con **quién hace qué ahora, qué espera a quién y cómo se integra**. Última actualización: 2026-11-21 (cierre).

## 1. Protocolo (obligatorio para todos los carriles)

1. **Al empezar un turno:** `git merge main` (la identidad de git ya está configurada en el repositorio), leer este tablero y el último informe del carril.
2. **Un commit por tarea**, `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`, sin `push`, sin tocar `BabelHub.sln`, `progress/CHANGELOG.md`, `progress/bloques.md`, `specs/TRACEABILITY.md` ni la memoria (los integra el coordinador).
3. **Al cerrar un bloque:** validación del área, revisores (`security-reviewer` y `arch-reviewer` en nivel C, `arch-reviewer` en E), informe en `progress/log/`, y un mensaje de una línea al coordinador con la rama y el último commit. **El coordinador funde, valida `main` y asigna lo siguiente**: un carril no se queda esperando sin decir qué le falta.
4. **Integración completa (`dotnet test` de integración, ~20 min, con Docker):** la corre el coordinador sobre `main` tras cada fusión; los carriles corren solo las pruebas de su área, y la integración completa de su bloque solo cuando el coordinador lo indique (turnos), para no competir por la máquina.
5. **Dependencias entre carriles:** si necesitas algo de otro carril, usa un doble que **falle cerrado**, deja la guarda de producción que impida publicar sin lo real, regístralo con dueño y fase y sigue. Nunca declares tú un puerto que corresponde a otro carril; nunca agregues excepciones a una regla de arquitectura.
6. **Cambios a `BabelHub.Shared` o al contrato v1:** solo aditivos, en commit propio, con la decisión registrada en `docs/03-diseno-de-software/08-contratos-entre-servicios-v1.md` y aviso al coordinador.
7. **Paradas:** decisión de negocio, hallazgo de seguridad Bloqueante o Importante sin arreglo, puerta que falla o conflicto entre carriles → una pregunta corta al coordinador.

## 2. Carriles y su siguiente encargo

| Carril | Sesión | Ahora (2026-11-20, mediodía) | Después |
| :--- | :--- | :--- | :--- |
| **A — Transversales** | carril-a-contratos-de-pl | COMP-1 cerrado (auditoría y claves de Identidad en el E-commerce); hallazgos Importantes abiertos de plataforma del Sprint 2 (TRA-22, SEG-31, tope de 24 correos, IDE-7) y `spec-verify` de identidad, auditoría y seguridad | PLA-R2 a R4 y spikes (fuera del Sprint 2) |
| **B — Carrito y Pedidos** | carril-b-inv-2d-ajustes | ECO-6g: T33–T36 con módulos reales, T41 (E2E de personal y `ui-review`), Menores acumulados, E2E del carrito mixto/digital/visitante; `spec-verify` de pedidos y carrito | — |
| **C — Pagos, reclamaciones y web** | carril-c-cat-logo-eco-2a | Pagos T31 (T37/T38 esperan B05), reclamaciones T22, WEB-2 `ui-review`/E2E, resto de `web-base` (FUE-09/FUE-11 diferidas) y `spec-verify` | — |
| **V — Envíos y devoluciones** | carril-v-relevo (`local_119e83ae-…`) | ECO-10d revisores, devoluciones T23–T34, envíos T14b/T20/T21b/T22/T24 y `spec-verify` | — |
| **Biblioteca (ECO-8)** | carril-biblioteca | T01–T24 en main; T25 (E2E + `ui-review`) y `spec-verify` | — |
| **Evidencias** | carril-evidencias | OAS-1, K6-1, cobertura y DOC-1 hechos; rampa final 50→2000 con 0,6/0,4/512m (espera Docker) e informe final de la rúbrica | — |
| **Rendimiento** | reducir-el-costo-por-sol | Cerrado: ~31 → ~18 sentencias por solicitud; memoria opt-in apagada (DD-17) | — |

**Estado de cierre (2026-11-21):** todos los carriles cerrados; ver `progress/bloques.md` («Estado de cierre») y `progress/relevos/coordinador.md`.

## 3. Qué espera a quién

| Quién espera | A quién | Qué | Estado |
| :--- | :--- | :--- | :--- |
| B (Carrito T25b) | A | `IClienteDelInventario` con consulta previa, reservar y liberar (contrato v1 de reservas) | **entregado por A y en main** (IDE-4 e IDE-8) |
| B (Carrito T26c) | A | Políticas de límite de Carrito en `Plataforma`; acciones de auditoría de Carrito en `AccionesAuditables`; lectura con bloqueo de la marca de cancelación y consentimiento de WhatsApp en Identidad; alertas | **entregado por A y en main** (IDE-4 e IDE-8) |
| C (Pagos) | A | `INotificador` de Notificaciones (NOT-1 a NOT-4) y las plantillas de correo de Pagos en el catálogo de `Plataforma` | pendiente |
| C (Reclamaciones) | A | Estado de cuenta de Identidad (`IEstadoDeCuenta`) y contrato público de Identidad | IDE-2 a IDE-7 hechos y en main |
| `web-base` T28–T31 | A | Identidad IDE-3 a IDE-5 y Auditoría (hecha) | **listo para empezar** (Identidad en main); falta dueño: ver tabla de carriles |
| Todos (`Program.cs`) | A | Verificador de tokens de Identidad (IDE-8) y la base: bloque de composición único de los dos `Program.cs` (Auditoría, Fuentes, Reservas, Ajustes, Traslados, Catálogo, Carrito, Pagos, Sesión web) | después de IDE-8 |
| Pagos y Pedidos | B | Contrato público de Carrito fijado en `progress/decisiones-delegadas.md` (DD-07) | hecho |
| Biblioteca (ECO-8) | B | `IPosesionDeEdiciones.Posee` → `ResultadoDePosesion` (DD-06) | hecho |

### Huecos que dejó la verificación FIN-1 (2026-11-19; detalle en `specs/<spec>/verificacion.md`)

| Spec | Resultado | Hueco | Dueño |
| :--- | :--- | :--- | :--- |
| `inventario-ajustes` | Converge | Composición de `Ajustes` en el `Program.cs` del Inventario | bloque de composición |
| `inventario-fuentes` | No converge (3 Parciales) | AC-FUE-08 (k6, FIN-2); FUE-09 y FUE-11 sin dueño en `web-base` (búsqueda por título, autor o ISBN, y encargado asignado); composición de `Fuentes` | persona (FUE-09/11), FIN-2, composición |
| `inventario-traslados` | No converge solo por TRA-22 | `IDestinatariosDeAlertas` del E-commerce solo devuelve administradores centrales: logística no recibe la alerta de 48 h | **A** (con IDE-5/NOT) |
| `inventario-seleccion-fuente` | No converge (3 Parciales) | SEL-03 y SEL-24 sin prueba (**V**, solo tests); SEL-39 validación de la clave antes del alcance (**B**, corregir el código; la spec manda) | V y B |
| `transversal-seguridad` | No converge (3 Parciales) | Tope de 24 correos (AC-SEG-23): prueba (**V**) y adaptador de correo de producción (**A**, IDE-7); SEG-31 solo en reserva y reclamación, no en registro ni ingreso (**web-base** WEB-2 T28) | V, A, C/web |
| `transversal-auditoria` | No converge (16 Parciales) | Todos por piezas de otras specs (Identidad, correo, Pedidos, Envíos, Devoluciones, Biblioteca, Notificaciones) y por la composición; etiquetas AC-AUD-09 y 25 (**V**); hora de Lima (persona) | cada spec dependiente |

## 4. Decisiones de la persona

Pendientes: tareas externas B03 a B07 y spikes T01 a T05 de `transversal-plataforma` (fuera del Sprint 2). Tomadas (2026-11-19 y 20): tope de reserva de 20 unidades por línea y 30 líneas (DD-16), residual de 75 minutos, desvío de la hora de Lima registrado, lista de contraseñas SecLists, memoria de referencias del Inventario apagada y dimensionamiento 0,6 CPU/512 MB para el Inventario y 0,4 CPU para PostgreSQL (DD-17), FUE-09 y FUE-11 diferidas. Anteriores: umbral de 50 bloqueos por ventana de 15 minutos; D18 y D19 (cambios aditivos al contrato v1); delegación al carril B de los hallazgos de `ecommerce-carrito-checkout` (`progress/decisiones-delegadas.md`).

## 5. Entorno

Docker Desktop guarda su disco en `D:\Docker\wsl\disk` (enlace desde `C:`); si una integración da cientos de `DockerUnavailableException`, Docker está parado: avisar al coordinador, no reiniciar procesos. Un solo conjunto de pruebas de integración a la vez en toda la máquina.

## 6. Política de navegadores de los E2E (decisión de la persona, 2026-11-20)

- **Obligatorios (puerta de cierre):** Chromium de escritorio, Chromium en teléfono y WebKit (si la caché de Playwright lo tiene). Un fallo ahí bloquea el cierre del bloque.
- **Firefox: informativo, no indispensable.** Se ejecuta si el entorno lo permite (hoy `firefox.exe` está bloqueado por el sistema: «Permission denied»; no se toca la seguridad del equipo). Un fallo solo de Firefox se registra como hallazgo (Menor, con dueño y fase) y **no reabre un bloque cerrado**, salvo que revele un defecto real de estándares o accesibilidad que también afecte a los demás.
- Los proyectos de Playwright de cada carril declaran Firefox como proyecto opcional (se omite si no inicia), sin debilitar ninguna aserción de los obligatorios.

## 7. Plan del Sprint 2 (decisión de la persona, 2026-11-19)

Entrega del código y de la evidencia de atributos de calidad el **28 de noviembre**. Alcance: se hace el recorrido de compra y la **biblioteca digital (ECO-8)**; se **difieren** `asistente-compra-ia` (ECO-12) y `web-indice-infinito` (ECO-13). Calendario, bloques de evidencia (OAS-1 OpenAPI, K6-1 pruebas de carga hasta 2000 usuarios virtuales, DOC-1 base de datos y caché, cobertura), control de tokens (relevos de chat, fusiones en lote) y riesgos: `docs/07-proceso-de-desarrollo/06-plan-sprint-2.md`. Nadie empieza asistente ni índice infinito; A no debe tomar ECO-8 (va a un carril nuevo por relevo).

## 4. Agentes y canales desde el 2026-11-27

Sustituye a las tablas de las secciones 2 y 3, que son historia del Sprint 2.

| Agente | Sesión o rama | Se ocupa de | No hace |
| :--- | :--- | :--- | :--- |
| **Coordinadora** | `local_94eb9c07-…` | Prioridades con la persona, carriles de desarrollo, integración, publicación en `main` y etiquetas (solo si la persona lo pide). | Programar lo que corresponde a un carril; dar pasos de despliegue. |
| **Guía en vivo** | `local_49bd6f45-…` | **Todo lo de despliegue** (decisión de la persona, 2026-11-27): aprobaciones del lanzamiento, almacenes, secretos, VMs, actualización, catálogo, stock, cuentas de prueba y comprobaciones en producción. | Código y specs: los reporta a la coordinadora. |
| **Carril de compra** | `claude/dazzling-lewin-3cbe83` | Compra desde la ficha. Terminado e incluido en `v0.1.2`. | — |
| **Carril de acceso** | `claude/acceso-v012-7467d0` | Contraseñas, QR del segundo factor, enlace del personal y mínimo de 10. Será `v0.1.3`. | Publicar. |

**Canales.** Los agentes se escriben por mensajes entre sesiones. Un aviso entre agentes informa: no reemplaza la autorización de la persona. La colaboración con un segundo agente en la interfaz se retiró el 2026-11-28.

## 5. Versión 0.1.4 (desde el 2026-11-28; prevalece sobre §2)

Rama de integración: `claude/v014` (local). Alcance y decisiones: `decisiones-delegadas.md`, DD-177 a DD-181. Como máximo **tres carriles a la vez**. Cada carril parte de `claude/v014`, hace commits en su rama, sin `push`, y avisa a la coordinación con rama y último commit; la coordinación funde e integra `progress/CHANGELOG.md` y `specs/TRACEABILITY.md`.

| Carril | Qué hace | Archivos que solo él toca |
| :--- | :--- | :--- |
| Prototipo v3 (Opus) | Ajustes de las observaciones del 2026-11-28 | `prototype/ui-v3/` |
| Identidad visual (Opus) | Lleva el prototipo a las pantallas existentes (spec `web-base`) y corrige los hallazgos de pantallas del 2026-11-28 | Vistas existentes, `wwwroot/`, estilos, `docs/06-experiencia-de-usuario/01` y `12` |
| Specs de 0.1.4 (Sonnet) | Specs, planes y tareas de paneles, búsqueda en tablas, indicadores, muestrario y comprobantes de demostración (DD-182 a DD-184) | `specs/` nuevas o reabiertas (salvo `web-base`) y el resto de `docs/` |

Después de las specs, los carriles de servidor y pantallas nuevas ocupan los puestos que se liberen.

**Relevo en modo automático (DD-199, desde las 05:08 del 2026-11-28).** Orden de trabajo: paneles, muestrario, indicadores, búsqueda y comprobantes. Cada carril, al terminar, recibe de la coordinación su siguiente encargo (el servidor sigue con el E-commerce de paneles y el servidor de indicadores; las pantallas, con las de indicadores). Máximo tres a la vez (DD-181). Con el uso semanal en 92 % no se encarga nada nuevo: se deja cada rama compilando, se integra y se anota lo pendiente.

**Pausa (2026-11-28, por la mañana), pedida por la persona.** Termina el modo automático (DD-199). Los tres carriles de código reciben la orden de detenerse sin descartar trabajo y no se encarga nada nuevo hasta que la persona lo pida.

| Parte | Integrado en `claude/v014` | En su rama, sin integrar |
| :--- | :--- | :--- |
| Identidad visual, prototipo y las cinco specs | Sí | — |
| Paneles: Inventario (T01–T08), contratos (T09) y separación del carrito | Sí | — |
| Paneles: E-commerce (T10–T16 confirmadas) | No | `claude/sleepy-haslett-3c1587` (`0c7af66e`). Sin confirmar en su worktree: ajuste del anfitrión y pruebas nuevas; faltan 2 hallazgos Importantes de las revisiones y terminar integración y E2E |
| Paneles: pantallas (T17–T21 hechas; faltan T22–T25) | No | `claude/pantallas-paneles-8432b2` (`d94963a8`, árbol limpio; informe `paneles-carril-p-informe.md`) |
| Muestrario (T01–T05 confirmadas) | No | `claude/great-davinci-62299a` (`e63cd5ef`, árbol limpio). Falta arreglar una prueba nueva inestable con carga, repetir la batería completa y `spec-verify` |
| Indicadores, búsqueda y comprobantes | Sin programar | — |

Para retomar: leer el informe de cada carril; fundir primero el muestrario, luego el E-commerce de paneles y al final sus pantallas (las implementaciones reales se registran antes de `AgregarContratosPendientesDeLosPaneles`); compilar y correr `dotnet test BabelHub.sln --filter "Categoria!=Lanzamiento&Categoria!=Guiones"`.

**Reanudación (2026-11-28, 15:22), pedida por la persona.** Los tres carriles cierran su parte sin correr la batería completa; la coordinación la corre una vez tras fundir. Orden de fusión: muestrario, E-commerce de paneles y pantallas. DD-199 (modo automático) terminó con la pausa: las preguntas de negocio vuelven a la persona.

**Pausa (2026-11-28, noche), pedida por la persona.** No se encarga ni se reanuda nada hasta que lo pida. Sustituye al estado de la pausa de la mañana.

| Parte | En `claude/v014` | Falta |
| :--- | :--- | :--- |
| Identidad, paneles y muestrario | Integrados (specs de paneles y muestrario en `Done`) | — |
| Indicadores | Integrados; su cierre a `Done` (`4317dcc8`) está en la rama de pantallas | Fundir y regenerar la matriz |
| Búsqueda | Contratos y servidor integrados | Pantallas T15–T20 en `claude/pantallas-paneles-8432b2`; T21 y 3 hallazgos Importantes de seguridad (cupo de sugerencias sin contar las peticiones cortadas, sesión vencida que hace perder lo escrito y texto buscado en el registro de errores de Nginx); `spec-verify` |
| Boletas y facturas | T01–T14 integradas | T15 en `claude/great-davinci-62299a` con sus revisiones; pantallas T16–T20 en `claude/sleepy-haslett-3c1587`; T21 (activación), T22 y `spec-verify` |
| Versión | Última batería completa en `528cf6db` (verde salvo 2 fallas de entorno) | Batería final con `Guiones`, guía §15 de `v0.1.2` a `v0.1.4`, PR, etiqueta y despliegue (con permiso de la persona) |

Abierto desde antes y a decidir antes de publicar: ningún anfitrión reaplica las supresiones tras restaurar un respaldo (`hallazgos.md`). Uso semanal al pausar: 84 % o más (se renueva el 2 de diciembre).

**Reanudación (2026-11-28, 20:45), DD-202.** Carriles nuevos y ligeros (las sesiones anteriores tenían el contexto muy lleno): «Cerrar la búsqueda», desde `claude/pantallas-paneles-8432b2`, y «Cerrar las boletas», desde `claude/sleepy-haslett-3c1587` y `claude/great-davinci-62299a`. El trabajo sin confirmar sigue en los worktrees antiguos hasta que lo recojan.

**Estado (2026-11-28, noche).** `v0.1.4` integrada y verificada en `claude/v014`; sin publicar. Sigue: permiso para publicar, CI, etiqueta, lanzamiento, revisión visual de la persona y despliegue con la guía §15.6.
