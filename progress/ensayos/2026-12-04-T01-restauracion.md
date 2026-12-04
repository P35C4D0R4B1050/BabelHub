# T01 — Ensayo de restauración de respaldos (2026-12-04)

**Estado: preparado, SIN EJECUTAR.** Lo prepara el agente (script, comprobaciones, prueba automatizada y guía); lo ejecuta la persona responsable con sus claves, porque el agente no tiene ni debe tener la clave de `age`, las credenciales de R2 ni acceso a la base viva. Hasta que una corrida diga `CONVERGE` **no hay respaldos probados** (RNF24, PLA-10) y no se debe aceptar dinero real (guía §15.8, etapa B).

- Procedimiento paso a paso: `docs/07-proceso-de-desarrollo/08-guia-primer-despliegue.md`, §15.4.1.
- Script: `scripts/ensayo-de-restauracion.sh` · comprobaciones SQL (solo lectura): `infra/respaldos/ensayo-comprobaciones.sql` · prueba: `EnsayoDeRestauracionTests` (`AC-PLA-10`, `AC-PLA-17`).
- Cubre: spike T01 de `specs/transversal-plataforma/tasks.md` (PLA-10, AC-PLA-10; decisión D12). **No** cubre T29 ni T31 (restaurar sobre una VM, volver a abrir los dos servicios con su comprobación de salud, migrador, orden de apertura, volumen cifrado efímero T05).

## Resultado esperado

Cada corrida termina con `CONVERGE` y 0 avisos (las tablas clave existen en las dos bases y las dos tienen latido):

| Dato | Esperado |
| :--- | :--- |
| Descifrado y suma | La copia se descifra con la copia fuera de línea de la clave y su suma es la de su nombre; la clave corresponde a la custodia. |
| Archivo de cambios | Segmentos seguidos de la línea de tiempo de la copia, sin huecos (`descifrar-wal.sh` con código 0). |
| Recuperación | El clúster arranca en el contenedor sin red, sale de la recuperación y la línea de tiempo nueva es mayor que la de la copia; el último segmento restaurado es el último preparado. |
| Integridad | `pg_amcheck` en `ok` en todas las bases; sin restricciones sin validar. |
| Tablas clave | `pedidos.pedidos`, `pedidos.lineas_de_pedido`, `pedidos.anulaciones`, `pagos.intenciones` y `pagos.intentos` (ecommerce); `reservas.reservas`, `fuentes.stock`, `ajustes.ajustes` y `traslados.traslados` (inventario) presentes, con filas casi iguales a las de la base viva. |
| Último pedido y último pago | Con archivo de cambios, de hace pocos minutos; solo con la copia, del día de la copia. |
| Migraciones | Los pasos de migración son repetibles y no dejan tabla de historial: se compara la **huella del esquema** y los esquemas presentes (iguales a los de la base viva si no hubo un despliegue con migraciones tras la copia). |
| **RPO** | Con archivo de cambios: entre 5 y 10 minutos (objetivo ≤ 15 min); solo con la copia: su antigüedad (objetivo ≤ 24 h). |
| **RTO** | ≤ 4 h medido por el script. En x86 nativo, de minutos a una hora según el tamaño; en `linux/arm64` emulado, bastante más (ese número es lo que T01 debe registrar para D12). |

## Qué hace la persona con sus claves

1. Tener a mano la copia fuera de línea de la clave de `age` (la memoria USB) y pasarla **por la entrada estándar** (`< /mnt/<unidad>/age-clave-privada.txt`); nunca copiarla al equipo, al repositorio ni al chat.
2. Tener `~/.config/babelhub/r2-lector.env` (permisos 600, solo las variables `RCLONE_CONFIG_LECTOR_*` de `respaldos-lector`).
3. Llenar el destinatario público en `infra/respaldos/custodia.md` o en una copia suya (`--custodia`).
4. Elegir un volumen cifrado o memoria para `--trabajo` y declararlo con `--volumen-cifrado`; tener unos 10 GB libres.
5. Activar la integración de WSL de Docker Desktop, bajar la imagen de PostgreSQL publicada por digest (`IMAGEN_POSTGRES`) y tener anotado el nombre completo de una copia reciente (guía §14).
6. Correr las tres corridas de la guía (arm64 con archivo de cambios, `--sin-wal` y `--plataforma nativa`), pegar aquí las constancias y decidir D12.
7. Al terminar: comprobar que no quedó nada (`docker ps -a`, `docker volume ls`, la carpeta de trabajo), **rotar `respaldos-lector`** y no pegar claves, tokens, el nombre de la copia ni el informe local en el repositorio ni en el chat.

## Resultado (la persona lo llena)

Pega aquí la constancia de cada corrida (`progress/ensayos/local/…-T01-constancia.md`: solo contadores, sin sumas ni identificadores) y completa:

| Corrida | Fecha | Veredicto | RTO medido | RPO medido | Avisos |
| :--- | :--- | :--- | :--- | :--- | :--- |
| 1. `linux/arm64`, con archivo de cambios | (pendiente) | (pendiente) | (pendiente) | (pendiente) | (pendiente) |
| 2. `--sin-wal` | (pendiente) | (pendiente) | (pendiente) | (pendiente) | (pendiente) |
| 3. `--plataforma nativa` | (pendiente) | (pendiente) | (pendiente) | (pendiente) | (pendiente) |

- RTO real estimado de un desastre (lo medido + conseguir la clave + crear la VM + desplegar): (pendiente)
- Decisión D12 (¿el ARM emulado es viable? si no, VM ARM efímera o copia lógica complementaria): (pendiente)
- Hallazgos (a `progress/hallazgos.md` con dueño y fase): (pendiente)
- Rotación de `respaldos-lector` y limpieza comprobadas: (pendiente)

## Lo que no se pudo verificar al prepararlo

- R2 real (la API, `rclone` contra R2, el tamaño y el tiempo reales de descarga), la clave y la custodia reales, y la emulación `linux/arm64` (no se descargó la imagen ARM de PostgreSQL 17 en el equipo de preparación).
- Sí se verificó: la prueba automatizada contra un almacén simulado (motor `local`, 4 pruebas) y una corrida del motor `docker` de punta a punta en WSL (imagen `postgres:17-alpine` nativa, almacén local de objetos de prueba y clave desechable), que dejó el equipo limpio.
