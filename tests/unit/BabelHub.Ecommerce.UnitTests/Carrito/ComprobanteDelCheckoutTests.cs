using BabelHub.Ecommerce.Domain.Carrito;
using CarritoDeDominio = BabelHub.Ecommerce.Domain.Carrito.Carrito;

namespace BabelHub.Ecommerce.UnitTests.Carrito;

/// <summary><c>ecommerce-comprobantes</c> T11: los datos del comprobante en el checkout, su huella y sus reglas de eliminación propias (CPB-27), que no dependen de que haya contacto de entrega.</summary>
public sealed class ComprobanteDelCheckoutTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid Cuenta = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid CarritoId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid Edicion = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    private static readonly Func<string, string> Identidad = s => s;

    private static ComprobanteDelCheckout Boleta(string numero = "12345678") => ComprobanteDelCheckout.DeBoleta("Ana Pérez", DocumentoDelCheckout.Dni, numero);

    private static ComprobanteDelCheckout Factura() => ComprobanteDelCheckout.DeFactura("20123456786", "Librería S. A.", "Jr. Lima 123, Ayacucho");

    private static LineaParaCheckout Digital() => new(Edicion, true, "Digital", "9780000000026", 1, 20m);

    private static (Checkout Checkout, CarritoDeDominio Carrito) Nuevo()
    {
        var checkout = Checkout.Iniciar(Guid.NewGuid(), Cuenta, CarritoId, [Digital()], () => Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), Ahora);
        checkout.Aceptar(TextoLegal.Terminos, "t-1", Ahora);
        checkout.Aceptar(TextoLegal.Privacidad, "p-1", Ahora);
        checkout.Aceptar(TextoLegal.ReembolsoDigital, "r-1", Ahora);
        var carrito = CarritoDeDominio.Crear(CarritoId, PropietarioDelCarrito.DeCuenta(Cuenta), Ahora);
        carrito.Agregar(Edicion, true, 1, Ahora);
        return (checkout, carrito);
    }

    private static (Checkout Checkout, CarritoDeDominio Carrito) EnPago()
    {
        var (checkout, carrito) = Nuevo();
        Assert.Equal(EfectoDeTransicion.Aplicada, checkout.RegistrarComprobante(Boleta(), Ahora).Efecto);
        Assert.Equal(EfectoDeTransicion.Aplicada, checkout.PrepararPasoAlPago(Guid.NewGuid(), [], Identidad, Identidad, carrito, Ahora).Efecto);
        Assert.Equal(EfectoDeTransicion.Aplicada, checkout.ConfirmarEnPago(checkout.PedidoId!.Value, checkout.GeneracionDeReserva, checkout.HuellaDeInstantanea!, Ahora.AddMinutes(15), carrito).Efecto);
        return (checkout, carrito);
    }

    private static (Checkout Checkout, CarritoDeDominio Carrito) Pendiente()
    {
        var (checkout, carrito) = EnPago();
        Assert.Equal(EfectoDeTransicion.Aplicada, checkout.PagoPendiente(checkout.PedidoId!.Value, Ahora.AddMinutes(30), Ahora.AddMinutes(30), Ahora).Efecto);
        return (checkout, carrito);
    }

    [Fact]
    public void LosDatos_SeGuardanEnEdicion_TambienEnUnaCompraSinContacto_YCuentanComoCambioDeLaPersona()
    {
        var (checkout, _) = Nuevo();
        var despues = Ahora.AddDays(1);

        var guardar = checkout.RegistrarComprobante(Factura(), despues);
        var repetir = checkout.RegistrarComprobante(Factura(), despues.AddDays(1));

        Assert.Equal(EfectoDeTransicion.Aplicada, guardar.Efecto);
        Assert.Equal(EfectoDeTransicion.SinCambios, repetir.Efecto);
        Assert.Equal(Factura(), checkout.Comprobante);
        Assert.Null(checkout.Contacto);
        Assert.Equal(despues, checkout.ModificadoPorLaPersonaEn);
    }

    [Fact]
    public void FueraDeLaEdicion_NoSeCambian()
    {
        var (enPago, _) = EnPago();

        Assert.NotNull(enPago.RegistrarComprobante(Factura(), Ahora).Rechazo);
        Assert.Equal(Boleta(), enPago.Comprobante);
    }

    [Fact]
    public void LaHuellaDeLoCongelado_CambiaConLosDatos_YNoCambiaSinEllos()
    {
        string Huella(ComprobanteDelCheckout? datos)
        {
            var (checkout, carrito) = Nuevo();
            if (datos is not null)
            {
                checkout.RegistrarComprobante(datos, Ahora);
            }

            checkout.PrepararPasoAlPago(Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"), [], Identidad, Identidad, carrito, Ahora);
            return checkout.HuellaDeInstantanea!;
        }

        Assert.NotEqual(Huella(null), Huella(Boleta()));
        Assert.NotEqual(Huella(Boleta()), Huella(Boleta("87654321")));
        Assert.NotEqual(Huella(Boleta()), Huella(Factura()));
        Assert.DoesNotContain("|C", Huella(null), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("aprobado")]
    [InlineData("compensado")]
    [InlineData("cerrada")]
    [InlineData("cancelar")]
    [InlineData("reiniciar")]
    [InlineData("vencida-la-reserva")]
    [Trait("Criterio", "AC-CPB-27")]
    public void AlTerminarLaCompra_LosDatosSeEliminan(string caso)
    {
        var (checkout, carrito) = caso is "cancelar" or "reiniciar" ? EnPago() : Pendiente();
        var pedido = checkout.PedidoId!.Value;

        var resultado = caso switch
        {
            "aprobado" => checkout.PagoAprobado(pedido, carrito, Ahora),
            "compensado" => checkout.PagoResuelto(pedido, MotivoDePagoResuelto.Compensado, carrito, Ahora),
            "cerrada" => checkout.CancelarPorIntencionCerrada(pedido, carrito, Ahora),
            "cancelar" => checkout.Volver(carrito, Ahora),
            "reiniciar" => checkout.Reiniciar(carrito, Ahora),
            _ => checkout.PagoResuelto(pedido, MotivoDePagoResuelto.Rechazado, carrito, Ahora.AddHours(1)),
        };

        Assert.Equal(EfectoDeTransicion.Aplicada, resultado.Efecto);
        Assert.Equal(caso switch { "aprobado" => EstadoDelCheckout.Pagado, "reiniciar" => EstadoDelCheckout.Reiniciado, _ => EstadoDelCheckout.Cancelado }, checkout.Estado);
        Assert.Null(checkout.Comprobante);
        Assert.Null(checkout.HuellaDeInstantanea);
    }

    [Theory]
    [InlineData(MotivoDePagoResuelto.Rechazado)]
    [InlineData(MotivoDePagoResuelto.Vencido)]
    [Trait("Criterio", "AC-CPB-27")]
    public void UnIntentoQueAdmiteReintento_ConservaLosDatos(MotivoDePagoResuelto motivo)
    {
        var (checkout, carrito) = Pendiente();

        checkout.PagoResuelto(checkout.PedidoId!.Value, motivo, carrito, Ahora);

        Assert.Equal(EstadoDelCheckout.EnPago, checkout.Estado);
        Assert.Equal(Boleta(), checkout.Comprobante);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-27")]
    public void ConLaIntencionCerradaSinPedido_SeEliminan_SinCambiarElEstado_YSoloLosDeEsaCompra()
    {
        var (checkout, _) = EnPago();
        var pedido = checkout.PedidoId!.Value;

        Assert.Equal(EfectoDeTransicion.NoAplica, checkout.IntencionResueltaSinPedido(Guid.NewGuid(), Ahora).Efecto);
        Assert.Equal(Boleta(), checkout.Comprobante);
        Assert.Equal(EfectoDeTransicion.Aplicada, checkout.IntencionResueltaSinPedido(pedido, Ahora).Efecto);
        Assert.Equal(EfectoDeTransicion.SinCambios, checkout.IntencionResueltaSinPedido(pedido, Ahora).Efecto);

        Assert.Equal(EstadoDelCheckout.EnPago, checkout.Estado);
        Assert.Null(checkout.Comprobante);
        Assert.Null(checkout.HuellaDeInstantanea);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-27")]
    public void MientrasReserva_ElAvisoDeIntencionCerradaEspera()
    {
        var (checkout, carrito) = Nuevo();
        checkout.RegistrarComprobante(Boleta(), Ahora);
        checkout.PrepararPasoAlPago(Guid.NewGuid(), [], Identidad, Identidad, carrito, Ahora);

        Assert.Equal(EstadoDelCheckout.Reservando, checkout.Estado);
        Assert.Equal(EfectoDeTransicion.AunNo, checkout.IntencionResueltaSinPedido(checkout.PedidoId!.Value, Ahora).Efecto);
        Assert.Equal(Boleta(), checkout.Comprobante);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-27")]
    public void ConUnPagoPendiente_CancelarOReiniciarNoLosBorran()
    {
        var (checkout, carrito) = Pendiente();

        Assert.NotNull(checkout.Volver(carrito, Ahora).Rechazo);
        Assert.NotNull(checkout.Reiniciar(carrito, Ahora).Rechazo);
        Assert.Equal(Boleta(), checkout.Comprobante);
    }

    [Theory]
    [InlineData("edicion")]
    [InlineData("pendiente")]
    [Trait("Criterio", "AC-CPB-27")]
    public void ALosTreintaDiasDeLaUltimaModificacion_SeEliminan_EnCualquierEstado(string estado)
    {
        var (checkout, _) = estado == "pendiente" ? Pendiente() : Nuevo();
        checkout.RegistrarComprobante(Boleta(), Ahora);
        var limite = checkout.ModificadoPorLaPersonaEn + Checkout.RetencionDelContacto;

        Assert.False(checkout.ComprobanteVencido(limite.AddSeconds(-1)));
        Assert.Equal(EfectoDeTransicion.NoAplica, checkout.EliminarComprobante(MotivoDeEliminacionDeContacto.Vencido, limite.AddSeconds(-1)).Efecto);
        Assert.True(checkout.ComprobanteVencido(limite));
        Assert.Equal(EfectoDeTransicion.Aplicada, checkout.EliminarComprobante(MotivoDeEliminacionDeContacto.Vencido, limite).Efecto);
        Assert.Null(checkout.Comprobante);
        Assert.Null(checkout.HuellaDeInstantanea);
    }

    [Theory]
    [InlineData(MotivoDeEliminacionDeContacto.CuentaCancelada)]
    [InlineData(MotivoDeEliminacionDeContacto.CuentaReemplazada)]
    [Trait("Criterio", "AC-CPB-27")]
    public void AlCancelarOReemplazarLaCuenta_SeEliminanEnElActo(MotivoDeEliminacionDeContacto motivo)
    {
        var (checkout, _) = Pendiente();

        Assert.Equal(EfectoDeTransicion.Aplicada, checkout.EliminarComprobante(motivo, Ahora).Efecto);
        Assert.Equal(EfectoDeTransicion.SinCambios, checkout.EliminarComprobante(motivo, Ahora).Efecto);
        Assert.Null(checkout.Comprobante);
        Assert.Throws<ArgumentException>(() => checkout.EliminarComprobante(MotivoDeEliminacionDeContacto.PagoAprobado, Ahora));
    }

    [Fact]
    public void LosDatos_SoloExistenCompletos_YNoSeImprimen()
    {
        Assert.Throws<ArgumentException>(() => ComprobanteDelCheckout.DeBoleta(" ", DocumentoDelCheckout.Dni, "12345678"));
        Assert.Throws<ArgumentException>(() => ComprobanteDelCheckout.DeBoleta("Ana", (DocumentoDelCheckout)9, "12345678"));
        Assert.Throws<ArgumentException>(() => ComprobanteDelCheckout.DeFactura("20123456786", new string('a', 201), "Jr. Lima 123"));
        Assert.Throws<ArgumentException>(() => ComprobanteDelCheckout.DeFactura("20123456786", "Librería", "Jr.\nLima"));
        Assert.DoesNotContain("12345678", Boleta().ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Ana", System.Text.Json.JsonSerializer.Serialize(Boleta()), StringComparison.Ordinal);
    }
}
