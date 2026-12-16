using BabelHub.Ecommerce.Api.Asistente;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Asistente;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Tienda.Controllers;

/// <summary>La página del asistente: el mismo panel a página completa, con la verificación de persona (ASI-33, WEB-40).</summary>
public sealed class AsistenteVista : ModeloBaseDePagina
{
    public EstadoDelPanel Panel { get; set; }

    public string? Marca { get; set; }
}

/// <summary>El fragmento de una respuesta: el texto ya verificado, las fichas, los enlaces y el origen, y lo que el navegador guarda (la pregunta redactada y las obras).</summary>
public sealed class RespuestaDelAsistenteVista
{
    public required RespuestaDelAsistente Respuesta { get; init; }
}

/// <summary>
/// El asistente de compra en la tienda (T15; plan §1 y §4): <c>GET /asistente</c> dibuja el panel a página completa con la verificación de persona y <c>POST /asistente/consultas</c>
/// responde un fragmento HTML ya codificado. <b>Presentación pura</b>: el orden es el del plan (sesión de cliente → textos al día, que aplica la política de la web porque la acción
/// no lleva <c>[PermitidaConTextosPendientes]</c> → verificación de persona) y todo lo demás lo decide el módulo (<see cref="IAsistenteDeCompra"/>). Los errores son
/// <c>application/problem+json</c> sin el texto de la consulta; nada se guarda y la respuesta es <c>no-store</c>.
/// </summary>
[Area("Tienda")]
public sealed class AsistenteController(
    IAsistenteDeCompra asistente,
    IExigenciaDeVerificacionDePersona verificacion,
    PanelDelAsistenteWeb panel,
    OpcionesDeErrores errores,
    ContextoDePagina pagina) : Controller
{
    /// <summary>El tope del cuerpo de una consulta (plan §4): 16 KiB.</summary>
    public const int MaximoDelCuerpo = 16 * 1024;

    private const int MaximoDeValores = 2 + 10 + 6;

    [HttpGet("/asistente")]
    [VerificacionDePersona(AccionProtegida.Asistente)]
    public async Task<IActionResult> Pagina(CancellationToken cancelacion)
    {
        SinCache();
        var vista = await pagina.Completar(new AsistenteVista(), "Asistente de compra", AreaDeLaPagina.Tienda, cancelacion, conSucursales: false);
        vista.Panel = panel.Estado(HttpContext, vista);
        vista.Marca = vista.Panel == EstadoDelPanel.Cliente ? panel.Marca(HttpContext) : null;
        return View("Asistente", vista);
    }

    [HttpPost("/asistente/consultas")]
    [RequestSizeLimit(MaximoDelCuerpo)]
    [RequestFormLimits(ValueCountLimit = MaximoDeValores, KeyLengthLimit = 64, ValueLengthLimit = MaximoDelCuerpo, MultipartBodyLengthLimit = MaximoDelCuerpo)]
    public async Task<IActionResult> Consultar(CancellationToken cancelacion)
    {
        SinCache();

        // 1. Solo una sesión de cliente (ASI-19): un visitante o una cuenta del personal recibe la invitación a ingresar.
        if (HttpContext.ActorDeLaSolicitud() is not { Rol: RolWeb.Cliente })
        {
            await ProblemasDelAsistente.Escribir(HttpContext, errores, CategoriaDeError.Prohibido, ClavesDelAsistente.SoloClientes);
            return new EmptyResult();
        }

        if (Request.ContentLength > MaximoDelCuerpo)
        {
            await ProblemasDelAsistente.Escribir(HttpContext, errores, CategoriaDeError.Validacion, "cuerpo-demasiado-grande");
            return new EmptyResult();
        }

        IFormCollection formulario;
        try
        {
            formulario = Request.HasFormContentType ? await Request.ReadFormAsync(cancelacion) : FormCollection.Empty;
        }
        catch (Exception ex) when (ex is BadHttpRequestException or InvalidDataException or IOException)
        {
            var clave = ex is BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } || ex is InvalidDataException ? "cuerpo-demasiado-grande" : ClavesDelAsistente.ValidacionInvalida;
            await ProblemasDelAsistente.Escribir(HttpContext, errores, CategoriaDeError.Validacion, clave);
            return new EmptyResult();
        }

        // 2. Los textos al día los exige la política de la web antes de llegar aquí (WEB-41). 3. La verificación de persona (SEG-31), tras el rol y los textos.
        var token = formulario[VerificacionDePersonaWeb.CampoDelToken].FirstOrDefault() ?? Request.Headers["X-Verificacion-De-Persona"].FirstOrDefault();
        switch (await verificacion.Exigir(AccionProtegida.Asistente, token, cancelacion))
        {
            case ResultadoDeExigencia.Requerida:
                await ProblemasDelAsistente.Escribir(HttpContext, errores, CategoriaDeError.Prohibido, "verificacion-requerida");
                return new EmptyResult();
            case ResultadoDeExigencia.Fallida:
                await ProblemasDelAsistente.Escribir(HttpContext, errores, CategoriaDeError.Prohibido, "verificacion-fallida");
                return new EmptyResult();
            case ResultadoDeExigencia.NoDisponible:
                await ProblemasDelAsistente.Escribir(HttpContext, errores, CategoriaDeError.NoDisponible, RespuestaExterna<object>.ClaveServicioNoDisponible);
                return new EmptyResult();
        }

        // La marca la compara la Api, dueña de la sesión: el módulo solo sabe si las previas son de esta sesión (D13).
        var consulta = new ConsultaAlAsistente(
            formulario["consulta"].FirstOrDefault(),
            [.. formulario["previas"]],
            [.. formulario["obras"]],
            panel.Coincide(HttpContext, formulario["marca"].FirstOrDefault()));
        var resultado = await asistente.Consultar(consulta, cancelacion);
        if (!resultado.EsExito)
        {
            await ProblemasDelAsistente.Escribir(HttpContext, errores, resultado.Error!);
            return new EmptyResult();
        }

        return PartialView("_RespuestaDelAsistente", new RespuestaDelAsistenteVista { Respuesta = resultado.Valor });
    }

    /// <summary>Nada del asistente se guarda en una caché: ni la página, ni la respuesta, ni un error (que <c>ProblemasHttp</c> escribe tras limpiar la respuesta).</summary>
    private void SinCache() => Response.OnStarting(() =>
    {
        Response.Headers.CacheControl = "no-store";
        return Task.CompletedTask;
    });
}
