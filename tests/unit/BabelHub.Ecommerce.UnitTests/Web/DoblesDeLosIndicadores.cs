using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web.Interno;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary>Las cifras de Pagos en memoria; con <see cref="Falla"/> responden ese fallo y <see cref="Caido"/> lanza como una base que no responde.</summary>
internal sealed class CifrasDePagosFalsas : ICifrasDeCobros, ICifrasDeReembolsos
{
    public bool Caido { get; set; }

    public ErrorDeAplicacion? Falla { get; set; }

    public List<CobroAprobado> Cobros { get; } = [];

    public List<ReembolsoCompletado> Reembolsos { get; } = [];

    public List<(DateTimeOffset Desde, DateTimeOffset Hasta)> Periodos { get; } = [];

    public Task<Resultado<IReadOnlyList<CobroAprobado>>> Aprobados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default) => Responder<CobroAprobado>(desde, hasta, Cobros);

    public Task<Resultado<IReadOnlyList<ReembolsoCompletado>>> Completados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default) =>
        Responder<ReembolsoCompletado>(desde, hasta, Reembolsos);

    private Task<Resultado<IReadOnlyList<T>>> Responder<T>(DateTimeOffset desde, DateTimeOffset hasta, IReadOnlyList<T> datos)
    {
        lock (Periodos)
        {
            Periodos.Add((desde, hasta));
        }

        return Caido
            ? throw new InvalidOperationException("Pagos no responde.")
            : Task.FromResult(Falla is null ? Resultado<IReadOnlyList<T>>.Exito(datos) : Resultado<IReadOnlyList<T>>.Fallo(Falla));
    }
}

internal sealed class CifrasDeVentasFalsas : ICifrasDeVentas
{
    public bool Caido { get; set; }

    /// <summary>Si se pone, las ventas no responden hasta que termine, sin atender la cancelación.</summary>
    public Task? RetenerVentas { get; set; }

    public Func<string?, VentasDeLosCobros> ResponderVentas { get; set; } = _ => new VentasDeLosCobros([], 0m, []);

    public List<PedidosEnUnEstado> Estados { get; } = [];

    public List<LineaClasificada> Lineas { get; } = [];

    public List<string> Llamadas { get; } = [];

    /// <summary>Cuántas llamadas van, legible mientras otro hilo anota.</summary>
    public int Anotadas
    {
        get
        {
            lock (Llamadas)
            {
                return Llamadas.Count;
            }
        }
    }

    public List<int> Lotes { get; } = [];

    private void Anotar(string llamada)
    {
        lock (Llamadas)
        {
            Llamadas.Add(llamada);
        }

        if (Caido)
        {
            throw new InvalidOperationException("Pedidos no responde.");
        }
    }

    public async Task<Resultado<VentasDeLosCobros>> Ventas(IReadOnlyCollection<CobroDeUnPedido> cobros, string? codigoDeSucursal, CancellationToken cancelacion = default)
    {
        Anotar($"ventas {codigoDeSucursal ?? "red"} {cobros.Count}");
        if (RetenerVentas is not null)
        {
            await RetenerVentas;
        }

        return Resultado<VentasDeLosCobros>.Exito(ResponderVentas(codigoDeSucursal));
    }

    public Task<Resultado<IReadOnlyList<PedidosEnUnEstado>>> PedidosPorEstado(DateTimeOffset desde, DateTimeOffset hasta, string? codigoDeSucursal, CancellationToken cancelacion = default)
    {
        Anotar($"estados {codigoDeSucursal ?? "red"}");
        return Task.FromResult(Resultado<IReadOnlyList<PedidosEnUnEstado>>.Exito(Estados));
    }

    public Task<Resultado<IReadOnlyList<LineaClasificada>>> ClasificarLineas(IReadOnlyCollection<Guid> lineaIds, string? codigoDeSucursal, CancellationToken cancelacion = default)
    {
        Anotar($"lineas {codigoDeSucursal ?? "red"}");
        Lotes.Add(lineaIds.Count);
        return Task.FromResult(Resultado<IReadOnlyList<LineaClasificada>>.Exito(
            [.. Lineas.Where(l => lineaIds.Contains(l.LineaId) && (codigoDeSucursal is null || l.CodigoDeSucursal == codigoDeSucursal))]));
    }
}

/// <summary>El catálogo de los indicadores: la obra de cada edición sembrada; no usa nada más del contrato.</summary>
internal sealed class CatalogoDeLosIndicadores : IConsultaDeCatalogo
{
    public bool Caido { get; set; }

    public Dictionary<Guid, Guid> Obras { get; } = [];

    public List<int> Lotes { get; } = [];

    public Task<Resultado<IReadOnlyList<EdicionConsultada>>> ObtenerEdiciones(IReadOnlyCollection<Guid> edicionIds, CancellationToken cancelacion = default)
    {
        if (Caido)
        {
            throw new InvalidOperationException("El catálogo no responde.");
        }

        Lotes.Add(edicionIds.Count);
        return Task.FromResult(Resultado<IReadOnlyList<EdicionConsultada>>.Exito(
            [.. edicionIds.Where(Obras.ContainsKey).Select(id => new EdicionConsultada(id, Obras[id], "Título del catálogo", FormatoDeEdicion.Impresa, "9786120000000", 10m, default, null))]));
    }

    public Task<Resultado<ObraAlAzar?>> ObtenerObraAlAzar(CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<Resultado<PaginaDeObras>> BuscarObras(BusquedaDeObras busqueda, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<Resultado<ResumenDeObra>> ObtenerObra(Guid obraId, CancellationToken cancelacion = default) => throw new NotSupportedException();
}

/// <summary>
/// El cálculo en el mismo objeto y en el hilo de quien lo pide (sin repartirlo al grupo de hilos, para que el orden no dependa de la carga del equipo): las pruebas del alcance real están en las de integración.
/// </summary>
internal sealed class AlcanceDirecto(Func<object> servicio) : IAlcanceDeCalculo
{
    public int Calculos { get; private set; }

    public Task<T> Calcular<TServicio, T>(Func<TServicio, CancellationToken, Task<T>> calculo, bool leeLaBase, CancellationToken cancelacion = default)
        where TServicio : notnull
    {
        Calculos++;
        return calculo((TServicio)servicio(), cancelacion);
    }
}

/// <summary>La auditoría de las descargas: anota lo pedido y, con <see cref="Caida"/>, no puede registrar.</summary>
internal sealed class AuditoriaDeLosIndicadores : IAuditoria
{
    public bool Caida { get; set; }

    public List<SolicitudDeRegistro> Registros { get; } = [];

    public Task Registrar(SolicitudDeRegistro solicitud, CancellationToken cancelacion = default)
    {
        if (Caida)
        {
            throw new AuditoriaNoDisponibleException();
        }

        Registros.Add(solicitud);
        return Task.CompletedTask;
    }
}

/// <summary>Temporizadores que solo vencen cuando la prueba avanza el tiempo; al vencer corren en el hilo que lo avanza.</summary>
internal sealed class TemporizadorManual : TimeProvider
{
    private readonly object _cerrojo = new();
    private readonly List<Cita> _pendientes = [];
    private TimeSpan _transcurrido;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var cita = new Cita(this, callback, state);
        cita.Change(dueTime, period);
        return cita;
    }

    public void Avanzar(TimeSpan tiempo)
    {
        List<Cita> vencidas;
        lock (_cerrojo)
        {
            _transcurrido += tiempo;
            vencidas = [.. _pendientes.Where(c => c.Vence <= _transcurrido).OrderBy(c => c.Vence)];
            _pendientes.RemoveAll(vencidas.Contains);
        }

        vencidas.ForEach(c => c.Disparar());
    }

    private sealed class Cita(TemporizadorManual dueno, TimerCallback callback, object? estado) : ITimer
    {
        public TimeSpan Vence { get; private set; }

        public void Disparar() => callback(estado);

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            if (period != Timeout.InfiniteTimeSpan && period != TimeSpan.Zero)
            {
                throw new NotSupportedException("Este temporizador no repite.");
            }

            lock (dueno._cerrojo)
            {
                dueno._pendientes.Remove(this);
                if (dueTime != Timeout.InfiniteTimeSpan)
                {
                    Vence = dueno._transcurrido + dueTime;
                    dueno._pendientes.Add(this);
                }
            }

            return true;
        }

        public void Dispose() => Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
