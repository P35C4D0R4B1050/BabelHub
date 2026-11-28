using BabelHub.Ecommerce.Api.Gestion;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Admin.Controllers;

/// <summary>El historial y el formulario de ajustes de cualquier sucursal para la administración central, bajo <c>/administracion/sucursales/{codigo}/ajustes</c> (D07).</summary>
[Area("Admin")]
[RequestSizeLimit(8192)]
public sealed class AjustesDeAdministracionController(IAjustesEnPantalla ajustes, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeAjustes(ajustes, pagina, errores)
{
    // Sin restricciones en la ruta: es la plantilla literal con la que se conserva lo escrito (plan §6).
    private const string Plantilla = "/administracion/sucursales/{codigo}/ajustes/nuevo";

    [HttpGet("/administracion/sucursales/" + RestriccionDeCodigo + "/ajustes")]
    public Task<IActionResult> Index(string codigo, CancellationToken cancelacion) => Historial(codigo, Raiz(codigo), cancelacion);

    [HttpGet(Plantilla)]
    public Task<IActionResult> Nuevo(string codigo, CancellationToken cancelacion) => Formulario(codigo, Raiz(codigo), Plantilla, cancelacion);

    [HttpPost(Plantilla)]
    public Task<IActionResult> Enviar(string codigo, [FromForm] FormularioDeAjuste? formulario, CancellationToken cancelacion) => Registrar(codigo, Raiz(codigo), cancelacion);

    private static string Raiz(string codigo) => $"/administracion/sucursales/{Uri.EscapeDataString(codigo)}";
}
