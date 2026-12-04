using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Domain.Envios;

namespace BabelHub.Ecommerce.UnitTests.Envios;

/// <summary>
/// T30 (v0.1.6): la guía con la dirección en cascada (ENV-02, ENV-10, ENV-17, ENV-20): el operador recibe el texto, el distrito, la provincia, la región legible y el código postal; con solo alguno de los tres campos no se llama al
/// operador; y una dirección heredada (sin los tres) genera la guía con la dirección y la región.
/// </summary>
public sealed class DireccionEnCascadaDeEnviosTests
{
    private static Envio Sembrar(EntornoDeEnvios entorno, ContactoDeEntrega contacto)
    {
        var pedidoId = Guid.NewGuid();
        var envio = Envio.Crear(Guid.NewGuid(), pedidoId, "lima-central", [Guid.NewGuid()], EntornoDeEnvios.AhoraInicial);
        entorno.Envios.Sembrar(envio);
        entorno.Contactos.Sembrar(pedidoId, LecturaDelContactoDeEntrega.Disponible(contacto));
        entorno.SembrarPedidoDelEnvio(pedidoId);
        return envio;
    }

    [Fact]
    [Trait("Criterio", "AC-ENV-02")]
    public async Task El_operador_recibe_la_direccion_con_distrito_provincia_region_legible_y_codigo_postal()
    {
        var entorno = new EntornoDeEnvios();
        var envio = Sembrar(entorno, new ContactoDeEntrega("Ana Pérez", "987654321", "Jr. Lima 123", "madre-de-dios", "Tambopata", "Las Piedras", "17001"));

        var resultado = await entorno.SolicitarGuia.Ejecutar(envio.Id);

        Assert.True(resultado.EsExito);
        Assert.Equal("Jr. Lima 123, Las Piedras, Tambopata, Madre de Dios 17001", Assert.Single(entorno.Operador.Recibidas).Direccion);
    }

    [Theory]
    [Trait("Criterio", "AC-ENV-09")]
    [InlineData("Tambopata", "Las Piedras", null, "codigoPostal")]
    [InlineData("Tambopata", null, "17001", "distrito")]
    [InlineData(null, "Las Piedras", "17001", "provincia")]
    public async Task Con_solo_alguno_de_los_tres_campos_se_rechaza_sin_llamar_al_operador(string? provincia, string? distrito, string? codigo, string campo)
    {
        var entorno = new EntornoDeEnvios();
        var envio = Sembrar(entorno, new ContactoDeEntrega("Ana Pérez", "987654321", "Jr. Lima 123", "madre-de-dios", provincia, distrito, codigo));

        var resultado = await entorno.SolicitarGuia.Ejecutar(envio.Id);

        Assert.False(resultado.EsExito);
        Assert.Contains(resultado.Error!.Errores, e => e.Campo == campo);
        Assert.Empty(entorno.Operador.Recibidas);
    }

    [Fact]
    [Trait("Criterio", "AC-ENV-20")]
    public async Task Una_direccion_heredada_sin_los_tres_campos_genera_la_guia_con_la_direccion_y_la_region()
    {
        var entorno = new EntornoDeEnvios();
        var envio = Sembrar(entorno, new ContactoDeEntrega("Ana Pérez", "987654321", "Jr. Lima 123", "san-martin"));

        var resultado = await entorno.SolicitarGuia.Ejecutar(envio.Id);

        Assert.True(resultado.EsExito);
        Assert.Equal("Jr. Lima 123, San Martin", Assert.Single(entorno.Operador.Recibidas).Direccion);
    }

    [Theory]
    [Trait("Criterio", "AC-ENV-17")]
    [InlineData("san-martin", "San Martin")]
    [InlineData("madre-de-dios", "Madre de Dios")]
    [InlineData("la-libertad", "La Libertad")]
    [InlineData("lima", "Lima")]
    public void La_region_legible_se_deriva_del_codigo_sin_tabla_propia(string codigo, string esperado) =>
        Assert.Equal(esperado, BabelHub.Ecommerce.Application.Envios.Interno.SolicitarGuia.RegionLegible(codigo));
}
