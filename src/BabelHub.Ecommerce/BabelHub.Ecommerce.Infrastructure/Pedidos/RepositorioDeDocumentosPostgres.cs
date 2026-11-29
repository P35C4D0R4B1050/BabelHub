using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Domain.Pedidos;
using Npgsql;
using NpgsqlTypes;
using static BabelHub.Ecommerce.Infrastructure.Pedidos.AccesoAlEsquemaDePedidos;

namespace BabelHub.Ecommerce.Infrastructure.Pedidos;

/// <summary>
/// Los documentos del esquema <c>pedidos</c> (<c>ecommerce-comprobantes</c> T09, plan §3): el contador por serie, que se bloquea hasta confirmar la transacción; los documentos y sus filas, que solo se actualizan para anonimizarlos; las notas por emitir y la
/// última depuración. Todo el texto de las sentencias es fijo y los valores van como parámetros. Un rechazo de la base nunca arrastra el detalle de la fila, que tiene datos personales.
/// </summary>
internal sealed class RepositorioDeDocumentosPostgres(AccesoAlEsquemaDePedidos acceso) : IRepositorioDeDocumentos
{
    private const string Seleccion = """
        SELECT d.id, d.pedido_id, d.serie, d.correlativo, d.emitido_en, d.codigo_de_verificacion, d.emisor_razon_social, d.emisor_ruc, d.emisor_contacto,
               d.adquirente_nombre, d.adquirente_tipo_de_documento, d.adquirente_numero_de_documento, d.direccion_de_entrega, d.adquirente_ruc, d.adquirente_razon_social, d.adquirente_direccion_fiscal,
               d.codigo_de_cliente, d.anonimizado_en, d.anonimizado_a_pedido_en, d.cerrado_en_el_registro_en, d.comprobante_id, c.serie, c.correlativo, d.reembolso_id
          FROM pedidos.documentos d
          LEFT JOIN pedidos.documentos c ON c.id = d.comprobante_id
        """;

    public Task<NumeroDelDocumento> SiguienteNumero(SerieDeDocumento serie, CancellationToken cancelacion = default) =>
        acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                // El bloqueo de la fila dura hasta el fin de la transacción: serializa las emisiones y una reversión no consume el número (D02).
                await using var comando = new NpgsqlCommand("UPDATE pedidos.series_de_comprobantes SET ultimo = ultimo + 1 WHERE serie = @serie RETURNING ultimo", conexion, transaccion);
                comando.Parameters.AddWithValue("serie", serie.Codigo);
                return await comando.ExecuteScalarAsync(token).ConfigureAwait(false) is int ultimo
                    ? new NumeroDelDocumento(serie, ultimo)
                    : throw new InvalidOperationException("La serie de comprobantes no tiene contador.");
            },
            cancelacion);

    public Task Agregar(DocumentoEmitido documento, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        return acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                await using (var comando = new NpgsqlCommand(
                    """
                    INSERT INTO pedidos.documentos (id, pedido_id, serie, correlativo, emitido_en, total, codigo_de_verificacion, comprobante_id, reembolso_id, emisor_razon_social, emisor_ruc, emisor_contacto,
                        adquirente_nombre, adquirente_tipo_de_documento, adquirente_numero_de_documento, direccion_de_entrega, adquirente_ruc, adquirente_razon_social, adquirente_direccion_fiscal,
                        codigo_de_cliente, anonimizado_en, anonimizado_a_pedido_en, cerrado_en_el_registro_en)
                    VALUES (@id, @pedido, @serie, @correlativo, @emitido, @total, @codigo, @comprobante, @reembolso, @razon_emisor, @ruc_emisor, @contacto_emisor,
                        @nombre, @tipo_de_documento, @numero_de_documento, @direccion, @ruc, @razon_social, @direccion_fiscal, @codigo_de_cliente, @anonimizado, @a_pedido, @cerrado)
                    """,
                    conexion,
                    transaccion))
                {
                    var nota = documento as NotaDeAnulacion;
                    comando.Parameters.AddWithValue("id", documento.Id);
                    comando.Parameters.AddWithValue("pedido", documento.PedidoId);
                    comando.Parameters.AddWithValue("serie", documento.Numero.Serie.Codigo);
                    comando.Parameters.AddWithValue("correlativo", documento.Numero.Correlativo);
                    comando.Parameters.AddWithValue("emitido", documento.EmitidoEn.ToUniversalTime());
                    comando.Parameters.AddWithValue("total", documento.Importes.Total);
                    comando.Parameters.AddWithValue("codigo", documento.Codigo.Valor);
                    comando.Parameters.AddWithValue("comprobante", ONulo(nota?.ComprobanteId));
                    comando.Parameters.AddWithValue("reembolso", ONulo(nota?.ReembolsoId));
                    comando.Parameters.AddWithValue("razon_emisor", documento.Emisor.RazonSocial);
                    comando.Parameters.AddWithValue("ruc_emisor", documento.Emisor.Ruc);
                    comando.Parameters.AddWithValue("contacto_emisor", ONulo(documento.Emisor.Contacto));
                    Anonimizables(comando, documento);
                    await comando.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                }

                for (var posicion = 0; posicion < documento.Filas.Count; posicion++)
                {
                    var fila = documento.Filas[posicion];
                    await using var comando = new NpgsqlCommand(
                        """
                        INSERT INTO pedidos.lineas_de_documento (documento_id, posicion, numero, linea_de_pedido_id, isbn, descripcion, cantidad, precio_unitario, importe)
                        VALUES (@documento, @posicion, @numero, @linea, @isbn, @descripcion, @cantidad, @precio, @importe)
                        """,
                        conexion,
                        transaccion);
                    comando.Parameters.AddWithValue("documento", documento.Id);
                    comando.Parameters.AddWithValue("posicion", posicion);
                    comando.Parameters.AddWithValue("numero", fila.Numero);
                    comando.Parameters.AddWithValue("linea", ONulo(fila.LineaDePedidoId));
                    comando.Parameters.AddWithValue("isbn", ONulo(fila.Isbn));
                    comando.Parameters.AddWithValue("descripcion", fila.Descripcion);
                    comando.Parameters.AddWithValue("cantidad", fila.Cantidad);
                    comando.Parameters.AddWithValue("precio", fila.PrecioUnitario);
                    comando.Parameters.AddWithValue("importe", fila.Importe);
                    await comando.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                }

                return 0;
            },
            cancelacion);
    }

    public Task Actualizar(DocumentoEmitido documento, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(documento);
        return acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                await using var comando = new NpgsqlCommand(
                    """
                    UPDATE pedidos.documentos SET adquirente_nombre = @nombre, adquirente_tipo_de_documento = @tipo_de_documento, adquirente_numero_de_documento = @numero_de_documento, direccion_de_entrega = @direccion,
                        adquirente_ruc = @ruc, adquirente_razon_social = @razon_social, adquirente_direccion_fiscal = @direccion_fiscal, codigo_de_cliente = @codigo_de_cliente,
                        anonimizado_en = @anonimizado, anonimizado_a_pedido_en = @a_pedido, cerrado_en_el_registro_en = @cerrado
                     WHERE id = @id
                    """,
                    conexion,
                    transaccion);
                comando.Parameters.AddWithValue("id", documento.Id);
                Anonimizables(comando, documento);
                return await comando.ExecuteNonQueryAsync(token).ConfigureAwait(false) == 1 ? 0 : throw new InvalidOperationException("El documento que se actualiza no existe.");
            },
            cancelacion);
    }

    public Task<IReadOnlyList<DocumentoEmitido>> DeUnPedido(Guid pedidoId, bool conBloqueo, CancellationToken cancelacion = default) =>
        acceso.Ejecutar<IReadOnlyList<DocumentoEmitido>>(
            async (conexion, transaccion, token) =>
            {
                if (conBloqueo)
                {
                    // El bloqueo va en su propia sentencia: la lectura siguiente ve las notas que confirmó quien lo tenía.
                    // Con el mismo tope de espera que los pedidos; se restablece para no alargarlo al resto de la transacción.
                    await using (var bloqueo = new NpgsqlCommand(
                        "SET LOCAL lock_timeout = '5s'; SELECT id FROM pedidos.documentos WHERE pedido_id = @pedido AND comprobante_id IS NULL FOR UPDATE; SET LOCAL lock_timeout = DEFAULT", conexion, transaccion))
                    {
                        bloqueo.Parameters.AddWithValue("pedido", pedidoId);
                        await bloqueo.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                    }
                }

                return await Leer(conexion, transaccion, " WHERE d.pedido_id = @valor ORDER BY (d.comprobante_id IS NOT NULL), d.correlativo", pedidoId, token).ConfigureAwait(false);
            },
            cancelacion);

    public Task<DocumentoEmitido?> PorId(Guid documentoId, CancellationToken cancelacion = default) => Uno(" WHERE d.id = @valor", documentoId, cancelacion);

    public Task<DocumentoEmitido?> PorCodigo(CodigoDeVerificacion codigo, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        return Uno(" WHERE d.codigo_de_verificacion = @valor", codigo.Valor, cancelacion);
    }

    public Task<DocumentoEmitido?> PorNumero(NumeroDelDocumento numero, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(numero);
        return acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                var leidos = await Leer(
                    conexion, transaccion, " WHERE d.serie = @valor AND d.correlativo = @correlativo", numero.Serie.Codigo, token,
                    new NpgsqlParameter("correlativo", numero.Correlativo)).ConfigureAwait(false);
                return leidos.Count == 0 ? null : leidos[0];
            },
            cancelacion);
    }

    public Task<IReadOnlySet<Guid>> ReembolsosConNota(IReadOnlyCollection<Guid> reembolsoIds, CancellationToken cancelacion = default) =>
        Identificadores("SELECT reembolso_id FROM pedidos.documentos WHERE reembolso_id = ANY (@ids)", reembolsoIds, cancelacion);

    public Task<IReadOnlySet<Guid>> PedidosConComprobante(IReadOnlyCollection<Guid> pedidoIds, CancellationToken cancelacion = default) =>
        Identificadores("SELECT pedido_id FROM pedidos.documentos WHERE comprobante_id IS NULL AND pedido_id = ANY (@ids)", pedidoIds, cancelacion);

    public Task AnotarNotaPendiente(NotaPorEmitir pendiente, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(pendiente);
        return acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                await using var comando = new NpgsqlCommand(
                    "INSERT INTO pedidos.notas_pendientes (reembolso_id, pedido_id, completado_en) VALUES (@reembolso, @pedido, @completado) ON CONFLICT (reembolso_id) DO NOTHING", conexion, transaccion);
                comando.Parameters.AddWithValue("reembolso", pendiente.ReembolsoId);
                comando.Parameters.AddWithValue("pedido", pendiente.PedidoId);
                comando.Parameters.AddWithValue("completado", pendiente.ReembolsoCompletadoEn.ToUniversalTime());
                return await comando.ExecuteNonQueryAsync(token).ConfigureAwait(false);
            },
            cancelacion);
    }

    public Task QuitarNotasPendientes(IReadOnlyCollection<Guid> reembolsoIds, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(reembolsoIds);
        return acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                await using var comando = new NpgsqlCommand("DELETE FROM pedidos.notas_pendientes WHERE reembolso_id = ANY (@ids)", conexion, transaccion);
                comando.Parameters.AddWithValue("ids", reembolsoIds.ToArray());
                return await comando.ExecuteNonQueryAsync(token).ConfigureAwait(false);
            },
            cancelacion);
    }

    public Task<IReadOnlyList<NotaPorEmitir>> NotasPorEmitir(int maximo, CancellationToken cancelacion = default) =>
        acceso.Ejecutar<IReadOnlyList<NotaPorEmitir>>(
            async (conexion, transaccion, token) =>
            {
                await using var comando = new NpgsqlCommand(
                    "SELECT reembolso_id, pedido_id, completado_en FROM pedidos.notas_pendientes ORDER BY completado_en, reembolso_id LIMIT @maximo", conexion, transaccion);
                comando.Parameters.AddWithValue("maximo", maximo);
                var pendientes = new List<NotaPorEmitir>();
                await using var filas = await comando.ExecuteReaderAsync(token).ConfigureAwait(false);
                while (await filas.ReadAsync(token).ConfigureAwait(false))
                {
                    pendientes.Add(new NotaPorEmitir(filas.GetGuid(0), filas.GetGuid(1), filas.GetFieldValue<DateTimeOffset>(2)));
                }

                return pendientes;
            },
            cancelacion);

    public Task<IReadOnlyList<Guid>> PedidosConComprobanteVencido(DateOnly hoyEnLima, int maximo, CancellationToken cancelacion = default) =>
        acceso.Ejecutar<IReadOnlyList<Guid>>(
            async (conexion, transaccion, token) =>
            {
                // Un día de margen para el 29 de febrero: el vencimiento exacto lo decide la regla del Dominio. Lima no tiene horario de verano (UTC−5).
                await using var comando = new NpgsqlCommand(
                    """
                    SELECT c.pedido_id FROM pedidos.documentos c
                     WHERE c.comprobante_id IS NULL
                       AND ((c.emitido_en AT TIME ZONE 'UTC') - interval '5 hours')::date <= @limite
                       AND EXISTS (SELECT 1 FROM pedidos.documentos d WHERE d.pedido_id = c.pedido_id AND d.anonimizado_en IS NULL)
                     ORDER BY c.emitido_en, c.pedido_id LIMIT @maximo
                    """,
                    conexion,
                    transaccion);
                comando.Parameters.Add(new NpgsqlParameter("limite", NpgsqlDbType.Date) { Value = hoyEnLima.AddYears(-PoliticaDeRetencion.Anios).AddDays(1) });
                comando.Parameters.AddWithValue("maximo", maximo);
                var pedidos = new List<Guid>();
                await using var filas = await comando.ExecuteReaderAsync(token).ConfigureAwait(false);
                while (await filas.ReadAsync(token).ConfigureAwait(false))
                {
                    pedidos.Add(filas.GetGuid(0));
                }

                return pedidos;
            },
            cancelacion);

    public Task<IReadOnlyList<Comprobante>> SinCierreEnElRegistro(int maximo, CancellationToken cancelacion = default) =>
        acceso.Ejecutar<IReadOnlyList<Comprobante>>(
            async (conexion, transaccion, token) =>
            {
                var leidos = await Leer(
                    conexion, transaccion,
                    " WHERE d.anonimizado_a_pedido_en IS NOT NULL AND d.cerrado_en_el_registro_en IS NULL ORDER BY d.anonimizado_a_pedido_en, d.id LIMIT @valor", maximo, token).ConfigureAwait(false);
                return [.. leidos.OfType<Comprobante>()];
            },
            cancelacion);

    public Task<DateTimeOffset?> UltimaDepuracionExitosaEn(CancellationToken cancelacion = default) =>
        acceso.Ejecutar<DateTimeOffset?>(
            async (conexion, transaccion, token) =>
            {
                await using var comando = new NpgsqlCommand("SELECT ultima_exitosa_en FROM pedidos.depuraciones_de_documentos WHERE id = 1", conexion, transaccion);
                await using var filas = await comando.ExecuteReaderAsync(token).ConfigureAwait(false);
                return await filas.ReadAsync(token).ConfigureAwait(false) ? filas.GetFieldValue<DateTimeOffset>(0) : null;
            },
            cancelacion);

    public Task RegistrarDepuracionExitosa(DateTimeOffset instante, CancellationToken cancelacion = default) =>
        acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                await using var comando = new NpgsqlCommand(
                    "INSERT INTO pedidos.depuraciones_de_documentos (id, ultima_exitosa_en) VALUES (1, @instante) ON CONFLICT (id) DO UPDATE SET ultima_exitosa_en = EXCLUDED.ultima_exitosa_en",
                    conexion,
                    transaccion);
                comando.Parameters.AddWithValue("instante", instante.ToUniversalTime());
                return await comando.ExecuteNonQueryAsync(token).ConfigureAwait(false);
            },
            cancelacion);

    private static void Anonimizables(NpgsqlCommand comando, DocumentoEmitido documento)
    {
        var boleta = documento.Adquirente as AdquirenteDeBoleta;
        var factura = documento.Adquirente as AdquirenteDeFactura;
        Texto(comando, "nombre", boleta?.Nombre);
        Texto(comando, "tipo_de_documento", boleta is null ? null : CodigosDePedidos.De(boleta.TipoDeDocumento));
        Texto(comando, "numero_de_documento", boleta?.NumeroDeDocumento);
        Texto(comando, "direccion", documento.DireccionDeEntrega);
        Texto(comando, "ruc", factura?.Ruc);
        Texto(comando, "razon_social", factura?.RazonSocial);
        Texto(comando, "direccion_fiscal", factura?.DireccionFiscal);
        Texto(comando, "codigo_de_cliente", documento.CodigoDeCliente);
        Instante(comando, "anonimizado", documento.AnonimizadoEn);
        Instante(comando, "a_pedido", documento.AnonimizadoAPedidoEn);
        Instante(comando, "cerrado", documento.CerradoEnElRegistroEn);
    }

    private static void Texto(NpgsqlCommand comando, string nombre, string? valor) => comando.Parameters.Add(new NpgsqlParameter(nombre, NpgsqlDbType.Text) { Value = ONulo(valor) });

    private static void Instante(NpgsqlCommand comando, string nombre, DateTimeOffset? valor) => comando.Parameters.Add(new NpgsqlParameter(nombre, NpgsqlDbType.TimestampTz) { Value = UtcONulo(valor) });

    private Task<DocumentoEmitido?> Uno(string condicion, object valor, CancellationToken cancelacion) =>
        acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                var leidos = await Leer(conexion, transaccion, condicion, valor, token).ConfigureAwait(false);
                return leidos.Count == 0 ? null : leidos[0];
            },
            cancelacion);

    private Task<IReadOnlySet<Guid>> Identificadores(string sentencia, IReadOnlyCollection<Guid> ids, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(ids);
        return acceso.Ejecutar<IReadOnlySet<Guid>>(
            async (conexion, transaccion, token) =>
            {
                await using var comando = new NpgsqlCommand(sentencia, conexion, transaccion);
                comando.Parameters.AddWithValue("ids", ids.ToArray());
                var encontrados = new HashSet<Guid>();
                await using var filas = await comando.ExecuteReaderAsync(token).ConfigureAwait(false);
                while (await filas.ReadAsync(token).ConfigureAwait(false))
                {
                    encontrados.Add(filas.GetGuid(0));
                }

                return encontrados;
            },
            cancelacion);
    }

    /// <summary>Los documentos que cumplen la condición (texto fijo de esta clase), con sus filas.</summary>
    private static async Task<List<DocumentoEmitido>> Leer(
        NpgsqlConnection conexion, NpgsqlTransaction transaccion, string condicion, object valor, CancellationToken cancelacion, NpgsqlParameter? otro = null)
    {
        var cabeceras = new List<DocumentoPersistido>();
        await using (var comando = new NpgsqlCommand(Seleccion + condicion, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("valor", valor);
            if (otro is not null)
            {
                comando.Parameters.Add(otro);
            }

            await using var filas = await comando.ExecuteReaderAsync(cancelacion).ConfigureAwait(false);
            while (await filas.ReadAsync(cancelacion).ConfigureAwait(false))
            {
                cabeceras.Add(Cabecera(filas));
            }
        }

        if (cabeceras.Count == 0)
        {
            return [];
        }

        var lineas = new Dictionary<Guid, List<FilaDelDocumento>>();
        await using (var comando = new NpgsqlCommand(
            "SELECT documento_id, numero, linea_de_pedido_id, isbn, descripcion, cantidad, precio_unitario, importe FROM pedidos.lineas_de_documento WHERE documento_id = ANY (@ids) ORDER BY documento_id, posicion",
            conexion,
            transaccion))
        {
            comando.Parameters.AddWithValue("ids", cabeceras.Select(c => c.Id).ToArray());
            await using var filas = await comando.ExecuteReaderAsync(cancelacion).ConfigureAwait(false);
            while (await filas.ReadAsync(cancelacion).ConfigureAwait(false))
            {
                var documento = filas.GetGuid(0);
                if (!lineas.TryGetValue(documento, out var suyas))
                {
                    lineas[documento] = suyas = [];
                }

                suyas.Add(new FilaDelDocumento(filas.GetInt32(1), LeerGuid(filas, 2), LeerTexto(filas, 3), filas.GetString(4), filas.GetInt32(5), filas.GetDecimal(6), filas.GetDecimal(7)));
            }
        }

        return [.. cabeceras.Select(c => DocumentoEmitido.Rehidratar(c with { Filas = lineas[c.Id] }))];
    }

    private static DocumentoPersistido Cabecera(NpgsqlDataReader filas)
    {
        var serie = Serie(filas.GetString(2));
        DatosDelAdquirente? adquirente = null;
        if (!filas.IsDBNull(9))
        {
            adquirente = DatosDelAdquirente.DeBoleta(filas.GetString(9), CodigosDePedidos.A<TipoDeDocumentoDeIdentidad>(filas.GetString(10)), filas.GetString(11)).Datos
                ?? throw new InvalidOperationException("Un documento guardado tiene datos de boleta que no cumplen sus reglas.");
        }
        else if (!filas.IsDBNull(13))
        {
            adquirente = DatosDelAdquirente.DeFactura(filas.GetString(13), filas.GetString(14), filas.GetString(15)).Datos
                ?? throw new InvalidOperationException("Un documento guardado tiene datos de factura que no cumplen sus reglas.");
        }

        return new DocumentoPersistido(
            filas.GetGuid(0),
            filas.GetGuid(1),
            new NumeroDelDocumento(serie, filas.GetInt32(3)),
            filas.GetFieldValue<DateTimeOffset>(4),
            CodigoDeVerificacion.Crear(filas.GetString(5)) ?? throw new InvalidOperationException("Un documento guardado tiene un código mal formado."),
            new EmisorEnElDocumento(filas.GetString(6), filas.GetString(7), LeerTexto(filas, 8)),
            adquirente,
            LeerTexto(filas, 12),
            LeerTexto(filas, 16),
            [],
            LeerInstante(filas, 17),
            LeerInstante(filas, 18),
            LeerInstante(filas, 19),
            LeerGuid(filas, 20),
            filas.IsDBNull(21) ? null : new NumeroDelDocumento(Serie(filas.GetString(21)), filas.GetInt32(22)),
            LeerGuid(filas, 23));
    }

    private static SerieDeDocumento Serie(string codigo) =>
        SerieDeDocumento.Todas.FirstOrDefault(s => s.Codigo == codigo) ?? throw new InvalidOperationException("Una serie guardada desconocida.");
}
