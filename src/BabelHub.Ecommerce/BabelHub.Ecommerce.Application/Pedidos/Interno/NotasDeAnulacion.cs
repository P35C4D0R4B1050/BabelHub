using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.Application.Pedidos.Interno;

/// <summary>Lo que dejó una pasada: notas emitidas y reembolsos que siguen sin la suya.</summary>
public sealed record ResultadoDeLasNotas(int Emitidas, int Pendientes);

/// <summary>
/// El trabajo de las notas de anulación (<c>ecommerce-comprobantes</c> T06; CPB-19, CPB-26; D03), como actor «sistema»: recorre <b>todos</b> los reembolsos completados de lo comprado por páginas de identificador, sin marca de tiempo, descarta los que ya
/// tienen nota y los de pedidos sin comprobante, anota el resto como pendientes y emite cada uno en su propia transacción —bloquea el comprobante, comprueba que las notas no sumen más que él, copia lo que conserve, numera, guarda y audita—, de modo que
/// una falla no toca el reembolso, no consume número y se reintenta en la pasada siguiente. Pasadas 24 horas desde que se completó un reembolso sin nota, publica una alerta técnica.
/// </summary>
internal sealed class EmitirNotasDeAnulacion(
    AutorizadorDePedidos autorizador,
    IRepositorioDePedidos pedidos,
    IRepositorioDeDocumentos documentos,
    IReembolsosCompletados reembolsos,
    IUnidadDeTrabajo unidad,
    IGeneradorDeCodigosDeVerificacion codigos,
    IEmisorDeLosComprobantes emisor,
    IAuditoria auditoria,
    IPublicadorDeAlertasTecnicas alertas,
    IReloj reloj)
{
    public const string AlertaPendiente = "nota-de-anulacion-pendiente";

    public static readonly TimeSpan PendienteDurante = TimeSpan.FromHours(24);

    public async Task<Resultado<ResultadoDeLasNotas>> Emitir(CancellationToken cancelacion = default)
    {
        if (await autorizador.ExigirSistema(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return Resultado<ResultadoDeLasNotas>.Fallo(rechazo);
        }

        int emitidas = 0, pendientes = 0;
        var completa = true;
        try
        {
            Guid? despuesDe = null;
            do
            {
                var pagina = await reembolsos.Listar(despuesDe, IReembolsosCompletados.TamanoMaximoDePagina, cancelacion).ConfigureAwait(false);
                if (!pagina.EsExito)
                {
                    completa = false;
                    break;
                }

                foreach (var reembolso in await SinNota(pagina.Valor.Reembolsos, cancelacion).ConfigureAwait(false))
                {
                    switch (await IntentarEmitir(reembolso, cancelacion).ConfigureAwait(false))
                    {
                        case true:
                            emitidas++;
                            break;
                        case false:
                            pendientes++;
                            break;
                    }
                }

                despuesDe = pagina.Valor.Siguiente;
            }
            while (despuesDe is not null);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            completa = false;
        }

        await AlertarLasAtrasadas(cancelacion).ConfigureAwait(false);
        return completa
            ? Resultado<ResultadoDeLasNotas>.Exito(new ResultadoDeLasNotas(emitidas, pendientes))
            : Resultado<ResultadoDeLasNotas>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, ClavesDePedidos.ServicioNoDisponible));
    }

    /// <summary>De una página, los reembolsos de pedidos con comprobante que aún no tienen nota. De los que ya la tienen se quita la anotación que pudiera quedar.</summary>
    private async Task<IReadOnlyList<ReembolsoDeLoComprado>> SinNota(IReadOnlyList<ReembolsoDeLoComprado> pagina, CancellationToken cancelacion)
    {
        if (pagina.Count == 0)
        {
            return [];
        }

        var conNota = await documentos.ReembolsosConNota([.. pagina.Select(r => r.ReembolsoId)], cancelacion).ConfigureAwait(false);
        if (conNota.Count > 0)
        {
            // Dos pasadas solapadas pueden dejar anotada una nota que ya se emitió: se quita aquí.
            await documentos.QuitarNotasPendientes([.. conNota], cancelacion).ConfigureAwait(false);
        }

        var sinNota = pagina.Where(r => !conNota.Contains(r.ReembolsoId)).ToList();
        if (sinNota.Count == 0)
        {
            return [];
        }

        var conComprobante = await documentos.PedidosConComprobante([.. sinNota.Select(r => r.PedidoId).Distinct()], cancelacion).ConfigureAwait(false);
        return [.. sinNota.Where(r => conComprobante.Contains(r.PedidoId))];
    }

    /// <summary>Verdadero si emitió, falso si queda pendiente y nulo si otra pasada ya la había emitido.</summary>
    private async Task<bool?> IntentarEmitir(ReembolsoDeLoComprado reembolso, CancellationToken cancelacion)
    {
        try
        {
            // La anotación va aparte: si la emisión falla, la administración la ve pendiente.
            await documentos.AnotarNotaPendiente(new NotaPorEmitir(reembolso.ReembolsoId, reembolso.PedidoId, reembolso.CompletadoEn), cancelacion).ConfigureAwait(false);
            return await unidad.Ejecutar(token => EmitirEnLaTransaccion(reembolso, token), cancelacion).ConfigureAwait(false);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>Verdadero si emitió la nota; nulo si otra pasada ya lo había hecho. Todo lo demás lanza y revierte, así que ningún número se consume.</summary>
    private async Task<bool?> EmitirEnLaTransaccion(ReembolsoDeLoComprado reembolso, CancellationToken cancelacion)
    {
        // El pedido se bloquea antes que el comprobante, en el mismo orden que la cancelación de una cuenta: insertar la nota toca el pedido y al revés se interbloquearían.
        await pedidos.Obtener(reembolso.PedidoId, conBloqueo: true, cancelacion).ConfigureAwait(false);
        var guardados = await documentos.DeUnPedido(reembolso.PedidoId, conBloqueo: true, cancelacion).ConfigureAwait(false);
        var comprobante = guardados.OfType<Comprobante>().Single();
        var notas = guardados.OfType<NotaDeAnulacion>().ToList();
        if (notas.Any(n => n.ReembolsoId == reembolso.ReembolsoId))
        {
            await documentos.QuitarNotasPendientes([reembolso.ReembolsoId], cancelacion).ConfigureAwait(false);
            return null;
        }

        var numero = await documentos.SiguienteNumero(SerieDeDocumento.DeNota(comprobante.Tipo), cancelacion).ConfigureAwait(false);
        var resultado = comprobante.EmitirNota(
            Guid.NewGuid(),
            notas.Sum(n => n.Importes.Total),
            new ReembolsoAAnular(
                reembolso.ReembolsoId, reembolso.PedidoId, [.. reembolso.Lineas.Select(l => new LineaAAnular(l.LineaId, l.Importe))], reembolso.Envio, reembolso.Importe),
            emisor.Actual,
            numero,
            codigos.Siguiente(),
            reloj.Ahora);
        var nota = resultado.Nota ?? throw new InvalidOperationException($"La nota de un reembolso no se puede emitir: {resultado.Rechazo}.");
        await documentos.Agregar(nota, cancelacion).ConfigureAwait(false);
        await documentos.QuitarNotasPendientes([reembolso.ReembolsoId], cancelacion).ConfigureAwait(false);
        await auditoria.Registrar(AuditoriaDeDocumentos.Emision(nota), cancelacion).ConfigureAwait(false);
        return true;
    }

    /// <summary>Una sola alerta por pasada si la pendiente más antigua pasó las 24 horas desde su reembolso.</summary>
    private async Task AlertarLasAtrasadas(CancellationToken cancelacion)
    {
        try
        {
            var antiguas = await documentos.NotasPorEmitir(1, cancelacion).ConfigureAwait(false);
            if (antiguas.Count > 0 && reloj.Ahora - antiguas[0].ReembolsoCompletadoEn >= PendienteDurante)
            {
                await alertas.Publicar(new AlertaTecnica(AlertaPendiente, reloj.Ahora), cancelacion).ConfigureAwait(false);
            }
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            // Una alerta que no se publica nunca interrumpe el trabajo.
        }
    }
}

/// <summary>Las notas que faltan, para la administración central (CPB-26).</summary>
internal sealed class ConsultaDeNotasPendientes(AutorizadorDePedidos autorizador, ControlesDeGestionDePedidos controles, IRepositorioDeDocumentos documentos, IReloj reloj)
{
    public const int Maximo = 200;

    public async Task<Resultado<IReadOnlyList<NotaPendiente>>> Listar(CancellationToken cancelacion = default)
    {
        var quien = await autorizador.ExigirRol(OperacionDePedidos.Administracion, cancelacion).ConfigureAwait(false);
        if (!quien.EsExito)
        {
            return Resultado<IReadOnlyList<NotaPendiente>>.Fallo(quien.Error!);
        }

        if (await controles.LimiteDeConsultas(quien.Valor, cancelacion).ConfigureAwait(false) is { } limite)
        {
            return Resultado<IReadOnlyList<NotaPendiente>>.Fallo(limite);
        }

        try
        {
            var pendientes = await documentos.NotasPorEmitir(Maximo, cancelacion).ConfigureAwait(false);
            var ahora = reloj.Ahora;
            return Resultado<IReadOnlyList<NotaPendiente>>.Exito(
                [.. pendientes.Select(p => new NotaPendiente(p.ReembolsoId, p.PedidoId, p.ReembolsoCompletadoEn, ahora - p.ReembolsoCompletadoEn >= EmitirNotasDeAnulacion.PendienteDurante))]);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return Resultado<IReadOnlyList<NotaPendiente>>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, ClavesDePedidos.ServicioNoDisponible));
        }
    }
}
