using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.IntegrationTests.Pedidos;

/// <summary>
/// <c>web-busqueda-en-listas</c> T06: la búsqueda y los filtros de las listas de pedidos sobre PostgreSQL real, aplicados a la lista completa antes de paginar, con las líneas visibles de cada quien (BUS-02, BUS-03, BUS-14, BUS-20).
/// </summary>
[Collection(ColeccionPostgresDePedidos.Nombre)]
public sealed class BusquedaDePedidosPostgresTests(PostgresDePedidosFixture bd) : IAsyncLifetime
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    private int _numero;

    public Task InitializeAsync() => bd.Limpiar();

    public Task DisposeAsync() => Task.CompletedTask;

    private static DatosDeLineaNueva Linea(string titulo, string fuente = "LIM", string isbn = "9780000000001", bool traslado = false) =>
        new(Guid.NewGuid(), Guid.NewGuid(), false, titulo, isbn, 1, 50m, 50m, fuente, traslado, traslado ? Guid.NewGuid() : null, null);

    private async Task<Pedido> Pedido(string? numero, int haceMinutos, Guid? cuenta, params DatosDeLineaNueva[] lineas)
    {
        _numero++;
        var creado = Ahora.AddMinutes(-haceMinutos);
        var datos = new DatosDePedidoNuevo(
            Guid.NewGuid(), numero ?? NumeroDePedido.Generar(Random.Shared.Next).Valor, cuenta ?? Guid.NewGuid(), TipoDeEntregaDelPedido.Recojo, null, null, 0m, lineas.Sum(l => l.Importe), null,
            new("t-1", creado), new("p-1", creado), null, lineas, creado);
        var creacion = Ecommerce.Domain.Pedidos.Pedido.Crear(datos);
        Assert.True(creacion.Pedido is not null, creacion.Rechazo.ToString());
        var pedido = creacion.Pedido!;
        Assert.True(await bd.Pedidos.Agregar(pedido));
        return pedido;
    }

    private async Task<(IReadOnlyList<Guid> Ids, int Total)> Listar(CriterioDeListado criterio)
    {
        var pagina = await bd.Pedidos.Listar(criterio);
        return ([.. pagina.Pedidos.Select(p => p.Id)], pagina.Total);
    }

    private static CriterioDeListado Todo(BusquedaDePedidos? busqueda = null, EstadoDePedido? estado = null, int pagina = 1) => new(null, null, false, estado, pagina, 20, busqueda);

    /// <summary>Como la lee la Aplicación: el número tal cual, el título si lo hay y el ISBN si lo escrito puede serlo.</summary>
    private static BusquedaDePedidos Texto(string escrito, params string[] sucursales)
    {
        var texto = Ecommerce.Application.Plataforma.TextoBuscado.Leer(escrito).Texto!;
        return new BusquedaDePedidos(texto.Valor, texto.Comparable.Length > 0 ? texto.Valor : null, texto.Isbn.Length > 0 ? texto.Isbn : null, sucursales);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-02")]
    public async Task ElTextoYElEstadoSeAplicanSobreTodaLaListaAntesDePaginar()
    {
        var buscado = await Pedido(null, 100, null, Linea("Conversación en La Catedral"));
        for (var i = 0; i < 44; i++)
        {
            await Pedido(null, i, null, Linea($"Otro libro {i}"));
        }

        var mismoTituloEnOtroEstado = await Pedido(null, 200, null, Linea("La catedral del mar", traslado: true));
        mismoTituloEnOtroEstado.RegistrarTraslado(mismoTituloEnOtroEstado.Lineas[0].Id, EstadoDeLineaImpresa.EnTransito, null, Ahora);
        await bd.Pedidos.Actualizar(mismoTituloEnOtroEstado);

        var sinFiltro = await Listar(Todo(pagina: 3));
        var conAmbos = await Listar(Todo(Texto("catedral"), EstadoDePedido.Confirmado));
        var soloTexto = await Listar(Todo(Texto("catedral")));

        Assert.Contains(buscado.Id, sinFiltro.Ids);
        Assert.Equal([buscado.Id], conAmbos.Ids);
        Assert.Equal(1, conAmbos.Total);
        Assert.Equal(2, soloTexto.Total);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-03")]
    [InlineData("conversacion", true)]
    [InlineData("CATEDRAL", true)]
    [InlineData("Conversación en", true)]
    [InlineData("978612", true)]
    [InlineData("978-612 0000", true)]
    [InlineData("a2b3", true)]
    [InlineData("b3c4", false)]
    [InlineData("612000", false)]
    public async Task ElTituloPorUnaParte_ElIsbnYElNumeroPorSuComienzo(string escrito, bool encuentra)
    {
        var pedido = await Pedido("A2B3C4D5E6", 1, null, Linea("Conversación en La Catedral", isbn: "9786120000000"));

        var (ids, total) = await Listar(Todo(Texto(escrito)));

        Assert.Equal(encuentra ? [pedido.Id] : [], ids);
        Assert.Equal(ids.Count, total);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-20")]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("*")]
    [InlineData("\"")]
    [InlineData("'")]
    [InlineData("\\")]
    [InlineData("100% _real_ \"y\" 'x' *\\")]
    [InlineData("％")]
    public async Task CadaCaracterEsLiteral(string escrito)
    {
        var raro = await Pedido(null, 1, null, Linea($"Raro {escrito} fin"));
        await Pedido(null, 2, null, Linea("Libro corriente"));

        Assert.Equal([raro.Id], (await Listar(Todo(Texto(escrito)))).Ids);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    public async Task OtrasListasEncuentranLineasPorTituloYPedidosPorNumero_YLasFallidasTambienPorElNumeroCorto()
    {
        var pedido = await Pedido("CCCC444444", 1, null, Linea("Conversación en La Catedral"), Linea("Otro"));
        await Pedido("DDDD555555", 2, null, Linea("Ficciones"));
        await bd.Ejecutar(
            "INSERT INTO pedidos.entregas (id, pedido_id, estado, iniciada_por, rol_del_iniciador, intentos, creada_en) "
            + $"VALUES ('{Guid.NewGuid()}', '{pedido.Id}', 'fallida', '{Guid.NewGuid()}', 'encargado-de-sucursal', 3, now())");

        var catedral = pedido.Lineas.Single(l => l.Titulo.StartsWith("Conv", StringComparison.Ordinal)).Id;
        Assert.Equal([catedral], await bd.Pedidos.LineasPorTitulo("catedral", null));
        Assert.Equal([catedral], await bd.Pedidos.LineasPorTitulo("catedral", [catedral, Guid.NewGuid()]));
        Assert.Empty(await bd.Pedidos.LineasPorTitulo("catedral", [pedido.Lineas.Single(l => l.Id != catedral).Id]));
        Assert.Empty(await bd.Pedidos.LineasPorTitulo("%", null));
        Assert.Equal([pedido.Id], await bd.Pedidos.PedidosPorNumero("cccc"));
        Assert.Empty(await bd.Pedidos.PedidosPorNumero("C_C"));
        foreach (var escrito in new[] { "cccc4", pedido.Id.ToString("N")[..6].ToUpperInvariant() })
        {
            var fallidas = await bd.Pedidos.OperacionesFallidas(1, 20, escrito);
            Assert.Equal(("CCCC444444", 1), (Assert.Single(fallidas.Operaciones).Numero, fallidas.Total));
        }

        Assert.Equal(0, (await bd.Pedidos.OperacionesFallidas(1, 20, "dddd")).Total);
        Assert.Equal(0, (await bd.Pedidos.OperacionesFallidas(1, 20, null, "anulacion")).Total);
        Assert.Equal(1, (await bd.Pedidos.OperacionesFallidas(1, 20, null, "entrega")).Total);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-14")]
    public async Task ElEncargadoYElClienteSoloComparanConLoQueVen_YLaSucursalSeBuscaYSeFiltraPorLaLinea()
    {
        var cuenta = Guid.NewGuid();
        var compartido = await Pedido("AAAA222222", 1, cuenta, Linea("Libro de Lima", "LIM"), Linea("Libro de Cusco", "CUS"));
        var ajeno = await Pedido("BBBB333333", 2, null, Linea("Libro de Cusco", "CUS"));
        CriterioDeListado DeLima(string escrito) => new(null, "LIM", false, null, 1, 20, Texto(escrito));
        CriterioDeListado DelCliente(string escrito) => new(cuenta, null, false, null, 1, 20, Texto(escrito));

        Assert.Equal([compartido.Id], (await Listar(DeLima("de lima"))).Ids);
        Assert.Empty((await Listar(DeLima("de cusco"))).Ids);
        Assert.Empty((await Listar(DeLima("BBBB"))).Ids);
        Assert.Equal([compartido.Id], (await Listar(DelCliente("de cusco"))).Ids);
        Assert.Empty((await Listar(DelCliente("BBBB"))).Ids);
        // Por sucursal: el texto trae las coincidentes y el filtro, una; ambos miran la línea impresa.
        Assert.Equal([compartido.Id], (await Listar(Todo(Texto("zzz", "LIM")))).Ids);
        Assert.Equal([compartido.Id, ajeno.Id], (await Listar(Todo(Texto("zzz", "CUS", "LIM")))).Ids);
        Assert.Equal([compartido.Id], (await Listar(new CriterioDeListado(null, null, false, null, 1, 20, CodigoDeSucursalFiltrada: "LIM"))).Ids);
        Assert.Empty((await Listar(new CriterioDeListado(null, null, false, null, 1, 20, Texto("BBBB"), "LIM"))).Ids);
    }
}
