namespace BabelHub.Inventario.Domain.Traslados;

/// <summary>Cuántos traslados de un estado van de una fuente a otra.</summary>
public readonly record struct ConteoDeTraslados(EstadoDeTraslado Estado, Guid OrigenId, Guid DestinoId, int Traslados);

/// <summary>Una fuente en un estado: cuántos traslados la tienen como origen y cuántos como destino.</summary>
public sealed record FilaDelResumenDeTraslados(Guid FuenteId, EstadoDeTraslado Estado, int ComoOrigen, int ComoDestino);

/// <summary>
/// El resumen de traslados por estado, origen y destino (<c>ecommerce-indicadores</c> KPI-10). Cada traslado cuenta una vez como origen y una como destino, así que el total de un estado es la suma de «como origen». Solo trae las filas con
/// algún traslado, ordenadas por fuente y estado.
/// </summary>
public static class ResumenDeTraslados
{
    /// <summary>Con <paramref name="soloDeLaFuente"/>, solo sus filas: lo que ve quien consulta una sucursal.</summary>
    public static IReadOnlyList<FilaDelResumenDeTraslados> Agrupar(IEnumerable<ConteoDeTraslados> conteos, Guid? soloDeLaFuente = null)
    {
        ArgumentNullException.ThrowIfNull(conteos);
        var filas = new Dictionary<(Guid Fuente, EstadoDeTraslado Estado), (int ComoOrigen, int ComoDestino)>();

        void Sumar(Guid fuente, EstadoDeTraslado estado, int comoOrigen, int comoDestino)
        {
            if (soloDeLaFuente is { } pedida && fuente != pedida)
            {
                return;
            }

            var actual = filas.GetValueOrDefault((fuente, estado));
            filas[(fuente, estado)] = (actual.ComoOrigen + comoOrigen, actual.ComoDestino + comoDestino);
        }

        foreach (var conteo in conteos)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(conteo.Traslados, nameof(conteos));
            if (conteo.Traslados == 0)
            {
                continue;
            }

            Sumar(conteo.OrigenId, conteo.Estado, conteo.Traslados, 0);
            Sumar(conteo.DestinoId, conteo.Estado, 0, conteo.Traslados);
        }

        return [.. filas.OrderBy(f => f.Key.Fuente).ThenBy(f => f.Key.Estado).Select(f => new FilaDelResumenDeTraslados(f.Key.Fuente, f.Key.Estado, f.Value.ComoOrigen, f.Value.ComoDestino))];
    }
}
