using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.Ecommerce.Infrastructure.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BabelHub.Ecommerce.Infrastructure.Composicion;

/// <summary>
/// El respaldo de los contratos de los indicadores (<c>ecommerce-indicadores</c> T03) mientras sus implementaciones se construyen: se llama <b>después</b> de las composiciones reales (nunca pisa una implementación ya registrada) y todos
/// fallan cerrado como «servicio no disponible», nunca con una cifra ni un archivo. <b>En producción no se compone ninguno</b>: si falta una implementación real, el arranque falla nombrándola.
/// </summary>
public static class ComposicionDeLosIndicadores
{
    private static readonly Type[] Contratos = [typeof(ICifrasDeCobros), typeof(ICifrasDeReembolsos), typeof(ICifrasDeVentas), typeof(IIndicadores)];

    /// <summary>
    /// La composición real de los indicadores (T11, T12), que el anfitrión llama <b>antes</b> de <see cref="AgregarContratosPendientesDeLosIndicadores"/> y con las cifras de Pagos y Pedidos, el catálogo, los dos clientes del Inventario, el
    /// actor y las denegaciones ya registrados.
    /// </summary>
    public static IServiceCollection AgregarIndicadoresDeLaWeb(this IServiceCollection servicios)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        servicios.TryAddScoped<AutorizadorDeLaGestion>();
        servicios.TryAddSingleton(new OpcionesDeIndicadores());
        servicios.TryAddSingleton<IAlcanceDeCalculo, AlcanceDeCalculoPorGrupo>();
        servicios.TryAddScoped<IndicadoresDeLaWeb>();
        servicios.TryAddScoped<IIndicadores>(sp => sp.GetRequiredService<IndicadoresDeLaWeb>());
        return servicios;
    }

    public static IServiceCollection AgregarContratosPendientesDeLosIndicadores(this IServiceCollection servicios, bool esProduccion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        if (esProduccion)
        {
            var faltan = Contratos.Where(c => servicios.All(s => s.ServiceType != c)).Select(c => c.Name).ToList();
            return faltan.Count == 0
                ? servicios
                : throw new InvalidOperationException($"En producción no se permiten dobles provisionales de los indicadores. Falta la implementación real de: {string.Join(", ", faltan)}.");
        }

        servicios.TryAddSingleton<ICifrasDeCobros, CifrasDePagosPendientes>();
        servicios.TryAddSingleton<ICifrasDeReembolsos, CifrasDePagosPendientes>();
        servicios.TryAddSingleton<ICifrasDeVentas, CifrasDeVentasPendientes>();
        servicios.TryAddSingleton<IIndicadores, IndicadoresPendientes>();
        return servicios;
    }

    private static Task<Resultado<T>> Pendiente<T>() => Task.FromResult(Resultado<T>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "contrato-pendiente")));

    private sealed class CifrasDePagosPendientes : ICifrasDeCobros, ICifrasDeReembolsos
    {
        public Task<Resultado<IReadOnlyList<CobroAprobado>>> Aprobados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default) => Pendiente<IReadOnlyList<CobroAprobado>>();

        public Task<Resultado<IReadOnlyList<ReembolsoCompletado>>> Completados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default) =>
            Pendiente<IReadOnlyList<ReembolsoCompletado>>();
    }

    private sealed class CifrasDeVentasPendientes : ICifrasDeVentas
    {
        public Task<Resultado<VentasDeLosCobros>> Ventas(IReadOnlyCollection<CobroDeUnPedido> cobros, string? codigoDeSucursal, CancellationToken cancelacion = default) => Pendiente<VentasDeLosCobros>();

        public Task<Resultado<IReadOnlyList<PedidosEnUnEstado>>> PedidosPorEstado(DateTimeOffset desde, DateTimeOffset hasta, string? codigoDeSucursal, CancellationToken cancelacion = default) =>
            Pendiente<IReadOnlyList<PedidosEnUnEstado>>();

        public Task<Resultado<IReadOnlyList<LineaClasificada>>> ClasificarLineas(IReadOnlyCollection<Guid> lineaIds, string? codigoDeSucursal, CancellationToken cancelacion = default) =>
            Pendiente<IReadOnlyList<LineaClasificada>>();
    }

    private sealed class IndicadoresPendientes : IIndicadores
    {
        public Task<Resultado<IndicadoresEnPantalla>> Consultar(ConsultaDeIndicadores consulta, CancellationToken cancelacion = default) => Pendiente<IndicadoresEnPantalla>();

        public Task<Resultado<ArchivoDeIndicadores>> Descargar(DescargaDeIndicadores descarga, CancellationToken cancelacion = default) => Pendiente<ArchivoDeIndicadores>();
    }
}
