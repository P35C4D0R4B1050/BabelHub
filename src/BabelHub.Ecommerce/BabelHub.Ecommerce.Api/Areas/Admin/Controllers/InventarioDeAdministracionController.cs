using BabelHub.Ecommerce.Api.Gestion;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Admin.Controllers;

/// <summary><c>GET /administracion/sucursales/{codigo}/inventario</c>: el inventario de cualquier sucursal para la administración central (D07).</summary>
[Area("Admin")]
public sealed class InventarioDeAdministracionController(IInventarioEnPantalla inventario, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeInventario(inventario, pagina, errores)
{
    [HttpGet("/administracion/sucursales/" + RestriccionDeCodigo + "/inventario")]
    public Task<IActionResult> Index(string codigo, CancellationToken cancelacion) => Inventario(codigo, $"/administracion/sucursales/{Uri.EscapeDataString(codigo)}", cancelacion);
}
