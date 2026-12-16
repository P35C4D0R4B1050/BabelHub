namespace BabelHub.Ecommerce.Application.Asistente.Interno;

/// <summary>
/// La lista cerrada de pantallas de la tienda que el asistente puede enlazar (ASI-12, plan §6): el modelo elige una <b>clave</b> y el servidor pone la ruta. La ficha de
/// una obra se arma aparte (<see cref="RutaDeLaFicha"/>). Las rutas de las secciones de la ayuda deben ser de esta lista; el arranque verifica cada ruta contra las
/// acciones mapeadas (T14).
/// </summary>
internal static class EnlacesDelAsistente
{
    public static IReadOnlyDictionary<string, EnlaceDelAsistente> Pantallas { get; } = new Dictionary<string, EnlaceDelAsistente>(StringComparer.Ordinal)
    {
        ["catalogo"] = new("Catálogo", "/catalogo"),
        ["carrito"] = new("Tu carrito", "/carrito"),
        ["cuenta"] = new("Tu cuenta", "/cuenta"),
        ["pedidos"] = new("Mis pedidos", "/cuenta/pedidos"),
        ["devoluciones"] = new("Mis devoluciones", "/cuenta/devoluciones"),
        ["biblioteca"] = new("Mi biblioteca", "/biblioteca"),
        ["reclamaciones"] = new("Libro de reclamaciones", "/reclamaciones"),
        ["contacto"] = new("Contacto", "/contacto"),
        ["terminos"] = new("Términos y condiciones", "/legal/terminos"),
        ["privacidad"] = new("Política de privacidad", "/legal/privacidad"),
        ["cambios-y-devoluciones"] = new("Cambios y devoluciones", "/legal/cambios-y-devoluciones"),
    };

    public static EnlaceDelAsistente MisPedidos => Pantallas["pedidos"];

    public static EnlaceDelAsistente Contacto => Pantallas["contacto"];

    /// <summary>Todas las rutas de la lista, para la verificación del arranque.</summary>
    public static IReadOnlyCollection<string> Rutas => Pantallas.Values.Select(e => e.Ruta).ToArray();

    public static string RutaDeLaFicha(Guid obraId) => $"/catalogo/obras/{obraId:D}";

    /// <summary>El enlace de la lista cuya ruta es <paramref name="ruta"/>, o <see langword="null"/> si no está (una sección de ayuda con otra ruta no enlaza nada).</summary>
    public static EnlaceDelAsistente? PorRuta(string ruta) => Pantallas.Values.FirstOrDefault(e => string.Equals(e.Ruta, ruta, StringComparison.Ordinal));
}
