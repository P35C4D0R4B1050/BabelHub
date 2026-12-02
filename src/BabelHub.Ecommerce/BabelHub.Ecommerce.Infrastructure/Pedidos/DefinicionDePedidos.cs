namespace BabelHub.Ecommerce.Infrastructure.Pedidos;

/// <summary>
/// Definición de las tablas del esquema <c>pedidos</c> (<c>plan.md</c> §3, T28) con el permiso mínimo de su rol <c>rol_pedidos</c>; la migración las incorpora tal cual (como <c>DefinicionDeEnvios</c>): un rol aparte es dueño de las tablas y la aplicación entra con <c>EjecutarComo(pedidos)</c>.
/// El <b>contacto de entrega</b> (nombre, teléfono y dirección) vive solo en <c>pedidos.pedidos</c> y nunca en una tabla de operaciones, avisos ni registros; los <c>CHECK</c> repiten las reglas del Dominio (el contacto solo a domicilio, completo o ausente y nulo al anonimizarse; el estado de cada línea coherente con su tipo y sus fechas).
/// Los índices únicos parciales hacen que <b>una línea tenga a lo más una anulación o una entrega en curso</b> y un pedido una sola anulación en curso (PED-21).
/// </summary>
public static class DefinicionDePedidos
{
    public const string Sql = """
        CREATE SCHEMA IF NOT EXISTS pedidos;
        CREATE EXTENSION IF NOT EXISTS unaccent;

        -- Texto sin tildes ni mayúsculas para la búsqueda en las listas (web-busqueda-en-listas BUS-03): cada esquema crea la suya sobre unaccent.
        CREATE OR REPLACE FUNCTION pedidos.normalizar(texto text) RETURNS text
            LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
            AS $$ SELECT lower(public.unaccent('public.unaccent', texto)) $$;

        CREATE TABLE IF NOT EXISTS pedidos.pedidos (
            id uuid PRIMARY KEY,
            numero text NOT NULL CHECK (char_length(numero) = 10),
            cuenta_id uuid NOT NULL,
            tipo_de_entrega text NOT NULL CHECK (tipo_de_entrega IN ('recojo', 'domicilio', 'digital')),
            codigo_de_sucursal_de_recojo text CHECK (char_length(codigo_de_sucursal_de_recojo) BETWEEN 1 AND 40),
            region_de_entrega text CHECK (char_length(region_de_entrega) BETWEEN 1 AND 80),
            costo_de_envio numeric(12, 2) NOT NULL CHECK (costo_de_envio >= 0),
            total numeric(12, 2) NOT NULL CHECK (total > 0),
            estado text NOT NULL CHECK (estado IN ('confirmado', 'en_transito', 'recibido', 'en_preparacion', 'listo_para_recojo', 'despachado', 'entregado', 'no_recogido', 'anulado')),
            creado_en timestamptz NOT NULL,
            fecha_estado_final timestamptz,
            contacto_nombre text CHECK (char_length(contacto_nombre) BETWEEN 1 AND 120),
            contacto_telefono text CHECK (char_length(contacto_telefono) BETWEEN 1 AND 20),
            contacto_direccion text CHECK (char_length(contacto_direccion) BETWEEN 1 AND 200),
            contacto_anonimizado_en timestamptz,
            terminos_version text NOT NULL,
            terminos_aceptado_en timestamptz NOT NULL,
            privacidad_version text NOT NULL,
            privacidad_aceptado_en timestamptz NOT NULL,
            reembolso_digital_version text,
            reembolso_digital_aceptado_en timestamptz,
            version integer NOT NULL CHECK (version >= 1),
            CONSTRAINT pedidos_numero_unico UNIQUE (numero),
            CONSTRAINT pedidos_contacto_completo_o_ausente CHECK (
                (contacto_nombre IS NULL) = (contacto_telefono IS NULL) AND (contacto_nombre IS NULL) = (contacto_direccion IS NULL)),
            CONSTRAINT pedidos_contacto_solo_a_domicilio CHECK (contacto_nombre IS NULL OR tipo_de_entrega = 'domicilio'),
            CONSTRAINT pedidos_contacto_anonimizado_sin_datos CHECK (contacto_anonimizado_en IS NULL OR contacto_nombre IS NULL),
            CONSTRAINT pedidos_domicilio_con_contacto CHECK (tipo_de_entrega <> 'domicilio' OR contacto_anonimizado_en IS NOT NULL OR contacto_nombre IS NOT NULL),
            CONSTRAINT pedidos_recojo_con_sucursal CHECK (tipo_de_entrega = 'recojo' OR codigo_de_sucursal_de_recojo IS NULL),
            CONSTRAINT pedidos_domicilio_con_region CHECK ((tipo_de_entrega = 'domicilio') = (region_de_entrega IS NOT NULL)),
            CONSTRAINT pedidos_reembolso_digital_junto CHECK ((reembolso_digital_version IS NULL) = (reembolso_digital_aceptado_en IS NULL)),
            CONSTRAINT pedidos_fecha_final_con_estado_final CHECK ((estado IN ('entregado', 'anulado')) = (fecha_estado_final IS NOT NULL))
        );
        CREATE INDEX IF NOT EXISTS pedidos_por_cuenta ON pedidos.pedidos (cuenta_id, creado_en);
        CREATE INDEX IF NOT EXISTS pedidos_por_sucursal ON pedidos.pedidos (codigo_de_sucursal_de_recojo, estado);
        CREATE INDEX IF NOT EXISTS pedidos_por_tipo_y_estado ON pedidos.pedidos (tipo_de_entrega, estado);
        CREATE INDEX IF NOT EXISTS pedidos_por_estado ON pedidos.pedidos (estado, creado_en);
        CREATE INDEX IF NOT EXISTS pedidos_por_creacion ON pedidos.pedidos (creado_en);
        -- Venta por sucursal: un recojo puede no tener sucursal común (cada línea es de la sucursal de su fuente). Repetible sobre una base anterior, que exigía la sucursal en todo recojo.
        ALTER TABLE pedidos.pedidos DROP CONSTRAINT IF EXISTS pedidos_recojo_con_sucursal;
        ALTER TABLE pedidos.pedidos ADD CONSTRAINT pedidos_recojo_con_sucursal CHECK (tipo_de_entrega = 'recojo' OR codigo_de_sucursal_de_recojo IS NULL);

        -- Dirección en cascada (CAR-54, PED-32): provincia, distrito y código postal se dan juntos o ninguno (sin ninguno es la dirección heredada) y son parte del contacto: se anonimizan con él. Repetible sobre una base anterior.
        ALTER TABLE pedidos.pedidos ADD COLUMN IF NOT EXISTS provincia_de_entrega text CHECK (char_length(provincia_de_entrega) BETWEEN 1 AND 80);
        ALTER TABLE pedidos.pedidos ADD COLUMN IF NOT EXISTS distrito_de_entrega text CHECK (char_length(distrito_de_entrega) BETWEEN 1 AND 80);
        ALTER TABLE pedidos.pedidos ADD COLUMN IF NOT EXISTS codigo_postal_de_entrega text CHECK (codigo_postal_de_entrega ~ '^[0-9]{5}$');
        ALTER TABLE pedidos.pedidos DROP CONSTRAINT IF EXISTS pedidos_direccion_cascada;
        ALTER TABLE pedidos.pedidos ADD CONSTRAINT pedidos_direccion_cascada CHECK (
            (provincia_de_entrega IS NULL) = (distrito_de_entrega IS NULL) AND (provincia_de_entrega IS NULL) = (codigo_postal_de_entrega IS NULL)
            AND (provincia_de_entrega IS NULL OR contacto_nombre IS NOT NULL));

        -- El contacto se escribe una sola vez, al crear el pedido: después solo puede pasar a nulo (anonimizarse), nunca cambiar a otro valor.
        CREATE OR REPLACE FUNCTION pedidos.proteger_el_contacto() RETURNS trigger
            LANGUAGE plpgsql SET search_path = pg_catalog, pedidos
            AS $$
        BEGIN
            IF (NEW.contacto_nombre IS DISTINCT FROM OLD.contacto_nombre OR NEW.contacto_telefono IS DISTINCT FROM OLD.contacto_telefono OR NEW.contacto_direccion IS DISTINCT FROM OLD.contacto_direccion
                OR NEW.provincia_de_entrega IS DISTINCT FROM OLD.provincia_de_entrega OR NEW.distrito_de_entrega IS DISTINCT FROM OLD.distrito_de_entrega OR NEW.codigo_postal_de_entrega IS DISTINCT FROM OLD.codigo_postal_de_entrega)
               AND (NEW.contacto_nombre IS NOT NULL OR NEW.contacto_telefono IS NOT NULL OR NEW.contacto_direccion IS NOT NULL OR NEW.provincia_de_entrega IS NOT NULL OR NEW.distrito_de_entrega IS NOT NULL OR NEW.codigo_postal_de_entrega IS NOT NULL) THEN
                RAISE EXCEPTION 'El contacto de entrega solo se anonimiza.' USING ERRCODE = '23514';
            END IF;
            RETURN NEW;
        END
        $$;
        DROP TRIGGER IF EXISTS pedidos_proteger_el_contacto ON pedidos.pedidos;
        CREATE TRIGGER pedidos_proteger_el_contacto BEFORE UPDATE ON pedidos.pedidos
            FOR EACH ROW EXECUTE FUNCTION pedidos.proteger_el_contacto();

        CREATE TABLE IF NOT EXISTS pedidos.lineas_de_pedido (
            id uuid PRIMARY KEY,
            pedido_id uuid NOT NULL REFERENCES pedidos.pedidos (id),
            edicion_id uuid NOT NULL,
            posicion integer NOT NULL CHECK (posicion >= 0),
            es_digital boolean NOT NULL,
            titulo text NOT NULL CHECK (char_length(titulo) BETWEEN 1 AND 300),
            isbn text CHECK (char_length(isbn) BETWEEN 1 AND 20),
            cantidad integer NOT NULL CHECK (cantidad >= 1),
            precio_unitario numeric(12, 2) NOT NULL CHECK (precio_unitario > 0),
            importe numeric(12, 2) NOT NULL CHECK (importe > 0),
            estado text NOT NULL CHECK (estado IN ('confirmado', 'en_transito', 'recibido', 'en_preparacion', 'listo_para_recojo', 'despachado', 'entregado', 'no_recogido', 'anulado', 'disponible')),
            codigo_de_fuente text CHECK (char_length(codigo_de_fuente) BETWEEN 1 AND 40),
            requiere_traslado boolean NOT NULL,
            traslado_id uuid,
            fecha_estimada_de_llegada date,
            listo_en timestamptz,
            entregada_en timestamptz,
            no_recogida_en timestamptz,
            anulada_en timestamptz,
            envio_id uuid,
            version integer NOT NULL CHECK (version >= 1),
            CONSTRAINT lineas_digital_sin_fuente CHECK (NOT es_digital OR (codigo_de_fuente IS NULL AND NOT requiere_traslado AND traslado_id IS NULL AND envio_id IS NULL)),
            CONSTRAINT lineas_impresa_con_fuente CHECK (es_digital OR codigo_de_fuente IS NOT NULL),
            CONSTRAINT lineas_estado_segun_tipo CHECK ((es_digital AND estado IN ('disponible', 'anulado')) OR (NOT es_digital AND estado <> 'disponible')),
            CONSTRAINT lineas_traslado_solo_con_traslado CHECK (requiere_traslado = (traslado_id IS NOT NULL)),
            CONSTRAINT lineas_fecha_de_entrega CHECK ((estado = 'entregado') = (entregada_en IS NOT NULL)),
            CONSTRAINT lineas_fecha_de_anulacion CHECK ((estado = 'anulado') = (anulada_en IS NOT NULL))
        );
        CREATE INDEX IF NOT EXISTS lineas_por_pedido ON pedidos.lineas_de_pedido (pedido_id, posicion);
        CREATE INDEX IF NOT EXISTS lineas_por_envio ON pedidos.lineas_de_pedido (envio_id) WHERE envio_id IS NOT NULL;
        CREATE INDEX IF NOT EXISTS lineas_por_traslado ON pedidos.lineas_de_pedido (traslado_id) WHERE traslado_id IS NOT NULL;
        CREATE INDEX IF NOT EXISTS lineas_por_estado ON pedidos.lineas_de_pedido (estado, no_recogida_en);
        -- Venta por sucursal: una edición impresa puede tener varias líneas (una por sucursal o lote); una digital, solo una.
        ALTER TABLE pedidos.lineas_de_pedido DROP CONSTRAINT IF EXISTS lineas_una_por_edicion;
        CREATE UNIQUE INDEX IF NOT EXISTS lineas_una_digital_por_edicion ON pedidos.lineas_de_pedido (pedido_id, edicion_id) WHERE es_digital;

        -- Las operaciones en curso: la fila durable de cada anulación o entrega (D03). Guardan el iniciador (dato personal del personal) que se anonimiza a los dos años (PED-34).
        CREATE TABLE IF NOT EXISTS pedidos.anulaciones (
            id uuid PRIMARY KEY,
            pedido_id uuid NOT NULL REFERENCES pedidos.pedidos (id),
            origen text NOT NULL CHECK (origen IN ('administracion', 'cliente')),
            motivo text NOT NULL CHECK (motivo IN ('pago-duplicado', 'no-recogido', 'otro', 'cancelado-por-el-cliente')),
            incluye_envio boolean NOT NULL,
            hay_digitales boolean NOT NULL,
            monto numeric(12, 2) NOT NULL CHECK (monto >= 0),
            estado text NOT NULL CHECK (estado IN ('en_curso', 'completada', 'fallida', 'descartada')),
            reembolso_id uuid,
            envios_cancelados_en timestamptz,
            reservas_liberadas_en timestamptz,
            reembolso_registrado_en timestamptz,
            accesos_revocados_en timestamptz,
            iniciada_por uuid NOT NULL,
            rol_del_iniciador text CHECK (char_length(rol_del_iniciador) BETWEEN 1 AND 32),
            sucursal_del_iniciador uuid,
            proximo_intento_en timestamptz,
            intentos integer NOT NULL CHECK (intentos >= 0),
            creada_en timestamptz NOT NULL,
            completada_en timestamptz,
            CONSTRAINT anulaciones_reembolso_con_su_paso CHECK ((reembolso_id IS NULL) = (reembolso_registrado_en IS NULL)),
            CONSTRAINT anulaciones_completada_con_fecha CHECK (estado NOT IN ('completada') OR completada_en IS NOT NULL),
            CONSTRAINT anulaciones_en_curso_con_proximo_intento CHECK (estado <> 'en_curso' OR proximo_intento_en IS NOT NULL)
        );
        -- El envío por sucursal (PED-44, PED-45): lo que cobró cada una, tal como llegó con la compra, y lo que devuelve cada anulación. Una fila anterior queda nula (sin relleno) y se lee como «todo el envío si lo incluía».
        ALTER TABLE pedidos.pedidos ADD COLUMN IF NOT EXISTS envios_por_sucursal jsonb;
        ALTER TABLE pedidos.anulaciones ADD COLUMN IF NOT EXISTS envio numeric(12, 2);
        ALTER TABLE pedidos.anulaciones DROP CONSTRAINT IF EXISTS anulaciones_envio_coherente;
        ALTER TABLE pedidos.anulaciones ADD CONSTRAINT anulaciones_envio_coherente CHECK (envio IS NULL OR (envio >= 0 AND envio <= monto AND incluye_envio = (envio > 0)));
        CREATE UNIQUE INDEX IF NOT EXISTS anulaciones_una_en_curso_por_pedido ON pedidos.anulaciones (pedido_id) WHERE estado = 'en_curso';
        CREATE INDEX IF NOT EXISTS anulaciones_por_pedido ON pedidos.anulaciones (pedido_id, creada_en);
        CREATE INDEX IF NOT EXISTS anulaciones_por_reanudar ON pedidos.anulaciones (proximo_intento_en) WHERE estado = 'en_curso';

        CREATE TABLE IF NOT EXISTS pedidos.anulacion_lineas (
            anulacion_id uuid NOT NULL REFERENCES pedidos.anulaciones (id),
            linea_id uuid NOT NULL REFERENCES pedidos.lineas_de_pedido (id),
            posicion integer NOT NULL CHECK (posicion >= 0),
            en_curso boolean NOT NULL,
            PRIMARY KEY (anulacion_id, linea_id)
        );
        CREATE UNIQUE INDEX IF NOT EXISTS anulacion_lineas_una_en_curso ON pedidos.anulacion_lineas (linea_id) WHERE en_curso;

        CREATE TABLE IF NOT EXISTS pedidos.entregas (
            id uuid PRIMARY KEY,
            pedido_id uuid NOT NULL REFERENCES pedidos.pedidos (id),
            estado text NOT NULL CHECK (estado IN ('en_curso', 'completada', 'fallida', 'descartada')),
            iniciada_por uuid NOT NULL,
            rol_del_iniciador text CHECK (char_length(rol_del_iniciador) BETWEEN 1 AND 32),
            sucursal_del_iniciador uuid,
            proximo_intento_en timestamptz,
            intentos integer NOT NULL CHECK (intentos >= 0),
            creada_en timestamptz NOT NULL
        );
        CREATE INDEX IF NOT EXISTS entregas_por_pedido ON pedidos.entregas (pedido_id, creada_en);
        CREATE INDEX IF NOT EXISTS entregas_por_reanudar ON pedidos.entregas (proximo_intento_en) WHERE estado = 'en_curso';

        CREATE TABLE IF NOT EXISTS pedidos.entrega_lineas (
            entrega_id uuid NOT NULL REFERENCES pedidos.entregas (id),
            linea_id uuid NOT NULL REFERENCES pedidos.lineas_de_pedido (id),
            posicion integer NOT NULL CHECK (posicion >= 0),
            clave_de_cierre text NOT NULL CHECK (char_length(clave_de_cierre) BETWEEN 1 AND 80),
            cierre_confirmado_en timestamptz,
            resultado_del_cierre text CHECK (resultado_del_cierre IN ('cerrada', 'ya_cerrada', 'ya_salio')),
            en_curso boolean NOT NULL,
            PRIMARY KEY (entrega_id, linea_id),
            CONSTRAINT entrega_lineas_resultado_con_fecha CHECK ((cierre_confirmado_en IS NULL) = (resultado_del_cierre IS NULL))
        );
        CREATE UNIQUE INDEX IF NOT EXISTS entrega_lineas_una_en_curso ON pedidos.entrega_lineas (linea_id) WHERE en_curso;

        CREATE TABLE IF NOT EXISTS pedidos.liberaciones_de_reserva (
            linea_id uuid PRIMARY KEY REFERENCES pedidos.lineas_de_pedido (id),
            pedido_id uuid NOT NULL REFERENCES pedidos.pedidos (id),
            motivo text NOT NULL CHECK (motivo IN ('no-recogido')),
            pendiente_desde timestamptz NOT NULL,
            intentos integer NOT NULL CHECK (intentos >= 0)
        );

        -- Solo sirve para la idempotencia de la entrada del Inventario (PED-19): se purga a los 90 días.
        CREATE TABLE IF NOT EXISTS pedidos.estados_de_traslado_recibidos (
            evento_id text PRIMARY KEY CHECK (char_length(evento_id) BETWEEN 1 AND 120),
            traslado_id uuid NOT NULL,
            pedido_id uuid NOT NULL,
            estado text NOT NULL CHECK (estado IN ('en-transito', 'recibido', 'cancelado')),
            cuerpo_huella text NOT NULL CHECK (char_length(cuerpo_huella) BETWEEN 1 AND 128),
            recibido_en timestamptz NOT NULL
        );
        CREATE INDEX IF NOT EXISTS estados_de_traslado_por_fecha ON pedidos.estados_de_traslado_recibidos (recibido_en);

        CREATE TABLE IF NOT EXISTS pedidos.liberaciones_de_contacto (
            pedido_id uuid PRIMARY KEY REFERENCES pedidos.pedidos (id),
            desde timestamptz NOT NULL,
            intentos integer NOT NULL CHECK (intentos >= 0),
            ultimo_intento_en timestamptz
        );

        -- Comprobantes (ecommerce-comprobantes plan §3). El contador de cada serie: la emisión lo incrementa dentro de la transacción, así que serializa y una reversión no consume número (CPB-05).
        CREATE TABLE IF NOT EXISTS pedidos.series_de_comprobantes (
            serie text PRIMARY KEY CHECK (serie IN ('B001', 'F001', 'BC01', 'FC01')),
            ultimo integer NOT NULL CHECK (ultimo >= 0)
        );
        INSERT INTO pedidos.series_de_comprobantes (serie, ultimo) VALUES ('B001', 0), ('F001', 0), ('BC01', 0), ('FC01', 0) ON CONFLICT (serie) DO NOTHING;

        -- El contador solo avanza de uno en uno.
        CREATE OR REPLACE FUNCTION pedidos.proteger_el_contador() RETURNS trigger
            LANGUAGE plpgsql SET search_path = pg_catalog, pedidos
            AS $$
        BEGIN
            IF NEW.serie <> OLD.serie OR NEW.ultimo <> OLD.ultimo + 1 THEN
                RAISE EXCEPTION 'El contador de una serie solo avanza de uno en uno.' USING ERRCODE = '23514';
            END IF;
            RETURN NEW;
        END
        $$;
        DROP TRIGGER IF EXISTS series_proteger ON pedidos.series_de_comprobantes;
        CREATE TRIGGER series_proteger BEFORE UPDATE ON pedidos.series_de_comprobantes
            FOR EACH ROW EXECUTE FUNCTION pedidos.proteger_el_contador();

        -- Copia fija de cada comprobante y nota. Los datos personales (adquirente, dirección y código de cliente) solo viven aquí y solo pueden pasar a nulo.
        CREATE TABLE IF NOT EXISTS pedidos.documentos (
            id uuid PRIMARY KEY,
            pedido_id uuid NOT NULL REFERENCES pedidos.pedidos (id),
            serie text NOT NULL REFERENCES pedidos.series_de_comprobantes (serie),
            correlativo integer NOT NULL CHECK (correlativo >= 1),
            emitido_en timestamptz NOT NULL,
            total numeric(12, 2) NOT NULL CHECK (total >= 0),
            codigo_de_verificacion text NOT NULL CHECK (codigo_de_verificacion ~ '^[0-9a-f]{32}$'),
            comprobante_id uuid REFERENCES pedidos.documentos (id),
            reembolso_id uuid,
            emisor_razon_social text NOT NULL CHECK (char_length(emisor_razon_social) BETWEEN 1 AND 200),
            emisor_ruc text NOT NULL CHECK (char_length(emisor_ruc) BETWEEN 1 AND 60),
            emisor_contacto text CHECK (char_length(emisor_contacto) BETWEEN 1 AND 600),
            adquirente_nombre text CHECK (char_length(adquirente_nombre) BETWEEN 1 AND 200),
            adquirente_tipo_de_documento text CHECK (adquirente_tipo_de_documento IN ('dni', 'carne_de_extranjeria')),
            adquirente_numero_de_documento text CHECK (char_length(adquirente_numero_de_documento) BETWEEN 8 AND 12),
            direccion_de_entrega text CHECK (char_length(direccion_de_entrega) BETWEEN 1 AND 200),
            adquirente_ruc text CHECK (char_length(adquirente_ruc) = 11),
            adquirente_razon_social text CHECK (char_length(adquirente_razon_social) BETWEEN 1 AND 200),
            adquirente_direccion_fiscal text CHECK (char_length(adquirente_direccion_fiscal) BETWEEN 10 AND 200),
            codigo_de_cliente text CHECK (char_length(codigo_de_cliente) = 12),
            anonimizado_en timestamptz,
            anonimizado_a_pedido_en timestamptz,
            cerrado_en_el_registro_en timestamptz,
            CONSTRAINT documentos_numero_unico UNIQUE (serie, correlativo),
            CONSTRAINT documentos_codigo_unico UNIQUE (codigo_de_verificacion),
            CONSTRAINT documentos_nota_cita_su_comprobante CHECK ((serie IN ('BC01', 'FC01')) = (comprobante_id IS NOT NULL) AND (comprobante_id IS NULL) = (reembolso_id IS NULL)),
            CONSTRAINT documentos_anonimizado_sin_datos CHECK (anonimizado_en IS NULL OR num_nonnulls(
                adquirente_nombre, adquirente_tipo_de_documento, adquirente_numero_de_documento, direccion_de_entrega, adquirente_ruc, adquirente_razon_social, adquirente_direccion_fiscal, codigo_de_cliente) = 0),
            CONSTRAINT documentos_con_los_datos_de_su_serie CHECK (anonimizado_en IS NOT NULL OR (codigo_de_cliente IS NOT NULL AND CASE
                WHEN serie IN ('B001', 'BC01') THEN num_nonnulls(adquirente_nombre, adquirente_tipo_de_documento, adquirente_numero_de_documento) = 3 AND num_nonnulls(adquirente_ruc, adquirente_razon_social, adquirente_direccion_fiscal) = 0
                ELSE num_nonnulls(adquirente_ruc, adquirente_razon_social, adquirente_direccion_fiscal) = 3 AND num_nonnulls(adquirente_nombre, adquirente_tipo_de_documento, adquirente_numero_de_documento, direccion_de_entrega) = 0
                END)),
            CONSTRAINT documentos_a_pedido_anonimizado CHECK (anonimizado_a_pedido_en IS NULL OR anonimizado_en IS NOT NULL),
            CONSTRAINT documentos_cierre_de_lo_pedido CHECK (cerrado_en_el_registro_en IS NULL OR anonimizado_a_pedido_en IS NOT NULL)
        );
        CREATE UNIQUE INDEX IF NOT EXISTS documentos_un_comprobante_por_pedido ON pedidos.documentos (pedido_id) WHERE comprobante_id IS NULL;
        CREATE UNIQUE INDEX IF NOT EXISTS documentos_una_nota_por_reembolso ON pedidos.documentos (reembolso_id) WHERE reembolso_id IS NOT NULL;
        CREATE INDEX IF NOT EXISTS documentos_por_pedido ON pedidos.documentos (pedido_id);
        CREATE INDEX IF NOT EXISTS documentos_por_emision ON pedidos.documentos (emitido_en) WHERE comprobante_id IS NULL;
        CREATE INDEX IF NOT EXISTS documentos_sin_cierre ON pedidos.documentos (anonimizado_a_pedido_en) WHERE anonimizado_a_pedido_en IS NOT NULL AND cerrado_en_el_registro_en IS NULL;

        -- Un documento no se edita: sus datos personales solo se vacían y las marcas de anonimización y cierre se ponen una vez.
        CREATE OR REPLACE FUNCTION pedidos.proteger_el_documento() RETURNS trigger
            LANGUAGE plpgsql SET search_path = pg_catalog, pedidos
            AS $$
        DECLARE columna text;
        BEGIN
            FOREACH columna IN ARRAY ARRAY['adquirente_nombre', 'adquirente_tipo_de_documento', 'adquirente_numero_de_documento', 'direccion_de_entrega', 'adquirente_ruc', 'adquirente_razon_social', 'adquirente_direccion_fiscal', 'codigo_de_cliente']
            LOOP
                IF (to_jsonb(NEW) ->> columna) IS DISTINCT FROM (to_jsonb(OLD) ->> columna) AND ((to_jsonb(NEW) ->> columna) IS NOT NULL OR NEW.anonimizado_en IS NULL) THEN
                    RAISE EXCEPTION 'Un documento solo se anonimiza.' USING ERRCODE = '23514';
                END IF;
            END LOOP;
            IF (OLD.anonimizado_en IS NOT NULL AND NEW.anonimizado_en IS DISTINCT FROM OLD.anonimizado_en)
               OR (OLD.anonimizado_a_pedido_en IS NOT NULL AND NEW.anonimizado_a_pedido_en IS DISTINCT FROM OLD.anonimizado_a_pedido_en)
               OR (OLD.cerrado_en_el_registro_en IS NOT NULL AND NEW.cerrado_en_el_registro_en IS DISTINCT FROM OLD.cerrado_en_el_registro_en) THEN
                RAISE EXCEPTION 'Las marcas de un documento no cambian.' USING ERRCODE = '23514';
            END IF;
            RETURN NEW;
        END
        $$;
        DROP TRIGGER IF EXISTS documentos_proteger ON pedidos.documentos;
        CREATE TRIGGER documentos_proteger BEFORE UPDATE ON pedidos.documentos
            FOR EACH ROW EXECUTE FUNCTION pedidos.proteger_el_documento();

        CREATE TABLE IF NOT EXISTS pedidos.lineas_de_documento (
            documento_id uuid NOT NULL REFERENCES pedidos.documentos (id),
            posicion integer NOT NULL CHECK (posicion >= 0),
            numero integer NOT NULL CHECK (numero >= 1),
            linea_de_pedido_id uuid,
            isbn text CHECK (char_length(isbn) BETWEEN 1 AND 20),
            descripcion text NOT NULL CHECK (char_length(descripcion) BETWEEN 1 AND 300),
            cantidad integer NOT NULL CHECK (cantidad >= 1),
            precio_unitario numeric(12, 2) NOT NULL CHECK (precio_unitario >= 0),
            importe numeric(12, 2) NOT NULL CHECK (importe >= 0),
            PRIMARY KEY (documento_id, posicion)
        );

        CREATE TABLE IF NOT EXISTS pedidos.notas_pendientes (
            reembolso_id uuid PRIMARY KEY,
            pedido_id uuid NOT NULL REFERENCES pedidos.pedidos (id),
            completado_en timestamptz NOT NULL
        );
        CREATE INDEX IF NOT EXISTS notas_pendientes_por_antiguedad ON pedidos.notas_pendientes (completado_en);

        CREATE TABLE IF NOT EXISTS pedidos.depuraciones_de_documentos (
            id smallint PRIMARY KEY CHECK (id = 1),
            ultima_exitosa_en timestamptz NOT NULL
        );

        -- Una sola fila: cuándo terminó con éxito la última depuración (la alerta de «sin corrida en 24 horas», PED-39).
        CREATE TABLE IF NOT EXISTS pedidos.depuraciones_de_pedidos (
            id smallint PRIMARY KEY CHECK (id = 1),
            ultima_exitosa_en timestamptz NOT NULL
        );
        """;

    /// <summary>
    /// Lo que <c>rol_pedidos</c> puede hacer: leer e insertar; actualizar <b>solo las columnas que cambian</b> (el contacto solo para anonimizarlo); borrar únicamente lo que es una cola o una retención (las líneas de una anulación que se recalcula, las liberaciones y los estados de traslado vencidos); sin <c>TRUNCATE</c> ni <c>DROP</c>.
    /// <c>SELECT … FOR UPDATE</c> necesita el privilegio <c>UPDATE</c> sobre la tabla.
    /// </summary>
    public const string Permisos = """
        GRANT USAGE ON SCHEMA pedidos TO rol_pedidos;
        GRANT SELECT, INSERT ON pedidos.pedidos TO rol_pedidos;
        GRANT EXECUTE ON FUNCTION pedidos.proteger_el_contacto() TO rol_pedidos;
        GRANT UPDATE (estado, fecha_estado_final, contacto_nombre, contacto_telefono, contacto_direccion, provincia_de_entrega, distrito_de_entrega, codigo_postal_de_entrega, contacto_anonimizado_en, version) ON pedidos.pedidos TO rol_pedidos;
        GRANT SELECT, INSERT ON pedidos.lineas_de_pedido TO rol_pedidos;
        GRANT UPDATE (estado, fecha_estimada_de_llegada, listo_en, entregada_en, no_recogida_en, anulada_en, envio_id, version) ON pedidos.lineas_de_pedido TO rol_pedidos;
        GRANT SELECT, INSERT ON pedidos.anulaciones TO rol_pedidos;
        GRANT UPDATE (
            incluye_envio, envio, hay_digitales, monto, estado, reembolso_id, envios_cancelados_en, reservas_liberadas_en, reembolso_registrado_en, accesos_revocados_en, iniciada_por, rol_del_iniciador,
            sucursal_del_iniciador, proximo_intento_en, intentos, completada_en
        ) ON pedidos.anulaciones TO rol_pedidos;
        GRANT SELECT, INSERT, DELETE ON pedidos.anulacion_lineas TO rol_pedidos;
        GRANT SELECT, INSERT ON pedidos.entregas TO rol_pedidos;
        GRANT UPDATE (estado, iniciada_por, rol_del_iniciador, sucursal_del_iniciador, proximo_intento_en, intentos) ON pedidos.entregas TO rol_pedidos;
        GRANT SELECT, INSERT, UPDATE (cierre_confirmado_en, resultado_del_cierre, en_curso) ON pedidos.entrega_lineas TO rol_pedidos;
        GRANT SELECT, INSERT, UPDATE (intentos), DELETE ON pedidos.liberaciones_de_reserva TO rol_pedidos;
        GRANT SELECT, INSERT, DELETE ON pedidos.estados_de_traslado_recibidos TO rol_pedidos;
        GRANT SELECT, INSERT, UPDATE (intentos, ultimo_intento_en), DELETE ON pedidos.liberaciones_de_contacto TO rol_pedidos;
        GRANT SELECT, INSERT, UPDATE (ultima_exitosa_en) ON pedidos.depuraciones_de_pedidos TO rol_pedidos;
        GRANT SELECT, UPDATE (ultimo) ON pedidos.series_de_comprobantes TO rol_pedidos;
        GRANT EXECUTE ON FUNCTION pedidos.proteger_el_contador() TO rol_pedidos;
        GRANT SELECT, INSERT ON pedidos.documentos TO rol_pedidos;
        GRANT EXECUTE ON FUNCTION pedidos.proteger_el_documento() TO rol_pedidos;
        GRANT UPDATE (
            adquirente_nombre, adquirente_tipo_de_documento, adquirente_numero_de_documento, direccion_de_entrega, adquirente_ruc, adquirente_razon_social, adquirente_direccion_fiscal, codigo_de_cliente,
            anonimizado_en, anonimizado_a_pedido_en, cerrado_en_el_registro_en
        ) ON pedidos.documentos TO rol_pedidos;
        GRANT SELECT, INSERT ON pedidos.lineas_de_documento TO rol_pedidos;
        GRANT SELECT, INSERT, DELETE ON pedidos.notas_pendientes TO rol_pedidos;
        GRANT SELECT, INSERT, UPDATE (ultima_exitosa_en) ON pedidos.depuraciones_de_documentos TO rol_pedidos;
        """;
}
