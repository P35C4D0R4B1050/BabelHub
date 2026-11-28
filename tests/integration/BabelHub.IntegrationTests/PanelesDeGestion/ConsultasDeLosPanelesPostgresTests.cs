using BabelHub.IntegrationTests.Reservas;
using BabelHub.IntegrationTests.Traslados;
using BabelHub.Inventario.Application.Ajustes;
using BabelHub.Inventario.Application.Fuentes;
using BabelHub.Inventario.Application.Plataforma;
using BabelHub.Inventario.Application.Reservas;
using BabelHub.Inventario.Application.Traslados;
using static BabelHub.IntegrationTests.Reservas.PilaDeReservas;
using static BabelHub.IntegrationTests.Traslados.EscenarioDeTraslados;

namespace BabelHub.IntegrationTests.PanelesDeGestion;

/// <summary>
/// <c>web-paneles-de-gestion</c> T07: las consultas que las pantallas de gestión piden al Inventario, con PostgreSQL real, el rol real de la aplicación (y su política de filas) y los módulos reales: existencias con unidades vendidas y «con
/// físico», historial de ajustes por motivo, pedidos que reservan en el rechazo por conteo y traslados por origen, destino, demora y orden.
/// </summary>
public sealed class ConsultasDeLosPanelesPostgresTests(PostgresDeReservasFixture bd) : IClassFixture<PostgresDeReservasFixture>, IAsyncLifetime
{
    public Task InitializeAsync() => bd.Limpiar();

    public Task DisposeAsync() => Task.CompletedTask;

    private static async Task<Guid> Vender(PilaDeReservas pila, string sucursal, Guid edicion, int cantidad)
    {
        var entrada = ARecojo(sucursal, [Linea(edicion, cantidad)]);
        var reservada = await pila.Reservar(Cliente(), entrada);
        Assert.True(reservada.EsExito, reservada.Error?.Clave);
        var confirmada = await pila.Ejecutar<ConfirmarReservasEntrada, ReservaDelPedido>(Servicio, new ConfirmarReservasEntrada(entrada.PedidoId, Guid.NewGuid().ToString("N")));
        Assert.True(confirmada.EsExito, confirmada.Error?.Clave);
        return entrada.PedidoId;
    }

    private static Task<Resultado<PaginaDeExistencias>> Existencias(PilaDeReservas pila, ActorActual actor, string codigo, EstadoDeExistencia? estado = null, int pagina = 1, bool conFisico = false, IReadOnlyCollection<Guid>? ediciones = null) =>
        pila.Ejecutar<ConsultarExistenciasDeSucursalEntrada, PaginaDeExistencias>(actor, new ConsultarExistenciasDeSucursalEntrada(codigo, ediciones, estado, pagina, 20, conFisico));

    [Fact]
    [Trait("Criterio", "AC-PNL-07")]
    [Trait("Criterio", "AC-PNL-09")]
    [Trait("Criterio", "AC-PNL-06")]
    public async Task LasExistenciasPaginanSinRepetir_TraenLoVendidoSinAnuladosNiDevueltos_YElFiltroConFisico()
    {
        var ayacucho = await bd.AgregarFuente("ayacucho", recepcion: true);
        var cusco = await bd.AgregarFuente("cusco");
        var ediciones = new List<Guid>();
        for (var i = 0; i < 25; i++)
        {
            ediciones.Add(await bd.AgregarEdicion());
            await bd.PonerStock(ayacucho, ediciones[i], 10, 0);
        }

        var (rayuela, catedral, reservadaEntera, sinFisico) = (ediciones[0], ediciones[1], ediciones[2], ediciones[3]);
        await bd.PonerStock(cusco, rayuela, 10, 0);
        await bd.PonerStock(ayacucho, reservadaEntera, 2, 2);
        await bd.PonerStock(ayacucho, sinFisico, 0, 0);
        using var pila = new PilaDeReservas(bd);
        var encargado = Encargado(ayacucho);

        await Vender(pila, "ayacucho", rayuela, 3);
        var anulado = await Vender(pila, "ayacucho", rayuela, 2);
        Assert.True((await pila.Ejecutar<LiberarReservasEntrada, ReservaDelPedido>(Servicio, new LiberarReservasEntrada(anulado, MotivoDeLiberacionDeReserva.PedidoAnulado, null))).EsExito);
        var conDevolucion = await Vender(pila, "ayacucho", catedral, 4);
        var reingreso = await pila.Ejecutar<ReingresarPorDevolucionEntrada, ReingresoRegistrado>(encargado, new ReingresarPorDevolucionEntrada(Guid.NewGuid(), conDevolucion, "ayacucho", [new LineaDeReingreso(catedral, 1)]));
        Assert.True(reingreso.EsExito, reingreso.Error?.Clave);
        await Vender(pila, "cusco", rayuela, 6);

        var primera = (await Existencias(pila, encargado, "ayacucho")).Valor;
        var segunda = (await Existencias(pila, encargado, "ayacucho", pagina: 2)).Valor;
        var cifra = await pila.Ejecutar<ConsultarUnidadesVendidasEntrada, UnidadesVendidasConsultadas>(encargado, new ConsultarUnidadesVendidasEntrada("ayacucho"));
        var sinVendibleConFisico = (await Existencias(pila, encargado, "ayacucho", EstadoDeExistencia.SinStock, conFisico: true)).Valor;
        var buscadas = (await Existencias(pila, encargado, "ayacucho", conFisico: true, ediciones: [catedral, sinFisico])).Valor;

        var todas = primera.Elementos.Concat(segunda.Elementos).ToList();
        Assert.Equal((20, 5, 25), (primera.Elementos.Count, segunda.Elementos.Count, segunda.Total));
        Assert.Equal(ediciones.Order(OrdenDeBloqueo.DeIdentificadores), todas.Select(e => e.EdicionId));
        var vendidas = todas.ToDictionary(e => e.EdicionId, e => e.Vendidas30);
        Assert.Equal((3, 3, 0), (vendidas[rayuela], vendidas[catedral], vendidas[reservadaEntera]));
        Assert.Equal(6, cifra.Valor.Total);
        Assert.Equal(cifra.Valor.Total, vendidas.Values.Sum());
        Assert.Equal([reservadaEntera], sinVendibleConFisico.Elementos.Select(e => e.EdicionId));
        Assert.Equal([catedral], buscadas.Elementos.Select(e => e.EdicionId));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-12")]
    public async Task ElHistorialSeFiltraPorMotivoDeVeinteEnVeinte_YLaNotaSoloLaRecibeLaAdministracion()
    {
        var ayacucho = await bd.AgregarFuente("ayacucho", recepcion: true);
        var libro = await bd.AgregarEdicion();
        await bd.PonerStock(ayacucho, libro, 100, 0);
        using var pila = new PilaDeReservas(bd);
        var encargado = Encargado(ayacucho);
        for (var i = 0; i < 25; i++)
        {
            var motivo = i % 5 == 0 ? "danio" : "merma";
            var ajuste = await pila.Ejecutar<RegistrarAjusteManualEntrada, AjusteRegistrado>(encargado, new RegistrarAjusteManualEntrada("ayacucho", libro, motivo, 1, null, $"nota {i}", Guid.NewGuid().ToString("N")));
            Assert.True(ajuste.EsExito, ajuste.Error?.Clave);
        }

        Task<Resultado<PaginaDeAjustes>> Historial(ActorActual actor, int pagina, string? motivo) =>
            pila.Ejecutar<ConsultarHistorialDeAjustesEntrada, PaginaDeAjustes>(actor, new ConsultarHistorialDeAjustesEntrada("ayacucho", pagina, 20, motivo));

        var primera = (await Historial(encargado, 1, null)).Valor;
        var segunda = (await Historial(encargado, 2, null)).Valor;
        var mermas = (await Historial(encargado, 1, "merma")).Valor;
        var danios = (await Historial(Administracion(), 1, "danio")).Valor;

        var todos = primera.Elementos.Concat(segunda.Elementos).ToList();
        Assert.Equal((20, 5, 25), (primera.Elementos.Count, segunda.Elementos.Count, primera.Total));
        Assert.Equal(25, todos.Select(a => a.AjusteId).Distinct().Count());
        Assert.Equal(todos.Select(a => a.Instante).OrderDescending(), todos.Select(a => a.Instante));
        Assert.All(todos, a => Assert.Null(a.Nota));
        Assert.Equal((20, 20), (mermas.Total, mermas.Elementos.Count));
        Assert.All(mermas.Elementos, a => Assert.Equal(("merma", (string?)null), (a.Motivo, a.Nota)));
        Assert.Equal(5, danios.Total);
        Assert.All(danios.Elementos, a => Assert.StartsWith("nota ", a.Nota, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-28")]
    public async Task ElRechazoPorConteoCuentaTodosLosPedidosQueReservan_AunqueListeSoloVeinte()
    {
        var ayacucho = await bd.AgregarFuente("ayacucho", recepcion: true);
        var libro = await bd.AgregarEdicion();
        await bd.PonerStock(ayacucho, libro, 30, 0);
        using var pila = new PilaDeReservas(bd);
        for (var i = 0; i < 22; i++)
        {
            var reservada = await pila.Reservar(Cliente(), ARecojo("ayacucho", [Linea(libro, 1)]));
            Assert.True(reservada.EsExito, reservada.Error?.Clave);
        }

        var rechazado = await pila.Ejecutar<RegistrarAjusteManualEntrada, AjusteRegistrado>(
            Encargado(ayacucho), new RegistrarAjusteManualEntrada("ayacucho", libro, "correccion-de-conteo", null, 10, null, Guid.NewGuid().ToString("N")));

        Assert.True(DetalleDeConteoMenorQueReservas.TryLeer(rechazado.Error!.Errores, out var pedidos, out var total));
        Assert.Equal((20, 22), (pedidos.Distinct().Count(), total));
        Assert.Equal((30, 22), await bd.StockDe(ayacucho, libro));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-14")]
    [Trait("Criterio", "AC-PNL-19")]
    public async Task LosTrasladosSeFiltranPorOrigenDestinoYDemora_ConElAlcanceDelEncargadoYElOrdenPedido()
    {
        var escenario = await new EscenarioDeTraslados(bd).Preparar(stockDeCusco: 1, stockDeAyacucho: 5);
        using var cierre = escenario;
        var (_, _, vinculado) = await escenario.PedidoConTraslado();
        await bd.PonerStock(escenario.Cusco, escenario.Libro, 10, 1);
        var haciaAyacucho = await escenario.SolicitarComoAdministracion(1, escenario.Cusco, escenario.Ayacucho);
        var desdeAyacucho = await escenario.SolicitarComoAdministracion(1, escenario.Ayacucho, escenario.Lima);
        var entreTerceros = await escenario.SolicitarComoAdministracion(1, escenario.Cusco, escenario.Lima);
        // El vinculado (Cusco → Lima) lleva 50 horas sin aprobarse.
        await bd.Ejecutar($"UPDATE traslados.traslados SET solicitado_en = '{escenario.Pila.Reloj.Ahora.AddHours(-50):O}' WHERE id = '{vinculado}'");

        Task<Resultado<PaginaDeTraslados>> Lista(ActorActual actor, ListarTrasladosEntrada entrada) => escenario.Consultar<ListarTrasladosEntrada, PaginaDeTraslados>(actor, entrada);
        var todos = new ListarTrasladosEntrada(null, null, null, null, 1, 20);
        var encargado = Encargado(escenario.Ayacucho);

        var entrantes = (await Lista(encargado, todos with { CodigoDeDestino = "ayacucho" })).Valor;
        var salientes = (await Lista(encargado, todos with { CodigoDeOrigen = "ayacucho" })).Valor;
        var ajenos = await Lista(encargado, todos with { CodigoDeOrigen = "cusco", CodigoDeDestino = "lima" });
        var cuscoALima = (await Lista(Logistica(), todos with { CodigoDeOrigen = "cusco", CodigoDeDestino = "lima" })).Valor;
        var demorados = (await Lista(Administracion(), new ListarTrasladosEntrada("solicitado", null, true, 48, 1, 20))).Valor;
        var antiguos = (await Lista(Administracion(), todos with { Orden = ListarTrasladosEntrada.MasAntiguosPrimero })).Valor;
        var recientes = (await Lista(Administracion(), todos)).Valor;

        Assert.Equal([haciaAyacucho.TrasladoId], entrantes.Elementos.Select(t => t.TrasladoId));
        Assert.Equal([desdeAyacucho.TrasladoId], salientes.Elementos.Select(t => t.TrasladoId));
        Assert.Equal(CategoriaDeError.Prohibido, ajenos.Error!.Categoria);
        Assert.Equal(new[] { vinculado, entreTerceros.TrasladoId }.Order(), cuscoALima.Elementos.Select(t => t.TrasladoId).Order());
        Assert.Equal([vinculado], demorados.Elementos.Select(t => t.TrasladoId));
        Assert.Equal(vinculado, antiguos.Elementos[0].TrasladoId);
        Assert.Equal(recientes.Elementos.Select(t => t.TrasladoId).Reverse(), antiguos.Elementos.Select(t => t.TrasladoId));
        Assert.All(antiguos.Elementos, t => Assert.True(t.Numero > 0));
    }
}
