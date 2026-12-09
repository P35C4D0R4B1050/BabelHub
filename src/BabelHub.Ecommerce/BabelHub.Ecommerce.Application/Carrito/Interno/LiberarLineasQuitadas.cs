using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Carrito;

namespace BabelHub.Ecommerce.Application.Carrito.Interno;

/// <summary>Cómo terminó <see cref="LiberadorDeLineasQuitadas.Procesar"/> para una cuenta.</summary>
internal enum DesenlaceDeLiberarLineas
{
    /// <summary>No había nada que liberar (sin checkout, sin reserva o sin líneas que salieran del carrito).</summary>
    NadaQueLiberar,

    /// <summary>Se liberó (o ya estaba liberado) lo que salió del carrito.</summary>
    Liberadas,

    /// <summary>El Inventario informó que el pedido ya está confirmado: no se libera ni se reintenta (CAR-66).</summary>
    PedidoConfirmado,

    /// <summary>Pagos o el Inventario no respondieron, o Pagos informó un cobro vivo: no se liberó nada y queda para el trabajo (CAR-63).</summary>
    SinRespuesta,
}

/// <summary>
/// Lo que sale del carrito se libera al instante (CAR-62, CAR-63, CAR-65, CAR-66; D24; AC-CAR-53 a AC-CAR-58). Se llama <b>después de confirmar</b> la edición (D19) y <b>nunca la rompe</b>: lo que falla lo reintenta
/// <see cref="LiberarLineasQuitadas"/>. Todo lo que se libera exige antes una <b>respuesta positiva de Pagos</b> (sin un cobro vivo): <c>Cancelar</c> si ninguna línea reservada sigue en el carrito (aborta como D21 y libera toda la reserva)
/// o <c>Reabrir</c> como sondeo si queda alguna (libera solo las líneas que salieron, con <c>lineaIds</c>). Lo pendiente se deduce de lo que hay (las líneas del checkout frente a las del carrito): no se guarda nada nuevo.
/// </summary>
internal sealed class LiberadorDeLineasQuitadas(ServiciosDelCheckout servicios)
{
    /// <summary>El plazo que se le da a la liberación dentro de la solicitud de la persona: es opcional para ella, y lo que no alcance lo reintenta el trabajo.</summary>
    public static readonly TimeSpan PlazoEnLaSolicitud = TimeSpan.FromSeconds(3);

    /// <summary><see cref="Procesar"/> con el plazo corto de la solicitud y sin dejar escapar ninguna falla: la edición del carrito nunca depende de esto (CAR-63).</summary>
    public async Task ProcesarSinFallar(Guid cuentaId, CancellationToken cancelacion = default)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelacion);
        limite.CancelAfter(PlazoEnLaSolicitud);
        try
        {
            await Procesar(cuentaId, limite.Token).ConfigureAwait(false);
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            // Una falla o el plazo agotado: queda para el trabajo, que la reintenta cada minuto.
        }
    }

    public async Task<DesenlaceDeLiberarLineas> Procesar(Guid cuentaId, CancellationToken cancelacion = default)
    {
        var carrito = servicios.Carrito;
        var checkout = await carrito.Checkouts.ObtenerVivoDeCuenta(cuentaId, conBloqueo: false, cancelacion).ConfigureAwait(false);
        if (checkout is null)
        {
            return DesenlaceDeLiberarLineas.NadaQueLiberar;
        }

        // Una liberación completa ya anotada (un aborto, el vaciado): la de D21.
        if (checkout.ReservaALiberarDesde is not null && checkout.PedidoALiberar is { } aLiberar)
        {
            var completa = Traducir(await new LiberadorDeReservas(servicios).Liberar(aLiberar, cancelacion).ConfigureAwait(false));
            if (completa != DesenlaceDeLiberarLineas.Liberadas)
            {
                return completa;
            }

            // Con la anotación atendida, el pedido nuevo (si ya lo hay) puede tener líneas quitadas: se sigue con lo vivo.
            checkout = await carrito.Checkouts.ObtenerVivoDeCuenta(cuentaId, conBloqueo: false, cancelacion).ConfigureAwait(false);
            if (checkout is null)
            {
                return DesenlaceDeLiberarLineas.Liberadas;
            }
        }

        if (checkout.Estado != EstadoDelCheckout.EnEdicion || checkout.PedidoId is not { } pedido)
        {
            return DesenlaceDeLiberarLineas.NadaQueLiberar;
        }

        var delCarrito = await carrito.Carritos.ObtenerDeCuenta(cuentaId, conBloqueo: false, cancelacion).ConfigureAwait(false);
        if (delCarrito is null)
        {
            return DesenlaceDeLiberarLineas.NadaQueLiberar;
        }

        var salieron = checkout.LineasQueSalieronDelCarrito(delCarrito, carrito.Reloj.Ahora);
        if (salieron.Count == 0)
        {
            return DesenlaceDeLiberarLineas.NadaQueLiberar;
        }

        var quedaAlgunaReservada = checkout.Lineas.Any(l => !l.EsDigital && !salieron.Contains(l.LineaId));
        return quedaAlgunaReservada
            ? await LiberarLasQueSalieron(cuentaId, checkout, pedido, salieron, cancelacion).ConfigureAwait(false)
            : await LiberarTodo(cuentaId, checkout, pedido, cancelacion).ConfigureAwait(false);
    }

    /// <summary>Pagos responde antes de liberar: con <c>NoCancelable</c> hay un cobro vivo y sin respuesta no se sabe; en los dos casos no se libera nada.</summary>
    private async Task<bool> PagosSinCobroVivo(Guid cuentaId, Guid pedido, bool cancelar, CancellationToken cancelacion)
    {
        try
        {
            var pagos = servicios.Carrito.Edicion.Pagos;
            return cancelar
                ? await pagos.Cancelar(cuentaId, pedido, cancelacion).ConfigureAwait(false) != ResultadoDeCancelarIntencion.NoCancelable
                : await pagos.Reabrir(cuentaId, pedido, cancelacion).ConfigureAwait(false) != ResultadoDeReabrirIntencion.NoCancelable;
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>Ninguna línea reservada sigue en el carrito (CAR-65): cancela la intención, aborta como D21 en una transacción corta y libera toda la reserva después de confirmar.</summary>
    private async Task<DesenlaceDeLiberarLineas> LiberarTodo(Guid cuentaId, Checkout leido, Guid pedido, CancellationToken cancelacion)
    {
        if (!await PagosSinCobroVivo(cuentaId, pedido, cancelar: true, cancelacion).ConfigureAwait(false))
        {
            return DesenlaceDeLiberarLineas.SinRespuesta;
        }

        var carrito = servicios.Carrito;
        var generacion = leido.GeneracionDeReserva;
        var abortado = await carrito.Unidad.Ejecutar(
            async token =>
            {
                var ahora = carrito.Reloj.Ahora;
                var checkout = await carrito.Checkouts.ObtenerVivoDeCuenta(cuentaId, conBloqueo: true, token).ConfigureAwait(false);
                var delCarrito = await carrito.Carritos.ObtenerDeCuenta(cuentaId, conBloqueo: true, token).ConfigureAwait(false);
                if (checkout is null || delCarrito is null || checkout.Id != leido.Id)
                {
                    return false;
                }

                var efecto = checkout.AbortarPasoAlPago(EstadoDelCheckout.EnEdicion, pedido, generacion, delCarrito, ahora);
                if (efecto.Efecto != EfectoDeTransicion.Aplicada)
                {
                    return false;
                }

                await carrito.Checkouts.Guardar(checkout, token).ConfigureAwait(false);
                if (efecto.Retiradas.Count > 0)
                {
                    await carrito.Carritos.Guardar(delCarrito, token).ConfigureAwait(false);
                    await carrito.Carritos.AgregarAvisos(cuentaId, carrito.AvisosDeRetiro(efecto.Retiradas, new Dictionary<Guid, EdicionConsultada>(), ahora), token).ConfigureAwait(false);
                }

                await carrito.Auditoria.CheckoutTerminado("vaciado", token).ConfigureAwait(false);
                return true;
            },
            cancelacion).ConfigureAwait(false);

        return abortado
            ? Traducir(await new LiberadorDeReservas(servicios).Liberar(pedido, cancelacion).ConfigureAwait(false))
            : DesenlaceDeLiberarLineas.NadaQueLiberar;
    }

    /// <summary>Queda alguna línea reservada: libera solo las que salieron y las quita del checkout, para no volver a llamar.</summary>
    private async Task<DesenlaceDeLiberarLineas> LiberarLasQueSalieron(Guid cuentaId, Checkout leido, Guid pedido, IReadOnlyList<Guid> salieron, CancellationToken cancelacion)
    {
        if (!await PagosSinCobroVivo(cuentaId, pedido, cancelar: false, cancelacion).ConfigureAwait(false))
        {
            return DesenlaceDeLiberarLineas.SinRespuesta;
        }

        var terminadas = new List<Guid>();
        var confirmado = false;
        var sinRespuesta = false;
        var sinPendientes = false;
        var primera = await Llamar(pedido, salieron, cancelacion).ConfigureAwait(false);
        if (primera == ResultadoDeLiberar.NoExistia && salieron.Count > 1)
        {
            // Una que nunca se reservó no impide liberar las demás: línea por línea.
            foreach (var linea in salieron)
            {
                switch (await Llamar(pedido, [linea], cancelacion).ConfigureAwait(false))
                {
                    case ResultadoDeLiberar.Liberada or ResultadoDeLiberar.NoExistia:
                        terminadas.Add(linea);
                        break;
                    case ResultadoDeLiberar.LiberadaSinPendientes:
                        terminadas.Add(linea);
                        sinPendientes = true;
                        break;
                    case ResultadoDeLiberar.PedidoConfirmado:
                        terminadas.Add(linea);
                        confirmado = true;
                        break;
                    default:
                        sinRespuesta = true;
                        break;
                }
            }
        }
        else
        {
            switch (primera)
            {
                case ResultadoDeLiberar.Liberada or ResultadoDeLiberar.NoExistia:
                    terminadas.AddRange(salieron);
                    break;
                case ResultadoDeLiberar.LiberadaSinPendientes:
                    terminadas.AddRange(salieron);
                    sinPendientes = true;
                    break;
                case ResultadoDeLiberar.PedidoConfirmado:
                    terminadas.AddRange(salieron);
                    confirmado = true;
                    break;
                default:
                    sinRespuesta = true;
                    break;
            }
        }

        if (confirmado)
        {
            await AvisarPedidoConfirmado(cancelacion).ConfigureAwait(false);
        }

        if (sinPendientes && !confirmado && !sinRespuesta)
        {
            // A la reserva no le queda nada: es el vaciado de CAR-65. Las líneas no se quitan antes de que el aborto se confirme, para que el trabajo pueda repetirlo (liberar otra vez no cambia nada).
            return await LiberarTodo(cuentaId, leido, pedido, cancelacion).ConfigureAwait(false);
        }

        if (terminadas.Count > 0)
        {
            var carrito = servicios.Carrito;
            await carrito.Unidad.Ejecutar(
                async token =>
                {
                    var checkout = await carrito.Checkouts.ObtenerVivoDeCuenta(cuentaId, conBloqueo: true, token).ConfigureAwait(false);
                    if (checkout is not null && checkout.Id == leido.Id && checkout.QuitarLineasLiberadas(pedido, terminadas))
                    {
                        await carrito.Checkouts.Guardar(checkout, token).ConfigureAwait(false);
                    }

                    return true;
                },
                cancelacion).ConfigureAwait(false);
        }

        return confirmado ? DesenlaceDeLiberarLineas.PedidoConfirmado : sinRespuesta ? DesenlaceDeLiberarLineas.SinRespuesta : DesenlaceDeLiberarLineas.Liberadas;
    }

    private async Task<ResultadoDeLiberar> Llamar(Guid pedido, IReadOnlyCollection<Guid> lineas, CancellationToken cancelacion)
    {
        try
        {
            return await servicios.Inventario.LiberarLineas(pedido, lineas, cancelacion).ConfigureAwait(false);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return ResultadoDeLiberar.NoSePudo;
        }
    }

    /// <summary>La alerta técnica de un pedido confirmado lleva solo su motivo: ningún dato del cliente (CAR-66, SEG-10). Una falla del canal nunca interrumpe nada.</summary>
    private async Task AvisarPedidoConfirmado(CancellationToken cancelacion)
    {
        try
        {
            await servicios.Alertas.Publicar(TipoDeAlertaDelCarrito.LiberacionDeUnPedidoConfirmado, 1, cancelacion).ConfigureAwait(false);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            // Una falla del canal de alertas nunca interrumpe el caso de uso.
        }
    }

    private static DesenlaceDeLiberarLineas Traducir(ResultadoDeLiberar resultado) => resultado switch
    {
        ResultadoDeLiberar.Liberada or ResultadoDeLiberar.LiberadaSinPendientes or ResultadoDeLiberar.NoExistia => DesenlaceDeLiberarLineas.Liberadas,
        ResultadoDeLiberar.PedidoConfirmado => DesenlaceDeLiberarLineas.PedidoConfirmado,
        _ => DesenlaceDeLiberarLineas.SinRespuesta,
    };
}

public sealed record LiberarLineasQuitadasEntrada;

/// <summary>
/// <c>LiberarLineasQuitadas</c> (CAR-63; D24; trabajo de fondo como «sistema», cada minuto): reintenta lo que no se logró liberar al quitar líneas del carrito. Cada cuenta sigue las reglas de <see cref="LiberadorDeLineasQuitadas"/> (Pagos
/// responde antes de cada liberación) y <b>el lote se corta tras 3 fallos seguidos</b> del Inventario o de Pagos: con una dependencia caída no se hacen cientos de llamadas que agoten su plazo, y una cuenta que falla sola no frena a las demás.
/// </summary>
internal sealed class LiberarLineasQuitadas(ServiciosDelCheckout servicios) : ICasoDeUso<LiberarLineasQuitadasEntrada, ResumenDeLiberaciones>
{
    public const int MaximoPorCorrida = 200;

    /// <summary>Tras tantos fallos seguidos (el Inventario o Pagos caídos) se corta el lote; un fallo suelto de una cuenta no frena a las demás.</summary>
    public const int FallosSeguidosParaCortar = 3;

    public async Task<Resultado<ResumenDeLiberaciones>> Ejecutar(LiberarLineasQuitadasEntrada entrada, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        var carrito = servicios.Carrito;
        if (await carrito.Autorizador.ExigirSistema(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return Resultado<ResumenDeLiberaciones>.Fallo(rechazo);
        }

        var cuentas = await carrito.Checkouts.CuentasConLineasPorLiberar(carrito.Reloj.Ahora, MaximoPorCorrida, cancelacion).ConfigureAwait(false);
        var liberador = new LiberadorDeLineasQuitadas(servicios);
        int liberadas = 0, confirmadas = 0, sinRespuesta = 0, seguidos = 0;
        foreach (var cuenta in cuentas)
        {
            DesenlaceDeLiberarLineas desenlace;
            try
            {
                desenlace = await liberador.Procesar(cuenta, cancelacion).ConfigureAwait(false);
            }
            catch (Exception excepcion) when (excepcion is not OperationCanceledException)
            {
                // La falla de una cuenta (la base o la auditoría) no corta el lote: cuenta como las demás sin respuesta, sin registrar la cuenta ni el pedido.
                desenlace = DesenlaceDeLiberarLineas.SinRespuesta;
            }

            if (desenlace == DesenlaceDeLiberarLineas.SinRespuesta)
            {
                sinRespuesta++;
                if (++seguidos >= FallosSeguidosParaCortar)
                {
                    break;
                }

                continue;
            }

            seguidos = 0;

            if (desenlace == DesenlaceDeLiberarLineas.PedidoConfirmado)
            {
                confirmadas++;
            }
            else if (desenlace == DesenlaceDeLiberarLineas.Liberadas)
            {
                liberadas++;
            }
        }

        return Resultado<ResumenDeLiberaciones>.Exito(new ResumenDeLiberaciones(cuentas.Count, liberadas, confirmadas, sinRespuesta));
    }
}
