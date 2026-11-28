using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BabelHub.Ecommerce.Infrastructure.Catalogo;

/// <summary><see cref="IEdicionesParaLaGestion"/> mientras no exista (<c>web-paneles-de-gestion</c> T11): falla cerrado como «no disponible», nunca «sin coincidencias».</summary>
internal sealed class EdicionesParaLaGestionPendiente : IEdicionesParaLaGestion
{
    private static Task<Resultado<T>> Pendiente<T>() => Task.FromResult(Resultado<T>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "contrato-pendiente")));

    public Task<Resultado<BusquedaDeEdicionesParaLaGestion>> Buscar(string texto, int maximo = IEdicionesParaLaGestion.MaximoDeEdiciones, CancellationToken cancelacion = default) => Pendiente<BusquedaDeEdicionesParaLaGestion>();

    public Task<Resultado<IReadOnlyList<EdicionParaLaGestion>>> Describir(IReadOnlyCollection<Guid> edicionIds, CancellationToken cancelacion = default) => Pendiente<IReadOnlyList<EdicionParaLaGestion>>();
}

/// <summary>El respaldo del contrato de gestión del Catálogo; no pisa a una implementación ya registrada.</summary>
internal static class EdicionesParaLaGestionPendienteExtensiones
{
    public static IServiceCollection AgregarEdicionesParaLaGestionPendientes(this IServiceCollection servicios)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        servicios.TryAddSingleton<IEdicionesParaLaGestion, EdicionesParaLaGestionPendiente>();
        return servicios;
    }
}
