namespace BabelHub.Ecommerce.Domain.Web;

/// <summary>Las ventas de una edición bajo la obra a la que pertenece (o bajo sí misma, si no se conoce su obra).</summary>
public sealed record VentaDeUnaObra(Guid ObraId, string Titulo, int Unidades, decimal Importe, DateTimeOffset VentaMasReciente);

public sealed record PuestoDeTitulo(int Puesto, string Titulo, int Unidades, decimal Importe);

/// <summary>
/// Los títulos más vendidos (<c>ecommerce-indicadores</c> KPI-08): una fila por obra, sumando sus ediciones, con el título copiado en su venta más reciente; por unidades, luego por importe y luego por título, hasta 20.
/// </summary>
public static class RankingDeTitulos
{
    public const int Maximo = 20;

    public static IReadOnlyList<PuestoDeTitulo> DeLasVentas(IEnumerable<VentaDeUnaObra> ventas)
    {
        ArgumentNullException.ThrowIfNull(ventas);
        return [.. ventas
            .GroupBy(v => v.ObraId)
            .Select(g => (
                Obra: g.Key,
                Titulo: g.OrderByDescending(v => v.VentaMasReciente).ThenBy(v => v.Titulo, StringComparer.Ordinal).First().Titulo,
                Unidades: g.Sum(v => v.Unidades),
                Importe: g.Sum(v => v.Importe)))
            .OrderByDescending(o => o.Unidades)
            .ThenByDescending(o => o.Importe)
            // Sin distinguir mayúsculas y con las tildes en su sitio; la obra desempata dos títulos iguales.
            .ThenBy(o => o.Titulo, StringComparer.InvariantCultureIgnoreCase)
            .ThenBy(o => o.Obra)
            .Take(Maximo)
            .Select((o, i) => new PuestoDeTitulo(i + 1, o.Titulo, o.Unidades, o.Importe))];
    }
}
