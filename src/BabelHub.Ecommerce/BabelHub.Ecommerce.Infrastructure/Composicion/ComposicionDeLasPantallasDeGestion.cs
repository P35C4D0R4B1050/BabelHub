using BabelHub.Ecommerce.Application.Plataforma;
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
    /// <summary>El cupo propio de las sugerencias (BUS-22), que la Presentación reserva en lugar de los límites generales.</summary>
    public static IServiceCollection AgregarCupoDeSugerencias(this IServiceCollection servicios)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        servicios.TryAddScoped<ICupoDeSugerencias, CupoDeSugerencias>();
        return servicios;
    }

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
        // Las sugerencias de todas las listas (T08): reúne a los dueños que registra cada módulo y suma a Web como dueña de las suyas.
        servicios.AgregarCupoDeSugerencias();
        servicios.TryAddScoped<ISugerenciasDeBusqueda, SugerenciasDeLaBusqueda>();
        servicios.TryAddEnumerable(ServiceDescriptor.Scoped<IProveedorDeSugerencias, ProveedorDeSugerenciasDeLaGestion>());
        return servicios;
    }
}
