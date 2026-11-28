using System.Globalization;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Gestion;

/// <summary>Lo escrito en una solicitud de traslado cuando venció la sesión (WEB-25); <see cref="Recurso"/> es la sucursal de destino a la que se refiere.</summary>
public sealed class FormularioDeSolicitudDeTraslado
{
    [Conservar("recurso")]
    public string? Recurso { get; set; }

    [Conservar("edicion")]
    public string? Edicion { get; set; }

    [Conservar("origen")]
    public string? Origen { get; set; }

    [Conservar("destino")]
    public string? Destino { get; set; }

    [Conservar("cantidad")]
    public string? Cantidad { get; set; }

    [Conservar("motivo")]
    public string? Motivo { get; set; }
}

/// <summary>Lo escrito en una acción de traslado cuando venció la sesión; <see cref="Recurso"/> es el traslado.</summary>
public sealed class FormularioDeAccionDeTraslado
{
    [Conservar("recurso")]
    public string? Recurso { get; set; }

    [Conservar("accion")]
    public string? Accion { get; set; }

    [Conservar("motivo")]
    public string? Motivo { get; set; }

    [Conservar("guia")]
    public string? Guia { get; set; }
}

/// <summary>Lo que logística tenía escrito al registrar una guía: su plantilla solo conserva estos dos campos.</summary>
public sealed class FormularioDeGuia
{
    [Conservar("recurso")]
    public string? Recurso { get; set; }

    [Conservar("guia")]
    public string? Guia { get; set; }
}

/// <summary>
/// La solicitud en dos pasos y las acciones sobre un traslado (PNL-15 a PNL-17, PNL-24, PNL-29), para la sucursal y para la red. <b>No decide nada</b>: qué se ofrece a quién y qué se aplica lo resuelve la Aplicación.
/// </summary>
public abstract class ControladorDeTraslados(ITrasladosEnPantalla traslados, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeGestion(pagina, errores)
{
    private const string VistaDeLaSolicitud = "~/Views/Gestion/SolicitudDeTraslado.cshtml";

    private const string TituloDeLaSolicitud = "Pedir un traslado";

    private const int TextoMaximo = 100;

    protected ITrasladosEnPantalla Traslados => traslados;

    /// <summary>El aviso de la lista tras una acción: solo valores de una lista cerrada y un número.</summary>
    protected bool LeerElAviso(out AvisoDeTraslado? aviso)
    {
        aviso = null;
        var hecho = Request.Query["hecho"].ToString();
        var texto = Request.Query["numero"].ToString();
        long? numero = null;
        if (texto.Length > 0)
        {
            if (!long.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
            {
                return false;
            }

            numero = n;
        }

        if (hecho.Length == 0)
        {
            return true;
        }

        if (!EtiquetasDeGestion.AvisosDeTraslado.TryGetValue(hecho, out var dicho))
        {
            return false;
        }

        aviso = new AvisoDeTraslado(dicho, numero);
        return true;
    }

    /// <summary>La lista de toda la red (PNL-19), con sus filtros y las acciones que la Aplicación ofrece a quien mira.</summary>
    protected async Task<IActionResult> ListaDeLaRed(string ruta, string plantillaDeAccion, bool ofreceSolicitud, CancellationToken cancelacion)
    {
        if (!LaConsultaSoloTrae("estado", "origen", "destino", "demorados", "pagina", "hecho", "numero"))
        {
            return await DatoInvalido("consulta", ruta, cancelacion);
        }

        var filtro = Request.Query["estado"].ToString();
        if (!EtiquetasDeGestion.Leer(EtiquetasDeGestion.Traslados, filtro, out var estado))
        {
            return await DatoInvalido("estado", ruta, cancelacion);
        }

        var origen = Request.Query["origen"].ToString();
        var destino = Request.Query["destino"].ToString();
        var demorados = Request.Query["demorados"].ToString();
        if (origen.Length > TextoMaximo || destino.Length > TextoMaximo || demorados is not ("" or "si") || NumeroDePagina(Request.Query["pagina"]) is not { } numero || !LeerElAviso(out var aviso))
        {
            return await DatoInvalido("consulta", ruta, cancelacion);
        }

        var consulta = new ConsultaDeTrasladosDeLaRed(estado, origen.Length == 0 ? null : origen, destino.Length == 0 ? null : destino, demorados.Length > 0, numero);
        var resultado = await traslados.ConsultarDeLaRed(consulta, cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, ruta, cancelacion);
        }

        var vista = new TrasladosDeLaRedVista
        {
            Datos = resultado.Valor,
            Ruta = ruta,
            Consulta = consulta,
            Filtro = estado is null ? null : filtro,
            Aviso = aviso,
            OfreceSolicitud = ofreceSolicitud,
            Escrito = await RecuperarBorrador(plantillaDeAccion, null, cancelacion),
        };
        return await Pantalla("~/Views/Gestion/TrasladosDeLaRed.cshtml", vista, "Traslados de la red", cancelacion);
    }

    private static string RutaTrasAplicar(string rutaDeLaLista, string hecho, long? numero) =>
        $"{rutaDeLaLista}?hecho={hecho}" + (numero is { } n ? $"&numero={n.ToString(CultureInfo.InvariantCulture)}" : string.Empty);

    /// <summary><c>GET …/traslados/nuevo</c>: elegir el libro (y el destino en la red) y luego origen, cantidad y motivo.</summary>
    protected async Task<IActionResult> Preparar(string? sucursal, string rutaDeLaLista, string plantillaDelBorrador, CancellationToken cancelacion)
    {
        var ruta = rutaDeLaLista + "/nuevo";
        if (!LaConsultaSoloTrae(sucursal is null ? ["q", "edicion", "destino"] : ["q", "edicion"]))
        {
            return await DatoInvalido("consulta", ruta, cancelacion);
        }

        var texto = Request.Query["q"].ToString().Trim();
        if (texto.Length > TextoMaximo)
        {
            return await DatoInvalido("q", ruta, cancelacion);
        }

        Guid? edicion = null;
        if (Request.Query["edicion"].ToString() is { Length: > 0 } elegida)
        {
            if (!Guid.TryParse(elegida, out var id))
            {
                return await DatoInvalido("edicion", ruta, cancelacion);
            }

            edicion = id;
        }

        var destino = Request.Query["destino"].ToString() is { Length: > 0 } d ? d : null;
        var preparado = await traslados.PrepararSolicitud(new PreparacionDeSolicitud(sucursal, texto.Length == 0 ? null : texto, edicion, destino), cancelacion);
        if (!preparado.EsExito)
        {
            return await Falla(preparado.Error!, ruta, cancelacion);
        }

        var recurso = sucursal ?? preparado.Valor.Destino ?? string.Empty;
        IReadOnlyDictionary<string, string> valores = new Dictionary<string, string>();
        if (edicion is not null && recurso.Length > 0)
        {
            // Se recupera solo sobre el mismo destino y el mismo libro (plan §6); si no, se descarta.
            var borrador = await RecuperarBorrador(plantillaDelBorrador, recurso, cancelacion);
            if (borrador.TryGetValue("edicion", out var guardada) && Guid.TryParse(guardada, out var suya) && suya == edicion)
            {
                valores = borrador;
            }
        }

        var vista = new SolicitudDeTrasladoVista
        {
            Datos = preparado.Valor,
            Ruta = ruta,
            RutaDeLaLista = rutaDeLaLista,
            Recurso = recurso,
            Texto = texto.Length == 0 ? null : texto,
            Valores = valores,
        };
        return await Pantalla(VistaDeLaSolicitud, vista, TituloDeLaSolicitud, cancelacion);
    }

    /// <summary><c>POST …/traslados/nuevo</c>.</summary>
    protected async Task<IActionResult> Solicitar(string? sucursal, string rutaDeLaLista, CancellationToken cancelacion)
    {
        var ruta = rutaDeLaLista + "/nuevo";
        if (await LeerFormulario(cancelacion, "recurso", "edicion", "origen", "destino", "cantidad", "motivo") is not { } campos)
        {
            return await DatoInvalido("cuerpo", ruta, cancelacion);
        }

        if (!Guid.TryParse(campos.GetValueOrDefault("edicion"), out var edicion))
        {
            return await DatoInvalido("edicion", ruta, cancelacion);
        }

        var destino = Escrito(campos, "destino");
        var escrita = campos.GetValueOrDefault("cantidad")?.Trim() ?? string.Empty;
        int? cantidad = null;
        var numeroInvalido = false;
        if (escrita.Length > 0)
        {
            numeroInvalido = !int.TryParse(escrita, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n);
            cantidad = numeroInvalido ? null : n;
        }

        EscrituraEnPantalla<TrasladoSolicitado>? escritura = null;
        if (!numeroInvalido)
        {
            var enviada = await traslados.Solicitar(new SolicitarTrasladoEnPantallaEntrada(sucursal, edicion, Escrito(campos, "origen"), destino, cantidad, Escrito(campos, "motivo")), cancelacion);
            if (!enviada.EsExito)
            {
                return await Falla(enviada.Error!, ruta, cancelacion);
            }

            escritura = enviada.Valor;
            if (escritura.Desenlace == DesenlaceDeEscritura.Aplicada)
            {
                return VerOtra(RutaTrasAplicar(rutaDeLaLista, EtiquetasDeGestion.HechoSolicitar, escritura.Valor!.Numero));
            }
        }

        // El destino viaja también para el encargado: uno forjado junto a un dato mal escrito sigue siendo un acceso denegado (plan §6).
        var preparado = await traslados.PrepararSolicitud(new PreparacionDeSolicitud(sucursal, null, edicion, destino), cancelacion);
        if (!preparado.EsExito)
        {
            return await Falla(preparado.Error!, ruta, cancelacion);
        }

        var vista = new SolicitudDeTrasladoVista
        {
            Datos = preparado.Valor,
            Ruta = ruta,
            RutaDeLaLista = rutaDeLaLista,
            Recurso = sucursal ?? destino ?? string.Empty,
            Valores = campos,
            Rechazo = escritura?.Rechazo,
            SinConfirmar = escritura?.Desenlace == DesenlaceDeEscritura.SinConfirmar,
            NumeroInvalido = numeroInvalido,
        };
        var estado = numeroInvalido ? StatusCodes.Status400BadRequest : EstadoDeRechazo(vista.Rechazo);
        return await Pantalla(VistaDeLaSolicitud, vista, TituloDeLaSolicitud, cancelacion, estado);
    }

    /// <summary><c>POST …/traslados/{id}/{accion}</c>: aplicada, redirige a la lista; si no, explica y muestra cómo está ahora.</summary>
    protected async Task<IActionResult> Actuar(string? sucursal, string id, string accion, string rutaDeLaLista, CancellationToken cancelacion)
    {
        if (!Guid.TryParse(id, out var traslado) || !EtiquetasDeGestion.Leer(EtiquetasDeGestion.Acciones, accion, out var leida) || leida is not { } elegida)
        {
            return await SolicitudMalHecha(new ErrorDeAplicacion(CategoriaDeError.NoEncontrado, "traslado-no-encontrado"), rutaDeLaLista, cancelacion);
        }

        if (await LeerFormulario(cancelacion, "recurso", "accion", "motivo", "guia") is not { } campos)
        {
            return await DatoInvalido("cuerpo", rutaDeLaLista, cancelacion);
        }

        var motivo = Escrito(campos, "motivo");
        var guia = Escrito(campos, "guia");
        var resultado = await traslados.Actuar(new AccionSobreTrasladoEntrada(sucursal, traslado, elegida, motivo, guia), cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, rutaDeLaLista, cancelacion);
        }

        var escritura = resultado.Valor.Escritura;
        if (escritura.Desenlace == DesenlaceDeEscritura.Aplicada)
        {
            return VerOtra(RutaTrasAplicar(rutaDeLaLista, accion, escritura.Valor!.Numero));
        }

        var enviado = new FormularioDeAccion(traslado, null, elegida, rutaDeLaLista, (elegida == AccionDeTraslado.RegistrarGuia ? guia : motivo) ?? string.Empty, true);
        var vista = new ResultadoDeTrasladoVista { RutaDeLaLista = rutaDeLaLista, Resultado = resultado.Valor, Enviado = enviado };
        return await Pantalla("~/Views/Gestion/ResultadoDeTraslado.cshtml", vista, "Resultado de la acción", cancelacion, EstadoDeRechazo(escritura.Rechazo));
    }

    private static string? Escrito(IReadOnlyDictionary<string, string> campos, string nombre) =>
        campos.TryGetValue(nombre, out var valor) && !string.IsNullOrWhiteSpace(valor) ? valor : null;
}
