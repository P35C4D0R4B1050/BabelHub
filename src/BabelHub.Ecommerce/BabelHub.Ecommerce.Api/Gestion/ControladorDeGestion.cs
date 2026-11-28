using System.Globalization;
using BabelHub.Ecommerce.Api.Controllers;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Errores;
using BabelHub.Ecommerce.Application.Plataforma;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Gestion;

/// <summary>
/// Lo común de las pantallas de gestión (<c>web-paneles-de-gestion</c>): <b>Presentación pura</b>. Toda respuesta es <c>no-store</c>, se rechaza una consulta con parámetros que no se declaran y un fallo se pinta como pantalla de estado.
/// Un acceso denegado <b>lo registra la Aplicación o el Inventario</b>, nunca esta capa (PNL-03): por eso se redirige a «sin permiso» en lugar de responder <c>403</c>, que el registro de denegaciones HTTP volvería a anotar.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class ControladorDeGestion(ContextoDePagina pagina, OpcionesDeErrores errores) : Controller
{
    protected const string RestriccionDeCodigo = "{codigo:minlength(1):maxlength(32)}";

    /// <summary>El área con la que se pinta la página: la de administración o la de la sucursal (también logística).</summary>
    protected AreaDeLaPagina AreaDeLaPantalla =>
        string.Equals(RouteData.Values["area"] as string, "Admin", StringComparison.Ordinal) ? AreaDeLaPagina.Admin : AreaDeLaPagina.Sucursal;

    /// <summary>La consulta solo trae los parámetros admitidos y ninguno repetido.</summary>
    protected bool LaConsultaSoloTrae(params string[] admitidos) =>
        Request.Query.All(p => admitidos.Contains(p.Key, StringComparer.Ordinal) && p.Value.Count == 1);

    /// <summary>El número de página pedido (1 si no se pidió) o <see langword="null"/> si no es un número válido.</summary>
    protected static int? NumeroDePagina(string? texto) =>
        string.IsNullOrEmpty(texto) ? 1 : int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is >= 1 and <= 100_000 ? n : null;

    protected async Task<IActionResult> Pantalla<T>(string vista, T modelo, string titulo, CancellationToken cancelacion, int estado = StatusCodes.Status200OK)
        where T : ModeloBaseDePagina
    {
        var completo = await pagina.Completar(modelo, titulo, AreaDeLaPantalla, cancelacion);
        Response.Headers.CacheControl = "no-store";
        Response.StatusCode = estado;
        return View(vista, completo);
    }

    protected Task<IActionResult> DatoInvalido(string campo, string rutaDeReintento, CancellationToken cancelacion) =>
        Falla(new ErrorDeAplicacion(CategoriaDeError.Validacion, "validacion-fallida", [new ErrorDeCampo(campo, "formato-invalido")]), rutaDeReintento, cancelacion);

    /// <summary>Cuando no se debe mostrar ningún dato: sin sesión, sin permiso, un recurso que no existe, una consulta inválida o la pantalla entera sin responder.</summary>
    protected async Task<IActionResult> Falla(ErrorDeAplicacion error, string rutaDeReintento, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        switch (error.Categoria)
        {
            case CategoriaDeError.NoAutenticado:
                return HttpContext.RedirigirAlIngreso();
            case CategoriaDeError.Prohibido:
                return VerOtra(RespuestasDeSesion.RutaSinPermiso);
            default:
                break;
        }

        var problema = ProblemasHttp.Crear(HttpContext, errores, error);
        var respuesta = TraductorDeErrores.Traducir(problema, rutaDeReintento: rutaDeReintento, parteAfectada: "No podemos mostrar esta pantalla ahora. No se cambió nada.");
        return await Pantalla("~/Views/Estados/Pantalla.cshtml", new PantallaDeEstadoVista { Estado = respuesta.Vista }, respuesta.Vista.Titulo, cancelacion, respuesta.EstadoHttp);
    }

    /// <summary><c>303 See Other</c>: tras un <c>POST</c> el navegador pide la pantalla con <c>GET</c>.</summary>
    protected IActionResult VerOtra(string ruta)
    {
        if (!Url.IsLocalUrl(ruta))
        {
            throw new InvalidOperationException("Solo se redirige a rutas de la aplicación.");
        }

        Response.Headers.CacheControl = "no-store";
        Response.Headers.Location = ruta;
        return StatusCode(StatusCodes.Status303SeeOther);
    }
}
