using System.Net;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.IntegrationTests.Web;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Gestion;

/// <summary>
/// Permisos, menú y funcionamiento sin guiones de todas las pantallas de gestión (web-paneles-de-gestion T25; AC-PNL-02, AC-PNL-03, AC-PNL-25). Lo que decide cada caso de uso (la sucursal ajena, el destino forjado) se prueba con la Aplicación; aquí, que
/// el área no deje pasar a quien no es, que haya <b>un solo</b> acceso denegado y que la Presentación no anote otro cuando quien rechaza está detrás.
/// </summary>
public sealed class PermisosDeLasPantallasTests
{
    private static readonly string Traslado = Guid.Parse("0a1b2c3d-0000-0000-0000-000000000001").ToString("D");

    private static readonly string Edicion = Guid.Parse("0a1b2c3d-0000-0000-0000-000000000002").ToString("D");

    private static readonly string[] LecturasDeSucursal =
    [
        "/sucursal/ayacucho", "/sucursal/ayacucho/inventario", "/sucursal/ayacucho/ajustes", $"/sucursal/ayacucho/ajustes/nuevo?edicion={Edicion}",
        "/sucursal/ayacucho/traslados", "/sucursal/ayacucho/traslados/nuevo", "/logistica/traslados",
    ];

    private static readonly string[] LecturasDeAdministracion =
    [
        "/administracion/traslados", "/administracion/traslados/nuevo", "/administracion/sucursales", "/administracion/sucursales/nueva", "/administracion/sucursales/editar?sucursal=lima",
        "/administracion/sucursales/recepcion", "/administracion/sucursales/lima/inventario", "/administracion/sucursales/lima/ajustes", $"/administracion/sucursales/lima/ajustes/nuevo?edicion={Edicion}", "/administracion/rutas",
    ];

    private static readonly (string Ruta, (string, string)[] Campos)[] EnviosDeSucursal =
    [
        ("/sucursal/ayacucho/ajustes/nuevo", [("edicion", Edicion), ("motivo", "merma"), ("cantidad", "1"), ("envio", "x")]),
        ("/sucursal/ayacucho/traslados/nuevo", [("edicion", Edicion), ("origen", "lima"), ("cantidad", "1"), ("motivo", "x")]),
        ($"/sucursal/ayacucho/traslados/{Traslado}/aprobar", []),
        ($"/logistica/traslados/{Traslado}/guia", [("guia", "G-1")]),
    ];

    private static readonly (string Ruta, (string, string)[] Campos)[] EnviosDeAdministracion =
    [
        ("/administracion/sucursales/lima/ajustes/nuevo", [("edicion", Edicion), ("motivo", "merma"), ("cantidad", "1"), ("envio", "x")]),
        ("/administracion/traslados/nuevo", [("edicion", Edicion), ("origen", "lima"), ("destino", "cusco"), ("cantidad", "1"), ("motivo", "x")]),
        ($"/administracion/traslados/{Traslado}/recibir", []),
        ("/administracion/sucursales/nueva", [("identificador", "piura"), ("nombre", "Piura"), ("region", "Piura")]),
        ("/administracion/sucursales/editar", [("recurso", "lima"), ("nombre", "Lima"), ("region", "Lima")]),
        ("/administracion/sucursales/recepcion", [("recurso", "lima")]),
        ("/administracion/rutas", [("origen", "lima"), ("destino", "cusco"), ("dias", "2")]),
    ];

    // Ni 401 ni 403 (el registro HTTP los anotaría) ni redirección (el destino respondería 403 en otra solicitud): la pantalla se pinta aquí y sin datos.
    private static void SinPermisoAquiMismo(string ruta, HttpStatusCode estado, string html, HttpResponseMessage respuesta)
    {
        Assert.True(estado == HttpStatusCode.NotFound && respuesta.Headers.Location is null, $"{ruta}: {estado}");
        Assert.Contains("No tienes acceso", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Stock físico", html, StringComparison.Ordinal);
    }

    private static Task<AnfitrionWeb> Con(PantallasFalsas pantallas, DenegacionesDePrueba denegaciones, RolWeb rol) =>
        AnfitrionDeGestion.Iniciar(pantallas, rol, s => s.AddSingleton<IDenegacionDeAcceso>(denegaciones));

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData(RolWeb.Encargado, false)]
    [InlineData(RolWeb.Logistica, false)]
    [InlineData(RolWeb.Cliente, true)]
    public async Task QuienNoVeElArea_NoLlegaANadie_YQuedaUnSoloAccesoDenegadoPorIntento(RolWeb rol, bool tampocoLaSucursal)
    {
        var pantallas = new PantallasFalsas();
        var denegaciones = new DenegacionesDePrueba();
        await using var anfitrion = await Con(pantallas, denegaciones, rol);
        var intentos = 0;

        foreach (var ruta in LecturasDeAdministracion.Concat(tampocoLaSucursal ? LecturasDeSucursal : []))
        {
            var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);
            // En la misma respuesta: seguir una redirección a «sin permiso» abriría otra solicitud que anotaría un segundo evento.
            Assert.True(estado == HttpStatusCode.Forbidden && respuesta.Headers.Location is null, $"{ruta}: {estado}");
            Assert.Contains("No tienes acceso", html, StringComparison.Ordinal);
            Assert.Equal(++intentos, denegaciones.Registradas.Count);
        }

        foreach (var (ruta, campos) in EnviosDeAdministracion.Concat(tampocoLaSucursal ? EnviosDeSucursal : []))
        {
            var (estado, _, _) = await AnfitrionDeGestion.Enviar(anfitrion, ruta, campos);
            Assert.True(estado == HttpStatusCode.Forbidden, $"{ruta}: {estado}");
            Assert.Equal(++intentos, denegaciones.Registradas.Count);
        }

        Assert.Empty(pantallas.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-03")]
    public async Task UnVisitante_VaAlIngresoEnCadaPantallaYEnvio()
    {
        var pantallas = new PantallasFalsas();
        var denegaciones = new DenegacionesDePrueba();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, servicios: s => s.AddSingleton<IDenegacionDeAcceso>(denegaciones), sesiones: new SesionesWebDePrueba());

        foreach (var ruta in LecturasDeSucursal.Concat(LecturasDeAdministracion))
        {
            var (_, _, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);
            Assert.Equal("/ingreso", respuesta.Headers.Location?.OriginalString);
        }

        foreach (var (ruta, campos) in EnviosDeSucursal.Concat(EnviosDeAdministracion))
        {
            var (estado, _, _) = await AnfitrionDeGestion.Enviar(anfitrion, ruta, campos);
            Assert.NotEqual(HttpStatusCode.OK, estado);
        }

        // Un acceso denegado por intento (AUD-05), lectura o envío.
        Assert.Equal(LecturasDeSucursal.Length + LecturasDeAdministracion.Length + EnviosDeSucursal.Length + EnviosDeAdministracion.Length, denegaciones.Registradas.Count);

        Assert.Empty(pantallas.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-03")]
    public async Task SinElTokenAntifalsificacion_NingunEnvioLlegaANadie()
    {
        var pantallas = new PantallasFalsas();
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, RolWeb.AdministradorCentral);

        foreach (var (ruta, campos) in EnviosDeAdministracion)
        {
            using var solicitud = await AnfitrionConSesion.Post(anfitrion, ruta, AnfitrionConSesion.Cookie(HostWeb.Gestion), conToken: false);
            solicitud.Content = new FormUrlEncodedContent(campos.Select(c => new KeyValuePair<string, string>(c.Item1, c.Item2)));
            using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);
            Assert.True(!respuesta.IsSuccessStatusCode, ruta);
        }

        Assert.Empty(pantallas.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData(RolWeb.Encargado)]
    [InlineData(RolWeb.AdministradorCentral)]
    public async Task CuandoRechazaElCasoDeUsoOElInventario_NoSeMuestraNadaYLaPresentacionNoAnotaOtro(RolWeb rol)
    {
        var pantallas = PantallasFalsas.QueTodoLoRechazan();
        var denegaciones = new DenegacionesDePrueba();
        await using var anfitrion = await Con(pantallas, denegaciones, rol);
        var propias = rol == RolWeb.Encargado ? LecturasDeSucursal : LecturasDeAdministracion;
        var envios = rol == RolWeb.Encargado ? EnviosDeSucursal : EnviosDeAdministracion;

        foreach (var ruta in propias)
        {
            var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);
            SinPermisoAquiMismo(ruta, estado, html, respuesta);
        }

        foreach (var (ruta, campos) in envios)
        {
            var (estado, html, respuesta) = await AnfitrionDeGestion.Enviar(anfitrion, ruta, campos);
            SinPermisoAquiMismo(ruta, estado, html, respuesta);
        }

        Assert.Empty(denegaciones.Registradas);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-03")]
    [InlineData("/sucursal/cusco?x=1", PantallaDeGestion.Resumen)]
    [InlineData("/sucursal/cusco/inventario?x=1", PantallaDeGestion.InventarioYAjustes)]
    [InlineData("/sucursal/cusco/ajustes?motivo=regalo", PantallaDeGestion.InventarioYAjustes)]
    [InlineData("/sucursal/cusco/ajustes/nuevo?edicion=x", PantallaDeGestion.InventarioYAjustes)]
    [InlineData("/sucursal/cusco/traslados?estado=x", PantallaDeGestion.TrasladosDeSucursal)]
    [InlineData("/sucursal/cusco/traslados/nuevo?x=1", PantallaDeGestion.TrasladosDeSucursal)]
    [InlineData("/logistica/traslados?x=1", PantallaDeGestion.TrasladosDeLaRed)]
    public async Task UnaConsultaMalEscritaDeAlgoAjeno_EsSinPermisoYNoDatoInvalido(string ruta, PantallaDeGestion pantalla)
    {
        var pantallas = new PantallasFalsas { Negado = new ErrorDeAplicacion(CategoriaDeError.Prohibido, "fuera-de-sucursal") };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);

        SinPermisoAquiMismo(ruta, estado, html, respuesta);
        Assert.Equal(pantalla, Assert.Single(pantallas.Alcances).Pantalla);
        Assert.Empty(pantallas.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-03")]
    public async Task UnEnvioMalEscritoOConDestinoForjado_ComprobaElAlcanceAntesDeContestar()
    {
        var pantallas = new PantallasFalsas { Negado = new ErrorDeAplicacion(CategoriaDeError.Prohibido, "fuera-de-sucursal") };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (accion, html, respuesta) = await AnfitrionDeGestion.Enviar(anfitrion, "/sucursal/cusco/traslados/no-es-un-id/aprobar");
        var (solicitud, _, _) = await AnfitrionDeGestion.Enviar(anfitrion, "/sucursal/ayacucho/traslados/nuevo", ("edicion", "x"), ("destino", "cusco"));

        SinPermisoAquiMismo("acción", accion, html, respuesta);
        Assert.Equal(HttpStatusCode.NotFound, solicitud);
        Assert.Equal((PantallaDeGestion.TrasladosDeSucursal, "ayacucho", "cusco"), pantallas.Alcances[^1]);
        Assert.Empty(pantallas.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-25")]
    [InlineData(RolWeb.Encargado)]
    [InlineData(RolWeb.AdministradorCentral)]
    public async Task CadaPantalla_FuncionaSinGuiones_SinEstilosEnLineaYConUnSoloEncabezado(RolWeb rol)
    {
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(PantallasFalsas.ConDatos(), rol);

        foreach (var ruta in rol == RolWeb.Encargado ? LecturasDeSucursal : LecturasDeAdministracion)
        {
            var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);
            var principal = AnfitrionDeGestion.Principal(html);

            Assert.True(estado is HttpStatusCode.OK, $"{ruta}: {estado}");
            Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
            Assert.False(Regex.IsMatch(html, @"<script(?![^>]*\bsrc=)[^>]*>|\sstyle=|\son[a-z]+="), $"{ruta}: tiene guiones o estilos en línea.");
            Assert.False(principal.Contains(" hx-", StringComparison.Ordinal), $"{ruta}: depende de htmx.");
            Assert.True(Regex.Matches(principal, "<h1[ >]").Count == 1, $"{ruta}: debe tener un solo encabezado principal.");
        }
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-02")]
    [InlineData(RolWeb.Encargado, "/sucursal/ayacucho", "/sucursal/ayacucho|/sucursal/ayacucho/inventario|/sucursal/ayacucho/ajustes|/sucursal/ayacucho/traslados")]
    [InlineData(RolWeb.Logistica, "/logistica/traslados", "/logistica/traslados")]
    [InlineData(RolWeb.AdministradorCentral, "/administracion/rutas", "/administracion/sucursales|/administracion/rutas|/administracion/traslados")]
    public async Task ElMenuDeCadaRol_OfreceSusOpcionesNuevasYNingunaDeOtro(RolWeb rol, string ruta, string suyas)
    {
        string[] nuevas =
        [
            "/sucursal/ayacucho", "/sucursal/ayacucho/inventario", "/sucursal/ayacucho/ajustes", "/sucursal/ayacucho/traslados",
            "/logistica/traslados", "/administracion/sucursales", "/administracion/rutas", "/administracion/traslados",
        ];
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(PantallasFalsas.ConDatos(), rol);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);
        var fueraDelContenido = html.Replace(AnfitrionDeGestion.Principal(html), string.Empty, StringComparison.Ordinal);

        Assert.Equal(suyas.Split('|'), nuevas.Where(n => fueraDelContenido.Contains($"href=\"{n}\"", StringComparison.Ordinal)));
    }
}
