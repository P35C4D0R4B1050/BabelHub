using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Pedidos;

// Las cifras de Pedidos para los indicadores (ecommerce-indicadores, plan §4): la administración central o el encargado de la sucursal pedida, comprobado en la Aplicación de Pedidos. Solo cifras agregadas, ediciones y líneas opacas: ningún
// número de pedido ni dato de la cuenta de un cliente.

/// <summary>Un pedido con un cobro aprobado: Pedidos no consulta a Pagos para sus cifras, quien las compone le dice cuáles y cuándo.</summary>
public sealed record CobroDeUnPedido(Guid PedidoId, DateTimeOffset AprobadoEn);

/// <summary>Las ventas de un formato en una sucursal. Sin <see cref="CodigoDeSucursal"/> son las digitales o, si no es digital, las impresas sin sucursal registrada.</summary>
public sealed record VentaPorSucursal(string? CodigoDeSucursal, bool EsDigital, int Unidades, decimal Importe);

/// <summary>Una edición vendida: sus unidades e importe, el título copiado en su venta más reciente y cuándo fue.</summary>
public sealed record VentaDeUnaEdicion(Guid EdicionId, bool EsDigital, int Unidades, decimal Importe, string Titulo, DateTimeOffset VentaMasReciente);

/// <summary>Las ventas de unos cobros: por sucursal y formato, el costo de envío (solo sin sucursal pedida; nulo con ella) y por edición.</summary>
public sealed record VentasDeLosCobros(IReadOnlyList<VentaPorSucursal> PorSucursal, decimal? Envio, IReadOnlyList<VentaDeUnaEdicion> PorEdicion);

public sealed record PedidosEnUnEstado(EstadoVisibleDelPedido Estado, int Pedidos);

/// <summary>Una línea que existe: su sucursal (nula en las digitales y en las impresas sin sucursal) y si es digital.</summary>
public sealed record LineaClasificada(Guid LineaId, string? CodigoDeSucursal, bool EsDigital);

public interface ICifrasDeVentas
{
    public const int LineasPorLote = 500;

    /// <summary>Las ventas sin líneas anuladas de esos pedidos; con <paramref name="codigoDeSucursal"/>, solo sus impresos y sin envío.</summary>
    Task<Resultado<VentasDeLosCobros>> Ventas(IReadOnlyCollection<CobroDeUnPedido> cobros, string? codigoDeSucursal, CancellationToken cancelacion = default);

    /// <summary>
    /// Los pedidos creados desde <paramref name="desde"/> (incluido) hasta <paramref name="hasta"/> (excluido) por su estado actual; con <paramref name="codigoDeSucursal"/>, los que tienen impresos suyos, con el estado que resulta solo de
    /// esas líneas (PED-20). Solo los estados con algún pedido.
    /// </summary>
    Task<Resultado<IReadOnlyList<PedidosEnUnEstado>>> PedidosPorEstado(DateTimeOffset desde, DateTimeOffset hasta, string? codigoDeSucursal, CancellationToken cancelacion = default);

    /// <summary>
    /// De hasta <see cref="LineasPorLote"/> líneas, las que existen; con <paramref name="codigoDeSucursal"/>, las ajenas <b>se omiten sin evento</b>: es la pantalla filtrando, no un intento de la persona.
    /// </summary>
    Task<Resultado<IReadOnlyList<LineaClasificada>>> ClasificarLineas(IReadOnlyCollection<Guid> lineaIds, string? codigoDeSucursal, CancellationToken cancelacion = default);
}
