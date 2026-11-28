using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.Application.Pedidos.Interno;

/// <summary>
/// <see cref="ICifrasDeVentas"/> (<c>ecommerce-indicadores</c> KPI-02, KPI-04, KPI-05, KPI-08): la administración central, de la red o de una sucursal; el encargado, solo nombrando la suya (otra o ninguna es un acceso denegado), comprobado antes
/// de leer. Las reglas de atribución son del Dominio; se leen los pedidos <b>sin su contacto</b>.
/// </summary>
internal sealed class CifrasDeVentasDeLaAplicacion(AutorizadorDePedidos autorizador, IRepositorioDePedidos pedidos) : ICifrasDeVentas
{
    /// <summary>Tope de cobros de una consulta: muy por encima de los pedidos de 90 días, y una cota contra una entrada sin sentido.</summary>
    internal const int MaximoDeCobros = 50_000;

    private const int PedidosPorLectura = 1_000;

    /// <summary>El periodo más largo de los indicadores son 90 días; uno más cubre los extremos.</summary>
    private const int MaximoDeDias = 91;

    public async Task<Resultado<VentasDeLosCobros>> Ventas(IReadOnlyCollection<CobroDeUnPedido> cobros, string? codigoDeSucursal, CancellationToken cancelacion = default)
    {
        if (await Admitir(codigoDeSucursal, cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return Resultado<VentasDeLosCobros>.Fallo(rechazo);
        }

        if (cobros is null || cobros.Count > MaximoDeCobros)
        {
            return Resultado<VentasDeLosCobros>.Fallo(Invalido("cobros"));
        }

        var aprobadoEn = cobros.GroupBy(c => c.PedidoId).ToDictionary(g => g.Key, g => g.Min(c => c.AprobadoEn));
        var vendidos = new List<PedidoVendido>();
        foreach (var lote in aprobadoEn.Keys.Chunk(PedidosPorLectura))
        {
            // Un cobro sin pedido (una compra compensada) no aporta ventas.
            vendidos.AddRange((await pedidos.ListarPorIds(lote, cancelacion).ConfigureAwait(false)).Select(p => new PedidoVendido(p, aprobadoEn[p.Id])));
        }

        var sumas = CifrasDeVentas.Sumar(vendidos, codigoDeSucursal);
        return Resultado<VentasDeLosCobros>.Exito(new VentasDeLosCobros(
            [.. sumas.PorSucursal.Select(s => new VentaPorSucursal(s.CodigoDeSucursal, s.EsDigital, s.Unidades, s.Importe))],
            sumas.Envio,
            [.. sumas.PorEdicion.Select(e => new VentaDeUnaEdicion(e.EdicionId, e.EsDigital, e.Unidades, e.Importe, e.Titulo, e.VentaMasReciente))]));
    }

    public async Task<Resultado<IReadOnlyList<PedidosEnUnEstado>>> PedidosPorEstado(DateTimeOffset desde, DateTimeOffset hasta, string? codigoDeSucursal, CancellationToken cancelacion = default)
    {
        if (await Admitir(codigoDeSucursal, cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return Resultado<IReadOnlyList<PedidosEnUnEstado>>.Fallo(rechazo);
        }

        if (hasta <= desde || hasta - desde > TimeSpan.FromDays(MaximoDeDias))
        {
            return Resultado<IReadOnlyList<PedidosEnUnEstado>>.Fallo(
                new ErrorDeAplicacion(CategoriaDeError.Validacion, ClavesDePedidos.ValidacionFallida, [new ErrorDeCampo("hasta", ConstructorDeValidacion.FueraDeRango)]));
        }

        var creados = await pedidos.ListarCreadosEntre(desde, hasta, cancelacion).ConfigureAwait(false);
        return Resultado<IReadOnlyList<PedidosEnUnEstado>>.Exito(
            [.. CifrasDeVentas.PorEstado(creados, codigoDeSucursal).Select(e => new PedidosEnUnEstado(Visible(e.Estado), e.Pedidos))]);
    }

    private static EstadoVisibleDelPedido Visible(EstadoDePedido estado) => estado switch
    {
        EstadoDePedido.Confirmado => EstadoVisibleDelPedido.Confirmado,
        EstadoDePedido.EnTransito => EstadoVisibleDelPedido.EnTransito,
        EstadoDePedido.Recibido => EstadoVisibleDelPedido.Recibido,
        EstadoDePedido.EnPreparacion => EstadoVisibleDelPedido.EnPreparacion,
        EstadoDePedido.ListoParaRecojo => EstadoVisibleDelPedido.ListoParaRecojo,
        EstadoDePedido.Despachado => EstadoVisibleDelPedido.Despachado,
        EstadoDePedido.Entregado => EstadoVisibleDelPedido.Entregado,
        EstadoDePedido.NoRecogido => EstadoVisibleDelPedido.NoRecogido,
        EstadoDePedido.Anulado => EstadoVisibleDelPedido.Anulado,
        _ => throw new ArgumentOutOfRangeException(nameof(estado)),
    };

    public async Task<Resultado<IReadOnlyList<LineaClasificada>>> ClasificarLineas(IReadOnlyCollection<Guid> lineaIds, string? codigoDeSucursal, CancellationToken cancelacion = default)
    {
        if (await Admitir(codigoDeSucursal, cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return Resultado<IReadOnlyList<LineaClasificada>>.Fallo(rechazo);
        }

        if (lineaIds is null || lineaIds.Count > ICifrasDeVentas.LineasPorLote)
        {
            return Resultado<IReadOnlyList<LineaClasificada>>.Fallo(Invalido("lineaIds"));
        }

        if (lineaIds.Count == 0)
        {
            return Resultado<IReadOnlyList<LineaClasificada>>.Exito([]);
        }

        Guid[] pedidas = [.. lineaIds.Distinct()];
        var suyos = await pedidos.ListarConLineas(pedidas, cancelacion).ConfigureAwait(false);
        return Resultado<IReadOnlyList<LineaClasificada>>.Exito(
            [.. CifrasDeVentas.Clasificar(suyos, pedidas, codigoDeSucursal).Select(l => new LineaClasificada(l.LineaId, l.CodigoDeSucursal, l.EsDigital))]);
    }

    /// <summary>El rol y, para el encargado, que la sucursal pedida sea la suya: sin pedirla tampoco ve la red.</summary>
    private async Task<ErrorDeAplicacion?> Admitir(string? codigoDeSucursal, CancellationToken cancelacion)
    {
        var quien = await autorizador.ExigirRol(OperacionDePedidos.Indicadores, cancelacion).ConfigureAwait(false);
        if (!quien.EsExito)
        {
            return quien.Error;
        }

        return quien.Valor.EsEncargado ? await autorizador.ExigirSucursalDeLaRuta(quien.Valor, codigoDeSucursal ?? string.Empty, cancelacion).ConfigureAwait(false) : null;
    }

    private static ErrorDeAplicacion Invalido(string campo) =>
        new(CategoriaDeError.Validacion, ClavesDePedidos.ValidacionFallida, [new ErrorDeCampo(campo, ConstructorDeValidacion.DemasiadoLargo)]);
}
