using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.Application.Pedidos.Interno;

/// <summary>Los documentos guardados de Pedidos (<c>ecommerce-comprobantes</c> plan §3). Participa en la transacción en curso.</summary>
public interface IRepositorioDeDocumentos
{
    /// <summary>
    /// El siguiente número de la serie. Bloquea su contador hasta el fin de la transacción, de modo que las emisiones se serializan y una transacción revertida no consume número (CPB-05, D02).
    /// </summary>
    Task<NumeroDelDocumento> SiguienteNumero(SerieDeDocumento serie, CancellationToken cancelacion = default);

    /// <summary>Guarda un documento nuevo. Hay a lo sumo un comprobante por pedido y una nota por reembolso.</summary>
    Task Agregar(DocumentoEmitido documento, CancellationToken cancelacion = default);

    /// <summary>
    /// El comprobante del pedido y sus notas, o ninguno. Con <paramref name="conBloqueo"/>, <b>primero</b> bloquea la fila del comprobante en una sentencia propia y <b>después</b> lee las notas, de modo que quien esperó el bloqueo ve la nota que otro
    /// acaba de emitir: anonimizar y emitir una nota se ordenan sobre esa fila (plan §5).
    /// </summary>
    Task<IReadOnlyList<DocumentoEmitido>> DeUnPedido(Guid pedidoId, bool conBloqueo, CancellationToken cancelacion = default);

    /// <summary>Guarda lo único que cambia en un documento: la anonimización y su cierre en el registro.</summary>
    Task Actualizar(DocumentoEmitido documento, CancellationToken cancelacion = default);

    Task<DocumentoEmitido?> PorId(Guid documentoId, CancellationToken cancelacion = default);

    Task<DocumentoEmitido?> PorNumero(NumeroDelDocumento numero, CancellationToken cancelacion = default);

    /// <summary>Los pedidos cuyo comprobante ya cumplió su plazo a esa fecha de Lima y que conservan algún documento sin anonimizar (el comprobante o una nota).</summary>
    Task<IReadOnlyList<Guid>> PedidosConComprobanteVencido(DateOnly hoyEnLima, int maximo, CancellationToken cancelacion = default);

    /// <summary>Los comprobantes anonimizados a pedido que aún no tienen su cierre en el registro de supresiones, del más antiguo al más reciente.</summary>
    Task<IReadOnlyList<Comprobante>> SinCierreEnElRegistro(int maximo, CancellationToken cancelacion = default);

    Task<DateTimeOffset?> UltimaDepuracionExitosaEn(CancellationToken cancelacion = default);

    Task RegistrarDepuracionExitosa(DateTimeOffset instante, CancellationToken cancelacion = default);

    /// <summary>El documento con ese código de verificación, o ninguno.</summary>
    Task<DocumentoEmitido?> PorCodigo(CodigoDeVerificacion codigo, CancellationToken cancelacion = default);

    /// <summary>De esos reembolsos, los que ya tienen su nota.</summary>
    Task<IReadOnlySet<Guid>> ReembolsosConNota(IReadOnlyCollection<Guid> reembolsoIds, CancellationToken cancelacion = default);

    /// <summary>De esos pedidos, los que tienen comprobante.</summary>
    Task<IReadOnlySet<Guid>> PedidosConComprobante(IReadOnlyCollection<Guid> pedidoIds, CancellationToken cancelacion = default);

    /// <summary>Anota que falta la nota de un reembolso; anotarlo otra vez no cambia nada.</summary>
    Task AnotarNotaPendiente(NotaPorEmitir pendiente, CancellationToken cancelacion = default);

    Task QuitarNotasPendientes(IReadOnlyCollection<Guid> reembolsoIds, CancellationToken cancelacion = default);

    /// <summary>Las notas por emitir, de la del reembolso completado hace más tiempo a la más reciente.</summary>
    Task<IReadOnlyList<NotaPorEmitir>> NotasPorEmitir(int maximo, CancellationToken cancelacion = default);
}

/// <summary>La dirección web de verificación de un documento en la tienda, formada con la dirección configurada y nunca con la de la solicitud (CPB-13).</summary>
public interface IDireccionDeVerificacion
{
    string De(CodigoDeVerificacion codigo);
}

/// <summary>Un reembolso completado cuya nota aún no se emitió.</summary>
public sealed record NotaPorEmitir(Guid ReembolsoId, Guid PedidoId, DateTimeOffset ReembolsoCompletadoEn);

/// <summary>Genera códigos de verificación con un generador aleatorio criptográfico (CPB-13).</summary>
public interface IGeneradorDeCodigosDeVerificacion
{
    CodigoDeVerificacion Siguiente();
}

/// <summary>El emisor vigente, tomado de la configuración, para copiarlo en cada documento nuevo (CPB-07, CPB-09).</summary>
public interface IEmisorDeLosComprobantes
{
    EmisorEnElDocumento Actual { get; }
}
