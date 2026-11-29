using BabelHub.Ecommerce.Api.Gestion;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Sucursal.Controllers;

/// <summary>El historial y el formulario de ajustes de la sucursal del encargado, bajo <c>/sucursal/{codigo}/ajustes</c>. Quién puede verlos lo decide la Aplicación.</summary>
[Area("Sucursal")]
[RequestSizeLimit(8192)]
public sealed class AjustesDeSucursalController(IAjustesEnPantalla ajustes, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeAjustes(ajustes, pagina, errores)
{
    // Sin restricciones en la ruta: es la plantilla literal con la que se conserva lo escrito (plan §6).
    private const string Plantilla = "/sucursal/{codigo}/ajustes/nuevo";

    [HttpGet("/sucursal/" + RestriccionDeCodigo + "/ajustes")]
    public Task<IActionResult> Index(string codigo, CancellationToken cancelacion) => Historial(codigo, Raiz(codigo), cancelacion);

    [HttpGet(Plantilla)]
    public Task<IActionResult> Nuevo(string codigo, CancellationToken cancelacion) => Formulario(codigo, Raiz(codigo), Plantilla, cancelacion);

    [HttpPost(Plantilla)]
    public Task<IActionResult> Enviar(string codigo, [FromForm] FormularioDeAjuste? formulario, CancellationToken cancelacion) => Registrar(codigo, Raiz(codigo), cancelacion);

    private static string Raiz(string codigo) => $"/sucursal/{Uri.EscapeDataString(codigo)}";

    protected override Task<ErrorDeAplicacion?> AlcanceDeLaPantalla(CancellationToken cancelacion) => AlcanceDeLaSucursal(PantallaDeGestion.InventarioYAjustes, cancelacion);
}
