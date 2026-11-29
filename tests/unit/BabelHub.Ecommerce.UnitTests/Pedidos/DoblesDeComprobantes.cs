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
