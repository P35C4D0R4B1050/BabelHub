using BabelHub.Ecommerce.Api.Carrito;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Errores;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Plataforma;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Admin.Controllers;

/// <summary>La pantalla de cobros por conciliar: la página pedida y los motivos de cierre de la lista cerrada.</summary>
public sealed class CobrosPorConciliarVista : ModeloBaseDePagina
{
    public required PaginaDeCobrosPorConciliar Pagina { get; set; }

    public bool HayAnterior => Pagina.Pagina > 1;

    public bool HaySiguiente => (long)Pagina.Pagina * Pagina.Tamano < Pagina.Total;

    /// <summary>Los motivos de cierre: el valor del campo <c>motivo</c>, el texto que ve la administración y el motivo de la lista cerrada de Pagos. Nunca texto libre.</summary>
    public static readonly IReadOnlyList<(string Clave, string Texto, MotivoDeCierreDelCobro Motivo)> Motivos =
    [
        ("reembolsado", "Ya se reembolsó por lo que cobró la pasarela", MotivoDeCierreDelCobro.Reembolsado),
        ("reembolso-imposible", "El reembolso ya no es posible (sin saldo o pasados 90 días)", MotivoDeCierreDelCobro.ReembolsoImposible),
        ("conciliado-con-el-panel", "Se resolvió en el panel de la pasarela", MotivoDeCierreDelCobro.ConciliadoConElPanel),
    ];

    public string RutaDePagina(int numero) =>
        numero <= 1 && Pagina.Tamano == CobrosPorConciliarController.TamanoPorOmision
            ? CobrosPorConciliarController.Ruta
            : $"{CobrosPorConciliarController.Ruta}?pagina={numero}" + (Pagina.Tamano == CobrosPorConciliarController.TamanoPorOmision ? string.Empty : $"&tamano={Pagina.Tamano}");
}

/// <summary>
/// Los cobros por conciliar de la plataforma para la administración central (T64; PAG-67, AC-PAG-59): <c>GET /administracion/cobros-por-conciliar</c> los lista con lo que cobró la pasarela y cuándo se detectó (<b>sin datos personales ni la orden de la pasarela</b>) y
/// <c>POST /administracion/cobros-por-conciliar/{intentoId}/reembolsar</c> reembolsa por la pasarela lo que ella cobró y lo cierra si lo confirma, y <c>POST /administracion/cobros-por-conciliar/{intentoId}/cerrar</c> cierra uno con un motivo de la lista cerrada (campo <c>motivo</c>). Presentación pura: <see cref="ICobrosPorConciliar"/> decide quién puede (solo la administración central; otro rol recibe un 403 y queda el
/// acceso denegado), audita el cierre en la misma transacción y rechaza cerrar dos veces lo mismo.
/// </summary>
[Area("Admin")]
public sealed class CobrosPorConciliarController(ICobrosPorConciliar cobros, ContextoDePagina pantalla, OpcionesDeErrores errores) : Controller
{
    public const string Ruta = "/administracion/cobros-por-conciliar";

    public const int TamanoPorOmision = 20;

    private const string Titulo = "Cobros por conciliar";

    [HttpGet(Ruta)]
    public async Task<IActionResult> Index([FromQuery] string? pagina, [FromQuery] string? tamano, CancellationToken cancelacion = default)
    {
        Response.Headers.CacheControl = "no-store";
        // La paginación es estricta: un valor que no es un entero positivo es validación (no se ignora en silencio); los topes los valida Pagos.
        if (await EntradasHttpDelCarrito.RechazarConsulta(HttpContext, ["pagina", "tamano"]) is { } consulta)
        {
            return await Falla(consulta, cancelacion);
        }

        if (!TryEntero(pagina, 1, out var numeroDePagina))
        {
            return await Falla(EntradasHttpDelCarrito.Invalido("pagina"), cancelacion);
        }

        if (!TryEntero(tamano, TamanoPorOmision, out var tamanoDePagina))
        {
            return await Falla(EntradasHttpDelCarrito.Invalido("tamano"), cancelacion);
        }

        var resultado = await cobros.Listar(numeroDePagina, tamanoDePagina, cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, cancelacion);
        }

        var vista = await pantalla.Completar(new CobrosPorConciliarVista { Pagina = resultado.Valor }, Titulo, AreaDeLaPagina.Admin, cancelacion);
        return View("Index", vista);
    }

    [HttpPost(Ruta + "/{intentoId:guid}/cerrar")]
    public async Task<IActionResult> Cerrar(Guid intentoId, CancellationToken cancelacion = default)
    {
        Response.Headers.CacheControl = "no-store";
        var (campos, error) = await EntradasHttpDelCarrito.Leer(HttpContext, ["motivo"], cancelacion);
        if (campos is null)
        {
            return await Falla(error!, cancelacion);
        }

        if (!campos.TryGetValue("motivo", out var clave))
        {
            return await Falla(EntradasHttpDelCarrito.Falta("motivo"), cancelacion);
        }

        var motivo = CobrosPorConciliarVista.Motivos.Where(m => string.Equals(m.Clave, clave, StringComparison.Ordinal)).Select(m => (MotivoDeCierreDelCobro?)m.Motivo).FirstOrDefault();
        if (motivo is null)
        {
            return await Falla(EntradasHttpDelCarrito.Invalido("motivo"), cancelacion);
        }

        var resultado = await cobros.Cerrar(new EntradaDeCerrarCobroPorConciliar(intentoId, motivo.Value), cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, cancelacion);
        }

        if (Request.EsHtmx())
        {
            return new HxRedirectResult(Ruta);
        }

        Response.StatusCode = StatusCodes.Status303SeeOther;
        Response.Headers.Location = Ruta;
        return new EmptyResult();
    }

    /// <summary>Reembolsa por la pasarela lo que ella cobró y, si lo confirma, cierra el cobro como reembolsado (PAG-67): sin cuerpo, solo el token antifalsificación; un doble clic no reembolsa dos veces.</summary>
    [HttpPost(Ruta + "/{intentoId:guid}/reembolsar")]
    public async Task<IActionResult> Reembolsar(Guid intentoId, CancellationToken cancelacion = default)
    {
        Response.Headers.CacheControl = "no-store";
        var (campos, error) = await EntradasHttpDelCarrito.Leer(HttpContext, [], cancelacion);
        if (campos is null)
        {
            return await Falla(error!, cancelacion);
        }

        var resultado = await cobros.Reembolsar(intentoId, cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, cancelacion);
        }

        if (Request.EsHtmx())
        {
            return new HxRedirectResult(Ruta);
        }

        Response.StatusCode = StatusCodes.Status303SeeOther;
        Response.Headers.Location = Ruta;
        return new EmptyResult();
    }

    private static bool TryEntero(string? texto, int porOmision, out int valor)
    {
        valor = porOmision;
        return texto is null || (texto.Length is > 0 and <= 9 && texto.All(char.IsAsciiDigit) && int.TryParse(texto, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out valor));
    }

    private async Task<IActionResult> Falla(ErrorDeAplicacion error, CancellationToken cancelacion)
    {
        if (PantallasDelCarrito.PrefiereHtml(Request))
        {
            return await PantallasDelCarrito.Escribir(this, pantalla, errores, error, Ruta, cancelacion, area: AreaDeLaPagina.Admin);
        }

        await ProblemasDelCarrito.Escribir(HttpContext, errores, error);
        return new EmptyResult();
    }
}
