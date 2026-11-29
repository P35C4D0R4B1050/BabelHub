using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.Ecommerce.UnitTests.Catalogo;

using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary><c>web-busqueda-en-listas</c> T08: las listas del Inventario compuestas con búsqueda (BUS-01, BUS-16, BUS-17, BUS-24).</summary>
public sealed class BusquedaDeLasListasDeGestionTests
{
    private static readonly Guid Ayacucho = IdentificadorDeSucursal.DesdeCodigo("ayacucho")!.Value;

    private readonly InventarioDeGestionFalso _inventario = new();
    private readonly EdicionesDeGestionFalsas _catalogo = new();
    private readonly SucursalesDeLaGestionFalsas _sucursales = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();

    public BusquedaDeLasListasDeGestionTests() =>
        _inventario.Traslados = _ => ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>>.ConValor(new PaginaDeGestion<TrasladoDeGestion>([], 1, 20, 0));

    private AutorizadorDeLaGestion Autorizador(ActorDePrueba actor) => new(actor, _denegaciones);

    private TrasladosDeLaGestion Traslados(ActorDePrueba? actor = null) =>
        new(Autorizador(actor ?? ActorDePrueba.DeAdministradorCentral()), _inventario, _catalogo, _sucursales);

    private AjustesDeLaGestion Ajustes() =>
        new(Autorizador(ActorDePrueba.DeAdministradorCentral()), _inventario, _catalogo, new PedidosDeLosPanelesFalsos(), _sucursales);

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData("valor-inventado", null)]
    [InlineData(null, "valor-inventado")]
    public async Task UnOrigenOUnDestinoQueNoEstaEnLaRed_SeInformaSinBuscar(string? origen, string? destino)
    {
        _catalogo.Sembrar("Cusco y sus calles");

        var red = (await Traslados().ConsultarDeLaRed(new ConsultaDeTrasladosDeLaRed(Origen: origen, Destino: destino, Texto: "cusco"))).Valor;

        Assert.True(red.FiltroDesconocido);
        Assert.Empty(red.Traslados.Valor.Elementos);
        Assert.Empty(_inventario.FiltrosDeTraslados);
        Assert.Empty(_catalogo.Campos);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-16")]
    public async Task LosTrasladosBuscanPorLasEdicionesDelTitulo_ElNumeroYLaSucursal()
    {
        var libro = _catalogo.Sembrar("Cusco y sus calles");

        var porTexto = (await Traslados().ConsultarDeLaRed(new ConsultaDeTrasladosDeLaRed(EstadoDeTrasladoDeGestion.Aprobado, Texto: " cusco "))).Valor;
        await Traslados().ConsultarDeLaRed(new ConsultaDeTrasladosDeLaRed(Texto: "tr-004"));

        var filtros = _inventario.FiltrosDeTraslados.ToArray();
        Assert.Equal(EstadoDeLaBusqueda.Completa, porTexto.Busqueda);
        Assert.Equal([libro], filtros[0].EdicionIds);
        Assert.Equal((EstadoDeTrasladoDeGestion.Aprobado, (string?)null), (filtros[0].Estado!.Value, filtros[0].Numero));
        Assert.Equal(["cusco"], filtros[0].SucursalesCoincidentes);
        Assert.Equal(("tr-004", (IReadOnlyList<Guid>?)null, (IReadOnlyList<string>?)null), (filtros[1].Numero, filtros[1].EdicionIds, filtros[1].SucursalesCoincidentes));
        Assert.All(_catalogo.Campos, c => Assert.Equal(CamposDeEdicion.Titulo | CamposDeEdicion.Isbn, c));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-16")]
    public async Task ConMasDe50EdicionesSeBuscaConLasPrimerasYSeAvisa()
    {
        var ids = Enumerable.Range(0, 60).Select(i => _catalogo.Sembrar($"Tradiciones {i:00}")).ToList();

        var traslados = (await Traslados(ActorDePrueba.DeEncargadoDe(Ayacucho)).ConsultarDeSucursal(new ConsultaDeTrasladosDeSucursal("ayacucho", Texto: "Tradiciones", Sentido: SentidoDeTraslado.Saliente))).Valor;
        var ajustes = (await Ajustes().ConsultarHistorial(new ConsultaDeAjustesEnPantalla("ayacucho", Texto: "Tradiciones"))).Valor;

        Assert.Equal((EstadoDeLaBusqueda.Recortada, EstadoDeLaBusqueda.Recortada), (traslados.Busqueda, ajustes.Busqueda));
        // Solo la lista pedida se pregunta, siempre dentro de la sucursal.
        var filtro = Assert.Single(_inventario.FiltrosDeTraslados);
        Assert.Equal(("ayacucho", (string?)null), (filtro.CodigoDeOrigen, filtro.CodigoDeDestino));
        Assert.Equal(ids.Take(50), filtro.EdicionIds);
        Assert.Empty(traslados.Entrantes.Valor.Elementos);
        Assert.Equal(ids.Take(50), Assert.Single(_inventario.EdicionesDeAjustes));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-17")]
    public async Task SinCoincidenciasNoSeLlama_YSinCatalogoOSinSucursalesNoHayResultado()
    {
        var nada = (await Traslados().ConsultarDeLaRed(new ConsultaDeTrasladosDeLaRed(Texto: "nada de esto"))).Valor;
        var sinAjustes = (await Ajustes().ConsultarHistorial(new ConsultaDeAjustesEnPantalla("ayacucho", Texto: "nada de esto"))).Valor;
        _catalogo.Caido = true;
        var sinCatalogo = (await Traslados().ConsultarDeLaRed(new ConsultaDeTrasladosDeLaRed(Texto: "cusco"))).Valor;
        var ajustesSinCatalogo = (await Ajustes().ConsultarHistorial(new ConsultaDeAjustesEnPantalla("ayacucho", Texto: "cusco"))).Valor;
        _catalogo.Caido = false;
        _sucursales.Sucursales = null;
        var sinRed = (await Traslados(ActorDePrueba.DeEncargadoDe(Ayacucho)).ConsultarDeSucursal(new ConsultaDeTrasladosDeSucursal("ayacucho", Texto: "cusco"))).Valor;

        Assert.Equal((EstadoDeLaBusqueda.SinCoincidencias, 0), (nada.Busqueda, nada.Traslados.Valor.Total));
        Assert.Equal((EstadoDeLaBusqueda.SinCoincidencias, 0), (sinAjustes.Busqueda, sinAjustes.Ajustes.Valor.Total));
        Assert.False(sinCatalogo.Traslados.Disponible);
        Assert.False(ajustesSinCatalogo.Ajustes.Disponible);
        Assert.False(sinRed.Entrantes.Disponible || sinRed.Salientes.Disponible);
        Assert.Empty(_inventario.FiltrosDeTraslados);
        Assert.Empty(_inventario.EdicionesDeAjustes);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-24")]
    public async Task ElAccesoVaAntesQueLaBusqueda_YUnTextoLargoOUnSentidoInexistenteSeExplican()
    {
        var ajeno = await Traslados(ActorDePrueba.DeEncargadoDe(Ayacucho)).ConsultarDeSucursal(new ConsultaDeTrasladosDeSucursal("cusco", Texto: "nada de esto"));
        Assert.Single(_denegaciones.Eventos);
        Assert.Empty(_catalogo.Busquedas);
        var largo = await Traslados().ConsultarDeLaRed(new ConsultaDeTrasladosDeLaRed(Texto: new string('a', 101)));
        var sentido = await Traslados(ActorDePrueba.DeEncargadoDe(Ayacucho)).ConsultarDeSucursal(new ConsultaDeTrasladosDeSucursal("ayacucho", Sentido: (SentidoDeTraslado)9));
        var historial = await Ajustes().ConsultarHistorial(new ConsultaDeAjustesEnPantalla("ayacucho", Texto: new string('a', 101)));

        Assert.Equal(CategoriaDeError.Prohibido, ajeno.Error!.Categoria);
        Assert.Equal(("texto", "sentido", "texto"), (largo.Error!.Errores[0].Campo, sentido.Error!.Errores[0].Campo, historial.Error!.Errores[0].Campo));
        Assert.Empty(_inventario.FiltrosDeTraslados);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    public async Task LasSucursalesYLasRutasSeBuscanPorElNombre_YLasRutasSeFiltranPorSusExtremos()
    {
        _inventario.Rutas = () => ResultadoDelInventario<IReadOnlyList<RutaDeGestion>>.ConValor(
            [new RutaDeGestion("ayacucho", "cusco", 2), new RutaDeGestion("cusco", "lima", 3), new RutaDeGestion("lima", "ayacucho", 1)]);
        _inventario.Fuentes = () => ResultadoDelInventario<IReadOnlyList<FuenteDeGestion>>.ConValor(
            [new FuenteDeGestion("ayacucho", "Ayacucho", "ayacucho", true), new FuenteDeGestion("cusco", "Cusco", "cusco", false)]);
        var rutas = new RutasDeLaGestion(Autorizador(ActorDePrueba.DeAdministradorCentral()), _inventario, _sucursales);
        var sucursales = new SucursalesDeLaGestion(Autorizador(ActorDePrueba.DeAdministradorCentral()), _inventario, new EncargadosFalsos());

        var porNombre = (await rutas.Buscar(new ConsultaDeRutas("CÚSCO"))).Valor.Rutas.Valor;
        var porExtremos = (await rutas.Buscar(new ConsultaDeRutas(Origen: "cusco", Destino: "lima"))).Valor.Rutas.Valor;
        var inexistente = await rutas.Buscar(new ConsultaDeRutas(Destino: "puno"));
        var unaSucursal = (await sucursales.Buscar("ayacu")).Valor;
        _sucursales.Sucursales = null;
        var sinLista = await rutas.Buscar(new ConsultaDeRutas("cusco"));

        Assert.Equal([("ayacucho", "cusco"), ("cusco", "lima")], porNombre.Select(r => (r.Origen.Codigo, r.Destino.Codigo)));
        Assert.Equal(3, Assert.Single(porExtremos).Dias);
        Assert.Equal("destino", Assert.Single(inexistente.Error!.Errores).Campo);
        Assert.Equal(["ayacucho"], unaSucursal.Sucursales.Valor.Select(s => s.Codigo));
        Assert.Equal(CategoriaDeError.NoDisponible, sinLista.Error!.Categoria);
    }
}
