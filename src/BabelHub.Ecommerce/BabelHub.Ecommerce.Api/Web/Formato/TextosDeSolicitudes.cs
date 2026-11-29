using BabelHub.Ecommerce.Application.Identidad;

namespace BabelHub.Ecommerce.Api.Web.Formato;

/// <summary>El tipo y el estado de una solicitud sobre datos personales en palabras (Ley N.° 29733; hallazgo del 2026-11-28: la administración veía <c>Rectificacion</c> o <c>en-atencion</c>). Un estado desconocido se muestra tal cual.</summary>
public static class TextosDeSolicitudes
{
    public static string Tipo(TipoDeSolicitudDeDatos tipo) => tipo switch
    {
        TipoDeSolicitudDeDatos.Acceso => "Acceso",
        TipoDeSolicitudDeDatos.Rectificacion => "Rectificación",
        TipoDeSolicitudDeDatos.Cancelacion => "Cancelación",
        TipoDeSolicitudDeDatos.Oposicion => "Oposición",
        _ => tipo.ToString(),
    };

    /// <summary>El filtro por tipo de una lista de solicitudes: la clave de la dirección, su texto y el tipo.</summary>
    public static readonly IReadOnlyList<(string Clave, string Texto, TipoDeSolicitudDeDatos Tipo)> TiposDelFiltro =
    [
        .. Enum.GetValues<TipoDeSolicitudDeDatos>().Select(t => (t.ToString().ToLowerInvariant(), Tipo(t), t)),
    ];

    /// <summary>El filtro por estado: la clave es la misma con la que Identidad nombra cada estado.</summary>
    public static readonly IReadOnlyList<(string Clave, string Texto)> EstadosDelFiltro =
    [
        .. new[] { "recibida", "en-atencion", "atendida", "rechazada" }.Select(e => (e, Estado(e))),
    ];

    public static string Estado(string estado) => estado switch
    {
        "recibida" => "Recibida",
        "en-atencion" => "En atención",
        "atendida" => "Atendida",
        "rechazada" => "Rechazada",
        _ => estado,
    };
}
