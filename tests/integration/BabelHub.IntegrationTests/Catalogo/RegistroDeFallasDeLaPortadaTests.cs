using System.Collections.Concurrent;
using System.Diagnostics;
using BabelHub.Ecommerce.Application.Auditoria.Interno;
using BabelHub.Ecommerce.Application.Catalogo.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Auditoria;
using BabelHub.Ecommerce.Infrastructure.Catalogo;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using AlertaAgrupada = BabelHub.Ecommerce.Domain.Auditoria.AlertaDeSeguridad;

namespace BabelHub.IntegrationTests.Catalogo;

/// <summary>El registro de las fallas de la portada contra el publicador real de <c>Auditoria</c> (D04; MUE-17, AUD-29, AM50), con un almacén de alertas lento, caído o sano.</summary>
public sealed class RegistroDeFallasDeLaPortadaTests
{
    private sealed class Reloj : IReloj
    {
        public DateTimeOffset Ahora { get; set; } = new(2026, 11, 14, 15, 0, 0, TimeSpan.Zero);

        public DateOnly HoyEnLima => DateOnly.FromDateTime(Ahora.ToOffset(TimeSpan.FromHours(-5)).DateTime);
    }

    private sealed class UnidadDirecta : IUnidadDeTrabajo
    {
        public Task<T> Ejecutar<T>(Func<CancellationToken, Task<T>> trabajo, CancellationToken cancelacion = default) => trabajo(cancelacion);

        public Task EjecutarComo(EsquemaDeModulo esquema, Func<CancellationToken, Task> bloque, CancellationToken cancelacion = default) => bloque(cancelacion);
    }

    private sealed class Almacen : IAlmacenDeAlertas
    {
        private readonly ConcurrentDictionary<string, AlertaAgrupada> _alertas = new();
        private int _escrituras;

        public TaskCompletionSource? Detenido { get; set; }

        public bool Caido { get; set; }

        public int Intentos => Volatile.Read(ref _escrituras);

        public IReadOnlyCollection<AlertaAgrupada> Alertas => _alertas.Values.ToList();

        public async Task<AlertaAgrupada?> UltimaDelMotivoParaActualizar(ServicioDeOrigen servicio, string motivo, CancellationToken cancelacion = default)
        {
            Interlocked.Increment(ref _escrituras);
            if (Detenido is { } detenido)
            {
                await detenido.Task.WaitAsync(cancelacion);
            }

            if (Caido)
            {
                throw new InvalidOperationException("El almacén de alertas no responde.");
            }

            return _alertas.Values.Where(a => a.Motivo == motivo).MaxBy(a => a.UltimaOcurrencia);
        }

        public Task<AlertaAgrupada?> Obtener(string id, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task Guardar(AlertaAgrupada alerta, CancellationToken cancelacion = default)
        {
            _alertas[alerta.Id.ToString()] = alerta;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AlertaAgrupada>> ListarDeSeguridad(PosicionDeAlerta? despuesDe, int maximo, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<AlertaAgrupada>> Desde(DateTimeOffset desde, int maximo, CancellationToken cancelacion = default) => throw new NotSupportedException();
    }

    private static (RegistroDeFallasDeLaPortada Registro, Almacen Almacen, Reloj Reloj, ServiceProvider Servicios) Crear()
    {
        var reloj = new Reloj();
        var almacen = new Almacen();
        var servicios = new ServiceCollection()
            .AddScoped<IPublicadorDeAlertasTecnicas>(_ => new PublicadorDeAlertas(ServicioDeOrigen.Ecommerce, CatalogoDeAlertasDeAuditoria.Crear(), almacen, new UnidadDirecta(), reloj))
            .BuildServiceProvider();
        var registro = new RegistroDeFallasDeLaPortada(servicios.GetRequiredService<IServiceScopeFactory>(), reloj, NullLogger<RegistroDeFallasDeLaPortada>.Instance);
        return (registro, almacen, reloj, servicios);
    }

    private static async Task Hasta(Func<bool> condicion)
    {
        var espera = Stopwatch.StartNew();
        while (!condicion() && espera.Elapsed < TimeSpan.FromSeconds(30))
        {
            await Task.Delay(10);
        }

        Assert.True(condicion());
    }

    [Theory]
    [Trait("Criterio", "AC-MUE-17")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Registrar_ConElAlmacenDeAlertasLentoOCaido_NoEsperaNiLanza(bool caido)
    {
        var (registro, almacen, _, servicios) = Crear();
        await using var _s = servicios;
        almacen.Caido = caido;
        almacen.Detenido = caido ? null : new TaskCompletionSource();

        var reloj = Stopwatch.StartNew();
        registro.Registrar(MotivosDeFallaDeLaPortada.SinCatalogo);
        reloj.Stop();

        // El almacén detenido no responde nunca: cualquier cota prueba que no se le espera; es amplia para un equipo cargado.
        Assert.True(reloj.Elapsed < TimeSpan.FromSeconds(5), $"Registrar tardó {reloj.Elapsed}.");
        await Hasta(() => almacen.Intentos == 1);
        almacen.Detenido?.SetResult();
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-17")]
    public async Task Registrar_MuchasCargasFallidas_PublicanUnaVezPorMotivoYMinutoEnUnaSolaAlertaPorVentana()
    {
        var (registro, almacen, reloj, servicios) = Crear();
        await using var _s = servicios;

        Parallel.For(0, 200, _ =>
        {
            registro.Registrar(MotivosDeFallaDeLaPortada.SinCatalogo);
            registro.Registrar(MotivosDeFallaDeLaPortada.SinDisponibilidad);
        });
        await Hasta(() => almacen.Alertas.Count == 2);
        reloj.Ahora = reloj.Ahora.AddSeconds(59);
        registro.Registrar(MotivosDeFallaDeLaPortada.SinCatalogo);
        reloj.Ahora = reloj.Ahora.AddSeconds(2);
        registro.Registrar(MotivosDeFallaDeLaPortada.SinCatalogo);
        await Hasta(() => almacen.Alertas.Any(a => a.Ocurrencias == 2));
        await Task.Delay(200);

        // Una alerta abierta por motivo en la ventana de 15 minutos: un solo correo por ventana (AUD-29).
        Assert.Equal(3, almacen.Intentos);
        Assert.Equal(2, almacen.Alertas.Count);
        Assert.Equal(2, almacen.Alertas.Single(a => a.Motivo == MotivosDeFallaDeLaPortada.SinCatalogo).Ocurrencias);
        Assert.Equal(1, almacen.Alertas.Single(a => a.Motivo == MotivosDeFallaDeLaPortada.SinDisponibilidad).Ocurrencias);
    }
}
