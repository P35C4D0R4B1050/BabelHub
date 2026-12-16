using BabelHub.Ecommerce.Application.Asistente.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Asistente;
using BabelHub.Ecommerce.Infrastructure.Composicion;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Asistente;

/// <summary>Las combinaciones de arranque del asistente (T14, D11; AC-ASI-07, AC-ASI-25): adaptador, entorno, modo, apagado, llave y almacén.</summary>
public sealed class ComposicionDelAsistenteTests
{
    // La llave ficticia se arma al correr: ningún escáner de secretos la confunde con una real.
    private static readonly string LlaveFicticia = string.Concat("sk-", "ant-", "ficticia-para-pruebas-", Guid.NewGuid().ToString("N"));

    private static (AsistenteCompuesto Compuesto, ServiceCollection Servicios) Componer(
        Dictionary<string, string?> valores, string entorno = "Production", bool sinLlamadasReales = false, bool conAlmacen = true)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
        var servicios = new ServiceCollection();
        var compuesto = servicios.AgregarAsistente(configuracion, entorno, sinLlamadasReales, conAlmacen);
        return (compuesto, servicios);
    }

    private static Type? Proveedor(ServiceCollection servicios) =>
        servicios.LastOrDefault(s => s.ServiceType == typeof(IProveedorDeLenguaje)) is { } d ? d.ImplementationType ?? d.ImplementationFactory?.Method.ReturnType : null;

    [Fact]
    [Trait("Criterio", "AC-ASI-25")]
    public void SinConfiguracion_ElAdaptadorEsElNuloYElAsistenteQuedaApagado()
    {
        var (compuesto, servicios) = Componer([]);

        Assert.Equal(AdaptadorDelAsistente.Nulo, compuesto.Adaptador);
        Assert.False(compuesto.Activo);
        Assert.Equal(typeof(NuloProveedorDeLenguaje), Proveedor(servicios));
    }

    [Theory]
    [Trait("Criterio", "AC-ASI-25")]
    [InlineData("false", false)]
    [InlineData("true", true)]
    [InlineData(null, true)]
    public void Activo_EnciendeOApagaElSimulado(string? activo, bool esperado)
    {
        var (compuesto, servicios) = Componer(new() { ["Asistente:Adaptador"] = "Simulado", ["Asistente:Activo"] = activo }, "Test");

        Assert.Equal(esperado, compuesto.Activo);
        Assert.Equal(esperado, servicios.BuildServiceProvider().GetRequiredService<OpcionesDelAsistente>().Activo);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void ElSimulado_FueraDeDevelopmentYTest_ImpideArrancar(string entorno)
    {
        var error = Assert.Throws<ConfiguracionDelAsistenteInvalidaException>(() => Componer(new() { ["Asistente:Adaptador"] = "Simulado" }, entorno));

        Assert.Contains("BABELHUB__Asistente__Adaptador", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Simulado")]
    [InlineData("Claude")]
    public void EnRestauracionYEnsayo_SiempreEsElNulo(string adaptador)
    {
        var (compuesto, servicios) = Componer(new() { ["Asistente:Adaptador"] = adaptador, ["Asistente:Credencial:Llave"] = LlaveFicticia, ["Asistente:TransferenciaAutorizada"] = "true" }, sinLlamadasReales: true);

        Assert.True(compuesto.EsNulo);
        Assert.False(compuesto.Activo);
        Assert.Equal(typeof(NuloProveedorDeLenguaje), Proveedor(servicios));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-07")]
    public void Claude_SinLlaveNiTransferencia_ImpideArrancarNombrandoLasVariables()
    {
        var error = Assert.Throws<ConfiguracionDelAsistenteInvalidaException>(() => Componer(new() { ["Asistente:Adaptador"] = "Claude" }));

        Assert.Contains("BABELHUB__Asistente__Credencial__Llave", error.Message, StringComparison.Ordinal);
        Assert.Contains("BABELHUB__Asistente__TransferenciaAutorizada", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Claude_ConUnHostPropioEnProduccion_ImpideArrancarSinMostrarLaLlave()
    {
        var error = Assert.Throws<ConfiguracionDelAsistenteInvalidaException>(() => Componer(new()
        {
            ["Asistente:Adaptador"] = "Claude",
            ["Asistente:Credencial:Llave"] = LlaveFicticia,
            ["Asistente:TransferenciaAutorizada"] = "true",
            ["Asistente:Host"] = "https://otro.example",
        }));

        Assert.Contains("BABELHUB__Asistente__Host", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(LlaveFicticia, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-07")]
    public void Claude_Completo_ComponeElProveedorRealConElHostConstante()
    {
        var (compuesto, servicios) = Componer(new()
        {
            ["Asistente:Adaptador"] = "Claude",
            ["Asistente:Credencial:Llave"] = LlaveFicticia,
            ["Asistente:TransferenciaAutorizada"] = "true",
        });
        servicios.AddSingleton<IReloj>(new RelojDeLima(DateTimeOffset.UnixEpoch));

        var opciones = servicios.BuildServiceProvider().GetRequiredService<OpcionesDeClaude>();

        Assert.Equal(AdaptadorDelAsistente.Claude, compuesto.Adaptador);
        Assert.True(compuesto.Activo);
        Assert.Equal(new Uri("https://api.anthropic.com"), opciones.HostEfectivo);
        Assert.Equal("claude-haiku-5-5", opciones.Modelo);
        Assert.DoesNotContain(LlaveFicticia, opciones.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public void EncendidoSinAlmacenDeContadoresFueraDeDesarrollo_ImpideArrancar()
    {
        Assert.Throws<ConfiguracionDelAsistenteInvalidaException>(() => Componer(new()
        {
            ["Asistente:Adaptador"] = "Claude",
            ["Asistente:Credencial:Llave"] = LlaveFicticia,
            ["Asistente:TransferenciaAutorizada"] = "true",
        }, conAlmacen: false));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public void EnTestSinAlmacen_UsaElContadorEnMemoria()
    {
        var (_, servicios) = Componer(new() { ["Asistente:Adaptador"] = "Simulado" }, "Test", conAlmacen: false);

        Assert.Equal(typeof(MemoriaContadorDeGastoDelAsistente), servicios.Last(s => s.ServiceType == typeof(IContadorDeGastoDelAsistente)).ImplementationType);
    }

    [Theory]
    [InlineData("Asistente:Adaptador", "Otro")]
    [InlineData("Asistente:Activo", "quizas")]
    [InlineData("Asistente:Gasto:TopeEnDolares", "-1")]
    [InlineData("Asistente:Simulado:Modo", "Roto")]
    public void UnValorInvalido_ImpideArrancarNombrandoLaVariable(string ruta, string valor)
    {
        var valores = new Dictionary<string, string?> { ["Asistente:Adaptador"] = "Simulado", [ruta] = valor };

        var error = Assert.Throws<ConfiguracionDelAsistenteInvalidaException>(() => Componer(valores, "Test"));

        Assert.Contains("BABELHUB__" + ruta.Replace(":", "__", StringComparison.Ordinal), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public void ElTopeYLosPrecios_SeLeenDeLaConfiguracion()
    {
        var (_, servicios) = Componer(new() { ["Asistente:Adaptador"] = "Simulado", ["Asistente:Gasto:TopeEnDolares"] = "0.5", ["Asistente:Gasto:PrecioDeSalida"] = "0.6" }, "Test");

        var opciones = servicios.BuildServiceProvider().GetRequiredService<OpcionesDelAsistente>();

        Assert.Equal(500_000, opciones.TopeDiario.Microdolares);
        Assert.Equal(0.6m, opciones.Precios.Salida);
    }
}
