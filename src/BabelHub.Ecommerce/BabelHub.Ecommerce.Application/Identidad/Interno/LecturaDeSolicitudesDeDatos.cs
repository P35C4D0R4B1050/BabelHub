using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Identidad;
using TipoDelContrato = BabelHub.Ecommerce.Application.Identidad.TipoDeSolicitudDeDatos;

namespace BabelHub.Ecommerce.Application.Identidad.Interno;

/// <summary>
/// La lectura de una solicitud sobre datos para otro módulo (<c>ecommerce-comprobantes</c> plan §4, CPB-31): cuenta, tipo y estado, sin textos ni datos personales. No autoriza ni audita: lo hace quien la llama.
/// </summary>
internal sealed class LecturaDeSolicitudesDeDatos(IRepositorioDeSolicitudesDeDatos solicitudes) : ILecturaDeSolicitudesDeDatos
{
    public async Task<Resultado<SolicitudDeDatosDeUnaCuenta>> Leer(Guid solicitudId, CancellationToken cancelacion = default)
    {
        try
        {
            return await solicitudes.Obtener(solicitudId, cancelacion: cancelacion).ConfigureAwait(false) is { } solicitud
                ? Resultado<SolicitudDeDatosDeUnaCuenta>.Exito(new SolicitudDeDatosDeUnaCuenta(
                    solicitud.Id, solicitud.UsuarioId, (TipoDelContrato)solicitud.Tipo, AtencionDeSolicitudesDeDatos.ClaveDelEstado(solicitud.Estado), !solicitud.EstaCerrada))
                : Resultado<SolicitudDeDatosDeUnaCuenta>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoEncontrado, "no-encontrado"));
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return Resultado<SolicitudDeDatosDeUnaCuenta>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "servicio-no-disponible"));
        }
    }
}
