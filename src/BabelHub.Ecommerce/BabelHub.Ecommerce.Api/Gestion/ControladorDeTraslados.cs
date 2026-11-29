using System.Globalization;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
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

    private const string TituloDeLaRed = "Traslados de la red";

    protected ITrasladosEnPantalla Traslados => traslados;

    /// <summary>Lo escrito en el buscador, o nulo.</summary>
    protected string? TextoEscrito() => Request.Query["q"].ToString().Trim() is { Length: > 0 } escrito ? escrito : null;

    protected static FiltroDeLista FiltroDeEstado(string? estado) =>
        new("estado", "Estado", estado, [.. EtiquetasDeGestion.Traslados.Select(e => new OpcionDeFiltro(e.Clave, e.Texto))]);

    /// <summary>El buscador de la red: origen y destino se ofrecen con la lista de sucursales; sin ella solo se conserva lo ya elegido, para poder verlo y quitarlo.</summary>
    private static BuscadorVista BuscadorDeLaRed(
        string ruta, string? texto, string? estado, string? origen, string? destino, bool soloDemorados, IReadOnlyList<OpcionDeSucursal>? sucursales)
    {
        IReadOnlyList<OpcionDeFiltro> opciones = [.. (sucursales ?? []).Select(s => new OpcionDeFiltro(s.Codigo, s.Nombre))];
        FiltroDeLista[] extremos = [FiltroDeLista.DeSucursal("origen", "Origen", origen, opciones), FiltroDeLista.DeSucursal("destino", "Destino", destino, opciones)];
        return new BuscadorVista(
            ruta,
            "Buscar en los traslados",
            new CampoDeBusquedaEnPantalla("Buscar por número, título, ISBN o sucursal", texto, BuscadorVista.SugerenciasDe(ClavesDeListas.TrasladosDeLaRed)),
            [
                FiltroDeEstado(estado),
                .. extremos.Where(f => f.Opciones.Count > 0),
                FiltroDeLista.Casilla("demorados", "Solo de pedidos con más de 48 horas sin aprobar", soloDemorados),
            ]);
    }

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
        if (!LaConsultaSoloTrae("q", "estado", "origen", "destino", "demorados", "pagina", "hecho", "numero"))
        {
            return await DatoInvalido("consulta", ruta, cancelacion);
        }

        Task<IActionResult> Rechazada(string mensaje, IReadOnlyList<OpcionDeSucursal>? sucursales = null) =>
            BusquedaRechazada(BuscadorDeLaRed(ruta, null, null, null, null, false, sucursales), mensaje, TituloDeLaRed, cancelacion);

        var filtro = Request.Query["estado"].ToString();
        var origen = Request.Query["origen"].ToString();
        var destino = Request.Query["destino"].ToString();
        var demorados = Request.Query["demorados"].ToString();
        if (!EtiquetasDeGestion.Leer(EtiquetasDeGestion.Traslados, filtro, out var estado)
            || origen.Length > TextoMaximo || destino.Length > TextoMaximo || demorados is not ("" or FiltroDeLista.Marcada))
        {
            return await Rechazada(RechazoDeBusquedaEnPantalla.FiltroDesconocido);
        }

        if (NumeroDePagina(Request.Query["pagina"]) is not { } numero || !LeerElAviso(out var aviso))
        {
            return await DatoInvalido("consulta", ruta, cancelacion);
        }

        var consulta = new ConsultaDeTrasladosDeLaRed(estado, origen.Length == 0 ? null : origen, destino.Length == 0 ? null : destino, demorados.Length > 0, numero, TextoEscrito());
        var resultado = await traslados.ConsultarDeLaRed(consulta, cancelacion);
        if (!resultado.EsExito)
        {
            return RechazoDeBusquedaEnPantalla.Mensaje(resultado.Error!, "texto") is { } mensaje
                ? await Rechazada(mensaje)
                : await Falla(resultado.Error!, ruta, cancelacion);
        }

        // Una sucursal que no figura en la lista es un filtro desconocido (BUS-15); sin la lista no se puede saber y la consulta sigue.
        var red = resultado.Valor.Sucursales is { Disponible: true } disponible ? disponible.Valor : null;
        if (red is not null && new[] { consulta.Origen, consulta.Destino }.Any(codigo => codigo is not null && red.All(s => s.Codigo != codigo)))
        {
            return await Rechazada(RechazoDeBusquedaEnPantalla.FiltroDesconocido, red);
        }

        var vista = new TrasladosDeLaRedVista
        {
            Datos = resultado.Valor,
            Ruta = ruta,
            Buscador = BuscadorDeLaRed(ruta, consulta.Texto, estado is null ? null : filtro, consulta.Origen, consulta.Destino, consulta.SoloDemorados, red),
            Aviso = aviso,
            OfreceSolicitud = ofreceSolicitud,
            Escrito = await RecuperarBorrador(plantillaDeAccion, null, cancelacion),
        };
        return await Pantalla("~/Views/Gestion/TrasladosDeLaRed.cshtml", vista, TituloDeLaRed, cancelacion);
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
