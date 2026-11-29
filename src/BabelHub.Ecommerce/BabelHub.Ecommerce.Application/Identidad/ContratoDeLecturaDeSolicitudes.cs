using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Identidad;

/// <summary>Lo que otro módulo necesita saber de una solicitud sobre datos: de qué cuenta es, su tipo, su estado (el mismo valor que muestran las listas) y si sigue abierta (recibida o en atención). Sin textos ni datos personales.</summary>
public sealed record SolicitudDeDatosDeUnaCuenta(Guid SolicitudId, Guid CuentaId, TipoDeSolicitudDeDatos Tipo, string Estado, bool Abierta);

/// <summary>
/// La lectura de una solicitud sobre datos para <c>Pedidos</c> (<c>ecommerce-comprobantes</c> plan §4, CPB-31). <b>No autoriza ni audita</b>: quien la llama comprueba antes que actúe la administración central y deja su propio registro.
/// Una solicitud inexistente es «no encontrada».
/// </summary>
public interface ILecturaDeSolicitudesDeDatos
{
    Task<Resultado<SolicitudDeDatosDeUnaCuenta>> Leer(Guid solicitudId, CancellationToken cancelacion = default);
}
