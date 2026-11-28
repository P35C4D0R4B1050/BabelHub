using BabelHub.Ecommerce.Api.Controllers;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Estados;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace BabelHub.Ecommerce.Api.Gestion;

/// <summary>
/// «Sin permiso» de una pantalla de gestión, pintado <b>en la misma respuesta</b> (PNL-03: un solo acceso denegado por intento). Redirigir a <c>/sin-permiso</c> abriría otra solicitud que responde <c>403</c> y anotaría un segundo evento.
/// </summary>
public static class SinPermisoDeGestion
{
    private const string Titulo = "Sin permiso";

    /// <summary>La acción es de una pantalla de gestión.</summary>
    public static bool EsDeGestion(ActionDescriptor? accion) =>
        accion is ControllerActionDescriptor { ControllerTypeInfo: var controlador } && typeof(ControladorDeGestion).IsAssignableFrom(controlador);

    /// <summary>La pinta desde un middleware, antes de que MVC ejecute la acción.</summary>
    public static async Task Escribir(HttpContext contexto, int estadoHttp)
    {
        var pantalla = await Pantalla(contexto, estadoHttp);
        var accion = contexto.GetEndpoint()!.Metadata.GetMetadata<ControllerActionDescriptor>()!;
        await pantalla.ExecuteResultAsync(new ActionContext(contexto, contexto.GetRouteData(), accion));
    }

    public static async Task<ViewResult> Pantalla(HttpContext contexto, int estadoHttp)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        var pagina = contexto.RequestServices.GetRequiredService<ContextoDePagina>();
        var area = contexto.ActorDeLaSolicitud()?.Rol == RolWeb.AdministradorCentral ? AreaDeLaPagina.Admin : AreaDeLaPagina.Sucursal;
        var modelo = await pagina.Completar(
            new PantallaDeEstadoVista
            {
                // Un 403 lleva su código de soporte, como cualquier acción denegada por la web.
                Estado = EstadoVista.SinPermiso([new EnlaceDeSalida("Ir al inicio", "/"), new EnlaceDeSalida("Ver mi cuenta", "/cuenta")]) with
                {
                    CodigoDeSoporte = estadoHttp == StatusCodes.Status403Forbidden ? "ECO-PROHIBIDO" : null,
                },
            },
            Titulo,
            area,
            contexto.RequestAborted);
        contexto.Response.Headers.CacheControl = "no-store";
        return new ViewResult
        {
            ViewName = "~/Views/Gestion/SinPermiso.cshtml",
            StatusCode = estadoHttp,
            ViewData = new ViewDataDictionary<PantallaDeEstadoVista>(contexto.RequestServices.GetRequiredService<IModelMetadataProvider>(), new ModelStateDictionary()) { Model = modelo },
        };
    }
}
