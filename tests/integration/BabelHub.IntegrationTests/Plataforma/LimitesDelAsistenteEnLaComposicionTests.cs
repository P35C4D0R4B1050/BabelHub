using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Plataforma.Interno;
using BabelHub.Ecommerce.Infrastructure.Composicion;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using BabelHub.IntegrationTests.Api;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Plataforma;

/// <summary>
/// Los límites por cliente del asistente con sus valores por defecto ajustables por configuración (<c>asistente-compra-ia</c> D09, ASI-09): la composición de la Plataforma del E-commerce los aplica al catálogo
/// de políticas, y un valor que no es un entero positivo hace fallar el arranque nombrando la variable.
/// </summary>
public sealed class LimitesDelAsistenteEnLaComposicionTests
{
    [Fact]
    [Trait("Criterio", "AC-ASI-09")]
    public void SinConfiguracion_ElAnfitrionUsa10PorMinutoY100En24Horas()
    {
        using var app = Anfitrion(AnfitrionDelEcommerceTests.ConfiguracionCompleta());
        using var alcance = app.Services.CreateScope();
        var catalogo = alcance.ServiceProvider.GetRequiredService<CatalogoDePoliticas>();

        Assert.Equal(10, catalogo.Obtener(PoliticasDeLimite.AsistentePorClienteMinuto).Maximo);
        Assert.Equal(100, catalogo.Obtener(PoliticasDeLimite.AsistentePorClienteDia).Maximo);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-09")]
    public void ConLaConfiguracion_ElAnfitrionAjustaSoloLosLimitesDelAsistente()
    {
        var configuracion = AnfitrionDelEcommerceTests.ConfiguracionCompleta();
        configuracion[OpcionesDeLimitesDelAsistente.RutaPorMinuto] = "4";
        configuracion[OpcionesDeLimitesDelAsistente.RutaPorDia] = "30";

        using var app = Anfitrion(configuracion);
        using var alcance = app.Services.CreateScope();
        var catalogo = alcance.ServiceProvider.GetRequiredService<CatalogoDePoliticas>();

        var minuto = catalogo.Obtener(PoliticasDeLimite.AsistentePorClienteMinuto);
        Assert.Equal((4, TimeSpan.FromMinutes(1)), (minuto.Maximo, minuto.Ventana));
        var dia = catalogo.Obtener(PoliticasDeLimite.AsistentePorClienteDia);
        Assert.Equal((30, TimeSpan.FromHours(24)), (dia.Maximo, dia.Ventana));
        Assert.Equal(100, catalogo.Obtener(PoliticasDeLimite.SolicitudesPorUsuario).Maximo);
    }

    [Theory]
    [InlineData(OpcionesDeLimitesDelAsistente.RutaPorMinuto, "0")]
    [InlineData(OpcionesDeLimitesDelAsistente.RutaPorMinuto, "-3")]
    [InlineData(OpcionesDeLimitesDelAsistente.RutaPorDia, "diez")]
    [InlineData(OpcionesDeLimitesDelAsistente.RutaPorDia, "2.5")]
    public void ConUnValorQueNoEsUnEnteroPositivo_ElArranqueFalla_NombrandoLaVariable(string ruta, string valor)
    {
        var configuracion = AnfitrionDelEcommerceTests.ConfiguracionCompleta();
        configuracion[ruta] = valor;

        var falla = Assert.Throws<ConfiguracionDeSecretosInvalidaException>(() => OpcionesDelAnfitrionDelEcommerce.Leer(
            new ConfigurationBuilder().AddInMemoryCollection(configuracion).Build(), esProduccion: false, permitirContactoDeEjemplo: true));

        Assert.Contains(LectorDeSecretos.Variable(ruta), falla.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Aplicar_SinLimitesDelAsistenteEnLaLista_NoAgregaNiQuitaPoliticas()
    {
        var otras = new[] { BabelHub.Ecommerce.Domain.Plataforma.PoliticasDeSeguridad.SolicitudesPorUsuario };

        Assert.Equal(otras, new OpcionesDeLimitesDelAsistente(PorMinuto: 2, PorDia: 3).Aplicar(otras));
    }

    private static Microsoft.AspNetCore.Builder.WebApplication Anfitrion(Dictionary<string, string?> configuracion)
    {
        var builder = AnfitrionDelEcommerceTests.Constructor(configuracion, "Development");
        builder.Services.AddSingleton(typeof(ModoDeArranque), ModoDeArranque.Normal);
        builder.Services.AddScoped<EjecutorDePasosDeRestauracion>();
        builder.AgregarEcommerce(ModoDeArranque.Normal);
        return builder.Build();
    }
}
