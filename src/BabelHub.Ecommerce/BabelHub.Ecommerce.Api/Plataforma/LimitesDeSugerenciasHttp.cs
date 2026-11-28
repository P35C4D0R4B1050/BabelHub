using BabelHub.Ecommerce.Api.Controllers;

namespace BabelHub.Ecommerce.Api.Plataforma;

/// <summary>
/// La excepción a los límites generales (<c>web-busqueda-en-listas</c> BUS-22, plan §6): las sugerencias, por la ruta exacta y solo en lectura, cuentan únicamente para su límite propio, que reserva la Aplicación, con sesión o sin ella. El tope
/// previo por origen y el de Nginx siguen rigiendo.
/// </summary>
public static class LimitesDeSugerenciasHttp
{
    public static IApplicationBuilder UsarLimitesGeneralesDelEcommerce(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.UseWhen(contexto => !EsUnaSugerencia(contexto), resto => resto.UsarLimitesGenerales());
    }

    private static bool EsUnaSugerencia(HttpContext contexto) =>
        HttpMethods.IsGet(contexto.Request.Method) && contexto.Request.Path.Equals(new PathString(SugerenciasController.Ruta), StringComparison.OrdinalIgnoreCase);
}
