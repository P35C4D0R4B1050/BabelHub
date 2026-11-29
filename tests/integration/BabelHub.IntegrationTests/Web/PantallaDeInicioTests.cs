using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Formato;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Catalogo.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Domain.Catalogo;
using BabelHub.Ecommerce.Infrastructure.Catalogo;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BabelHub.IntegrationTests.Web;

/// <summary>La portada con el muestrario (<c>web-muestrario-de-portada</c> T04): las secciones con un <see cref="IMuestrarioDeLaPortada"/> de prueba y, para las caídas, con el caso de uso real sobre catálogo, Inventario y alertas de prueba.</summary>
public sealed partial class PantallaDeInicioTests
{
    private static readonly string Huella = new('a', 64);

    private const string ClienteDePrueba = "X-Prueba-Cliente";

    private sealed class MuestrarioDePrueba(MuestrarioDeLaPortada muestrario) : IMuestrarioDeLaPortada
    {
        public Task<MuestrarioDeLaPortada> Obtener(CancellationToken cancelacion = default) => Task.FromResult(muestrario);
    }

    private static Guid Id(int n) => Guid.Parse($"11111111-2222-3333-4444-{n:D12}");

    private static EdicionDeObra Impresa(decimal precio, EstadoDeDisponibilidad estado = EstadoDeDisponibilidad.Disponible, FrescuraDeLaDisponibilidad frescura = FrescuraDeLaDisponibilidad.Reciente)
    {
        var edicion = Guid.NewGuid();
        int? vendible = estado switch { EstadoDeDisponibilidad.Disponible => 3, EstadoDeDisponibilidad.Agotada => 0, _ => null };
        IReadOnlyList<DisponibilidadPorFuente> fuentes = vendible > 0 ? [new("LIM", "Lima", 3)] : [];
        return new(edicion, FormatoDeEdicion.Impresa, "9780000000019", precio, new DisponibilidadDeEdicion(edicion, estado, vendible, fuentes, frescura, DateTimeOffset.UtcNow, null));
    }

    private static EdicionDeObra Digital(decimal precio)
    {
        var edicion = Guid.NewGuid();
        return new(edicion, FormatoDeEdicion.Digital, "9790000000018", precio, new DisponibilidadDeEdicion(edicion, EstadoDeDisponibilidad.DisponibleAlInstante, null, [], FrescuraDeLaDisponibilidad.Reciente, null, null));
    }

    private static ResumenDeObra Obra(int n, params EdicionDeObra[] ediciones) =>
        new(Id(n), $"Libro {n}", $"Autora {n}", "Editorial Andina", "Narrativa", Huella, ediciones.Length == 0 ? [Impresa(40m)] : ediciones);

    private static MuestrarioDeLaPortada Completo() => new(
        EstadoDelMuestrario.Disponible,
        Obra(1),
        [Obra(2), Obra(3), Obra(4), Obra(5)],
        [Obra(6, Impresa(59.90m)), Obra(7, Impresa(45m), Digital(19.90m)), Obra(8), Obra(9)],
        [Obra(2, Digital(12m))],
        [new ColeccionDeLaPortada("Ensayo", 1), new ColeccionDeLaPortada("Narrativa & cuento", 7), new ColeccionDeLaPortada("Poesía", 2)]);

    private static Task<AnfitrionWeb> Iniciar(MuestrarioDeLaPortada muestrario) =>
        AnfitrionWeb.Iniciar(servicios => servicios.AddSingleton<IMuestrarioDeLaPortada>(new MuestrarioDePrueba(muestrario)));

    private static async Task<(HttpResponseMessage Respuesta, string Html)> Portada(AnfitrionWeb anfitrion, string? cookie = null)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, "/");
        if (cookie is not null)
        {
            solicitud.Headers.Add("Cookie", cookie);
        }

        var respuesta = await anfitrion.Cliente.SendAsync(solicitud);
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        return (respuesta, Principal().Match(html).Value);
    }

    private static string Seccion(string html, string titulo) =>
        Secciones().Matches(html).Select(m => m.Value).Single(s => s.Contains($">{titulo}</h2>", StringComparison.Ordinal));

    [GeneratedRegex("<main[\\s\\S]*</main>")]
    private static partial Regex Principal();

    [GeneratedRegex("<section[^>]*aria-labelledby=\"portada-[\\s\\S]*?</section>")]
    private static partial Regex Secciones();

    [Fact]
    [Trait("Criterio", "AC-MUE-02")]
    public async Task El_destacado_y_el_estante_son_portadas_enlazadas_a_su_ficha_con_titulo_y_autor_como_nombre()
    {
        await using var anfitrion = await Iniciar(Completo());

        var (respuesta, html) = await Portada(anfitrion);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Matches($"<a[^>]*href=\"/catalogo/obras/{Id(1):D}\"[^>]*aria-label=\"Destacado: Libro 1, de Autora 1\"", html);
        var estante = Seccion(html, "Últimos libros");
        for (var n = 2; n <= 5; n++)
        {
            Assert.Matches($"<a[^>]*href=\"/catalogo/obras/{Id(n):D}\"[^>]*aria-label=\"Libro {n}, de Autora {n}\"", estante);
        }

        Assert.Contains("alt=\"Portada de Libro 1\"", html, StringComparison.Ordinal);
        Assert.True(respuesta.Headers.CacheControl?.NoStore);
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-04")]
    public async Task Las_colecciones_enlazan_al_catalogo_filtrado_y_las_secciones_al_catalogo_y_a_los_digitales()
    {
        await using var anfitrion = await Iniciar(Completo());

        var (_, html) = await Portada(anfitrion);
        var colecciones = Seccion(html, "Colecciones");

        Assert.Matches("href=\"/catalogo\\?categoria=Ensayo\"[\\s\\S]*Ensayo[\\s\\S]*1 obra<", colecciones);
        Assert.Matches("href=\"/catalogo\\?categoria=Narrativa%20%26%20cuento\"[\\s\\S]*Narrativa & cuento[\\s\\S]*7 obras", colecciones);
        Assert.Matches("href=\"/catalogo\\?categoria=Poes%C3%ADa\"", colecciones);
        Assert.True(colecciones.IndexOf("Ensayo", StringComparison.Ordinal) < colecciones.IndexOf("Poesía", StringComparison.Ordinal));
        Assert.Matches("href=\"/catalogo\"[^>]*>Ver todo el catálogo<", Seccion(html, "Nuevos y destacados"));
        Assert.Matches("href=\"/catalogo\\?formato=digital\"[^>]*>Todos los digitales<", Seccion(html, "Disponibles al instante"));

        using var catalogo = await anfitrion.Cliente.GetAsync("/catalogo?formato=digital");
        Assert.NotEqual(HttpStatusCode.BadRequest, catalogo.StatusCode);
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-05")]
    public async Task Cada_tarjeta_lleva_portada_titulo_autor_enlace_el_menor_precio_y_cada_formato_con_su_disponibilidad()
    {
        await using var anfitrion = await Iniciar(Completo());

        var (_, html) = await Portada(anfitrion);
        var tarjetas = Seccion(html, "Nuevos y destacados").Split("<li class=\"bh-celda\"", StringSplitOptions.None);

        Assert.Equal(5, tarjetas.Length);
        var soloImpresa = tarjetas[1];
        Assert.Contains($"src=\"/portadas/{Huella}\"", soloImpresa, StringComparison.Ordinal);
        Assert.Contains("alt=\"Portada de Libro 6\"", soloImpresa, StringComparison.Ordinal);
        Assert.Contains($"href=\"/catalogo/obras/{Id(6):D}\"", soloImpresa, StringComparison.Ordinal);
        Assert.Contains("Autora 6", soloImpresa, StringComparison.Ordinal);
        Assert.Contains("Desde " + FormatoPeruano.Soles(59.90m), soloImpresa, StringComparison.Ordinal);
        Assert.Contains("Impreso", soloImpresa, StringComparison.Ordinal);
        Assert.DoesNotContain("Digital", soloImpresa, StringComparison.Ordinal);

        var ambas = tarjetas[2];
        Assert.Contains("Desde " + FormatoPeruano.Soles(19.90m), ambas, StringComparison.Ordinal);
        Assert.Contains("En 1 sucursal", ambas, StringComparison.Ordinal);
        Assert.Contains("Disponible al instante", ambas, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(ambas, "<svg").Count);
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-06")]
    public async Task Las_secciones_sin_libros_se_omiten_sin_texto_inventado()
    {
        var unica = Obra(1, Digital(12m));
        await using var anfitrion = await Iniciar(new MuestrarioDeLaPortada(EstadoDelMuestrario.Disponible, unica, [], [], [unica], [new ColeccionDeLaPortada("Narrativa", 1)]));

        var (_, html) = await Portada(anfitrion);

        Assert.Contains("Destacado: Libro 1", html, StringComparison.Ordinal);
        Assert.Contains("Disponibles al instante", html, StringComparison.Ordinal);
        Assert.Contains("Colecciones", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Últimos libros", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Nuevos y destacados", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Ver todo el catálogo", html, StringComparison.Ordinal);
        Assert.Equal(2, Secciones().Count(html));
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-16")]
    public async Task Sin_obras_ofrecibles_hay_los_textos_fijos_y_un_solo_estado_vacio_con_acceso_al_catalogo()
    {
        await using var anfitrion = await Iniciar(MuestrarioDeLaPortada.SinLibros(EstadoDelMuestrario.Vacio));

        var (respuesta, html) = await Portada(anfitrion);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("Cada libro abre", html, StringComparison.Ordinal);
        Assert.Contains("El índice infinito", html, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(html, "class=\"bh-estado "));
        Assert.Matches("href=\"/catalogo\">Ir al catálogo<", html);
        Assert.Equal(0, Secciones().Count(html));
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-10")]
    public async Task La_seleccion_es_la_misma_para_cualquiera_y_el_muestrario_no_crea_cookies()
    {
        // Una solicitud con la cabecera de prueba llega con la sesión de un cliente, como la deja el manejador de la sesión.
        await using var conLibros = await AnfitrionWeb.Iniciar(
            servicios => servicios.AddSingleton<IMuestrarioDeLaPortada>(new MuestrarioDePrueba(Completo())),
            antesDeLasRutas: app => app.Use((Microsoft.AspNetCore.Http.HttpContext contexto, Func<Task> siguiente) =>
            {
                if (contexto.Request.Headers.ContainsKey(ClienteDePrueba))
                {
                    contexto.EstablecerCredencial(new ResultadoDeCredencial(EstadoDeCredencial.Asegurada, new ActorVerificado(Id(900), RolWeb.Cliente, null), null));
                }

                return siguiente();
            }));
        await using var sinLibros = await Iniciar(MuestrarioDeLaPortada.SinLibros(EstadoDelMuestrario.Vacio));

        var (anonima, deVisitante) = await Portada(conLibros);
        var (_, conPreferencias) = await Portada(conLibros, "bh-tema=babelhub-dark; bh-sucursal=AYA");
        var (referencia, _) = await Portada(sinLibros);
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, "/");
        solicitud.Headers.Add(ClienteDePrueba, "1");
        using var delCliente = await conLibros.Cliente.SendAsync(solicitud);
        var htmlDelCliente = WebUtility.HtmlDecode(await delCliente.Content.ReadAsStringAsync());

        static string Muestrario(string html) => string.Concat(Secciones().Matches(html).Select(m => m.Value));
        Assert.Equal(Muestrario(deVisitante), Muestrario(conPreferencias));
        Assert.Contains("Cerrar sesión", htmlDelCliente, StringComparison.Ordinal);
        Assert.DoesNotContain("Cerrar sesión", deVisitante, StringComparison.Ordinal);
        Assert.Equal(Muestrario(deVisitante), Muestrario(htmlDelCliente));
        static string[] Cookies(HttpResponseMessage r) => r.Headers.TryGetValues("Set-Cookie", out var c) ? c.Select(v => v.Split('=')[0]).Order().ToArray() : [];
        Assert.Equal(Cookies(referencia), Cookies(anonima));
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-11")]
    public async Task La_portada_llega_completa_del_servidor_sin_guiones_ni_estilos_en_linea_y_con_texto_alternativo()
    {
        await using var anfitrion = await Iniciar(Completo());

        var (_, html) = await Portada(anfitrion);

        // Lo que el recorrido en el navegador (tests/e2e/catalogo/portada.spec.ts) comprueba a la vista: nada depende de un guion y cada imagen se explica si no carga.
        Assert.Equal(4, Secciones().Count(html));
        Assert.DoesNotContain("<script", html, StringComparison.Ordinal);
        Assert.DoesNotMatch("\\s(style|on[a-z]+|hx-[a-z-]+)=", html);
        var imagenes = Regex.Matches(html, "<img [^>]*>").Select(m => m.Value).ToList();
        Assert.Equal(10, imagenes.Count);
        Assert.All(imagenes, imagen => Assert.Matches("alt=\"Portada de Libro \\d\"", imagen));
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-18")]
    public async Task Las_dos_secciones_son_filas_enfocables_con_sus_controles_ocultos_hasta_que_un_guion_los_muestra()
    {
        await using var anfitrion = await Iniciar(Completo());

        var (_, html) = await Portada(anfitrion);

        Assert.Equal(2, Regex.Matches(html, "<ul id=\"fila-[a-z-]+\" class=\"bh-fila\" data-bh-fila(=\"\")? tabindex=\"0\" aria-label=").Count);
        var controles = Regex.Matches(html, "<div [^>]*data-bh-controles[^>]*>").Select(m => m.Value).ToList();
        Assert.Equal(2, controles.Count);
        Assert.All(controles, c => Assert.Contains("hidden", c, StringComparison.Ordinal));
        Assert.Contains("aria-label=\"Siguiente en Nuevos y destacados\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Anterior en Disponibles al instante\"", html, StringComparison.Ordinal);
    }

    private sealed class ListaQueNoResponde :BabelHub.Ecommerce.Application.Web.Interno.IListaDeSucursales
    {
        public int Consultas { get; private set; }

        public async Task<BabelHub.Ecommerce.Application.Web.ListaDeSucursales?> Obtener(CancellationToken cancelacion = default)
        {
            Consultas++;
            await Task.Delay(Timeout.Infinite, cancelacion);
            return null;
        }
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-12")]
    public async Task La_portada_no_espera_la_lista_de_sucursales_que_no_usa()
    {
        var lista = new ListaQueNoResponde();
        await using var anfitrion = await AnfitrionWeb.Iniciar(servicios =>
        {
            servicios.AddSingleton<IMuestrarioDeLaPortada>(new MuestrarioDePrueba(Completo()));
            servicios.AddSingleton<BabelHub.Ecommerce.Application.Web.Interno.IListaDeSucursales>(lista);
        });
        // Margen amplio para la primera solicitud del anfitrión: la lista de prueba no responde nunca.
        using var plazo = new CancellationTokenSource(TimeSpan.FromSeconds(60));

        using var respuesta = await anfitrion.Cliente.GetAsync("/", plazo.Token);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(0, lista.Consultas);
    }

    // ---------- Con el caso de uso real y dependencias caídas o lentas ----------

    private sealed class Lecturas : ILecturasDeLaPortada
    {
        public bool Caido { get; set; }

        public bool Colgado { get; set; }

        public List<Obra> Obras { get; } = [];

        public async Task<IReadOnlyList<Obra>> ObrasOfreciblesMasRecientes(DateOnly hoyEnLima, int cantidad, CancellationToken cancelacion = default)
        {
            if (Colgado)
            {
                await Task.Delay(Timeout.Infinite, cancelacion);
            }

            return Caido ? throw new InvalidOperationException("Host=base-interna;dato-interno=secreta") : Obras;
        }

        public Task<IReadOnlyList<CategoriaOfrecible>> CategoriasConObrasOfrecibles(DateOnly hoyEnLima, CancellationToken cancelacion = default) =>
            Task.FromResult<IReadOnlyList<CategoriaOfrecible>>([new CategoriaOfrecible("Narrativa", Obras.Count)]);
    }

    private sealed class Inventario : IInventarioDelCatalogo
    {
        public bool Colgado { get; set; }

        public async Task<RespuestaDeDisponibilidad?> ConsultarDisponibilidad(IReadOnlyCollection<Guid> edicionIds, CancellationToken cancelacion = default)
        {
            if (Colgado)
            {
                await Task.Delay(Timeout.Infinite, cancelacion);
            }

            return null;
        }

        public Task<bool> RegistrarEdicionImpresa(Guid edicionId, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<RespuestaDeIngreso> RegistrarIngreso(SolicitudDeIngresoAlInventario solicitud, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<IngresoDelInventario>?> ListarIngresos(Guid edicionId, int limite, CancellationToken cancelacion = default) => throw new NotSupportedException();
    }

    private sealed class Alertas : IPublicadorDeAlertasTecnicas
    {
        public ConcurrentQueue<string> Motivos { get; } = new();

        public bool Detenido { get; set; }

        public async Task Publicar(AlertaTecnica alerta, CancellationToken cancelacion = default)
        {
            Motivos.Enqueue(alerta.Motivo);
            if (Detenido)
            {
                await new TaskCompletionSource().Task;
            }
        }
    }

    private sealed class Registro : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Entradas { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Entradas.Enqueue(formatter(state, exception) + exception);

        public void Dispose()
        {
        }
    }

    private static Task<AnfitrionWeb> IniciarReal(Lecturas lecturas, Inventario inventario, Alertas alertas, Registro registro) =>
        AnfitrionWeb.Iniciar(servicios =>
        {
            servicios.AddLogging(l => l.AddProvider(registro));
            servicios.AddSingleton<IReloj, RelojDeLaPortada>();
            servicios.AddSingleton<IPublicadorDeAlertasTecnicas>(alertas);
            servicios.AddSingleton<IRegistroDeFallasDeLaPortada, RegistroDeFallasDeLaPortada>();
            servicios.AddSingleton<IMuestrarioDeLaPortada>(sp => new MuestrarioDeLaPortadaDeLaAplicacion(
                lecturas,
                new ResolutorDeDisponibilidad(inventario, new MemoriaDeDisponibilidadEnMemoria(), sp.GetRequiredService<IReloj>()),
                sp.GetRequiredService<IRegistroDeFallasDeLaPortada>(),
                sp.GetRequiredService<IReloj>(),
                // El plazo del catálogo es más amplio que el de producción para que un equipo cargado no lo venza con el catálogo sano.
                PlazosDeLaPortada.PorOmision with { Catalogo = TimeSpan.FromSeconds(5) }));
        });

    private sealed class RelojDeLaPortada : IReloj
    {
        public DateTimeOffset Ahora => DateTimeOffset.UtcNow;

        public DateOnly HoyEnLima => DateOnly.FromDateTime(Ahora.ToOffset(TimeSpan.FromHours(-5)).DateTime);
    }

    private static Obra ObraDelDominio() =>
        BabelHub.Ecommerce.Domain.Catalogo.Obra.Registrar(
            Guid.NewGuid(),
            new DatosDeObra("Libro impreso", "Autora", "Editorial Andina", "Narrativa"),
            new PortadaDeObra(ClaveEnAlmacen.Nueva(), TipoDeArchivo.Jpeg, HuellaDeArchivo.Desde(new byte[32])),
            [Edicion.Impresa(Guid.NewGuid(), Isbn.Crear("9780000000019"), Precio.Crear(40m))],
            DateTimeOffset.UtcNow).Valor;

    private static async Task Hasta(Func<bool> condicion)
    {
        var espera = Stopwatch.StartNew();
        while (!condicion() && espera.Elapsed < TimeSpan.FromSeconds(30))
        {
            await Task.Delay(10);
        }

        Assert.True(condicion());
    }

    [Theory]
    [Trait("Criterio", "AC-MUE-07")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Con_el_catalogo_caido_o_lento_responde_con_sus_textos_y_un_solo_aviso_con_reintento_y_al_sanar_vuelve_el_muestrario(bool lento)
    {
        var lecturas = new Lecturas { Caido = !lento, Colgado = lento };
        lecturas.Obras.Add(ObraDelDominio());
        var alertas = new Alertas { Detenido = true };
        await using var anfitrion = await IniciarReal(lecturas, new Inventario(), alertas, new Registro());

        var espera = Stopwatch.StartNew();
        var (respuesta, html) = await Portada(anfitrion);
        espera.Stop();

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        // Las dependencias colgadas no responden nunca: cualquier cota prueba que la portada no las espera; es amplia para un equipo cargado.
        Assert.True(espera.Elapsed < TimeSpan.FromSeconds(30), $"La portada tardó {espera.Elapsed}.");
        Assert.Contains("Cada libro abre", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/sorprendeme\"", html, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(html, "role=\"alert\""));
        Assert.Contains("No podemos mostrar los libros ahora.", html, StringComparison.Ordinal);
        Assert.Matches("<a[^>]*href=\"/\"[^>]*>[\\s\\S]*?Reintentar</a>", html);
        Assert.DoesNotContain("secreta", html, StringComparison.Ordinal);
        Assert.DoesNotContain("InvalidOperationException", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Libro impreso", html, StringComparison.Ordinal);
        Assert.Equal(0, Secciones().Count(html));

        lecturas.Caido = lecturas.Colgado = false;
        var (_, sano) = await Portada(anfitrion);

        Assert.Contains("Destacado: Libro impreso, de Autora", sano, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-MUE-17")]
    [Trait("Criterio", "AC-MUE-08")]
    public async Task Las_caidas_del_catalogo_y_del_inventario_quedan_registradas_como_tecnicas_sin_datos_internos()
    {
        var lecturas = new Lecturas { Caido = true };
        // Seis obras: así «Nuevos y destacados» tiene tarjetas que muestran la disponibilidad.
        lecturas.Obras.AddRange(Enumerable.Range(0, 6).Select(_ => ObraDelDominio()));
        var alertas = new Alertas();
        var registro = new Registro();
        await using var anfitrion = await IniciarReal(lecturas, new Inventario { Colgado = true }, alertas, registro);

        var (_, caido) = await Portada(anfitrion);
        await Portada(anfitrion);
        lecturas.Caido = false;
        var espera = Stopwatch.StartNew();
        var (_, sinInventario) = await Portada(anfitrion);
        espera.Stop();
        await Hasta(() => alertas.Motivos.Count == 2);

        // Las dependencias colgadas no responden nunca: cualquier cota prueba que la portada no las espera; es amplia para un equipo cargado.
        Assert.True(espera.Elapsed < TimeSpan.FromSeconds(30), $"La portada tardó {espera.Elapsed}.");
        Assert.Contains("No se puede confirmar", sinInventario, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("No podemos confirmar el stock de algunos títulos", sinInventario, StringComparison.Ordinal);
        Assert.DoesNotContain("secreta", caido + sinInventario, StringComparison.Ordinal);
        Assert.Equal(["portada-sin-catalogo", "portada-sin-disponibilidad"], alertas.Motivos.Order(StringComparer.Ordinal));
        var fallas = registro.Entradas.Where(e => e.Contains("portada", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Equal(2, fallas.Count);
        Assert.All(fallas, e => Assert.DoesNotContain("secreta", e, StringComparison.Ordinal));
    }
}
