using BabelHub.Ecommerce.Application.Web.Interno;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.Ecommerce.Infrastructure.Web;

/// <summary>
/// <see cref="IAlcanceDeCalculo"/> con un ámbito de dependencias por cálculo, que se cierra cuando el cálculo termina (aunque quien lo esperaba ya haya dejado de hacerlo). No fija ningún actor: el de la petición, su origen y su credencial se
/// leen del flujo asíncrono. Los cálculos que leen la base de datos comparten
/// <see cref="SobreLaBaseALaVez"/> turnos en todo el proceso, y el turno se suelta cuando el cálculo termina de verdad, no cuando se deja de esperarlo.
/// </summary>
internal sealed class AlcanceDeCalculoPorGrupo(IServiceScopeFactory fabrica) : IAlcanceDeCalculo, IDisposable
{
    /// <summary>La mitad de las conexiones de la gestión, el único proceso que sirve los indicadores: las otras quedan para el resto del personal (KPI-23).</summary>
    internal const int SobreLaBaseALaVez = Composicion.BasesDelEcommerce.MaximoDeConexionesDeLaGestion / 2;

    private readonly SemaphoreSlim _turnos = new(SobreLaBaseALaVez);

    public async Task<T> Calcular<TServicio, T>(Func<TServicio, CancellationToken, Task<T>> calculo, bool leeLaBase, CancellationToken cancelacion = default)
        where TServicio : notnull
    {
        ArgumentNullException.ThrowIfNull(calculo);
        if (leeLaBase)
        {
            await _turnos.WaitAsync(cancelacion).ConfigureAwait(false);
        }

        try
        {
            await using var ambito = fabrica.CreateAsyncScope();
            // En otro hilo: un cálculo que no ceda no impide que corran los demás ni que venza su plazo.
            return await Task.Run(() => calculo(ambito.ServiceProvider.GetRequiredService<TServicio>(), cancelacion), cancelacion).ConfigureAwait(false);
        }
        finally
        {
            if (leeLaBase)
            {
                _turnos.Release();
            }
        }
    }

    public void Dispose() => _turnos.Dispose();
}
