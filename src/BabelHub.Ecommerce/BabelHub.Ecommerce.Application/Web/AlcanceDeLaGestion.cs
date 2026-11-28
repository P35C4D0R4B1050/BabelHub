using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web;

/// <summary>La familia de pantallas de gestión cuyo alcance se pregunta.</summary>
public enum PantallaDeGestion
{
    Resumen,
    InventarioYAjustes,
    TrasladosDeSucursal,
    TrasladosDeLaRed,
}

/// <summary>
/// Quién puede ver una pantalla de gestión, <b>sin consultar nada</b> (web-paneles-de-gestion PNL-03). La Presentación lo pregunta antes de responder que una consulta o un formulario están mal: pedir lo ajeno con un dato de más sigue siendo un
/// acceso denegado, anotado una vez. Las pantallas de la administración no lo necesitan: su área ya solo la abre la administración central.
/// </summary>
public interface IAlcanceDeGestion
{
    /// <summary><see langword="null"/> si puede; si no, el error (sin permiso, sin sesión o sucursal que no existe) con su evento ya registrado. <paramref name="destino"/> es el que trae una solicitud de traslado.</summary>
    Task<ErrorDeAplicacion?> Comprobar(PantallaDeGestion pantalla, string? codigoDeSucursal = null, string? destino = null, CancellationToken cancelacion = default);
}
