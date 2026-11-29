using BabelHub.Ecommerce.Domain.Pagos;

namespace BabelHub.Ecommerce.UnitTests.Pagos;

/// <summary><c>ecommerce-comprobantes</c> T11: la copia congelada de los datos del comprobante en la intención y sus reglas de eliminación propias (CPB-27), también sin contacto de entrega.</summary>
public sealed class ComprobanteDeIntencionTests
{
    private static ComprobanteDeIntencion Boleta(string numero = "12345678") => new(false, "Ana Pérez", DocumentoDeLaIntencion.Dni, numero, null, null, null);

    private static InstantaneaDeIntencion SoloDigital(ComprobanteDeIntencion? comprobante, string huella = "huella-d") =>
        InstantaneaDeIntencion.Crear(
            IntencionesDePrueba.Cuenta,
            TipoDeEntrega.SinEntrega,
            null,
            null,
            [IntencionesDePrueba.Digital()],
            Importe.Cero,
            Importe.De(25m),
            huella,
            IntencionesDePrueba.Texto(),
            IntencionesDePrueba.Texto(),
            IntencionesDePrueba.Texto(),
            contacto: null,
            comprobante: comprobante);

    private static IntencionDePago Abierta() => IntencionDePago.Crear(IntencionesDePrueba.PedidoId, SoloDigital(Boleta()), reservaExpiraEn: null, IntencionesDePrueba.Inicio);

    private static IntencionDePago ConCobro()
    {
        var intencion = Abierta();
        Assert.Equal(ValidacionDelCobro.Permitido, intencion.IniciarCobro(IntencionesDePrueba.Inicio.AddSeconds(30)));
        return intencion;
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-03")]
    public void LaIntencion_CongelaLosDatos_YLosReemplazaConOtraInstantanea()
    {
        var intencion = Abierta();

        Assert.Equal(Boleta(), intencion.Comprobante);
        Assert.False(intencion.CompraAnterior);
        Assert.Equal(ResultadoDeCrear.Reemplazada, intencion.Reemplazar(SoloDigital(Boleta("87654321"), "huella-e"), null, IntencionesDePrueba.Inicio.AddMinutes(1)));
        Assert.Equal(Boleta("87654321"), intencion.Comprobante);
        Assert.DoesNotContain("87654321", intencion.Comprobante!.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("completar")]
    [InlineData("compensar")]
    [InlineData("cancelar")]
    [InlineData("vencer")]
    [InlineData("rechazo-sin-reintento")]
    [InlineData("reabrir")]
    [InlineData("desvincular")]
    [InlineData("tope")]
    [Trait("Criterio", "AC-CPB-27")]
    public void AlResolverse_LosDatosSeEliminan(string caso)
    {
        var ahora = IntencionesDePrueba.Inicio.AddMinutes(1);
        var intencion = caso is "completar" or "compensar" or "rechazo-sin-reintento" ? ConCobro() : Abierta();
        if (caso is "completar" or "compensar")
        {
            Assert.True(intencion.MarcarAprobada(ahora));
        }

        switch (caso)
        {
            case "completar":
                intencion.Completar(ahora);
                break;
            case "compensar":
                intencion.Compensar(ahora);
                break;
            case "cancelar":
                intencion.Cancelar(ahora);
                break;
            case "vencer":
                Assert.True(intencion.CerrarPorVencimiento(IntencionesDePrueba.Inicio.AddDays(1)));
                break;
            case "rechazo-sin-reintento":
                Assert.Equal(EstadoDeIntencion.CerradaSinCobro, intencion.ResolverIntentoSinCobro(IntencionesDePrueba.Inicio.AddDays(1)));
                break;
            case "reabrir":
                intencion.Reabrir();
                break;
            case "desvincular":
                intencion.Desvincular(ahora);
                break;
            default:
                var limite = intencion.CreadaEn + PlazosDelPago.RetencionDelContacto;
                Assert.False(intencion.ComprobanteVencido(limite.AddSeconds(-1)));
                Assert.True(intencion.ComprobanteVencido(limite));
                Assert.True(intencion.LiberarComprobante());
                Assert.False(intencion.LiberarComprobante());
                break;
        }

        Assert.Null(intencion.Comprobante);
    }

    [Theory]
    [InlineData("sin-numero")]
    [InlineData("mezclada")]
    [InlineData("factura-sin-ruc")]
    [InlineData("demasiado-largo")]
    public void LaInstantanea_NoAdmiteDatosIncompletosNiMezclados(string caso)
    {
        var datos = caso switch
        {
            "sin-numero" => Boleta() with { NumeroDeDocumento = null },
            "mezclada" => Boleta() with { Ruc = "20123456786" },
            "factura-sin-ruc" => new ComprobanteDeIntencion(true, null, null, null, null, "Librería S. A.", "Jr. Lima 123, Ayacucho"),
            _ => Boleta(new string('1', 21)),
        };

        Assert.Throws<ArgumentException>(() => SoloDigital(datos));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-27")]
    public void UnRechazoQueAdmiteReintento_ConservaLosDatos()
    {
        var intencion = ConCobro();

        Assert.Equal(EstadoDeIntencion.Abierta, intencion.ResolverIntentoSinCobro(IntencionesDePrueba.Inicio.AddMinutes(1)));
        Assert.Equal(Boleta(), intencion.Comprobante);
    }
}
