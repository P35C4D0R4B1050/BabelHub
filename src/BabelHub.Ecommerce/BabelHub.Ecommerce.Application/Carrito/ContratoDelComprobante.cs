using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Carrito;

/// <summary>El comprobante que elige quien compra (<c>ecommerce-comprobantes</c> CPB-01).</summary>
public enum TipoDeComprobanteDeCompra
{
    Boleta,
    Factura,
}

/// <summary>El documento de identidad de una boleta.</summary>
public enum TipoDeDocumentoDeCompra
{
    Dni,
    CarneDeExtranjeria,
}

/// <summary>Un dato del paso de datos que falta o no cumple su regla: se informa el campo, nunca lo escrito (CPB-02).</summary>
public enum CampoDelComprobante
{
    Nombre,
    TipoDeDocumento,
    NumeroDeDocumento,
    Ruc,
    RazonSocial,
    DireccionFiscal,
}

/// <summary>
/// Los datos del comprobante tal como van del checkout a la intención de pago y de ahí al pedido: de una boleta, nombre y documento; de una factura, RUC, razón social y dirección fiscal. Son datos personales (CPB-22): <b>su texto y su
/// serialización salen siempre redactados</b>; quien deba guardarlos lee sus propiedades.
/// </summary>
[DebuggerDisplay("[redactado]")]
[JsonConverter(typeof(ConvertidorDeDatosDeComprobante))]
public sealed class DatosDeComprobante
{
    public const string Redactado = "[redactado]";

    private DatosDeComprobante(TipoDeComprobanteDeCompra tipo, string? nombre, TipoDeDocumentoDeCompra? tipoDeDocumento, string? numeroDeDocumento, string? ruc, string? razonSocial, string? direccionFiscal) =>
        (Tipo, Nombre, TipoDeDocumento, NumeroDeDocumento, Ruc, RazonSocial, DireccionFiscal) = (tipo, nombre, tipoDeDocumento, numeroDeDocumento, ruc, razonSocial, direccionFiscal);

    public TipoDeComprobanteDeCompra Tipo { get; }

    public string? Nombre { get; }

    public TipoDeDocumentoDeCompra? TipoDeDocumento { get; }

    public string? NumeroDeDocumento { get; }

    public string? Ruc { get; }

    public string? RazonSocial { get; }

    public string? DireccionFiscal { get; }

    /// <summary>Lo escrito para una boleta, aún sin validar.</summary>
    public static DatosDeComprobante Boleta(string? nombre, TipoDeDocumentoDeCompra? tipoDeDocumento, string? numeroDeDocumento) =>
        new(TipoDeComprobanteDeCompra.Boleta, nombre, tipoDeDocumento, numeroDeDocumento, null, null, null);

    /// <summary>Lo escrito para una factura, aún sin validar.</summary>
    public static DatosDeComprobante Factura(string? ruc, string? razonSocial, string? direccionFiscal) =>
        new(TipoDeComprobanteDeCompra.Factura, null, null, null, ruc, razonSocial, direccionFiscal);

    public override string ToString() => Redactado;
}

internal sealed class ConvertidorDeDatosDeComprobante : JsonConverter<DatosDeComprobante>
{
    public override DatosDeComprobante Read(ref Utf8JsonReader lector, Type tipo, JsonSerializerOptions opciones) =>
        throw new NotSupportedException("Los datos del comprobante no se leen de un texto.");

    public override void Write(Utf8JsonWriter escritor, DatosDeComprobante valor, JsonSerializerOptions opciones) => escritor.WriteStringValue(DatosDeComprobante.Redactado);
}

/// <summary>Si todo cumple, <see cref="Datos"/> trae lo que se guarda (ya recortado) y no hay campos; si no, los campos que no cumplen y ningún dato.</summary>
public sealed record ValidacionDeComprobante(DatosDeComprobante? Datos, IReadOnlyList<CampoDelComprobante> CamposInvalidos);

/// <summary>
/// El puerto que declara <c>Carrito</c> e implementa <c>Pedidos</c>, sin estado (plan §4, D04): <c>Carrito</c> comprueba exactamente lo que <c>Pedidos</c> aceptará al emitir. Un resultado fallido significa que no se pudo validar y
/// entonces no se guarda ni se inicia el pago.
/// </summary>
public interface IReglasDelComprobante
{
    Resultado<ValidacionDeComprobante> Validar(DatosDeComprobante datos);
}
