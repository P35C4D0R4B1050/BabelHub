using System.Net;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Formato;
using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.IntegrationTests.Carrito;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Web;

/// <summary>
/// T48: la pantalla «Costo de envío por sucursal» sobre el anfitrión web con las vistas reales (CAR-46, CAR-48): la lista con un formulario por sucursal, el guardado con su token antifalsificación y su confirmación, la entrada estricta y los
/// rechazos del módulo pintados en pantalla. Quién puede y qué importe vale lo decide la Aplicación (sus pruebas son unitarias y de PostgreSQL).
/// </summary>
public sealed class PantallaDeCostosDeEnvioTests : IAsyncLifetime
{
    private const string Ruta = "/administracion/costos-de-envio";

    private readonly EnviosFalsos _envios = new();
    private AnfitrionWeb _anfitrion = null!;
    private (string Cookie, string Token)? _token;

    private sealed class ActorFijo : IActorActual
    {
        public ActorActual? Actual { get; } = ActorActual.DeUsuario(Guid.NewGuid(), "administrador-central", null);
    }

    private sealed class Lista : IListaDeSucursales
    {
        public Task<ListaDeSucursales?> Obtener(CancellationToken cancelacion = default) => Task.FromResult<ListaDeSucursales?>(new ListaDeSucursales([new("AYA", "Ayacucho")], true));
    }

    private sealed class EnviosFalsos : IAdministracionDeEnvios
    {
        public List<CambiarCostoDeEnvioEntrada> Cambios { get; } = [];

        public Resultado<CostosDeEnvio> Costos { get; set; } = Resultado<CostosDeEnvio>.Exito(new CostosDeEnvio(
            [new("AYA", "Ayacucho", 18.5m, true), new("CUS", "Cusco", 30m, false)],
            30m));

        public ErrorDeAplicacion? Rechazo { get; set; }

        public Task<Resultado<CostosDeEnvio>> Listar(CancellationToken cancelacion = default) => Task.FromResult(Costos);

        public List<string?> Busquedas { get; } = [];

        public Resultado<CostosDeEnvio>? Encontrados { get; set; }

        public Task<Resultado<CostosDeEnvio>> Buscar(string? sucursal, CancellationToken cancelacion = default)
        {
            Busquedas.Add(sucursal);
            return Task.FromResult(Encontrados ?? Costos);
        }

        public Task<Resultado<CostoDeEnvioDeSucursal>> Cambiar(CambiarCostoDeEnvioEntrada entrada, CancellationToken cancelacion = default)
        {
            Cambios.Add(entrada);
            return Task.FromResult(Rechazo is { } error
                ? Resultado<CostoDeEnvioDeSucursal>.Fallo(error)
                : Resultado<CostoDeEnvioDeSucursal>.Exito(new CostoDeEnvioDeSucursal(entrada.CodigoDeSucursal, "Ayacucho", entrada.Importe, true)));
        }
    }

    public async Task InitializeAsync() => _anfitrion = await AnfitrionWeb.Iniciar(
        servicios =>
        {
            servicios.AddSingleton<IAdministracionDeEnvios>(_envios);
            servicios.AddSingleton<IActorActual>(new ActorFijo());
            servicios.AddSingleton<IListaDeSucursales>(new Lista());
            servicios.AddSingleton<IRegistradorDeDenegacionesHttp>(new DenegacionesEspia());
            servicios.AddSingleton(new OpcionesDelHostWeb(HostWeb.Gestion, []));
            servicios.AgregarProteccionContraFalsificacion();
        },
        despuesDelEnrutado: app => app.MapGet("/prueba/token", (HttpContext contexto, IAntiforgery antiforgery) => Results.Text(antiforgery.GetAndStoreTokens(contexto).RequestToken)));

    public async Task DisposeAsync() => await _anfitrion.DisposeAsync();

    private async Task<(HttpStatusCode Estado, string Html)> Ver(string ruta = Ruta)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
        solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        using var respuesta = await _anfitrion.Cliente.SendAsync(solicitud);
        return (respuesta.StatusCode, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
    }

    private async Task<HttpResponseMessage> Guardar(IEnumerable<KeyValuePair<string, string>> campos, bool conToken = true)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, Ruta);
        solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        if (conToken)
        {
            if (_token is null)
            {
                using var respuestaDelToken = await _anfitrion.Cliente.GetAsync("/prueba/token");
                var cookie = respuestaDelToken.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(ProteccionContraFalsificacion.NombreDeLaCookie + "=", StringComparison.Ordinal)).Split(';')[0];
                _token = (cookie, await respuestaDelToken.Content.ReadAsStringAsync());
            }

            solicitud.Headers.TryAddWithoutValidation("Cookie", _token.Value.Cookie);
            solicitud.Headers.TryAddWithoutValidation(ProteccionContraFalsificacion.NombreDeLaCabecera, _token.Value.Token);
        }

        solicitud.Content = new FormUrlEncodedContent(campos);
        return await _anfitrion.Cliente.SendAsync(solicitud);
    }

    private static KeyValuePair<string, string>[] Campos(string sucursal, string importe) => [new("sucursal", sucursal), new("importe", importe)];

    [Fact]
    [Trait("Criterio", "AC-CAR-40")]
    public async Task Cada_sucursal_muestra_su_costo_y_si_es_propio_con_un_formulario_etiquetado_y_su_token()
    {
        var (estado, html) = await Ver();

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Costo de envío por sucursal", html, StringComparison.Ordinal);
        Assert.Matches(
            $@"Ayacucho</th>[\s\S]*?{Regex.Escape(FormatoPeruano.Soles(18.5m))}[\s\S]*?>Propio<[\s\S]*?Cusco</th>[\s\S]*?{Regex.Escape(FormatoPeruano.Soles(30m))}[\s\S]*?>Predeterminado<",
            html);
        Assert.Contains("Costo de envío de Ayacucho en soles", html, StringComparison.Ordinal);
        Assert.Contains("name=\"importe\" value=\"18.50\" min=\"0\" max=\"500\" step=\"0.01\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"sucursal\" value=\"CUS\"", html, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(html, "method=\"post\" action=\"/administracion/costos-de-envio\"").Count);
        Assert.True(Regex.Matches(html, "name=\"__RequestVerificationToken\"").Count >= 2);
        Assert.DoesNotContain("Guardamos el costo", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-40")]
    public async Task Guardar_llama_al_modulo_con_el_importe_y_vuelve_a_la_lista_con_la_confirmacion()
    {
        using var respuesta = await Guardar(Campos("AYA", "18.50"));

        Assert.Equal(HttpStatusCode.SeeOther, respuesta.StatusCode);
        Assert.Equal(Ruta + "?guardada=AYA", respuesta.Headers.Location?.OriginalString);
        Assert.Equal([new CambiarCostoDeEnvioEntrada("AYA", 18.50m)], _envios.Cambios);

        var (_, html) = await Ver(Ruta + "?guardada=AYA");
        Assert.Contains("role=\"status\"", html, StringComparison.Ordinal);
        Assert.Contains("Guardamos el costo de Ayacucho", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Guardamos el costo", (await Ver(Ruta + "?guardada=no-existe")).Html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("18,50")]
    [InlineData("1e3")]
    [InlineData("")]
    [InlineData("1234567890123")]
    [Trait("Criterio", "AC-CAR-41")]
    public async Task Un_importe_que_no_es_un_numero_se_rechaza_sin_llamar_al_modulo(string importe)
    {
        using var respuesta = await Guardar(Campos("AYA", importe));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Empty(_envios.Cambios);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-41")]
    public async Task Sin_token_o_con_un_campo_de_mas_no_se_cambia_nada()
    {
        using var sinToken = await Guardar(Campos("AYA", "10"), conToken: false);
        using var deMas = await Guardar([.. Campos("AYA", "10"), new("cuentaId", Guid.NewGuid().ToString("D"))]);

        Assert.Equal(HttpStatusCode.BadRequest, sinToken.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, deMas.StatusCode);
        Assert.Empty(_envios.Cambios);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-41")]
    public async Task Un_rol_sin_permiso_recibe_403_en_pantalla_al_ver_y_al_guardar()
    {
        var prohibido = new ErrorDeAplicacion(CategoriaDeError.Prohibido, "prohibido");
        _envios.Costos = Resultado<CostosDeEnvio>.Fallo(prohibido);
        _envios.Rechazo = prohibido;

        var (estado, html) = await Ver();
        using var guardado = await Guardar(Campos("AYA", "10"));

        Assert.Equal(HttpStatusCode.Forbidden, estado);
        Assert.DoesNotContain("name=\"importe\"", html, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, guardado.StatusCode);
    }

    [Fact]
    [Trait("Criterio", "AC-CAR-41")]
    public async Task Un_fallo_se_pinta_como_pantalla_de_la_administracion_y_no_habla_de_la_compra()
    {
        _envios.Costos = Resultado<CostosDeEnvio>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "servicio-no-disponible"));

        var (estado, html) = await Ver();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, estado);
        Assert.Contains("Administración", html, StringComparison.Ordinal);
        Assert.Contains("No podemos mostrar esta pantalla ahora", html, StringComparison.Ordinal);
        Assert.DoesNotContain("compra", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cobro", html, StringComparison.OrdinalIgnoreCase);
    }

    // ---------- El buscador (web-busqueda-en-listas T20) ----------

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-26")]
    public async Task Los_costos_se_buscan_por_sucursal_con_sugerencias_y_sin_guardarse_en_cache()
    {
        _envios.Encontrados = Resultado<CostosDeEnvio>.Exito(new CostosDeEnvio([new("AYA", "Ayacucho", 18.5m, true)], 30m));
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, Ruta + "?q=+ayac+");
        solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");

        using var respuesta = await _anfitrion.Cliente.SendAsync(solicitud);
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal(["ayac"], _envios.Busquedas);
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=costos-de-envio\"", html, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">1 sucursal</p>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"CUS\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-06")]
    public async Task Sin_sucursales_que_coincidan_se_dice_sin_coincidencias()
    {
        _envios.Encontrados = Resultado<CostosDeEnvio>.Exito(new CostosDeEnvio([], 30m));

        var (_, html) = await Ver(Ruta + "?q=zzz");

        Assert.Contains("Sin coincidencias", html, StringComparison.Ordinal);
        Assert.Contains($"href=\"{Ruta}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-15")]
    [Trait("Criterio", "AC-BUS-17")]
    public async Task Un_texto_largo_se_explica_sin_repetirlo_y_sin_la_lista_de_sucursales_es_servicio_no_disponible()
    {
        _envios.Encontrados = Resultado<CostosDeEnvio>.Fallo(new ErrorDeAplicacion(CategoriaDeError.Validacion, "validacion-fallida", [new ErrorDeCampo("q", ConstructorDeValidacion.DemasiadoLargo)]));
        var (largo, htmlLargo) = await Ver(Ruta + "?q=valor-rechazado");
        _envios.Encontrados = Resultado<CostosDeEnvio>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "servicio-no-disponible"));
        var (caido, htmlCaido) = await Ver(Ruta + "?q=ayacucho");

        Assert.Equal(HttpStatusCode.BadRequest, largo);
        Assert.Contains("demasiado largo", htmlLargo, StringComparison.Ordinal);
        Assert.DoesNotContain("valor-rechazado", htmlLargo, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, caido);
        Assert.DoesNotContain("Sin coincidencias", htmlCaido, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", htmlCaido, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_consulta_desconocida_es_validacion()
    {
        var (estado, _) = await Ver(Ruta + "?cuentaId=1");

        Assert.Equal(HttpStatusCode.BadRequest, estado);
    }
}
