using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BabelHub.Ecommerce.Infrastructure.Composicion;

/// <summary>
/// Los casos de uso reales que componen las pantallas de gestión (<c>web-paneles-de-gestion</c> T14 a T16). Se llama <b>antes</b> de <see cref="ComposicionDeLosPanelesDeGestion.AgregarContratosPendientesDeLosPaneles"/>, y con el cliente de
/// gestión del Inventario, el catálogo, Pedidos, la lista de sucursales, el actor y las denegaciones ya registrados.
/// </summary>
public static class ComposicionDeLasPantallasDeGestion
{
    public static IServiceCollection AgregarPantallasDeGestionDeLaWeb(this IServiceCollection servicios)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        servicios.TryAddScoped<AutorizadorDeLaGestion>();
        servicios.TryAddScoped<IAlcanceDeGestion, AlcanceDeLaGestionDeLaWeb>();
        servicios.TryAddScoped<IResumenDeSucursal, ResumenDeSucursalDeLaGestion>();
        servicios.TryAddScoped<IInventarioEnPantalla, InventarioDeLaGestion>();
        servicios.TryAddScoped<IAjustesEnPantalla, AjustesDeLaGestion>();
        servicios.TryAddScoped<ITrasladosEnPantalla, TrasladosDeLaGestion>();
        servicios.TryAddScoped<ISucursalesEnPantalla, SucursalesDeLaGestion>();
        servicios.TryAddScoped<IRutasEnPantalla, RutasDeLaGestion>();
        // La búsqueda en los reembolsos (web-busqueda-en-listas): pide IReembolsos (Pagos) e IBusquedaEnPedidos (Pedidos), ya compuestos.
        servicios.TryAddScoped<IReembolsosEnPantalla, ReembolsosDeLaGestion>();
        return servicios;
    }
}
