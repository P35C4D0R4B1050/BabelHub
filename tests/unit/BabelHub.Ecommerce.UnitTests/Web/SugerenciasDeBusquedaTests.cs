using System.Reflection;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.Ecommerce.Domain.Web;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Devoluciones;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary><c>web-busqueda-en-listas</c> T08: la composición de las sugerencias y la dueña <c>Web</c> (BUS-07, BUS-08, BUS-19, BUS-21, BUS-22).</summary>
public sealed class SugerenciasDeBusquedaTests
{
    private sealed class Limites : IControlDeLimites
    {
        public List<(string Politica, string? Sujeto)> Reservas { get; } = [];

        public ResultadoDeLimite? Forzado { get; set; }

        public Task<ResultadoDeLimite> Reservar(ClaveDePolitica politica, string? sujeto = null, string? claveDelLlamador = null, HuellaDeSujeto? huella = null, ClaveDeIdempotencia? idempotencia = null, CancellationToken cancelacion = default)
        {
            Reservas.Add((politica.Valor, sujeto));
            return Task.FromResult(Forzado ?? ResultadoDeLimite.PermitidoSinContar());
        }

        public Task Liberar(ReservaDeLimite reserva, CancellationToken cancelacion = default) => Task.CompletedTask;

        public Task Completar(ReservaDeLimite reserva, ResultadoMinimo resultado, CancellationToken cancelacion = default) => Task.CompletedTask;

        public Task Fallar(ReservaDeLimite reserva, CancellationToken cancelacion = default) => Task.CompletedTask;
    }

    private sealed class Dueno(params string[] listas) : IProveedorDeSugerencias
    {
        public List<PeticionDeSugerencias> Peticiones { get; } = [];

        public ErrorDeAplicacion? Rechazo { get; set; }

        public List<Sugerencia> Suyas { get; } = [];

        public IReadOnlyCollection<string> Listas { get; } = listas;

        public Task<Resultado<IReadOnlyList<Sugerencia>>> Sugerir(PeticionDeSugerencias peticion, CancellationToken cancelacion = default)
        {
            Peticiones.Add(peticion);
            return Task.FromResult(Rechazo is null ? Resultado<IReadOnlyList<Sugerencia>>.Exito([.. Suyas]) : Resultado<IReadOnlyList<Sugerencia>>.Fallo(Rechazo));
        }
    }

    private sealed class Catalogo : ISugerenciasDelCatalogo
    {
        public List<PeticionDeSugerenciasDelCatalogo> Peticiones { get; } = [];

        public bool Falla { get; set; }

        public List<Sugerencia> Valores { get; } = [new(TipoDeSugerencia.Titulo, "La Catedral"), new(TipoDeSugerencia.Titulo, "Catálogo"), new(TipoDeSugerencia.Autor, "Catalina")];

        public Task<Resultado<IReadOnlyList<Sugerencia>>> Sugerir(PeticionDeSugerenciasDelCatalogo peticion, CancellationToken cancelacion = default)
        {
            Peticiones.Add(peticion);
            return Task.FromResult(Falla
                ? Resultado<IReadOnlyList<Sugerencia>>.Fallo(RechazosDeBusqueda.ServicioNoDisponible())
                : Resultado<IReadOnlyList<Sugerencia>>.Exito([.. Valores.Where(v => peticion.Tipos.Contains(v.Tipo))]));
        }
    }

    private readonly Limites _limites = new();
    private readonly Catalogo _catalogo = new();
    private readonly SucursalesDeLaGestionFalsas _sucursales = new() { Sucursales = [new("cat", "Catacaos", "piura"), new("lima", "Lima", "lima")] };
    private readonly Dueno _dueno = new([.. ListaBuscable.Todas.Where(l => l.CamposSugeridos.Count > 0).Select(l => l.Clave)]);

    private SugerenciasDeLaBusqueda Caso(ActorDePrueba? actor = null, params IProveedorDeSugerencias[] duenos) =>
        new(actor ?? ActorDePrueba.DeAdministradorCentral(), _limites, duenos.Length == 0 ? [_dueno] : duenos, _catalogo, _sucursales);

    [Fact]
    [Trait("Criterio", "AC-BUS-22")]
    public async Task CadaPeticionReservaElCupoPropio_DeLaPersonaOdelOrigen_YSobreElSeRechazaSinPreguntarANadie()
    {
        var actor = ActorDePrueba.DeAdministradorCentral();
        await Caso(actor).Sugerir(new ConsultaDeSugerencias("lista-inventada", "cat"));
        await Caso(ActorDePrueba.Anonimo()).Sugerir(new ConsultaDeSugerencias(ClavesDeListas.CatalogoDeLaTienda, "cat"));
        _limites.Forzado = ResultadoDeLimite.Excedido("sugerencias-por-usuario", 42, DateTimeOffset.UnixEpoch);
        var preguntadas = _dueno.Peticiones.Count;

        var sobrante = await Caso(actor).Sugerir(new ConsultaDeSugerencias(ClavesDeListas.Pedidos, "cat"));

        Assert.Equal([("sugerencias-por-usuario", actor.Actual!.UsuarioId!.Value.ToString("D")), ("sugerencias-por-origen", null)], _limites.Reservas.Take(2));
        Assert.Equal((CategoriaDeError.Limite, "42"), (sobrante.Error!.Categoria, Assert.Single(sobrante.Error.Errores).Clave));
        Assert.Equal(preguntadas, _dueno.Peticiones.Count);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-19")]
    [InlineData(null)]
    [InlineData("lista-inventada")]
    [InlineData("usuarios")]
    [InlineData("mis-hojas")]
    public async Task UnaListaInexistenteOSinSugerenciasNoSugiereNada(string? lista)
    {
        var resultado = await Caso().Sugerir(new ConsultaDeSugerencias(lista, "cat"));

        Assert.Equal((CategoriaDeError.Validacion, "lista"), (resultado.Error!.Categoria, Assert.Single(resultado.Error.Errores).Campo));
        Assert.Empty(_dueno.Peticiones);
        Assert.Empty(_catalogo.Peticiones);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-19")]
    public async Task ElDuenoCompruebaElAccesoAntesDeTodo_YSuRechazoNoDevuelveNada()
    {
        _dueno.Rechazo = new ErrorDeAplicacion(CategoriaDeError.Prohibido, "prohibido");

        var rechazada = await Caso().Sugerir(new ConsultaDeSugerencias(ClavesDeListas.TrasladosDeSucursal, "c", "ayacucho"));
        var sinDueno = await Caso(null, new Dueno("otra")).Sugerir(new ConsultaDeSugerencias(ClavesDeListas.Pedidos, "cat"));
        var conDos = await Caso(null, _dueno, new Dueno(ClavesDeListas.Pedidos)).Sugerir(new ConsultaDeSugerencias(ClavesDeListas.Pedidos, "cat"));

        Assert.Equal(CategoriaDeError.Prohibido, rechazada.Error!.Categoria);
        Assert.Equal(("ayacucho", "c"), (_dueno.Peticiones[0].SucursalDeLaPantalla, _dueno.Peticiones[0].Texto));
        Assert.Equal((CategoriaDeError.NoDisponible, CategoriaDeError.NoDisponible), (sinDueno.Error!.Categoria, conDos.Error!.Categoria));
        Assert.Empty(_catalogo.Peticiones);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData("ca", ConstructorDeValidacion.DemasiadoCorto)]
    [InlineData("   ", ConstructorDeValidacion.DemasiadoCorto)]
    [InlineData(null, ConstructorDeValidacion.DemasiadoCorto)]
    [InlineData("largo", ConstructorDeValidacion.DemasiadoLargo)]
    public async Task ElMinimoYElMaximoSeCompruebanEnElServidor_DespuesDelAcceso(string? texto, string clave)
    {
        var escrito = texto == "largo" ? new string('a', 101) : texto;

        var resultado = await Caso().Sugerir(new ConsultaDeSugerencias(ClavesDeListas.Pedidos, escrito));

        Assert.Equal(("texto", clave), (resultado.Error!.Errores[0].Campo, resultado.Error.Errores[0].Clave));
        Assert.Single(_dueno.Peticiones);
        Assert.Empty(_catalogo.Peticiones);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-08")]
    public async Task CadaListaSugiereSoloSusTipos_PrimeroLasQueEmpiezanAsi_YHastaOcho()
    {
        _dueno.Suyas.AddRange([new(TipoDeSugerencia.NumeroDePedido, "CAT2345678"), new(TipoDeSugerencia.NumeroDeTraslado, "TR-0001")]);

        var tienda = (await Caso().Sugerir(new ConsultaDeSugerencias(ClavesDeListas.CatalogoDeLaTienda, " cat "))).Valor;
        var envios = (await Caso().Sugerir(new ConsultaDeSugerencias(ClavesDeListas.Envios, "cat"))).Valor;
        _dueno.Suyas.AddRange(Enumerable.Range(0, 20).Select(i => new Sugerencia(TipoDeSugerencia.NumeroDePedido, $"CAT{i:0000000}")));
        var pedidos = (await Caso().Sugerir(new ConsultaDeSugerencias(ClavesDeListas.Pedidos, "cat"))).Valor;
        var biblioteca = await Caso().Sugerir(new ConsultaDeSugerencias(ClavesDeListas.MiBiblioteca, "cat"));

        Assert.Equal(["Catálogo", "Catalina", "La Catedral"], tienda.Select(s => s.Texto));
        Assert.Equal([(TipoDeSugerencia.NumeroDePedido, "CAT2345678"), (TipoDeSugerencia.Sucursal, "Catacaos")], envios.Select(s => (s.Tipo, s.Texto)));
        Assert.Equal(8, pedidos.Count);
        // La tienda solo obras publicadas; Mi biblioteca, solo los títulos que da su dueño.
        Assert.True(_catalogo.Peticiones[0].SoloPublicadas);
        Assert.False(_catalogo.Peticiones[1].SoloPublicadas);
        Assert.Equal(2, _catalogo.Peticiones.Count);
        Assert.Empty(biblioteca.Valor);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-10")]
    public async Task SiAlgoNecesarioNoRespondeNoHaySugerenciasParciales()
    {
        _catalogo.Falla = true;
        var sinCatalogo = await Caso().Sugerir(new ConsultaDeSugerencias(ClavesDeListas.Pedidos, "cat"));
        _catalogo.Falla = false;
        _sucursales.Sucursales = null;
        var sinSucursales = await Caso().Sugerir(new ConsultaDeSugerencias(ClavesDeListas.Pedidos, "cat"));

        Assert.Equal((CategoriaDeError.NoDisponible, CategoriaDeError.NoDisponible), (sinCatalogo.Error!.Categoria, sinSucursales.Error!.Categoria));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-19")]
    public void CadaListaConSugerenciasTieneExactamenteUnDuenoEnLaAplicacion()
    {
        var duenos = typeof(SugerenciasDeLaBusqueda).Assembly.GetTypes().Where(t => !t.IsInterface && typeof(IProveedorDeSugerencias).IsAssignableFrom(t)).ToList();

        var listas = duenos.SelectMany(t =>
        {
            var constructor = Assert.Single(t.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));
            return ((IProveedorDeSugerencias)constructor.Invoke(new object?[constructor.GetParameters().Length])).Listas;
        });

        Assert.Equal(ListaBuscable.Todas.Where(l => l.CamposSugeridos.Count > 0).Select(l => l.Clave).Order(StringComparer.Ordinal), listas.Order(StringComparer.Ordinal));
    }

    // ---------- Web como dueña ----------

    private readonly InventarioDeGestionFalso _inventario = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();
    private readonly BusquedaEnPedidosFalsa _pedidos = new();

    private ProveedorDeSugerenciasDeLaGestion Gestion(ActorDePrueba actor, IReembolsos? reembolsos = null) =>
        new(new AutorizadorDeLaGestion(actor, _denegaciones), _inventario, reembolsos!, _pedidos);

    [Fact]
    [Trait("Criterio", "AC-BUS-21")]
    public async Task LosNumerosDeTrasladoSalenDelInventario_ConSuAlcance_YSuLimiteSeInforma()
    {
        _inventario.Sugerencias = _ => ResultadoDelInventario<IReadOnlyList<string>>.ConValor(["TR-0042"]);
        var ayacucho = ActorDePrueba.DeEncargadoDe(IdentificadorDeSucursal.DesdeCodigo("ayacucho")!.Value);

        var propias = await Gestion(ayacucho).Sugerir(new PeticionDeSugerencias(ClavesDeListas.TrasladosDeSucursal, "tr-00", "ayacucho"));
        var otroTexto = await Gestion(ayacucho).Sugerir(new PeticionDeSugerencias(ClavesDeListas.TrasladosDeSucursal, "catedral", "ayacucho"));
        _inventario.Sugerencias = _ => ResultadoDelInventario<IReadOnlyList<string>>.Limitada("INV-LIMITE-EXCEDIDO") with { Limite = new RechazoPorLimiteDelInventario("sugerencias-por-usuario", 30, DateTimeOffset.UnixEpoch) };
        var limitada = await Gestion(ActorDePrueba.DePersonalDeLogistica()).Sugerir(new PeticionDeSugerencias(ClavesDeListas.TrasladosDeLaRed, "tr-00"));

        Assert.Equal([new Sugerencia(TipoDeSugerencia.NumeroDeTraslado, "TR-0042")], propias.Valor);
        Assert.Empty(otroTexto.Valor);
        Assert.Equal(["sugerencias tr-00", "sugerencias tr-00"], _inventario.Llamadas);
        Assert.Equal((CategoriaDeError.Limite, "30"), (limitada.Error!.Categoria, limitada.Error.Errores[0].Clave));
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-19")]
    [InlineData("cliente", "inventario-de-sucursal", "ayacucho")]
    [InlineData("encargado", "inventario-de-sucursal", "cusco")]
    [InlineData("administracion", "traslados-de-la-sucursal", "ayacucho")]
    [InlineData("encargado", "traslados-de-la-red", null)]
    [InlineData("logistica", "sucursales", null)]
    [InlineData("encargado", "reembolsos", null)]
    [InlineData("anonimo", "rutas", null)]
    public async Task QuienNoVeLaListaNoRecibeSugerencias_ConUnSoloEvento(string quien, string lista, string? sucursal)
    {
        var actor = quien switch
        {
            "cliente" => ActorDePrueba.DeCliente(),
            "encargado" => ActorDePrueba.DeEncargadoDe(IdentificadorDeSucursal.DesdeCodigo("ayacucho")!.Value),
            "administracion" => ActorDePrueba.DeAdministradorCentral(),
            "logistica" => ActorDePrueba.DePersonalDeLogistica(),
            _ => ActorDePrueba.Anonimo(),
        };

        var resultado = await Gestion(actor).Sugerir(new PeticionDeSugerencias(lista, "tr-00", sucursal));

        Assert.False(resultado.EsExito);
        Assert.Single(_denegaciones.Eventos);
        Assert.Empty(_inventario.Llamadas);
        Assert.Empty(_pedidos.Llamadas);
    }
}
