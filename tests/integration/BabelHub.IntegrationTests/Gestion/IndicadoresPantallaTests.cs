using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.IntegrationTests.Web;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Gestion;

/// <summary>La pantalla y la descarga de los indicadores (ecommerce-indicadores T13; AC-KPI-01, AC-KPI-02, AC-KPI-14, AC-KPI-17, AC-KPI-22). Las cifras y el alcance son de la Aplicación; aquí, rutas, parámetros, cabeceras y lo que se pinta.</summary>
public sealed class IndicadoresPantallaTests
{
    private const string Admin = "/administracion/indicadores";
    private const string Sucursal = "/sucursal/ayacucho/indicadores";

    internal sealed class IndicadoresFalsos : IIndicadores
    {
        public List<ConsultaDeIndicadores> Consultas { get; } = [];

        public List<DescargaDeIndicadores> Descargas { get; } = [];

        public Func<ConsultaDeIndicadores, Resultado<IndicadoresEnPantalla>> Respuesta { get; set; } = c => Resultado<IndicadoresEnPantalla>.Exito(Muestra(c.SucursalDeLaPantalla is null && c.Sucursal is null));

        public Func<DescargaDeIndicadores, Resultado<ArchivoDeIndicadores>> Archivo { get; set; } = d =>
            Resultado<ArchivoDeIndicadores>.Exito(new ArchivoDeIndicadores($"{d.Grupo}-red-2026-10-30-2026-11-28.csv", Encoding.UTF8.GetBytes("﻿\"Periodo\",\"30 días\"\r\n")));

        public Task<Resultado<IndicadoresEnPantalla>> Consultar(ConsultaDeIndicadores consulta, CancellationToken cancelacion = default)
        {
            Consultas.Add(consulta);
            return Task.FromResult(Respuesta(consulta));
        }

        public Task<Resultado<ArchivoDeIndicadores>> Descargar(DescargaDeIndicadores descarga, CancellationToken cancelacion = default)
        {
            Descargas.Add(descarga);
            return Task.FromResult(Archivo(descarga));
        }
    }

    private static readonly SucursalEnPantalla Ayacucho = new("ayacucho", "Ayacucho");

    private static IndicadoresEnPantalla Muestra(bool red)
    {
        var fila = new FilaDeCifras(TipoDeFilaDeCifras.Sucursal, Ayacucho);
        var ventas = new VentasEnPantalla(
            red ? [new VentaEnPantalla(fila, FormatoDeCifras.Impreso, 3, 120m), new VentaEnPantalla(new FilaDeCifras(TipoDeFilaDeCifras.Digitales), FormatoDeCifras.Digital, 2, 40m)] : [new VentaEnPantalla(fila, FormatoDeCifras.Impreso, 3, 120m)],
            red ? 5 : 3,
            red ? 160m : 120m,
            red ? 10m : null,
            red ? [new TotalPorFormato(FormatoDeCifras.Impreso, 3, 120m), new TotalPorFormato(FormatoDeCifras.Digital, 2, 40m)] : [],
            false);
        return new IndicadoresEnPantalla(
            new PeriodoEnPantalla(30, new DateOnly(2026, 10, 30), new DateOnly(2026, 11, 28)),
            new DateTimeOffset(2026, 11, 28, 20, 5, 0, TimeSpan.Zero),
            red ? null : Ayacucho,
            red ? [new OpcionDeSucursal("ayacucho", "Ayacucho"), new OpcionDeSucursal("lima", "Lima")] : null,
            false,
            Muestras.Con(ventas),
            Muestras.Con(new PedidosPorEstadoEnPantalla([new PedidosEnEstadoEnPantalla(EstadoVisibleDelPedido.Entregado, 4)], 4, false)),
            Muestras.Con(new TitulosMasVendidosEnPantalla([new TituloMasVendidoEnPantalla(1, "Trilce", 3, 120m)], false)),
            Muestras.Con(new StockEnCifras([new StockDeSucursalEnPantalla(Ayacucho, new TotalesDeStock(20, 3, 17))], new TotalesDeStock(20, 3, 17))),
            Muestras.Con(new TrasladosEnCifras([new TrasladosEnEstadoEnPantalla(EstadoDeTrasladoDeGestion.Recibido, 2)], [new TrasladosDeSucursalEnCifras(Ayacucho, EstadoDeTrasladoDeGestion.Recibido, 1, 2)], false)),
            Muestras.Con(new ReembolsosEnCifras([new ReembolsosDeUnaFila(new FilaDeCifras(TipoDeFilaDeCifras.SinPedido), 1, 15m)], 1, 15m, red, false)));
    }

    private static Task<AnfitrionWeb> Iniciar(IndicadoresFalsos falsos, RolWeb rol) =>
        AnfitrionDeGestion.Iniciar(new PantallasFalsas(), rol, s => s.AddSingleton<IIndicadores>(falsos));

    [Fact]
    [Trait("Criterio", "AC-KPI-01")]
    public async Task LaAdministracion_VeLaRedConSusSeisGrupos_ElFiltroYSusDescargas()
    {
        var falsos = new IndicadoresFalsos();
        await using var anfitrion = await Iniciar(falsos, RolWeb.AdministradorCentral);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, Admin + "?periodo=90&sucursal=");
        var principal = AnfitrionDeGestion.Principal(html).Replace((char)0xA0, ' ');

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal(new ConsultaDeIndicadores(null, null, "90"), Assert.Single(falsos.Consultas));
        foreach (var texto in new[]
        {
            "Ventas", "Pedidos por estado", "Títulos más vendidos", "Stock", "Traslados", "Reembolsos", "Del 30/10/2026 al 28/11/2026", "Calculado el 28/11/2026 15:05",
            "S/ 160,00", "Costo de envío", "S/ 10,00", "Digitales", "Sin pedido", "Entregado", "Trilce", "Recibido", "sin descontar devoluciones", "no dependen del periodo", "pueden repetir",
        })
        {
            Assert.Contains(texto, principal, StringComparison.Ordinal);
        }

        Assert.Contains("<option value=\"lima\">Lima</option>", principal, StringComparison.Ordinal);
        foreach (var grupo in new[] { "ventas", "pedidos", "titulos", "stock", "traslados", "reembolsos" })
        {
            Assert.Contains($"href=\"{Admin}/descarga?grupo={grupo}&periodo=30\"", principal, StringComparison.Ordinal);
        }

        Assert.False(Regex.IsMatch(html, @"<script(?![^>]*\bsrc=)[^>]*>|\sstyle="), "sin guiones ni estilos en línea");
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-01")]
    public async Task ElEncargado_VeSoloSuSucursal_SinElegirNingunaNiEnvioNiDigitales()
    {
        var falsos = new IndicadoresFalsos();
        await using var anfitrion = await Iniciar(falsos, RolWeb.Encargado);

        var (estado, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, Sucursal);
        var principal = AnfitrionDeGestion.Principal(html).Replace((char)0xA0, ' ');

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal(new ConsultaDeIndicadores("ayacucho"), Assert.Single(falsos.Consultas));
        Assert.Contains("Indicadores · Ayacucho", principal, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"sucursal\"", principal, StringComparison.Ordinal);
        Assert.DoesNotContain("Costo de envío", principal, StringComparison.Ordinal);
        Assert.DoesNotContain("pueden repetir", principal, StringComparison.Ordinal);
        Assert.Contains($"href=\"{Sucursal}/descarga?grupo=ventas&periodo=30\"", principal, StringComparison.Ordinal);
        Assert.Contains("href=\"/sucursal/ayacucho/indicadores\"", html.Replace(principal, string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-19")]
    public async Task SinGuiones_LasCifrasVanEnTextoYTabla_ConBarrasSoloDeAdornoYNombresClaros()
    {
        await using var anfitrion = await Iniciar(new IndicadoresFalsos(), RolWeb.AdministradorCentral);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, Admin);
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Contains($"<form method=\"get\" action=\"{Admin}\"", principal, StringComparison.Ordinal);
        var barras = Regex.Matches(principal, "<svg class=\"bh-barra\"[^>]*>");
        Assert.NotEmpty(barras);
        Assert.All(barras, b => Assert.Contains("aria-hidden=\"true\"", b.Value, StringComparison.Ordinal));
        var tablas = Regex.Matches(principal, "<div class=\"bh-tabla\"[^>]*>");
        Assert.Equal(Regex.Matches(principal, "<table ").Count, tablas.Count);
        Assert.All(tablas, t => Assert.Matches("tabindex=\"0\" role=\"region\" aria-label=\"[^\"]+\"", t.Value));
        Assert.Contains("Descargar CSV<span class=\"sr-only\"> de Ventas</span>", principal, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-12")]
    public async Task UnGrupoNoDisponibleOLimitado_LoDiceSinCifrasNiDescarga_YLosDemasSeVen()
    {
        var falsos = new IndicadoresFalsos
        {
            Respuesta = _ => Resultado<IndicadoresEnPantalla>.Exito(Muestra(true) with
            {
                Stock = BloqueDePantalla<StockEnCifras>.NoDisponible(),
                Traslados = BloqueDePantalla<TrasladosEnCifras>.Limitado(25),
                FaltanNombresOSucursales = true,
            }),
        };
        await using var anfitrion = await Iniciar(falsos, RolWeb.AdministradorCentral);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, Admin);
        var principal = AnfitrionDeGestion.Principal(html).Replace((char)0xA0, ' ');

        Assert.Contains("Stock: no disponible", principal, StringComparison.Ordinal);
        Assert.Contains("25 segundos", principal, StringComparison.Ordinal);
        Assert.Contains("S/ 160,00", principal, StringComparison.Ordinal);
        Assert.Contains("lista de sucursales no respondió", principal, StringComparison.Ordinal);
        Assert.DoesNotContain("grupo=stock", principal, StringComparison.Ordinal);
        Assert.DoesNotContain("grupo=traslados", principal, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-13")]
    public async Task SinMovimiento_LoDiceConCeros()
    {
        var falsos = new IndicadoresFalsos
        {
            Respuesta = _ => Resultado<IndicadoresEnPantalla>.Exito(Muestra(false) with
            {
                Ventas = Muestras.Con(new VentasEnPantalla([], 0, 0m, null, [], true)),
                Titulos = Muestras.Con(new TitulosMasVendidosEnPantalla([], true)),
            }),
        };
        await using var anfitrion = await Iniciar(falsos, RolWeb.Encargado);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, Sucursal);

        Assert.Contains("Sin movimiento en el periodo", html, StringComparison.Ordinal);
        Assert.Contains("S/ 0,00", html.Replace((char)0xA0, ' '), StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-14")]
    [InlineData(RolWeb.AdministradorCentral, Admin + "/descarga?grupo=ventas&periodo=7&sucursal=lima", null, "lima")]
    [InlineData(RolWeb.Encargado, Sucursal + "/descarga?grupo=ventas&periodo=7", "ayacucho", null)]
    public async Task LaDescarga_EntregaElArchivoComoAdjunto_SinCacheNiAdivinarElTipo(RolWeb rol, string ruta, string? deLaPantalla, string? sucursal)
    {
        var falsos = new IndicadoresFalsos();
        await using var anfitrion = await Iniciar(falsos, rol);

        var (estado, texto, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal(new DescargaDeIndicadores(deLaPantalla, sucursal, "7", "ventas"), Assert.Single(falsos.Descargas));
        Assert.Equal("text/csv; charset=utf-8", respuesta.Content.Headers.ContentType!.ToString());
        Assert.Equal("attachment", respuesta.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Contains("ventas-red-2026-10-30-2026-11-28.csv", respuesta.Content.Headers.ContentDisposition.ToString(), StringComparison.Ordinal);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal("nosniff", respuesta.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("30 días", texto, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-17")]
    public async Task UnaDescargaQueElNavegadorDeclaraDeOtroSitio_SeRechazaSinCalcular()
    {
        var falsos = new IndicadoresFalsos();
        await using var anfitrion = await Iniciar(falsos, RolWeb.AdministradorCentral);
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, Admin + "/descarga?grupo=ventas");
        solicitud.Headers.TryAddWithoutValidation("Cookie", AnfitrionConSesion.Cookie(HostWeb.Gestion));
        solicitud.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "cross-site");

        using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Null(respuesta.Content.Headers.ContentDisposition);
        Assert.Empty(falsos.Descargas);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-22")]
    [InlineData(Admin + "?otro=1")]
    [InlineData(Admin + "?periodo=7&periodo=30")]
    [InlineData(Admin + "?grupo=ventas")]
    [InlineData(Admin + "/descarga?grupo=ventas&q=1")]
    [InlineData(Sucursal + "?sucursal=ayacucho")]
    [InlineData(Sucursal + "/descarga?grupo=ventas&sucursal=")]
    public async Task UnParametroDesconocidoORepetido_EsDatoInvalidoSinCalcular(string ruta)
    {
        var falsos = new IndicadoresFalsos();
        await using var anfitrion = await Iniciar(falsos, ruta.StartsWith("/administracion", StringComparison.Ordinal) ? RolWeb.AdministradorCentral : RolWeb.Encargado);

        var (estado, _, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Null(respuesta.Content.Headers.ContentDisposition);
        Assert.Empty(falsos.Consultas);
        Assert.Empty(falsos.Descargas);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-02")]
    [InlineData(Sucursal + "?sucursal=lima")]
    [InlineData(Sucursal + "?sucursal=ayacucho&sucursal=lima&otro=1")]
    [InlineData(Sucursal + "/descarga?grupo=ventas&sucursal=lima")]
    public async Task OtraSucursalPedidaPorLaConsulta_LaRechazaLaAplicacionYNoHayArchivo(string ruta)
    {
        var falsos = new IndicadoresFalsos { Respuesta = _ => Resultado<IndicadoresEnPantalla>.Fallo(new ErrorDeAplicacion(CategoriaDeError.Prohibido, "prohibido")) };
        await using var anfitrion = await Iniciar(falsos, RolWeb.Encargado);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Contains("No tienes acceso", html, StringComparison.Ordinal);
        Assert.Null(respuesta.Content.Headers.ContentDisposition);
        Assert.Equal(new ConsultaDeIndicadores("ayacucho", "lima"), Assert.Single(falsos.Consultas));
        Assert.Empty(falsos.Descargas);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-02")]
    public async Task UnaConsultaMalEscritaSobreUnaSucursalSinAlcance_EsAccesoDenegadoAntesQueDatoInvalido()
    {
        var falsos = new IndicadoresFalsos();
        var pantallas = new PantallasFalsas { Negado = new ErrorDeAplicacion(CategoriaDeError.Prohibido, "prohibido") };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, RolWeb.Encargado, s => s.AddSingleton<IIndicadores>(falsos));

        var (estado, _, _) = await AnfitrionDeGestion.Pedir(anfitrion, Sucursal + "?otro=1");

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Equal((PantallaDeGestion.Resumen, "ayacucho", (string?)null), Assert.Single(pantallas.Alcances));
        Assert.Empty(falsos.Consultas);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-12")]
    public async Task ReintentarYElAlcance_ConservanElPeriodoYLaSucursalElegida_AunSinLaListaDeSucursales()
    {
        var falsos = new IndicadoresFalsos
        {
            Respuesta = _ => Resultado<IndicadoresEnPantalla>.Exito(Muestra(false) with
            {
                Periodo = new PeriodoEnPantalla(90, new DateOnly(2026, 8, 31), new DateOnly(2026, 11, 28)),
                Sucursales = [new OpcionDeSucursal("lima", "Lima")],
                Stock = BloqueDePantalla<StockEnCifras>.NoDisponible(),
            }),
        };
        await using var anfitrion = await Iniciar(falsos, RolWeb.AdministradorCentral);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, Admin + "?periodo=90&sucursal=ayacucho");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Contains($"href=\"{Admin}?periodo=90&sucursal=ayacucho\"", principal, StringComparison.Ordinal);
        Assert.Contains("<option value=\"ayacucho\" selected>", principal, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-18")]
    [InlineData(CategoriaDeError.Validacion, HttpStatusCode.BadRequest, null)]
    [InlineData(CategoriaDeError.NoDisponible, HttpStatusCode.ServiceUnavailable, "no se generó ningún archivo")]
    [InlineData(CategoriaDeError.Limite, HttpStatusCode.TooManyRequests, null)]
    [InlineData(CategoriaDeError.Prohibido, HttpStatusCode.NotFound, "No tienes acceso")]
    public async Task UnaDescargaQueNoPuede_LoDiceSinEntregarArchivo(CategoriaDeError categoria, HttpStatusCode esperado, string? texto)
    {
        var campos = categoria == CategoriaDeError.Limite ? new[] { new ErrorDeCampo("esperaEnSegundos", "40") } : null;
        var falsos = new IndicadoresFalsos { Archivo = _ => Resultado<ArchivoDeIndicadores>.Fallo(new ErrorDeAplicacion(categoria, "indicadores", campos)) };
        await using var anfitrion = await Iniciar(falsos, RolWeb.AdministradorCentral);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, Admin + "/descarga?grupo=stock");

        Assert.Equal(esperado, estado);
        Assert.Null(respuesta.Content.Headers.ContentDisposition);
        if (texto is not null)
        {
            Assert.Contains(texto, html, StringComparison.Ordinal);
        }

        if (categoria == CategoriaDeError.Limite)
        {
            Assert.Equal("40", respuesta.Headers.GetValues("Retry-After").Single());
        }
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-02")]
    [InlineData(RolWeb.Encargado, Admin)]
    [InlineData(RolWeb.Encargado, Admin + "/descarga?grupo=ventas")]
    [InlineData(RolWeb.Cliente, Sucursal)]
    [InlineData(RolWeb.Logistica, Admin)]
    public async Task QuienNoVeElArea_NoRecibeCifras(RolWeb rol, string ruta)
    {
        var falsos = new IndicadoresFalsos();
        await using var anfitrion = await Iniciar(falsos, rol);

        var (estado, _, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta);

        Assert.Equal(HttpStatusCode.Forbidden, estado);
        Assert.Null(respuesta.Content.Headers.ContentDisposition);
        Assert.Empty(falsos.Consultas);
        Assert.Empty(falsos.Descargas);
    }
}
