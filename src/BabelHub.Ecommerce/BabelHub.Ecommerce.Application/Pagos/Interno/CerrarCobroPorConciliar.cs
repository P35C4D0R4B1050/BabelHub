using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pagos;

namespace BabelHub.Ecommerce.Application.Pagos.Interno;

/// <summary>
/// Cierra un cobro «por conciliar» (T58; PAG-67, D29): <b>solo la administración central</b>, con un motivo de lista cerrada, auditado en la misma transacción (si no se puede auditar, no se aplica) y bajo el bloqueo de la intención,
/// que deja de estar con cobro. Repetirlo, o cerrar lo que no está por conciliar, se rechaza sin cambios. No hay plazo automático: nada lo cierra solo.
/// </summary>
internal sealed class CerrarCobroPorConciliar(AutorizadorDePagos autorizador, IRepositorioDePagos repositorio, IUnidadDeTrabajo unidad, BloqueoDeIntenciones bloqueo, IAuditoria auditoria, IReloj reloj)
    : ICasoDeUso<EntradaDeCerrarCobroPorConciliar, Guid>
{
    public async Task<Resultado<Guid>> Ejecutar(EntradaDeCerrarCobroPorConciliar entrada, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        if (await autorizador.ExigirAdministracionCentral(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return Resultado<Guid>.Fallo(rechazo);
        }

        if (!Enum.IsDefined(entrada.Motivo) || entrada.IntentoId == Guid.Empty)
        {
            return FallosDePagos.De<Guid>(CategoriaDeError.Validacion, ClavesDePagos.ValidacionFallida, [new ErrorDeCampo(entrada.IntentoId == Guid.Empty ? "intentoId" : "motivo", "invalido")]);
        }

        var actor = autorizador.CuentaId!.Value;
        var motivo = entrada.Motivo switch
        {
            MotivoDeCierreDelCobro.Reembolsado => MotivoDeCierreManual.Reembolsado,
            MotivoDeCierreDelCobro.ReembolsoImposible => MotivoDeCierreManual.ReembolsoImposible,
            _ => MotivoDeCierreManual.ConciliadoConElPanel,
        };
        return await unidad.Ejecutar(
            async token =>
            {
                var sinBloqueo = await repositorio.ObtenerIntento(entrada.IntentoId, token).ConfigureAwait(false);
                if (sinBloqueo is null)
                {
                    return FallosDePagos.De<Guid>(CategoriaDeError.NoEncontrado, ClavesDePagos.NoEncontrado);
                }

                var (intencion, _) = await bloqueo.Bloquear(sinBloqueo.IntencionId, token).ConfigureAwait(false);
                var intento = await repositorio.ObtenerIntento(entrada.IntentoId, token).ConfigureAwait(false);
                if (intencion is null || intento is null)
                {
                    return FallosDePagos.De<Guid>(CategoriaDeError.NoEncontrado, ClavesDePagos.NoEncontrado);
                }

                if (!intento.CerrarManualmente(motivo, actor, reloj.Ahora))
                {
                    return FallosDePagos.De<Guid>(CategoriaDeError.Conflicto, ClavesDePagos.CobroNoPorConciliar);
                }

                // Solo se suelta la intención si ningún otro intento está en curso: un cobro tardío que se cierra no puede soltar el checkout de un reintento que se está pagando.
                if (intencion.Estado == EstadoDeIntencion.ConCobro && await repositorio.ObtenerIntentoActivo(intencion.Id, token).ConfigureAwait(false) is null)
                {
                    intencion.ResolverIntentoSinCobro(reloj.Ahora);
                    await repositorio.GuardarIntencion(intencion, token).ConfigureAwait(false);

                    // El cobro ya no está en curso: Carrito suelta el checkout (el mismo aviso de un rechazo, sin el correo de «rechazado»).
                    await repositorio.AgregarAvisoACarrito(AvisoACarrito.Crear(intencion.Id, intento.Id, TransicionDeAviso.Rechazado, retenido: false, reloj.Ahora), token).ConfigureAwait(false);
                }

                await repositorio.GuardarIntento(intento, token).ConfigureAwait(false);
                await ResolucionesDeCobros.Auditar(auditoria, intento, "cerrado_manual", TextosDeCierre.A(motivo), null, token).ConfigureAwait(false);
                return Resultado<Guid>.Exito(intento.Id);
            },
            cancelacion).ConfigureAwait(false);
    }
}

internal static class TextosDeCierre
{
    public static string A(MotivoDeCierreManual motivo) => motivo switch
    {
        MotivoDeCierreManual.Reembolsado => "reembolsado",
        MotivoDeCierreManual.ReembolsoImposible => "reembolso_imposible",
        _ => "conciliado_con_el_panel",
    };
}
