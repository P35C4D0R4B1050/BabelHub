using System.Globalization;
using BabelHub.Ecommerce.Api.Carrito;
using BabelHub.Ecommerce.Api.Envios;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Api.Web.Errores;
using BabelHub.Ecommerce.Api.Web.Estados;
using BabelHub.Ecommerce.Api.Web.Formato;
using BabelHub.Ecommerce.Application.Envios;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Shared.Errores;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Sucursal.Controllers;

/// <summary>Una acción que logística puede hacer sobre un envío: su texto, su ruta y su icono.</summary>
public sealed record AccionDeEnvioVista(string Texto, string Ruta, string Icono);

/// <summary>Un envío de la lista de logística, listo para pintar: <b>sin ningún dato de contacto</b> (ENV-08); el estado con texto e icono, nunca solo con color.</summary>
public sealed record FilaDeEnvioVista(
    Guid Id,
    string IdCorto,
    string PedidoCorto,
    string Fuente,
    string EstadoTexto,
    string EstadoIcono,
    string? Guia,
    string? Operador,
    int Lineas,
    string CreadoTexto,
    string? UltimaFechaTexto,
    AccionDeEnvioVista? Accion);

/// <summary>La lista de envíos de logística: su buscador, las páginas, el aviso de la última acción y el estado que reemplaza a la tabla si hace falta.</summary>
public sealed class ListaDeEnviosVista : ModeloBaseDePagina
{
    public required BuscadorVista Buscador { get; set; }

    public IReadOnlyList<FilaDeEnvioVista> Envios { get; set; } = [];

    public int Total { get; set; }

    public int Pagina { get; set; } = 1;

    public int TotalDePaginas { get; set; } = 1;

    public EstadoVista? Estado { get; set; }

    public string? Aviso { get; set; }

}

/// <summary>
/// Las pantallas y acciones de <b>logística</b> sobre los envíos (T16, T18; ENV-02, ENV-08, ENV-10, ENV-11, ENV-14; plan §4): <c>GET /logistica/envios</c> (sin efectos, con <c>q</c>, <c>estado</c>, <c>sucursal</c> y <c>pagina</c>), y los <c>POST</c>
/// <c>/logistica/envios/{id}/guia</c>, <c>/reparto</c> y <c>/entregado</c>. <b>Presentación pura</b>: no lleva identificadores del actor, rechaza una consulta o un cuerpo con campos que no declara (validación, sin repetir lo
/// recibido) y llama a <see cref="IEnviosDeLogistica"/>; quién puede qué lo decide la Aplicación con el actor verificado. Tras un <c>POST</c> exitoso responde <c>303</c> a la lista (o <c>HX-Redirect</c>); un fallo se pinta en
/// pantalla para un navegador y sale como <c>application/problem+json</c> para quien no pide HTML, con el código <c>ECO-ENV-…</c> del plan y sin datos de contacto. Cada respuesta es <c>no-store</c>.
/// </summary>
[Area("Sucursal")]
[RequestSizeLimit(4096)]
public sealed class LogisticaController(IEnviosDeLogistica envios, IPreferenciaDeSucursal sucursales, ContextoDePagina pagina, OpcionesDeErrores errores) : Controller
{
    private const string RutaDeLaLista = "/logistica/envios";

    private const int TamanoDePagina = 20;

    private static readonly string[] ClavesDeConsulta = ["q", "estado", "sucursal", "pagina", "hecho"];

    /// <summary>Los filtros de la lista, en el orden de <see cref="EstadoDelEnvio"/>: la clave de la ruta y su texto.</summary>
    public static readonly IReadOnlyList<(string Clave, string Texto)> Filtros =
    [
        ("pendiente-de-guia", "Sin guía"),
        ("guia-generada", "Con guía"),
        ("en-reparto", "En reparto"),
        ("entregado", "Entregados"),
        ("cancelado", "Cancelados"),
    ];

    private static readonly Dictionary<string, EstadoDelEnvio> EstadoPorFiltro = new(StringComparer.Ordinal)
    {
        ["pendiente-de-guia"] = EstadoDelEnvio.PendienteDeGuia,
        ["guia-generada"] = EstadoDelEnvio.GuiaGenerada,
        ["en-reparto"] = EstadoDelEnvio.EnReparto,
        ["entregado"] = EstadoDelEnvio.Entregado,
        ["cancelado"] = EstadoDelEnvio.Cancelado,
    };

    private static readonly Dictionary<string, string> AvisoPorAccion = new(StringComparer.Ordinal)
    {
        ["guia"] = "Guía generada.",
        ["reparto"] = "Envío pasado a reparto.",
        ["entregado"] = "Envío marcado como entregado.",
    };

    [HttpGet(RutaDeLaLista)]
    public async Task<IActionResult> Lista(CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        if (await RechazarConsulta(Request, ClavesDeConsulta) is { } invalida)
        {
            return await Falla(invalida, cancelacion);
        }

        EstadoDelEnvio? estado = null;
        string? filtro = null;
        var estadoDesconocido = false;
        if (Request.Query["estado"].ToString() is { Length: > 0 } pedido)
        {
            if (EstadoPorFiltro.TryGetValue(pedido, out var elegido))
            {
                estado = elegido;
                filtro = pedido;
            }
            else
            {
                estadoDesconocido = true;
            }
        }

        var numeroDePagina = 1;
        if (Request.Query["pagina"].ToString() is { Length: > 0 } p && (!int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out numeroDePagina) || numeroDePagina < 1))
        {
            return await Falla(Invalido("pagina"), cancelacion);
        }

        var hecho = Request.Query["hecho"].ToString();
        if (hecho.Length > 0 && !AvisoPorAccion.ContainsKey(hecho))
        {
            return await Falla(Invalido("hecho"), cancelacion);
        }

        if (estadoDesconocido)
        {
            // La Aplicación comprueba el acceso antes de rechazar un estado que no existe, y no lee ningún envío (BUS-15, BUS-19).
            var comprobacion = await envios.Listar(new ListarEnviosEntrada((EstadoDelEnvio)(-1)), cancelacion);
            return !comprobacion.EsExito && comprobacion.Error!.Categoria != CategoriaDeError.Validacion
                ? await Falla(comprobacion.Error, cancelacion)
                : await Rechazada(Invalido("estado"), RechazoDeBusquedaEnPantalla.FiltroDesconocido, cancelacion);
        }

        var texto = Request.Query["q"].ToString().Trim() is { Length: > 0 } escrito ? escrito : null;
        var sucursal = Request.Query["sucursal"].ToString() is { Length: > 0 } origen ? origen : null;
        var resultado = await envios.Listar(new ListarEnviosEntrada(estado, numeroDePagina, TamanoDePagina, texto, sucursal), cancelacion);
        if (!resultado.EsExito)
        {
            return RechazoDeBusquedaEnPantalla.Mensaje(resultado.Error!, "texto", "sucursal") is { } mensaje
                ? await Rechazada(resultado.Error!, mensaje, cancelacion)
                : await Falla(resultado.Error!, cancelacion);
        }

        var buscador = await Buscador(texto, filtro, sucursal, cancelacion);
        var vista = await pagina.Completar(new ListaDeEnviosVista { Buscador = buscador }, "Envíos", AreaDeLaPagina.Sucursal, cancelacion);
        vista.Aviso = AvisoPorAccion.GetValueOrDefault(hecho);
        vista.Envios = [.. resultado.Valor.Envios.Select(AFila)];
        vista.Total = resultado.Valor.Total;
        vista.Pagina = resultado.Valor.Pagina;
        vista.TotalDePaginas = Math.Max(1, (int)Math.Ceiling(resultado.Valor.Total / (double)Math.Max(1, resultado.Valor.Tamano)));
        if (resultado.Valor.Total == 0 || resultado.Valor.Envios.Count == 0)
        {
            vista.Estado = buscador.HayCriterio
                ? EstadoVista.Vacio("Sin coincidencias", "Ningún envío coincide con tu búsqueda y tus filtros.", "Quitar la búsqueda y los filtros", buscador.RutaSinNada)
                : EstadoVista.Vacio("Aún no hay envíos", "Los pedidos a domicilio aparecerán aquí cuando sus libros estén listos para despachar.");
        }

        return View("~/Areas/Sucursal/Views/Logistica/Lista.cshtml", vista);
    }

    /// <summary>El buscador de los envíos: por número de envío o de pedido y por sucursal, con los filtros de estado y de sucursal de origen (<c>web-busqueda-en-listas</c> spec §5).</summary>
    private async Task<BuscadorVista> Buscador(string? texto, string? estado, string? sucursal, CancellationToken cancelacion)
    {
        var conocidas = await sucursales.Resolver(null, cancelacion);
        var origen = FiltroDeLista.DeSucursal("sucursal", "Sucursal de origen", sucursal, [.. conocidas.Sucursales.Select(s => new OpcionDeFiltro(s.Codigo, s.Nombre))]);
        return new BuscadorVista(
            RutaDeLaLista,
            "Buscar en los envíos",
            new CampoDeBusquedaEnPantalla("Buscar por número de envío o de pedido, o por sucursal", texto, BuscadorVista.SugerenciasDe(ClavesDeListas.Envios)),
            [
                new FiltroDeLista("estado", "Estado", estado, [.. Filtros.Select(f => new OpcionDeFiltro(f.Clave, f.Texto))]),
                .. origen.Opciones.Count > 0 ? new[] { origen } : [],
            ]);
    }

    /// <summary>Un texto demasiado largo o un filtro desconocido se explican en pantalla sin repetirlos (BUS-15); a quien no pide HTML le llega el problema de siempre.</summary>
    private async Task<IActionResult> Rechazada(ErrorDeAplicacion error, string mensaje, CancellationToken cancelacion) =>
        PantallasDeEnvios.PrefiereHtml(Request)
            ? await this.PintarBusquedaRechazada(pagina, await Buscador(null, null, null, cancelacion), mensaje, "Envíos", cancelacion, AreaDeLaPagina.Sucursal)
            : await Falla(error, cancelacion);

    [HttpPost(RutaDeLaLista + "/{id:guid}/guia")]
    public async Task<IActionResult> SolicitarGuia(Guid id, CancellationToken cancelacion) =>
        await Operar("guia", () => envios.SolicitarGuia(id, cancelacion), cancelacion);

    [HttpPost(RutaDeLaLista + "/{id:guid}/reparto")]
    public async Task<IActionResult> PasarAEnReparto(Guid id, CancellationToken cancelacion) =>
        await Operar("reparto", () => envios.PasarAEnReparto(id, cancelacion), cancelacion);

    [HttpPost(RutaDeLaLista + "/{id:guid}/entregado")]
    public async Task<IActionResult> MarcarEntregado(Guid id, CancellationToken cancelacion) =>
        await Operar("entregado", () => envios.MarcarEntregado(id, cancelacion), cancelacion);

    private async Task<IActionResult> Operar(string accion, Func<Task<Resultado<DetalleDeEnvio>>> ejecutar, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        if (await EntradaInvalida() is { } invalida)
        {
            return await Falla(invalida, cancelacion);
        }

        var resultado = await ejecutar();
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, cancelacion);
        }

        var destino = $"{RutaDeLaLista}?hecho={accion}";
        if (Request.EsHtmx())
        {
            return new HxRedirectResult(destino);
        }

        // POST/Redirect/GET: 303 See Other, para que el navegador pida la lista con GET.
        Response.StatusCode = StatusCodes.Status303SeeOther;
        Response.Headers.Location = destino;
        return new EmptyResult();
    }

    /// <summary>Un <c>POST</c> de logística no lleva consulta ni más campos que el token antifalsificación: lo demás es validación y no se repite.</summary>
    private async Task<ErrorDeAplicacion?> EntradaInvalida()
    {
        if (await RechazarConsulta(Request, []) is { } consulta)
        {
            return consulta;
        }

        if (Request.HasFormContentType)
        {
            var formulario = await Request.ReadFormAsync();
            if (formulario.Keys.Any(k => !string.Equals(k, ProteccionContraFalsificacion.NombreDelCampo, StringComparison.Ordinal)))
            {
                return Invalido("cuerpo");
            }
        }
        else if (Request.ContentLength is > 0)
        {
            return Invalido("cuerpo");
        }

        return null;
    }

    private static async Task<ErrorDeAplicacion?> RechazarConsulta(HttpRequest solicitud, IReadOnlyCollection<string> admitidas)
    {
        await EntradasHttpDelCarrito.RegistrarAlcanceForzado(solicitud.HttpContext, admitidas).ConfigureAwait(false);
        foreach (var (clave, valores) in solicitud.Query)
        {
            if (!admitidas.Contains(clave, StringComparer.Ordinal))
            {
                return Invalido("consulta");
            }

            if (valores.Count > 1)
            {
                return Invalido(clave);
            }
        }

        return null;
    }

    private static ErrorDeAplicacion Invalido(string campo) => new(CategoriaDeError.Validacion, "validacion-fallida", [new ErrorDeCampo(campo, "formato-invalido")]);

    private static FilaDeEnvioVista AFila(ResumenDeEnvio e)
    {
        var (texto, icono, accion) = e.Estado switch
        {
            EstadoDelEnvio.PendienteDeGuia => ("Sin guía", "reloj", new AccionDeEnvioVista("Generar guía", $"{RutaDeLaLista}/{e.Id:D}/guia", "bandeja")),
            EstadoDelEnvio.GuiaGenerada => ("Con guía", "bandeja", new AccionDeEnvioVista("Pasar a en reparto", $"{RutaDeLaLista}/{e.Id:D}/reparto", "camion")),
            EstadoDelEnvio.EnReparto => ("En reparto", "camion", new AccionDeEnvioVista("Marcar entregado", $"{RutaDeLaLista}/{e.Id:D}/entregado", "exito")),
            EstadoDelEnvio.Entregado => ("Entregado", "exito", (AccionDeEnvioVista?)null),
            _ => ("Cancelado", "candado", (AccionDeEnvioVista?)null),
        };
        var ultima = e.EntregadoEn ?? e.EnRepartoEn ?? e.GuiaGeneradaEn;
        return new FilaDeEnvioVista(e.Id, Corto(e.Id), Corto(e.PedidoId), e.CodigoDeFuente, texto, icono, e.NumeroDeGuia, e.Operador, e.CantidadDeLineas, FormatoPeruano.FechaYHora(e.CreadoEn), ultima is { } u ? FormatoPeruano.FechaYHora(u) : null, accion);
    }

    private static string Corto(Guid id) => id.ToString("N")[..8].ToUpperInvariant();

    private async Task<IActionResult> Falla(ErrorDeAplicacion error, CancellationToken cancelacion)
    {
        if (PantallasDeEnvios.PrefiereHtml(Request))
        {
            return await PantallasDeEnvios.Escribir(this, pagina, errores, error, RutaDeLaLista, cancelacion);
        }

        await ProblemasDeEnvios.Escribir(HttpContext, errores, error);
        return new EmptyResult();
    }
}
