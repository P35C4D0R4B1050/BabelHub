-- Comprobaciones de integridad del ensayo de restauración (T01; PLA-10, AC-PLA-10). SOLO LEE: ningún INSERT, UPDATE, DELETE ni DDL.
-- Las corre `scripts/ensayo-de-restauracion.sh` sobre cada base de negocio del clúster restaurado (ecommerce, inventario), y puede correrlas la
-- persona responsable, por su cuenta y también solo lectura, sobre la base viva para comparar (guía §15.4):
--   psql -X -q -At -F'|' -v ON_ERROR_STOP=1 -d <base> -f ensayo-comprobaciones.sql
-- Salida: una línea por dato, «clave|valor[|valor]». No imprime ningún dato personal ni identificador: solo contadores, estados e instantes.
-- Lo que no existe en la base (un esquema que esa base no tiene) sale como «ausente»; el script del ensayo lo trata como aviso.
SET TIME ZONE 'UTC';
SET statement_timeout = '15min';
SET lock_timeout = '5s';

-- Cuántas veces ha corrido cada paso de migración no se registra en una tabla (los pasos son repetibles, COMP-2): la huella del esquema (columnas
-- y tipos de todas las tablas de usuario) y los esquemas presentes sustituyen a «migraciones aplicadas». Con la misma versión desplegada, la huella
-- del restaurado debe ser igual a la de la base viva.
SELECT 'huella_del_esquema|' || coalesce(md5(string_agg(table_schema || '.' || table_name || '.' || column_name || ':' || data_type, ',' ORDER BY table_schema, table_name, ordinal_position)), 'vacia')
FROM information_schema.columns
WHERE table_schema NOT IN ('pg_catalog', 'information_schema') AND table_schema !~ '^pg_toast';

SELECT 'esquemas|' || coalesce(string_agg(nspname, ',' ORDER BY nspname), '')
FROM pg_namespace
WHERE nspname NOT IN ('pg_catalog', 'information_schema', 'public') AND nspname !~ '^pg_';

SELECT 'indices|' || count(*)
FROM pg_indexes
WHERE schemaname NOT IN ('pg_catalog', 'information_schema') AND schemaname !~ '^pg_toast';

SELECT 'restricciones_no_validadas|' || count(*)
FROM pg_constraint c JOIN pg_namespace n ON n.oid = c.connamespace
WHERE NOT c.convalidated AND n.nspname NOT IN ('pg_catalog', 'information_schema');

-- El conteo exacto de filas de CADA tabla de usuario (sin depender de los nombres: lo que una versión futura agregue también se cuenta).
SELECT 'tabla|' || n.nspname || '.' || c.relname || '|'
    || (xpath('/row/c/text()', query_to_xml(format('SELECT count(*) AS c FROM %I.%I', n.nspname, c.relname), false, true, '')))[1]::text
FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
WHERE c.relkind IN ('r', 'p') AND NOT c.relispartition AND n.nspname NOT IN ('pg_catalog', 'information_schema') AND n.nspname !~ '^pg_toast'
ORDER BY n.nspname, c.relname;

-- Lo último que hizo el negocio (instantes y estados, nunca números de pedido, cuentas ni referencias de la pasarela).
SELECT 'ultimo_pedido|' || CASE WHEN to_regclass('pedidos.pedidos') IS NULL THEN 'ausente' ELSE coalesce(
    (xpath('/row/f/text()', query_to_xml('SELECT creado_en::text || ''|'' || estado AS f FROM pedidos.pedidos ORDER BY creado_en DESC LIMIT 1', false, true, '')))[1]::text, 'sin_filas') END;

SELECT 'ultimo_pago|' || CASE WHEN to_regclass('pagos.intentos') IS NULL THEN 'ausente' ELSE coalesce(
    (xpath('/row/f/text()', query_to_xml('SELECT iniciado_en::text || ''|'' || estado AS f FROM pagos.intentos ORDER BY iniciado_en DESC LIMIT 1', false, true, '')))[1]::text, 'sin_filas') END;

SELECT 'pagos_sin_resolver|' || CASE WHEN to_regclass('pagos.intentos') IS NULL THEN 'ausente' ELSE
    (xpath('/row/c/text()', query_to_xml('SELECT count(*) AS c FROM pagos.intentos WHERE estado IN (''iniciado'', ''pendiente_de_confirmacion'')', false, true, '')))[1]::text END;

-- El latido (una fila por minuto, T16): el último instante recuperado mide la pérdida de datos (RPO) sin depender de que haya ventas.
SELECT 'latido|' || CASE WHEN to_regclass('plataforma.latido') IS NULL THEN 'ausente' ELSE coalesce(
    (xpath('/row/f/text()', query_to_xml('SELECT extract(epoch FROM instante)::bigint::text || ''|'' || numero::text AS f FROM plataforma.latido WHERE id = 1', false, true, '')))[1]::text, 'sin_filas') END;

-- Un instante de referencia del propio clúster restaurado, para convertir fechas sin depender del `date` del equipo.
SELECT 'ahora_en_el_restaurado|' || extract(epoch FROM clock_timestamp())::bigint;
