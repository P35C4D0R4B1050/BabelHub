using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Infrastructure.Web;

namespace BabelHub.IntegrationTests.Web;

/// <summary>
/// La política de privacidad que acompaña a los datos de la boleta o factura (<c>ecommerce-comprobantes</c> T15, CPB-28): qué datos se piden, para qué, quién los ve, cuánto se conservan y qué muestra la verificación.
/// Que la versión cambie con el cuerpo lo comprueba <see cref="ContenidoLegalDeLaTiendaTests"/>.
/// </summary>
public sealed class PoliticaDePrivacidadDelComprobanteTests
{
    [Theory]
    // Qué datos se piden.
    [InlineData("tu nombre y el tipo y número de tu documento de identidad (DNI o carné de extranjería)")]
    [InlineData("para la factura, el RUC, la razón social y la dirección fiscal")]
    [InlineData("Un RUC que empieza con 10 contiene el DNI de su titular")]
    [InlineData("en una boleta con envío a domicilio, la dirección de entrega")]
    // Para qué.
    [InlineData("emitir el documento, guardarlo junto a tu pedido, imprimirlo y comprobar que existe y si sigue vigente")]
    // Quién los ve.
    [InlineData("la administración central")]
    [InlineData("el encargado de una sucursal solo cuando todo el pedido son libros impresos que se recogen en su sucursal")]
    // Cuánto se conservan.
    [InlineData("a lo sumo a los 30 días y al cancelar tu cuenta")]
    [InlineData("se anonimizan al cancelar tu cuenta o a los dos años de la emisión")]
    [InlineData("solicitud tuya de rectificación o de cancelación")]
    // Qué muestra la verificación.
    [InlineData("ve solo el tipo, la serie y el número, la fecha de emisión, el total y el estado")]
    [InlineData("sin tus datos ni los libros comprados")]
    [Trait("Criterio", "AC-CPB-28")]
    public async Task LaPolitica_DescribeLosDatosDelComprobante(string esperado)
    {
        var cuerpo = await new ContenidoDeTextosEmbebido().Obtener(TipoDeTextoLegal.Privacidad);

        Assert.NotNull(cuerpo);
        var seccion = Assert.Single(cuerpo.Secciones, s => s.Titulo.EndsWith("Tu boleta o factura de demostración", StringComparison.Ordinal));
        Assert.Contains(esperado, string.Join('\n', seccion.Parrafos), StringComparison.Ordinal);
    }
}
