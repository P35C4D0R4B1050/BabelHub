using System.Globalization;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.Application.Pedidos.Interno;

/// <summary>Lo que comparten las anonimizaciones de documentos: sobre un pedido con sus documentos bloqueados, y su auditoría.</summary>
internal static class AnonimizacionDeDocumentos
{
    public const string PorCancelacion = "cancelacion";
    public const string PorPlazo = "plazo";

    /// <summary>Anonimiza en memoria los documentos que aún conservan datos y devuelve los que cambiaron; quien llama los guarda.</summary>
    public static List<DocumentoEmitido> Anonimizar(IEnumerable<DocumentoEmitido> documentos, DateTimeOffset ahora) => [.. documentos.Where(d => d.Anonimizar(ahora))];

    /// <summary>La depuración por cancelación o por plazo: solo la causa y la cantidad (CPB-30).</summary>
    public static SolicitudDeRegistro Depuracion(string causa, int cantidad) =>
        new(AccionesAuditables.DocumentosDeCompraDepurados)
        {
            Detalle = new Dictionary<string, string?> { ["causa"] = causa, ["cantidad"] = cantidad.ToString(CultureInfo.InvariantCulture) },
        };

    /// <summary>La anonimización a pedido, con la solicitud que la justificó; al reaplicarla tras restaurar no hay solicitud que citar.</summary>
    public static SolicitudDeRegistro APedido(Comprobante comprobante, int cantidad, Guid? solicitudId = null)
    {
        var detalle = new Dictionary<string, string?> { ["numero"] = comprobante.Numero.ToString(), ["cantidad"] = cantidad.ToString(CultureInfo.InvariantCulture) };
        if (solicitudId is { } solicitud)
        {
            detalle["solicitudId"] = solicitud.ToString("D");
        }

        return new SolicitudDeRegistro(AccionesAuditables.ComprobanteAnonimizado) { ObjetoTipo = "pedido", ObjetoId = comprobante.PedidoId.ToString("D"), Detalle = detalle };
    }

    public static async Task Guardar(IRepositorioDeDocumentos repositorio, IEnumerable<DocumentoEmitido> documentos, CancellationToken cancelacion)
    {
        foreach (var documento in documentos)
        {
            await repositorio.Actualizar(documento, cancelacion).ConfigureAwait(false);
        }
    }

    /// <summary>El identificador de un comprobante en el registro de supresiones: opaco y sin datos personales.</summary>
    public static string IdentificadorOpaco(Comprobante comprobante) => comprobante.Id.ToString("N");
}

/// <summary>Lo que dejó una corrida de la depuración de documentos: cuántos se anonimizaron y si quedan más por hacer.</summary>
public sealed record ResultadoDeLaDepuracionDeDocumentos(int Anonimizados, bool QuedanMas);

/// <summary>
/// La depuración diaria de los datos de los comprobantes (<c>ecommerce-comprobantes</c> T08; CPB-18, CPB-30), como actor «sistema»: a los dos años calendario en hora de Lima desde la emisión de un comprobante, anonimiza su adquirente y su código de
/// cliente y los de sus notas, aunque sean recientes. Una sola transacción con la auditoría de la corrida (conteo, también cero): sin poder auditar o guardar no cambia nada, se reintenta y, pasadas 24 horas sin una corrida con éxito, alerta.
/// </summary>
internal sealed class DepurarComprobantesVencidos(
    AutorizadorDePedidos autorizador,
    IRepositorioDeDocumentos documentos,
    IUnidadDeTrabajo unidad,
    IAuditoria auditoria,
    IPublicadorDeAlertasTecnicas alertas,
    IReloj reloj)
{
    public const int MaximoPorCorrida = 500;

    public const string AlertaSinExito = "depuracion-de-comprobantes-sin-exito";

    public static readonly TimeSpan SinExitoDurante = TimeSpan.FromHours(24);

    public async Task<Resultado<ResultadoDeLaDepuracionDeDocumentos>> Depurar(CancellationToken cancelacion = default)
    {
        if (await autorizador.ExigirSistema(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return Resultado<ResultadoDeLaDepuracionDeDocumentos>.Fallo(rechazo);
        }

        try
        {
            return Resultado<ResultadoDeLaDepuracionDeDocumentos>.Exito(await unidad.Ejecutar(Anonimizar, cancelacion).ConfigureAwait(false));
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            await AlertarSiPasaronLas24Horas(cancelacion).ConfigureAwait(false);
            return Resultado<ResultadoDeLaDepuracionDeDocumentos>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, ClavesDePedidos.ServicioNoDisponible));
        }
    }

    private async Task<ResultadoDeLaDepuracionDeDocumentos> Anonimizar(CancellationToken cancelacion)
    {
        var ahora = reloj.Ahora;
        var hoy = reloj.HoyEnLima;
        var pedidos = await documentos.PedidosConComprobanteVencido(hoy, MaximoPorCorrida, cancelacion).ConfigureAwait(false);
        var cambiados = new List<DocumentoEmitido>();
        foreach (var pedidoId in pedidos)
        {
            var guardados = await documentos.DeUnPedido(pedidoId, conBloqueo: true, cancelacion).ConfigureAwait(false);
            // El vencimiento se vuelve a comprobar con la regla del Dominio: un filtro más amplio del adaptador nunca anonimiza antes de tiempo.
            if (guardados.OfType<Comprobante>().SingleOrDefault() is { } comprobante && comprobante.EstaVencido(hoy))
            {
                cambiados.AddRange(AnonimizacionDeDocumentos.Anonimizar(guardados, ahora));
            }
        }

        await auditoria.Registrar(AnonimizacionDeDocumentos.Depuracion(AnonimizacionDeDocumentos.PorPlazo, cambiados.Count), cancelacion).ConfigureAwait(false);
        await AnonimizacionDeDocumentos.Guardar(documentos, cambiados, cancelacion).ConfigureAwait(false);
        await documentos.RegistrarDepuracionExitosa(ahora, cancelacion).ConfigureAwait(false);
        return new ResultadoDeLaDepuracionDeDocumentos(cambiados.Count, pedidos.Count >= MaximoPorCorrida && cambiados.Count > 0);
    }

    private async Task AlertarSiPasaronLas24Horas(CancellationToken cancelacion)
    {
        try
        {
            var ultima = await documentos.UltimaDepuracionExitosaEn(cancelacion).ConfigureAwait(false);
            if (ultima is null || reloj.Ahora - ultima >= SinExitoDurante)
            {
                await alertas.Publicar(new AlertaTecnica(AlertaSinExito, reloj.Ahora), cancelacion).ConfigureAwait(false);
            }
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            // Una alerta que no se publica nunca interrumpe el trabajo.
        }
    }
}

/// <summary>
/// El paso de restauración de Pedidos (CPB-30): después de Identidad y antes de abrir al público vuelve a anonimizar lo que ya cumplió su plazo en la base restaurada. Si no puede, el servicio no se abre. Corre como «sistema».
/// </summary>
internal sealed class PasoDeRestauracionDeComprobantes(DepurarComprobantesVencidos depurar) : IPasoDeRestauracion
{
    public const string NombreDelPaso = "pedidos-depurar-comprobantes";

    public int Orden => OrdenDePasoDeRestauracion.Pedidos;

    public string Nombre => NombreDelPaso;

    public async Task<ResultadoDePaso> Ejecutar(CancellationToken cancelacion = default)
    {
        Resultado<ResultadoDeLaDepuracionDeDocumentos> corrida;
        do
        {
            corrida = await depurar.Depurar(cancelacion).ConfigureAwait(false);
        }
        while (corrida.EsExito && corrida.Valor.QuedanMas);

        return corrida.EsExito ? ResultadoDePaso.Correcto : ResultadoDePaso.Fallido;
    }
}

/// <summary>
/// La anonimización a pedido (<c>ecommerce-comprobantes</c> T08; CPB-31; plan §6): solo la administración central, sobre una solicitud de rectificación o cancelación abierta y un comprobante de un pedido de la cuenta que la presentó. Primero agrega la
/// intención al registro de supresiones (si no puede, no anonimiza); después anonimiza el comprobante, sus notas y el código de cliente con su auditoría en la misma operación (si no puede auditar, no anonimiza), y al final deja el cierre, que un
/// trabajo reintenta si falla.
/// </summary>
internal sealed class AnonimizarComprobanteAPedido(
    AutorizadorDePedidos autorizador,
    ControlesDeGestionDePedidos controles,
    ILecturaDeSolicitudesDeDatos solicitudes,
    IRepositorioDePedidos pedidos,
    IRepositorioDeDocumentos documentos,
    IRegistroDeSupresiones registro,
    CierreDeAnonimizaciones cierre,
    IUnidadDeTrabajo unidad,
    IAuditoria auditoria,
    IReloj reloj)
{
    public async Task<Resultado<ResumenDeDocumento>> Anonimizar(Guid solicitudId, string numero, CancellationToken cancelacion = default)
    {
        var quien = await autorizador.ExigirRol(OperacionDePedidos.Administracion, cancelacion).ConfigureAwait(false);
        if (!quien.EsExito)
        {
            return Resultado<ResumenDeDocumento>.Fallo(quien.Error!);
        }

        if (await controles.LimiteDeGestion(quien.Valor, cancelacion).ConfigureAwait(false) is { } limite)
        {
            return Resultado<ResumenDeDocumento>.Fallo(limite);
        }

        try
        {
            var solicitud = await solicitudes.Leer(solicitudId, cancelacion).ConfigureAwait(false);
            if (!solicitud.EsExito)
            {
                return Resultado<ResumenDeDocumento>.Fallo(solicitud.Error!);
            }

            if (!solicitud.Valor.Abierta || solicitud.Valor.Tipo is not (TipoDeSolicitudDeDatos.Rectificacion or TipoDeSolicitudDeDatos.Cancelacion))
            {
                return Invalido("solicitudId", "no-admite-anonimizar");
            }

            var comprobante = NumeroDelDocumento.Leer(numero) is { Serie.EsNota: false } leido
                ? await documentos.PorNumero(leido, cancelacion).ConfigureAwait(false) as Comprobante
                : null;
            if (comprobante is null
                || (await pedidos.Obtener(comprobante.PedidoId, conBloqueo: false, cancelacion).ConfigureAwait(false))?.CuentaId != solicitud.Valor.CuentaId)
            {
                return Invalido("numero", "no-es-un-comprobante-de-la-cuenta");
            }

            await registro.Agregar(
                AnonimizacionDeDocumentos.IdentificadorOpaco(comprobante), ClaseDeSupresion.AnonimizacionDeComprobante, EtapaDeSupresion.Intencion, reloj.Ahora, cancelacion).ConfigureAwait(false);
            var resumen = await unidad.Ejecutar(token => AnonimizarEnLaTransaccion(comprobante.PedidoId, solicitudId, token), cancelacion).ConfigureAwait(false);
            await cierre.Intentar(comprobante.PedidoId, cancelacion).ConfigureAwait(false);
            return Resultado<ResumenDeDocumento>.Exito(resumen);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return Resultado<ResumenDeDocumento>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, ClavesDePedidos.ServicioNoDisponible));
        }
    }

    private async Task<ResumenDeDocumento> AnonimizarEnLaTransaccion(Guid pedidoId, Guid solicitudId, CancellationToken cancelacion)
    {
        var ahora = reloj.Ahora;
        var guardados = await documentos.DeUnPedido(pedidoId, conBloqueo: true, cancelacion).ConfigureAwait(false);
        var comprobante = guardados.OfType<Comprobante>().Single();
        var cambiados = AnonimizacionDeDocumentos.Anonimizar(guardados.OfType<NotaDeAnulacion>(), ahora);
        if (comprobante.AnonimizarAPedido(ahora))
        {
            cambiados.Add(comprobante);
        }

        await auditoria.Registrar(AnonimizacionDeDocumentos.APedido(comprobante, cambiados.Count, solicitudId), cancelacion).ConfigureAwait(false);
        await AnonimizacionDeDocumentos.Guardar(documentos, cambiados, cancelacion).ConfigureAwait(false);
        return ConsultasDeComprobantes.Resumen(comprobante, guardados);
    }

    private static Resultado<ResumenDeDocumento> Invalido(string campo, string motivo) =>
        Resultado<ResumenDeDocumento>.Fallo(new ErrorDeAplicacion(CategoriaDeError.Validacion, ClavesDePedidos.ValidacionFallida, [new ErrorDeCampo(campo, motivo)]));
}

/// <summary>El cierre en el registro de supresiones de una anonimización pedida: la entrada y su marca en el comprobante. Si falla, no deshace nada.</summary>
internal sealed class CierreDeAnonimizaciones(IRepositorioDeDocumentos documentos, IRegistroDeSupresiones registro, IUnidadDeTrabajo unidad, IReloj reloj)
{
    /// <summary>Verdadero si el cierre quedó anotado.</summary>
    public async Task<bool> Intentar(Guid pedidoId, CancellationToken cancelacion)
    {
        try
        {
            var comprobante = (await documentos.DeUnPedido(pedidoId, conBloqueo: false, cancelacion).ConfigureAwait(false)).OfType<Comprobante>().Single();
            if (comprobante.AnonimizadoAPedidoEn is null)
            {
                return false;
            }

            var identificador = AnonimizacionDeDocumentos.IdentificadorOpaco(comprobante);
            // La intención ya estaba; agregarla otra vez no cambia nada y asegura que un cierre nunca quede sin ella.
            await registro.Agregar(identificador, ClaseDeSupresion.AnonimizacionDeComprobante, EtapaDeSupresion.Intencion, reloj.Ahora, cancelacion).ConfigureAwait(false);
            await registro.Agregar(identificador, ClaseDeSupresion.AnonimizacionDeComprobante, EtapaDeSupresion.Cierre, reloj.Ahora, cancelacion).ConfigureAwait(false);
            await unidad.Ejecutar(
                async token =>
                {
                    var bloqueado = (await documentos.DeUnPedido(pedidoId, conBloqueo: true, token).ConfigureAwait(false)).OfType<Comprobante>().Single();
                    bloqueado.CerrarEnElRegistro(reloj.Ahora);
                    await documentos.Actualizar(bloqueado, token).ConfigureAwait(false);
                    return true;
                },
                cancelacion).ConfigureAwait(false);
            return true;
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return false;
        }
    }
}

/// <summary>Lo que dejó una pasada de los cierres: los anotados y los que siguen pendientes.</summary>
public sealed record ResultadoDeLosCierres(int Cerrados, int Pendientes);

/// <summary>El trabajo que reintenta los cierres pendientes, como actor «sistema», y alerta si alguno lleva 24 horas o más (CPB-31).</summary>
internal sealed class CerrarAnonimizacionesPendientes(
    AutorizadorDePedidos autorizador, IRepositorioDeDocumentos documentos, CierreDeAnonimizaciones cierre, IPublicadorDeAlertasTecnicas alertas, IReloj reloj)
{
    public const int MaximoPorPasada = 100;

    public const string AlertaSinCierre = "anonimizacion-de-comprobante-sin-cierre";

    public static readonly TimeSpan SinCierreDurante = TimeSpan.FromHours(24);

    public async Task<Resultado<ResultadoDeLosCierres>> Cerrar(CancellationToken cancelacion = default)
    {
        if (await autorizador.ExigirSistema(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return Resultado<ResultadoDeLosCierres>.Fallo(rechazo);
        }

        IReadOnlyList<Comprobante> pendientes;
        try
        {
            pendientes = await documentos.SinCierreEnElRegistro(MaximoPorPasada, cancelacion).ConfigureAwait(false);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return Resultado<ResultadoDeLosCierres>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, ClavesDePedidos.ServicioNoDisponible));
        }

        int cerrados = 0, siguen = 0;
        var atrasado = false;
        foreach (var comprobante in pendientes)
        {
            if (await cierre.Intentar(comprobante.PedidoId, cancelacion).ConfigureAwait(false))
            {
                cerrados++;
            }
            else
            {
                siguen++;
                atrasado |= reloj.Ahora - comprobante.AnonimizadoAPedidoEn >= SinCierreDurante;
            }
        }

        if (atrasado)
        {
            try
            {
                await alertas.Publicar(new AlertaTecnica(AlertaSinCierre, reloj.Ahora), cancelacion).ConfigureAwait(false);
            }
            catch (Exception excepcion) when (excepcion is not OperationCanceledException)
            {
                // Una alerta que no se publica nunca interrumpe la pasada.
            }
        }

        return Resultado<ResultadoDeLosCierres>.Exito(new ResultadoDeLosCierres(cerrados, siguen));
    }
}

/// <summary>
/// La reaplicación al restaurar de una anonimización pedida (D06; plan §6): idempotente; un comprobante que no está en el respaldo —se emitió después— es éxito sin efecto; una falla real impide abrir el servicio.
/// </summary>
internal sealed class ReaplicarAnonimizacionDeComprobante(IRepositorioDeDocumentos documentos, IUnidadDeTrabajo unidad, IAuditoria auditoria, IReloj reloj) : IAplicadorDeAnonimizacionDeComprobante
{
    public async Task<ResultadoDeAplicacionDeSupresion> Aplicar(string identificadorOpaco, CancellationToken cancelacion = default)
    {
        if (!Guid.TryParseExact(identificadorOpaco, "N", out var comprobanteId))
        {
            return ResultadoDeAplicacionDeSupresion.Fallida;
        }

        try
        {
            return await unidad.Ejecutar(
                async token =>
                {
                    if (await documentos.PorId(comprobanteId, token).ConfigureAwait(false) is not { } encontrado)
                    {
                        return ResultadoDeAplicacionDeSupresion.YaEstabaAplicada;
                    }

                    var ahora = reloj.Ahora;
                    var guardados = await documentos.DeUnPedido(encontrado.PedidoId, conBloqueo: true, token).ConfigureAwait(false);
                    var comprobante = guardados.OfType<Comprobante>().Single(c => c.Id == comprobanteId);
                    var cambiados = AnonimizacionDeDocumentos.Anonimizar(guardados.OfType<NotaDeAnulacion>(), ahora);
                    var marcado = comprobante.AnonimizarAPedido(ahora);
                    // La entrada que se reaplica tiene su cierre: el respaldo puede ser anterior a esa marca.
                    var sinMarcaDeCierre = comprobante.CerradoEnElRegistroEn is null;
                    comprobante.CerrarEnElRegistro(ahora);
                    if (marcado)
                    {
                        cambiados.Add(comprobante);
                    }

                    if (cambiados.Count == 0)
                    {
                        if (sinMarcaDeCierre)
                        {
                            await documentos.Actualizar(comprobante, token).ConfigureAwait(false);
                        }

                        return ResultadoDeAplicacionDeSupresion.YaEstabaAplicada;
                    }

                    await auditoria.Registrar(AnonimizacionDeDocumentos.APedido(comprobante, cambiados.Count), token).ConfigureAwait(false);
                    await AnonimizacionDeDocumentos.Guardar(documentos, cambiados.Union(sinMarcaDeCierre ? [comprobante] : []), token).ConfigureAwait(false);
                    return ResultadoDeAplicacionDeSupresion.Aplicada;
                },
                cancelacion).ConfigureAwait(false);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return ResultadoDeAplicacionDeSupresion.Fallida;
        }
    }
}

/// <summary>La implementación del contrato público de los comprobantes (<see cref="IComprobantesDelPedido"/>): cada operación autoriza en su caso de uso.</summary>
internal sealed class ComprobantesDelPedido(ConsultasDeComprobantes consultas, ConsultaDeNotasPendientes notas, AnonimizarComprobanteAPedido anonimizacion) : IComprobantesDelPedido
{
    public Task<Resultado<DocumentosDelPedido>> Listar(Guid pedidoId, CancellationToken cancelacion = default) => consultas.Listar(pedidoId, cancelacion);

    public Task<Resultado<DocumentosDelPedido?>> ListarParaElDetalle(Guid pedidoId, CancellationToken cancelacion = default) => consultas.ListarParaElDetalle(pedidoId, cancelacion);

    public Task<Resultado<DocumentoCompleto>> Abrir(Guid pedidoId, Guid documentoId, CancellationToken cancelacion = default) => consultas.Abrir(pedidoId, documentoId, cancelacion);

    public Task<Resultado<VerificacionDeDocumento>> Verificar(string? codigo, CancellationToken cancelacion = default) => consultas.Verificar(codigo, cancelacion);

    public Task<Resultado<IReadOnlyList<NotaPendiente>>> NotasPendientes(CancellationToken cancelacion = default) => notas.Listar(cancelacion);

    public Task<Resultado<ResumenDeDocumento>> Anonimizar(Guid solicitudId, string numero, CancellationToken cancelacion = default) => anonimizacion.Anonimizar(solicitudId, numero, cancelacion);
}
