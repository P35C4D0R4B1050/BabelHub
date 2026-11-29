using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.Ecommerce.Api.Gestion;

/// <summary>Un traslado listo para pintar: la ruta bajo la que se envían sus acciones, si quien mira puede cambiar algo ahora (con textos legales pendientes, no) y lo que había escrito.</summary>
public sealed record TarjetaDeTraslado(FilaDeTraslado Fila, string RutaDeAcciones, bool PuedeCambiar, IReadOnlyDictionary<string, string>? Escrito = null);

/// <summary>El formulario de una acción: dónde se envía y lo que ya estaba escrito (motivo o guía).</summary>
public sealed record FormularioDeAccion(Guid TrasladoId, long? Numero, AccionDeTraslado Accion, string RutaDeAcciones, string Escrito = "", bool Abierto = false)
{
    public string Clave => EtiquetasDeGestion.De(EtiquetasDeGestion.Acciones, Accion).Clave;

    public string Ruta => $"{RutaDeAcciones}/{TrasladoId:D}/{Clave}";

    /// <summary>El campo que la acción pide, si pide alguno.</summary>
    public string? Campo => Accion switch
    {
        AccionDeTraslado.Rechazar or AccionDeTraslado.Cancelar => "motivo",
        AccionDeTraslado.RegistrarGuia => "guia",
        _ => null,
    };
}

/// <summary>El aviso de una acción aplicada, tras la redirección.</summary>
public sealed record AvisoDeTraslado(string Texto, long? Numero);

public sealed class TrasladosDeSucursalVista : ModeloBaseDePagina
{
    public required TrasladosDeSucursalEnPantalla Datos { get; init; }

    public required string Raiz { get; init; }

    public required BuscadorVista Buscador { get; init; }

    /// <summary>El filtro entrante o saliente: deja solo esa lista.</summary>
    public SentidoDeTraslado? Sentido { get; init; }

    public AvisoDeTraslado? Aviso { get; init; }

    /// <summary>Lo recuperado de una acción cuando venció la sesión.</summary>
    public IReadOnlyDictionary<string, string> Escrito { get; init; } = new Dictionary<string, string>();
}

public sealed class TrasladosDeLaRedVista : ModeloBaseDePagina
{
    public required TrasladosDeLaRedEnPantalla Datos { get; init; }

    public required string Ruta { get; init; }

    public required BuscadorVista Buscador { get; init; }

    public AvisoDeTraslado? Aviso { get; init; }

    public bool OfreceSolicitud { get; init; }

    public IReadOnlyDictionary<string, string> Escrito { get; init; } = new Dictionary<string, string>();
}

public sealed class SolicitudDeTrasladoVista : ModeloBaseDePagina
{
    public required SolicitudDeTrasladoEnPantalla Datos { get; init; }

    /// <summary>La ruta de la solicitud (<c>…/traslados/nuevo</c>).</summary>
    public required string Ruta { get; init; }

    public required string RutaDeLaLista { get; init; }

    public required string Recurso { get; init; }

    public string? Texto { get; init; }

    public IReadOnlyDictionary<string, string> Valores { get; init; } = new Dictionary<string, string>();

    public RechazoEnPantalla? Rechazo { get; init; }

    public bool SinConfirmar { get; init; }

    public bool NumeroInvalido { get; init; }

    public string Valor(string campo) => Valores.TryGetValue(campo, out var valor) ? valor : string.Empty;
}

/// <summary>Lo que quedó de una acción que no se aplicó o que no se pudo confirmar (PNL-16, PNL-24).</summary>
public sealed class ResultadoDeTrasladoVista : ModeloBaseDePagina
{
    public required string RutaDeLaLista { get; init; }

    public required ResultadoDeAccionDeTraslado Resultado { get; init; }

    public required FormularioDeAccion Enviado { get; init; }
}
