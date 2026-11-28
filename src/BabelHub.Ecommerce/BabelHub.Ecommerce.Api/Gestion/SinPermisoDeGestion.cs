using BabelHub.Ecommerce.Api.Controllers;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Estados;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace BabelHub.Ecommerce.Api.Gestion;

/// <summary>
/// «Sin permiso» de una pantalla de gestión, pintado <b>en la misma respuesta</b> (PNL-03: un solo acceso denegado por intento). Redirigir a <c>/sin-permiso</c> abriría otra solicitud que responde <c>403</c> y anotaría un segundo evento.
/// </summary>
public static class SinPermisoDeGestion
{
    private const string Titulo = "Sin permiso";

    public static async Task<ViewResult> Pantalla(HttpContext contexto, int estadoHttp)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        var pagina = contexto.RequestServices.GetRequiredService<ContextoDePagina>();
        var area = contexto.ActorDeLaSolicitud()?.Rol == RolWeb.AdministradorCentral ? AreaDeLaPagina.Admin : AreaDeLaPagina.Sucursal;
        var modelo = await pagina.Completar(
            new PantallaDeEstadoVista { Estado = EstadoVista.SinPermiso([new EnlaceDeSalida("Ir al inicio", "/"), new EnlaceDeSalida("Ver mi cuenta", "/cuenta")]) },
            Titulo,
            area,
            contexto.RequestAborted);
        contexto.Response.Headers.CacheControl = "no-store";
        return new ViewResult
        {
            ViewName = "~/Views/Estados/Pantalla.cshtml",
            StatusCode = estadoHttp,
            ViewData = new ViewDataDictionary<PantallaDeEstadoVista>(contexto.RequestServices.GetRequiredService<IModelMetadataProvider>(), new ModelStateDictionary()) { Model = modelo },
        };
    }
}
