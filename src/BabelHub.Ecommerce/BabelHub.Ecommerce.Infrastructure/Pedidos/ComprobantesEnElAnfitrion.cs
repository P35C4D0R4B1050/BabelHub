using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.Ecommerce.Infrastructure.Pedidos;

/// <summary>
/// El paso de restauración de los comprobantes tal como lo ve el ejecutor de pasos, que es un singleton: cada ejecución crea su alcance y fija el actor «sistema», como los trabajos de fondo (CPB-30).
/// </summary>
public sealed class PasoDeRestauracionDeComprobantesEnAlcance(IServiceScopeFactory fabrica, IEstablecedorDeActor actor) : IPasoDeRestauracion
{
    public int Orden => OrdenDePasoDeRestauracion.Pedidos;

    public string Nombre => PasoDeRestauracionDeComprobantes.NombreDelPaso;

    public async Task<ResultadoDePaso> Ejecutar(CancellationToken cancelacion = default)
    {
        actor.Establecer(ActorActual.DelSistema());
        try
        {
            await using var alcance = fabrica.CreateAsyncScope();
            return await alcance.ServiceProvider.GetRequiredService<PasoDeRestauracionDeComprobantes>().Ejecutar(cancelacion).ConfigureAwait(false);
        }
        finally
        {
            actor.Limpiar();
        }
    }
}

/// <summary>
/// La reaplicación al restaurar de una anonimización pedida, para el reaplicador del registro (un singleton sin actor propio): crea su alcance y, si nadie fijó el actor, usa «sistema» y lo limpia al terminar.
/// </summary>
public sealed class AplicadorDeAnonimizacionEnAlcance(IServiceScopeFactory fabrica, IEstablecedorDeActor establecedor) : IAplicadorDeAnonimizacionDeComprobante
{
    public async Task<ResultadoDeAplicacionDeSupresion> Aplicar(string identificadorOpaco, CancellationToken cancelacion = default)
    {
        await using var alcance = fabrica.CreateAsyncScope();
        var propio = alcance.ServiceProvider.GetRequiredService<IActorActual>().Actual is null;
        if (propio)
        {
            establecedor.Establecer(ActorActual.DelSistema());
        }

        try
        {
            return await alcance.ServiceProvider.GetRequiredService<ReaplicarAnonimizacionDeComprobante>().Aplicar(identificadorOpaco, cancelacion).ConfigureAwait(false);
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
