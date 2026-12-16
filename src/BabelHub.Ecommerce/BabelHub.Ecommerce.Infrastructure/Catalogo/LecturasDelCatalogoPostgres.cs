using System.Text;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Catalogo.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Catalogo;
using Npgsql;

namespace BabelHub.Ecommerce.Infrastructure.Catalogo;

/// <summary>
/// La lectura del catálogo sobre PostgreSQL (T15; CAT-09, CAT-10, D08, D10): búsqueda con <c>catalogo.normalizar</c> (sin tildes ni mayúsculas) sobre los índices de trigramas, con <b>los comodines escapados después de normalizar</b> (<c>%</c>, <c>_</c>
/// y <c>\</c>; ningún carácter escrito vale como patrón, BUS-20) y todo valor como parámetro. Orden fijo por título e identificador, para una paginación estable. Una obra cumple si <b>alguna edición no dada de baja</b>
/// cumple a la vez formato y precio. Cada lectura abre su propia transacción corta si no hay una en curso.
/// </summary>
public sealed class LecturasDelCatalogoPostgres(AccesoAlEsquemaDelCatalogo acceso) : ILecturasDelCatalogo, ILecturasDeLaPortada, ILecturasDeSugerenciasDelCatalogo, ILecturasParaElAsistente
{
    private const string Orden = "ORDER BY o.titulo, o.id";

    public Task<PaginaDeObrasDeLaBase> Buscar(FiltrosDeObras filtros, int pagina, int tamano, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(filtros);
        return acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                var (condicion, parametros) = Condiciones(filtros);
                var total = await Escalar<long>(conexion, transaccion, $"SELECT count(*) FROM catalogo.obras o WHERE {condicion}", parametros, token).ConfigureAwait(false);
                var ids = await Identificadores(conexion, transaccion, $"SELECT o.id FROM catalogo.obras o WHERE {condicion} {Orden} OFFSET @desplazamiento LIMIT @tamano", parametros.Concat(new[] { new NpgsqlParameter("desplazamiento", (pagina - 1) * tamano), new NpgsqlParameter("tamano", tamano) }), token).ConfigureAwait(false);
                var obras = await Cargar(conexion, transaccion, ids, token).ConfigureAwait(false);
                return new PaginaDeObrasDeLaBase(obras, (int)Math.Min(int.MaxValue, total));
            },
            cancelacion);
    }

    public Task<(int Obras, int Ediciones)> ContarCandidatas(FiltrosDeObras filtros, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(filtros);
        return acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                var (condicion, parametros) = Condiciones(filtros);
                var (condicionDeEdicion, parametrosDeEdicion) = CondicionDeEdicion(filtros, "e");
                await using var comando = new NpgsqlCommand(
                    $"SELECT count(DISTINCT o.id), count(e.id) FROM catalogo.obras o JOIN catalogo.ediciones e ON e.obra_id = o.id WHERE {condicion} AND {condicionDeEdicion}",
                    conexion,
                    transaccion);
                comando.Parameters.AddRange(parametros.Concat(parametrosDeEdicion).Select(p => new NpgsqlParameter(p.ParameterName, p.Value)).ToArray());
                await using var filas = await comando.ExecuteReaderAsync(token).ConfigureAwait(false);
                await filas.ReadAsync(token).ConfigureAwait(false);
                return ((int)Math.Min(int.MaxValue, filas.GetInt64(0)), (int)Math.Min(int.MaxValue, filas.GetInt64(1)));
            },
            cancelacion);
    }

    public Task<IReadOnlyList<Obra>> TodasLasQueCumplen(FiltrosDeObras filtros, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(filtros);
        return acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                var (condicion, parametros) = Condiciones(filtros);
                var ids = await Identificadores(conexion, transaccion, $"SELECT o.id FROM catalogo.obras o WHERE {condicion} {Orden}", parametros, token).ConfigureAwait(false);
                return (IReadOnlyList<Obra>)await Cargar(conexion, transaccion, ids, token).ConfigureAwait(false);
            },
            cancelacion);
    }

    public Task<Obra?> ObraPorId(Guid obraId, CancellationToken cancelacion = default) =>
        acceso.Ejecutar(async (conexion, transaccion, token) => (await Cargar(conexion, transaccion, [obraId], token).ConfigureAwait(false)).FirstOrDefault(), cancelacion);

    public Task<IReadOnlyList<EdicionConObra>> EdicionesPorId(IReadOnlyCollection<Guid> edicionIds, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(edicionIds);
        return acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                var ids = edicionIds.Distinct().ToArray();
                var obraIds = await Identificadores(conexion, transaccion, "SELECT DISTINCT e.obra_id FROM catalogo.ediciones e WHERE e.id = ANY(@ids)", [new NpgsqlParameter("ids", ids)], token).ConfigureAwait(false);
                var obras = await Cargar(conexion, transaccion, obraIds, token).ConfigureAwait(false);
                return (IReadOnlyList<EdicionConObra>)ids
                    .Select(id => obras.FirstOrDefault(o => o.BuscarEdicion(id) is not null) is { } obra ? new EdicionConObra(obra, obra.BuscarEdicion(id)!) : null)
                    .OfType<EdicionConObra>()
                    .ToList();
            },
            cancelacion);
    }

    public Task<IReadOnlyList<EdicionConObra>> BuscarImpresas(string texto, string? digitosDeIsbn, int maximo, CancellationToken cancelacion = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(texto);
        return acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                // Sin filtro de estado: las pantallas de gestión muestran también las dadas de baja que aún tienen stock. Los comodines del texto se escapan; todo valor va como parámetro.
                var ids = await Identificadores(
                    conexion,
                    transaccion,
                    """
                    SELECT e.id FROM catalogo.ediciones e JOIN catalogo.obras o ON o.id = e.obra_id
                    WHERE e.tipo = 'impresa'
                      AND (catalogo.normalizar(o.titulo) LIKE '%' || regexp_replace(catalogo.normalizar(@patron), '([\\%_])', '\\\1', 'g') || '%'
                           OR catalogo.normalizar(o.autor) LIKE '%' || regexp_replace(catalogo.normalizar(@patron), '([\\%_])', '\\\1', 'g') || '%'
                           OR (@isbn::text IS NOT NULL AND e.isbn13 LIKE @isbn))
                    ORDER BY o.titulo, o.id, e.id LIMIT @maximo
                    """,
                    [
                        new NpgsqlParameter("patron", texto),
                        new NpgsqlParameter("isbn", NpgsqlTypes.NpgsqlDbType.Text) { Value = digitosDeIsbn is null ? DBNull.Value : "%" + digitosDeIsbn + "%" },
                        new NpgsqlParameter("maximo", maximo),
                    ],
                    token).ConfigureAwait(false);
                return await EnSuOrden(conexion, transaccion, ids, token).ConfigureAwait(false);
            },
            cancelacion);
    }

    public Task<IReadOnlyList<Obra>> ObrasAlAzar(int cantidad, IReadOnlyCollection<Guid> excluidas, CancellationToken cancelacion = default) =>
        acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                var ids = await Identificadores(
                    conexion,
                    transaccion,
                    "SELECT o.id FROM catalogo.obras o WHERE o.estado = 'activa' AND NOT (o.id = ANY(@excluidas)) ORDER BY random() LIMIT @cantidad",
                    [new NpgsqlParameter("excluidas", excluidas.ToArray()), new NpgsqlParameter("cantidad", cantidad)],
                    token).ConfigureAwait(false);
                return (IReadOnlyList<Obra>)await Cargar(conexion, transaccion, ids, token).ConfigureAwait(false);
            },
            cancelacion);

    /// <summary>
    /// «Ofrecible» (<c>web-muestrario-de-portada</c>) en la propia consulta, con las mismas reglas que el Dominio: obra activa con alguna edición activa que sea impresa o tenga una licencia que hoy rige e incluye Perú.
    /// </summary>
    private const string Ofrecible =
        "o.estado = 'activa' AND EXISTS (SELECT 1 FROM catalogo.ediciones e WHERE e.obra_id = o.id AND e.estado = 'activa' AND (e.tipo = 'impresa' OR EXISTS (SELECT 1 FROM catalogo.licencias l "
        + "WHERE l.edicion_id = e.id AND 'PE' = ANY(l.territorios) AND (l.tipo = 'dominio_publico' OR l.vigente_hasta >= @hoy))))";

    public Task<IReadOnlyList<Obra>> ObrasOfreciblesMasRecientes(DateOnly hoyEnLima, int cantidad, CancellationToken cancelacion = default) =>
        acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                var ids = await Identificadores(
                    conexion,
                    transaccion,
                    $"SELECT o.id FROM catalogo.obras o WHERE {Ofrecible} ORDER BY o.creada_en DESC, catalogo.normalizar(o.titulo), o.id LIMIT @cantidad",
                    [new NpgsqlParameter("hoy", hoyEnLima), new NpgsqlParameter("cantidad", cantidad)],
                    token).ConfigureAwait(false);
                return (IReadOnlyList<Obra>)await Cargar(conexion, transaccion, ids, token).ConfigureAwait(false);
            },
            cancelacion);

    /// <summary>El catálogo compacto del asistente (<c>asistente-compra-ia</c> D03): solo las columnas que el asistente usa, de las obras ofrecibles hoy, por título sin tildes ni mayúsculas, con tope.</summary>
    public Task<IReadOnlyList<ObraParaElAsistente>> ObrasOfrecidas(DateOnly hoyEnLima, int tope, CancellationToken cancelacion = default) =>
        acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                await using var comando = new NpgsqlCommand(
                    $"SELECT o.id, o.titulo, o.autor, o.categoria, o.descripcion FROM catalogo.obras o WHERE {Ofrecible} ORDER BY catalogo.normalizar(o.titulo), o.titulo, o.id LIMIT @tope",
                    conexion,
                    transaccion);
                comando.Parameters.AddWithValue("hoy", hoyEnLima);
                comando.Parameters.AddWithValue("tope", tope);
                var obras = new List<ObraParaElAsistente>();
                await using var filas = await comando.ExecuteReaderAsync(token).ConfigureAwait(false);
                while (await filas.ReadAsync(token).ConfigureAwait(false))
                {
                    obras.Add(new ObraParaElAsistente(filas.GetGuid(0), filas.GetString(1), filas.GetString(2), filas.GetString(3), await filas.IsDBNullAsync(4, token).ConfigureAwait(false) ? null : filas.GetString(4)));
                }

                return (IReadOnlyList<ObraParaElAsistente>)obras;
            },
            cancelacion);

    public Task<IReadOnlyList<CategoriaOfrecible>> CategoriasConObrasOfrecibles(DateOnly hoyEnLima, CancellationToken cancelacion = default) =>
        acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                // La misma normalización que el filtro por categoría del catálogo; el nombre que se muestra es el de la obra más reciente del grupo.
                await using var comando = new NpgsqlCommand(
                    $"SELECT (array_agg(o.categoria ORDER BY o.creada_en DESC, o.titulo, o.id))[1], count(*) FROM catalogo.obras o WHERE {Ofrecible} GROUP BY catalogo.normalizar(o.categoria)",
                    conexion,
                    transaccion);
                comando.Parameters.AddWithValue("hoy", hoyEnLima);
                var categorias = new List<CategoriaOfrecible>();
                await using var filas = await comando.ExecuteReaderAsync(token).ConfigureAwait(false);
                while (await filas.ReadAsync(token).ConfigureAwait(false))
                {
                    categorias.Add(new CategoriaOfrecible(filas.GetString(0), (int)Math.Min(int.MaxValue, filas.GetInt64(1))));
                }

                return (IReadOnlyList<CategoriaOfrecible>)categorias;
            },
            cancelacion);

    public Task<PortadaDeObra?> PortadaPorHuella(HuellaDeArchivo huella, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(huella);
        return acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                // Solo la huella de las portadas de obras (también dadas de baja): jamás la de un libro.
                await using var comando = new NpgsqlCommand("SELECT portada_clave, portada_tipo FROM catalogo.obras WHERE portada_huella = @huella ORDER BY id LIMIT 1", conexion, transaccion);
                comando.Parameters.AddWithValue("huella", huella.ComoBytes());
                await using var filas = await comando.ExecuteReaderAsync(token).ConfigureAwait(false);
                if (!await filas.ReadAsync(token).ConfigureAwait(false))
                {
                    return null;
                }

                TiposDeArchivo.TryDesdeNombre(filas.GetString(1), out var tipo);
                return new PortadaDeObra(filas.GetString(0), tipo, huella);
            },
            cancelacion);
    }

    public Task<PaginaDeObrasDeLaBase> BuscarParaAdministracion(FiltrosDeAdministracionDeObras filtros, int pagina, int tamano, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(filtros);
        return acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                var condicion = new StringBuilder(filtros.IncluirDadasDeBaja ? "TRUE" : "o.estado = 'activa'");
                var parametros = new List<NpgsqlParameter>();

                // Sin las dadas de baja, tampoco cuentan para el ISBN ni el formato las ediciones dadas de baja.
                var vigentes = filtros.IncluirDadasDeBaja ? string.Empty : " AND e.estado <> 'baja'";
                if (!string.IsNullOrEmpty(filtros.Texto))
                {
                    condicion.Append(" AND (").Append(Contiene("o.titulo", "texto")).Append(" OR ").Append(Contiene("o.autor", "texto"));
                    parametros.Add(new NpgsqlParameter("texto", filtros.Texto));
                    PorIsbn(condicion, parametros, filtros.Texto, vigentes);
                    condicion.Append(')');
                }

                if (!string.IsNullOrEmpty(filtros.Categoria))
                {
                    condicion.Append(" AND catalogo.normalizar(o.categoria) = catalogo.normalizar(@categoria)");
                    parametros.Add(new NpgsqlParameter("categoria", filtros.Categoria));
                }

                if (filtros.Formato is { } formato)
                {
                    condicion.Append(" AND EXISTS (SELECT 1 FROM catalogo.ediciones e WHERE e.obra_id = o.id AND e.tipo = @formato").Append(vigentes).Append(')');
                    parametros.Add(new NpgsqlParameter("formato", formato == FormatoDeEdicion.Digital ? "digital" : "impresa"));
                }

                var total = await Escalar<long>(conexion, transaccion, $"SELECT count(*) FROM catalogo.obras o WHERE {condicion}", parametros, token).ConfigureAwait(false);
                var paginados = parametros.Concat(new[] { new NpgsqlParameter("desplazamiento", (pagina - 1) * tamano), new NpgsqlParameter("tamano", tamano) });
                var ids = await Identificadores(conexion, transaccion, $"SELECT o.id FROM catalogo.obras o WHERE {condicion} {Orden} OFFSET @desplazamiento LIMIT @tamano", paginados, token).ConfigureAwait(false);
                return new PaginaDeObrasDeLaBase(await Cargar(conexion, transaccion, ids, token).ConfigureAwait(false), (int)Math.Min(int.MaxValue, total));
            },
            cancelacion);
    }

    public Task<IReadOnlyList<EdicionConObra>> BuscarImpresasPorCampos(TextoBuscado texto, CamposDeEdicion campos, int maximo, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(texto);
        var isbn = ComienzoDeIsbn.De(texto);
        var condiciones = new List<string>();
        if (campos.HasFlag(CamposDeEdicion.Titulo))
        {
            condiciones.Add(Contiene("o.titulo", "texto"));
        }

        if (campos.HasFlag(CamposDeEdicion.Autor))
        {
            condiciones.Add(Contiene("o.autor", "texto"));
        }

        if (campos.HasFlag(CamposDeEdicion.Isbn) && isbn.Vale)
        {
            condiciones.Add(CondicionDeIsbn("e"));
        }

        if (condiciones.Count == 0)
        {
            return Task.FromResult<IReadOnlyList<EdicionConObra>>([]);
        }

        return acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                var ids = await Identificadores(
                    conexion,
                    transaccion,
                    $"SELECT e.id FROM catalogo.ediciones e JOIN catalogo.obras o ON o.id = e.obra_id WHERE e.tipo = 'impresa' AND ({string.Join(" OR ", condiciones)}) ORDER BY o.titulo, o.id, e.id LIMIT @maximo",
                    [new NpgsqlParameter("texto", texto.Valor), .. ParametrosDeIsbn(isbn), new NpgsqlParameter("maximo", maximo)],
                    token).ConfigureAwait(false);
                return await EnSuOrden(conexion, transaccion, ids, token).ConfigureAwait(false);
            },
            cancelacion);
    }

    public Task<IReadOnlyList<string>> Sugerir(TipoDeSugerencia tipo, TextoBuscado texto, bool soloPublicadas, int maximo, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(texto);
        var isbn = ComienzoDeIsbn.De(texto);
        if (tipo == TipoDeSugerencia.Isbn && !isbn.Vale)
        {
            return Task.FromResult<IReadOnlyList<string>>([]);
        }

        // «Publicada» es lo que la tienda muestra: una obra activa con alguna edición que no esté dada de baja.
        var sql = tipo switch
        {
            TipoDeSugerencia.Isbn =>
                $"SELECT e.isbn13 FROM catalogo.ediciones e JOIN catalogo.obras o ON o.id = e.obra_id WHERE {CondicionDeIsbn("e")}{(soloPublicadas ? " AND o.estado = 'activa' AND e.estado <> 'baja'" : string.Empty)} ORDER BY e.isbn13 LIMIT @maximo",
            TipoDeSugerencia.Titulo => SugerenciasDe("o.titulo", soloPublicadas),
            TipoDeSugerencia.Autor => SugerenciasDe("o.autor", soloPublicadas),
            _ => throw new ArgumentOutOfRangeException(nameof(tipo), "El catálogo solo sugiere títulos, autores e ISBN."),
        };

        return acceso.Ejecutar(
            async (conexion, transaccion, token) =>
            {
                await using var comando = new NpgsqlCommand(sql, conexion, transaccion);
                NpgsqlParameter[] parametros = [new NpgsqlParameter("texto", texto.Valor), .. ParametrosDeIsbn(isbn), new NpgsqlParameter("maximo", maximo)];
                comando.Parameters.AddRange(parametros);
                var valores = new List<string>();
                await using var filas = await comando.ExecuteReaderAsync(token).ConfigureAwait(false);
                while (await filas.ReadAsync(token).ConfigureAwait(false))
                {
                    valores.Add(filas.GetString(0));
                }

                return (IReadOnlyList<string>)valores;
            },
            cancelacion);
    }

    /// <summary>
    /// El texto del parámetro como parte literal de un patrón: lo normaliza la base y <b>después</b> escapa <c>\</c>, <c>%</c> y <c>_</c>, de modo que tampoco un carácter que la normalización convierta en comodín valga como tal (BUS-20). El
    /// texto nunca se concatena al SQL: va como parámetro, y la expresión es constante, así que los índices de trigramas siguen sirviendo.
    /// </summary>
    private static string Literal(string parametro) => $@"regexp_replace(catalogo.normalizar(@{parametro}), '([\\%_])', '\\\1', 'g')";

    private static string Contiene(string columna, string parametro) => $"catalogo.normalizar({columna}) LIKE '%' || {Literal(parametro)} || '%'";

    private static string Empieza(string columna, string parametro) => $"catalogo.normalizar({columna}) LIKE {Literal(parametro)} || '%'";

    /// <summary>El ISBN-13 empieza por lo escrito o es el de un ISBN completo escrito en su forma de 10.</summary>
    private static string CondicionDeIsbn(string alias) => $"({alias}.isbn13 LIKE @isbn OR {alias}.isbn13 = @isbnCompleto)";

    private static NpgsqlParameter[] ParametrosDeIsbn(ComienzoDeIsbn isbn) =>
    [
        // Solo dígitos y «X»: no puede traer comodines.
        new NpgsqlParameter("isbn", NpgsqlTypes.NpgsqlDbType.Text) { Value = isbn.Escrito is null ? DBNull.Value : isbn.Escrito + "%" },
        new NpgsqlParameter("isbnCompleto", NpgsqlTypes.NpgsqlDbType.Text) { Value = (object?)isbn.Completo ?? DBNull.Value },
    ];

    /// <summary>Añade «o alguna de sus ediciones tiene ese ISBN» a las condiciones de una obra, con un arreglo para que la consulta pueda usar los índices de cada rama.</summary>
    private static void PorIsbn(StringBuilder condicion, List<NpgsqlParameter> parametros, string escrito, string soloEdiciones)
    {
        if (TextoBuscado.Leer(escrito, int.MaxValue).Texto is not { } texto || ComienzoDeIsbn.De(texto) is not { Vale: true } isbn)
        {
            return;
        }

        condicion.Append(" OR o.id = ANY (ARRAY(SELECT e.obra_id FROM catalogo.ediciones e WHERE ").Append(CondicionDeIsbn("e")).Append(soloEdiciones).Append("))");
        parametros.AddRange(ParametrosDeIsbn(isbn));
    }

    private static string SugerenciasDe(string columna, bool soloPublicadas) =>
        $"SELECT {columna} FROM catalogo.obras o WHERE {Contiene(columna, "texto")}"
        + (soloPublicadas ? " AND o.estado = 'activa' AND EXISTS (SELECT 1 FROM catalogo.ediciones e WHERE e.obra_id = o.id AND e.estado <> 'baja')" : string.Empty)
        + $" GROUP BY {columna} ORDER BY ({Empieza(columna, "texto")}) DESC, catalogo.normalizar({columna}), {columna} LIMIT @maximo";

    private static (string Condicion, List<NpgsqlParameter> Parametros) Condiciones(FiltrosDeObras f)
    {
        var condicion = new StringBuilder("o.estado = 'activa'");
        var parametros = new List<NpgsqlParameter>();
        if (!string.IsNullOrEmpty(f.Texto))
        {
            // Un solo texto para título, autor, editorial e ISBN (BUS-01).
            condicion.Append(" AND (").Append(Contiene("o.titulo", "texto")).Append(" OR ").Append(Contiene("o.autor", "texto")).Append(" OR ").Append(Contiene("o.editorial", "texto"));
            parametros.Add(new NpgsqlParameter("texto", f.Texto));
            PorIsbn(condicion, parametros, f.Texto, " AND e.estado <> 'baja'");
            condicion.Append(')');
        }

        if (!string.IsNullOrEmpty(f.Autor))
        {
            condicion.Append(" AND ").Append(Contiene("o.autor", "autor"));
            parametros.Add(new NpgsqlParameter("autor", f.Autor));
        }

        if (!string.IsNullOrEmpty(f.Editorial))
        {
            condicion.Append(" AND ").Append(Contiene("o.editorial", "editorial"));
            parametros.Add(new NpgsqlParameter("editorial", f.Editorial));
        }

        if (!string.IsNullOrEmpty(f.Categoria))
        {
            condicion.Append(" AND catalogo.normalizar(o.categoria) = catalogo.normalizar(@categoria)");
            parametros.Add(new NpgsqlParameter("categoria", f.Categoria));
        }

        var (edicion, deEdicion) = CondicionDeEdicion(f, "e");
        condicion.Append(" AND EXISTS (SELECT 1 FROM catalogo.ediciones e WHERE e.obra_id = o.id AND ").Append(edicion).Append(')');
        parametros.AddRange(deEdicion);
        return (condicion.ToString(), parametros);
    }

    /// <summary>La edición no dada de baja que cumple formato y rango de precio (la misma edición cumple todo a la vez).</summary>
    private static (string Condicion, List<NpgsqlParameter> Parametros) CondicionDeEdicion(FiltrosDeObras f, string alias)
    {
        var condicion = new StringBuilder($"{alias}.estado <> 'baja'");
        var parametros = new List<NpgsqlParameter>();
        if (f.Formato is { } formato)
        {
            condicion.Append($" AND {alias}.tipo = @formato");
            parametros.Add(new NpgsqlParameter("formato", formato == FormatoDeEdicion.Digital ? "digital" : "impresa"));
        }

        if (f.PrecioMinimo is { } minimo)
        {
            condicion.Append($" AND {alias}.precio >= @precioMin");
            parametros.Add(new NpgsqlParameter("precioMin", minimo));
        }

        if (f.PrecioMaximo is { } maximo)
        {
            condicion.Append($" AND {alias}.precio <= @precioMax");
            parametros.Add(new NpgsqlParameter("precioMax", maximo));
        }

        return (condicion.ToString(), parametros);
    }

    private static async Task<T> Escalar<T>(NpgsqlConnection conexion, NpgsqlTransaction transaccion, string sql, IEnumerable<NpgsqlParameter> parametros, CancellationToken cancelacion)
    {
        await using var comando = new NpgsqlCommand(sql, conexion, transaccion);
        comando.Parameters.AddRange(parametros.Select(p => new NpgsqlParameter(p.ParameterName, p.Value)).ToArray());
        return (T)(await comando.ExecuteScalarAsync(cancelacion).ConfigureAwait(false))!;
    }

    private static async Task<List<Guid>> Identificadores(NpgsqlConnection conexion, NpgsqlTransaction transaccion, string sql, IEnumerable<NpgsqlParameter> parametros, CancellationToken cancelacion)
    {
        await using var comando = new NpgsqlCommand(sql, conexion, transaccion);
        comando.Parameters.AddRange(parametros.Select(p => new NpgsqlParameter(p.ParameterName, p.Value)).ToArray());
        var ids = new List<Guid>();
        await using var filas = await comando.ExecuteReaderAsync(cancelacion).ConfigureAwait(false);
        while (await filas.ReadAsync(cancelacion).ConfigureAwait(false))
        {
            ids.Add(filas.GetGuid(0));
        }

        return ids;
    }

    /// <summary>Las ediciones de esos identificadores con su obra, en el mismo orden.</summary>
    private static async Task<IReadOnlyList<EdicionConObra>> EnSuOrden(NpgsqlConnection conexion, NpgsqlTransaction transaccion, IReadOnlyList<Guid> ids, CancellationToken cancelacion)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var obraIds = await Identificadores(conexion, transaccion, "SELECT DISTINCT e.obra_id FROM catalogo.ediciones e WHERE e.id = ANY(@ids)", [new NpgsqlParameter("ids", ids.ToArray())], cancelacion).ConfigureAwait(false);
        var obras = await Cargar(conexion, transaccion, obraIds, cancelacion).ConfigureAwait(false);
        return [.. ids.Select(id => obras.FirstOrDefault(o => o.BuscarEdicion(id) is not null) is { } obra ? new EdicionConObra(obra, obra.BuscarEdicion(id)!) : null).OfType<EdicionConObra>()];
    }

    /// <summary>Carga las obras con todas sus ediciones y conserva el orden de los identificadores (el orden fijo de la búsqueda).</summary>
    private static async Task<List<Obra>> Cargar(NpgsqlConnection conexion, NpgsqlTransaction transaccion, IReadOnlyList<Guid> ids, CancellationToken cancelacion)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var obras = await RepositorioDeObrasPostgres.CargarVarias(conexion, transaccion, "WHERE id = ANY(@ids)", [new NpgsqlParameter("ids", ids.ToArray())], string.Empty, cancelacion).ConfigureAwait(false);
        var posicion = ids.Select((id, i) => (id, i)).ToDictionary(p => p.id, p => p.i);
        return obras.OrderBy(o => posicion[o.Id]).ToList();
    }
}

/// <summary>El azar del catálogo para «Sorpréndeme» (<see cref="IAzarDelCatalogo"/>): el generador compartido de .NET, sin ningún efecto de seguridad (solo elige una obra entre las disponibles).</summary>
public sealed class AzarDelCatalogo : IAzarDelCatalogo
{
    public int Siguiente(int maximoExclusivo) => Random.Shared.Next(maximoExclusivo);
}
