using System.Collections.Concurrent;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary>
/// El Inventario de las pantallas de gestión en memoria: cada operación se anota en <see cref="Llamadas"/> y responde lo que la prueba programe; sin programarla responde «sin respuesta». Las llamadas pueden llegar a la vez.
/// </summary>
internal sealed class InventarioDeGestionFalso : IClienteDeGestionDelInventario
{
    private int _enCurso;

    public ConcurrentQueue<string> Llamadas { get; } = new();

    public int MaximoALaVez { get; private set; }

    /// <summary>Si se pone, cada llamada espera a que la tarea termine antes de responder (para medir cuántas van a la vez).</summary>
    public Task? Retener { get; set; }

    public Func<ResultadoDelInventario<IReadOnlyList<FuenteDeGestion>>>? Fuentes { get; set; }

    public Func<string, ResultadoDelInventario<FuenteConTotales>>? Fuente { get; set; }

    public Func<FuenteARegistrar, ResultadoDelInventario<FuenteConTotales>>? Registro { get; set; }

    public Func<string, CambiosDeFuente, ResultadoDelInventario<FuenteConTotales>>? Edicion { get; set; }

    public Func<string, ResultadoDelInventario>? Recepcion { get; set; }

    public Func<string, FiltroDeExistenciasDeGestion, ResultadoDelInventario<PaginaDeGestion<ExistenciaDeGestion>>>? Existencias { get; set; }

    public Func<string?, ResultadoDelInventario<UnidadesVendidasDeGestion>>? Unidades { get; set; }

    public Func<ResultadoDelInventario<IReadOnlyList<RutaDeGestion>>>? Rutas { get; set; }

    public Func<string, string, int, ResultadoDelInventario<RutaDeGestion>>? Ruta { get; set; }

    public Func<AjusteARegistrar, string, ResultadoDelInventario<AjusteDeGestion>>? Ajuste { get; set; }

    public Func<string, MotivoDeAjusteDeGestion?, int, int, ResultadoDelInventario<PaginaDeGestion<AjusteDeGestion>>>? Ajustes { get; set; }

    public Func<FiltroDeTrasladosDeGestion, ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>>>? Traslados { get; set; }

    public Func<Guid, ResultadoDelInventario<TrasladoDeGestion>>? Traslado { get; set; }

    public Func<Guid, string, ResultadoDelInventario<IReadOnlyList<OrigenDeTraslado>>>? Origenes { get; set; }

    public Func<SolicitudDeTraslado, ResultadoDelInventario<TrasladoDeGestion>>? Solicitud { get; set; }

    /// <summary>La respuesta de aprobar, rechazar, cancelar, despachar, recibir o registrar la guía: recibe la acción, el traslado y el texto.</summary>
    public Func<string, Guid, string?, ResultadoDelInventario<TrasladoDeGestion>>? Accion { get; set; }

    private async Task<T> Responder<T>(string llamada, Func<T?> responder, T sinRespuesta)
        where T : class
    {
        Llamadas.Enqueue(llamada);
        var ahora = Interlocked.Increment(ref _enCurso);
        MaximoALaVez = Math.Max(MaximoALaVez, ahora);
        try
        {
            if (Retener is not null)
            {
                await Retener;
            }

            return responder() ?? sinRespuesta;
        }
        finally
        {
            Interlocked.Decrement(ref _enCurso);
        }
    }

    private Task<ResultadoDelInventario<T>> Con<T>(string llamada, Func<ResultadoDelInventario<T>?> responder)
        where T : notnull => Responder(llamada, responder, ResultadoDelInventario<T>.SinRespuesta);

    public Task<ResultadoDelInventario<IReadOnlyList<FuenteDeGestion>>> ListarFuentes(CancellationToken cancelacion = default) => Con("fuentes", () => Fuentes?.Invoke());

    public Task<ResultadoDelInventario<FuenteConTotales>> ConsultarFuente(string codigoDeFuente, CancellationToken cancelacion = default) =>
        Con($"fuente {codigoDeFuente}", () => Fuente?.Invoke(codigoDeFuente));

    public Task<ResultadoDelInventario<FuenteConTotales>> RegistrarFuente(FuenteARegistrar fuente, CancellationToken cancelacion = default) =>
        Con($"registrar-fuente {fuente.Codigo}", () => Registro?.Invoke(fuente));

    public Task<ResultadoDelInventario<FuenteConTotales>> EditarFuente(string codigoDeFuente, CambiosDeFuente cambios, CancellationToken cancelacion = default) =>
        Con($"editar-fuente {codigoDeFuente}", () => Edicion?.Invoke(codigoDeFuente, cambios));

    public Task<ResultadoDelInventario> DesignarFuenteDeRecepcion(string codigoDeFuente, CancellationToken cancelacion = default) =>
        Responder($"recepcion {codigoDeFuente}", () => Recepcion?.Invoke(codigoDeFuente), ResultadoDelInventario.SinRespuesta);

    public Task<ResultadoDelInventario<PaginaDeGestion<ExistenciaDeGestion>>> ListarExistencias(string codigoDeFuente, FiltroDeExistenciasDeGestion filtro, CancellationToken cancelacion = default) =>
        Con($"existencias {codigoDeFuente}", () => Existencias?.Invoke(codigoDeFuente, filtro));

    public Task<ResultadoDelInventario<UnidadesVendidasDeGestion>> ConsultarUnidadesVendidas(string? codigoDeFuente, CancellationToken cancelacion = default) =>
        Con($"unidades {codigoDeFuente ?? "red"}", () => Unidades?.Invoke(codigoDeFuente));

    public Task<ResultadoDelInventario<IReadOnlyList<RutaDeGestion>>> ListarRutas(CancellationToken cancelacion = default) => Con("rutas", () => Rutas?.Invoke());

    public Task<ResultadoDelInventario<RutaDeGestion>> DefinirRuta(string codigoDeOrigen, string codigoDeDestino, int dias, CancellationToken cancelacion = default) =>
        Con($"definir-ruta {codigoDeOrigen} {codigoDeDestino} {dias}", () => Ruta?.Invoke(codigoDeOrigen, codigoDeDestino, dias));

    public Task<ResultadoDelInventario<AjusteDeGestion>> RegistrarAjuste(AjusteARegistrar ajuste, string claveDeIdempotencia, CancellationToken cancelacion = default) =>
        Con($"registrar-ajuste {ajuste.CodigoDeFuente}", () => Ajuste?.Invoke(ajuste, claveDeIdempotencia));

    public Task<ResultadoDelInventario<PaginaDeGestion<AjusteDeGestion>>> ListarAjustes(string codigoDeFuente, MotivoDeAjusteDeGestion? motivo, int pagina, int tamano, CancellationToken cancelacion = default) =>
        Con($"ajustes {codigoDeFuente}", () => Ajustes?.Invoke(codigoDeFuente, motivo, pagina, tamano));

    public ConcurrentQueue<FiltroDeTrasladosDeGestion> FiltrosDeTraslados { get; } = new();

    public Task<ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>>> ListarTraslados(FiltroDeTrasladosDeGestion filtro, CancellationToken cancelacion = default)
    {
        FiltrosDeTraslados.Enqueue(filtro);
        return Con($"traslados {filtro.Estado} {filtro.CodigoDeOrigen}>{filtro.CodigoDeDestino}", () => Traslados?.Invoke(filtro));
    }

    public List<IReadOnlyList<Guid>> EdicionesDeAjustes { get; } = [];

    public Task<ResultadoDelInventario<PaginaDeGestion<AjusteDeGestion>>> ListarAjustesDeEdiciones(
        string codigoDeFuente, IReadOnlyList<Guid> edicionIds, MotivoDeAjusteDeGestion? motivo, int pagina, int tamano, CancellationToken cancelacion = default)
    {
        EdicionesDeAjustes.Add(edicionIds);
        return Con($"ajustes-de-ediciones {codigoDeFuente}", () => Ajustes?.Invoke(codigoDeFuente, motivo, pagina, tamano));
    }

    public Func<string, ResultadoDelInventario<IReadOnlyList<string>>>? Sugerencias { get; set; }

    public Task<ResultadoDelInventario<IReadOnlyList<string>>> SugerirNumerosDeTraslado(string numero, CancellationToken cancelacion = default) =>
        Con($"sugerencias {numero}", () => Sugerencias?.Invoke(numero));

    public Func<DateTimeOffset, DateTimeOffset, string?, ResultadoDelInventario<IReadOnlyList<FilaDeResumenDeTraslados>>>? ResumenDeTraslados { get; set; }

    public Task<ResultadoDelInventario<IReadOnlyList<FilaDeResumenDeTraslados>>> ConsultarResumenDeTraslados(DateTimeOffset desde, DateTimeOffset hasta, string? codigoDeFuente, CancellationToken cancelacion = default) =>
        Con($"resumen-de-traslados {codigoDeFuente ?? "red"}", () => ResumenDeTraslados?.Invoke(desde, hasta, codigoDeFuente));

    public Task<ResultadoDelInventario<TrasladoDeGestion>> ConsultarTraslado(Guid trasladoId, CancellationToken cancelacion = default) => Con("traslado", () => Traslado?.Invoke(trasladoId));

    public Task<ResultadoDelInventario<IReadOnlyList<OrigenDeTraslado>>> ConsultarOrigenesPosibles(Guid edicionId, string codigoDeDestino, CancellationToken cancelacion = default) =>
        Con($"origenes {codigoDeDestino}", () => Origenes?.Invoke(edicionId, codigoDeDestino));

    public Task<ResultadoDelInventario<TrasladoDeGestion>> SolicitarTraslado(SolicitudDeTraslado solicitud, CancellationToken cancelacion = default) =>
        Con($"solicitar {solicitud.CodigoDeOrigen}>{solicitud.CodigoDeDestino}", () => Solicitud?.Invoke(solicitud));

    public Task<ResultadoDelInventario<TrasladoDeGestion>> AprobarTraslado(Guid trasladoId, CancellationToken cancelacion = default) => Con("aprobar", () => Accion?.Invoke("aprobar", trasladoId, null));

    public Task<ResultadoDelInventario<TrasladoDeGestion>> RechazarTraslado(Guid trasladoId, string motivo, CancellationToken cancelacion = default) => Con("rechazar", () => Accion?.Invoke("rechazar", trasladoId, motivo));

    public Task<ResultadoDelInventario<TrasladoDeGestion>> CancelarTraslado(Guid trasladoId, string motivo, CancellationToken cancelacion = default) => Con("cancelar", () => Accion?.Invoke("cancelar", trasladoId, motivo));

    public Task<ResultadoDelInventario<TrasladoDeGestion>> DespacharTraslado(Guid trasladoId, CancellationToken cancelacion = default) => Con("despachar", () => Accion?.Invoke("despachar", trasladoId, null));

    public Task<ResultadoDelInventario<TrasladoDeGestion>> RecibirTraslado(Guid trasladoId, CancellationToken cancelacion = default) => Con("recibir", () => Accion?.Invoke("recibir", trasladoId, null));

    public Task<ResultadoDelInventario<TrasladoDeGestion>> RegistrarGuiaDeTraslado(Guid trasladoId, string guia, CancellationToken cancelacion = default) => Con("guia", () => Accion?.Invoke("guia", trasladoId, guia));
}

/// <summary>El catálogo de las pantallas de gestión: conoce las ediciones que se le siembran; caído, lanza como una base que no responde.</summary>
internal sealed class EdicionesDeGestionFalsas : IEdicionesParaLaGestion
{
    private readonly List<EdicionParaLaGestion> _ediciones = [];

    public bool Caido { get; set; }

    public List<string> Busquedas { get; } = [];

    public List<int> Lotes { get; } = [];

    public Guid Sembrar(string titulo, bool dadaDeBaja = false, Guid? id = null)
    {
        var edicion = new EdicionParaLaGestion(id ?? Guid.NewGuid(), titulo, "Autora", "9786120000000", FormatoDeEdicion.Impresa, dadaDeBaja);
        _ediciones.Add(edicion);
        return edicion.EdicionId;
    }

    public Task<Resultado<BusquedaDeEdicionesParaLaGestion>> Buscar(string texto, int maximo = IEdicionesParaLaGestion.MaximoDeEdiciones, CancellationToken cancelacion = default)
    {
        Exigir();
        Busquedas.Add(texto);
        var todas = _ediciones.Where(e => e.Titulo.Contains(texto, StringComparison.OrdinalIgnoreCase)).OrderBy(e => e.Titulo, StringComparer.Ordinal).ToList();
        return Task.FromResult(Resultado<BusquedaDeEdicionesParaLaGestion>.Exito(new BusquedaDeEdicionesParaLaGestion([.. todas.Take(maximo)], todas.Count > maximo)));
    }

    public List<CamposDeEdicion> Campos { get; } = [];

    public Task<Resultado<BusquedaDeEdicionesParaLaGestion>> BuscarPorCampos(string texto, CamposDeEdicion campos, int maximo = IEdicionesParaLaGestion.MaximoDeEdiciones, CancellationToken cancelacion = default)
    {
        Campos.Add(campos);
        return Buscar(texto, maximo, cancelacion);
    }

    public Task<Resultado<IReadOnlyList<EdicionParaLaGestion>>> Describir(IReadOnlyCollection<Guid> edicionIds, CancellationToken cancelacion = default)
    {
        Exigir();
        Assert.InRange(edicionIds.Count, 1, IEdicionesParaLaGestion.MaximoDeEdiciones);
        Lotes.Add(edicionIds.Count);
        return Task.FromResult(Resultado<IReadOnlyList<EdicionParaLaGestion>>.Exito([.. _ediciones.Where(e => edicionIds.Contains(e.EdicionId))]));
    }

    private void Exigir()
    {
        if (Caido)
        {
            throw new InvalidOperationException("El catálogo no responde.");
        }
    }
}

internal sealed class PedidosDeLosPanelesFalsos : IPedidosParaPanelesDeSucursal
{
    public bool Caido { get; set; }

    public int PorPreparar { get; set; }

    public Dictionary<Guid, string> Numeros { get; } = [];

    public List<string> Llamadas { get; } = [];

    public Task<Resultado<int>> ContarPorPreparar(string codigoDeSucursal, CancellationToken cancelacion = default)
    {
        Llamadas.Add($"contar {codigoDeSucursal}");
        return Caido ? throw new InvalidOperationException("Pedidos no responde.") : Task.FromResult(Resultado<int>.Exito(PorPreparar));
    }

    public Task<Resultado<IReadOnlyDictionary<Guid, string>>> NumerosVisibles(string codigoDeSucursal, IReadOnlyCollection<Guid> pedidoIds, CancellationToken cancelacion = default)
    {
        Llamadas.Add($"numeros {codigoDeSucursal} {pedidoIds.Count}");
        return Caido
            ? throw new InvalidOperationException("Pedidos no responde.")
            : Task.FromResult(Resultado<IReadOnlyDictionary<Guid, string>>.Exito(Numeros.Where(n => pedidoIds.Contains(n.Key)).ToDictionary()));
    }
}

/// <summary>Las sucursales públicas del Inventario: sin <see cref="Sucursales"/>, no responde. Las pantallas de gestión no usan nada más de este puerto (lo demás de la compra no se debe llamar).</summary>
internal sealed class SucursalesDeLaGestionFalsas : IClienteDelInventario
{
    public List<SucursalPublica>? Sucursales { get; set; } = [new("ayacucho", "Ayacucho", "ayacucho"), new("cusco", "Cusco", "cusco"), new("lima", "Lima", "lima")];

    /// <summary>Si se pone, la lista no responde hasta que termine, sin atender la cancelación.</summary>
    public Task? Retener { get; set; }

    public async Task<ResultadoDelInventario<IReadOnlyList<SucursalPublica>>> ListarSucursales(CancellationToken cancelacion = default)
    {
        if (Retener is not null)
        {
            await Retener;
        }

        return Sucursales is null
            ? ResultadoDelInventario<IReadOnlyList<SucursalPublica>>.SinRespuesta
            : ResultadoDelInventario<IReadOnlyList<SucursalPublica>>.ConValor(Sucursales);
    }

    public Task<ResultadoDelInventario> RegistrarEdicion(EdicionARegistrar edicion, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<ResultadoDelInventario<DisponibilidadDeVariasEdiciones>> ConsultarDisponibilidad(IReadOnlyList<Guid> edicionIds, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<ResultadoDelInventario<IngresoRegistrado>> RegistrarIngreso(IngresoARegistrar ingreso, string claveDeIdempotencia, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<ResultadoDelInventario<IReadOnlyList<IngresoRegistrado>>> ListarIngresos(Guid edicionId, int limite, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<ResultadoDelInventario<PendientesDeTitular>> ConsultarPendientes(Guid titularId, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<ResultadoDelInventario> DarDeBajaAlTitular(Guid titularId, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<ResultadoDelInventario<RespuestaDeConsultaPrevia>> ConsultarPrevia(ConsultaPrevia consulta, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<ResultadoDelInventario<ReservaDelInventario>> Reservar(SolicitudDeReservaDeStock solicitud, string claveDeIdempotencia, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<ResultadoDelInventario<ReservaDelInventario>> Liberar(Guid pedidoId, string motivo, IReadOnlyList<Guid>? lineaIds = null, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<ResultadoDelInventario<ReservaDelInventario>> ConsultarReserva(Guid pedidoId, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<ResultadoDelInventario<ExtensionDeLaReserva>> ExtenderReserva(Guid pedidoId, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<ResultadoDelInventario<ReservaDelInventario>> ConfirmarReserva(Guid pedidoId, string claveDeIdempotencia, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<ResultadoDelInventario<CierreDeLaReserva>> CerrarReserva(Guid pedidoId, string motivo, IReadOnlyList<Guid> lineaIds, Guid? envioId, string claveDeIdempotencia, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<ResultadoDelInventario<ContactoDeSucursalDelInventario>> ConsultarContactoDeSucursal(string codigoDeSucursal, CancellationToken cancelacion = default) => throw new NotSupportedException();
}
