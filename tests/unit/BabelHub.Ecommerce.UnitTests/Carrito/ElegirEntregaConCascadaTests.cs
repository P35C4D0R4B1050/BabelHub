using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Carrito.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Carrito;
using TipoDeEntrega = BabelHub.Ecommerce.Domain.Carrito.TipoDeEntrega;

namespace BabelHub.Ecommerce.UnitTests.Carrito;

/// <summary>
/// T72 (v0.1.6): la cascada región → provincia → distrito con código postal en <c>ElegirEntrega</c> (CAR-51 a CAR-55, CAR-60): el servidor valida la combinación contra el catálogo, guarda los valores canónicos, atiende una región sin
/// sucursal y no repite en el error el valor recibido; y una dirección heredada vuelve a pedirse (CAR-56).
/// </summary>
public sealed class ElegirEntregaConCascadaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 2, 15, 0, 0, TimeSpan.Zero);

    private static async Task<(EntornoDelCarrito Entorno, Checkout Checkout)> ConCheckout()
    {
        var e = EntornoDelCarrito.DeCliente();
        var libro = e.Impreso(10, 40m, "Libro");
        await new AgregarLinea(e.Servicios()).Ejecutar(new AgregarLineaEntrada(libro, 1, CodigoDeSucursal: Sucursal.Principal));
        Assert.True((await new IniciarCheckout(e.ServiciosDelCheckout()).Ejecutar(new IniciarCheckoutEntrada())).EsExito);
        e.Inventario.ReiniciarContadores();
        return (e, e.Checkouts.Todos.Single());
    }

    private static Task<Resultado<VistaDelCheckout>> Elegir(EntornoDelCarrito e, string? region, string? provincia, string? distrito, string? codigo) =>
        new ElegirEntrega(e.ServiciosDelCheckout()).Ejecutar(new ElegirEntregaEntrada(TipoDeEntregaDeCompra.Domicilio, new ContactoDeCompra("Ana Pérez", "987654321", "Jr. Lima 123", region, provincia, distrito, codigo)));

    [Fact]
    [Trait("Criterio", "AC-CAR-44")]
    [Trait("Criterio", "AC-CAR-52")]
    public async Task Una_combinacion_valida_se_guarda_con_los_nombres_canonicos_y_sin_ubigeo()
    {
        var (e, checkout) = await ConCheckout();

        var resultado = await Elegir(e, "ayacucho", " huamanga ", "AYACUCHO", "05002");

        Assert.True(resultado.EsExito);
        var direccion = checkout.Contacto!.Direccion;
        Assert.Equal(("ayacucho", "Huamanga", "Ayacucho", "05002"), (direccion.Region, direccion.Provincia, direccion.Distrito, direccion.CodigoPostal));
        Assert.DoesNotContain(typeof(DireccionDeEntrega).GetProperties(), p => p.Name.Contains("Ubigeo", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-43")]
    [Trait("Criterio", "AC-CAR-49")]
    public async Task Una_region_sin_sucursal_se_atiende_a_domicilio_y_el_inventario_recibe_solo_su_codigo()
    {
        var (e, checkout) = await ConCheckout();

        var resultado = await Elegir(e, "tumbes", "Tumbes", "Tumbes", "24001");

        Assert.True(resultado.EsExito);
        Assert.Equal(TipoDeEntrega.Domicilio, checkout.TipoDeEntrega);
        Assert.Equal((TipoDeEntrega.Domicilio, "tumbes"), (e.Inventario.UltimaEntregaPrevia!.Tipo, e.Inventario.UltimaEntregaPrevia.RegionDeEntrega));
    }

    [Theory]
    [Trait("Criterio", "AC-CAR-44")]
    [InlineData("ayacucho", "Lima", "Lima", "provincia")]
    [InlineData("ayacucho", "Huamanga", "Huanta", "distrito")]
    [InlineData("lima", "Huamanga", "Ayacucho", "provincia")]
    [InlineData("atlantida", "Huamanga", "Ayacucho", "region")]
    [InlineData("Ayacucho", "Huamanga", "Ayacucho", "region")]
    public async Task Una_combinacion_inexistente_se_rechaza_en_el_servidor_sin_guardar_nada(string region, string provincia, string distrito, string campo)
    {
        var (e, checkout) = await ConCheckout();

        var resultado = await Elegir(e, region, provincia, distrito, "05001");

        Assert.Equal(CategoriaDeError.Validacion, resultado.Error!.Categoria);
        Assert.Contains(resultado.Error.Errores, x => x.Campo == campo && x.Clave == "formato-invalido");
        Assert.Null(checkout.TipoDeEntrega);
        Assert.Null(checkout.Contacto);
        Assert.Equal(0, e.Inventario.ConsultasPrevias);
    }

    [Theory]
    [Trait("Criterio", "AC-CAR-43")]
    [InlineData(null, null, null, "region")]
    [InlineData("ayacucho", null, null, "provincia")]
    [InlineData("ayacucho", "Huamanga", null, "distrito")]
    [InlineData("ayacucho", "Huamanga", " ", "distrito")]
    public async Task Las_tres_listas_son_obligatorias(string? region, string? provincia, string? distrito, string campo)
    {
        var (e, _) = await ConCheckout();

        var resultado = await Elegir(e, region, provincia, distrito, "05001");

        Assert.Contains(resultado.Error!.Errores, x => x.Campo == campo && x.Clave == "obligatorio");
    }

    [Theory]
    [Trait("Criterio", "AC-CAR-45")]
    [InlineData(null, "obligatorio")]
    [InlineData("", "obligatorio")]
    [InlineData("0500", "formato-invalido")]
    [InlineData("0500A", "formato-invalido")]
    [InlineData("05001\n", "formato-invalido")]
    [InlineData("٠٥٠٠١", "formato-invalido")]
    public async Task El_codigo_postal_es_obligatorio_y_de_cinco_digitos_y_el_error_no_repite_el_valor(string? codigo, string clave)
    {
        var (e, checkout) = await ConCheckout();

        var resultado = await Elegir(e, "ayacucho", "Huamanga", "Ayacucho", codigo);

        var error = Assert.Single(resultado.Error!.Errores);
        Assert.Equal(("codigoPostal", clave), (error.Campo, error.Clave));
        Assert.DoesNotContain(string.IsNullOrEmpty(codigo) ? "\0" : codigo, error.Clave, StringComparison.Ordinal);
        Assert.Null(checkout.Contacto);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-45")]
    public async Task El_codigo_postal_editable_se_acepta_aunque_no_figure_en_el_catalogo_del_distrito()
    {
        var (e, checkout) = await ConCheckout();

        var resultado = await Elegir(e, "ayacucho", "Huanta", "Luricocha", "05199");

        Assert.True(resultado.EsExito);
        Assert.Equal("05199", checkout.Contacto!.Direccion.CodigoPostal);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-52")]
    public async Task Ningun_error_de_campo_contiene_el_valor_enviado()
    {
        var (e, _) = await ConCheckout();

        var resultado = await Elegir(e, "ayacucho", "ProvinciaSecreta", "DistritoSecreto", "99999");

        var texto = string.Join('|', resultado.Error!.Errores.Select(x => $"{x.Campo}:{x.Clave}"));
        Assert.DoesNotContain("Secreta", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("Secreto", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("99999", texto, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-47")]
    public void Un_checkout_en_edicion_con_direccion_heredada_vuelve_a_pedir_la_entrega_y_uno_en_pago_la_conserva()
    {
        var enEdicion = Guardado(EstadoDelCheckout.EnEdicion);
        var enPago = Guardado(EstadoDelCheckout.EnPago);

        Assert.Null(enEdicion.Contacto);
        Assert.Null(enEdicion.TipoDeEntrega);
        Assert.Null(enEdicion.RegionDeEntrega);
        Assert.True(enPago.Contacto!.Direccion.EsHeredada);
        Assert.Equal(TipoDeEntrega.Domicilio, enPago.TipoDeEntrega);
        Assert.Equal("ayacucho", enPago.RegionDeEntrega);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-46")]
    public async Task La_direccion_en_cascada_viaja_en_la_vista_y_deja_de_existir_con_el_contacto_al_cambiar_a_recojo()
    {
        var (e, checkout) = await ConCheckout();

        var elegida = await Elegir(e, "ayacucho", "Huamanga", "Ayacucho", "05001");
        var contacto = elegida.Valor.Contacto!;
        Assert.Equal(("Huamanga", "Ayacucho", "05001"), (contacto.Provincia, contacto.Distrito, contacto.CodigoPostal));
        Assert.DoesNotContain("Huamanga", contacto.ToString() + System.Text.Json.JsonSerializer.Serialize(contacto), StringComparison.Ordinal);

        var recojo = await new ElegirEntrega(e.ServiciosDelCheckout()).Ejecutar(new ElegirEntregaEntrada(TipoDeEntregaDeCompra.Recojo));

        Assert.True(recojo.EsExito);
        Assert.Null(checkout.Contacto);
        Assert.Null(checkout.RegionDeEntrega);
        Assert.Null(recojo.Valor.Contacto);
    }

    private static Checkout Guardado(EstadoDelCheckout estado) => Checkout.Restaurar(new DatosGuardadosDelCheckout
    {
        Id = Guid.NewGuid(),
        CuentaId = Guid.NewGuid(),
        CarritoId = Guid.NewGuid(),
        Estado = estado,
        Version = 3,
        CreadoEn = Ahora,
        ModificadoPorLaPersonaEn = Ahora,
        PasoDeEdicion = PasoDelCheckout.DatosYAceptaciones,
        Lineas = [LineaDelCheckout.Restaurar(Guid.NewGuid(), Guid.NewGuid(), false, "Libro", "9780000000019", 1, 50m, null, null, null, null, Guid.NewGuid(), "ayacucho")],
        TipoDeEntrega = TipoDeEntrega.Domicilio,
        RegionDeEntrega = "ayacucho",
        ContactoNombre = "Ana Pérez",
        ContactoTelefono = "987654321",
        ContactoDireccion = "Jr. Lima 123",
        PedidoId = estado == EstadoDelCheckout.EnEdicion ? null : Guid.NewGuid(),
        EnvioCongelado = estado == EstadoDelCheckout.EnEdicion ? null : 30m,
        TotalCongelado = estado == EstadoDelCheckout.EnEdicion ? null : 80m,
    });
}
