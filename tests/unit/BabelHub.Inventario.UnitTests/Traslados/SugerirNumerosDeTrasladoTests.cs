using BabelHub.Inventario.Application.Plataforma;
using BabelHub.Inventario.Application.Traslados;
using BabelHub.Inventario.Domain.Plataforma;
using BabelHub.Inventario.Domain.Traslados;
using BabelHub.Inventario.UnitTests.Soporte;
using BabelHub.Shared.Contratos;

namespace BabelHub.Inventario.UnitTests.Traslados;

/// <summary>
/// <c>web-busqueda-en-listas</c> T02: las sugerencias de número de traslado (BUS-21) con su cupo propio (BUS-22), su alcance comparado en la Aplicación y el mínimo y el máximo comprobados en el servidor.
/// </summary>
public sealed class SugerirNumerosDeTrasladoTests
{
    /// <summary>Doce traslados numerados del 1 al 12: los pares entre Cusco y Ayacucho y los impares entre Lima y Cusco.</summary>
    private static EntornoDeTraslados ConTraslados(ActorDePrueba? actor = null)
    {
        var entorno = new EntornoDeTraslados(actor ?? ActorDePrueba.DeAdministradorCentral());
        var edicion = entorno.Impresa();
        for (var i = 1; i <= 12; i++)
        {
            var (origen, destino) = i % 2 == 0 ? (entorno.Cusco, entorno.Ayacucho) : (entorno.Lima, entorno.Cusco);
            entorno.Traslados.Sembrar(Traslado.SolicitarReposicion(Guid.NewGuid(), edicion, origen, destino, 1, "reposición", Guid.NewGuid(), EntornoDeTraslados.Ahora));
        }

        return entorno;
    }

    private static Task<Resultado<NumerosDeTrasladoSugeridos>> Sugerir(EntornoDeTraslados entorno, string? numero) =>
        entorno.Sugerencias().Ejecutar(new SugerirNumerosDeTrasladoEntrada(numero));

    [Fact]
    [Trait("Criterio", "AC-BUS-21")]
    public async Task LaAdministracionYLogisticaVenHastaOchoDeLaRed_LosMasNuevosPrimero_SinDistinguirMayusculas()
    {
        var entorno = ConTraslados();

        var todos = await Sugerir(entorno, "  tr-0 ");
        entorno.Como(RolesDeUsuario.PersonalDeLogistica);
        var deLogistica = await Sugerir(entorno, "TR-001");

        Assert.Equal(["TR-0012", "TR-0011", "TR-0010", "TR-0009", "TR-0008", "TR-0007", "TR-0006", "TR-0005"], todos.Valor.Numeros);
        Assert.Equal(["TR-0012", "TR-0011", "TR-0010"], deLogistica.Valor.Numeros);
        Assert.Empty(entorno.Base.Denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-21")]
    public async Task ElEncargadoSoloRecibeLosDeSuSucursalComoOrigenODestino()
    {
        var entorno = ConTraslados();
        entorno.ComoEncargadoDe(entorno.Ayacucho);

        var propios = await Sugerir(entorno, "TR-00");
        var ajeno = await Sugerir(entorno, "TR-0011");

        Assert.Equal(["TR-0012", "TR-0010", "TR-0008", "TR-0006", "TR-0004", "TR-0002"], propios.Valor.Numeros);
        Assert.Empty(ajeno.Valor.Numeros);
        Assert.Empty(entorno.Base.Denegaciones.Eventos);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-21")]
    [InlineData("0012")]
    [InlineData("R-00")]
    [InlineData("TR-%")]
    [InlineData("TR_0")]
    public async Task SoloValeElComienzoLiteralDelNumeroVisible(string escrito)
    {
        Assert.Empty((await Sugerir(ConTraslados(), escrito)).Valor.Numeros);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-19")]
    [InlineData("cliente")]
    [InlineData("encargado-sin-sucursal")]
    public async Task QuienNoVeLaListaRecibeSuRechazoConUnSoloEvento_SinLeerNada(string quien)
    {
        var entorno = ConTraslados(quien == "cliente" ? ActorDePrueba.DeCliente() : null);
        if (quien != "cliente")
        {
            entorno.Como(RolesDeUsuario.EncargadoDeSucursal);
        }

        var lecturas = entorno.Traslados.Lecturas;

        var resultado = await Sugerir(entorno, "TR-00");

        Assert.Equal(CategoriaDeError.Prohibido, resultado.Error!.Categoria);
        Assert.Single(entorno.Base.Denegaciones.Eventos);
        Assert.Equal(lecturas, entorno.Traslados.Lecturas);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData(null, ConstructorDeValidacion.Obligatorio)]
    [InlineData("TR", ConstructorDeValidacion.DemasiadoCorto)]
    [InlineData("  TR  ", ConstructorDeValidacion.DemasiadoCorto)]
    [InlineData("TR\u0000-1", ConstructorDeValidacion.FormatoInvalido)]
    public async Task ElMinimoYLaFormaSeCompruebanEnElServidor(string? numero, string codigo)
    {
        var entorno = ConTraslados();

        var corto = await Sugerir(entorno, numero);
        var largo = await Sugerir(entorno, new string('T', 101));
        var justo = await Sugerir(entorno, new string('T', 100));

        Assert.Equal((CategoriaDeError.Validacion, "numero", codigo), (corto.Error!.Categoria, corto.Error.Errores[0].Campo, corto.Error.Errores[0].Clave));
        Assert.Equal(ConstructorDeValidacion.DemasiadoLargo, largo.Error!.Errores[0].Clave);
        Assert.Empty(justo.Valor.Numeros);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-22")]
    public async Task CadaPeticionCuentaSoloParaElLimiteDeSugerencias_PorUsuario()
    {
        var entorno = ConTraslados();

        await Sugerir(entorno, "TR-00");
        await Sugerir(entorno, "TR");

        var usuario = entorno.Actor.Actual!.UsuarioId!.Value.ToString("D");
        Assert.Equal([("sugerencias-por-usuario", usuario), ("sugerencias-por-usuario", usuario)], entorno.Limites.Reservas);
        var politica = PoliticasDeSeguridad.SugerenciasPorUsuario;
        Assert.Equal(("sugerencias-por-usuario", 20, TimeSpan.FromMinutes(1), true), (politica.Nombre, politica.Maximo, politica.Ventana, politica.RespaldoLocal));
        Assert.Contains(politica, PoliticasDeSeguridad.Generales);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-22")]
    public async Task SobreElLimiteSeRechazaConSuEspera_AntesDeComprobarElAcceso()
    {
        var entorno = ConTraslados(ActorDePrueba.DeCliente());
        entorno.Limites.Forzado = ResultadoDeLimite.Excedido("sugerencias-por-usuario", 35, EntornoDeTraslados.Ahora.AddSeconds(35));

        var resultado = await Sugerir(entorno, "TR-00");

        Assert.Equal((CategoriaDeError.Limite, DetalleDeLimiteDeTraslados.ClaveDeLimiteExcedido), (resultado.Error!.Categoria, resultado.Error.Clave));
        Assert.Contains(resultado.Error.Errores, e => e.Clave == "35");
        Assert.Empty(entorno.Base.Denegaciones.Eventos);
    }
}
