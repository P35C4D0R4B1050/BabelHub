using System.Globalization;
using BabelHub.Ecommerce.Api.Gestion;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Admin.Controllers;

/// <summary>Lo escrito en una ruta cuando venció la sesión (WEB-25).</summary>
public sealed class FormularioDeRuta
{
    [Conservar("origen")]
    public string? Origen { get; set; }

    [Conservar("destino")]
    public string? Destino { get; set; }

    [Conservar("dias")]
    public string? Dias { get; set; }
}

public sealed class RutasVista : ModeloBaseDePagina
{
    public required ListadoDeRutas Datos { get; init; }

    public IReadOnlyDictionary<string, string> Valores { get; init; } = new Dictionary<string, string>();

    public RechazoEnPantalla? Rechazo { get; init; }

    public bool SinConfirmar { get; init; }

    public bool NumeroInvalido { get; init; }

    public bool Guardada { get; init; }

    /// <summary>El buscador común (BUS-01) de las rutas definidas: por sucursal, con los filtros por origen y destino.</summary>
    public required BuscadorVista Buscador { get; init; }

    public string Valor(string campo) => Valores.TryGetValue(campo, out var valor) ? valor : string.Empty;
}

/// <summary>Las rutas entre sucursales y su plazo en días (PNL-22, PNL-24, PNL-29): solo la administración central, que lo comprueba la Aplicación.</summary>
[Area("Admin")]
[RequestSizeLimit(4096)]
public sealed class RutasController(IRutasEnPantalla rutas, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeGestion(pagina, errores)
{
    private const string Ruta = "/administracion/rutas";
    private const string Vista = "~/Areas/Admin/Views/Rutas/Index.cshtml";
    private const string Titulo = "Rutas";

    /// <summary>Origen y destino se ofrecen con la lista de sucursales; sin ella solo se conserva lo ya elegido, para poder verlo y quitarlo.</summary>
    private static BuscadorVista Buscador(string? texto, string? origen, string? destino, IReadOnlyList<OpcionDeSucursal>? sucursales)
    {
        IReadOnlyList<OpcionDeFiltro> opciones = [.. (sucursales ?? []).Select(s => new OpcionDeFiltro(s.Codigo, s.Nombre))];
        FiltroDeLista[] extremos = [FiltroDeLista.DeSucursal("origen", "Origen", origen, opciones), FiltroDeLista.DeSucursal("destino", "Destino", destino, opciones)];
        return new BuscadorVista(
            Ruta,
            "Buscar en las rutas",
            new CampoDeBusquedaEnPantalla("Buscar por sucursal", texto, BuscadorVista.SugerenciasDe(ClavesDeListas.Rutas)),
            [.. extremos.Where(f => f.Opciones.Count > 0)]);
    }

    private static IReadOnlyList<OpcionDeSucursal>? Conocidas(ListadoDeRutas datos) => datos.Sucursales.Disponible ? datos.Sucursales.Valor : null;

    [HttpGet(Ruta)]
    public async Task<IActionResult> Index(CancellationToken cancelacion)
    {
        var hecho = Request.Query["hecho"].ToString();
        if (!LaConsultaSoloTrae("hecho", "q", "origen", "destino") || hecho is not ("" or "definir"))
        {
            return await DatoInvalido("consulta", Ruta, cancelacion);
        }

        string? Valor(string clave) => Request.Query[clave].ToString().Trim() is { Length: > 0 } escrito ? escrito : null;
        var (texto, origen, destino) = (Valor("q"), Valor("origen"), Valor("destino"));
        var resultado = texto is null && origen is null && destino is null
            ? await rutas.Consultar(cancelacion)
            : await rutas.Buscar(new ConsultaDeRutas(texto, origen, destino), cancelacion);
        if (!resultado.EsExito)
        {
            return RechazoDeBusquedaEnPantalla.Mensaje(resultado.Error!, "texto", "origen", "destino") is { } mensaje
                ? await BusquedaRechazada(Buscador(null, null, null, null), mensaje, Titulo, cancelacion)
                : await Falla(resultado.Error!, Ruta, cancelacion);
        }

        var vista = new RutasVista
        {
            Datos = resultado.Valor,
            Guardada = hecho.Length > 0,
            Valores = await RecuperarBorrador(Ruta, null, cancelacion),
            Buscador = Buscador(texto, origen, destino, Conocidas(resultado.Valor)),
        };
        return await Pantalla(Vista, vista, Titulo, cancelacion);
    }

    [HttpPost(Ruta)]
    public async Task<IActionResult> Definir([FromForm] FormularioDeRuta? formulario, CancellationToken cancelacion)
    {
        if (await LeerFormulario(cancelacion, "origen", "destino", "dias") is not { } campos)
        {
            return await DatoInvalido("cuerpo", Ruta, cancelacion);
        }

        var escrito = campos.GetValueOrDefault("dias")?.Trim() ?? string.Empty;
        int? dias = null;
        var numeroInvalido = false;
        if (escrito.Length > 0)
        {
            numeroInvalido = !int.TryParse(escrito, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n);
            dias = numeroInvalido ? null : n;
        }

        EscrituraEnPantalla<RutaDefinida>? escritura = null;
        if (!numeroInvalido)
        {
            var origen = campos.GetValueOrDefault("origen");
            var destino = campos.GetValueOrDefault("destino");
            var definida = await rutas.Definir(new DefinirRutaEnPantallaEntrada(string.IsNullOrWhiteSpace(origen) ? null : origen, string.IsNullOrWhiteSpace(destino) ? null : destino, dias), cancelacion);
            if (!definida.EsExito)
            {
                return await Falla(definida.Error!, Ruta, cancelacion);
            }

            escritura = definida.Valor;
            if (escritura.Desenlace == DesenlaceDeEscritura.Aplicada)
            {
                return VerOtra(Ruta + "?hecho=definir");
            }
        }

        var listado = await rutas.Consultar(cancelacion);
        if (!listado.EsExito)
        {
            return await Falla(listado.Error!, Ruta, cancelacion);
        }

        var vista = new RutasVista
        {
            Datos = listado.Valor,
            Buscador = Buscador(null, null, null, Conocidas(listado.Valor)),
            Valores = campos,
            Rechazo = escritura?.Rechazo,
            SinConfirmar = escritura?.Desenlace == DesenlaceDeEscritura.SinConfirmar,
            NumeroInvalido = numeroInvalido,
        };
        return await Pantalla(Vista, vista, Titulo, cancelacion, numeroInvalido ? StatusCodes.Status400BadRequest : EstadoDeRechazo(vista.Rechazo));
    }
}
