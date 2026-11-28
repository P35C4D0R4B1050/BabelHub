namespace BabelHub.Ecommerce.Application.Catalogo;

/// <summary>Cómo salió el muestrario: con libros, sin ninguna obra ofrecible (MUE-16) o con el catálogo sin responder a tiempo (MUE-09).</summary>
public enum EstadoDelMuestrario
{
    Disponible,
    Vacio,
    NoDisponible,
}

/// <summary>Una categoría con al menos una obra ofrecible y cuántas tiene (MUE-05).</summary>
public sealed record ColeccionDeLaPortada(string Categoria, int ObrasOfrecibles);

/// <summary>
/// El muestrario automático de la portada. Cada obra lleva <b>solo las ediciones que hoy se ofrecen a la venta</b>, con su disponibilidad (CAT-10, CAT-12); una sección sin libros queda vacía.
/// </summary>
public sealed record MuestrarioDeLaPortada(
    EstadoDelMuestrario Estado,
    ResumenDeObra? Destacado,
    IReadOnlyList<ResumenDeObra> Estante,
    IReadOnlyList<ResumenDeObra> NuevosYDestacados,
    IReadOnlyList<ResumenDeObra> DisponiblesAlInstante,
    IReadOnlyList<ColeccionDeLaPortada> Colecciones)
{
    /// <summary>Un muestrario sin libros, para los estados vacío y no disponible.</summary>
    public static MuestrarioDeLaPortada SinLibros(EstadoDelMuestrario estado) => new(estado, null, [], [], [], []);
}

/// <summary>
/// Contrato público del Catálogo para la portada (regla 13, <c>web-muestrario-de-portada</c>). No exige sesión ni usa datos de quien mira: la selección es la misma para todos (MUE-12). Nunca falla:
/// un catálogo que no responde a tiempo es <see cref="EstadoDelMuestrario.NoDisponible"/> y un Inventario que no responde deja las impresas como dice CAT-12.
/// </summary>
public interface IMuestrarioDeLaPortada
{
    Task<MuestrarioDeLaPortada> Obtener(CancellationToken cancelacion = default);
}
