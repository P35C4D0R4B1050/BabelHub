namespace BabelHub.Inventario.Domain.Fuentes;

/// <summary>Las unidades de una edición vendidas en un pedido, ya atribuidas a la sucursal que despacha o entrega (FUE-22).</summary>
public readonly record struct VentaDeEdicion(Guid PedidoId, Guid EdicionId, Guid FuenteId, int Unidades);

/// <summary>Las unidades de una edición de un pedido que volvieron al stock por devolución, en cualquier sucursal.</summary>
public readonly record struct DevueltoDeEdicion(Guid PedidoId, Guid EdicionId, int Unidades);

/// <summary>
/// Las unidades vendidas por sucursal y edición (FUE-21, FUE-22, SEL-46): de aquí salen tanto la cifra de una sucursal como la de cada una de sus ediciones, así que la segunda siempre suma la primera. Las ventas llegan sin los pedidos
/// anulados. Cada pedido, edición y sucursal cuenta <b>una sola vez</b> (si se repite, la de más unidades); lo devuelto de un pedido y edición se resta una sola vez, repartido entre sus sucursales por identificador ascendente y sin pasar
/// de lo vendido en cada una, de modo que nunca queda un valor negativo.
/// </summary>
public sealed class UnidadesVendidas
{
    private readonly Dictionary<(Guid FuenteId, Guid EdicionId), long> _porSucursalYEdicion;

    private UnidadesVendidas(Dictionary<(Guid FuenteId, Guid EdicionId), long> porSucursalYEdicion) => _porSucursalYEdicion = porSucursalYEdicion;

    public static UnidadesVendidas Calcular(IEnumerable<VentaDeEdicion> ventas, IEnumerable<DevueltoDeEdicion> devoluciones)
    {
        ArgumentNullException.ThrowIfNull(ventas);
        ArgumentNullException.ThrowIfNull(devoluciones);

        var unicas = ventas
            .Where(v => v.Unidades > 0)
            .GroupBy(v => (v.PedidoId, v.EdicionId, v.FuenteId))
            .Select(g => g.OrderByDescending(v => v.Unidades).First());

        var devueltas = devoluciones
            .GroupBy(d => (d.PedidoId, d.EdicionId))
            .ToDictionary(g => g.Key, g => g.Sum(d => (long)Math.Max(0, d.Unidades)));

        var total = new Dictionary<(Guid FuenteId, Guid EdicionId), long>();
        foreach (var delPedido in unicas.GroupBy(v => (v.PedidoId, v.EdicionId)))
        {
            var porRestar = devueltas.GetValueOrDefault(delPedido.Key);
            foreach (var venta in delPedido.OrderBy(v => v.FuenteId))
            {
                var restadas = Math.Min(porRestar, venta.Unidades);
                porRestar -= restadas;
                var clave = (venta.FuenteId, venta.EdicionId);
                total[clave] = total.GetValueOrDefault(clave) + venta.Unidades - restadas;
            }
        }

        return new UnidadesVendidas(total);
    }

    /// <summary>Lo vendido de esa edición en esa sucursal; cero si no vendió.</summary>
    public int De(Guid fuenteId, Guid edicionId) => Tope(_porSucursalYEdicion.GetValueOrDefault((fuenteId, edicionId)));

    /// <summary>La cifra de la sucursal: la suma de sus ediciones.</summary>
    public int DeLaSucursal(Guid fuenteId) => Tope(_porSucursalYEdicion.Where(p => p.Key.FuenteId == fuenteId).Sum(p => p.Value));

    private static int Tope(long unidades) => (int)Math.Min(int.MaxValue, unidades);
}
