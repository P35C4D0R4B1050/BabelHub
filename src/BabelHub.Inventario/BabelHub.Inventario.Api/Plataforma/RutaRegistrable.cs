namespace BabelHub.Inventario.Api.Plataforma;

/// <summary>
/// La ruta de una solicitud tal como puede escribirse en un registro o en un evento. El código de verificación de un comprobante viaja en la ruta y no se anota en ningún lado (<c>ecommerce-comprobantes</c> CPB-17):
/// todo lo que cuelga de <c>/comprobante</c> sale como su plantilla. Todo registro que escriba la ruta pasa por aquí.
/// </summary>
public static class RutaRegistrable
{
    private const string Verificacion = "comprobante";

    public static string? De(PathString ruta)
    {
        var sinBarras = ruta.Value.AsSpan().TrimStart('/');
        return sinBarras.StartsWith(Verificacion, StringComparison.OrdinalIgnoreCase) && (sinBarras.Length == Verificacion.Length || sinBarras[Verificacion.Length] == '/')
            ? "/comprobante/{codigo}"
            : ruta.Value;
    }
}
