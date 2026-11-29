using System.Security.Claims;
using BabelHub.Inventario.Api.Traslados;

namespace BabelHub.Inventario.Api.Plataforma;

/// <summary>
/// Las sugerencias de búsqueda tienen su propio cupo, que comprueba la Aplicación (<c>web-busqueda-en-listas</c> BUS-22, DD-195): con usuario <b>no cuentan para el límite general</b> (excepción a SEG-05). La excepción es por la ruta exacta y
/// solo para leer; el tope previo, que va antes de autenticar, no cambia (el anfitrión del Inventario hoy no configura uno), y sin usuario valen los límites de siempre.
/// </summary>
public static class LimitesDeSugerenciasHttp
{
    /// <summary>Los límites generales de siempre, salvo en las sugerencias de una persona autenticada. Va después de la autenticación.</summary>
    public static IApplicationBuilder UsarLimitesGeneralesDelInventario(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.UseWhen(contexto => !EsUnaSugerenciaDeUnaPersona(contexto), resto => resto.UsarLimitesGenerales());
    }

    private static bool EsUnaSugerenciaDeUnaPersona(HttpContext contexto) =>
        HttpMethods.IsGet(contexto.Request.Method)
        && contexto.Request.Path.Equals(new PathString(EndpointsDeTraslados.RutaDeSugerencias), StringComparison.OrdinalIgnoreCase)
        && contexto.User.Identity?.IsAuthenticated == true
        && contexto.User.FindFirstValue(ClaimTypes.NameIdentifier) is not null;
}
