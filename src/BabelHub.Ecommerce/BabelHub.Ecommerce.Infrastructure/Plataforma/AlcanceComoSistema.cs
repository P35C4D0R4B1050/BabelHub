using BabelHub.Ecommerce.Application.Plataforma;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.Ecommerce.Infrastructure.Plataforma;

/// <summary>
/// Ejecuta un trabajo en su propio alcance de servicios como «sistema», para lo que corre fuera de una solicitud al restaurar y llega desde un singleton sin actor. Si el actor ya es «sistema» no lo toca; si no, lo fija y lo limpia al terminar, aunque falle.
/// </summary>
public sealed class AlcanceComoSistema(IServiceScopeFactory fabrica, IEstablecedorDeActor establecedor)
{
    public async Task<T> Ejecutar<T>(Func<IServiceProvider, CancellationToken, Task<T>> trabajo, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(trabajo);
        await using var alcance = fabrica.CreateAsyncScope();
        var propio = alcance.ServiceProvider.GetRequiredService<IActorActual>().Actual is not { Tipo: TipoDeActor.Sistema };
        if (propio)
        {
            establecedor.Establecer(ActorActual.DelSistema());
        }

        try
        {
            return await trabajo(alcance.ServiceProvider, cancelacion).ConfigureAwait(false);
        }
        finally
        {
            if (propio)
            {
                establecedor.Limpiar();
            }
        }
    }
}
