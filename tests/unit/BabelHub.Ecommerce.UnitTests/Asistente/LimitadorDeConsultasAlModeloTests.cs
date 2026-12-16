using BabelHub.Ecommerce.Application.Asistente.Interno;

namespace BabelHub.Ecommerce.UnitTests.Asistente;

public sealed class LimitadorDeConsultasAlModeloTests
{
    [Fact]
    [Trait("Criterio", "AC-ASI-19")]
    public void Tomar_HastaCincoDeDistintosClientes_LasDaYLaSextaNo()
    {
        var limitador = new LimitadorDeConsultasAlModelo(5, 2);
        var turnos = Enumerable.Range(0, 5).Select(_ => limitador.IntentarTomar(Guid.NewGuid())).ToList();

        Assert.All(turnos, Assert.NotNull);
        Assert.Null(limitador.IntentarTomar(Guid.NewGuid()));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-19")]
    public void Tomar_UnTercerTurnoDelMismoCliente_NoLoDa()
    {
        var limitador = new LimitadorDeConsultasAlModelo(5, 2);
        var cliente = Guid.NewGuid();

        Assert.NotNull(limitador.IntentarTomar(cliente));
        Assert.NotNull(limitador.IntentarTomar(cliente));
        Assert.Null(limitador.IntentarTomar(cliente));
        Assert.NotNull(limitador.IntentarTomar(Guid.NewGuid()));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-19")]
    public void Liberar_DevuelveElCupoGlobalYElDelCliente()
    {
        var limitador = new LimitadorDeConsultasAlModelo(1, 1);
        var cliente = Guid.NewGuid();
        var turno = limitador.IntentarTomar(cliente)!;

        turno.Dispose();
        turno.Dispose();

        Assert.NotNull(limitador.IntentarTomar(cliente));
        Assert.Equal(0, limitador.TurnosDisponiblesParaPruebas);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-19")]
    public void Liberar_UnTurnoRechazadoPorElCliente_NoGastaElGlobal()
    {
        var limitador = new LimitadorDeConsultasAlModelo(3, 1);
        var cliente = Guid.NewGuid();
        _ = limitador.IntentarTomar(cliente);

        Assert.Null(limitador.IntentarTomar(cliente));
        Assert.Equal(2, limitador.TurnosDisponiblesParaPruebas);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-19")]
    public async Task Tomar_CincuentaConsultasAlaVez_NuncaHayMasDeCincoNiMasDeDosPorCliente()
    {
        var limitador = new LimitadorDeConsultasAlModelo(5, 2);
        var clientes = Enumerable.Range(0, 10).Select(_ => Guid.NewGuid()).ToArray();
        var enCurso = 0;
        var maximo = 0;
        var porCliente = new int[clientes.Length];
        var maximoPorCliente = 0;
        var concedidos = 0;
        var salida = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var tareas = Enumerable.Range(0, 50).Select(i => Task.Run(async () =>
        {
            var indice = i % clientes.Length;
            await salida.Task;
            using var turno = limitador.IntentarTomar(clientes[indice]);
            if (turno is null)
            {
                return;
            }

            Interlocked.Increment(ref concedidos);
            var ahora = Interlocked.Increment(ref enCurso);
            var delCliente = Interlocked.Increment(ref porCliente[indice]);
            InterlockedMaximo(ref maximo, ahora);
            InterlockedMaximo(ref maximoPorCliente, delCliente);
            await Task.Delay(50);
            Interlocked.Decrement(ref porCliente[indice]);
            Interlocked.Decrement(ref enCurso);
        })).ToArray();

        salida.SetResult();
        await Task.WhenAll(tareas);

        Assert.InRange(maximo, 1, 5);
        Assert.InRange(maximoPorCliente, 1, 2);
        Assert.InRange(concedidos, 1, 50);
        Assert.Equal(5, limitador.TurnosDisponiblesParaPruebas);
    }

    private static void InterlockedMaximo(ref int destino, int valor)
    {
        int actual;
        while (valor > (actual = Volatile.Read(ref destino)) && Interlocked.CompareExchange(ref destino, valor, actual) != actual)
        {
        }
    }
}
