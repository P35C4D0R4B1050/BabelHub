using System.Globalization;
using BabelHub.Ecommerce.Api.Carrito;
using BabelHub.Ecommerce.Api.Controllers;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Api.Web.Errores;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Gestion;

/// <summary>
/// Lo común de las pantallas de gestión (<c>web-paneles-de-gestion</c>): <b>Presentación pura</b>. Toda respuesta es <c>no-store</c>, se rechaza una consulta con parámetros que no se declaran y un fallo se pinta como pantalla de estado.
/// Un acceso denegado <b>lo registra la Aplicación o el Inventario</b>, nunca esta capa (PNL-03): por eso «sin permiso» se pinta aquí mismo y sin <c>403</c> (<see cref="SinPermisoDeGestion"/>).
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

    /// <summary>
    /// Los campos de un formulario con esquema estricto: sin consulta, solo los campos admitidos (además del token antifalsificación) y ninguno repetido. <see langword="null"/> si no cumple. Los nombres se comparan sin distinguir mayúsculas.
    /// </summary>
    protected async Task<IReadOnlyDictionary<string, string>?> LeerFormulario(CancellationToken cancelacion, params string[] admitidos)
    {
        if (Request.Query.Count > 0 || !Request.HasFormContentType)
        {
            return null;
        }

        var formulario = await Request.ReadFormAsync(cancelacion);
        if (formulario.Files.Count > 0)
        {
            return null;
        }

        var campos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (nombre, valores) in formulario)
        {
            if (string.Equals(nombre, ProteccionContraFalsificacion.NombreDelCampo, StringComparison.Ordinal))
            {
                continue;
            }

            if (!admitidos.Contains(nombre, StringComparer.OrdinalIgnoreCase) || valores.Count != 1)
            {
                return null;
            }

            campos[nombre] = valores[0] ?? string.Empty;
        }

        return campos;
    }

    /// <summary>
    /// Lo que la persona tenía escrito cuando venció su sesión (WEB-25), una sola vez y solo si se refiere al <paramref name="recurso"/> que se muestra (plan §6); si no, se descarta. Recuperarlo es un favor: si falla, el formulario sale vacío.
    /// </summary>
    protected async Task<IReadOnlyDictionary<string, string>> RecuperarBorrador(string plantilla, string? recurso, CancellationToken cancelacion)
    {
        var vacio = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (HttpContext.RequestServices.GetService<IBorradoresDePantalla>() is not { } borradores || HttpContext.ActorDeLaSolicitud() is not { } actor)
        {
            return vacio;
        }

        try
        {
            if (await borradores.Recuperar(actor.UsuarioId, plantilla, cancelacion) is not { Count: > 0 } guardado)
            {
                return vacio;
            }

            var campos = new Dictionary<string, string>(guardado, StringComparer.OrdinalIgnoreCase);
            return recurso is null || (campos.TryGetValue("recurso", out var suyo) && string.Equals(suyo, recurso, StringComparison.Ordinal)) ? campos : vacio;
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            return vacio;
        }
    }

    /// <summary>El código HTTP con el que se repinta una escritura rechazada; nunca <c>403</c>.</summary>
    protected int EstadoDeRechazo(RechazoEnPantalla? rechazo)
    {
        if (rechazo is null)
        {
            return StatusCodes.Status200OK;
        }

        switch (rechazo.Causa)
        {
            case MotivoDeRechazoEnPantalla.DatoInvalido:
                return StatusCodes.Status400BadRequest;
            case MotivoDeRechazoEnPantalla.LimiteExcedido:
                if (rechazo.EsperaEnSegundos is { } espera)
                {
                    Response.Headers.RetryAfter = espera.ToString(CultureInfo.InvariantCulture);
                }

                return StatusCodes.Status429TooManyRequests;
            case MotivoDeRechazoEnPantalla.ServicioNoDisponible:
                return StatusCodes.Status503ServiceUnavailable;
            default:
                return StatusCodes.Status409Conflict;
        }
    }

    protected Task<IActionResult> DatoInvalido(string campo, string rutaDeReintento, CancellationToken cancelacion) =>
        SolicitudMalHecha(new ErrorDeAplicacion(CategoriaDeError.Validacion, "validacion-fallida", [new ErrorDeCampo(campo, "formato-invalido")]), rutaDeReintento, cancelacion);

    /// <summary>Una búsqueda que no se hace (BUS-15): se explica con el buscador sin ese valor y sin resultados. El alcance se comprueba primero, como con todo dato mal escrito.</summary>
    protected async Task<IActionResult> BusquedaRechazada(BuscadorVista buscador, string mensaje, string titulo, CancellationToken cancelacion)
    {
        if (await AlcanceDeLaPantalla(cancelacion) is { } negado)
        {
            return await Falla(negado, buscador.Ruta, cancelacion);
        }

        var vista = new BusquedaRechazadaVista { Encabezado = titulo, Buscador = buscador with { Error = mensaje } };
        return await Pantalla("~/Views/Shared/Busqueda/Rechazada.cshtml", vista, titulo, cancelacion, StatusCodes.Status400BadRequest);
    }

    /// <summary>
    /// Antes de decir que algo está mal escrito o no existe se comprueba el alcance (PNL-03): pedir lo ajeno con un dato de más sigue siendo un acceso denegado, y forzar una cuenta también lo es (<c>web-busqueda-en-listas</c> BUS-24). La sucursal
    /// ajena la comprueba el alcance de cada pantalla, así que aquí no se anota dos veces.
    /// </summary>
    protected async Task<IActionResult> SolicitudMalHecha(ErrorDeAplicacion error, string rutaDeReintento, CancellationToken cancelacion)
    {
        if (await AlcanceDeLaPantalla(cancelacion) is { } negado)
        {
            return await Falla(negado, rutaDeReintento, cancelacion);
        }

        await EntradasHttpDelCarrito.RegistrarAlcanceForzado(HttpContext, ["sucursal", "sucursalId"]);
        return await Falla(error, rutaDeReintento, cancelacion);
    }

    /// <summary>El alcance de esta pantalla; nulo donde el filtro de área ya lo decide por completo (la administración).</summary>
    protected virtual Task<ErrorDeAplicacion?> AlcanceDeLaPantalla(CancellationToken cancelacion) => Task.FromResult<ErrorDeAplicacion?>(null);

    /// <summary>El alcance de una pantalla de sucursal o de logística, con la sucursal de la ruta.</summary>
    protected Task<ErrorDeAplicacion?> Alcance(PantallaDeGestion pantallaPedida, CancellationToken cancelacion, string? destino = null) =>
        HttpContext.RequestServices.GetRequiredService<IAlcanceDeGestion>().Comprobar(pantallaPedida, RouteData.Values["codigo"] as string, destino, cancelacion);

    /// <summary>El alcance de una pantalla de sucursal con búsqueda: la de la ruta y, si la dirección nombra otra en <c>sucursal</c>, también esa, porque pedirla es forzar el alcance (<c>web-busqueda-en-listas</c> BUS-24).</summary>
    protected async Task<ErrorDeAplicacion?> AlcanceDeLaSucursal(PantallaDeGestion pantallaPedida, CancellationToken cancelacion, string? destino = null)
    {
        if (await Alcance(pantallaPedida, cancelacion, destino) is { } negado)
        {
            return negado;
        }

        var forzada = Request.Query["sucursal"].ToString();
        return forzada.Length == 0 || string.Equals(forzada, RouteData.Values["codigo"] as string, StringComparison.Ordinal)
            ? null
            : await HttpContext.RequestServices.GetRequiredService<IAlcanceDeGestion>().Comprobar(pantallaPedida, forzada, null, cancelacion);
    }

    /// <summary>Cuando no se debe mostrar ningún dato: sin sesión, sin permiso, un recurso que no existe, una consulta inválida o la pantalla entera sin responder.</summary>
    protected async Task<IActionResult> Falla(ErrorDeAplicacion error, string rutaDeReintento, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        switch (error.Categoria)
        {
            case CategoriaDeError.NoAutenticado:
                return HttpContext.RedirigirAlIngreso();
            case CategoriaDeError.Prohibido:
                // 404 y no 403: el registro de denegaciones HTTP anotaría un 403, y quien rechazó (la Aplicación o el Inventario) ya lo hizo. Además así no revela si el recurso existe.
                return await SinPermisoDeGestion.Pantalla(HttpContext, StatusCodes.Status404NotFound);
            default:
                break;
        }

        var problema = ProblemasHttp.Crear(HttpContext, errores, error);
        var respuesta = TraductorDeErrores.Traducir(problema, rutaDeReintento: rutaDeReintento, parteAfectada: "No podemos mostrar esta pantalla ahora.");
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
