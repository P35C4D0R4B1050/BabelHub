namespace BabelHub.Ecommerce.Domain.Web;

public sealed record ImporteDeLinea(Guid LineaId, decimal Monto);

/// <summary>Un reembolso completado. Una compensación devuelve un pago que no originó un pedido y no lleva líneas.</summary>
public sealed record ReembolsoARepartir(bool EsCompensacion, decimal Importe, decimal Envio, IReadOnlyList<ImporteDeLinea> Lineas);

/// <summary>De quién es una línea: su sucursal (nula en las digitales y en las impresas sin sucursal) y si es digital.</summary>
public sealed record LineaDeUnReembolso(Guid LineaId, string? CodigoDeSucursal, bool EsDigital);

/// <summary>Las filas de KPI-24, en el orden en que se muestran.</summary>
public enum TipoDeFilaRepartida
{
    Sucursal,
    Digitales,
    SinSucursal,
    Envio,
    SinPedido,
}

public sealed record FilaRepartida(TipoDeFilaRepartida Tipo, string? CodigoDeSucursal, int Reembolsos, decimal Importe);

/// <summary>Las filas con algún reembolso y el total, que cuenta cada reembolso una vez.</summary>
public sealed record ReembolsosRepartidos(IReadOnlyList<FilaRepartida> Filas, int Reembolsos, decimal Importe, bool FilasPuedenRepetir);

/// <summary>
/// El reparto de los reembolsos (<c>ecommerce-indicadores</c> KPI-11, KPI-24). En la red, cada importe va a la sucursal de su línea, a digitales, a sin sucursal, a envío o a sin pedido, y las filas suman el total. En una sucursal solo cuentan sus
/// líneas, sin envío. Un reembolso cuyo importe no es el de sus líneas y su envío, o con importes negativos, es un dato inválido: no se reparten cifras a medias.
/// </summary>
public static class RepartoDeReembolsos
{
    public static ReembolsosRepartidos DeLaRed(IReadOnlyCollection<ReembolsoARepartir> reembolsos, IReadOnlyCollection<LineaDeUnReembolso> lineas)
    {
        var deQuien = PorLinea(reembolsos, lineas);
        var partes = new List<(int Reembolso, TipoDeFilaRepartida Tipo, string? Sucursal, decimal Importe)>();
        var indice = 0;
        foreach (var reembolso in reembolsos)
        {
            if (reembolso.EsCompensacion)
            {
                partes.Add((indice, TipoDeFilaRepartida.SinPedido, null, reembolso.Importe));
            }
            else
            {
                foreach (var parte in reembolso.Lineas)
                {
                    var (tipo, sucursal) = deQuien.GetValueOrDefault(parte.LineaId) switch
                    {
                        { EsDigital: true } => (TipoDeFilaRepartida.Digitales, (string?)null),
                        { CodigoDeSucursal: { } codigo } => (TipoDeFilaRepartida.Sucursal, codigo),
                        _ => (TipoDeFilaRepartida.SinSucursal, null),
                    };
                    partes.Add((indice, tipo, sucursal, parte.Monto));
                }

                if (reembolso.Envio > 0m)
                {
                    partes.Add((indice, TipoDeFilaRepartida.Envio, null, reembolso.Envio));
                }
            }

            indice++;
        }

        return new ReembolsosRepartidos(Filas(partes), reembolsos.Count, reembolsos.Sum(r => r.Importe), FilasPuedenRepetir: true);
    }

    public static ReembolsosRepartidos DeUnaSucursal(string codigoDeSucursal, IReadOnlyCollection<ReembolsoARepartir> reembolsos, IReadOnlyCollection<LineaDeUnReembolso> lineas)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoDeSucursal);
        var deQuien = PorLinea(reembolsos, lineas);
        var partes = reembolsos
            .Where(r => !r.EsCompensacion)
            .SelectMany((r, indice) => r.Lineas
                .Where(l => deQuien.GetValueOrDefault(l.LineaId) is { EsDigital: false } linea && string.Equals(linea.CodigoDeSucursal, codigoDeSucursal, StringComparison.Ordinal))
                .Select(l => (Reembolso: indice, Tipo: TipoDeFilaRepartida.Sucursal, Sucursal: (string?)codigoDeSucursal, Importe: l.Monto)))
            .ToList();
        return new ReembolsosRepartidos(Filas(partes), partes.Select(p => p.Reembolso).Distinct().Count(), partes.Sum(p => p.Importe), FilasPuedenRepetir: false);
    }

    private static IReadOnlyList<FilaRepartida> Filas(IEnumerable<(int Reembolso, TipoDeFilaRepartida Tipo, string? Sucursal, decimal Importe)> partes) =>
        [.. partes
            .GroupBy(p => (p.Tipo, p.Sucursal))
            .OrderBy(g => g.Key.Tipo)
            .ThenBy(g => g.Key.Sucursal, StringComparer.Ordinal)
            .Select(g => new FilaRepartida(g.Key.Tipo, g.Key.Sucursal, g.Select(p => p.Reembolso).Distinct().Count(), g.Sum(p => p.Importe)))];

    private static Dictionary<Guid, LineaDeUnReembolso> PorLinea(IReadOnlyCollection<ReembolsoARepartir> reembolsos, IReadOnlyCollection<LineaDeUnReembolso> lineas)
    {
        ArgumentNullException.ThrowIfNull(reembolsos);
        ArgumentNullException.ThrowIfNull(lineas);
        foreach (var r in reembolsos)
        {
            var negativo = r.Importe < 0m || r.Envio < 0m || r.Lineas.Any(l => l.Monto < 0m);
            if (negativo || (!r.EsCompensacion && r.Importe != r.Lineas.Sum(l => l.Monto) + r.Envio))
            {
                throw new InvalidOperationException("Un reembolso no cuadra con sus líneas y su envío.");
            }
        }

        return lineas.DistinctBy(l => l.LineaId).ToDictionary(l => l.LineaId);
    }
}
