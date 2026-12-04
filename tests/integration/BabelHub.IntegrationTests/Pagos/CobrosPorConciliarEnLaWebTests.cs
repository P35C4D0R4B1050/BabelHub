using System.Net;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.IntegrationTests.Pagos;

/// <summary>Un <c>ICobrosPorConciliar</c> que anota la llamada y responde lo que la prueba le pida.</summary>
public sealed class CobrosPorConciliarFalso : ICobrosPorConciliar
{
    public List<string> Llamadas { get; } = [];

    public Resultado<PaginaDeCobrosPorConciliar> Pagina { get; set; } = Resultado<PaginaDeCobrosPorConciliar>.Exito(new PaginaDeCobrosPorConciliar([], 1, 20, 0));

    public Resultado<Guid>? Cierre { get; set; }

    public Task<Resultado<PaginaDeCobrosPorConciliar>> Listar(int pagina, int tamano, CancellationToken cancelacion = default)
    {
        Llamadas.Add($"listar:{pagina}:{tamano}");
        return Task.FromResult(Pagina);
    }

    public Task<Resultado<Guid>> Cerrar(EntradaDeCerrarCobroPorConciliar entrada, CancellationToken cancelacion = default)
    {
        Llamadas.Add($"cerrar:{entrada.IntentoId:D}:{entrada.Motivo}");
        return Task.FromResult(Cierre ?? Resultado<Guid>.Exito(entrada.IntentoId));
    }

    public Resultado<Guid>? Reembolso { get; set; }

    public Task<Resultado<Guid>> Reembolsar(Guid intentoId, CancellationToken cancelacion = default)
    {
        Llamadas.Add($"reembolsar:{intentoId:D}");
        return Task.FromResult(Reembolso ?? Resultado<Guid>.Exito(intentoId));
    }
}

/// <summary>
/// La pantalla de cobros por conciliar de la administración (T64; PAG-67, AC-PAG-59): la lista sin datos personales ni la orden de la pasarela, el cierre con un motivo de la lista cerrada y el rechazo a quien no es de la administración central
/// (que decide Pagos: la Presentación solo traduce su respuesta).
/// </summary>
public sealed class CobrosPorConciliarEnLaWebTests
{
    private const string Ruta = "/administracion/cobros-por-conciliar";

    private static PaginaDeCobrosPorConciliar Pagina(int pagina, int tamano, int total, params CobroPorConciliarVista[] cobros) => new(cobros, pagina, tamano, total);

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task La_lista_muestra_la_compra_lo_cobrado_y_el_cierre_sin_datos_personales_ni_la_orden_de_la_pasarela()
    {
        await using var host = await PagosApiHost.Crear();
        var intento = Guid.NewGuid();
        var pedido = Guid.NewGuid();
        host.CobrosPorConciliar.Pagina = Resultado<PaginaDeCobrosPorConciliar>.Exito(Pagina(1, 20, 2,
            new CobroPorConciliarVista(intento, pedido, 150m, "PEN", DateTimeOffset.UtcNow),
            new CobroPorConciliarVista(Guid.NewGuid(), Guid.NewGuid(), 139.99m, "USD", DateTimeOffset.UtcNow)));

        using var respuesta = await host.Cliente.SendAsync(host.Pedir(Ruta, html: true));

        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal(["listar:1:20"], host.CobrosPorConciliar.Llamadas);
        Assert.Contains("<caption class=\"sr-only\">Cobros por conciliar de la plataforma</caption>", html, StringComparison.Ordinal);
        Assert.Contains(pedido.ToString("D"), html, StringComparison.Ordinal);
        Assert.Contains("S/", html, StringComparison.Ordinal);
        Assert.Contains("150,00", html, StringComparison.Ordinal);
        Assert.Contains("USD 139.99", html, StringComparison.Ordinal);
        Assert.Contains("Por conciliar", html, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">2 cobros por conciliar</p>", html, StringComparison.Ordinal);
        Assert.Contains($"action=\"{Ruta}/{intento:D}/cerrar\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"__RequestVerificationToken\"", html, StringComparison.Ordinal);
        foreach (var clave in new[] { "reembolsado", "reembolso-imposible", "conciliado-con-el-panel" })
        {
            Assert.Contains($"<option value=\"{clave}\">", html, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("ORD-", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/administracion/reembolsos\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Sin_cobros_por_conciliar_se_dice_con_el_estado_vacio_y_sin_tabla()
    {
        await using var host = await PagosApiHost.Crear();

        using var respuesta = await host.Cliente.SendAsync(host.Pedir(Ruta, html: true));

        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("No hay cobros por conciliar", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task La_paginacion_valida_llega_a_Pagos_y_el_enlace_siguiente_la_conserva()
    {
        await using var host = await PagosApiHost.Crear();
        host.CobrosPorConciliar.Pagina = Resultado<PaginaDeCobrosPorConciliar>.Exito(Pagina(2, 5, 14, new CobroPorConciliarVista(Guid.NewGuid(), Guid.NewGuid(), 150m, "PEN", DateTimeOffset.UtcNow)));

        using var conValores = await host.Cliente.SendAsync(host.Pedir(Ruta + "?pagina=2&tamano=5", html: true));
        using var sinValores = await host.Cliente.SendAsync(host.Pedir(Ruta, html: true));

        var html = WebUtility.HtmlDecode(await conValores.Content.ReadAsStringAsync());
        Assert.Equal(["listar:2:5", "listar:1:20"], host.CobrosPorConciliar.Llamadas);
        Assert.Contains($"href=\"{Ruta}?pagina=3&tamano=5\"", html, StringComparison.Ordinal);
        Assert.Contains($"href=\"{Ruta}?pagina=1&tamano=5\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-59")]
    [InlineData("?pagina=abc")]
    [InlineData("?tamano=-1")]
    [InlineData("?pagina=1&otro=2")]
    [InlineData("?cuentaId=1")]
    public async Task Una_paginacion_o_una_consulta_invalida_es_validacion_sin_llamar_a_Pagos(string consulta)
    {
        await using var host = await PagosApiHost.Crear();

        using var respuesta = await host.Cliente.SendAsync(host.Pedir(Ruta + consulta));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Empty(host.CobrosPorConciliar.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Reembolsar_un_cobro_llama_a_Pagos_sin_campos_y_vuelve_a_la_lista_y_la_lista_ofrece_el_boton()
    {
        await using var host = await PagosApiHost.Crear();
        var intento = Guid.NewGuid();
        host.CobrosPorConciliar.Pagina = Resultado<PaginaDeCobrosPorConciliar>.Exito(Pagina(1, 20, 1, new CobroPorConciliarVista(intento, Guid.NewGuid(), 150m, "PEN", DateTimeOffset.UtcNow)));

        using var lista = await host.Cliente.SendAsync(host.Pedir(Ruta, html: true));
        using var respuesta = await host.Enviar($"{Ruta}/{intento:D}/reembolsar", []);

        Assert.Contains($"action=\"{Ruta}/{intento:D}/reembolsar\"", WebUtility.HtmlDecode(await lista.Content.ReadAsStringAsync()), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.SeeOther, respuesta.StatusCode);
        Assert.Equal(Ruta, respuesta.Headers.Location?.OriginalString);
        Assert.Contains($"reembolsar:{intento:D}", host.CobrosPorConciliar.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-59")]
    [InlineData(CategoriaDeError.Conflicto, "reembolso-del-cobro-imposible", HttpStatusCode.Conflict)]
    [InlineData(CategoriaDeError.Prohibido, "prohibido", HttpStatusCode.Forbidden)]
    [InlineData(CategoriaDeError.NoDisponible, "servicio-no-disponible", HttpStatusCode.ServiceUnavailable)]
    public async Task Los_rechazos_de_Pagos_al_reembolsar_se_traducen_y_el_cobro_no_se_da_por_cerrado(CategoriaDeError categoria, string clave, HttpStatusCode esperado)
    {
        await using var host = await PagosApiHost.Crear();
        host.CobrosPorConciliar.Reembolso = Resultado<Guid>.Fallo(new ErrorDeAplicacion(categoria, clave));

        using var respuesta = await host.Enviar($"{Ruta}/{Guid.NewGuid():D}/reembolsar", []);

        Assert.Equal(esperado, respuesta.StatusCode);
        Assert.Null(respuesta.Headers.Location);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-59")]
    [InlineData(CategoriaDeError.Prohibido, "prohibido", HttpStatusCode.Forbidden)]
    [InlineData(CategoriaDeError.NoDisponible, "servicio-no-disponible", HttpStatusCode.ServiceUnavailable)]
    public async Task Si_Pagos_no_deja_ver_la_lista_se_explica_sin_mostrarla(CategoriaDeError categoria, string clave, HttpStatusCode esperado)
    {
        await using var host = await PagosApiHost.Crear();
        host.CobrosPorConciliar.Pagina = Resultado<PaginaDeCobrosPorConciliar>.Fallo(new ErrorDeAplicacion(categoria, clave));

        using var respuesta = await host.Cliente.SendAsync(host.Pedir(Ruta, html: true));

        var html = await respuesta.Content.ReadAsStringAsync();
        Assert.Equal(esperado, respuesta.StatusCode);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-59")]
    [InlineData("reembolsado", MotivoDeCierreDelCobro.Reembolsado)]
    [InlineData("reembolso-imposible", MotivoDeCierreDelCobro.ReembolsoImposible)]
    [InlineData("conciliado-con-el-panel", MotivoDeCierreDelCobro.ConciliadoConElPanel)]
    public async Task Cerrar_un_cobro_llama_a_Pagos_con_el_motivo_de_la_lista_cerrada_y_vuelve_a_la_lista(string clave, MotivoDeCierreDelCobro esperado)
    {
        await using var host = await PagosApiHost.Crear();
        var intento = Guid.NewGuid();

        using var respuesta = await host.Enviar($"{Ruta}/{intento:D}/cerrar", [new("motivo", clave)]);

        Assert.Equal(HttpStatusCode.SeeOther, respuesta.StatusCode);
        Assert.Equal(Ruta, respuesta.Headers.Location?.OriginalString);
        Assert.Equal([$"cerrar:{intento:D}:{esperado}"], host.CobrosPorConciliar.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-59")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("texto-libre")]
    [InlineData("Reembolsado")]
    [InlineData("0")]
    public async Task Un_motivo_ausente_o_fuera_de_la_lista_cerrada_es_validacion_sin_llamar_a_Pagos(string? motivo)
    {
        await using var host = await PagosApiHost.Crear();

        using var respuesta = await host.Enviar($"{Ruta}/{Guid.NewGuid():D}/cerrar", motivo is null ? [] : [new("motivo", motivo)]);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Empty(host.CobrosPorConciliar.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Un_campo_de_mas_en_el_cierre_es_validacion_sin_llamar_a_Pagos()
    {
        await using var host = await PagosApiHost.Crear();

        using var respuesta = await host.Enviar($"{Ruta}/{Guid.NewGuid():D}/cerrar", [new("motivo", "reembolsado"), new("importe", "1")]);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Empty(host.CobrosPorConciliar.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-59")]
    [InlineData(CategoriaDeError.Prohibido, "prohibido", HttpStatusCode.Forbidden)]
    [InlineData(CategoriaDeError.Conflicto, "cobro-no-por-conciliar", HttpStatusCode.Conflict)]
    [InlineData(CategoriaDeError.NoEncontrado, "no-encontrado", HttpStatusCode.NotFound)]
    public async Task Los_rechazos_de_Pagos_al_cerrar_se_traducen_y_no_vuelven_a_la_lista(CategoriaDeError categoria, string clave, HttpStatusCode esperado)
    {
        await using var host = await PagosApiHost.Crear();
        host.CobrosPorConciliar.Cierre = Resultado<Guid>.Fallo(new ErrorDeAplicacion(categoria, clave));

        using var respuesta = await host.Enviar($"{Ruta}/{Guid.NewGuid():D}/cerrar", [new("motivo", "reembolsado")]);

        Assert.Equal(esperado, respuesta.StatusCode);
        Assert.Null(respuesta.Headers.Location);
        Assert.Single(host.CobrosPorConciliar.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Sin_token_antifalsificacion_no_se_llega_a_Pagos()
    {
        await using var host = await PagosApiHost.Crear();

        using var sinToken = await host.Enviar($"{Ruta}/{Guid.NewGuid():D}/cerrar", [new("motivo", "reembolsado")], conToken: false);

        Assert.NotEqual(HttpStatusCode.SeeOther, sinToken.StatusCode);
        Assert.Empty(host.CobrosPorConciliar.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Un_identificador_que_no_es_guid_no_llega_a_Pagos()
    {
        await using var host = await PagosApiHost.Crear();

        using var respuesta = await host.Enviar($"{Ruta}/xyz/cerrar", [new("motivo", "reembolsado")]);

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Empty(host.CobrosPorConciliar.Llamadas);
    }
}
