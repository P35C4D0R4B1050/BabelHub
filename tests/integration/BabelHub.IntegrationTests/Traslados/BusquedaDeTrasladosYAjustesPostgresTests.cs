using BabelHub.IntegrationTests.Reservas;
using BabelHub.Inventario.Application.Ajustes;
using BabelHub.Inventario.Application.Plataforma;
using BabelHub.Inventario.Application.Plataforma.Interno;
using BabelHub.Inventario.Domain.Plataforma;
using BabelHub.Inventario.Application.Traslados;
using BabelHub.Inventario.Application.Traslados.Interno;
using BabelHub.Inventario.Domain.Traslados;
using BabelHub.Shared.Contratos;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Traslados;

/// <summary>
/// <c>web-busqueda-en-listas</c> T03: la búsqueda de traslados por ediciones, número y sucursales y la del historial de ajustes por ediciones, con PostgreSQL real, el rol de la aplicación, la política de filas y los casos de uso
/// compuestos (BUS-02, BUS-14, BUS-24).
/// </summary>
public sealed class BusquedaDeTrasladosYAjustesPostgresTests(PostgresDeReservasFixture bd) : IClassFixture<PostgresDeReservasFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    public Task InitializeAsync() => bd.Limpiar();

    public Task DisposeAsync() => Task.CompletedTask;

    private static ActorActual Admin() => ActorActual.DeUsuario(Guid.NewGuid(), RolesDeUsuario.AdministradorCentral);

    private static ActorActual Encargado(Guid sucursal) => ActorActual.DeUsuario(Guid.NewGuid(), RolesDeUsuario.EncargadoDeSucursal, sucursal);

    /// <summary>1: Cusco a Ayacucho del primer libro; 2: Lima a Cusco del segundo; 3: Lima a Ayacucho del segundo.</summary>
    private async Task<(PilaDeReservas Pila, Guid Cusco, Guid Ayacucho, Guid Uno, Guid Dos, long[] Numeros)> Escenario()
    {
        var lima = await bd.AgregarFuente("lima", recepcion: true);
        var cusco = await bd.AgregarFuente("cusco");
        var ayacucho = await bd.AgregarFuente("ayacucho");
        var uno = await bd.AgregarEdicion();
        var dos = await bd.AgregarEdicion();
        await bd.Ejecutar("SELECT setval(pg_get_serial_sequence('traslados.traslados', 'numero'), 1, false)");
        // La pila de pruebas solo trae las políticas críticas: aquí van todas, como en el anfitrión, para el cupo de las sugerencias.
        var pila = new PilaDeReservas(
            bd, s => s.AddSingleton(new CatalogoDePoliticas(PoliticasDeSeguridad.Todas.Concat(PoliticasDeSeguridad.Generales))), conTraslados: true);
        var numeros = new List<long>();
        foreach (var (edicion, origen, destino) in new[] { (uno, cusco, ayacucho), (dos, lima, cusco), (dos, lima, ayacucho) })
        {
            numeros.Add(await Insertar(pila, edicion, origen, destino));
        }

        return (pila, cusco, ayacucho, uno, dos, [.. numeros]);
    }

    private static async Task<IReadOnlyList<long>> Buscar(PilaDeReservas pila, ActorActual actor, IReadOnlyList<Guid>? ediciones = null, string? numero = null, IReadOnlyList<string>? sucursales = null)
    {
        var pagina = await pila.Ejecutar<ListarTrasladosEntrada, PaginaDeTraslados>(
            actor, new ListarTrasladosEntrada(null, null, null, null, 1, 20, EdicionIds: ediciones, Numero: numero, SucursalesCoincidentes: sucursales));
        Assert.True(pagina.EsExito, pagina.Error?.Clave);
        Assert.Equal(pagina.Valor.Elementos.Count, pagina.Valor.Total);
        return [.. pagina.Valor.Elementos.Select(t => t.Numero).Order()];
    }

    private static async Task<long> Insertar(PilaDeReservas pila, Guid edicion, Guid origen, Guid destino)
    {
        var traslado = Traslado.SolicitarReposicion(Guid.NewGuid(), edicion, origen, destino, 1, "reposición", Guid.NewGuid(), Ahora);
        await pila.EnUnAmbito(ActorActual.DelSistema(), sp => sp.GetRequiredService<IUnidadDeTrabajo>().Ejecutar(async _ =>
        {
            await sp.GetRequiredService<IRepositorioDeTraslados>().Insertar(traslado);
            return 0;
        }));
        return traslado.Numero;
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-14")]
    [Trait("Criterio", "AC-BUS-24")]
    public async Task LosCriteriosSeCombinanComoCualquieraDeEllos_YElEncargadoNuncaSaleDeSuSucursal()
    {
        var (pila, cusco, _, uno, _, n) = await Escenario();
        using var _pila = pila;
        var admin = Admin();
        var encargado = Encargado(cusco);

        Assert.Equal([n[0]], await Buscar(pila, admin, ediciones: [uno]));
        Assert.Equal([n[0], n[2]], await Buscar(pila, admin, sucursales: ["ayacucho"]));
        Assert.Equal([n[0], n[1]], await Buscar(pila, admin, ediciones: [uno], numero: $"tr-{n[1]:0000}"));
        Assert.Empty(await Buscar(pila, admin, sucursales: ["puno"]));
        Assert.Empty(await Buscar(pila, admin, numero: "TR-%"));
        Assert.Empty(await Buscar(pila, admin, numero: "TR_"));
        Assert.Equal(n, await Buscar(pila, admin, numero: "TR-0"));
        // El encargado de Cusco: «ayacucho» solo cruza con los suyos y un número ajeno no encuentra nada, sin acceso denegado.
        Assert.Equal([n[0]], await Buscar(pila, encargado, sucursales: ["ayacucho"]));
        Assert.Empty(await Buscar(pila, encargado, numero: $"TR-{n[2]:0000}"));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-21")]
    public async Task LasSugerenciasSalenDeLaBaseConElAlcanceDeQuienPregunta()
    {
        var (pila, cusco, ayacucho, uno, _, n) = await Escenario();
        using var _pila = pila;
        // Un número de cinco cifras no se recorta al compararlo.
        await bd.Ejecutar("SELECT setval(pg_get_serial_sequence('traslados.traslados', 'numero'), 12344)");
        await Insertar(pila, uno, ayacucho, await bd.Consultar<Guid>("SELECT origen_id FROM traslados.traslados ORDER BY numero DESC LIMIT 1"));

        async Task<IReadOnlyList<string>> Sugerir(ActorActual actor, string numero) =>
            (await pila.Ejecutar<SugerirNumerosDeTrasladoEntrada, NumerosDeTrasladoSugeridos>(actor, new SugerirNumerosDeTrasladoEntrada(numero))).Valor.Numeros;

        Assert.Equal(["TR-12345"], await Sugerir(Admin(), "tr-1234"));
        Assert.Equal([$"TR-{n[1]:0000}", $"TR-{n[0]:0000}"], await Sugerir(Encargado(cusco), "TR-0"));
        Assert.Empty(await Sugerir(Admin(), "TR-%"));
        // El cupo cuenta en su propia transacción dentro de la consulta de solo lectura: la petición 21 de una persona se rechaza.
        var insistente = Admin();
        for (var i = 0; i < 20; i++)
        {
            await Sugerir(insistente, "TR-0");
        }

        var sobrante = await pila.Ejecutar<SugerirNumerosDeTrasladoEntrada, NumerosDeTrasladoSugeridos>(insistente, new SugerirNumerosDeTrasladoEntrada("TR-0"));
        Assert.Equal(CategoriaDeError.Limite, sobrante.Error!.Categoria);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-14")]
    public async Task ElHistorialDeAjustesSeFiltraPorEdicionesYMotivo_SoloEnLaSucursalPedida()
    {
        var lima = await bd.AgregarFuente("lima", recepcion: true);
        var cusco = await bd.AgregarFuente("cusco");
        var uno = await bd.AgregarEdicion();
        var dos = await bd.AgregarEdicion();
        foreach (var (fuente, edicion) in new[] { (lima, uno), (lima, dos), (cusco, uno) })
        {
            await bd.PonerStock(fuente, edicion, 10, 0);
        }

        using var pila = new PilaDeReservas(bd);
        var admin = Admin();
        foreach (var (fuente, edicion, motivo) in new[] { ("lima", uno, "merma"), ("lima", dos, "merma"), ("lima", uno, "danio"), ("cusco", uno, "merma") })
        {
            var ajuste = await pila.Ejecutar<RegistrarAjusteManualEntrada, AjusteRegistrado>(admin, new RegistrarAjusteManualEntrada(fuente, edicion, motivo, 1, null, null, Guid.NewGuid().ToString("N")));
            Assert.True(ajuste.EsExito, ajuste.Error?.Clave);
        }

        async Task<IReadOnlyList<(Guid, string)>> Historial(IReadOnlyList<Guid>? ediciones, string? motivo = null)
        {
            var pagina = (await pila.Ejecutar<ConsultarHistorialDeAjustesEntrada, PaginaDeAjustes>(admin, new ConsultarHistorialDeAjustesEntrada("lima", 1, 20, motivo, ediciones))).Valor;
            Assert.Equal(pagina.Elementos.Count, pagina.Total);
            // Los ajustes de la prueba pueden compartir instante: se comparan por su motivo.
            return [.. pagina.Elementos.Select(a => (a.EdicionId, a.Motivo)).OrderBy(a => a.Motivo, StringComparer.Ordinal)];
        }

        Assert.Equal([(uno, "danio"), (uno, "merma")], await Historial([uno]));
        Assert.Equal([(uno, "merma")], await Historial([uno], "merma"));
        Assert.Equal(3, (await Historial(null)).Count);
        Assert.Empty(await Historial([Guid.NewGuid()]));
    }
}
