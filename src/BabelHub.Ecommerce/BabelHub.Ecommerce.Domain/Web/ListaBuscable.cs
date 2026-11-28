namespace BabelHub.Ecommerce.Domain.Web;

/// <summary>Por qué dato se busca en una lista (<c>web-busqueda-en-listas</c> spec §5).</summary>
public enum CampoDeBusqueda
{
    Titulo,
    Autor,
    Editorial,
    Isbn,
    Sucursal,
    NumeroDePedido,
    NumeroDeTraslado,
    NumeroDeDevolucion,
    NumeroDeEnvio,
    NumeroDeHoja,
    NumeroDeAcceso,
    NombreOCorreo,
}

/// <summary>
/// Una fila de la tabla §5 de la spec: la clave de la lista, por qué datos se busca (en el orden en que se sugieren) y si se ve sin sesión. <b>No autoriza</b>: quién ve cada lista lo comprueba su módulo dueño (BUS-19).
/// </summary>
public sealed record ListaBuscable
{
    private static readonly CampoDeBusqueda[] Sugeribles =
    [
        CampoDeBusqueda.Titulo, CampoDeBusqueda.Autor, CampoDeBusqueda.Isbn, CampoDeBusqueda.Sucursal,
        CampoDeBusqueda.NumeroDePedido, CampoDeBusqueda.NumeroDeTraslado, CampoDeBusqueda.NumeroDeDevolucion,
    ];

    private ListaBuscable(string clave, bool publica, CampoDeBusqueda[] campos)
    {
        Clave = clave;
        Publica = publica;
        Campos = campos;
        CamposSugeridos = [.. campos.Where(Sugeribles.Contains)];
    }

    public string Clave { get; }

    public bool Publica { get; }

    public IReadOnlyList<CampoDeBusqueda> Campos { get; }

    /// <summary>Los campos que además tienen sugerencias (BUS-08); vacío si la lista no sugiere nada. Nunca datos de personas.</summary>
    public IReadOnlyList<CampoDeBusqueda> CamposSugeridos { get; }

    public static IReadOnlyList<ListaBuscable> Todas { get; } =
    [
        Con("catalogo-de-la-tienda", true, CampoDeBusqueda.Titulo, CampoDeBusqueda.Autor, CampoDeBusqueda.Editorial, CampoDeBusqueda.Isbn),
        Con("mis-pedidos", CampoDeBusqueda.NumeroDePedido, CampoDeBusqueda.Titulo, CampoDeBusqueda.Isbn),
        Con("mi-biblioteca", CampoDeBusqueda.Titulo),
        Con("mis-devoluciones", CampoDeBusqueda.NumeroDeDevolucion, CampoDeBusqueda.NumeroDePedido, CampoDeBusqueda.Titulo),
        Con("mis-hojas", CampoDeBusqueda.NumeroDeHoja),
        Con("mis-solicitudes-sobre-datos"),
        Con("pedidos-de-recojo", CampoDeBusqueda.NumeroDePedido, CampoDeBusqueda.Titulo, CampoDeBusqueda.Isbn),
        Con("devoluciones-de-la-sucursal", CampoDeBusqueda.NumeroDeDevolucion, CampoDeBusqueda.NumeroDePedido, CampoDeBusqueda.Titulo),
        Con("envios", CampoDeBusqueda.NumeroDeEnvio, CampoDeBusqueda.NumeroDePedido, CampoDeBusqueda.Sucursal),
        Con("pedidos-a-domicilio", CampoDeBusqueda.NumeroDePedido, CampoDeBusqueda.Titulo, CampoDeBusqueda.Isbn, CampoDeBusqueda.Sucursal),
        Con("pedidos", CampoDeBusqueda.NumeroDePedido, CampoDeBusqueda.Titulo, CampoDeBusqueda.Isbn, CampoDeBusqueda.Sucursal),
        Con("operaciones-fallidas", CampoDeBusqueda.NumeroDePedido),
        Con("devoluciones-y-reportes", CampoDeBusqueda.NumeroDeDevolucion, CampoDeBusqueda.NumeroDePedido, CampoDeBusqueda.Titulo),
        Con("reembolsos", CampoDeBusqueda.NumeroDePedido),
        Con("hojas-de-reclamacion", CampoDeBusqueda.NumeroDeHoja),
        Con("solicitudes-sobre-datos"),
        Con("usuarios", CampoDeBusqueda.NombreOCorreo),
        Con("ayudas-de-la-biblioteca", CampoDeBusqueda.NumeroDeAcceso),
        Con("biblioteca-de-un-cliente", CampoDeBusqueda.Titulo),
        Con("catalogo-nacional", CampoDeBusqueda.Titulo, CampoDeBusqueda.Autor, CampoDeBusqueda.Isbn),
        Con("ingresos-de-una-edicion"),
        Con("costos-de-envio", CampoDeBusqueda.Sucursal),
        Con("alertas-de-seguridad"),
        Con("inventario-de-sucursal", CampoDeBusqueda.Titulo, CampoDeBusqueda.Autor, CampoDeBusqueda.Isbn),
        Con("historial-de-ajustes", CampoDeBusqueda.Titulo, CampoDeBusqueda.Isbn),
        Con("traslados-de-la-sucursal", CampoDeBusqueda.NumeroDeTraslado, CampoDeBusqueda.Titulo, CampoDeBusqueda.Isbn, CampoDeBusqueda.Sucursal),
        Con("traslados-de-la-red", CampoDeBusqueda.NumeroDeTraslado, CampoDeBusqueda.Titulo, CampoDeBusqueda.Isbn, CampoDeBusqueda.Sucursal),
        Con("sucursales", CampoDeBusqueda.Sucursal),
        Con("rutas", CampoDeBusqueda.Sucursal),
    ];

    public static ListaBuscable? De(string? clave) => Todas.FirstOrDefault(l => string.Equals(l.Clave, clave, StringComparison.Ordinal));

    private static ListaBuscable Con(string clave, params CampoDeBusqueda[] campos) => new(clave, publica: false, campos);

    private static ListaBuscable Con(string clave, bool publica, params CampoDeBusqueda[] campos) => new(clave, publica, campos);
}

/// <summary>El orden de las sugerencias de una lista (BUS-07): primero las que empiezan por lo escrito, sin repetir y hasta <see cref="Maximo"/>; dentro de cada grupo se conserva el orden en que llegan.</summary>
public static class OrdenDeSugerencias
{
    public const int Maximo = 8;

    /// <param name="candidatas">Lo que ofrecen los dueños y el catálogo, en su orden.</param>
    /// <param name="comparable">La forma con la que dos candidatas se consideran la misma (sin tildes ni mayúsculas).</param>
    /// <param name="empiezaPorLoEscrito">Si la candidata empieza por lo escrito como texto, ISBN o número.</param>
    public static IReadOnlyList<T> Ordenar<T>(IEnumerable<T> candidatas, Func<T, string> comparable, Func<T, bool> empiezaPorLoEscrito)
    {
        ArgumentNullException.ThrowIfNull(candidatas);
        ArgumentNullException.ThrowIfNull(comparable);
        ArgumentNullException.ThrowIfNull(empiezaPorLoEscrito);
        return [.. candidatas.DistinctBy(comparable, StringComparer.Ordinal).OrderBy(c => empiezaPorLoEscrito(c) ? 0 : 1).Take(Maximo)];
    }
}
