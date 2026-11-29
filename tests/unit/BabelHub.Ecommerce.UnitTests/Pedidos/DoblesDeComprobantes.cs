using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.UnitTests.Pedidos;

/// <summary>Los documentos en memoria, con su contador por serie.</summary>
internal sealed class RepositorioDeDocumentosEnMemoria : IRepositorioDeDocumentos
{
    private readonly Dictionary<SerieDeDocumento, int> _contadores = [];

    public List<DocumentoEmitido> Documentos { get; } = [];

    /// <summary>Las próximas llamadas a guardar que fallan.</summary>
    public int FallosAlAgregar { get; set; }

    public Task<NumeroDelDocumento> SiguienteNumero(SerieDeDocumento serie, CancellationToken cancelacion = default)
    {
        _contadores[serie] = _contadores.GetValueOrDefault(serie) + 1;
        return Task.FromResult(new NumeroDelDocumento(serie, _contadores[serie]));
    }

    public Task Agregar(DocumentoEmitido documento, CancellationToken cancelacion = default)
    {
        if (FallosAlAgregar > 0)
        {
            FallosAlAgregar--;
            return Task.FromException(new InvalidOperationException("sin base de datos"));
        }

        Documentos.Add(documento);
        return Task.CompletedTask;
    }

    public Dictionary<Guid, NotaPorEmitir> Pendientes { get; } = [];

    public bool Caido { get; set; }

    public List<Guid> Actualizados { get; } = [];

    public DateTimeOffset? UltimaDepuracion { get; set; }

    public Task Actualizar(DocumentoEmitido documento, CancellationToken cancelacion = default)
    {
        if (Caido)
        {
            return Task.FromException(new InvalidOperationException("sin base de datos"));
        }

        Actualizados.Add(documento.Id);
        return Task.CompletedTask;
    }

    public Task<DocumentoEmitido?> PorId(Guid documentoId, CancellationToken cancelacion = default) =>
        Caido ? Task.FromException<DocumentoEmitido?>(new InvalidOperationException("sin base de datos")) : Task.FromResult(Documentos.SingleOrDefault(d => d.Id == documentoId));

    public Task<DocumentoEmitido?> PorNumero(NumeroDelDocumento numero, CancellationToken cancelacion = default) => Task.FromResult(Documentos.SingleOrDefault(d => d.Numero == numero));

    public Task<IReadOnlyList<Guid>> PedidosConComprobanteVencido(DateOnly hoyEnLima, int maximo, CancellationToken cancelacion = default) =>
        // A propósito más amplio que la regla: el caso de uso debe volver a comprobar el vencimiento.
        Caido ? Task.FromException<IReadOnlyList<Guid>>(new InvalidOperationException("sin base de datos"))
            : Task.FromResult<IReadOnlyList<Guid>>([.. Documentos.OfType<Comprobante>().Where(c => c.AnonimizadoEn is null).Select(c => c.PedidoId).Take(maximo)]);

    public Task<IReadOnlyList<Comprobante>> SinCierreEnElRegistro(int maximo, CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlyList<Comprobante>>([.. Documentos.OfType<Comprobante>().Where(c => c.AnonimizadoAPedidoEn is not null && c.CerradoEnElRegistroEn is null).Take(maximo)]);

    public Task<DateTimeOffset?> UltimaDepuracionExitosaEn(CancellationToken cancelacion = default) => Task.FromResult(UltimaDepuracion);

    public Task RegistrarDepuracionExitosa(DateTimeOffset instante, CancellationToken cancelacion = default)
    {
        UltimaDepuracion = instante;
        return Task.CompletedTask;
    }

    public Task<DocumentoEmitido?> PorCodigo(CodigoDeVerificacion codigo, CancellationToken cancelacion = default) =>
        Caido ? Task.FromException<DocumentoEmitido?>(new InvalidOperationException("sin base de datos")) : Task.FromResult(Documentos.SingleOrDefault(d => d.Codigo == codigo));

    public List<bool> Bloqueos { get; } = [];

    public Task<IReadOnlyList<DocumentoEmitido>> DeUnPedido(Guid pedidoId, bool conBloqueo, CancellationToken cancelacion = default)
    {
        Bloqueos.Add(conBloqueo);
        return Task.FromResult<IReadOnlyList<DocumentoEmitido>>([.. Documentos.Where(d => d.PedidoId == pedidoId)]);
    }

    public Task<IReadOnlySet<Guid>> ReembolsosConNota(IReadOnlyCollection<Guid> reembolsoIds, CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlySet<Guid>>(Documentos.OfType<NotaDeAnulacion>().Select(n => n.ReembolsoId).Where(reembolsoIds.Contains).ToHashSet());

    public Task<IReadOnlySet<Guid>> PedidosConComprobante(IReadOnlyCollection<Guid> pedidoIds, CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlySet<Guid>>(Documentos.OfType<Comprobante>().Select(c => c.PedidoId).Where(pedidoIds.Contains).ToHashSet());

    public Task AnotarNotaPendiente(NotaPorEmitir pendiente, CancellationToken cancelacion = default)
    {
        Pendientes.TryAdd(pendiente.ReembolsoId, pendiente);
        return Task.CompletedTask;
    }

    public Task QuitarNotasPendientes(IReadOnlyCollection<Guid> reembolsoIds, CancellationToken cancelacion = default)
    {
        foreach (var reembolsoId in reembolsoIds)
        {
            Pendientes.Remove(reembolsoId);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<NotaPorEmitir>> NotasPorEmitir(int maximo, CancellationToken cancelacion = default) =>
        Task.FromResult<IReadOnlyList<NotaPorEmitir>>([.. Pendientes.Values.OrderBy(p => p.ReembolsoCompletadoEn).Take(maximo)]);
}

internal sealed class GeneradorDeCodigosFalso : IGeneradorDeCodigosDeVerificacion
{
    private byte _siguiente;

    public CodigoDeVerificacion Siguiente() => CodigoDeVerificacion.DeBytes(Enumerable.Repeat(++_siguiente, CodigoDeVerificacion.Bytes).ToArray());
}

internal sealed class EmisorFalso : IEmisorDeLosComprobantes
{
    public EmisorEnElDocumento Actual { get; set; } = new("Librería de prueba", "20123456786", "contacto@ejemplo.test");
}

/// <summary>Los reembolsos completados que expone Pagos, paginados por identificador.</summary>
internal sealed class ReembolsosCompletadosFalsos : BabelHub.Ecommerce.Application.Pagos.IReembolsosCompletados
{
    private readonly List<BabelHub.Ecommerce.Application.Pagos.ReembolsoDeLoComprado> _reembolsos = [];

    public int TamanoDePagina { get; set; } = 100;

    public bool Caido { get; set; }

    public BabelHub.Ecommerce.Application.Pagos.ReembolsoDeLoComprado Agregar(BabelHub.Ecommerce.Application.Pagos.ReembolsoDeLoComprado reembolso)
    {
        _reembolsos.Add(reembolso);
        return reembolso;
    }

    public Task<BabelHub.Ecommerce.Application.Plataforma.Resultado<BabelHub.Ecommerce.Application.Pagos.PaginaDeReembolsosCompletados>> Listar(Guid? despuesDe, int tamano = 100, CancellationToken cancelacion = default)
    {
        if (Caido)
        {
            return Task.FromResult(BabelHub.Ecommerce.Application.Plataforma.Resultado<BabelHub.Ecommerce.Application.Pagos.PaginaDeReembolsosCompletados>.Fallo(
                new(BabelHub.Ecommerce.Application.Plataforma.CategoriaDeError.NoDisponible, "servicio-no-disponible")));
        }

        var restantes = _reembolsos.OrderBy(r => r.ReembolsoId).Where(r => despuesDe is not { } desde || r.ReembolsoId.CompareTo(desde) > 0).ToList();
        var pagina = restantes.Take(Math.Min(tamano, TamanoDePagina)).ToList();
        Guid? siguiente = restantes.Count > pagina.Count ? pagina[^1].ReembolsoId : null;
        return Task.FromResult(BabelHub.Ecommerce.Application.Plataforma.Resultado<BabelHub.Ecommerce.Application.Pagos.PaginaDeReembolsosCompletados>.Exito(new(pagina, siguiente)));
    }
}
