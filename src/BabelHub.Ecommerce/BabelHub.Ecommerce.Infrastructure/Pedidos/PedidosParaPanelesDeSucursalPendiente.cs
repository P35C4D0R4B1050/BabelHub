using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BabelHub.Ecommerce.Infrastructure.Pedidos;

/// <summary><see cref="IPedidosParaPanelesDeSucursal"/> mientras no exista (<c>web-paneles-de-gestion</c> T12): falla cerrado como «no disponible», nunca «cero pedidos».</summary>
internal sealed class PedidosParaPanelesDeSucursalPendiente : IPedidosParaPanelesDeSucursal
{
    private static Task<Resultado<T>> Pendiente<T>() => Task.FromResult(Resultado<T>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "contrato-pendiente")));

    public Task<Resultado<int>> ContarPorPreparar(string codigoDeSucursal, CancellationToken cancelacion = default) => Pendiente<int>();

    public Task<Resultado<IReadOnlyDictionary<Guid, string>>> NumerosVisibles(string codigoDeSucursal, IReadOnlyCollection<Guid> pedidoIds, CancellationToken cancelacion = default) => Pendiente<IReadOnlyDictionary<Guid, string>>();
}

/// <summary>El respaldo del contrato de gestión de Pedidos; no pisa a una implementación ya registrada.</summary>
internal static class PedidosParaPanelesDeSucursalPendienteExtensiones
{
    public static IServiceCollection AgregarPedidosParaPanelesDeSucursalPendientes(this IServiceCollection servicios)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        servicios.TryAddSingleton<IPedidosParaPanelesDeSucursal, PedidosParaPanelesDeSucursalPendiente>();
        return servicios;
    }
}
