using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary><c>web-paneles-de-gestion</c> T16: la composición de las sucursales y las rutas (PNL-03, PNL-20 a PNL-24, PNL-29).</summary>
public sealed class SucursalesYRutasDeLaGestionTests
{
    private static readonly Guid Administradora = Guid.NewGuid();
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    private readonly InventarioDeGestionFalso _inventario = new();
    private readonly SucursalesDeLaGestionFalsas _sucursales = new();
    private readonly EncargadosFalsos _usuarios = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();

    private SucursalesDeLaGestion Sucursales(ActorDePrueba? actor = null) =>
        new(new AutorizadorDeLaGestion(actor ?? ActorDePrueba.DeAdministradorCentral(Administradora), _denegaciones), _inventario, _usuarios);

    private RutasDeLaGestion Rutas(ActorDePrueba? actor = null) =>
        new(new AutorizadorDeLaGestion(actor ?? ActorDePrueba.DeAdministradorCentral(Administradora), _denegaciones), _inventario, _sucursales);

    private void SembrarLaRed(params string[] codigos)
    {
        _inventario.Fuentes = () => ResultadoDelInventario<IReadOnlyList<FuenteDeGestion>>.ConValor(
            [.. codigos.Select((c, i) => new FuenteDeGestion(c, c.ToUpperInvariant(), c, i == 0))]);
        _inventario.Fuente = c => ResultadoDelInventario<FuenteConTotales>.ConValor(new FuenteConTotales(c, c.ToUpperInvariant(), c, false, 10, 2, 8, "987654321"));
        _inventario.Unidades = _ => ResultadoDelInventario<UnidadesVendidasDeGestion>.ConValor(
            new UnidadesVendidasDeGestion(30, codigos.Length * 3, [.. codigos.Select(c => new VendidasDeFuente(c, 3))]));
    }

    // ---------- Sucursales (PNL-20) ----------

    [Fact]
    [Trait("Criterio", "AC-PNL-20")]
    public async Task CadaSucursalMuestraSuEncargadoSusCifrasYSiEsDeRecepcion_ConElTotalDeLaRed()
    {
        SembrarLaRed("ayacucho", "cusco", "lima");
        _usuarios.Sembrar("Rosa Quispe", "ayacucho");
        _usuarios.Sembrar("Juan Huamán", "cusco");
        _usuarios.Sembrar("Ana Flores", "cusco");

        var listado = (await Sucursales().Consultar()).Valor;

        var filas = listado.Sucursales.Valor;
        Assert.Equal(["ayacucho", "cusco", "lima"], filas.Select(f => f.Codigo));
        Assert.Equal(["Rosa Quispe", "Juan Huamán, Ana Flores", null], filas.Select(f => f.Encargado.Valor.NombreDelEncargado));
        Assert.Equal([true, false, false], filas.Select(f => f.EsFuenteDeRecepcion));
        Assert.All(filas, f => Assert.Equal((new TotalesDeStock(10, 2, 8), 3), (f.Totales.Valor, f.UnidadesVendidas30.Valor)));
        Assert.Equal((new TotalesDeStock(30, 6, 24), 9), (listado.Total.Totales.Valor, listado.Total.UnidadesVendidas30.Valor));
        Assert.All(_usuarios.Filtros, f => Assert.Equal((RolDeCuenta.EncargadoDeSucursal, true), (f.Rol!.Value, f.Activo!.Value)));
    }

    [Fact]
    public async Task ConVeinteSucursalesSon22LlamadasAlInventario_ComoMuchoOchoALaVez()
    {
        SembrarLaRed([.. Enumerable.Range(1, 20).Select(i => $"sede-{i:00}")]);
        var soltar = new TaskCompletionSource();
        _inventario.Retener = soltar.Task;

        var enCurso = Sucursales().Consultar();
        soltar.SetResult();
        var listado = (await enCurso).Valor;

        Assert.Equal(20, listado.Sucursales.Valor.Count);
        Assert.Equal(22, _inventario.Llamadas.Count);
        Assert.InRange(_inventario.MaximoALaVez, 2, 8);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-20")]
    public async Task LaListaDeEncargadosSigueElCursorDeIdentidad()
    {
        SembrarLaRed("ayacucho", "cusco");
        _usuarios.PorPagina = 1;
        _usuarios.Sembrar("Rosa Quispe", "ayacucho");
        _usuarios.Sembrar("Juan Huamán", "cusco");

        var filas = (await Sucursales().Consultar()).Valor.Sucursales.Valor;

        Assert.Equal(["Rosa Quispe", "Juan Huamán"], filas.Select(f => f.Encargado.Valor.NombreDelEncargado));
        Assert.Equal(2, _usuarios.Filtros.Count);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task ConIdentidadCaidaNadieQuedaSinEncargado()
    {
        SembrarLaRed("ayacucho");
        _usuarios.Caida = true;

        var listado = (await Sucursales().Consultar()).Valor;

        var fila = Assert.Single(listado.Sucursales.Valor);
        Assert.Equal(EstadoDeBloque.NoDisponible, fila.Encargado.Estado);
        Assert.Equal(new TotalesDeStock(10, 2, 8), fila.Totales.Valor);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task SiFaltaUnaSucursalNoHayTotalDeStock_YSuLimiteSeVeEnSuFila()
    {
        SembrarLaRed("ayacucho", "cusco");
        var fuente = _inventario.Fuente!;
        _inventario.Fuente = c => c == "cusco"
            ? ResultadoDelInventario<FuenteConTotales>.Limitada("INV-LIMITE-EXCEDIDO") with { Limite = new RechazoPorLimiteDelInventario("por-usuario", 25, Ahora) }
            : fuente(c);
        _inventario.Unidades = _ => ResultadoDelInventario<UnidadesVendidasDeGestion>.SinRespuesta;

        var listado = (await Sucursales().Consultar()).Valor;

        Assert.Equal((EstadoDeBloque.Limitado, 25), (listado.Sucursales.Valor[1].Totales.Estado, listado.Sucursales.Valor[1].Totales.EsperaEnSegundos!.Value));
        Assert.True(listado.Sucursales.Valor[0].Totales.Disponible);
        Assert.Equal(EstadoDeBloque.NoDisponible, listado.Total.Totales.Estado);
        Assert.Equal(EstadoDeBloque.NoDisponible, listado.Total.UnidadesVendidas30.Estado);
        Assert.All(listado.Sucursales.Valor, f => Assert.Equal(EstadoDeBloque.NoDisponible, f.UnidadesVendidas30.Estado));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task SinLaListaDeSucursalesNoHayFilasNiTotalDeStock()
    {
        var listado = (await Sucursales().Consultar()).Valor;

        Assert.Equal(EstadoDeBloque.NoDisponible, listado.Sucursales.Estado);
        Assert.Equal(EstadoDeBloque.NoDisponible, listado.Total.Totales.Estado);
        Assert.Empty(_usuarios.Filtros);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData("encargado", CategoriaDeError.Prohibido)]
    [InlineData("logistica", CategoriaDeError.Prohibido)]
    [InlineData("cliente", CategoriaDeError.Prohibido)]
    [InlineData("visitante", CategoriaDeError.NoAutenticado)]
    public async Task SoloLaAdministracionVeYCambiaSucursalesYRutas_ConUnEventoPorIntento(string quien, CategoriaDeError categoria)
    {
        SembrarLaRed("ayacucho");
        var actor = quien switch
        {
            "encargado" => ActorDePrueba.DeEncargadoDe(IdentificadorDeSucursal.DesdeCodigo("ayacucho")!.Value),
            "logistica" => ActorDePrueba.DePersonalDeLogistica(),
            "cliente" => ActorDePrueba.DeCliente(),
            _ => ActorDePrueba.Anonimo(),
        };
        var sucursales = Sucursales(actor);
        var rutas = Rutas(actor);

        ErrorDeAplicacion?[] errores =
        [
            (await sucursales.Consultar()).Error,
            (await sucursales.ConsultarParaEditar("ayacucho")).Error,
            (await sucursales.ConsultarRecepcion()).Error,
            (await sucursales.Registrar(new RegistrarSucursalEnPantallaEntrada("puno", "Puno", "puno", null))).Error,
            (await sucursales.Editar(new EditarSucursalEnPantallaEntrada("ayacucho", "Ayacucho", "ayacucho", null))).Error,
            (await sucursales.DesignarRecepcion("ayacucho")).Error,
            (await rutas.Consultar()).Error,
            (await rutas.Definir(new DefinirRutaEnPantallaEntrada("ayacucho", "cusco", 2))).Error,
        ];

        Assert.All(errores, e => Assert.Equal(categoria, e!.Categoria));
        Assert.Equal(errores.Length, _denegaciones.Eventos.Count);
        Assert.Empty(_inventario.Llamadas);
        Assert.Empty(_usuarios.Filtros);
    }

    // ---------- Alta, edición y recepción (PNL-21, PNL-29) ----------

    [Fact]
    [Trait("Criterio", "AC-PNL-21")]
    public async Task ParaEditarLlegaElContacto_YLaRecepcionDiceCualEsLaActual()
    {
        SembrarLaRed("ayacucho", "cusco");

        var editar = (await Sucursales().ConsultarParaEditar("cusco")).Valor.Valor;
        var recepcion = (await Sucursales().ConsultarRecepcion()).Valor.Valor;

        Assert.Equal(new SucursalParaEditar("cusco", "CUSCO", "cusco", "987654321"), editar);
        Assert.Equal("ayacucho", recepcion.CodigoActual);
        Assert.Equal(["ayacucho", "cusco"], recepcion.Sucursales.Select(s => s.Codigo));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-21")]
    public async Task RegistrarEditarYDesignarSeAplican()
    {
        FuenteARegistrar? registrada = null;
        CambiosDeFuente? cambios = null;
        FuenteConTotales Guardada(string codigo) => new(codigo, "Puno", "puno", false, 0, 0, 0);
        _inventario.Registro = f => { registrada = f; return ResultadoDelInventario<FuenteConTotales>.ConValor(Guardada(f.Codigo)); };
        _inventario.Edicion = (c, f) => { cambios = f; return ResultadoDelInventario<FuenteConTotales>.ConValor(Guardada(c)); };
        _inventario.Recepcion = _ => ResultadoDelInventario.Correcta;

        var alta = (await Sucursales().Registrar(new RegistrarSucursalEnPantallaEntrada(" puno ", " Puno ", " puno ", "  "))).Valor;
        var edicion = (await Sucursales().Editar(new EditarSucursalEnPantallaEntrada("puno", "Puno Centro", "puno", " 987654321 "))).Valor;
        var recepcion = (await Sucursales().DesignarRecepcion("puno")).Valor;

        Assert.Equal(new FuenteARegistrar("puno", "Puno", "puno", null), registrada);
        Assert.Equal(new CambiosDeFuente("Puno Centro", "puno", "987654321"), cambios);
        Assert.All([alta, edicion, recepcion], r => Assert.Equal(new SucursalGuardada("puno"), r.Valor));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-29")]
    public async Task LoQueFaltaSeDiceSinLlamar()
    {
        var alta = (await Sucursales().Registrar(new RegistrarSucursalEnPantallaEntrada("a b", " ", null, null))).Valor;
        var edicion = (await Sucursales().Editar(new EditarSucursalEnPantallaEntrada("puno", null, " ", null))).Valor;

        Assert.Equal(["codigo", "nombre", "region"], alta.Rechazo!.Campos.Select(c => c.Campo));
        Assert.Equal(["nombre", "region"], edicion.Rechazo!.Campos.Select(c => c.Campo));
        Assert.Empty(_inventario.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-29")]
    public async Task UnCodigoRepetidoSeExplica_YUnaSucursalQueNoExisteNoMuestraNada()
    {
        _inventario.Registro = _ => ResultadoDelInventario<FuenteConTotales>.Rechazo(409, "INV-FUENTE-DUPLICADA");
        _inventario.Edicion = (_, _) => ResultadoDelInventario<FuenteConTotales>.Rechazo(404, "INV-NO-ENCONTRADO");
        _inventario.Recepcion = _ => ResultadoDelInventario.Rechazo(404, "INV-NO-ENCONTRADO");
        _inventario.Fuente = _ => ResultadoDelInventario<FuenteConTotales>.Rechazo(404, "INV-NO-ENCONTRADO");

        var repetida = (await Sucursales().Registrar(new RegistrarSucursalEnPantallaEntrada("puno", "Puno", "puno", null))).Valor;
        ErrorDeAplicacion?[] inexistentes =
        [
            (await Sucursales().Editar(new EditarSucursalEnPantallaEntrada("puno", "Puno", "puno", null))).Error,
            (await Sucursales().DesignarRecepcion("puno")).Error,
            (await Sucursales().ConsultarParaEditar("puno")).Error,
            (await Sucursales().ConsultarParaEditar("../x")).Error,
        ];

        Assert.Equal(MotivoDeRechazoEnPantalla.SucursalDuplicada, repetida.Rechazo!.Causa);
        Assert.All(inexistentes, e => Assert.Equal(CategoriaDeError.NoEncontrado, e!.Categoria));
        Assert.Empty(_denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-24")]
    public async Task ConLaRespuestaPerdidaLasEscriturasQuedanSinConfirmar()
    {
        var alta = (await Sucursales().Registrar(new RegistrarSucursalEnPantallaEntrada("puno", "Puno", "puno", null))).Valor;
        var recepcion = (await Sucursales().DesignarRecepcion("puno")).Valor;
        var ruta = (await Rutas().Definir(new DefinirRutaEnPantallaEntrada("ayacucho", "cusco", 2))).Valor;

        Assert.Equal(
            [DesenlaceDeEscritura.SinConfirmar, DesenlaceDeEscritura.SinConfirmar, DesenlaceDeEscritura.SinConfirmar],
            [alta.Desenlace, recepcion.Desenlace, ruta.Desenlace]);
    }

    // ---------- Rutas (PNL-22) ----------

    [Fact]
    [Trait("Criterio", "AC-PNL-22")]
    public async Task SeListanLasRutasDefinidasConNombres_YTodasLasSucursalesParaElegir()
    {
        _inventario.Rutas = () => ResultadoDelInventario<IReadOnlyList<RutaDeGestion>>.ConValor([new RutaDeGestion("cusco", "ayacucho", 2), new RutaDeGestion("lima", "cusco", null)]);

        var listado = (await Rutas().Consultar()).Valor;

        Assert.Equal(new FilaDeRuta(new SucursalEnPantalla("cusco", "Cusco"), new SucursalEnPantalla("ayacucho", "Ayacucho"), 2), Assert.Single(listado.Rutas.Valor));
        Assert.Equal(["ayacucho", "cusco", "lima"], listado.Sucursales.Valor.Select(s => s.Codigo));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-22")]
    public async Task DefinirORegistrarElPlazoSeAplica()
    {
        _inventario.Ruta = (o, d, dias) => ResultadoDelInventario<RutaDeGestion>.ConValor(new RutaDeGestion(o, d, dias));

        var resultado = (await Rutas().Definir(new DefinirRutaEnPantallaEntrada("cusco", "ayacucho", 3))).Valor;

        Assert.Equal(new RutaDefinida("cusco", "ayacucho", 3), resultado.Valor);
        Assert.Equal(["definir-ruta cusco ayacucho 3"], _inventario.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-29")]
    [InlineData(422, "INV-RUTA-INVALIDA", MotivoDeRechazoEnPantalla.RutaInvalida)]
    [InlineData(400, "INV-VALIDACION-INVALIDA", MotivoDeRechazoEnPantalla.DatoInvalido)]
    [InlineData(404, "INV-NO-ENCONTRADO", MotivoDeRechazoEnPantalla.NoEncontrado)]
    public async Task UnaRutaRechazadaSeExplica(int estado, string codigo, MotivoDeRechazoEnPantalla causa)
    {
        _inventario.Ruta = (_, _, _) => ResultadoDelInventario<RutaDeGestion>.Rechazo(estado, codigo);

        var resultado = (await Rutas().Definir(new DefinirRutaEnPantallaEntrada("lima", "lima", 0))).Valor;

        Assert.Equal(causa, resultado.Rechazo!.Causa);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-29")]
    public async Task UnaRutaIncompletaSeDiceSinLlamar()
    {
        var resultado = (await Rutas().Definir(new DefinirRutaEnPantallaEntrada(null, "a b", null))).Valor;

        Assert.Equal(["origen", "destino", "dias"], resultado.Rechazo!.Campos.Select(c => c.Campo));
        Assert.Empty(_inventario.Llamadas);
    }
}
