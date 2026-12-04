# 2026-12-04 — Ensayo de restauración de respaldos, spike T01 (rama `claude/sleepy-zhukovsky-772c86`)

## Qué se hizo

- `scripts/ensayo-de-restauracion.sh`: baja de R2 (solo lectura, `respaldos-lector`) la copia diaria cifrada elegida por su nombre anotado (o `--ultima`, solo para el ensayo) y su archivo de cambios, comprueba la suma, descifra con la clave por la entrada estándar (solo si corresponde a la custodia), extrae con `extraer-respaldo.sh`, prepara el archivo con `descifrar-wal.sh` y restaura en un PostgreSQL desechable sin red (motor `docker`, con la imagen publicada y `linux/arm64` por defecto según D12; motor `local` para una VM o distro de ensayo y para la prueba). Sin montar carpetas del equipo: lo restaurado pasa por tubería a un volumen de Docker. Se niega a correr con un agente o una integración continua, con la carpeta de trabajo ya usada o sin declarar el volumen cifrado; destruye todo al terminar (también con `Ctrl+C`).
- `infra/respaldos/ensayo-comprobaciones.sql` (solo lectura, la misma que la persona puede correr sobre la base viva para comparar): huella del esquema, esquemas, índices, restricciones sin validar, filas de cada tabla, último pedido, último pago, pagos sin resolver y latido. Los pasos de migración no dejan tabla de historial, así que la huella sustituye a «migraciones aplicadas».
- Mide el RPO (latido restaurado frente al instante de listar el archivo; solo la copia: su antigüedad) y el RTO (por fase y total), con los objetivos de PLA-10 (15 min, 24 h, 4 h); `pg_amcheck` en todas las bases; comprueba que PostgreSQL leyó todo el archivo (último segmento restaurado) y que la línea de tiempo es nueva. Veredictos `CONVERGE`, `CONVERGE CON AVISOS`, `NO CONVERGE`.
- Escribe un informe local (con el nombre de la copia) y una constancia de solo contadores en `progress/ensayos/local/` (la constancia se niega a escribirse si trae algo parecido a una suma, un identificador o un correo: la prueba de constancia de `progress/ensayos/` lo vigila).
- Prueba `EnsayoDeRestauracionTests` (4: con archivo de cambios con RPO y RTO, sin archivo, con `--hasta`, y las guardas: agente, clave ajena, copia alterada, copia inexistente, carpeta usada, sin volumen cifrado, argumentos inválidos), contra el almacén simulado y la imagen de PostgreSQL de `infra/postgres`; verifica además que la clave y las credenciales no salen en ninguna salida ni archivo.
- Revisión de seguridad aislada (`security-reviewer`): sin Bloqueantes y 1 Importante, corregido (el claro con el motor docker vive en el almacenamiento de Docker: ahora no vale tmpfs, se exige el volumen cifrado y se niega con Docker remoto o sin digest); también se corrigieron `tablespace_map`, validación de `backup_label`, credenciales fuera del entorno tras la descarga, `bash -x`, `--informe` dentro del repositorio y tiempos acotados del SQL. Quedan como observaciones: la heurística de agente es de variables de entorno y no hay `--memory` en el contenedor.
- Guía §15.4 (fila T01) y nueva §15.4.1 con el paso a paso, lo que hace la persona con sus claves, el resultado esperado y la tabla de síntomas; `infra/respaldos/README.md`; plantilla con el resultado esperado en `progress/ensayos/2026-12-04-T01-restauracion.md`.

## Validación

`dotnet build BabelHub.sln -warnaserror` sin avisos, `dotnet run --project tools/SpecCheck` (30 specs, 0 avisos), escáner de secretos sin hallazgos, `EnsayoDeRestauracionTests` 4/4 y el resto de la colección de respaldos y la constancia de ensayos en verde. Corrida real del motor `docker` de punta a punta en WSL (imagen `postgres:17-alpine` nativa, objetos de prueba en un almacén local y clave desechable): `CONVERGE CON AVISOS` (los avisos son las tablas clave que el escenario de prueba no tiene) y el equipo quedó sin contenedores, volúmenes ni carpetas del ensayo.

## Hallazgos al probarlo (corregidos)

- Con el binario de Docker de Windows invocado desde WSL, `docker info` consumía la entrada estándar y se perdía la clave: todas las órdenes de Docker que no necesitan entrada llevan `</dev/null`.
- La imagen oficial de PostgreSQL arranca como `root`; con `--entrypoint postgres` hay que pasar `--user postgres`.
- `pg_switch_wal()` no cambia de segmento si el actual está vacío (justo tras `pg_basebackup`): la prueba de `--hasta` toma el segmento anterior al actual.

## Lo que no se probó

- R2 real, la clave y la custodia reales, la emulación `linux/arm64` (no se descargó la imagen ARM de PostgreSQL 17) y la restauración sobre la base y las VMs de producción: es el spike T01 que ejecuta la persona responsable (T29 y T31 siguen pendientes).
- El tiempo y el tamaño reales (RTO, RPO, descarga) con los datos de producción.

## Pendiente

- La persona ejecuta las tres corridas de la guía §15.4.1, pega las constancias en `progress/ensayos/AAAA-MM-DD-T01-restauracion.md`, decide D12 y rota `respaldos-lector`.
- Si D12 resulta inviable: VM ARM efímera o copia lógica complementaria (alternativas de la spec).
- Seguimiento: correr el migrador y la comprobación de salud de los dos servicios sobre la base restaurada (T29/T31).
