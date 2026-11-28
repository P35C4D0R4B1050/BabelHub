using BabelHub.Ecommerce.Application.Web.Interno;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.Ecommerce.Infrastructure.Web;

/// <summary>
/// <see cref="IAlcanceDeCalculo"/> con un ámbito de dependencias por cálculo, que se cierra cuando el cálculo termina (aunque quien lo esperaba ya haya dejado de hacerlo). No fija ningún actor: el de la petición, su origen y su credencial se
/// leen del flujo asíncrono.
/// </summary>
internal sealed class AlcanceDeCalculoPorGrupo(IServiceScopeFactory fabrica) : IAlcanceDeCalculo
{
    public async Task<T> Calcular<TServicio, T>(Func<TServicio, CancellationToken, Task<T>> calculo, CancellationToken cancelacion = default)
        where TServicio : notnull
    {
        ArgumentNullException.ThrowIfNull(calculo);
        await using var ambito = fabrica.CreateAsyncScope();
        // En otro hilo: un cálculo que no ceda no impide que corran los demás ni que venza su plazo.
        return await Task.Run(() => calculo(ambito.ServiceProvider.GetRequiredService<TServicio>(), cancelacion), cancelacion).ConfigureAwait(false);
    }
}
