using System.Net;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.IntegrationTests.Pagos;
using BabelHub.Shared.Contratos;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Web;

/// <summary>
/// T20: la búsqueda de Usuarios (<c>web-busqueda-en-listas</c> BUS-12, BUS-13, BUS-27, BUS-28) con las vistas y la sesión web reales y los contratos de Identidad doblados: lo escrito viaja solo en el cuerpo de los formularios, y nunca en direcciones, enlaces, cookies ni borradores. Qué cuentas se encuentran y qué se audita lo
/// prueban la Aplicación y PostgreSQL.
/// </summary>
public sealed partial class BusquedaDeUsuariosPantallaTests : IAsyncLifetime
{
    private const string Ruta = "/administracion/usuarios";

    private const string Buscado = "quispe.unico@babelhub.example";

    private static readonly Guid Usuario = Guid.Parse("b0000000-0000-4000-8000-000000000011");

    private readonly SesionesWebDePrueba _sesiones = new SesionesWebDePrueba().ConSesionValida(RolWeb.AdministradorCentral);
    private readonly List<FiltroDeUsuarios> _filtros = [];
    private readonly List<string> _acciones = [];
    private readonly BorradoresDePrueba _borradores;
    private Func<FiltroDeUsuarios, Resultado<PaginaDeUsuarios>> _lista = _ => Pagina(null, Ana());
    private ErrorDeAplicacion? _fallaDeLaAccion;
    private AnfitrionWeb _anfitrion = null!;

    public BusquedaDeUsuariosPantallaTests() => _borradores = new BorradoresDePrueba(_sesiones.UsuarioId);

    private static UsuarioAdministrado Ana() => new(Usuario, "Ana Quispe", "ana@babelhub.example", RolDeCuenta.Logistica, null, true, true);

    private static Resultado<PaginaDeUsuarios> Pagina(string? siguiente, params UsuarioAdministrado[] usuarios) => Resultado<PaginaDeUsuarios>.Exito(new PaginaDeUsuarios(usuarios, siguiente));

    private static Resultado<PaginaDeUsuarios> Rechazo(string campo, string clave) =>
        Resultado<PaginaDeUsuarios>.Fallo(new ErrorDeAplicacion(CategoriaDeError.Validacion, "validacion-fallida", [new ErrorDeCampo(campo, clave)]));

    private sealed class ListaConSucursales : IListaDeSucursales
    {
        public Task<ListaDeSucursales?> Obtener(CancellationToken cancelacion = default) =>
            Task.FromResult<ListaDeSucursales?>(new ListaDeSucursales([new("ayacucho", "Sucursal Ayacucho")], true));
    }

    public async Task InitializeAsync()
    {
        var usuarios = DobleDeMetodos.Crear<IAdministracionDeUsuarios>(out var doble);
        doble.Con(nameof(IAdministracionDeUsuarios.Listar), a =>
        {
            var filtro = (FiltroDeUsuarios)a[1]!;
            _filtros.Add(filtro);
            return Task.FromResult(_lista(filtro));
        });
        doble.Con(nameof(IAdministracionDeUsuarios.Desactivar), _ =>
        {
            _acciones.Add("desactivar");
            return Task.FromResult(_fallaDeLaAccion is null ? Resultado<UsuarioAdministrado>.Exito(Ana() with { Activo = false }) : Resultado<UsuarioAdministrado>.Fallo(_fallaDeLaAccion));
        });
        _anfitrion = await AnfitrionConSesion.Iniciar(_sesiones, HostWeb.Gestion, servicios: s =>
        {
            s.AddSingleton(usuarios);
            s.AddSingleton<IListaDeSucursales>(new ListaConSucursales());
            s.AddSingleton<IBorradoresDePantalla>(_borradores);
        });
    }

    public async Task DisposeAsync() => await _anfitrion.DisposeAsync();

    private async Task<HttpRequestMessage> Formulario(string ruta, params (string Campo, string Valor)[] campos)
    {
        var solicitud = await AnfitrionConSesion.Post(_anfitrion, ruta, AnfitrionConSesion.Cookie(HostWeb.Gestion));
        solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        solicitud.Content = new FormUrlEncodedContent(campos.Select(c => new KeyValuePair<string, string>(c.Campo, c.Valor)));
        return solicitud;
    }

    private async Task<(HttpResponseMessage Respuesta, string Html)> Enviar(string ruta, params (string Campo, string Valor)[] campos)
    {
        using var solicitud = await Formulario(ruta, campos);
        var respuesta = await _anfitrion.Cliente.SendAsync(solicitud);
        return (respuesta, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
    }

    private async Task<(HttpResponseMessage Respuesta, string Html)> Ver(string ruta)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
        solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        solicitud.Headers.TryAddWithoutValidation("Cookie", AnfitrionConSesion.Cookie(HostWeb.Gestion));
        var respuesta = await _anfitrion.Cliente.SendAsync(solicitud);
        return (respuesta, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
    }

    /// <summary>Toda dirección de la página: enlaces, destinos de formularios y atributos de dirección.</summary>
    [GeneratedRegex("(?:href|action|formaction|src|data-url|data-bh-sugerencias|hx-get|hx-post)=\"([^\"]*)\"")]
    private static partial Regex Direcciones();

    [GeneratedRegex("CfDJ8[A-Za-z0-9_-]+")]
    private static partial Regex Token();

    private static void NingunaDireccionNiCookieLleva(HttpResponseMessage respuesta, string html, params string[] textos)
    {
        var direcciones = Direcciones().Matches(html).Select(m => m.Groups[1].Value).ToList();
        var cabeceras = respuesta.Headers.Where(c => c.Key is "Set-Cookie" or "Location" or "HX-Redirect" or "HX-Push-Url" or "Refresh").SelectMany(c => c.Value).ToList();
        Assert.NotEmpty(direcciones);
        foreach (var texto in textos)
        {
            Assert.All(direcciones.Concat(cabeceras), d =>
            {
                Assert.DoesNotContain(texto, d, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(texto, Uri.UnescapeDataString(d), StringComparison.OrdinalIgnoreCase);
            });
        }
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-12")]
    [Trait("Criterio", "AC-BUS-26")]
    public async Task Buscar_envia_el_texto_y_los_filtros_a_Identidad_y_los_conserva_solo_en_el_formulario()
    {
        var (respuesta, html) = await Enviar(Ruta, ("q", "  " + Buscado + " "), ("rol", "Logistica"), ("estado", "activo"), ("sucursal", "ayacucho"));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        var filtro = Assert.Single(_filtros);
        Assert.Equal(new FiltroDeUsuarios(RolDeCuenta.Logistica, true, null, null, FiltroDeUsuarios.TamanoMaximo, Buscado, "ayacucho"), filtro);
        Assert.Contains($"<form method=\"post\" action=\"{Ruta}\" role=\"search\"", html, StringComparison.Ordinal);
        Assert.Matches($"<input id=\"q\" name=\"q\" type=\"search\"[^>]*maxlength=\"254\"[^>]*value=\"{Regex.Escape(Buscado)}\"[^>]*autocomplete=\"off\"", html);
        Assert.Contains("<option value=\"Logistica\" selected>", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"ayacucho\" selected>Sucursal Ayacucho</option>", html, StringComparison.Ordinal);
        Assert.Contains("3 aplicados", html, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">1 cuenta</p>", html, StringComparison.Ordinal);
        Assert.Contains("name=\"quitar\" value=\"filtros\">Quitar todos los filtros</button>", html, StringComparison.Ordinal);
        Assert.Contains("name=\"quitar\" value=\"rol\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-bh-sugerencias=\"/", html, StringComparison.Ordinal);
        NingunaDireccionNiCookieLleva(respuesta, html, Buscado, "quispe", "ana@babelhub.example", "Ana Quispe");
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-05")]
    [Trait("Criterio", "AC-BUS-13")]
    public async Task La_paginacion_es_un_envio_que_lleva_la_busqueda_y_el_cursor_sin_ninguna_direccion_con_ellos()
    {
        _lista = _ => Pagina("cursor-opaco-2", Ana());
        var (primera, htmlPrimera) = await Enviar(Ruta, ("q", Buscado), ("estado", "activo"));
        var (segunda, htmlSegunda) = await Enviar(Ruta, ("q", Buscado), ("estado", "activo"), ("despues", "cursor-opaco-2"));

        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        Assert.Null(_filtros[0].Despues);
        Assert.Equal(("cursor-opaco-2", Buscado, (bool?)true), (_filtros[1].Despues, _filtros[1].Texto, _filtros[1].Activo));
        Assert.Matches($"<input type=\"hidden\" name=\"q\" value=\"{Regex.Escape(Buscado)}\" />[\\s\\S]*?<input type=\"hidden\" name=\"despues\" value=\"cursor-opaco-2\" />[\\s\\S]*?Siguiente</button>", htmlPrimera);
        Assert.DoesNotContain("Primera página", htmlPrimera, StringComparison.Ordinal);
        Assert.Contains("Primera página", htmlSegunda, StringComparison.Ordinal);
        Assert.Contains("1 cuenta en esta página", htmlSegunda, StringComparison.Ordinal);
        // El formulario del buscador no lleva el cursor: cambiar el texto o un filtro vuelve a la primera página.
        var buscador = Regex.Match(htmlSegunda, "role=\"search\"[\\s\\S]*?</form>").Value;
        Assert.DoesNotContain("name=\"despues\"", buscador, StringComparison.Ordinal);
        NingunaDireccionNiCookieLleva(primera, htmlPrimera, Buscado, "cursor-opaco");
        NingunaDireccionNiCookieLleva(segunda, htmlSegunda, Buscado, "cursor-opaco");
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-13")]
    public async Task Abrir_la_pantalla_por_su_direccion_no_trae_lo_buscado_y_una_consulta_en_la_direccion_no_busca()
    {
        var (_, _) = await Enviar(Ruta, ("q", Buscado));

        var (limpia, htmlLimpio) = await Ver(Ruta);
        var (conConsulta, htmlConsulta) = await Ver(Ruta + "?q=otro-texto");

        Assert.Equal(HttpStatusCode.OK, limpia.StatusCode);
        Assert.DoesNotContain(Buscado, htmlLimpio, StringComparison.Ordinal);
        Assert.Null(_filtros[^1].Texto);
        Assert.Equal(HttpStatusCode.BadRequest, conConsulta.StatusCode);
        Assert.DoesNotContain("otro-texto", htmlConsulta, StringComparison.Ordinal);
        Assert.Equal(2, _filtros.Count);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-04")]
    [InlineData("filtros", null, null)]
    [InlineData("rol", null, true)]
    [InlineData("estado", RolDeCuenta.Logistica, null)]
    public async Task Quitar_filtros_es_otro_envio_que_conserva_el_texto_y_vuelve_a_la_primera_pagina(string quitar, RolDeCuenta? rol, bool? activo)
    {
        var (respuesta, _) = await Enviar(Ruta, ("q", Buscado), ("rol", "Logistica"), ("estado", "activo"), ("quitar", quitar));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var filtro = Assert.Single(_filtros);
        Assert.Equal((Buscado, rol, activo, (string?)null), (filtro.Texto, filtro.Rol, filtro.Activo, filtro.Despues));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-06")]
    public async Task Sin_coincidencias_ofrece_quitar_la_busqueda_con_la_direccion_limpia()
    {
        _lista = _ => Pagina(null);

        var (respuesta, html) = await Enviar(Ruta, ("q", Buscado));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("Sin coincidencias", html, StringComparison.Ordinal);
        Assert.Contains("Quitar la búsqueda y los filtros", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Todavía no hay personal registrado", html, StringComparison.Ordinal);
        NingunaDireccionNiCookieLleva(respuesta, html, Buscado);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData("q", ConstructorDeValidacion.DemasiadoLargo, "admite hasta 254 caracteres")]
    [InlineData("rol", "cliente-solo-por-correo", "busca su correo completo")]
    [InlineData("sucursal", "invalida", "no existe en esta lista")]
    [InlineData("despues", "invalido", "ya no está disponible")]
    public async Task Una_busqueda_que_Identidad_no_hace_se_explica_sin_repetir_lo_escrito(string campo, string clave, string explicacion)
    {
        _lista = _ => Rechazo(campo, clave);

        var (respuesta, html) = await Enviar(Ruta, ("q", "valor-rechazado"));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains(explicacion, html, StringComparison.Ordinal);
        Assert.DoesNotContain("valor-rechazado", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData("rol", "valor-rechazado")]
    [InlineData("estado", "valor-rechazado")]
    [InlineData("quitar", "valor-rechazado")]
    [InlineData("correo", "valor-rechazado")]
    public async Task Un_filtro_o_un_campo_desconocido_no_llega_a_Identidad(string campo, string valor)
    {
        var (respuesta, html) = await Enviar(Ruta, ("q", Buscado), (campo, valor));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Empty(_filtros);
        Assert.DoesNotContain("valor-rechazado", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-17")]
    [Trait("Criterio", "AC-BUS-28")]
    public async Task Si_la_busqueda_no_se_puede_auditar_la_respuesta_es_la_misma_para_cualquier_texto_y_no_muestra_cuentas()
    {
        var paginas = new List<string>();
        foreach (var (texto, falla) in new (string, Func<Resultado<PaginaDeUsuarios>>)[]
        {
            ("cliente@babelhub.example", () => throw new InvalidOperationException("auditoría caída")),
            ("nadie@babelhub.example", () => throw new InvalidOperationException("auditoría caída")),
            ("ana@babelhub.example", () => Resultado<PaginaDeUsuarios>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "detalle-interno"))),
        })
        {
            _lista = _ => falla();
            var (respuesta, html) = await Enviar(Ruta, ("q", texto));

            Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
            Assert.Contains("Servicio no disponible", html, StringComparison.Ordinal);
            Assert.DoesNotContain(texto, html, StringComparison.Ordinal);
            Assert.DoesNotContain("Sin coincidencias", html, StringComparison.Ordinal);
            Assert.DoesNotContain("Ana Quispe", html, StringComparison.Ordinal);
            Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
            Assert.DoesNotContain("detalle-interno", html, StringComparison.Ordinal);
            paginas.Add(Token().Replace(html, "token"));
        }

        Assert.Equal(paginas[0], paginas[1]);
        Assert.Equal(paginas[0], paginas[2]);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-13")]
    [Trait("Criterio", "AC-BUS-27")]
    [InlineData(null, HttpStatusCode.OK)]
    [InlineData(CategoriaDeError.Conflicto, HttpStatusCode.Conflict)]
    public async Task La_lista_que_se_vuelve_a_mostrar_tras_una_accion_o_un_error_conserva_la_busqueda(CategoriaDeError? falla, HttpStatusCode estado)
    {
        _lista = _ => Pagina("cursor-opaco-3", Ana());
        var (_, buscada) = await Enviar(Ruta, ("q", Buscado), ("rol", "Logistica"), ("despues", "cursor-opaco-2"));
        // Los formularios de las acciones llevan la búsqueda como campos ocultos, con su prefijo.
        Assert.Contains($"<input type=\"hidden\" name=\"buscar_q\" value=\"{Buscado}\" />", buscada, StringComparison.Ordinal);
        Assert.Contains("<input type=\"hidden\" name=\"buscar_despues\" value=\"cursor-opaco-2\" />", buscada, StringComparison.Ordinal);
        _fallaDeLaAccion = falla is { } categoria ? new ErrorDeAplicacion(categoria, "x") : null;

        var (respuesta, html) = await Enviar(
            Ruta + "/desactivar", ("usuarioId", Usuario.ToString("D")), ("buscar_q", Buscado), ("buscar_rol", "Logistica"), ("buscar_despues", "cursor-opaco-2"));

        Assert.Equal(estado, respuesta.StatusCode);
        Assert.Equal(["desactivar"], _acciones);
        Assert.Equal(2, _filtros.Count);
        Assert.Equal(_filtros[0], _filtros[1]);
        Assert.Contains("Cuentas encontradas", html, StringComparison.Ordinal);
        Assert.Contains($"value=\"{Buscado}\"", html, StringComparison.Ordinal);
        NingunaDireccionNiCookieLleva(respuesta, html, Buscado, "cursor-opaco");
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-28")]
    public async Task Tras_una_accion_la_busqueda_que_no_se_puede_auditar_no_muestra_la_lista()
    {
        _lista = _ => throw new InvalidOperationException("auditoría caída");

        var (respuesta, html) = await Enviar(Ruta + "/desactivar", ("usuarioId", Usuario.ToString("D")), ("buscar_q", Buscado));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
        Assert.Contains("Servicio no disponible", html, StringComparison.Ordinal);
        Assert.DoesNotContain(Buscado, html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
        // La acción se hizo y se dice con el identificador, pero no se muestra ninguna cuenta.
        Assert.Contains("Desactivamos el usuario", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Ana Quispe", html, StringComparison.Ordinal);
        Assert.DoesNotContain("ana@babelhub.example", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-13")]
    public async Task Con_la_sesion_vencida_la_busqueda_no_se_ejecuta_ni_se_guarda_y_ninguna_direccion_la_lleva()
    {
        // El token se emitió con la sesión viva; el envío llega con la sesión vencida.
        using var solicitud = await Formulario(Ruta, ("q", Buscado), ("despues", "cursor-opaco-2"));
        _sesiones.ConCarga(EstadoDeCarga.VencidaPorInactividad);

        using var respuesta = await _anfitrion.Cliente.SendAsync(solicitud);

        Assert.Equal(HttpStatusCode.Found, respuesta.StatusCode);
        Assert.StartsWith("/ingreso", respuesta.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.DoesNotContain("quispe", Uri.UnescapeDataString(respuesta.Headers.Location.OriginalString), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(_filtros);
        Assert.Equal(0, _borradores.Intentos);
        Assert.Empty(_borradores.Guardados);
        Assert.All(respuesta.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [], c => Assert.DoesNotContain("quispe", Uri.UnescapeDataString(c), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-11")]
    public async Task Otro_rol_no_busca_usuarios()
    {
        _sesiones.ConSesionValida(RolWeb.Logistica);

        var (respuesta, html) = await Enviar(Ruta, ("q", Buscado));

        Assert.NotEqual(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Empty(_filtros);
        Assert.DoesNotContain("Ana Quispe", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-13")]
    public async Task Sin_el_token_antifalsificacion_la_busqueda_se_rechaza()
    {
        using var solicitud = await AnfitrionConSesion.Post(_anfitrion, Ruta, AnfitrionConSesion.Cookie(HostWeb.Gestion), conToken: false);
        solicitud.Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("q", Buscado)]);

        using var respuesta = await _anfitrion.Cliente.SendAsync(solicitud);

        Assert.False(respuesta.IsSuccessStatusCode);
        Assert.Empty(_filtros);
    }
}
