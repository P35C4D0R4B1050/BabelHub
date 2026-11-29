using BabelHub.Ecommerce.Api.Carrito;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Api.Web.Errores;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Admin.Controllers;

/// <summary>La pantalla de reembolsos pendientes: la página pedida y el tamaño con que se lista.</summary>
public sealed class ReembolsosVista : ModeloBaseDePagina
{
    public required PaginaDeReembolsosEnPantalla Pagina { get; set; }

    /// <summary>El buscador común (BUS-01): por número de pedido, con el filtro por estado.</summary>
    public required BuscadorVista Buscador { get; set; }

    public bool HayAnterior => Pagina.Pagina > 1;

    public bool HaySiguiente => (long)Pagina.Pagina * Pagina.Tamano < Pagina.Total;

    /// <summary>El filtro por estado: la clave de la dirección, su texto y el estado; la lista solo tiene pendientes y pedidos a la pasarela.</summary>
    public static readonly IReadOnlyList<(string Clave, string Texto, EstadoDelReembolso Estado)> EstadosDelFiltro =
    [
        ("pendiente", Estado(EstadoDelReembolso.Pendiente), EstadoDelReembolso.Pendiente),
        ("solicitado", Estado(EstadoDelReembolso.Solicitado), EstadoDelReembolso.Solicitado),
    ];

    public static string Estado(EstadoDelReembolso estado) => estado == EstadoDelReembolso.Solicitado ? "Pedido a la pasarela" : "Pendiente";

    public static string Origen(OrigenDelReembolso origen) => origen switch
    {
        OrigenDelReembolso.Compensacion => "Compensación de un cobro",
        OrigenDelReembolso.Anulacion => "Anulación del pedido",
        OrigenDelReembolso.CancelacionDelCliente => "Cancelación del cliente",
        _ => "Devolución",
    };

    public static string Motivo(MotivoPendienteDelReembolso? motivo) => motivo switch
    {
        MotivoPendienteDelReembolso.SinRespuesta => "La pasarela no respondió",
        MotivoPendienteDelReembolso.RechazadoPorPasarela => "La pasarela lo rechazó",
        MotivoPendienteDelReembolso.NoSoportado => "La pasarela no reembolsa con ese medio",
        _ => "Aún no se pide",
    };
}

/// <summary>
/// Los reembolsos pendientes de la plataforma para la administración central (T29, T34; PAG-10, AC-PAG-08): <c>GET /administracion/reembolsos</c> los lista con su origen, monto y motivo (<b>sin datos de pago ni de la persona</b>) y
/// <c>POST /administracion/reembolsos/reintentar</c> reintenta uno. La lista muestra el número del pedido y busca por él (<c>web-busqueda-en-listas</c> spec §5). Presentación pura: <see cref="IReembolsosEnPantalla"/> y <see cref="IReembolsos"/> deciden quién puede (solo la administración central; otro rol recibe un 403 y queda el acceso denegado) y respetan la espera tras un «sin respuesta».
/// </summary>
[Area("Admin")]
public sealed class ReembolsosController(IReembolsos reembolsos, IReembolsosEnPantalla lista, ContextoDePagina pantalla, OpcionesDeErrores errores) : Controller
{
    public const string Ruta = "/administracion/reembolsos";

    private const int TamanoPorOmision = 20;

    private const string Titulo = "Reembolsos pendientes";

    private static BuscadorVista Buscador(string? texto, string? estado, string? tamano) => new(
        Ruta,
        "Buscar en los reembolsos",
        new CampoDeBusquedaEnPantalla("Buscar por número de pedido", texto, BuscadorVista.SugerenciasDe(ClavesDeListas.Reembolsos)),
        [new FiltroDeLista("estado", "Estado", estado, [.. ReembolsosVista.EstadosDelFiltro.Select(e => new OpcionDeFiltro(e.Clave, e.Texto))])])
    {
        Conservar = tamano is null ? [] : [new KeyValuePair<string, string?>("tamano", tamano)],
    };

    [HttpGet(Ruta)]
    public async Task<IActionResult> Index([FromQuery] string? pagina, [FromQuery] string? tamano, [FromQuery] string? q, [FromQuery] string? estado, CancellationToken cancelacion = default)
    {
        Response.Headers.CacheControl = "no-store";
        // La paginación es estricta: un valor que no es un entero positivo es validación (no se ignora en silencio); los topes los valida Pagos.
        if (await EntradasHttpDelCarrito.RechazarConsulta(HttpContext, ["pagina", "tamano", "q", "estado"]) is { } consulta)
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

        var estadoPedido = ReembolsosVista.EstadosDelFiltro.Where(e => e.Clave == estado).Select(e => (EstadoDelReembolso?)e.Estado).FirstOrDefault();
        if (!string.IsNullOrEmpty(estado) && estadoPedido is null)
        {
            // El área de la administración ya comprobó el rol: solo queda explicar el filtro, sin buscar (BUS-15).
            return await BusquedaRechazada(EntradasHttpDelCarrito.Invalido("estado"), tamano, cancelacion);
        }

        var texto = q?.Trim() is { Length: > 0 } escrito ? escrito : null;
        var resultado = await lista.Consultar(new ConsultaDeReembolsos(texto, estadoPedido, numeroDePagina, tamanoDePagina), cancelacion);
        if (!resultado.EsExito)
        {
            return await BusquedaRechazada(resultado.Error!, tamano, cancelacion);
        }

        var vista = await pantalla.Completar(new ReembolsosVista { Pagina = resultado.Valor, Buscador = Buscador(texto, estado, tamano) }, Titulo, AreaDeLaPagina.Admin, cancelacion);
        return View("Index", vista);
    }

    /// <summary>Un texto demasiado largo o un filtro desconocido se explican en pantalla sin repetirlos (BUS-15); cualquier otro fallo sigue su camino.</summary>
    private async Task<IActionResult> BusquedaRechazada(ErrorDeAplicacion error, string? tamano, CancellationToken cancelacion) =>
        PantallasDelCarrito.PrefiereHtml(Request) && RechazoDeBusquedaEnPantalla.Mensaje(error, "texto", "estado") is { } mensaje
            ? await this.PintarBusquedaRechazada(pantalla, Buscador(null, null, tamano), mensaje, Titulo, cancelacion, AreaDeLaPagina.Admin)
            : await Falla(error, cancelacion);

    [HttpPost(Ruta + "/reintentar")]
    public async Task<IActionResult> Reintentar(CancellationToken cancelacion)
    {
        var (campos, error) = await EntradasHttpDelCarrito.Leer(HttpContext, ["reembolsoId"], cancelacion);
        if (campos is null)
        {
            return await Falla(error!, cancelacion);
        }

        if (!EntradasHttpDelCarrito.TryGuid(campos, "reembolsoId", out var id))
        {
            return await Falla(campos.ContainsKey("reembolsoId") ? EntradasHttpDelCarrito.Invalido("reembolsoId") : EntradasHttpDelCarrito.Falta("reembolsoId"), cancelacion);
        }

        var resultado = await reembolsos.Reintentar(id, cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, cancelacion);
        }

        Response.Headers.CacheControl = "no-store";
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
