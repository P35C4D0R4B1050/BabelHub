using System.Net;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.IntegrationTests.Gestion;

/// <summary>Los traslados de la red para logística y la administración (web-paneles-de-gestion T23; AC-PNL-19, AC-PNL-23, AC-PNL-29).</summary>
public sealed class TrasladosDeLaRedPantallaTests
{
    private static readonly SucursalEnPantalla Cusco = new("cusco", "Cusco");

    private static readonly IReadOnlyList<OpcionDeSucursal> Red = [new("lima", "Lima"), new("cusco", "Cusco")];

    private static PantallasFalsas Pantallas(params FilaDeTraslado[] filas) => new()
    {
        DeLaRed = c => Resultado<TrasladosDeLaRedEnPantalla>.Exito(new TrasladosDeLaRedEnPantalla(
            Muestras.Con(Red), Muestras.Con(Muestras.Pagina<FilaDeTraslado>(filas, c.Pagina, 25)))),
    };

    [Theory]
    [Trait("Criterio", "AC-PNL-19")]
    [InlineData(RolWeb.Logistica, "/logistica/traslados", false)]
    [InlineData(RolWeb.AdministradorCentral, "/administracion/traslados", true)]
    public async Task LaRed_FiltraPorEstadoOrigenDestinoYDemorados_EnPaginas(RolWeb rol, string ruta, bool puedeSolicitar)
    {
        var fila = MuestrasDeTraslados.Fila(70, EstadoDeTrasladoDeGestion.Aprobado, Muestras.Lima, Cusco, acciones: [AccionDeTraslado.RegistrarGuia]);
        var pantallas = Pantallas(fila);
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, rol);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta + "?estado=solicitado&origen=lima&destino=cusco&demorados=si");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal(new ConsultaDeTrasladosDeLaRed(EstadoDeTrasladoDeGestion.Solicitado, "lima", "cusco", true, 1), pantallas.UltimaConsultaDeLaRed);
        Assert.Contains($"href=\"{ruta}?estado=solicitado&origen=lima&destino=cusco&demorados=si&pagina=2\"", principal, StringComparison.Ordinal);
        Assert.Contains("48 horas", principal, StringComparison.Ordinal);
        Assert.Contains("TR-0070", principal, StringComparison.Ordinal);
        Assert.Contains($"action=\"{ruta}/{fila.TrasladoId:D}/guia\"", principal, StringComparison.Ordinal);
        Assert.Equal(puedeSolicitar, principal.Contains($"href=\"{ruta}/nuevo\"", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-19")]
    public async Task LogisticaRegistraLaGuia_YVuelveALaListaQueLoDice()
    {
        var fila = MuestrasDeTraslados.Fila(70, EstadoDeTrasladoDeGestion.Aprobado, Muestras.Lima, Cusco, guia: "OL-55");
        var pantallas = Pantallas(fila);
        pantallas.Accion = _ => Resultado<ResultadoDeAccionDeTraslado>.Exito(new ResultadoDeAccionDeTraslado(EscrituraEnPantalla<FilaDeTraslado>.Aplicada(fila)));
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, RolWeb.Logistica);

        var (estado, _, respuesta) = await AnfitrionDeGestion.Enviar(anfitrion, $"/logistica/traslados/{fila.TrasladoId:D}/guia", ("recurso", fila.TrasladoId.ToString("D")), ("accion", "guia"), ("guia", "OL-55"));

        Assert.Equal(HttpStatusCode.SeeOther, estado);
        Assert.Equal("/logistica/traslados?hecho=guia&numero=70", respuesta.Headers.Location!.OriginalString);
        Assert.Equal(new AccionSobreTrasladoEntrada(null, fila.TrasladoId, AccionDeTraslado.RegistrarGuia, null, "OL-55"), pantallas.UltimaAccion);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-29")]
    public async Task UnaGuiaVacia_SeExplicaYNadaCambia()
    {
        var pantallas = new PantallasFalsas
        {
            Accion = _ => Resultado<ResultadoDeAccionDeTraslado>.Exito(new ResultadoDeAccionDeTraslado(
                EscrituraEnPantalla<FilaDeTraslado>.Rechazada(new RechazoEnPantalla(MotivoDeRechazoEnPantalla.DatoInvalido, [new ErrorDeCampo("guia", "requerido")])))),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, RolWeb.AdministradorCentral);
        var id = Guid.NewGuid();

        var (estado, html, _) = await AnfitrionDeGestion.Enviar(anfitrion, $"/administracion/traslados/{id:D}/guia", ("guia", "  "));

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Null(pantallas.UltimaAccion!.Guia);
        Assert.Contains("Revisa lo que escribiste", html, StringComparison.Ordinal);
        Assert.Contains($"action=\"/administracion/traslados/{id:D}/guia\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task ConLasSucursalesOLosTrasladosCaidos_SoloEsaParteDiceNoDisponible()
    {
        var pantallas = new PantallasFalsas
        {
            DeLaRed = _ => Resultado<TrasladosDeLaRedEnPantalla>.Exito(new TrasladosDeLaRedEnPantalla(
                BloqueDePantalla<IReadOnlyList<OpcionDeSucursal>>.NoDisponible(), BloqueDePantalla<PaginaEnPantalla<FilaDeTraslado>>.NoDisponible())),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, RolWeb.Logistica);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/logistica/traslados?origen=lima");

        Assert.Contains("Sucursales: no disponible", html, StringComparison.Ordinal);
        Assert.Contains("Traslados: no disponible", html, StringComparison.Ordinal);
        Assert.DoesNotContain("No hay traslados", html, StringComparison.Ordinal);
        // Lo elegido no se pierde: sigue marcado en el embudo, contado y quitable.
        Assert.Contains("<option value=\"lima\" selected>", html, StringComparison.Ordinal);
        Assert.Contains("1 aplicado", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-19")]
    public async Task SinResultados_LoDice_YUnaConsultaInvalidaNoLlamaANadie()
    {
        var pantallas = Pantallas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, RolWeb.Logistica);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/logistica/traslados?estado=&origen=&destino=");
        var (invalida, _, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/logistica/traslados?demorados=quizas");

        Assert.Contains("No hay traslados", html, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, invalida);
        Assert.Equal(["traslados-de-la-red"], pantallas.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-17")]
    public async Task LaAdministracion_EligeElDestinoDeLaSolicitud()
    {
        var libro = Muestras.Libro("Trilce");
        var pantallas = new PantallasFalsas
        {
            Preparacion = p => Resultado<SolicitudDeTrasladoEnPantalla>.Exito(new SolicitudDeTrasladoEnPantalla(
                null, Muestras.Con(Red), EstadoDeLaBusqueda.SinTexto, [], libro, p.Destino,
                p.Destino is null ? null : Muestras.Con<IReadOnlyList<OpcionDeSucursal>>([new("lima", "Lima")]))),
            Solicitud = _ => Resultado<EscrituraEnPantalla<TrasladoSolicitado>>.Exito(EscrituraEnPantalla<TrasladoSolicitado>.Aplicada(new TrasladoSolicitado(Guid.NewGuid(), 80))),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, RolWeb.AdministradorCentral);
        const string ruta = "/administracion/traslados/nuevo";

        var (_, sinDestino, _) = await AnfitrionDeGestion.Pedir(anfitrion, $"{ruta}?edicion={libro.EdicionId:D}");
        var (_, conDestino, _) = await AnfitrionDeGestion.Pedir(anfitrion, $"{ruta}?edicion={libro.EdicionId:D}&destino=cusco");
        var (estado, _, respuesta) = await AnfitrionDeGestion.Enviar(anfitrion, ruta, ("recurso", "cusco"), ("edicion", libro.EdicionId.ToString("D")), ("destino", "cusco"), ("origen", "lima"), ("cantidad", "1"), ("motivo", "Reposición"));

        Assert.Contains("Elige la sucursal de destino", sinDestino, StringComparison.Ordinal);
        Assert.Contains("type=\"hidden\" name=\"destino\" value=\"cusco\"", conDestino, StringComparison.Ordinal);
        Assert.Contains("Destino: <strong>Cusco</strong>", conDestino, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.SeeOther, estado);
        Assert.Equal("/administracion/traslados?hecho=solicitar&numero=80", respuesta.Headers.Location!.OriginalString);
        Assert.Equal("cusco", pantallas.UltimaSolicitud!.Destino);
        Assert.Null(pantallas.UltimaSolicitud.SucursalDeLaPantalla);
    }
}
