using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Catalogo.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Catalogo;

/// <summary>Las reglas de la Aplicación del Catálogo en las búsquedas de listas (<c>web-busqueda-en-listas</c> T12): topes del texto, sugerencias, acceso a sus listas y campos de la gestión.</summary>
public sealed class BusquedaDelCatalogoTests
{
    private sealed class SugerenciasEnMemoria : ILecturasDeSugerenciasDelCatalogo
    {
        public List<(TipoDeSugerencia Tipo, string Texto, bool SoloPublicadas, int Maximo)> Pedidas { get; } = [];

        public Task<IReadOnlyList<string>> Sugerir(TipoDeSugerencia tipo, TextoBuscado texto, bool soloPublicadas, int maximo, CancellationToken cancelacion = default)
        {
            Pedidas.Add((tipo, texto.Valor, soloPublicadas, maximo));
            return Task.FromResult<IReadOnlyList<string>>([$"{tipo}"]);
        }
    }

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("a")]
    [InlineData("   ")]
    [Trait("Criterio", "AC-BUS-20")]
    public void LaTienda_AdmiteCualquierTextoCorto(string texto) =>
        Assert.True(new ValidadorDeBusquedaDeObras().Validar(new BusquedaDeObras(texto)).EsValido);

    [Fact]
    [Trait("Criterio", "AC-BUS-15")]
    public void ElCatalogoNacional_ExplicaElTextoLargoYElFiltroInexistente_SinRepetirlos()
    {
        var validador = new ValidadorDeListarObrasDeAdministracion();

        var invalida = validador.Validar(new ListarObrasDeAdministracionEntrada(new string('q', 101), Formato: (FormatoDeEdicion)7));

        Assert.Equal(["q", "formato"], invalida.Errores.Select(e => e.Campo));
        Assert.True(validador.Validar(new ListarObrasDeAdministracionEntrada(new string('q', 100), Categoria: "Técnico", Formato: FormatoDeEdicion.Digital)).EsValido);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-23")]
    public void LoBuscadoEnElCatalogo_NoSeImprime()
    {
        const string Secreto = "texto-buscado";

        Assert.DoesNotContain(Secreto, new BusquedaDeObras(Secreto, Secreto, Secreto, Secreto).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Secreto, new ListarObrasDeAdministracionEntrada(Secreto, Categoria: Secreto).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Secreto, new FiltrosDeObras(Secreto, Secreto, Secreto, Secreto, null, null, null).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Secreto, new FiltrosDeAdministracionDeObras(Secreto, false, Secreto).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-08")]
    public async Task LasSugerencias_PidenSoloLosTiposDelCatalogo_ConSuTope()
    {
        var lecturas = new SugerenciasEnMemoria();
        var sugerencias = new SugerenciasDelCatalogoDeLaAplicacion(lecturas);

        var resultado = await sugerencias.Sugerir(new PeticionDeSugerenciasDelCatalogo("  red ", [TipoDeSugerencia.Titulo, TipoDeSugerencia.Sucursal, TipoDeSugerencia.Isbn], SoloPublicadas: true));

        Assert.Equal([new Sugerencia(TipoDeSugerencia.Titulo, "Titulo"), new Sugerencia(TipoDeSugerencia.Isbn, "Isbn")], resultado.Valor);
        Assert.Equal([(TipoDeSugerencia.Titulo, "red", true, 8), (TipoDeSugerencia.Isbn, "red", true, 8)], lecturas.Pedidas);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("")]
    [InlineData(null)]
    [Trait("Criterio", "AC-BUS-08")]
    public async Task LasSugerencias_ConUnTextoFueraDeSusTopes_NoLeenNada(string? texto)
    {
        var lecturas = new SugerenciasEnMemoria();
        var sugerencias = new SugerenciasDelCatalogoDeLaAplicacion(lecturas);

        Assert.Empty((await sugerencias.Sugerir(new PeticionDeSugerenciasDelCatalogo(texto!, [TipoDeSugerencia.Titulo], false))).Valor);
        Assert.Empty((await sugerencias.Sugerir(new PeticionDeSugerenciasDelCatalogo(new string('a', 101), [TipoDeSugerencia.Titulo], false))).Valor);
        Assert.Empty(lecturas.Pedidas);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-19")]
    public async Task ElCatalogo_CompruebaElAccesoASusListas_AntesDeSugerir_YNoAportaDatosPropios()
    {
        var e = new EntornoDelCatalogo();
        var denegaciones = e.Denegaciones;
        var cliente = new ProveedorDeSugerenciasDelCatalogo(new AutorizadorDelCatalogo(ActorDePrueba.DeCliente(), denegaciones));
        var administracion = new ProveedorDeSugerenciasDelCatalogo(new AutorizadorDelCatalogo(ActorDePrueba.DeAdministradorCentral(), denegaciones));

        Assert.Equal(["catalogo-de-la-tienda", "catalogo-nacional"], cliente.Listas.Order(StringComparer.Ordinal));
        Assert.Empty((await cliente.Sugerir(new PeticionDeSugerencias("catalogo-de-la-tienda", "red"))).Valor);
        Assert.Empty((await administracion.Sugerir(new PeticionDeSugerencias("catalogo-nacional", "red"))).Valor);
        Assert.Empty(denegaciones.Eventos);

        var rechazado = await cliente.Sugerir(new PeticionDeSugerencias("catalogo-nacional", "red"));

        Assert.Equal(CategoriaDeError.Prohibido, rechazado.Error!.Categoria);
        Assert.Single(denegaciones.Eventos);
        Assert.False((await cliente.Sugerir(new PeticionDeSugerencias("otra-lista", "red"))).EsExito);
    }

    [Theory]
    [InlineData("", (CamposDeEdicion)1, 50, "q")]
    [InlineData("catedral", (CamposDeEdicion)0, 50, "campos")]
    [InlineData("catedral", (CamposDeEdicion)8, 50, "campos")]
    [InlineData("catedral", (CamposDeEdicion)7, 51, "maximo")]
    [Trait("Criterio", "AC-BUS-15")]
    public async Task LaBusquedaPorCampos_ValidaElTextoLosCamposYElTope(string texto, CamposDeEdicion campos, int maximo, string campo)
    {
        var e = new EntornoDelCatalogo();
        var caso = new EdicionesParaLaGestionDeLaAplicacion(new AutorizadorDelCatalogo(ActorDePrueba.DePersonalDeLogistica(), e.Denegaciones), new LecturasDelCatalogoEnMemoria(e.Obras));

        var resultado = await caso.BuscarPorCampos(texto, campos, maximo);

        Assert.Equal([campo], resultado.Error!.Errores.Select(x => x.Campo));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-19")]
    public async Task LaBusquedaPorCampos_EsSoloDelPersonal()
    {
        var e = new EntornoDelCatalogo();
        var caso = new EdicionesParaLaGestionDeLaAplicacion(new AutorizadorDelCatalogo(ActorDePrueba.DeCliente(), e.Denegaciones), new LecturasDelCatalogoEnMemoria(e.Obras));

        var resultado = await caso.BuscarPorCampos("catedral", CamposDeEdicion.Titulo);

        Assert.Equal(CategoriaDeError.Prohibido, resultado.Error!.Categoria);
        Assert.Single(e.Denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-17")]
    public async Task LosIngresosDeUnaEdicion_SeFiltranPorEstado()
    {
        var e = new EntornoDelCatalogo();
        var edicion = e.ImpresaSembrada();
        var servicio = e.IngresosDeMercaderia();
        await servicio.Registrar(new RegistrarIngresoEntrada(edicion, 5, "GR-1", null, e.Token(edicion)));
        e.Inventario.RespuestasDeIngreso.Enqueue(RespuestaDeIngreso.SinRespuesta);
        await servicio.Registrar(new RegistrarIngresoEntrada(edicion, 7, "GR-2", null, e.Token(edicion)));

        async Task<string> Cantidades(EstadoDeIngresoSolicitado? estado) =>
            string.Join(',', (await servicio.Listar(new ListarIngresosEntrada(edicion, estado))).Valor.Ingresos.Select(i => i.Cantidad).Order());

        Assert.Equal("5,7", await Cantidades(null));
        Assert.Equal("5", await Cantidades(EstadoDeIngresoSolicitado.Registrado));
        Assert.Equal("7", await Cantidades(EstadoDeIngresoSolicitado.Pendiente));
        Assert.Empty(await Cantidades(EstadoDeIngresoSolicitado.Fallido));

        // El aviso de «hay un pendiente» sale del historial completo: un filtro que lo oculta no lo apaga (CAT-20).
        foreach (var estado in new EstadoDeIngresoSolicitado?[] { null, EstadoDeIngresoSolicitado.Registrado, EstadoDeIngresoSolicitado.Pendiente, EstadoDeIngresoSolicitado.Fallido })
        {
            var historial = (await servicio.Listar(new ListarIngresosEntrada(edicion, estado))).Valor;
            Assert.Equal((true, false), (historial.HayPendiente, historial.FiltroNoDisponible));
        }

        // Lo registrado lo dice el Inventario: sin él, ese filtro no se responde con lo poco que hay aquí (BUS-17); los demás, sí.
        e.Inventario.ListarIngresosCaido = true;
        var registrados = (await servicio.Listar(new ListarIngresosEntrada(edicion, EstadoDeIngresoSolicitado.Registrado))).Valor;
        Assert.Equal((true, true, true), (registrados.FiltroNoDisponible, registrados.InventarioNoRespondio, registrados.HayPendiente));
        Assert.Empty(registrados.Ingresos);
        Assert.Equal("7", await Cantidades(EstadoDeIngresoSolicitado.Pendiente));
        Assert.Equal("5,7", await Cantidades(null));
        Assert.False((await servicio.Listar(new ListarIngresosEntrada(edicion))).Valor.FiltroNoDisponible);
        Assert.Equal(["estado"], (await servicio.Listar(new ListarIngresosEntrada(edicion, (EstadoDeIngresoSolicitado)9))).Error!.Errores.Select(x => x.Campo));
    }
}
