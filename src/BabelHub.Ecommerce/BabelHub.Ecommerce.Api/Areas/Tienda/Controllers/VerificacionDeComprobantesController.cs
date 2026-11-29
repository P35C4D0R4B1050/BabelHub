using BabelHub.Ecommerce.Api.Controllers;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Estados;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Tienda.Controllers;

/// <summary>Lo que pinta la verificación de un documento (<c>ecommerce-comprobantes</c> CPB-14, CPB-15): sin datos personales ni líneas.</summary>
public sealed class VerificacionVista : ModeloBaseDePagina
{
    public VerificacionDeDocumento Documento { get; set; } = null!;

    /// <summary>El documento completo, solo para su titular con sesión en la tienda.</summary>
    public string? RutaDelDocumento { get; set; }
}

/// <summary>
/// La verificación pública de un comprobante por el código de su QR: <c>GET /comprobante/{codigo}</c>, para cualquiera, también sin sesión o con textos o pasos pendientes (CPB-14). <b>Presentación pura</b>: un código que no existe, mal formado o ausente
/// responde lo mismo (CPB-16) y la consulta de la dirección se ignora. Las cabeceras que prohíben guardar, indexar o referir la dirección las pone <see cref="CabecerasDeSeguridadMiddleware"/> para todo lo que cuelga de <c>/comprobante</c> (CPB-17), y la
/// ruta nunca se guarda como destino de vuelta. Los límites generales de la web cuentan cada intento.
/// </summary>
[Area("Tienda")]
[PermitidaConPasoPendiente]
public sealed class VerificacionDeComprobantesController(ContextoDePagina pagina, IComprobantesDelPedido? comprobantes = null) : Controller
{
    private const string Titulo = "Verificación de comprobante";

    [HttpGet("/comprobante/{**codigo}")]
    [PermitidaConTextosPendientes(CapacidadWeb.VerificarComprobante)]
    [SinRetorno]
    public async Task<IActionResult> Ver(string? codigo, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var resultado = comprobantes is null ? null : await comprobantes.Verificar(codigo, cancelacion);
        if (resultado is { EsExito: true })
        {
            var documento = resultado.Valor;
            var vista = await pagina.Completar(new VerificacionVista(), Titulo, cancelacion: cancelacion);
            vista.Documento = documento;
            vista.RutaDelDocumento = documento.DelTitular is { } titular ? $"/cuenta/pedidos/{titular.PedidoId:D}/comprobantes/{titular.DocumentoId:D}" : null;
            return View("~/Views/Comprobantes/Verificacion.cshtml", vista);
        }

        var noExiste = resultado?.Error?.Categoria == CategoriaDeError.NoEncontrado;
        Response.StatusCode = noExiste ? StatusCodes.Status404NotFound : StatusCodes.Status503ServiceUnavailable;
        var estado = noExiste
            ? EstadoVista.Vacio("No encontramos ese comprobante", "Revisa que hayas leído bien el código QR del documento.", "Ir al inicio", "/")
            : EstadoVista.ServicioNoDisponible("No podemos verificar comprobantes ahora. Inténtalo en unos minutos.", "/");
        return View("~/Views/Estados/Pantalla.cshtml", await pagina.Completar(new PantallaDeEstadoVista { Estado = estado }, Titulo, cancelacion: cancelacion));
    }
}
