using System.Net;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Web;

/// <summary>
/// La ficha del libro con pestañas de formato, estado por punto de color, «Disponible en N sucursales» y detalles plegados (web-ficha-ampliada T05 a T07; AC-FIC-07 a AC-FIC-10 y AC-FIC-12),
/// sobre el anfitrión web con un <see cref="IConsultaDeCatalogo"/> de prueba.
/// </summary>
public sealed partial class FichaConPestanasTests
{
    private static readonly Guid ObraId = Guid.Parse("11111111-2222-3333-4444-555555555510");
    private static readonly string Huella = new('b', 64);

    private sealed class CatalogoDePrueba(ResumenDeObra obra) : IConsultaDeCatalogo
    {
        public Task<Resultado<ObraAlAzar?>> ObtenerObraAlAzar(CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<Resultado<PaginaDeObras>> BuscarObras(BusquedaDeObras busqueda, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<Resultado<ResumenDeObra>> ObtenerObra(Guid obraId, CancellationToken cancelacion = default) => Task.FromResult(Resultado<ResumenDeObra>.Exito(obra));

        public Task<Resultado<IReadOnlyList<EdicionConsultada>>> ObtenerEdiciones(IReadOnlyCollection<Guid> edicionIds, CancellationToken cancelacion = default) => throw new NotSupportedException();
    }

    private sealed class ListaDePrueba : IListaDeSucursales
    {
        public Task<ListaDeSucursales?> Obtener(CancellationToken cancelacion = default) =>
            Task.FromResult<ListaDeSucursales?>(new ListaDeSucursales([new("AYA", "Ayacucho"), new("LIM", "Lima")], true));
    }

    private static DisponibilidadDeEdicion Disp(EstadoDeDisponibilidad estado, FrescuraDeLaDisponibilidad frescura = FrescuraDeLaDisponibilidad.Reciente, MotivoDeNoDisponibleDeEdicion? motivo = null, params DisponibilidadPorFuente[] fuentes) =>
        new(Guid.NewGuid(), estado, fuentes.Sum(f => f.Vendible), fuentes, frescura, DateTimeOffset.UtcNow, motivo);

    private static readonly DisponibilidadPorFuente[] ConStock = [new("LIM", "Lima", 5), new("AYA", "Ayacucho", 2)];

    private static EdicionDeObra Impresa(DisponibilidadDeEdicion d) => new(d.EdicionId, FormatoDeEdicion.Impresa, "9780000000019", 129.90m, d);

    private static EdicionDeObra Digital(DisponibilidadDeEdicion d) => new(d.EdicionId, FormatoDeEdicion.Digital, "9790000000018", 49m, d);

    private static ResumenDeObra Obra(params EdicionDeObra[] ediciones) =>
        new(ObraId, "Estructuras de datos", "Ana Quispe", "Editorial Andina", "Técnico", Huella, ediciones, "Una sinopsis breve.");

    private static async Task<string> Ficha(ResumenDeObra obra, string consulta = "")
    {
        await using var anfitrion = await AnfitrionWeb.Iniciar(servicios =>
        {
            servicios.AddSingleton<IConsultaDeCatalogo>(new CatalogoDePrueba(obra));
            servicios.AddSingleton<IListaDeSucursales>(new ListaDePrueba());
        });
        using var respuesta = await anfitrion.Cliente.GetAsync($"/catalogo/obras/{ObraId}{consulta}");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    [GeneratedRegex("<nav aria-label=\"Formato\".*?</nav>", RegexOptions.Singleline)]
    private static partial Regex Pestanas();

        /// <summary>El nombre accesible de una pestaña: su <c>aria-label</c>, que empieza por el rótulo visible (WCAG 2.5.3).</summary>
    private static string Nombre(string html, string formato)
    {
        var etiqueta = Regex.Match(Pestanas().Match(html).Value, "<(?:a|span)[^>]*data-bh-pestana=\"" + formato + "\"[^>]*>", RegexOptions.Singleline);
        Assert.True(etiqueta.Success, "No está la pestaña " + formato);
        var nombre = Regex.Match(etiqueta.Value, "aria-label=\"(?<n>[^\"]*)\"");
        Assert.True(nombre.Success, "La pestaña " + formato + " no tiene nombre accesible");
        return nombre.Groups["n"].Value;
    }

    [Fact]
    [Trait("Criterio", "AC-FIC-07")]
    public async Task Las_pestanas_de_formato_van_entre_las_migas_y_la_portada_con_la_actual_marcada_y_sin_boton_de_formato()
    {
        var html = await Ficha(Obra(Impresa(Disp(EstadoDeDisponibilidad.Disponible, fuentes: ConStock)), Digital(Disp(EstadoDeDisponibilidad.DisponibleAlInstante))));

        Assert.True(html.IndexOf("aria-label=\"Ruta de navegación\"", StringComparison.Ordinal) < html.IndexOf("aria-label=\"Formato\"", StringComparison.Ordinal));
        Assert.True(html.IndexOf("aria-label=\"Formato\"", StringComparison.Ordinal) < html.IndexOf("/portadas/", StringComparison.Ordinal));
        var pestanas = Pestanas().Match(html).Value;
        Assert.Matches("<span role=\"link\" aria-current=\"page\"[^>]*data-bh-pestana=\"impresa\"", pestanas);
        Assert.Matches("<a class=\"bh-pestana\" href=\"\\?edicion=digital\"[^>]*data-bh-pestana=\"digital\"", pestanas);
        Assert.DoesNotContain("aria-label=\"Edición\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(">Impreso</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain(">Digital</a>", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-FIC-07")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task La_pestana_de_una_edicion_inexistente_va_desactivada_sin_enlace_y_alcanzable_con_el_teclado(bool soloImpresa)
    {
        var obra = soloImpresa
            ? Obra(Impresa(Disp(EstadoDeDisponibilidad.Disponible, fuentes: ConStock)))
            : Obra(Digital(Disp(EstadoDeDisponibilidad.DisponibleAlInstante)));

        var pestanas = Pestanas().Match(await Ficha(obra)).Value;

        var ausente = soloImpresa ? "digital" : "impresa";
        Assert.Matches("<span role=\"link\" aria-disabled=\"true\" tabindex=\"0\"[^>]*data-bh-pestana=\"" + ausente + "\"", pestanas);
        Assert.DoesNotContain("?edicion=" + ausente, pestanas, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-FIC-08")]
    [InlineData(EstadoDeDisponibilidad.Disponible, FrescuraDeLaDisponibilidad.Reciente, "exito", "Con stock", "Libro físico, con stock")]
    [InlineData(EstadoDeDisponibilidad.Agotada, FrescuraDeLaDisponibilidad.Reciente, "error", "Sin stock", "Libro físico, sin stock")]
    [InlineData(EstadoDeDisponibilidad.Disponible, FrescuraDeLaDisponibilidad.PuedeEstarDesactualizada, "exito", "Con stock", "Libro físico, con stock")]
    [InlineData(EstadoDeDisponibilidad.NoSePuedeConfirmar, FrescuraDeLaDisponibilidad.NoSePuedeConfirmar, "aviso", "Sin confirmar", "Libro físico, sin confirmar")]
    public async Task El_punto_y_el_nombre_accesible_de_la_pestana_fisica_dicen_el_estado_de_la_impresa(EstadoDeDisponibilidad estado, FrescuraDeLaDisponibilidad frescura, string tono, string leyenda, string nombre)
    {
        var fuentes = estado == EstadoDeDisponibilidad.Disponible ? ConStock : [];
        var html = await Ficha(Obra(Impresa(Disp(estado, frescura, null, fuentes))));

        var pestanas = Pestanas().Match(html).Value;
        Assert.Contains($"bh-punto bh-punto-{tono}", pestanas, StringComparison.Ordinal);
        Assert.Contains($"<span class=\"bh-leyenda\" aria-hidden=\"true\">{leyenda}</span>", pestanas, StringComparison.Ordinal);
        Assert.Equal(nombre, Nombre(html, "impresa"));
        if (frescura == FrescuraDeLaDisponibilidad.PuedeEstarDesactualizada)
        {
            Assert.Contains("puede estar desactualizada", html, StringComparison.Ordinal);
        }
    }

    [Theory]
    [Trait("Criterio", "AC-FIC-08")]
    [InlineData(EstadoDeDisponibilidad.DisponibleAlInstante, null, "exito", "Se ofrece", "Libro digital, se ofrece")]
    [InlineData(EstadoDeDisponibilidad.NoSeOfrece, MotivoDeNoDisponibleDeEdicion.LicenciaVencida, "error", "No se ofrece", "Libro digital, no se ofrece")]
    [InlineData(EstadoDeDisponibilidad.NoSeOfrece, MotivoDeNoDisponibleDeEdicion.RetiradaDeLaVenta, "error", "No se ofrece", "Libro digital, no se ofrece")]
    public async Task El_punto_y_el_nombre_accesible_de_la_pestana_digital_dicen_si_se_ofrece(EstadoDeDisponibilidad estado, MotivoDeNoDisponibleDeEdicion? motivo, string tono, string leyenda, string nombre)
    {
        var html = await Ficha(Obra(Digital(Disp(estado, motivo: motivo))), "?edicion=digital");

        Assert.Contains($"bh-punto bh-punto-{tono}", Pestanas().Match(html).Value, StringComparison.Ordinal);
        Assert.Contains($"<span class=\"bh-leyenda\" aria-hidden=\"true\">{leyenda}</span>", html, StringComparison.Ordinal);
        Assert.Equal(nombre, Nombre(html, "digital"));
    }

    [Fact]
    [Trait("Criterio", "AC-FIC-08")]
    public async Task La_pestana_sin_edicion_va_en_rojo_con_su_nombre_y_la_otra_conserva_su_punto()
    {
        var html = await Ficha(Obra(Impresa(Disp(EstadoDeDisponibilidad.Disponible, fuentes: ConStock))), "?edicion=impresa");

        Assert.Equal("Libro digital, sin edición", Nombre(html, "digital"));
        Assert.Equal("Libro físico, con stock", Nombre(html, "impresa"));
        Assert.Contains("<span class=\"bh-leyenda\" aria-hidden=\"true\">Sin edición</span>", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-FIC-09")]
    public async Task La_ficha_dice_en_cuantas_sucursales_hay_stock_y_no_tiene_la_tabla_ni_su_enlace()
    {
        var tres = await Ficha(Obra(Impresa(Disp(EstadoDeDisponibilidad.Disponible, fuentes: [.. ConStock, new("CUS", "Cusco", 1)]))));
        var una = await Ficha(Obra(Impresa(Disp(EstadoDeDisponibilidad.Disponible, fuentes: [new("LIM", "Lima", 5), new("AYA", "Ayacucho", 0)]))));
        var agotada = await Ficha(Obra(Impresa(Disp(EstadoDeDisponibilidad.Agotada))));
        var sinConfirmar = await Ficha(Obra(Impresa(Disp(EstadoDeDisponibilidad.NoSePuedeConfirmar, FrescuraDeLaDisponibilidad.NoSePuedeConfirmar))));

        Assert.Contains("Disponible en 3 sucursales", tres, StringComparison.Ordinal);
        Assert.Contains("Disponible en 1 sucursal<", una, StringComparison.Ordinal);
        foreach (var html in new[] { tres, una, agotada, sinConfirmar })
        {
            Assert.DoesNotContain("Disponibilidad por sucursal", html, StringComparison.Ordinal);
            Assert.DoesNotContain("Ver disponibilidad por sucursal", html, StringComparison.Ordinal);
            Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("Disponible en", agotada, StringComparison.Ordinal);
        Assert.DoesNotContain("Disponible en", sinConfirmar, StringComparison.Ordinal);
        Assert.Contains("Lima — 5 disponibles", una, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-FIC-10")]
    [InlineData("", "física")]
    [InlineData("?edicion=digital", "digital")]
    public async Task Los_detalles_de_la_edicion_van_plegados_y_la_sinopsis_y_la_compra_quedan_a_la_vista(string consulta, string tipo)
    {
        var html = await Ficha(Obra(Impresa(Disp(EstadoDeDisponibilidad.Disponible, fuentes: ConStock)), Digital(Disp(EstadoDeDisponibilidad.DisponibleAlInstante))), consulta);

        var detalles = Regex.Match(html, "<details(?<a>[^>]*)>\\s*<summary[^>]*>Detalles de la edición " + tipo + "</summary>", RegexOptions.Singleline);
        Assert.True(detalles.Success);
        Assert.DoesNotContain("open", detalles.Groups["a"].Value, StringComparison.Ordinal);
        Assert.True(html.IndexOf("Sinopsis", StringComparison.Ordinal) < detalles.Index);
        Assert.True(html.IndexOf(tipo == "digital" ? "Comprar digital" : "Agregar impreso al carrito", StringComparison.Ordinal) < detalles.Index);
        Assert.Contains("Una sinopsis breve.", html, StringComparison.Ordinal);
        Assert.Contains("Formato", html[detalles.Index..], StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-FIC-12")]
    public async Task Una_impresa_agotada_muestra_su_aviso_y_el_boton_desactivado_sin_selector()
    {
        var html = await Ficha(Obra(Impresa(Disp(EstadoDeDisponibilidad.Agotada))));

        Assert.Contains("Impreso agotado en todas las sucursales", html, StringComparison.Ordinal);
        Assert.Matches("<button[^>]*\\sdisabled[^>]*>(?:(?!</button>).)*Agregar impreso al carrito", html.ReplaceLineEndings(" "));
        Assert.DoesNotContain("name=\"sucursal\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-FIC-12")]
    [InlineData(MotivoDeNoDisponibleDeEdicion.LicenciaVencida)]
    [InlineData(MotivoDeNoDisponibleDeEdicion.RetiradaDeLaVenta)]
    public async Task Una_digital_que_no_se_ofrece_muestra_su_motivo_sin_precio_ni_boton_de_comprar(MotivoDeNoDisponibleDeEdicion motivo)
    {
        var html = await Ficha(Obra(Digital(Disp(EstadoDeDisponibilidad.NoSeOfrece, motivo: motivo))));

        Assert.Contains(motivo == MotivoDeNoDisponibleDeEdicion.LicenciaVencida ? "venció" : "se retiró de la venta", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Comprar digital", html, StringComparison.Ordinal);
        Assert.DoesNotContain("S/ 49", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-FIC-12")]
    public async Task Una_digital_vigente_muestra_su_precio_disponible_al_instante_y_comprar()
    {
        var html = await Ficha(Obra(Digital(Disp(EstadoDeDisponibilidad.DisponibleAlInstante))), "?edicion=digital");

        Assert.Contains("S/", html, StringComparison.Ordinal);
        Assert.Contains("Disponible al instante en tu biblioteca", html, StringComparison.Ordinal);
        Assert.Contains("Comprar digital", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-FIC-07")]
    public async Task Un_valor_no_valido_de_la_edicion_no_se_refleja_ni_la_ficha_lleva_estilos_ni_manejadores_en_linea()
    {
        var html = await Ficha(Obra(Impresa(Disp(EstadoDeDisponibilidad.Disponible, fuentes: ConStock)), Digital(Disp(EstadoDeDisponibilidad.DisponibleAlInstante))), "?edicion=%3Cscript%3Ealert(1)%3C/script%3E");

        Assert.DoesNotContain("alert(1)", html, StringComparison.Ordinal);
        Assert.Matches("aria-current=\"page\"[^>]*data-bh-pestana=\"impresa\"", html);
        var ficha = html[html.IndexOf("aria-label=\"Formato\"", StringComparison.Ordinal)..];
        Assert.DoesNotMatch("\\sstyle=", ficha);
        Assert.DoesNotMatch("\\son[a-z]+=", ficha);
    }

    [Fact]
    [Trait("Criterio", "AC-FIC-11")]
    public async Task Cada_pestana_lleva_su_leyenda_de_texto_fuera_del_enlace_y_el_guion_la_descarta_con_escape()
    {
        var html = await Ficha(Obra(Impresa(Disp(EstadoDeDisponibilidad.Disponible, fuentes: ConStock))));

        // La leyenda es hermana del enlace (no entra en su nombre accesible), oculta para los lectores y con el texto del estado (FIC-14); la ocultan el CSS y bh.js.
        Assert.Matches("data-bh-pestana=\"impresa\"[^>]*>.*?</span>\\s*<span class=\"bh-leyenda\" aria-hidden=\"true\">Con stock</span>", Pestanas().Match(html).Value.ReplaceLineEndings(" "));
        Assert.Contains("<span class=\"bh-leyenda\" aria-hidden=\"true\">Sin edición</span>", html, StringComparison.Ordinal);
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (raiz is not null && !File.Exists(Path.Combine(raiz.FullName, "BabelHub.sln")))
        {
            raiz = raiz.Parent;
        }

        var guion = await File.ReadAllTextAsync(Path.Combine(raiz!.FullName, "src", "BabelHub.Ecommerce", "BabelHub.Ecommerce.Api", "wwwroot", "js", "bh.js"));
        Assert.Contains("evento.key !== 'Escape'", guion, StringComparison.Ordinal);
        Assert.Contains("bh-leyenda-oculta", guion, StringComparison.Ordinal);
    }
}
