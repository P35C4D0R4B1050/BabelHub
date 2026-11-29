using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Auditoria.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Auditoria;
using BabelHub.Ecommerce.UnitTests.Plataforma;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Auditoria;

/// <summary>Los filtros de la lista de alertas de seguridad (<c>web-busqueda-en-listas</c> T14; BUS-01, BUS-02).</summary>
public sealed class FiltrosDeAlertasTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 14, 15, 0, 0, TimeSpan.Zero);
    private static readonly CatalogoDeMotivosDeAlerta Motivos = CatalogoDeAlertasDeAuditoria.Crear();

    private readonly AlmacenDeAlertasEnMemoria _almacen = new();
    private readonly ClienteDelInventarioFalso _inventario = new();

    private ConsultaDeAlertasUnificada Consulta()
    {
        var reloj = new RelojFijo(Ahora);
        return new ConsultaDeAlertasUnificada(ActorDePrueba.DeAdministradorCentral(), new FirmadorDeCursor(new ClavesDeCursorFalsas(), reloj), _almacen, _inventario, new AuditoriaEspia(), new UnidadDeTrabajoDeAuditoria(), reloj);
    }

    private string Propia(int minutos, bool revisada)
    {
        var alerta = VentanaDeAgrupacion.Registrar(null, Motivos, ServicioDeOrigen.Ecommerce, "ingresos-fallidos", Ahora.AddMinutes(-minutos), Guid.NewGuid()).Alerta;
        if (revisada)
        {
            alerta = alerta.MarcarRevisada(1, Guid.NewGuid(), Ahora);
        }

        _almacen.Alertas.Add(alerta);
        return alerta.Id;
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    public async Task ElEstadoYElServicio_SeAplicanSobreTodaLaLista_YElCursorValeSoloConSuFiltro()
    {
        // La única revisada queda detrás de más de 100 pendientes más recientes.
        for (var i = 1; i <= 125; i++)
        {
            Propia(i * 20, revisada: false);
        }

        var vieja = Propia(4000, revisada: true);

        var revisadas = (await Consulta().Listar(null, new FiltroDeAlertas(EstadoDeAlertaConsultada.Revisada))).Valor;
        var pendientes = (await Consulta().Listar(null, new FiltroDeAlertas(EstadoDeAlertaConsultada.Pendiente, ServicioAuditado.Ecommerce))).Valor;
        var delInventario = (await Consulta().Listar(null, new FiltroDeAlertas(Servicio: ServicioAuditado.Inventario))).Valor;

        Assert.Equal([vieja], revisadas.Alertas.Select(a => a.Id));
        Assert.Null(revisadas.SiguienteCursor);
        Assert.Equal(PaginaDeRegistros.TamanoDePagina, pendientes.Alertas.Count);
        Assert.NotNull(pendientes.SiguienteCursor);
        Assert.Empty(delInventario.Alertas);
        Assert.False((await Consulta().Listar(pendientes.SiguienteCursor, new FiltroDeAlertas(EstadoDeAlertaConsultada.Revisada))).EsExito);
        Assert.False((await Consulta().Listar(pendientes.SiguienteCursor)).EsExito);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-15")]
    public async Task UnFiltroInexistente_SeRechazaSinLeerNada()
    {
        var estado = await Consulta().Listar(null, new FiltroDeAlertas((EstadoDeAlertaConsultada)9));
        var servicio = await Consulta().Listar(null, new FiltroDeAlertas(Servicio: (ServicioAuditado)9));

        Assert.Equal(CategoriaDeError.Validacion, estado.Error!.Categoria);
        Assert.Equal(CategoriaDeError.Validacion, servicio.Error!.Categoria);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-17")]
    [InlineData(null, true)]
    [InlineData(ServicioAuditado.Inventario, true)]
    [InlineData(ServicioAuditado.Ecommerce, false)]
    public async Task SinElInventario_NadaEncontrado_EsUnaBusquedaIncompleta_SalvoQueSoloSePidanLasDelEcommerce(ServicioAuditado? servicio, bool incompleta)
    {
        _inventario.Estado = EstadoDeRespuestaDelInventario.NoDisponible;

        var pagina = (await Consulta().Listar(null, new FiltroDeAlertas(EstadoDeAlertaConsultada.Revisada, servicio))).Valor;

        Assert.Empty(pagina.Alertas);
        Assert.Equal(incompleta, pagina.BusquedaIncompleta);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-17")]
    public async Task SinElInventario_LaListaSinFiltrosOConResultados_NoEsUnaBusquedaIncompleta()
    {
        _inventario.Estado = EstadoDeRespuestaDelInventario.NoDisponible;

        Assert.False((await Consulta().Listar(null)).Valor.BusquedaIncompleta);
        Propia(1, revisada: true);
        Assert.False((await Consulta().Listar(null, new FiltroDeAlertas(EstadoDeAlertaConsultada.Revisada))).Valor.BusquedaIncompleta);
    }
}
