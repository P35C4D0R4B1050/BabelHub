using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Web;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>
/// Carga la sesión de la cookie (WEB-27, WEB-28, WEB-31, T06): valida la forma antes de tocar la base, rechaza un identificador cerrado o de otro host, vence por
/// inactividad o por tope absoluto (cerrando, revocando la renovación y borrando los secretos), y solo una acción de la persona renueva la actividad, como máximo
/// una vez por minuto. Una consulta automática nunca renueva ni revive una sesión.
/// </summary>
internal sealed class CargarSesionWeb(ServiciosDeSesion comun, IUnidadDeTrabajo unidad)
{
    public async Task<ResultadoDeCarga> Ejecutar(string? valorDeLaCookie, HostWeb host, OrigenDeLaAccion origen, CancellationToken cancelacion)
    {
        if (!ValorDeCookieDeSesion.TieneFormaValida(valorDeLaCookie))
        {
            return new ResultadoDeCarga(EstadoDeCarga.Inexistente, null);
        }

        var fila = await comun.Sesiones.Cargar(ValorDeCookieDeSesion.Hash(valorDeLaCookie!), cancelacion).ConfigureAwait(false);
        if (fila is null)
        {
            return new ResultadoDeCarga(EstadoDeCarga.Inexistente, null);
        }

        var sesion = fila.Sesion;
        if (sesion.Host != AreasDeInterfaz.Aplicar(host))
        {
            await comun.Seguridad.AccesoDenegado(MotivoDeDenegacionWeb.SesionDeOtroHost, sesion.UsuarioId, cancelacion).ConfigureAwait(false);
            return new ResultadoDeCarga(EstadoDeCarga.OtroHost, null);
        }

        if (sesion.Estado != EstadoDeSesion.Abierta)
        {
            // Un vencimiento o un rechazo reciente sigue informándose como recuperable: quien lo detectó pudo ser una consulta automática (una sugerencia) y el envío que viene después todavía conserva lo escrito (WEB-25).
            var conBorrador = sesion.MotivoDeCierre is { } motivo && motivo.ConservaElBorrador()
                && sesion.CerradaEn is { } cerradaEn && comun.Reloj.Ahora - cerradaEn < PoliticaDeBorradores.Vigencia;

            // Un identificador cerrado o vencido nunca vuelve a usarse (WEB-28): se rechaza y queda un evento, salvo la consulta automática de una sesión recién cerrada, que la página repite sola.
            if (!conBorrador || origen != OrigenDeLaAccion.ConsultaAutomatica)
            {
                await comun.Seguridad.AccesoDenegado(MotivoDeDenegacionWeb.IdentificadorDeSesionCerrado, sesion.UsuarioId, cancelacion).ConfigureAwait(false);
            }

            return new ResultadoDeCarga(conBorrador ? EstadoDeCarga.CerradaConBorrador : EstadoDeCarga.Cerrada, null);
        }

        var ahora = comun.Reloj.Ahora;
        var evaluacion = sesion.Evaluar(ahora);
        if (evaluacion is EvaluacionDeSesion.VencidaPorInactividad or EvaluacionDeSesion.VencidaPorTopeAbsoluto)
        {
            var tope = evaluacion == EvaluacionDeSesion.VencidaPorTopeAbsoluto;
            // Bajo la transacción y el bloqueo de la fila: si otra solicitud la cerró o renovó, se respeta.
            await unidad.Ejecutar(
                async ct =>
                {
                    var bloqueada = await comun.Sesiones.CargarParaRenovar(sesion.Id, ct).ConfigureAwait(false) ?? fila;
                    if (bloqueada.Sesion.Estado == EstadoDeSesion.Abierta)
                    {
                        await comun.CerrarYRevocar(bloqueada, tope ? MotivoDeCierre.VencidaPorTopeAbsoluto : MotivoDeCierre.VencidaPorInactividad, ct).ConfigureAwait(false);
                        await comun.Sesiones.Guardar(bloqueada, ct).ConfigureAwait(false);
                    }

                    return true;
                },
                cancelacion).ConfigureAwait(false);

            return new ResultadoDeCarga(tope ? EstadoDeCarga.VencidaPorTopeAbsoluto : EstadoDeCarga.VencidaPorInactividad, null);
        }

        // Solo una acción de la persona cuenta (WEB-27); la escritura se limita a una por minuto.
        if (origen == OrigenDeLaAccion.AccionDelUsuario && sesion.RegistrarAccionDelUsuario(ahora))
        {
            // Solo la actividad: nunca la fila completa, que pisaría la credencial que otra solicitud acaba de rotar.
            await comun.Sesiones.ActualizarActividad(sesion.Id, sesion.UltimaActividad, cancelacion).ConfigureAwait(false);
        }

        return new ResultadoDeCarga(EstadoDeCarga.Valida, sesion.UsuarioId);
    }
}
