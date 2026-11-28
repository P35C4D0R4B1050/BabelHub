using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Infrastructure.Catalogo;
using BabelHub.Ecommerce.Infrastructure.Pedidos;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BabelHub.Ecommerce.Infrastructure.Composicion;

/// <summary>
/// El respaldo de los contratos de las pantallas de gestión (<c>web-paneles-de-gestion</c> T09) mientras sus implementaciones se construyen: se llama <b>después</b> de las composiciones reales (nunca pisa una implementación ya
/// registrada) y todos fallan cerrado. <b>En producción no se compone ninguno</b>: si falta una implementación real, el arranque falla nombrándola.
/// </summary>
public static class ComposicionDeLosPanelesDeGestion
{
    private static readonly Type[] Contratos =
    [
        typeof(IClienteDeGestionDelInventario),
        typeof(IEdicionesParaLaGestion),
        typeof(IPedidosParaPanelesDeSucursal),
        typeof(IResumenDeSucursal),
        typeof(IInventarioEnPantalla),
        typeof(IAjustesEnPantalla),
        typeof(ITrasladosEnPantalla),
        typeof(ISucursalesEnPantalla),
        typeof(IRutasEnPantalla),
    ];

    public static IServiceCollection AgregarContratosPendientesDeLosPaneles(this IServiceCollection servicios, bool esProduccion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        if (esProduccion)
        {
            var faltan = Contratos.Where(c => servicios.All(s => s.ServiceType != c)).Select(c => c.Name).ToList();
            return faltan.Count == 0
                ? servicios
                : throw new InvalidOperationException($"En producción no se permiten dobles provisionales de las pantallas de gestión. Falta la implementación real de: {string.Join(", ", faltan)}.");
        }

        servicios.TryAddSingleton<IClienteDeGestionDelInventario, GestionDelInventarioPendiente>();
        servicios.AgregarEdicionesParaLaGestionPendientes();
        servicios.AgregarPedidosParaPanelesDeSucursalPendientes();
        servicios.AgregarPantallasDeGestionPendientes();
        return servicios;
    }
}
