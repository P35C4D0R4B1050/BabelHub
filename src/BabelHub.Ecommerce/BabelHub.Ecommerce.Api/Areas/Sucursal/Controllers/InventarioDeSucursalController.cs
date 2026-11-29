using BabelHub.Ecommerce.Api.Gestion;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Sucursal.Controllers;

/// <summary><c>GET /sucursal/{codigo}/inventario</c>: el inventario de la sucursal del encargado. Quién puede verlo lo decide la Aplicación.</summary>
[Area("Sucursal")]
public sealed class InventarioDeSucursalController(IInventarioEnPantalla inventario, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeInventario(inventario, pagina, errores)
{
    [HttpGet("/sucursal/" + RestriccionDeCodigo + "/inventario")]
    public Task<IActionResult> Index(string codigo, CancellationToken cancelacion) => Inventario(codigo, $"/sucursal/{Uri.EscapeDataString(codigo)}", cancelacion);

    protected override Task<ErrorDeAplicacion?> AlcanceDeLaPantalla(CancellationToken cancelacion) => AlcanceDeLaSucursal(PantallaDeGestion.InventarioYAjustes, cancelacion);
}
