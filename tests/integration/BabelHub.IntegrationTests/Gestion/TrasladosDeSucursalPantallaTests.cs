using System.Net;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.IntegrationTests.Gestion;

/// <summary>Los traslados de la sucursal en pantalla (web-paneles-de-gestion T22; AC-PNL-14 a AC-PNL-17, AC-PNL-23, AC-PNL-24, PNL-29).</summary>
public sealed class TrasladosDeSucursalPantallaTests
{
    private const string Lista = "/sucursal/ayacucho/traslados";
    private const string Nuevo = Lista + "/nuevo";

    private static readonly SucursalEnPantalla Cusco = new("cusco", "Cusco");

    private static PantallasFalsas ConListas(BloqueDePantalla<PaginaEnPantalla<FilaDeTraslado>> entrantes, BloqueDePantalla<PaginaEnPantalla<FilaDeTraslado>> salientes) => new()
    {
        DeSucursal = _ => Resultado<TrasladosDeSucursalEnPantalla>.Exito(new TrasladosDeSucursalEnPantalla(Muestras.Ayacucho, entrantes, salientes)),
    };

    private static BloqueDePantalla<PaginaEnPantalla<FilaDeTraslado>> Pagina(params FilaDeTraslado[] filas) => Muestras.Con(Muestras.Pagina<FilaDeTraslado>(filas));

    [Fact]
    [Trait("Criterio", "AC-PNL-14")]
    public async Task LaLista_SeparaEntrantesYSalientes_ConLosDatosDeCadaTraslado()
    {
        var vinculado = MuestrasDeTraslados.Fila(42, EstadoDeTrasladoDeGestion.Solicitado, Cusco, Muestras.Ayacucho, vinculado: true);
        var enviado = MuestrasDeTraslados.Fila(43, EstadoDeTrasladoDeGestion.EnTransito, Muestras.Ayacucho, Muestras.Lima, guia: "GUIA-7");
        var pantallas = ConListas(Pagina(vinculado), Pagina(enviado));
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, Lista + "?estado=solicitado&salientes=2");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal(new ConsultaDeTrasladosDeSucursal("ayacucho", EstadoDeTrasladoDeGestion.Solicitado, 1, 2), pantallas.UltimaConsultaDeSucursal);
        Assert.True(principal.IndexOf("Entrantes", StringComparison.Ordinal) < principal.IndexOf("TR-0042", StringComparison.Ordinal));
        Assert.True(principal.IndexOf("Salientes", StringComparison.Ordinal) < principal.IndexOf("TR-0043", StringComparison.Ordinal));
        foreach (var dato in new[] { "Trilce", "Cusco", "Lima", "Solicitado", "En tránsito", "26/11/2026", "Se agotó en la sala", "GUIA-7", "De un pedido", "por confirmar" })
        {
            Assert.Contains(dato, principal, StringComparison.Ordinal);
        }

        Assert.Contains($"href=\"{Nuevo}\"", principal, StringComparison.Ordinal);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(principal, "Llegada estimada"));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-15")]
    public async Task CadaTraslado_OfreceSoloSusAcciones_YRechazarPideMotivo()
    {
        var fila = MuestrasDeTraslados.Fila(50, EstadoDeTrasladoDeGestion.Solicitado, Muestras.Ayacucho, Cusco, acciones: [AccionDeTraslado.Aprobar, AccionDeTraslado.Rechazar]);
        var pantallas = ConListas(Pagina(), Pagina(fila));
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, Lista);
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Contains($"action=\"{Lista}/{fila.TrasladoId:D}/aprobar\"", principal, StringComparison.Ordinal);
        Assert.Contains($"action=\"{Lista}/{fila.TrasladoId:D}/rechazar\"", principal, StringComparison.Ordinal);
        Assert.DoesNotContain("/cancelar\"", principal, StringComparison.Ordinal);
        Assert.DoesNotContain("/despachar\"", principal, StringComparison.Ordinal);
        Assert.Matches("name=\"motivo\"[^>]*required", principal);
        Assert.Contains("No escribas datos de clientes", principal, StringComparison.Ordinal);
        Assert.Contains("__RequestVerificationToken", principal, StringComparison.Ordinal);
        Assert.Contains("No hay traslados entrantes", principal, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task UnaListaCaida_NoOcultaLaOtraNiDiceQueNoHay()
    {
        var pantallas = ConListas(BloqueDePantalla<PaginaEnPantalla<FilaDeTraslado>>.NoDisponible(), Pagina(MuestrasDeTraslados.Fila(44, EstadoDeTrasladoDeGestion.Aprobado, Muestras.Ayacucho, Cusco)));
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, Lista);

        Assert.Contains("Traslados entrantes: no disponible", html, StringComparison.Ordinal);
        Assert.Contains("TR-0044", html, StringComparison.Ordinal);
        Assert.DoesNotContain("No hay traslados entrantes", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-16")]
    public async Task UnaAccionAplicada_Redirige_YLaListaLoDice()
    {
        var fila = MuestrasDeTraslados.Fila(50, EstadoDeTrasladoDeGestion.Aprobado, Muestras.Ayacucho, Cusco);
        var pantallas = ConListas(Pagina(), Pagina(fila));
        pantallas.Accion = _ => Resultado<ResultadoDeAccionDeTraslado>.Exito(new ResultadoDeAccionDeTraslado(EscrituraEnPantalla<FilaDeTraslado>.Aplicada(fila)));
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, _, respuesta) = await AnfitrionDeGestion.Enviar(anfitrion, $"{Lista}/{fila.TrasladoId:D}/aprobar", ("recurso", fila.TrasladoId.ToString("D")), ("accion", "aprobar"));
        var (_, aviso, _) = await AnfitrionDeGestion.Pedir(anfitrion, respuesta.Headers.Location!.OriginalString);

        Assert.Equal(HttpStatusCode.SeeOther, estado);
        Assert.Equal($"{Lista}?hecho=aprobar&numero=50", respuesta.Headers.Location!.OriginalString);
        Assert.Equal(new AccionSobreTrasladoEntrada("ayacucho", fila.TrasladoId, AccionDeTraslado.Aprobar), pantallas.UltimaAccion);
        Assert.Contains("Traslado aprobado: TR-0050", aviso, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-16")]
    [InlineData(MotivoDeRechazoEnPantalla.EstadoDeTrasladoCambiado, "ya no está en el mismo estado")]
    [InlineData(MotivoDeRechazoEnPantalla.StockInsuficiente, "no tiene stock suficiente")]
    [InlineData(MotivoDeRechazoEnPantalla.TrasladoDePedidoNoSeDetiene, "se detiene anulando el pedido")]
    public async Task UnaAccionQueYaNoEsPosible_SeExplicaConElEstadoActual(MotivoDeRechazoEnPantalla causa, string texto)
    {
        var actual = MuestrasDeTraslados.Fila(50, EstadoDeTrasladoDeGestion.Cancelado, Muestras.Ayacucho, Cusco);
        var pantallas = new PantallasFalsas
        {
            Accion = _ => Resultado<ResultadoDeAccionDeTraslado>.Exito(new ResultadoDeAccionDeTraslado(
                EscrituraEnPantalla<FilaDeTraslado>.Rechazada(new RechazoEnPantalla(causa, [])), Muestras.Con(actual))),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Enviar(anfitrion, $"{Lista}/{actual.TrasladoId:D}/despachar");

        Assert.Equal(HttpStatusCode.Conflict, estado);
        Assert.Contains(texto, html, StringComparison.Ordinal);
        Assert.Contains("Cancelado", html, StringComparison.Ordinal);
        Assert.Contains("TR-0050", html, StringComparison.Ordinal);
        Assert.Contains($"href=\"{Lista}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-24")]
    public async Task ConLaRespuestaPerdida_NoSeDaPorHechaNiFallida_YSeIndicaDondeComprobar()
    {
        var pantallas = new PantallasFalsas
        {
            Accion = _ => Resultado<ResultadoDeAccionDeTraslado>.Exito(new ResultadoDeAccionDeTraslado(EscrituraEnPantalla<FilaDeTraslado>.SinConfirmar(), BloqueDePantalla<FilaDeTraslado>.NoDisponible())),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Enviar(anfitrion, $"{Lista}/{Guid.NewGuid():D}/despachar");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("No pudimos confirmar", html, StringComparison.Ordinal);
        Assert.Contains($"href=\"{Lista}\"", html, StringComparison.Ordinal);
        Assert.Contains("Estado actual: no disponible", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-15")]
    public async Task UnMotivoRechazado_SeConservaParaReenviarlo()
    {
        var pantallas = new PantallasFalsas
        {
            Accion = _ => Resultado<ResultadoDeAccionDeTraslado>.Exito(new ResultadoDeAccionDeTraslado(
                EscrituraEnPantalla<FilaDeTraslado>.Rechazada(new RechazoEnPantalla(MotivoDeRechazoEnPantalla.LimiteExcedido, [], 30)))),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);
        var id = Guid.NewGuid();

        var (estado, html, _) = await AnfitrionDeGestion.Enviar(anfitrion, $"{Lista}/{id:D}/rechazar", ("motivo", "Sin cajas para enviar"));

        Assert.Equal(HttpStatusCode.TooManyRequests, estado);
        Assert.Equal("Sin cajas para enviar", pantallas.UltimaAccion!.Motivo);
        Assert.Contains("value=\"Sin cajas para enviar\"", html, StringComparison.Ordinal);
        Assert.Contains($"action=\"{Lista}/{id:D}/rechazar\"", html, StringComparison.Ordinal);
        Assert.Contains("30 segundos", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("no-es-un-id/aprobar")]
    [InlineData("0a1b2c3d-0000-0000-0000-000000000001/borrar")]
    public async Task UnaAccionOUnTrasladoQueNoExisten_NoLlamanANadie(string resto)
    {
        var pantallas = new PantallasFalsas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, _, _) = await AnfitrionDeGestion.Enviar(anfitrion, $"{Lista}/{resto}");

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Empty(pantallas.Llamadas);
    }

    private static SolicitudDeTrasladoEnPantalla Solicitud(LibroEnPantalla? libro, params OpcionDeSucursal[] origenes) => new(
        Muestras.Ayacucho,
        null,
        libro is null ? EstadoDeLaBusqueda.Completa : EstadoDeLaBusqueda.SinTexto,
        libro is null ? [Muestras.Libro("Trilce")] : [],
        libro,
        "ayacucho",
        libro is null ? null : Muestras.Con<IReadOnlyList<OpcionDeSucursal>>(origenes));

    [Fact]
    [Trait("Criterio", "AC-PNL-17")]
    public async Task LaSolicitud_PrimeroEligeElLibroYLuegoOrigenSinCantidades()
    {
        var libro = Muestras.Libro("Trilce");
        var pantallas = new PantallasFalsas
        {
            Preparacion = p => Resultado<SolicitudDeTrasladoEnPantalla>.Exito(Solicitud(p.EdicionId is null ? null : libro, new OpcionDeSucursal("lima", "Lima"), new OpcionDeSucursal("cusco", "Cusco"))),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, busqueda, _) = await AnfitrionDeGestion.Pedir(anfitrion, Nuevo + "?q=trilce");
        var (_, formulario, _) = await AnfitrionDeGestion.Pedir(anfitrion, $"{Nuevo}?edicion={libro.EdicionId:D}");

        Assert.Contains($"href=\"{Nuevo}?q=trilce&edicion=", busqueda, StringComparison.Ordinal);
        Assert.Contains("action=\"" + Nuevo + "\"", formulario, StringComparison.Ordinal);
        Assert.Contains("<option value=\"lima\">Lima</option>", formulario, StringComparison.Ordinal);
        Assert.Contains("<option value=\"cusco\">Cusco</option>", formulario, StringComparison.Ordinal);
        Assert.Contains("Destino: <strong>Ayacucho</strong>", formulario, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"destino\"", formulario, StringComparison.Ordinal);
        Assert.Contains("No escribas datos de clientes", formulario, StringComparison.Ordinal);
        Assert.Equal(new PreparacionDeSolicitud("ayacucho", null, libro.EdicionId, null), pantallas.UltimaPreparacion);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-17")]
    public async Task SinOrigenPosible_LoDice()
    {
        var libro = Muestras.Libro("Trilce");
        var pantallas = new PantallasFalsas { Preparacion = _ => Resultado<SolicitudDeTrasladoEnPantalla>.Exito(Solicitud(libro)) };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, $"{Nuevo}?edicion={libro.EdicionId:D}");

        Assert.Contains("Ninguna otra sucursal puede enviarlo", html, StringComparison.Ordinal);
        Assert.DoesNotContain("method=\"post\" action=\"" + Nuevo, html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-17")]
    public async Task LaSolicitudEnviada_LlevaALosTrasladosConSuNumero()
    {
        var libro = Muestras.Libro("Trilce");
        var pantallas = new PantallasFalsas { Solicitud = _ => Resultado<EscrituraEnPantalla<TrasladoSolicitado>>.Exito(EscrituraEnPantalla<TrasladoSolicitado>.Aplicada(new TrasladoSolicitado(Guid.NewGuid(), 61))) };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, _, respuesta) = await AnfitrionDeGestion.Enviar(anfitrion, Nuevo, ("recurso", "ayacucho"), ("edicion", libro.EdicionId.ToString("D")), ("origen", "lima"), ("cantidad", "2"), ("motivo", "Campaña escolar"));

        Assert.Equal(HttpStatusCode.SeeOther, estado);
        Assert.Equal($"{Lista}?hecho=solicitar&numero=61", respuesta.Headers.Location!.OriginalString);
        Assert.Equal(new SolicitarTrasladoEnPantallaEntrada("ayacucho", libro.EdicionId, "lima", null, 2, "Campaña escolar"), pantallas.UltimaSolicitud);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-29")]
    [InlineData(MotivoDeRechazoEnPantalla.StockInsuficiente, HttpStatusCode.Conflict, "no puede enviar esa cantidad")]
    [InlineData(MotivoDeRechazoEnPantalla.DatoInvalido, HttpStatusCode.BadRequest, "Revisa los datos")]
    [InlineData(MotivoDeRechazoEnPantalla.LimiteExcedido, HttpStatusCode.TooManyRequests, "límite de solicitudes")]
    public async Task UnaSolicitudRechazada_SeExplicaConservandoLoEscritoYSinCifrasAjenas(MotivoDeRechazoEnPantalla causa, HttpStatusCode esperado, string texto)
    {
        var libro = Muestras.Libro("Trilce");
        var pantallas = new PantallasFalsas
        {
            Preparacion = _ => Resultado<SolicitudDeTrasladoEnPantalla>.Exito(Solicitud(libro, new OpcionDeSucursal("lima", "Lima"))),
            Solicitud = _ => Resultado<EscrituraEnPantalla<TrasladoSolicitado>>.Exito(EscrituraEnPantalla<TrasladoSolicitado>.Rechazada(new RechazoEnPantalla(causa, []))),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Enviar(anfitrion, Nuevo, ("edicion", libro.EdicionId.ToString("D")), ("origen", "lima"), ("cantidad", "999"), ("motivo", "Campaña escolar"));

        Assert.Equal(esperado, estado);
        Assert.Contains(texto, html, StringComparison.Ordinal);
        Assert.Contains("value=\"999\"", html, StringComparison.Ordinal);
        Assert.Contains("value=\"Campaña escolar\"", html, StringComparison.Ordinal);
        Assert.Matches("<option value=\"lima\"[^>]*selected", html);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-29")]
    public async Task SiTrasElRechazoYaNoHayOrigenes_LoEscritoSigueEnElFormulario()
    {
        var libro = Muestras.Libro("Trilce");
        var pantallas = new PantallasFalsas
        {
            Preparacion = _ => Resultado<SolicitudDeTrasladoEnPantalla>.Exito(Solicitud(libro)),
            Solicitud = _ => Resultado<EscrituraEnPantalla<TrasladoSolicitado>>.Exito(
                EscrituraEnPantalla<TrasladoSolicitado>.Rechazada(new RechazoEnPantalla(MotivoDeRechazoEnPantalla.StockInsuficiente, []))),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Enviar(anfitrion, Nuevo, ("edicion", libro.EdicionId.ToString("D")), ("origen", "lima"), ("cantidad", "7"), ("motivo", "Campaña escolar"));

        Assert.Contains("Ninguna otra sucursal puede enviarlo", html, StringComparison.Ordinal);
        Assert.Contains("value=\"7\"", html, StringComparison.Ordinal);
        Assert.Contains("value=\"Campaña escolar\"", html, StringComparison.Ordinal);
        Assert.Matches("<option value=\"lima\" selected", html);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-24")]
    public async Task UnaSolicitudSinRespuesta_RemiteALaListaAntesDeRepetir()
    {
        var libro = Muestras.Libro("Trilce");
        var pantallas = new PantallasFalsas
        {
            Preparacion = _ => Resultado<SolicitudDeTrasladoEnPantalla>.Exito(Solicitud(libro, new OpcionDeSucursal("lima", "Lima"))),
            Solicitud = _ => Resultado<EscrituraEnPantalla<TrasladoSolicitado>>.Exito(EscrituraEnPantalla<TrasladoSolicitado>.SinConfirmar()),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, _) = await AnfitrionDeGestion.Enviar(anfitrion, Nuevo, ("edicion", libro.EdicionId.ToString("D")), ("origen", "lima"), ("cantidad", "2"), ("motivo", "x"));

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("No pudimos confirmar", html, StringComparison.Ordinal);
        Assert.Contains($"href=\"{Lista}\"", html, StringComparison.Ordinal);
    }
}
