using BabelHub.Ecommerce.Api.Gestion;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Sucursal.Controllers;

/// <summary>
/// Los traslados de la sucursal (PNL-14 a PNL-17, PNL-30): entrantes y salientes, la solicitud en dos pasos y las acciones. Las rutas de envío no declaran restricciones: son las plantillas con las que se conserva lo escrito (plan §6).
/// Quién puede qué lo decide la Aplicación.
/// </summary>
[Area("Sucursal")]
[RequestSizeLimit(8192)]
public sealed class TrasladosDeSucursalController(ITrasladosEnPantalla traslados, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeTraslados(traslados, pagina, errores)
{
    private const string PlantillaDeLaSolicitud = "/sucursal/{codigo}/traslados/nuevo";

    private const string PlantillaDeLaAccion = "/sucursal/{codigo}/traslados/{id}/{accion}";

    private const string PlantillaDeLaLista = "/sucursal/" + RestriccionDeCodigo + "/traslados";

    private const string Titulo = "Traslados";

    private const string Entrante = "entrante";

    private const string Saliente = "saliente";

    [HttpGet(PlantillaDeLaLista)]
    public async Task<IActionResult> Index(string codigo, CancellationToken cancelacion)
    {
        var ruta = Lista(codigo);
        if (!LaConsultaSoloTrae("q", "estado", "sentido", "entrantes", "salientes", "hecho", "numero"))
        {
            return await DatoInvalido("consulta", ruta, cancelacion);
        }

        var filtro = Request.Query["estado"].ToString();
        var clave = Request.Query["sentido"].ToString();
        var sentido = clave switch { Entrante => SentidoDeTraslado.Entrante, Saliente => SentidoDeTraslado.Saliente, _ => (SentidoDeTraslado?)null };
        if (!EtiquetasDeGestion.Leer(EtiquetasDeGestion.Traslados, filtro, out var estado) || (clave.Length > 0 && sentido is null))
        {
            return await BusquedaRechazada(Buscador(ruta, codigo, null, null, null), RechazoDeBusquedaEnPantalla.FiltroDesconocido, Titulo, cancelacion);
        }

        if (NumeroDePagina(Request.Query["entrantes"]) is not { } entrantes || NumeroDePagina(Request.Query["salientes"]) is not { } salientes || !LeerElAviso(out var aviso))
        {
            return await DatoInvalido("consulta", ruta, cancelacion);
        }

        var texto = TextoEscrito();
        var resultado = await Traslados.ConsultarDeSucursal(new ConsultaDeTrasladosDeSucursal(codigo, estado, entrantes, salientes, texto, sentido), cancelacion);
        if (!resultado.EsExito)
        {
            return RechazoDeBusquedaEnPantalla.Mensaje(resultado.Error!, "texto", "sentido") is { } mensaje
                ? await BusquedaRechazada(Buscador(ruta, codigo, null, null, null), mensaje, Titulo, cancelacion)
                : await Falla(resultado.Error!, ruta, cancelacion);
        }

        var vista = new TrasladosDeSucursalVista
        {
            Datos = resultado.Valor,
            Raiz = $"/sucursal/{Uri.EscapeDataString(codigo)}",
            Buscador = Buscador(ruta, codigo, texto, estado is null ? null : filtro, sentido is null ? null : clave),
            Sentido = sentido,
            Aviso = aviso,
            Escrito = await RecuperarBorrador(PlantillaDeLaAccion, null, cancelacion),
        };
        return await Pantalla("~/Views/Gestion/TrasladosDeSucursal.cshtml", vista, Titulo, cancelacion);
    }

    private static BuscadorVista Buscador(string ruta, string codigo, string? texto, string? estado, string? sentido) => new(
        ruta,
        "Buscar en los traslados",
        new CampoDeBusquedaEnPantalla("Buscar por número, título, ISBN o sucursal", texto, BuscadorVista.SugerenciasDe(ClavesDeListas.TrasladosDeSucursal, codigo)),
        [
            FiltroDeEstado(estado),
            new FiltroDeLista("sentido", "Entrante o saliente", sentido, [new OpcionDeFiltro(Entrante, "Entrantes"), new OpcionDeFiltro(Saliente, "Salientes")], "Ambos"),
        ]);

    [HttpGet(PlantillaDeLaSolicitud)]
    public Task<IActionResult> Nuevo(string codigo, CancellationToken cancelacion) => Preparar(codigo, Lista(codigo), PlantillaDeLaSolicitud, cancelacion);

    [HttpPost(PlantillaDeLaSolicitud)]
    public Task<IActionResult> Enviar(string codigo, [FromForm] FormularioDeSolicitudDeTraslado? formulario, CancellationToken cancelacion) => Solicitar(codigo, Lista(codigo), cancelacion);

    [HttpPost(PlantillaDeLaAccion)]
    public Task<IActionResult> Accion(string codigo, string id, string accion, [FromForm] FormularioDeAccionDeTraslado? formulario, CancellationToken cancelacion) =>
        Actuar(codigo, id, accion, Lista(codigo), cancelacion);

    private static string Lista(string codigo) => $"/sucursal/{Uri.EscapeDataString(codigo)}/traslados";

    // La solicitud trae destino: se comprueba junto con la sucursal de la ruta.
    protected override async Task<ErrorDeAplicacion?> AlcanceDeLaPantalla(CancellationToken cancelacion)
    {
        var destino = Request.HasFormContentType ? (await Request.ReadFormAsync(cancelacion))["destino"].ToString() : string.Empty;
        return await AlcanceDeLaSucursal(PantallaDeGestion.TrasladosDeSucursal, cancelacion, destino.Length == 0 ? null : destino);
    }
}
