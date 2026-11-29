using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.Application.Pedidos.Interno;

/// <summary>
/// Las reglas de los datos del comprobante que <c>Carrito</c> declara y <c>Pedidos</c> implementa, sin estado (<c>ecommerce-comprobantes</c> D04; CPB-02): se valida con las mismas reglas del Dominio con las que se emite. Ningún resultado repite lo escrito
/// salvo en los datos aceptados, que salen redactados.
/// </summary>
internal sealed class ReglasDelComprobanteDePedidos : IReglasDelComprobante
{
    public Resultado<ValidacionDeComprobante> Validar(DatosDeComprobante datos)
    {
        ArgumentNullException.ThrowIfNull(datos);
        if (!Enum.IsDefined(datos.Tipo))
        {
            return Resultado<ValidacionDeComprobante>.Fallo(new ErrorDeAplicacion(CategoriaDeError.Validacion, ClavesDePedidos.ValidacionFallida));
        }

        var leidos = Leer(datos);
        var aceptados = leidos.Datos switch
        {
            AdquirenteDeBoleta b => DatosDeComprobante.Boleta(b.Nombre, datos.TipoDeDocumento, b.NumeroDeDocumento),
            AdquirenteDeFactura f => DatosDeComprobante.Factura(f.Ruc, f.RazonSocial, f.DireccionFiscal),
            _ => null,
        };
        return Resultado<ValidacionDeComprobante>.Exito(new ValidacionDeComprobante(aceptados, [.. leidos.CamposInvalidos.Select(Campo)]));
    }

    /// <summary>Lo escrito, leído con las reglas del Dominio.</summary>
    internal static ResultadoDelAdquirente Leer(DatosDeComprobante datos) =>
        datos.Tipo == TipoDeComprobanteDeCompra.Factura
            ? DatosDelAdquirente.DeFactura(datos.Ruc, datos.RazonSocial, datos.DireccionFiscal)
            : DatosDelAdquirente.DeBoleta(
                datos.Nombre,
                datos.TipoDeDocumento switch
                {
                    TipoDeDocumentoDeCompra.Dni => TipoDeDocumentoDeIdentidad.Dni,
                    TipoDeDocumentoDeCompra.CarneDeExtranjeria => TipoDeDocumentoDeIdentidad.CarneDeExtranjeria,
                    _ => null,
                },
                datos.NumeroDeDocumento);

    private static CampoDelComprobante Campo(CampoDelAdquirente campo) => campo switch
    {
        CampoDelAdquirente.Nombre => CampoDelComprobante.Nombre,
        CampoDelAdquirente.TipoDeDocumento => CampoDelComprobante.TipoDeDocumento,
        CampoDelAdquirente.NumeroDeDocumento => CampoDelComprobante.NumeroDeDocumento,
        CampoDelAdquirente.Ruc => CampoDelComprobante.Ruc,
        CampoDelAdquirente.RazonSocial => CampoDelComprobante.RazonSocial,
        CampoDelAdquirente.DireccionFiscal => CampoDelComprobante.DireccionFiscal,
        _ => throw new ArgumentOutOfRangeException(nameof(campo)),
    };
}
