using System.Globalization;

namespace BabelHub.Ecommerce.Domain.Catalogo;

/// <summary>Cómo se reparten las obras en la portada; una sección sin obras queda vacía.</summary>
public sealed record RepartoDeLaPortada(
    Obra? Destacado,
    IReadOnlyList<Obra> Estante,
    IReadOnlyList<Obra> NuevosYDestacados,
    IReadOnlyList<Obra> AlInstante);

/// <summary>
/// El muestrario automático de la portada (<c>web-muestrario-de-portada</c>): la <b>serie</b> son las obras ofrecibles de la más recientemente registrada a la más antigua, en empate por título, y de ella solo se
/// examinan las 50 primeras (MUE-15). El destacado es la primera, el estante las 4 siguientes y «Nuevos y destacados» las 8 que les siguen, sin repetir (DD-189); «Disponibles al instante» son las 8 primeras
/// con una digital en venta o una impresa con stock confirmado, y puede repetirlas (DD-196).
/// </summary>
public static class SerieDeLaPortada
{
    public const int MaximoDeObras = 50;

    public const int ObrasDelEstante = 4;

    public const int ObrasNuevas = 8;

    public const int ObrasAlInstante = 8;

    /// <summary>El orden de los títulos y las categorías en la portada: sin distinguir mayúsculas ni tildes.</summary>
    public static readonly StringComparer OrdenDeTextos = CultureInfo.InvariantCulture.CompareInfo.GetStringComparer(CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);

    /// <summary>Publicada (no dada de baja) y con al menos una edición que hoy se ofrece a la venta; una impresa agotada sigue ofrecida (CAT-07, CAT-13, CAT-18, CAT-21).</summary>
    public static bool EsOfrecible(Obra obra, DateOnly hoyEnLima)
    {
        ArgumentNullException.ThrowIfNull(obra);
        return !obra.EstaDadaDeBaja && obra.Ediciones.Any(e => e.SeOfrece(hoyEnLima));
    }

    public static IReadOnlyList<Obra> Ordenar(IEnumerable<Obra> obras, DateOnly hoyEnLima)
    {
        ArgumentNullException.ThrowIfNull(obras);
        return obras
            .Where(o => EsOfrecible(o, hoyEnLima))
            .OrderByDescending(o => o.CreadaEn)
            .ThenBy(o => o.Titulo, OrdenDeTextos)
            .ThenBy(o => o.Id)
            .Take(MaximoDeObras)
            .ToList();
    }

    /// <param name="impresasConStockConfirmado">Las ediciones impresas con una respuesta actual de disponibilidad con vendible mayor que cero.</param>
    public static RepartoDeLaPortada Repartir(IEnumerable<Obra> obras, DateOnly hoyEnLima, IReadOnlySet<Guid> impresasConStockConfirmado)
    {
        ArgumentNullException.ThrowIfNull(impresasConStockConfirmado);
        var serie = Ordenar(obras, hoyEnLima);
        return new RepartoDeLaPortada(
            serie.Count > 0 ? serie[0] : null,
            serie.Skip(1).Take(ObrasDelEstante).ToList(),
            serie.Skip(1 + ObrasDelEstante).Take(ObrasNuevas).ToList(),
            serie
                .Where(o => o.Ediciones.Any(e => e.SeOfrece(hoyEnLima) && (e.EsDigital || impresasConStockConfirmado.Contains(e.Id))))
                .Take(ObrasAlInstante)
                .ToList());
    }
}
