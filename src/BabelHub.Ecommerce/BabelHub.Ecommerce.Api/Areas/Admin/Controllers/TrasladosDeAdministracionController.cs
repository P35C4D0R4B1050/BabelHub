using BabelHub.Ecommerce.Api.Gestion;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Admin.Controllers;

/// <summary>
/// Los traslados de la red para la administración central (PNL-15, PNL-17, PNL-19): todas las acciones, la guía y la solicitud con destino a elegir. Las rutas de envío no declaran restricciones: son las plantillas con las que se conserva lo
/// escrito (plan §6).
/// </summary>
[Area("Admin")]
[RequestSizeLimit(8192)]
public sealed class TrasladosDeAdministracionController(ITrasladosEnPantalla traslados, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeTraslados(traslados, pagina, errores)
{
    private const string Lista = "/administracion/traslados";

    private const string PlantillaDeLaSolicitud = Lista + "/nuevo";

    private const string PlantillaDeLaAccion = Lista + "/{id}/{accion}";

    [HttpGet(Lista)]
    public Task<IActionResult> Index(CancellationToken cancelacion) => ListaDeLaRed(Lista, PlantillaDeLaAccion, ofreceSolicitud: true, cancelacion);

    [HttpGet(PlantillaDeLaSolicitud)]
    public Task<IActionResult> Nuevo(CancellationToken cancelacion) => Preparar(null, Lista, PlantillaDeLaSolicitud, cancelacion);

    [HttpPost(PlantillaDeLaSolicitud)]
    public Task<IActionResult> Enviar([FromForm] FormularioDeSolicitudDeTraslado? formulario, CancellationToken cancelacion) => Solicitar(null, Lista, cancelacion);

    [HttpPost(PlantillaDeLaAccion)]
    public Task<IActionResult> Accion(string id, string accion, [FromForm] FormularioDeAccionDeTraslado? formulario, CancellationToken cancelacion) => Actuar(null, id, accion, Lista, cancelacion);
}
