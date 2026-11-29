using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Carrito.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Carrito;

namespace BabelHub.Ecommerce.UnitTests.Carrito;

/// <summary><c>ecommerce-comprobantes</c> T12: guardar los datos del comprobante validándolos por el puerto de quien emite, sin repetir lo escrito (CPB-01, CPB-02).</summary>
public sealed class RegistrarComprobanteTests
{
    private const string Secreto = "47474747";

    private sealed class ReglasDePrueba : IReglasDelComprobante
    {
        public IReadOnlyList<CampoDelComprobante> Invalidos { get; set; } = [];

        public bool NoResponde { get; set; }

        public Resultado<ValidacionDeComprobante> Validar(DatosDeComprobante datos) =>
            NoResponde
                ? Resultado<ValidacionDeComprobante>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "contrato-pendiente"))
                : Resultado<ValidacionDeComprobante>.Exito(new ValidacionDeComprobante(Invalidos.Count == 0 ? datos : null, Invalidos));
    }

    private static async Task<(EntornoDelCarrito Entorno, Checkout Checkout)> ConCheckout()
    {
        var e = EntornoDelCarrito.DeCliente();
        var libro = e.Impreso(10, 37.30m, "Libro");
        await new AgregarLinea(e.Servicios()).Ejecutar(new AgregarLineaEntrada(libro, 1, CodigoDeSucursal: Sucursal.Principal));
        Assert.True((await new IniciarCheckout(e.ServiciosDelCheckout()).Ejecutar(new IniciarCheckoutEntrada())).EsExito);
        return (e, e.Checkouts.Todos.Single());
    }

    private static Task<Resultado<VistaDelCheckout>> Registrar(EntornoDelCarrito e, IReglasDelComprobante? reglas, DatosDeComprobante? datos = null) =>
        new RegistrarComprobante(e.ServiciosDelCheckout(), reglas).Ejecutar(new RegistrarComprobanteEntrada(datos ?? DatosDeComprobante.Boleta("Ana Pérez", TipoDeDocumentoDeCompra.Dni, Secreto)));

    [Fact]
    [Trait("Criterio", "AC-CPB-01")]
    public async Task LosDatosAceptados_SeGuardanYVuelvenEnLaVistaDeSuDueno()
    {
        var (e, checkout) = await ConCheckout();

        var vista = await Registrar(e, new ReglasDePrueba(), DatosDeComprobante.Factura("20123456786", "Librería S. A.", "Jr. Lima 123, Ayacucho"));

        Assert.True(vista.EsExito);
        Assert.Equal("20123456786", checkout.Comprobante!.Ruc);
        Assert.Equal((TipoDeComprobanteDeCompra.Factura, "Librería S. A."), (vista.Valor.Comprobante!.Tipo, vista.Valor.Comprobante.RazonSocial));
        Assert.True((await Registrar(e, new ReglasDePrueba())).EsExito);
        Assert.Equal(Secreto, checkout.Comprobante!.NumeroDeDocumento);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-02")]
    public async Task LosCamposQueNoCumplen_SeExplicanSinRepetirLoEscrito_YNoSeGuardaNada()
    {
        var (e, checkout) = await ConCheckout();
        var reglas = new ReglasDePrueba { Invalidos = [CampoDelComprobante.Nombre, CampoDelComprobante.NumeroDeDocumento] };

        var resultado = await Registrar(e, reglas, DatosDeComprobante.Boleta(" ", TipoDeDocumentoDeCompra.Dni, Secreto));

        Assert.Equal(CategoriaDeError.Validacion, resultado.Error!.Categoria);
        Assert.Equal(["nombre", "numeroDeDocumento"], resultado.Error.Errores.Select(x => x.Campo));
        Assert.DoesNotContain(resultado.Error.Errores, x => x.ToString().Contains(Secreto, StringComparison.Ordinal));
        Assert.Null(checkout.Comprobante);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Criterio", "AC-CPB-02")]
    public async Task SinPoderValidar_ElServicioNoEstaDisponible_YNoSeGuardaNada(bool sinPuerto)
    {
        var (e, checkout) = await ConCheckout();

        var resultado = await Registrar(e, sinPuerto ? null : new ReglasDePrueba { NoResponde = true });

        Assert.Equal(CategoriaDeError.NoDisponible, resultado.Error!.Categoria);
        Assert.Null(checkout.Comprobante);
    }
}
