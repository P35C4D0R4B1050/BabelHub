using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.Application.Pedidos.Interno;

/// <summary>
/// Ver los documentos de un pedido y verificar uno por su código (<c>ecommerce-comprobantes</c> T07). La lista y el documento completo son para la cuenta titular, la administración central y el encargado si todo el pedido es recojo en su sucursal; cualquier
/// otro recibe lo mismo que ante un pedido inexistente, con su acceso denegado (CPB-12). Antes de entregar un documento completo al personal se consume su presupuesto de lecturas del contacto y se audita; sin auditoría no se muestra (CPB-29). La verificación
/// no pide sesión, no registra denegaciones y no lleva datos personales ni líneas (CPB-14, CPB-16).
/// </summary>
internal sealed class ConsultasDeComprobantes(
    AutorizadorDePedidos autorizador,
    ControlesDeGestionDePedidos controles,
    IRepositorioDePedidos pedidos,
    IRepositorioDeDocumentos documentos,
    IDireccionDeVerificacion direccion,
    IActorActual actores,
    IAuditoria auditoria)
{
    public async Task<Resultado<DocumentosDelPedido>> Listar(Guid pedidoId, CancellationToken cancelacion = default)
    {
        try
        {
            var acceso = await Acceder(pedidoId, cancelacion).ConfigureAwait(false);
            if (acceso.Error is { } rechazo)
            {
                return Resultado<DocumentosDelPedido>.Fallo(rechazo);
            }

            var guardados = Ordenados(await documentos.DeUnPedido(pedidoId, conBloqueo: false, cancelacion).ConfigureAwait(false));
            return Resultado<DocumentosDelPedido>.Exito(
                new DocumentosDelPedido(pedidoId, [.. guardados.Select(d => Resumen(d, guardados))], SinComprobantePorCompraAnterior: guardados.Count == 0));
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return Resultado<DocumentosDelPedido>.Fallo(NoDisponible());
        }
    }

    public async Task<Resultado<DocumentosDelPedido?>> ListarParaElDetalle(Guid pedidoId, CancellationToken cancelacion = default)
    {
        try
        {
            if (actores.Actual is not { Tipo: TipoDeActor.Usuario, UsuarioId: { } usuario, Rol: { } rol } actor
                || await pedidos.Obtener(pedidoId, conBloqueo: false, cancelacion).ConfigureAwait(false) is not { } pedido
                || !await autorizador.PuedeVerLosDocumentos(pedido, new SolicitanteDePedidos(rol, usuario, actor.SucursalId), cancelacion).ConfigureAwait(false))
            {
                return Resultado<DocumentosDelPedido?>.Exito(null);
            }

            var guardados = Ordenados(await documentos.DeUnPedido(pedidoId, conBloqueo: false, cancelacion).ConfigureAwait(false));
            return Resultado<DocumentosDelPedido?>.Exito(new DocumentosDelPedido(pedidoId, [.. guardados.Select(d => Resumen(d, guardados))], SinComprobantePorCompraAnterior: guardados.Count == 0));
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return Resultado<DocumentosDelPedido?>.Fallo(NoDisponible());
        }
    }

    public async Task<Resultado<DocumentoCompleto>> Abrir(Guid pedidoId, Guid documentoId, CancellationToken cancelacion = default)
    {
        try
        {
            var acceso = await Acceder(pedidoId, cancelacion).ConfigureAwait(false);
            if (acceso.Error is { } rechazo)
            {
                return Resultado<DocumentoCompleto>.Fallo(rechazo);
            }

            var guardados = await documentos.DeUnPedido(pedidoId, conBloqueo: false, cancelacion).ConfigureAwait(false);
            if (guardados.FirstOrDefault(d => d.Id == documentoId) is not { } documento)
            {
                // Un documento ajeno al pedido es el mismo «no encontrado», con su evento.
                return Resultado<DocumentoCompleto>.Fallo((await autorizador.ComprobarAlcance(null, acceso.Solicitante!, cancelacion).ConfigureAwait(false))!);
            }

            var solicitante = acceso.Solicitante!;
            if (!solicitante.EsCliente)
            {
                if (await controles.LimiteDeLecturaDelPersonal(solicitante, cancelacion).ConfigureAwait(false) is { } limite)
                {
                    return Resultado<DocumentoCompleto>.Fallo(limite);
                }

                // Si no se puede auditar, lanza y no se muestra nada.
                await auditoria.Registrar(AuditoriaDeDocumentos.Consulta(documento, solicitante.Rol), cancelacion).ConfigureAwait(false);
            }

            return Resultado<DocumentoCompleto>.Exito(Completo(documento, guardados));
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return Resultado<DocumentoCompleto>.Fallo(NoDisponible());
        }
    }

    public async Task<Resultado<VerificacionDeDocumento>> Verificar(string? codigo, CancellationToken cancelacion = default)
    {
        try
        {
            if (CodigoDeVerificacion.Crear(codigo) is not { } leido || await documentos.PorCodigo(leido, cancelacion).ConfigureAwait(false) is not { } documento)
            {
                return Resultado<VerificacionDeDocumento>.Fallo(autorizador.NoEncontrado());
            }

            var guardados = await documentos.DeUnPedido(documento.PedidoId, conBloqueo: false, cancelacion).ConfigureAwait(false);
            var resumen = Resumen(documento, guardados);
            return Resultado<VerificacionDeDocumento>.Exito(new VerificacionDeDocumento(
                resumen.Clase,
                resumen.Numero,
                PoliticaDeRetencion.FechaEnLima(documento.EmitidoEn),
                resumen.Total,
                resumen.Estado,
                await EsDelTitular(documento, cancelacion).ConfigureAwait(false) ? new DocumentoDelTitular(documento.PedidoId, documento.Id) : null));
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return Resultado<VerificacionDeDocumento>.Fallo(NoDisponible());
        }
    }

    private async Task<(SolicitanteDePedidos? Solicitante, ErrorDeAplicacion? Error)> Acceder(Guid pedidoId, CancellationToken cancelacion)
    {
        // El cupo de consultas se consume antes de leer: sondear pedidos ajenos también lo agota (SEG-07).
        if (actores.Actual is { Tipo: TipoDeActor.Usuario, UsuarioId: { } usuario, Rol: { } rol } actor
            && await controles.LimiteDeConsultas(new SolicitanteDePedidos(rol, usuario, actor.SucursalId), cancelacion).ConfigureAwait(false) is { } limite)
        {
            return (null, limite);
        }

        var pedido = await pedidos.Obtener(pedidoId, conBloqueo: false, cancelacion).ConfigureAwait(false);
        return await autorizador.ComprobarAccesoALosDocumentos(pedido, cancelacion).ConfigureAwait(false);
    }

    /// <summary>La cuenta titular con sesión en la tienda y sus textos al día; cualquier duda deja solo los datos públicos, sin denegar nada (CPB-14, CPB-15).</summary>
    private async Task<bool> EsDelTitular(DocumentoEmitido documento, CancellationToken cancelacion)
    {
        if (actores.Actual is not { Tipo: TipoDeActor.Usuario, UsuarioId: { } cuenta, Rol: RolesDePedidos.Cliente })
        {
            return false;
        }

        try
        {
            var pedido = await pedidos.Obtener(documento.PedidoId, conBloqueo: false, cancelacion).ConfigureAwait(false);
            return pedido?.CuentaId == cuenta && await controles.ExigirTextosAlDia(cuenta, cancelacion).ConfigureAwait(false) is null;
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return false;
        }
    }

    private static ErrorDeAplicacion NoDisponible() => new(CategoriaDeError.NoDisponible, ClavesDePedidos.ServicioNoDisponible);

    /// <summary>El comprobante primero y después sus notas por número.</summary>
    private static IReadOnlyList<DocumentoEmitido> Ordenados(IReadOnlyList<DocumentoEmitido> guardados) =>
        [.. guardados.OrderBy(d => d.Numero.Serie.EsNota).ThenBy(d => d.Numero.Correlativo)];

    internal static ResumenDeDocumento Resumen(DocumentoEmitido documento, IReadOnlyList<DocumentoEmitido> delPedido) => new(
        documento.Id,
        (documento.Numero.Serie.EsNota, documento.Tipo) switch
        {
            (false, TipoDeComprobante.Boleta) => ClaseDeDocumento.Boleta,
            (false, _) => ClaseDeDocumento.Factura,
            (true, TipoDeComprobante.Boleta) => ClaseDeDocumento.NotaDeBoleta,
            _ => ClaseDeDocumento.NotaDeFactura,
        },
        documento.Numero.ToString(),
        documento.EmitidoEn,
        documento.Importes.Total,
        documento is Comprobante comprobante
            ? comprobante.EstadoCon(delPedido.OfType<NotaDeAnulacion>().Where(n => n.ComprobanteId == comprobante.Id).Sum(n => n.Importes.Total)) == EstadoDelComprobante.Anulado
                ? EstadoDeDocumento.Anulado
                : EstadoDeDocumento.Vigente
            : EstadoDeDocumento.Emitida,
        (documento as NotaDeAnulacion)?.ComprobanteCitado.ToString());

    private DocumentoCompleto Completo(DocumentoEmitido documento, IReadOnlyList<DocumentoEmitido> delPedido) => new(
        Resumen(documento, delPedido),
        new EmisorDeDocumento(documento.Emisor.RazonSocial, documento.Emisor.Ruc, documento.Emisor.Contacto),
        documento.Adquirente switch
        {
            AdquirenteDeBoleta b => new AdquirenteDeDocumento(
                b.Nombre,
                b.TipoDeDocumento == TipoDeDocumentoDeIdentidad.Dni ? TipoDeDocumentoDeCompra.Dni : TipoDeDocumentoDeCompra.CarneDeExtranjeria,
                b.NumeroDeDocumento,
                documento.DireccionDeEntrega,
                null,
                null,
                null),
            AdquirenteDeFactura f => new AdquirenteDeDocumento(null, null, null, null, f.Ruc, f.RazonSocial, f.DireccionFiscal),
            _ => null,
        },
        documento.CodigoDeCliente,
        [.. documento.Filas.Select(f => new FilaDeDocumento(f.Numero, f.Isbn, f.Descripcion, f.Cantidad, f.PrecioUnitario, f.Descuento, f.Importe))],
        documento.Importes.Subtotal,
        documento.Importes.Igv,
        documento.Importes.Total,
        documento.Importes.TotalEnLetras,
        direccion.De(documento.Codigo));
}
