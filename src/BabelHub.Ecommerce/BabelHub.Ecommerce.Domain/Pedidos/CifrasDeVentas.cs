namespace BabelHub.Ecommerce.Domain.Pedidos;

/// <summary>Un pedido pagado y cuándo se aprobó su cobro.</summary>
public sealed record PedidoVendido(Pedido Pedido, DateTimeOffset AprobadoEn);

/// <summary>Unidades e importe de un formato en una sucursal; sin sucursal son las digitales o las impresas sin sucursal registrada.</summary>
public sealed record SumaDeVentas(string? CodigoDeSucursal, bool EsDigital, int Unidades, decimal Importe);

/// <summary>Unidades e importe de una edición, con el título copiado en su venta más reciente.</summary>
public sealed record SumaPorEdicion(Guid EdicionId, bool EsDigital, int Unidades, decimal Importe, string Titulo, DateTimeOffset VentaMasReciente);

/// <summary>Las ventas sumadas; <see cref="Envio"/> es nulo cuando se suman las de una sucursal.</summary>
public sealed record VentasSumadas(IReadOnlyList<SumaDeVentas> PorSucursal, decimal? Envio, IReadOnlyList<SumaPorEdicion> PorEdicion);

public sealed record PedidosPorEstadoDerivado(EstadoDePedido Estado, int Pedidos);

/// <summary>Una línea con la sucursal que la atiende (nula en las digitales y en las impresas sin sucursal).</summary>
public sealed record LineaAtribuida(Guid LineaId, string? CodigoDeSucursal, bool EsDigital);

/// <summary>
/// Las cifras de ventas y de pedidos (<c>ecommerce-indicadores</c> KPI-04, KPI-05, KPI-07, KPI-20), con las reglas que ya mandan en Pedidos: cada línea impresa es de la sucursal que la atiende (<see cref="Pedido.SucursalDeLaLinea"/>, PED-43) y
/// el estado de un pedido en una sucursal es el que deriva solo de sus líneas (<see cref="DerivacionDelEstadoDelPedido"/>, PED-20).
/// </summary>
public static class CifrasDeVentas
{
    /// <summary>
    /// Las ventas brutas, sin las líneas anuladas y sin el envío en las sumas; un pedido con dos cobros cuenta una vez, con el primero. Con <paramref name="soloDeLaSucursal"/>, solo sus impresos y sin envío. El envío es el de los pedidos con
    /// alguna línea sin anular.
    /// </summary>
    public static VentasSumadas Sumar(IEnumerable<PedidoVendido> vendidos, string? soloDeLaSucursal)
    {
        ArgumentNullException.ThrowIfNull(vendidos);
        var envio = 0m;
        var lineas = new List<(string? Sucursal, LineaDePedido Linea, DateTimeOffset AprobadoEn)>();
        foreach (var venta in vendidos.GroupBy(v => v.Pedido.Id).Select(g => g.OrderBy(v => v.AprobadoEn).First()))
        {
            var vivas = venta.Pedido.Lineas.Where(l => !EstaAnulada(l)).ToList();
            if (vivas.Count > 0)
            {
                envio += venta.Pedido.CostoDeEnvio;
            }

            lineas.AddRange(vivas
                .Select(l => (Sucursal: venta.Pedido.SucursalDeLaLinea(l), Linea: l, venta.AprobadoEn))
                .Where(l => soloDeLaSucursal is null || EsDeLaSucursal(l.Sucursal, soloDeLaSucursal)));
        }

        var porSucursal = lineas
            .GroupBy(l => (l.Sucursal, l.Linea.EsDigital))
            .Select(g => new SumaDeVentas(g.Key.Sucursal, g.Key.EsDigital, g.Sum(l => l.Linea.Cantidad), g.Sum(l => l.Linea.Importe)))
            // Las sucursales por código y, al final, las impresas sin sucursal y las digitales.
            .OrderBy(s => s.CodigoDeSucursal is null)
            .ThenBy(s => s.CodigoDeSucursal, StringComparer.Ordinal)
            .ThenBy(s => s.EsDigital)
            .ToList();
        var porEdicion = lineas
            .GroupBy(l => l.Linea.EdicionId)
            .Select(g =>
            {
                var reciente = g.OrderByDescending(l => l.AprobadoEn).ThenBy(l => l.Linea.Id).First();
                return new SumaPorEdicion(g.Key, reciente.Linea.EsDigital, g.Sum(l => l.Linea.Cantidad), g.Sum(l => l.Linea.Importe), reciente.Linea.Titulo, reciente.AprobadoEn);
            })
            .OrderBy(e => e.EdicionId)
            .ToList();
        return new VentasSumadas(porSucursal, soloDeLaSucursal is null ? envio : null, porEdicion);
    }

    /// <summary>Cuántos pedidos hay en cada estado, solo los estados con alguno. Con sucursal, los que tienen impresos suyos, con el estado que resulta solo de esas líneas.</summary>
    public static IReadOnlyList<PedidosPorEstadoDerivado> PorEstado(IEnumerable<Pedido> pedidos, string? sucursal)
    {
        ArgumentNullException.ThrowIfNull(pedidos);
        var estados = sucursal is null
            ? pedidos.Select(p => (EstadoDePedido?)p.Estado)
            : pedidos.Select(p =>
            {
                var suyas = p.Lineas.Where(l => !l.EsDigital && EsDeLaSucursal(p.SucursalDeLaLinea(l), sucursal)).Select(l => l.EstadoImpreso!.Value).ToList();
                return suyas.Count == 0 ? (EstadoDePedido?)null : DerivacionDelEstadoDelPedido.Derivar(suyas, []);
            });
        return [.. estados.OfType<EstadoDePedido>().GroupBy(e => e).OrderBy(g => g.Key).Select(g => new PedidosPorEstadoDerivado(g.Key, g.Count()))];
    }

    /// <summary>De las líneas pedidas, las que existen en esos pedidos; con sucursal, solo las suyas.</summary>
    public static IReadOnlyList<LineaAtribuida> Clasificar(IEnumerable<Pedido> pedidos, IReadOnlyCollection<Guid> lineaIds, string? sucursal)
    {
        ArgumentNullException.ThrowIfNull(pedidos);
        ArgumentNullException.ThrowIfNull(lineaIds);
        var pedidas = lineaIds.ToHashSet();
        return [.. pedidos
            .SelectMany(p => p.Lineas.Where(l => pedidas.Contains(l.Id)).Select(l => new LineaAtribuida(l.Id, p.SucursalDeLaLinea(l), l.EsDigital)))
            .Where(l => sucursal is null || EsDeLaSucursal(l.CodigoDeSucursal, sucursal))];
    }

    private static bool EstaAnulada(LineaDePedido linea) => linea.EstadoImpreso == EstadoDeLineaImpresa.Anulado || linea.EstadoDigital == EstadoDeLineaDigital.Anulado;

    private static bool EsDeLaSucursal(string? sucursalDeLaLinea, string pedida) => string.Equals(sucursalDeLaLinea, pedida, StringComparison.Ordinal);
}
