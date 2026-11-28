using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.Ecommerce.Infrastructure.Composicion;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Web;

/// <summary>
/// <c>ecommerce-indicadores</c> KPI-23: el adaptador real de los cálculos limita cuántos leen la base de datos a la vez entre todas las peticiones, para que los indicadores no dejen sin conexiones a las compras. No usa contenedores.
/// </summary>
public sealed class AlcanceDeCalculoPorGrupoTests
{
    private static readonly TimeSpan Margen = TimeSpan.FromSeconds(10);

    private sealed class Servicio;

    [Fact]
    [Trait("Criterio", "AC-KPI-23")]
    public async Task SoloLaMitadDelPozoDeGestionLeeLaBaseALaVez_ElRestoEsperaDentroDeSuPlazo_YLosDelInventarioNoEsperan()
    {
        // La mitad del pozo de gestión (6 conexiones): las páginas y las escrituras conservan la otra mitad.
        const int tope = 3;
        var servicios = new ServiceCollection();
        servicios.AgregarIndicadoresDeLaWeb();
        servicios.AddScoped<Servicio>();
        await using var proveedor = servicios.BuildServiceProvider();
        var alcance = proveedor.GetRequiredService<IAlcanceDeCalculo>();
        var puerta = new TaskCompletionSource();
        var lleno = new TaskCompletionSource();
        var entraron = 0;

        var sobreLaBase = Enumerable.Range(0, 20).Select(_ => alcance.Calcular<Servicio, int>(
            async (_, _) =>
            {
                if (Interlocked.Increment(ref entraron) == tope)
                {
                    lleno.TrySetResult();
                }

                await puerta.Task;
                return 0;
            },
            leeLaBase: true)).ToList();
        await lleno.Task.WaitAsync(Margen);

        Assert.Equal(1, await alcance.Calcular<Servicio, int>((_, _) => Task.FromResult(1), leeLaBase: false).WaitAsync(Margen));
        using var vencido = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => alcance.Calcular<Servicio, int>((_, _) => Task.FromResult(2), leeLaBase: true, vencido.Token));
        Assert.Equal(tope, Volatile.Read(ref entraron));

        puerta.SetResult();
        await Task.WhenAll(sobreLaBase).WaitAsync(Margen);
        Assert.Equal(20, entraron);
    }
}
