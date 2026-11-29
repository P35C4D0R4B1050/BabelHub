using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Pedidos;

/// <summary>Qué documento es: un comprobante (boleta o factura) o su nota de anulación.</summary>
public enum ClaseDeDocumento
{
    Boleta,
    Factura,
    NotaDeBoleta,
    NotaDeFactura,
}

/// <summary>Un comprobante está vigente o anulado (cuando sus notas suman su total, CPB-20); una nota está emitida.</summary>
public enum EstadoDeDocumento
{
    Vigente,
    Anulado,
    Emitida,
}

/// <summary>Un documento en la lista de un pedido: sin datos del adquirente. <see cref="Numero"/> es serie y correlativo como se muestran (<c>B001-1</c>); <see cref="ComprobanteCitado"/>, el que anula una nota.</summary>
public sealed record ResumenDeDocumento(Guid DocumentoId, ClaseDeDocumento Clase, string Numero, DateTimeOffset EmitidoEn, decimal Total, EstadoDeDocumento Estado, string? ComprobanteCitado);

/// <summary>Los documentos de un pedido. <see cref="SinComprobantePorCompraAnterior"/> dice que no tiene porque la compra empezó antes de esta versión (CPB-23).</summary>
public sealed record DocumentosDelPedido(Guid PedidoId, IReadOnlyList<ResumenDeDocumento> Documentos, bool SinComprobantePorCompraAnterior);

/// <summary>Quien emite, como quedó copiado en el documento: razón social y RUC (o el texto de demostración si faltaban) y el contacto del comercio.</summary>
public sealed record EmisorDeDocumento(string RazonSocial, string Ruc, string? Contacto);

/// <summary>
/// La copia de los datos del adquirente en un documento (spec §5): de una boleta, nombre, documento y, a domicilio, la dirección de entrega; de una factura, RUC, razón social y dirección fiscal. Anonimizado, todo es nulo. Son datos
/// personales (CPB-22): su texto y su serialización salen siempre redactados.
/// </summary>
[DebuggerDisplay("[redactado]")]
[JsonConverter(typeof(ConvertidorDeAdquirenteDeDocumento))]
public sealed record AdquirenteDeDocumento(
    string? Nombre,
    TipoDeDocumentoDeCompra? TipoDeDocumento,
    string? NumeroDeDocumento,
    string? DireccionDeEntrega,
    string? Ruc,
    string? RazonSocial,
    string? DireccionFiscal)
{
    public override string ToString() => DatosDeComprobante.Redactado;
}

internal sealed class ConvertidorDeAdquirenteDeDocumento : JsonConverter<AdquirenteDeDocumento>
{
    public override AdquirenteDeDocumento Read(ref Utf8JsonReader lector, Type tipo, JsonSerializerOptions opciones) =>
        throw new NotSupportedException("Los datos del adquirente no se leen de un texto.");

    public override void Write(Utf8JsonWriter escritor, AdquirenteDeDocumento valor, JsonSerializerOptions opciones) => escritor.WriteStringValue(DatosDeComprobante.Redactado);
}

/// <summary>Una fila: una línea del pedido (con su ISBN) o el envío de una sucursal (sin ISBN).</summary>
public sealed record FilaDeDocumento(int Numero, string? Isbn, string Descripcion, int Cantidad, decimal PrecioUnitario, decimal Descuento, decimal Importe);

/// <summary>
/// Un documento completo, listo para mostrar e imprimir (CPB-11). <see cref="Adquirente"/> es nulo si se anonimizó, igual que <see cref="CodigoDeCliente"/>. <see cref="DireccionDeVerificacion"/> lleva el código no adivinable: va en el QR y
/// como texto, y nunca a registros (CPB-17); por eso el documento no imprime sus campos.
/// </summary>
public sealed record DocumentoCompleto(
    ResumenDeDocumento Resumen,
    EmisorDeDocumento Emisor,
    AdquirenteDeDocumento? Adquirente,
    string? CodigoDeCliente,
    IReadOnlyList<FilaDeDocumento> Filas,
    decimal Subtotal,
    decimal Igv,
    decimal Total,
    string ImporteEnLetras,
    string DireccionDeVerificacion)
{
    public override string ToString() => $"DocumentoCompleto {{ Numero = {Resumen.Numero} }}";
}

/// <summary>Cómo abre el documento completo la cuenta titular desde la verificación (CPB-15).</summary>
public sealed record DocumentoDelTitular(Guid PedidoId, Guid DocumentoId);

/// <summary>Lo que ve cualquiera en la dirección de verificación (CPB-14): sin datos personales ni líneas. <see cref="DelTitular"/> solo tiene valor para la cuenta titular con sesión en la tienda.</summary>
public sealed record VerificacionDeDocumento(ClaseDeDocumento Clase, string Numero, DateOnly Fecha, decimal Total, EstadoDeDocumento Estado, DocumentoDelTitular? DelTitular);

/// <summary>Una nota de anulación que aún no se pudo emitir (CPB-26); <see cref="Atrasada"/> si el reembolso se completó hace más de 24 horas.</summary>
public sealed record NotaPendiente(Guid ReembolsoId, Guid PedidoId, DateTimeOffset ReembolsoCompletadoEn, bool Atrasada);

/// <summary>
/// Los comprobantes de un pedido (<c>ecommerce-comprobantes</c> plan §4). <b>Pedidos autoriza cada operación</b> con el actor actual; quien llama no indica quién es.
/// </summary>
public interface IComprobantesDelPedido
{
    /// <summary>Los documentos de un pedido para quien puede verlos (CPB-12): su titular, la administración central y el encargado si todo el pedido es recojo en su sucursal. Cualquier otro recibe lo mismo que ante un pedido inexistente, con el acceso denegado registrado.</summary>
    Task<Resultado<DocumentosDelPedido>> Listar(Guid pedidoId, CancellationToken cancelacion = default);

    /// <summary>
    /// La misma lista para pintarla dentro del detalle de un pedido que la persona ya está viendo: si no le corresponde verla (por ejemplo, un encargado ante un pedido de varias sucursales) devuelve nulo <b>sin</b> registrar un acceso denegado, porque no la
    /// pidió. No sirve para abrir nada.
    /// </summary>
    Task<Resultado<DocumentosDelPedido?>> ListarParaElDetalle(Guid pedidoId, CancellationToken cancelacion = default);

    /// <summary>El documento completo, con el mismo alcance; si quien lo abre es del personal, se audita antes de entregarlo y consume el presupuesto de lectura del contacto (CPB-29).</summary>
    Task<Resultado<DocumentoCompleto>> Abrir(Guid pedidoId, Guid documentoId, CancellationToken cancelacion = default);

    /// <summary>La verificación por código, también sin sesión: un código inexistente y uno mal formado responden igual y sin acceso denegado (CPB-14, CPB-16).</summary>
    Task<Resultado<VerificacionDeDocumento>> Verificar(string? codigo, CancellationToken cancelacion = default);

    /// <summary>Las notas pendientes, solo para la administración central (CPB-26).</summary>
    Task<Resultado<IReadOnlyList<NotaPendiente>>> NotasPendientes(CancellationToken cancelacion = default);

    /// <summary>
    /// Anonimiza a pedido el comprobante <paramref name="numero"/> y sus notas, sobre una solicitud de rectificación o cancelación abierta de la cuenta titular; solo la administración central (CPB-31). Devuelve el comprobante tal como queda en la
    /// lista.
    /// </summary>
    Task<Resultado<ResumenDeDocumento>> Anonimizar(Guid solicitudId, string numero, CancellationToken cancelacion = default);
}
