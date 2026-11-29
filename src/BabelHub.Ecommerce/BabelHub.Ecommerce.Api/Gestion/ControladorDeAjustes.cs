using System.Globalization;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Gestion;

/// <summary>
/// Lo que la persona tenía escrito en un ajuste cuando venció su sesión (WEB-25). El modelo solo declara qué campos se conservan; la acción sigue leyendo el formulario con su lector estricto. <see cref="Recurso"/> es la sucursal a la que se refiere.
/// </summary>
public sealed class FormularioDeAjuste
{
    [Conservar("recurso")]
    public string? Recurso { get; set; }

    [Conservar("edicion")]
    public string? Edicion { get; set; }

    [Conservar("motivo")]
    public string? Motivo { get; set; }

    [Conservar("cantidad")]
    public string? Cantidad { get; set; }

    [Conservar("conteo")]
    public string? Conteo { get; set; }

    [Conservar("nota")]
    public string? Nota { get; set; }

    [Conservar("envio")]
    public string? Envio { get; set; }
}

public sealed class AjusteVista : ModeloBaseDePagina
{
    public required FormularioDeAjusteEnPantalla Datos { get; init; }

    public required string Raiz { get; init; }

    /// <summary>Lo escrito, para repintarlo.</summary>
    public IReadOnlyDictionary<string, string> Valores { get; init; } = new Dictionary<string, string>();

    /// <summary>La clave del campo oculto: la del formulario nuevo o la que devolvió la Aplicación.</summary>
    public required string Envio { get; init; }

    public RechazoEnPantalla? Rechazo { get; init; }

    public bool SinConfirmar { get; init; }

    public AjusteAplicado? Aplicado { get; init; }

    /// <summary>La web no pudo leer una cantidad como un número entero y no envió nada.</summary>
    public bool NumeroInvalido { get; init; }

    public string Valor(string campo) => Valores.TryGetValue(campo, out var valor) ? valor : string.Empty;
}

public sealed class HistorialDeAjustesVista : ModeloBaseDePagina
{
    public required HistorialDeAjustesEnPantalla Datos { get; init; }

    public required string Raiz { get; init; }

    public required BuscadorVista Buscador { get; init; }

    /// <summary>El responsable sin nombre ni correo: el mismo identificador de cuenta que muestra la auditoría (PNL-13).</summary>
    public static string Responsable(ResponsableEnPantalla responsable)
    {
        ArgumentNullException.ThrowIfNull(responsable);
        return responsable switch
        {
            { Tipo: TipoDeResponsable.QuienMira } => "tú",
            { Tipo: TipoDeResponsable.OtraCuenta, CuentaId: { } id } => "Usuario " + id.ToString("N")[..8],
            _ => "usuario anonimizado",
        };
    }
}

/// <summary>
/// El historial (PNL-12, PNL-13) y el formulario de un ajuste (PNL-10, PNL-11, PNL-18, PNL-24, PNL-28), el mismo para el encargado y la administración central. <b>No decide nada</b>: quién puede, qué se aplica y cuándo cambia la clave lo resuelve la Aplicación; un envío que la web
/// no puede leer conserva la clave (plan §5).
/// </summary>
public abstract class ControladorDeAjustes(IAjustesEnPantalla ajustes, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeGestion(pagina, errores)
{
    private static readonly string[] Campos = ["recurso", "edicion", "motivo", "cantidad", "conteo", "nota", "envio"];

    private const string Vista = "~/Views/Gestion/Ajuste.cshtml";

    private const string Titulo = "Ajustar inventario";

    private const string TituloDelHistorial = "Ajustes";

    protected async Task<IActionResult> Historial(string codigo, string raiz, CancellationToken cancelacion)
    {
        var ruta = raiz + "/ajustes";
        if (!LaConsultaSoloTrae("q", "motivo", "pagina"))
        {
            return await DatoInvalido("consulta", ruta, cancelacion);
        }

        var filtro = Request.Query["motivo"].ToString();
        if (!EtiquetasDeGestion.Leer(EtiquetasDeGestion.Ajustes, filtro, out var motivo))
        {
            return await BusquedaRechazada(Buscador(ruta, codigo, null, null), RechazoDeBusquedaEnPantalla.FiltroDesconocido, TituloDelHistorial, cancelacion);
        }

        if (NumeroDePagina(Request.Query["pagina"]) is not { } numero)
        {
            return await DatoInvalido("pagina", ruta, cancelacion);
        }

        var texto = Request.Query["q"].ToString().Trim() is { Length: > 0 } escrito ? escrito : null;
        var resultado = await ajustes.ConsultarHistorial(new ConsultaDeAjustesEnPantalla(codigo, motivo, numero, texto), cancelacion);
        if (!resultado.EsExito)
        {
            return RechazoDeBusquedaEnPantalla.Mensaje(resultado.Error!, "texto") is { } mensaje
                ? await BusquedaRechazada(Buscador(ruta, codigo, null, null), mensaje, TituloDelHistorial, cancelacion)
                : await Falla(resultado.Error!, ruta, cancelacion);
        }

        var vista = new HistorialDeAjustesVista { Datos = resultado.Valor, Raiz = raiz, Buscador = Buscador(ruta, codigo, texto, motivo is null ? null : filtro) };
        return await Pantalla("~/Views/Gestion/HistorialDeAjustes.cshtml", vista, TituloDelHistorial, cancelacion);
    }

    private static BuscadorVista Buscador(string ruta, string codigo, string? texto, string? motivo) => new(
        ruta,
        "Buscar en los ajustes",
        new CampoDeBusquedaEnPantalla("Buscar por título o ISBN", texto, BuscadorVista.SugerenciasDe(ClavesDeListas.HistorialDeAjustes, codigo)),
        [new FiltroDeLista("motivo", "Motivo", motivo, [.. EtiquetasDeGestion.Ajustes.Select(a => new OpcionDeFiltro(a.Clave, a.Texto))])]);

    protected async Task<IActionResult> Formulario(string codigo, string raiz, string plantillaDelBorrador, CancellationToken cancelacion)
    {
        var ruta = raiz + "/ajustes/nuevo";
        if (!LaConsultaSoloTrae("edicion"))
        {
            return await DatoInvalido("consulta", raiz + "/inventario", cancelacion);
        }

        var texto = Request.Query["edicion"].ToString();
        if (texto.Length == 0)
        {
            return VerOtra(raiz + "/inventario");
        }

        if (!Guid.TryParse(texto, out var edicion))
        {
            return await DatoInvalido("edicion", raiz + "/inventario", cancelacion);
        }

        var preparado = await ajustes.PrepararFormulario(codigo, edicion, cancelacion);
        if (!preparado.EsExito)
        {
            return await Falla(preparado.Error!, $"{ruta}?edicion={edicion:D}", cancelacion);
        }

        // Se recupera solo sobre la misma sucursal y el mismo libro (plan §6); si no, se descarta.
        var borrador = await RecuperarBorrador(plantillaDelBorrador, codigo, cancelacion);
        var propio = borrador.TryGetValue("edicion", out var guardada) && Guid.TryParse(guardada, out var id) && id == edicion;
        var vista = new AjusteVista
        {
            Datos = preparado.Valor,
            Raiz = raiz,
            Valores = propio ? borrador : new Dictionary<string, string>(),
            Envio = propio && borrador.TryGetValue("envio", out var envio) && envio.Length > 0 ? envio : preparado.Valor.Envio,
        };
        return await Pantalla(Vista, vista, Titulo, cancelacion);
    }

    protected async Task<IActionResult> Registrar(string codigo, string raiz, CancellationToken cancelacion)
    {
        if (await LeerFormulario(cancelacion, Campos) is not { } campos)
        {
            return await DatoInvalido("cuerpo", raiz + "/inventario", cancelacion);
        }

        if (!Guid.TryParse(campos.GetValueOrDefault("edicion"), out var edicion))
        {
            return await DatoInvalido("edicion", raiz + "/inventario", cancelacion);
        }

        var reintento = $"{raiz}/ajustes/nuevo?edicion={edicion:D}";
        if (!EtiquetasDeGestion.Leer(EtiquetasDeGestion.Ajustes, campos.GetValueOrDefault("motivo"), out var motivo))
        {
            return await DatoInvalido("motivo", reintento, cancelacion);
        }

        var numeroInvalido = false;
        var cantidad = Entero(campos, "cantidad", ref numeroInvalido);
        var conteo = Entero(campos, "conteo", ref numeroInvalido);
        var envio = campos.GetValueOrDefault("envio") ?? string.Empty;
        ResultadoDeAjusteEnPantalla? resultado = null;
        if (!numeroInvalido)
        {
            var nota = campos.GetValueOrDefault("nota");
            var registrado = await ajustes.Registrar(new RegistrarAjusteEnPantallaEntrada(codigo, edicion, motivo, cantidad, conteo, string.IsNullOrWhiteSpace(nota) ? null : nota, envio), cancelacion);
            if (!registrado.EsExito)
            {
                return await Falla(registrado.Error!, reintento, cancelacion);
            }

            resultado = registrado.Valor;
        }

        var preparado = await ajustes.PrepararFormulario(codigo, edicion, cancelacion);
        if (!preparado.EsExito)
        {
            return await Falla(preparado.Error!, reintento, cancelacion);
        }

        var vista = new AjusteVista
        {
            Datos = preparado.Valor,
            Raiz = raiz,
            Valores = campos,
            Envio = resultado?.Envio ?? envio,
            Rechazo = resultado?.Escritura.Rechazo,
            SinConfirmar = resultado?.Escritura.Desenlace == DesenlaceDeEscritura.SinConfirmar,
            Aplicado = resultado?.Escritura.Valor,
            NumeroInvalido = numeroInvalido,
        };
        var estado = numeroInvalido ? StatusCodes.Status400BadRequest : EstadoDeRechazo(vista.Rechazo);
        return await Pantalla(Vista, vista, Titulo, cancelacion, estado);
    }

    private static int? Entero(IReadOnlyDictionary<string, string> campos, string nombre, ref bool invalido)
    {
        var texto = campos.GetValueOrDefault(nombre)?.Trim();
        if (string.IsNullOrEmpty(texto))
        {
            return null;
        }

        if (int.TryParse(texto, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var numero))
        {
            return numero;
        }

        invalido = true;
        return null;
    }
}
