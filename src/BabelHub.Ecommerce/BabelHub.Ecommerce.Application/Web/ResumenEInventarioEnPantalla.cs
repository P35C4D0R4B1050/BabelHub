using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web;

// ---------- Resumen de la sucursal (PNL-04, PNL-06, PNL-27) ----------

/// <summary>Un traslado que espera atención: por su número y su libro, con un enlace a donde se atiende.</summary>
public sealed record AlertaDeTraslado(Guid TrasladoId, long? Numero, LibroEnPantalla Libro, int Cantidad, DateTimeOffset SolicitadoEn);

/// <summary>Un título sin stock vendible que aún tiene stock físico, o con stock bajo.</summary>
public sealed record AlertaDeStock(LibroEnPantalla Libro, int Fisico, int Vendible);

/// <summary>Hasta 20 alertas de un tipo y cuántas más hay (PNL-27); sin elementos, no hay alertas de ese tipo.</summary>
public sealed record GrupoDeAlertas<T>(IReadOnlyList<T> Elementos, int Restantes);

/// <summary>
/// El resumen de una sucursal: sus cifras según las definiciones de la spec (§5) y sus alertas, las de traslados de la más antigua a la más reciente y las de stock en el orden del inventario. Cada bloque falla por separado.
/// </summary>
public sealed record ResumenDeSucursalEnPantalla(
    SucursalEnPantalla Sucursal,
    BloqueDePantalla<TotalesDeStock> Totales,
    BloqueDePantalla<int> UnidadesVendidas30,
    BloqueDePantalla<int> PedidosPorPreparar,
    BloqueDePantalla<int> TrasladosPorAtender,
    BloqueDePantalla<GrupoDeAlertas<AlertaDeTraslado>> PorAprobar,
    BloqueDePantalla<GrupoDeAlertas<AlertaDeTraslado>> PorDespachar,
    BloqueDePantalla<GrupoDeAlertas<AlertaDeTraslado>> EnCamino,
    BloqueDePantalla<GrupoDeAlertas<AlertaDeStock>> SinVendible,
    BloqueDePantalla<GrupoDeAlertas<AlertaDeStock>> StockBajo);

/// <summary>El resumen de la sucursal del encargado. Solo el encargado de esa sucursal. El código de su sucursal para <c>GET /sucursal</c> (PNL-01) lo da <see cref="ISucursalDelPersonal"/>.</summary>
public interface IResumenDeSucursal
{
    public const int AlertasPorTipo = 20;

    Task<Resultado<ResumenDeSucursalEnPantalla>> Consultar(string codigoDeSucursal, CancellationToken cancelacion = default);
}

// ---------- Inventario de una sucursal (PNL-07, PNL-08) ----------

public sealed record ConsultaDeInventarioEnPantalla(string CodigoDeSucursal, string? Texto = null, EstadoDeStockDeGestion? Estado = null, int Pagina = 1)
{
    public override string ToString() => $"{nameof(ConsultaDeInventarioEnPantalla)} {{ CodigoDeSucursal = {CodigoDeSucursal}, Pagina = {Pagina} }}";
}

/// <summary>Una edición impresa con registro de stock en la sucursal.</summary>
public sealed record FilaDeInventario(LibroEnPantalla Libro, int Fisico, int Reservado, int Vendible, int? UnidadesVendidas30, EstadoDeStockDeGestion Estado);

/// <summary>El inventario de una sucursal en páginas de 20. Si hay texto y el catálogo no responde, la búsqueda y las existencias no están disponibles; sin coincidencias no se consulta el Inventario.</summary>
public sealed record InventarioEnPantalla(SucursalEnPantalla Sucursal, EstadoDeLaBusqueda Busqueda, BloqueDePantalla<PaginaEnPantalla<FilaDeInventario>> Existencias);

/// <summary>El inventario de una sucursal: su encargado o, en cualquiera, la administración central.</summary>
public interface IInventarioEnPantalla
{
    Task<Resultado<InventarioEnPantalla>> Consultar(ConsultaDeInventarioEnPantalla consulta, CancellationToken cancelacion = default);
}
