using BabelHub.Ecommerce.Application.Plataforma;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.Ecommerce.Infrastructure.Plataforma;

/// <summary>
/// Ejecuta un trabajo en su propio alcance de servicios como «sistema», para lo que corre fuera de una solicitud al restaurar y llega desde un singleton sin actor. Sin actor lo fija y lo limpia al terminar, aunque falle; si ya es «sistema» no lo toca; con
/// cualquier otro actor —una solicitud de una persona— se niega: no sirve para elevar. Una prueba de arquitectura limita quién depende de esta clase.
/// </summary>
public sealed class AlcanceComoSistema(IServiceScopeFactory fabrica, IEstablecedorDeActor establecedor)
{
    public async Task<T> Ejecutar<T>(Func<IServiceProvider, CancellationToken, Task<T>> trabajo, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(trabajo);
        await using var alcance = fabrica.CreateAsyncScope();
        var actual = alcance.ServiceProvider.GetRequiredService<IActorActual>().Actual;
        if (actual is not (null or { Tipo: TipoDeActor.Anonimo or TipoDeActor.Sistema }))
        {
            throw new InvalidOperationException("Una solicitud con actor no puede ejecutarse como sistema.");
        }

        var propio = actual is not { Tipo: TipoDeActor.Sistema };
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
