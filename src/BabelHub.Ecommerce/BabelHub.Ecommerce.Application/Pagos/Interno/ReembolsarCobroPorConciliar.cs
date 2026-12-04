using System.Security.Cryptography;
using System.Text;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pagos;

namespace BabelHub.Ecommerce.Application.Pagos.Interno;

/// <summary>
/// Reembolsa un cobro «por conciliar» desde el sistema (PAG-67, AC-PAG-59, plan §12.5a): <b>solo la administración central</b>; pide a la pasarela el reembolso por <b>lo que ella cobró</b> —nunca más— con una clave de idempotencia derivada del intento
/// (<c>conc:&lt;intentoId&gt;</c>), de modo que un doble clic o un reintento no reembolsan dos veces; y <b>solo si la pasarela lo confirma</b> cierra el cobro como reembolsado, auditado en la misma transacción y bajo el bloqueo de la intención. Si la pasarela no puede
/// (sin saldo, pasados 90 días, no soportado) o no responde, el cobro sigue por conciliar y solo admite el cierre manual. La llamada a la pasarela va fuera de toda transacción.
/// </summary>
internal sealed class ReembolsarCobroPorConciliar(
    AutorizadorDePagos autorizador,
    IRepositorioDePagos repositorio,
    IUnidadDeTrabajo unidad,
    BloqueoDeIntenciones bloqueo,
    IPasarelaDePago pasarela,
    IAuditoria auditoria,
    IReloj reloj,
    OpcionesDelCobro opciones) : ICasoDeUso<Guid, Guid>
{
    /// <summary>El motivo que queda en la auditoría: distingue lo que el sistema reembolsó (y la pasarela confirmó) del cierre «reembolsado» que la persona declara a mano (<c>reembolsado</c>).</summary>
    public const string MotivoDeAuditoria = "reembolsado_por_el_sistema";

    /// <summary>La solicitud del reembolso, auditada antes de llamar a la pasarela (resultado <c>pendiente</c>).</summary>
    public const string MotivoDeSolicitud = "reembolso_solicitado";

    /// <summary>La clave natural del reembolso de conciliación: una por intento.</summary>
    public static string ClaveNatural(Guid intentoId) => "conc:" + intentoId.ToString("D");

    /// <summary>El identificador de idempotencia que viaja a la pasarela: determinista por intento, para que repetir el reembolso devuelva el mismo resultado.</summary>
    public static Guid ClaveDeIdempotencia(Guid intentoId) => new(SHA256.HashData(Encoding.UTF8.GetBytes(ClaveNatural(intentoId))).AsSpan(0, 16));

    public async Task<Resultado<Guid>> Ejecutar(Guid intentoId, CancellationToken cancelacion = default)
    {
        if (await autorizador.ExigirAdministracionCentral(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return Resultado<Guid>.Fallo(rechazo);
        }

        if (intentoId == Guid.Empty)
        {
            return FallosDePagos.De<Guid>(CategoriaDeError.Validacion, ClavesDePagos.ValidacionFallida, [new ErrorDeCampo("intentoId", "invalido")]);
        }

        var actor = autorizador.CuentaId!.Value;
        var intento = await unidad.Ejecutar(token => repositorio.ObtenerIntento(intentoId, token), cancelacion).ConfigureAwait(false);
        if (intento is null)
        {
            return FallosDePagos.De<Guid>(CategoriaDeError.NoEncontrado, ClavesDePagos.NoEncontrado);
        }

        // Un doble clic que llega cuando el primero ya reembolsó y cerró: el mismo resultado, sin pedir otro reembolso.
        if (intento is { Estado: EstadoDeIntento.CerradoManualmente, MotivoDeCierre: MotivoDeCierreManual.Reembolsado })
        {
            return Resultado<Guid>.Exito(intento.Id);
        }

        if (intento.Estado != EstadoDeIntento.PorConciliar || intento.OrdenDeLaPasarela is not { Length: > 0 } orden || intento.ImporteCobrado is not { } cobrado)
        {
            return FallosDePagos.De<Guid>(CategoriaDeError.Conflicto, ClavesDePagos.CobroNoPorConciliar);
        }

        // AGENTS §4: una operación sensible se audita y, si no se puede auditar, no se hace: la solicitud queda registrada (con su actor) en una transacción corta ANTES de pedir el dinero a la pasarela.
        await unidad.Ejecutar(
            async token =>
            {
                await ResolucionesDeCobros.Auditar(auditoria, intento, "pendiente", MotivoDeSolicitud, null, token).ConfigureAwait(false);
                return 0;
            },
            cancelacion).ConfigureAwait(false);

        ResultadoDeReembolsoEnPasarela respuesta;
        using (var plazo = new CancellationTokenSource(opciones.TiempoDeRespuesta))
        {
            try
            {
                respuesta = await pasarela.Reembolsar(ClaveDeIdempotencia(intento.Id), orden, cobrado, plazo.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancelacion.IsCancellationRequested)
            {
                respuesta = ResultadoDeReembolsoEnPasarela.SinRespuesta;
            }
        }

        if (respuesta.Tipo != TipoDeResultadoDeReembolsoEnPasarela.Aplicado)
        {
            // Sin saldo, pasados 90 días, no soportado o sin respuesta: el cobro sigue por conciliar y la administración lo cierra a mano.
            return respuesta.Tipo == TipoDeResultadoDeReembolsoEnPasarela.SinRespuesta
                ? FallosDePagos.De<Guid>(CategoriaDeError.NoDisponible, ClavesDePagos.ServicioNoDisponible)
                : FallosDePagos.De<Guid>(CategoriaDeError.Conflicto, ClavesDePagos.ReembolsoDelCobroImposible);
        }

        return await unidad.Ejecutar(
            async token =>
            {
                var (intencion, _) = await bloqueo.Bloquear(intento.IntencionId, token).ConfigureAwait(false);
                var actual = await repositorio.ObtenerIntento(intentoId, token).ConfigureAwait(false);
                if (intencion is null || actual is null)
                {
                    return FallosDePagos.De<Guid>(CategoriaDeError.NoEncontrado, ClavesDePagos.NoEncontrado);
                }

                if (actual is { Estado: EstadoDeIntento.CerradoManualmente, MotivoDeCierre: MotivoDeCierreManual.Reembolsado })
                {
                    return Resultado<Guid>.Exito(actual.Id);
                }

                if (!actual.CerrarManualmente(MotivoDeCierreManual.Reembolsado, actor, reloj.Ahora))
                {
                    return FallosDePagos.De<Guid>(CategoriaDeError.Conflicto, ClavesDePagos.CobroNoPorConciliar);
                }

                // Solo se suelta la intención si ningún otro intento está en curso: un cobro tardío que se cierra no puede soltar el checkout de un reintento que se está pagando.
                if (intencion.Estado == EstadoDeIntencion.ConCobro && await repositorio.ObtenerIntentoActivo(intencion.Id, token).ConfigureAwait(false) is null)
                {
                    intencion.ResolverIntentoSinCobro(reloj.Ahora);
                    await repositorio.GuardarIntencion(intencion, token).ConfigureAwait(false);

                    // El cobro ya no está en curso: Carrito suelta el checkout (el mismo aviso de un rechazo, sin el correo de «rechazado»).
                    await repositorio.AgregarAvisoACarrito(AvisoACarrito.Crear(intencion.Id, actual.Id, TransicionDeAviso.Rechazado, retenido: false, reloj.Ahora), token).ConfigureAwait(false);
                }

                await repositorio.GuardarIntento(actual, token).ConfigureAwait(false);
                await ResolucionesDeCobros.Auditar(auditoria, actual, "cerrado_manual", MotivoDeAuditoria, null, token).ConfigureAwait(false);
                return Resultado<Guid>.Exito(actual.Id);
            },
            cancelacion).ConfigureAwait(false);
    }
}
