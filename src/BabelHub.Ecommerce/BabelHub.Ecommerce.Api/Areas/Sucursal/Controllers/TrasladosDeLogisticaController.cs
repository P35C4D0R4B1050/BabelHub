using BabelHub.Ecommerce.Api.Gestion;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Sucursal.Controllers;

/// <summary>Los traslados de la red para logística y el registro de su guía (PNL-19). Quién puede qué lo decide la Aplicación.</summary>
[Area("Sucursal")]
[RequestSizeLimit(4096)]
public sealed class TrasladosDeLogisticaController(ITrasladosEnPantalla traslados, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeTraslados(traslados, pagina, errores)
{
    private const string Lista = "/logistica/traslados";

    private const string PlantillaDeLaGuia = Lista + "/{id}/guia";

    [HttpGet(Lista)]
    public Task<IActionResult> Index(CancellationToken cancelacion) => ListaDeLaRed(Lista, PlantillaDeLaGuia, ofreceSolicitud: false, cancelacion);

    [HttpPost(PlantillaDeLaGuia)]
    public Task<IActionResult> Guia(string id, [FromForm] FormularioDeGuia? formulario, CancellationToken cancelacion) => Actuar(null, id, "guia", Lista, cancelacion);

    protected override Task<ErrorDeAplicacion?> AlcanceDeLaPantalla(CancellationToken cancelacion) => Alcance(PantallaDeGestion.TrasladosDeLaRed, cancelacion);
}
