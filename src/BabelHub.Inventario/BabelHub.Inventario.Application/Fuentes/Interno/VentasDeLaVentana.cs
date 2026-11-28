using BabelHub.Inventario.Application.Plataforma;
using BabelHub.Inventario.Domain.Fuentes;

namespace BabelHub.Inventario.Application.Fuentes.Interno;

/// <summary>
/// Las unidades vendidas de los últimos 30 días de <b>toda la red</b> (FUE-21): la única lectura de la que salen la cifra de una sucursal y la de cada edición (PNL-09, D03). Se pide siempre la red y se filtra después: así la cifra de una
/// sucursal es la misma que la de la red, porque lo devuelto de un pedido se reparte entre sus sucursales (SEL-46).
/// </summary>
internal static class VentasDeLaVentana
{
    /// <summary>La ventana de FUE-21, en días.</summary>
    public const int Dias = 30;

    public static async Task<UnidadesVendidas> Calcular(IOrigenDeUnidadesVendidas origen, IReingresosPorDevolucion reingresos, IReloj reloj, CancellationToken cancelacion)
    {
        var hasta = reloj.Ahora;
        var ventas = await origen.Ventas(null, hasta.AddDays(-Dias), hasta, cancelacion).ConfigureAwait(false);
        var pedidos = ventas.Where(v => v.Unidades > 0).Select(v => v.PedidoId).Distinct().ToList();
        var devueltas = pedidos.Count == 0 ? [] : await reingresos.PorPedidos(pedidos, cancelacion).ConfigureAwait(false);

        return UnidadesVendidas.Calcular(
            ventas.Select(v => new VentaDeEdicion(v.PedidoId, v.EdicionId, v.FuenteId, v.Unidades)),
            devueltas.Select(d => new DevueltoDeEdicion(d.PedidoId, d.EdicionId, d.Unidades)));
    }
}
