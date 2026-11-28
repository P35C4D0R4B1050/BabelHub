using BabelHub.Inventario.Application.Plataforma;
using BabelHub.Inventario.Application.Traslados;
using BabelHub.Inventario.Domain.Traslados;
using BabelHub.Inventario.UnitTests.Soporte;
using BabelHub.Shared.Contratos;

namespace BabelHub.Inventario.UnitTests.Traslados;

/// <summary><c>ecommerce-indicadores</c> T02: el resumen de traslados solicitados en un periodo, con su alcance comparado en la Aplicación (KPI-02, KPI-10).</summary>
public sealed class ConsultarResumenDeTrasladosTests
{
    private static readonly DateTimeOffset Hasta = new(2026, 11, 28, 5, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Desde = Hasta.AddDays(-30);

    private static (EntornoDeTraslados Entorno, Guid Edicion) Preparar()
    {
        var entorno = new EntornoDeTraslados(ActorDePrueba.DeAdministradorCentral());
        return (entorno, entorno.Impresa());
    }

    private static void Sembrar(EntornoDeTraslados entorno, Guid edicion, Guid origen, Guid destino, DateTimeOffset solicitadoEn) =>
        entorno.Traslados.Sembrar(Traslado.SolicitarReposicion(Guid.NewGuid(), edicion, origen, destino, 7, "reposición", Guid.NewGuid(), solicitadoEn));

    /// <summary>Dos de Cusco a Ayacucho y uno de Lima a Cusco dentro del periodo (uno justo en su inicio); uno anterior y uno justo en el final, fuera.</summary>
    private static (EntornoDeTraslados Entorno, Guid Edicion) ConTraslados()
    {
        var (entorno, edicion) = Preparar();
        Sembrar(entorno, edicion, entorno.Cusco, entorno.Ayacucho, Desde);
        Sembrar(entorno, edicion, entorno.Cusco, entorno.Ayacucho, Hasta.AddMinutes(-1));
        Sembrar(entorno, edicion, entorno.Lima, entorno.Cusco, Desde.AddDays(10));
        Sembrar(entorno, edicion, entorno.Cusco, entorno.Ayacucho, Desde.AddTicks(-10));
        Sembrar(entorno, edicion, entorno.Lima, entorno.Ayacucho, Hasta);
        return (entorno, edicion);
    }

    private static ConsultarResumenDeTrasladosEntrada Periodo(string? codigo = null) => new(Desde, Hasta, codigo);

    [Fact]
    [Trait("Criterio", "AC-KPI-10")]
    public async Task LaAdministracionVeLosSolicitadosEnElPeriodo_PorSucursalYEstado()
    {
        var (entorno, _) = ConTraslados();

        var resumen = await entorno.Resumen().Ejecutar(Periodo());

        Assert.Equal(
            [
                new FilaDelResumenPorSucursal("ayacucho", "solicitado", 0, 2),
                new FilaDelResumenPorSucursal("cusco", "solicitado", 2, 1),
                new FilaDelResumenPorSucursal("lima", "solicitado", 1, 0),
            ],
            resumen.Valor.Filas);
        Assert.Empty(entorno.Base.Denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-10")]
    public async Task ElPeriodoAdmiteInstantesConOtroDesfase()
    {
        var (entorno, _) = ConTraslados();
        var lima = TimeSpan.FromHours(-5);

        var resumen = await entorno.Resumen().Ejecutar(new ConsultarResumenDeTrasladosEntrada(Desde.ToOffset(lima), Hasta.ToOffset(lima), "lima"));

        Assert.Equal([new FilaDelResumenPorSucursal("lima", "solicitado", 1, 0)], resumen.Valor.Filas);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-10")]
    public async Task ElEncargadoSoloVeLasFilasDeSuSucursal()
    {
        var (entorno, _) = ConTraslados();
        entorno.ComoEncargadoDe(entorno.Ayacucho);

        var resumen = await entorno.Resumen().Ejecutar(Periodo("ayacucho"));

        Assert.Equal([new FilaDelResumenPorSucursal("ayacucho", "solicitado", 0, 2)], resumen.Valor.Filas);
        Assert.Empty(entorno.Base.Denegaciones.Eventos);
    }

    [Fact]
    public async Task UnCodigoQueNoExisteNoTieneFilas()
    {
        var (entorno, _) = ConTraslados();

        var resumen = await entorno.Resumen().Ejecutar(Periodo("puno"));

        Assert.Empty(resumen.Valor.Filas);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-02")]
    [InlineData(null)]
    [InlineData("cusco")]
    [InlineData("puno")]
    [InlineData("Ayacucho")]
    public async Task ElEncargadoSinNombrarSuSucursalEsUnAccesoDenegado_AntesDeValidarElPeriodo(string? codigo)
    {
        var (entorno, _) = ConTraslados();
        entorno.ComoEncargadoDe(entorno.Ayacucho);

        var resumen = await entorno.Resumen().Ejecutar(new ConsultarResumenDeTrasladosEntrada(null, null, codigo));

        Assert.Equal(CategoriaDeError.Prohibido, resumen.Error!.Categoria);
        Assert.Equal(["fuera-de-sucursal"], entorno.Base.MotivosDeDenegacion);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-02")]
    [InlineData(RolesDeUsuario.PersonalDeLogistica)]
    [InlineData(RolesDeUsuario.Cliente)]
    [InlineData(null)]
    public async Task NadieMasRecibeElResumen_ConUnSoloEvento(string? rol)
    {
        var (entorno, _) = ConTraslados();
        if (rol is null)
        {
            entorno.Actor.Establecer(ActorActual.Anonimo());
        }
        else
        {
            entorno.Como(rol);
        }

        var resumen = await entorno.Resumen().Ejecutar(Periodo("ayacucho"));

        Assert.Equal(rol is null ? CategoriaDeError.NoAutenticado : CategoriaDeError.Prohibido, resumen.Error!.Categoria);
        Assert.Single(entorno.Base.Denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-02")]
    public async Task UnEncargadoSinSucursalNoRecibeElResumen()
    {
        var (entorno, _) = ConTraslados();
        entorno.ComoEncargadoDe(Guid.Empty);

        var resumen = await entorno.Resumen().Ejecutar(Periodo("ayacucho"));

        Assert.Equal(CategoriaDeError.Prohibido, resumen.Error!.Categoria);
        Assert.Single(entorno.Base.Denegaciones.Eventos);
    }

    [Theory]
    [InlineData(null, 0, "desde")]
    [InlineData(0, null, "hasta")]
    [InlineData(30, 30, "hasta")]
    [InlineData(30, 31, "hasta")]
    [InlineData(92, 0, "hasta")]
    public async Task ElPeriodoEsObligatorio_EmpiezaAntesDeTerminarYNoPasaDe91Dias(int? diasDesde, int? diasHasta, string campo)
    {
        var (entorno, _) = ConTraslados();

        var resumen = await entorno.Resumen().Ejecutar(new ConsultarResumenDeTrasladosEntrada(
            diasDesde is { } d ? Hasta.AddDays(-d) : null, diasHasta is { } h ? Hasta.AddDays(-h) : null, null));

        Assert.Equal(CategoriaDeError.Validacion, resumen.Error!.Categoria);
        Assert.Contains(resumen.Error.Errores, e => e.Campo == campo);
    }

    [Fact]
    public async Task Un_periodoDe91DiasSeAdmite_YUnCodigoMalFormadoNo()
    {
        var (entorno, _) = ConTraslados();

        var largo = await entorno.Resumen().Ejecutar(new ConsultarResumenDeTrasladosEntrada(Hasta.AddDays(-91), Hasta, null));
        var mal = await entorno.Resumen().Ejecutar(Periodo("../x"));

        Assert.True(largo.EsExito);
        Assert.Equal("codigoDeFuente", Assert.Single(mal.Error!.Errores).Campo);
    }
}
