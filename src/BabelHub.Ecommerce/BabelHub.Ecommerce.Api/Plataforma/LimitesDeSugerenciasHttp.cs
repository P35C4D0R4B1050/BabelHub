using BabelHub.Ecommerce.Api.Controllers;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.Ecommerce.Api.Plataforma;

/// <summary>
/// El límite de las sugerencias (<c>web-busqueda-en-listas</c> BUS-22, plan §6), en el mismo punto del pipeline que los límites generales y no en la acción: una petición que se corta después (textos pendientes o paso pendiente del ingreso, también con
/// Identidad no disponible al consultar los textos) también cuenta; si Identidad no responde al cargar la sesión, la solicitud termina antes, como para los límites generales. La ruta exacta, solo en lectura, queda fuera de los límites generales y cuenta únicamente para el propio; la misma acción con la barra final cuenta para los dos. El tope previo por origen y el de
/// Nginx siguen rigiendo.
/// </summary>
public static class LimitesDeSugerenciasHttp
{
    public static IApplicationBuilder UsarLimitesGeneralesDelEcommerce(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseWhen(contexto => !EsLaRutaExacta(contexto), resto => resto.UsarLimitesGenerales());
        return app.UseWhen(LlegaALasSugerencias, rama => rama.UseMiddleware<CupoDeSugerenciasMiddleware>());
    }

    private static bool EsLaRutaExacta(HttpContext contexto) =>
        HttpMethods.IsGet(contexto.Request.Method) && contexto.Request.Path.Equals(new PathString(SugerenciasController.Ruta), StringComparison.OrdinalIgnoreCase);

    /// <summary>Lo que el enrutado entrega a la acción: la ruta exacta o la misma con la barra final.</summary>
    private static bool LlegaALasSugerencias(HttpContext contexto) =>
        HttpMethods.IsGet(contexto.Request.Method)
        && string.Equals(contexto.Request.Path.Value?.TrimEnd('/'), SugerenciasController.Ruta, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Reserva el cupo propio y, sin él, responde el rechazo sin seguir: sin caché y con la espera si es el límite.</summary>
public sealed class CupoDeSugerenciasMiddleware(RequestDelegate siguiente, OpcionesDeErrores errores)
{
    public async Task InvokeAsync(HttpContext contexto, ICupoDeSugerencias cupo)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(cupo);

        if (await cupo.Reservar(contexto.RequestAborted).ConfigureAwait(false) is { } rechazo)
        {
            await SugerenciasController.EscribirRechazo(contexto, errores, rechazo).ConfigureAwait(false);
            return;
        }

        await siguiente(contexto).ConfigureAwait(false);
    }
}
