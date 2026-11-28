using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Api;

/// <summary><c>web-paneles-de-gestion</c> T14 a T16: el host real resuelve las seis pantallas con sus implementaciones, no con un doble provisional. Sin base de datos: no se abre ninguna conexión.</summary>
public sealed class ComposicionDeLasPantallasDeGestionEnElHostTests
{
    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task LasPantallasDeGestionYLoQueLeenSeResuelvenEnElHost_SinDoblesProvisionales()
    {
        await using var app = AnfitrionDelEcommerceTests.Compuesto();
        await using var alcance = app.Services.CreateAsyncScope();
        Type[] contratos =
        [
            typeof(IResumenDeSucursal), typeof(IInventarioEnPantalla), typeof(IAjustesEnPantalla), typeof(ITrasladosEnPantalla), typeof(ISucursalesEnPantalla), typeof(IRutasEnPantalla),
            typeof(IClienteDeGestionDelInventario), typeof(IEdicionesParaLaGestion), typeof(IPedidosParaPanelesDeSucursal),
        ];

        var resueltos = contratos.Select(c => alcance.ServiceProvider.GetRequiredService(c)).ToList();

        Assert.DoesNotContain(resueltos, r => r.GetType().Name.Contains("Pendiente", StringComparison.Ordinal));
        Assert.IsType<HttpClienteDeGestionDelInventario>(alcance.ServiceProvider.GetRequiredService<IClienteDeGestionDelInventario>());
    }
}
