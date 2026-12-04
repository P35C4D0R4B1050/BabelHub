using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Carrito;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Tienda.Controllers;

/// <summary>
/// Los fragmentos de la cascada de la dirección de entrega (CAR-51, CAR-53, CAR-57): al elegir la región llegan las provincias, al elegir la provincia los distritos y al elegir el distrito su código postal. Cada petición es un <c>POST</c>
/// con la selección <b>en el cuerpo</b> (nunca en la dirección web, que quedaría en los registros de acceso) y el token antifalsificación del formulario; la respuesta nunca se guarda en caché (<c>no-store</c>) y solo trae datos del catálogo
/// público: ninguno de sucursal, stock ni cuenta. Un valor que no existe da listas vacías sin repetirlo. Es parte del checkout: exige sesión y entra en los límites de uso de la solicitud autenticada (SEG-05).
/// </summary>
[Area("Tienda")]
[RequestSizeLimit(4096)]
[RequiereSesion]
public sealed class GeografiaDelCheckoutController(IGeografiaDeEntrega geografia) : Controller
{
    [HttpPost("/checkout/geografia/provincias")]
    [ValidateAntiForgeryToken]
    public IActionResult Provincias([FromForm] string? region) => Fragmento("_Provincias", CascadaDeEntregaVista.De(geografia, region, null, null, null));

    [HttpPost("/checkout/geografia/distritos")]
    [ValidateAntiForgeryToken]
    public IActionResult Distritos([FromForm] string? region, [FromForm] string? provincia) => Fragmento("_Distritos", CascadaDeEntregaVista.De(geografia, region, provincia, null, null));

    [HttpPost("/checkout/geografia/codigos-postales")]
    [ValidateAntiForgeryToken]
    public IActionResult CodigosPostales([FromForm] string? region, [FromForm] string? provincia, [FromForm] string? distrito) =>
        Fragmento("_CodigoPostal", CascadaDeEntregaVista.De(geografia, region, provincia, distrito, null));

    private PartialViewResult Fragmento(string vista, CascadaDeEntregaVista modelo)
    {
        Response.Headers.CacheControl = "no-store";
        return PartialView($"~/Areas/Tienda/Views/Checkout/{vista}.cshtml", modelo);
    }
}
