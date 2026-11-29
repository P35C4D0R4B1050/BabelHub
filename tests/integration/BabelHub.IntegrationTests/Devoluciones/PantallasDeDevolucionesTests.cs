using System.Net;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Devoluciones;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.IntegrationTests.Web;
using BabelHub.Shared.Errores;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Devoluciones;

/// <summary>
/// Las pantallas de Devoluciones con las vistas reales y la sesión web real (T26, T27, T28; AC-DEV-01, AC-DEV-04, AC-DEV-06, AC-DEV-07, AC-DEV-12, AC-DEV-20, AC-DEV-23, AC-DEV-24, AC-DEV-30, AC-DEV-31): el estado de cada línea con texto e icono, las acciones que
/// permite el estado, el reembolso pendiente, los estados estándar y que el motivo y el texto de la persona <b>se muestren siempre codificados</b> (un <c>&lt;script&gt;</c> sembrado no llega al HTML). Los contratos de la Aplicación son dobles.
/// </summary>
public sealed class PantallasDeDevolucionesTests
{
    private const string Sembrado = "<script>alert(1)</script>";

    private static readonly Guid Devolucion = DevolucionesFalsas.DevolucionId;
    private static readonly Guid Pedido = Guid.Parse("a1000000-0000-0000-0000-000000000001");

    private static DevolucionVista Vista(
        TipoDeLaDevolucion tipo = TipoDeLaDevolucion.Impreso,
        OrigenDeLaDevolucion origen = OrigenDeLaDevolucion.Solicitud,
        EstadoDeLaLineaDeDevolucion estado = EstadoDeLaLineaDeDevolucion.Solicitada,
        bool pendiente = false,
        bool redactada = false) =>
        new(
            Devolucion,
            Pedido,
            tipo,
            origen,
            tipo == TipoDeLaDevolucion.Impreso ? "lima-central" : null,
            new TextoLibre(redactada ? TextoLibre.Redactado : "Motivo " + Sembrado),
            origen == OrigenDeLaDevolucion.Reporte ? new TextoLibre("Texto " + Sembrado) : null,
            redactada,
            new DateTimeOffset(2026, 11, 20, 15, 0, 0, TimeSpan.Zero),
            [new LineaDeDevolucionVista(Guid.NewGuid(), Guid.NewGuid(), 2, 85.50m, estado, new DateTimeOffset(2026, 11, 20, 16, 0, 0, TimeSpan.Zero), pendiente)]);

    private static Resultado<PaginaDeDevoluciones> Pagina(params DevolucionVista[] devoluciones) => Resultado<PaginaDeDevoluciones>.Exito(new PaginaDeDevoluciones(devoluciones, 1, 20, devoluciones.Length));

    private static Task<AnfitrionWeb> Iniciar(RolWeb rol, HostWeb host, DevolucionesFalsas falso, DenegacionesDePrueba? denegaciones = null) =>
        AnfitrionConSesion.Iniciar(
            new SesionesWebDePrueba().ConSesionValida(rol, rol == RolWeb.Cliente ? null : Guid.NewGuid()),
            host,
            servicios: s =>
            {
                s.AddSingleton<IDevolucionesDelCliente>(falso);
                s.AddSingleton<IGestionDeDevoluciones>(falso);
                if (denegaciones is not null)
                {
                    s.AddSingleton<IDenegacionDeAcceso>(denegaciones);
                    s.AgregarRegistroDeDenegaciones();
                }
            });

    private static async Task<(HttpStatusCode Estado, string Html)> Pedir(AnfitrionWeb anfitrion, string ruta, HostWeb host)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
        solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        solicitud.Headers.TryAddWithoutValidation("Cookie", AnfitrionConSesion.Cookie(host));
        using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);
        return (respuesta.StatusCode, await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("Criterio", "AC-DEV-20")]
    public async Task Mis_devoluciones_pinta_cada_linea_con_su_estado_en_texto_e_icono_y_el_reembolso_pendiente()
    {
        var falso = new DevolucionesFalsas { Lista = Pagina(Vista(estado: EstadoDeLaLineaDeDevolucion.Recibida, pendiente: true), Vista(TipoDeLaDevolucion.Digital, estado: EstadoDeLaLineaDeDevolucion.Reembolsada)) };
        await using var anfitrion = await Iniciar(RolWeb.Cliente, HostWeb.Tienda, falso);

        var (estado, html) = await Pedir(anfitrion, "/cuenta/devoluciones", HostWeb.Tienda);

        Assert.Equal(HttpStatusCode.OK, estado);
        foreach (var texto in new[] { "Mis devoluciones", "Recibida", "Reembolsada", "reembolso pendiente", "Libro impreso", "Libro digital", "2 devoluciones" })
        {
            Assert.Contains(texto, html, StringComparison.Ordinal);
        }

        Assert.Equal(["listar-mias"], falso.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-DEV-31")]
    public async Task El_detalle_muestra_el_motivo_y_el_texto_codificados_nunca_como_marcado()
    {
        var falso = new DevolucionesFalsas { Respuesta = Resultado<DevolucionVista>.Exito(Vista(TipoDeLaDevolucion.Digital, OrigenDeLaDevolucion.Reporte)) };
        await using var anfitrion = await Iniciar(RolWeb.Cliente, HostWeb.Tienda, falso);

        var (estado, html) = await Pedir(anfitrion, $"/cuenta/devoluciones/{Devolucion:D}", HostWeb.Tienda);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.DoesNotContain(Sembrado, html, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html, StringComparison.Ordinal);
        Assert.Contains("reporte de archivo defectuoso", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-DEV-27")]
    public async Task Una_devolucion_redactada_no_muestra_el_texto_y_explica_por_que()
    {
        var falso = new DevolucionesFalsas { Respuesta = Resultado<DevolucionVista>.Exito(Vista(redactada: true)) };
        await using var anfitrion = await Iniciar(RolWeb.Cliente, HostWeb.Tienda, falso);

        var (_, html) = await Pedir(anfitrion, $"/cuenta/devoluciones/{Devolucion:D}", HostWeb.Tienda);

        Assert.Contains("se eliminó por la política de privacidad", html, StringComparison.Ordinal);
        Assert.DoesNotContain(TextoLibre.Redactado, html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-DEV-20")]
    [InlineData(CategoriaDeError.NoDisponible, "servicio-no-disponible", HttpStatusCode.ServiceUnavailable)]
    [InlineData(CategoriaDeError.NoEncontrado, "no-encontrado", HttpStatusCode.NotFound)]
    [InlineData(CategoriaDeError.Limite, "limite-excedido", HttpStatusCode.TooManyRequests)]
    public async Task Los_fallos_de_la_lista_se_pintan_como_estado_estandar_con_el_codigo_del_modulo(CategoriaDeError categoria, string clave, HttpStatusCode codigo)
    {
        var falso = new DevolucionesFalsas { Lista = Resultado<PaginaDeDevoluciones>.Fallo(new ErrorDeAplicacion(categoria, clave, categoria == CategoriaDeError.Limite ? [new ErrorDeCampo("espera-en-segundos", "30")] : [])) };
        await using var anfitrion = await Iniciar(RolWeb.Cliente, HostWeb.Tienda, falso);

        var (estado, html) = await Pedir(anfitrion, "/cuenta/devoluciones", HostWeb.Tienda);

        Assert.Equal(codigo, estado);
        Assert.DoesNotContain("<script>alert", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-DEV-07")]
    public async Task La_sucursal_ofrece_aprobar_y_rechazar_una_solicitada_y_confirmar_la_recepcion_una_aprobada_con_su_token()
    {
        var solicitada = new DevolucionesFalsas { Respuesta = Resultado<DevolucionVista>.Exito(Vista()) };
        await using var primero = await Iniciar(RolWeb.Encargado, HostWeb.Gestion, solicitada);
        var (_, htmlSolicitada) = await Pedir(primero, $"/sucursal/lima-central/devoluciones/{Devolucion:D}", HostWeb.Gestion);

        var aprobada = new DevolucionesFalsas { Respuesta = Resultado<DevolucionVista>.Exito(Vista(estado: EstadoDeLaLineaDeDevolucion.Aprobada)) };
        await using var segundo = await Iniciar(RolWeb.Encargado, HostWeb.Gestion, aprobada);
        var (_, htmlAprobada) = await Pedir(segundo, $"/sucursal/lima-central/devoluciones/{Devolucion:D}", HostWeb.Gestion);

        Assert.Contains($"action=\"/sucursal/lima-central/devoluciones/{Devolucion:D}/aprobar\"", htmlSolicitada, StringComparison.Ordinal);
        Assert.Contains($"action=\"/sucursal/lima-central/devoluciones/{Devolucion:D}/rechazar\"", htmlSolicitada, StringComparison.Ordinal);
        Assert.DoesNotContain("/recibir", htmlSolicitada, StringComparison.Ordinal);
        Assert.Contains($"action=\"/sucursal/lima-central/devoluciones/{Devolucion:D}/recibir\"", htmlAprobada, StringComparison.Ordinal);
        Assert.Contains("name=\"__RequestVerificationToken\"", htmlSolicitada, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-DEV-30")]
    public async Task Un_encargado_de_otra_sucursal_ve_el_rechazo_sin_permiso_y_no_se_pinta_nada_de_la_devolucion()
    {
        var falso = new DevolucionesFalsas { Respuesta = Resultado<DevolucionVista>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoEncontrado, "no-encontrado")) };
        await using var anfitrion = await Iniciar(RolWeb.Encargado, HostWeb.Gestion, falso);

        var (estado, html) = await Pedir(anfitrion, $"/sucursal/arequipa/devoluciones/{Devolucion:D}", HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.DoesNotContain(Sembrado, html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-DEV-23")]
    public async Task La_administracion_decide_un_reporte_y_no_ve_las_acciones_de_un_impreso_en_un_reporte()
    {
        var falso = new DevolucionesFalsas { Respuesta = Resultado<DevolucionVista>.Exito(Vista(TipoDeLaDevolucion.Digital, OrigenDeLaDevolucion.Reporte)) };
        await using var anfitrion = await Iniciar(RolWeb.AdministradorCentral, HostWeb.Gestion, falso);

        var (_, html) = await Pedir(anfitrion, $"/administracion/devoluciones/{Devolucion:D}", HostWeb.Gestion);

        Assert.Contains($"action=\"/administracion/devoluciones/{Devolucion:D}/aprobar-reporte\"", html, StringComparison.Ordinal);
        Assert.Contains($"action=\"/administracion/devoluciones/{Devolucion:D}/rechazar-reporte\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain($"/devoluciones/{Devolucion:D}/aprobar\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-DEV-24")]
    public async Task La_administracion_lista_todas_y_los_reportes_con_su_filtro_y_el_reembolso_pendiente()
    {
        var falso = new DevolucionesFalsas { Lista = Pagina(Vista(estado: EstadoDeLaLineaDeDevolucion.Aprobada, pendiente: true)) };
        await using var anfitrion = await Iniciar(RolWeb.AdministradorCentral, HostWeb.Gestion, falso);

        var (_, todas) = await Pedir(anfitrion, "/administracion/devoluciones?tipo=impreso", HostWeb.Gestion);
        var consultaDeTodas = falso.UltimaConsultaDeLaAdministracion!;
        var (_, reportes) = await Pedir(anfitrion, "/administracion/devoluciones/reportes", HostWeb.Gestion);

        Assert.Equal(TipoDeLaDevolucion.Impreso, consultaDeTodas.Tipo);
        Assert.False(consultaDeTodas.SoloReportes);
        Assert.True(falso.UltimaConsultaDeLaAdministracion!.SoloReportes);
        Assert.Contains("reembolso pendiente", todas, StringComparison.Ordinal);
        Assert.Contains("Reportes de archivos defectuosos", reportes, StringComparison.Ordinal);
    }

    // ---------- Los buscadores de la administración (web-busqueda-en-listas T20) ----------

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-05")]
    public async Task Las_devoluciones_de_la_administracion_buscan_por_texto_y_tipo_a_la_vez_y_la_paginacion_los_conserva()
    {
        var falso = new DevolucionesFalsas { Lista = Resultado<PaginaDeDevoluciones>.Exito(new PaginaDeDevoluciones([Vista()], 2, 20, 45)) };
        await using var anfitrion = await Iniciar(RolWeb.AdministradorCentral, HostWeb.Gestion, falso);

        var (estado, cuerpo) = await Pedir(anfitrion, "/administracion/devoluciones?q=A1B2&tipo=digital&pagina=2", HostWeb.Gestion);
        var html = WebUtility.HtmlDecode(cuerpo);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal(new ListarDevolucionesDeLaAdministracionEntrada(TipoDeLaDevolucion.Digital, false, 2, 20, "A1B2"), falso.UltimaConsultaDeLaAdministracion);
        Assert.Contains("<form method=\"get\" action=\"/administracion/devoluciones\" role=\"search\"", html, StringComparison.Ordinal);
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=devoluciones-y-reportes\"", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"digital\" selected>", html, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">45 devoluciones</p>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/administracion/devoluciones?q=A1B2&tipo=digital&pagina=3\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-06")]
    public async Task Los_reportes_se_buscan_por_texto_sin_filtro_por_tipo_y_sin_coincidencias_se_dice_aparte()
    {
        var falso = new DevolucionesFalsas { Lista = Pagina() };
        await using var anfitrion = await Iniciar(RolWeb.AdministradorCentral, HostWeb.Gestion, falso);

        var (_, vacia) = await Pedir(anfitrion, "/administracion/devoluciones/reportes", HostWeb.Gestion);
        var (_, cuerpo) = await Pedir(anfitrion, "/administracion/devoluciones/reportes?q=zzz", HostWeb.Gestion);
        var buscada = WebUtility.HtmlDecode(cuerpo);

        Assert.Equal(new ListarDevolucionesDeLaAdministracionEntrada(TipoDeLaDevolucion.Digital, true, 1, 20, "zzz"), falso.UltimaConsultaDeLaAdministracion);
        Assert.DoesNotContain("Sin coincidencias", WebUtility.HtmlDecode(vacia), StringComparison.Ordinal);
        Assert.Contains("Sin coincidencias", buscada, StringComparison.Ordinal);
        Assert.Contains("href=\"/administracion/devoluciones/reportes\"", buscada, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"tipo\"", buscada, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData("tipo=valor-rechazado", "tipo", "no existe en esta lista")]
    [InlineData("q=valor-rechazado", "texto", "demasiado largo")]
    public async Task Una_busqueda_de_la_administracion_que_no_se_hace_se_explica_sin_repetir_el_valor(string consulta, string campo, string explicacion)
    {
        var rechazo = RechazosDeBusqueda.Campo(campo, campo == "texto" ? ConstructorDeValidacion.DemasiadoLargo : ConstructorDeValidacion.FormatoInvalido);
        var falso = new DevolucionesFalsas { Lista = Resultado<PaginaDeDevoluciones>.Fallo(rechazo) };
        await using var anfitrion = await Iniciar(RolWeb.AdministradorCentral, HostWeb.Gestion, falso);

        var (estado, cuerpo) = await Pedir(anfitrion, "/administracion/devoluciones?" + consulta, HostWeb.Gestion);
        var html = WebUtility.HtmlDecode(cuerpo);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Contains(explicacion, html, StringComparison.Ordinal);
        Assert.DoesNotContain("valor-rechazado", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-17")]
    public async Task Si_la_busqueda_de_la_administracion_no_se_puede_hacer_es_servicio_no_disponible()
    {
        var falso = new DevolucionesFalsas { Lista = Resultado<PaginaDeDevoluciones>.Fallo(RechazosDeBusqueda.ServicioNoDisponible()) };
        await using var anfitrion = await Iniciar(RolWeb.AdministradorCentral, HostWeb.Gestion, falso);

        var (estado, cuerpo) = await Pedir(anfitrion, "/administracion/devoluciones?q=soledad", HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, estado);
        Assert.DoesNotContain("Sin coincidencias", WebUtility.HtmlDecode(cuerpo), StringComparison.Ordinal);
    }

    // ---------- El buscador de las devoluciones de la sucursal (web-busqueda-en-listas T19) ----------

    private const string DeLaSucursal = "/sucursal/lima-central/devoluciones";

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-05")]
    public async Task Las_devoluciones_de_la_sucursal_buscan_por_texto_y_tipo_a_la_vez_y_la_paginacion_los_conserva()
    {
        var falso = new DevolucionesFalsas { Lista = Resultado<PaginaDeDevoluciones>.Exito(new PaginaDeDevoluciones([Vista()], 2, 20, 45)) };
        await using var anfitrion = await Iniciar(RolWeb.Encargado, HostWeb.Gestion, falso);

        var (estado, cuerpo) = await Pedir(anfitrion, DeLaSucursal + "?q=A1B2&tipo=impreso&pagina=2", HostWeb.Gestion);
        var html = WebUtility.HtmlDecode(cuerpo);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal(new ListarDevolucionesEntrada(2, 20, "A1B2", TipoDeLaDevolucion.Impreso), falso.UltimaConsulta);
        Assert.Equal(["listar-sucursal:lima-central"], falso.Llamadas);
        Assert.Contains($"<form method=\"get\" action=\"{DeLaSucursal}\" role=\"search\"", html, StringComparison.Ordinal);
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=devoluciones-de-la-sucursal&sucursal=lima-central\"", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"impreso\" selected>", html, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">45 devoluciones</p>", html, StringComparison.Ordinal);
        Assert.Contains($"href=\"{DeLaSucursal}?q=A1B2&tipo=impreso\"", html, StringComparison.Ordinal);
        Assert.Contains($"href=\"{DeLaSucursal}?q=A1B2&tipo=impreso&pagina=3\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-06")]
    public async Task Sin_coincidencias_en_la_sucursal_no_es_lo_mismo_que_no_tener_devoluciones()
    {
        var falso = new DevolucionesFalsas { Lista = Pagina() };
        await using var anfitrion = await Iniciar(RolWeb.Encargado, HostWeb.Gestion, falso);

        var (_, vacia) = await Pedir(anfitrion, DeLaSucursal, HostWeb.Gestion);
        var (_, buscada) = await Pedir(anfitrion, DeLaSucursal + "?q=zzz", HostWeb.Gestion);

        Assert.DoesNotContain("Sin coincidencias", WebUtility.HtmlDecode(vacia), StringComparison.Ordinal);
        Assert.Contains("Sin coincidencias", WebUtility.HtmlDecode(buscada), StringComparison.Ordinal);
        Assert.Contains("Quitar la búsqueda y los filtros", WebUtility.HtmlDecode(buscada), StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData("tipo=valor-rechazado", "tipo", "no existe en esta lista")]
    [InlineData("q=valor-rechazado", "texto", "demasiado largo")]
    public async Task Una_busqueda_de_la_sucursal_que_no_se_hace_se_explica_sin_repetir_el_valor(string consulta, string campo, string explicacion)
    {
        var rechazo = RechazosDeBusqueda.Campo(campo, campo == "texto" ? ConstructorDeValidacion.DemasiadoLargo : ConstructorDeValidacion.FormatoInvalido);
        var falso = new DevolucionesFalsas { Lista = Resultado<PaginaDeDevoluciones>.Fallo(rechazo) };
        await using var anfitrion = await Iniciar(RolWeb.Encargado, HostWeb.Gestion, falso);

        var (estado, cuerpo) = await Pedir(anfitrion, DeLaSucursal + "?" + consulta, HostWeb.Gestion);
        var html = WebUtility.HtmlDecode(cuerpo);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Contains(explicacion, html, StringComparison.Ordinal);
        Assert.Contains("role=\"search\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("valor-rechazado", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-17")]
    public async Task Si_la_busqueda_de_la_sucursal_no_se_puede_hacer_es_servicio_no_disponible()
    {
        var falso = new DevolucionesFalsas { Lista = Resultado<PaginaDeDevoluciones>.Fallo(RechazosDeBusqueda.ServicioNoDisponible()) };
        await using var anfitrion = await Iniciar(RolWeb.Encargado, HostWeb.Gestion, falso);

        var (estado, cuerpo) = await Pedir(anfitrion, DeLaSucursal + "?q=trilce", HostWeb.Gestion);
        var html = WebUtility.HtmlDecode(cuerpo);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, estado);
        Assert.DoesNotContain("Sin coincidencias", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-24")]
    [InlineData("sucursal=cusco")]
    [InlineData("sucursal=cusco&tipo=valor-rechazado")]
    [InlineData("sucursal=cusco&pagina=0")]
    public async Task Una_sucursal_forzada_se_pregunta_a_la_Aplicacion_con_ella_y_no_da_datos(string consulta)
    {
        var falso = new DevolucionesFalsas { Lista = Resultado<PaginaDeDevoluciones>.Fallo(new ErrorDeAplicacion(CategoriaDeError.Prohibido, "prohibido")) };
        await using var anfitrion = await Iniciar(RolWeb.Encargado, HostWeb.Gestion, falso);

        var (estado, html) = await Pedir(anfitrion, DeLaSucursal + "?" + consulta, HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.Forbidden, estado);
        Assert.Equal(["listar-sucursal:cusco"], falso.Llamadas);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    // ---------- El buscador de Mis devoluciones (web-busqueda-en-listas T18) ----------

    [Trait("Criterio", "AC-BUS-18")]
    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-05")]
    [Trait("Criterio", "AC-BUS-26")]
    public async Task Mis_devoluciones_busca_por_texto_y_tipo_a_la_vez_conserva_ambos_al_paginar_y_no_se_guarda()
    {
        var falso = new DevolucionesFalsas { Lista = Resultado<PaginaDeDevoluciones>.Exito(new PaginaDeDevoluciones([Vista()], 2, 20, 45)) };
        await using var anfitrion = await Iniciar(RolWeb.Cliente, HostWeb.Tienda, falso);

        using var solicitud = new HttpRequestMessage(HttpMethod.Get, "/cuenta/devoluciones?q=A1B2&tipo=impreso&pagina=2");
        solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        solicitud.Headers.TryAddWithoutValidation("Cookie", AnfitrionConSesion.Cookie(HostWeb.Tienda));
        using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        Assert.Equal(new ListarDevolucionesEntrada(2, 20, "A1B2", TipoDeLaDevolucion.Impreso), falso.UltimaConsulta);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Contains("<form method=\"get\" action=\"/cuenta/devoluciones\" role=\"search\"", html, StringComparison.Ordinal);
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=mis-devoluciones\"", html, StringComparison.Ordinal);
        Assert.Contains("value=\"A1B2\"", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"impreso\" selected>", html, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">45 devoluciones</p>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/cuenta/devoluciones?q=A1B2&tipo=impreso\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/cuenta/devoluciones?q=A1B2&tipo=impreso&pagina=3\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    public async Task El_tipo_digital_tambien_llega_a_la_Aplicacion()
    {
        var falso = new DevolucionesFalsas();
        await using var anfitrion = await Iniciar(RolWeb.Cliente, HostWeb.Tienda, falso);

        await Pedir(anfitrion, "/cuenta/devoluciones?q=&tipo=digital", HostWeb.Tienda);

        Assert.Equal(new ListarDevolucionesEntrada(1, 20, null, TipoDeLaDevolucion.Digital), falso.UltimaConsulta);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-06")]
    public async Task Sin_coincidencias_en_Mis_devoluciones_no_es_lo_mismo_que_no_tener_devoluciones()
    {
        await using var anfitrion = await Iniciar(RolWeb.Cliente, HostWeb.Tienda, new DevolucionesFalsas());

        var (_, buscado) = await Pedir(anfitrion, "/cuenta/devoluciones?q=zzz", HostWeb.Tienda);
        var (_, vacio) = await Pedir(anfitrion, "/cuenta/devoluciones", HostWeb.Tienda);

        Assert.Contains("Sin coincidencias", WebUtility.HtmlDecode(buscado), StringComparison.Ordinal);
        Assert.Matches(@"href=""/cuenta/devoluciones""[^>]*>\s*Quitar la búsqueda y los filtros", WebUtility.HtmlDecode(buscado));
        Assert.Contains("Aún no hay devoluciones", WebUtility.HtmlDecode(vacio), StringComparison.Ordinal);
        Assert.DoesNotContain("Sin coincidencias", WebUtility.HtmlDecode(vacio), StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData("tipo=valor-rechazado", "no existe en esta lista", false)]
    [InlineData("q=valor-rechazado", "demasiado largo", true)]
    public async Task Una_busqueda_de_devoluciones_que_no_se_hace_se_explica_sin_repetir_el_valor(string consulta, string explicacion, bool laRechazaLaAplicacion)
    {
        var falso = new DevolucionesFalsas();
        if (laRechazaLaAplicacion)
        {
            falso.Lista = Resultado<PaginaDeDevoluciones>.Fallo(RechazosDeBusqueda.Campo("texto", ConstructorDeValidacion.DemasiadoLargo));
        }

        await using var anfitrion = await Iniciar(RolWeb.Cliente, HostWeb.Tienda, falso);

        var (estado, cuerpo) = await Pedir(anfitrion, "/cuenta/devoluciones?" + consulta, HostWeb.Tienda);
        var html = WebUtility.HtmlDecode(cuerpo);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Contains(explicacion, html, StringComparison.Ordinal);
        Assert.Contains("role=\"search\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("valor-rechazado", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
        Assert.Equal(laRechazaLaAplicacion ? 1 : 0, falso.Llamadas.Count);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-24")]
    [InlineData(RolWeb.Cliente, "/cuenta/devoluciones?cuenta=0a1b2c3d-0000-0000-0000-000000000001")]
    [InlineData(RolWeb.Cliente, "/cuenta/devoluciones?q=A1B2&sucursal=ayacucho")]
    [InlineData(RolWeb.Encargado, "/sucursal/LIM-01/devoluciones?cuentaId=0a1b2c3d-0000-0000-0000-000000000001")]
    [InlineData(RolWeb.AdministradorCentral, "/administracion/devoluciones?cuenta=0a1b2c3d-0000-0000-0000-000000000001")]
    public async Task Forzar_la_cuenta_o_la_sucursal_en_devoluciones_se_rechaza_y_queda_un_solo_acceso_denegado(RolWeb rol, string ruta)
    {
        var falso = new DevolucionesFalsas();
        var denegaciones = new DenegacionesDePrueba();
        var host = rol == RolWeb.Cliente ? HostWeb.Tienda : HostWeb.Gestion;
        await using var anfitrion = await Iniciar(rol, host, falso, denegaciones);

        var (estado, _) = await Pedir(anfitrion, ruta, host);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Equal("recurso-ajeno", Assert.Single(denegaciones.Registradas).Motivo);
        // La pantalla de sucursal pregunta además a la Aplicación por el acceso, sin pintar datos.
        Assert.All(falso.Llamadas, llamada => Assert.StartsWith("listar-sucursal:", llamada, StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-17")]
    public async Task Si_la_busqueda_de_devoluciones_no_se_puede_hacer_es_servicio_no_disponible_y_no_sin_coincidencias()
    {
        var falso = new DevolucionesFalsas { Lista = Resultado<PaginaDeDevoluciones>.Fallo(RechazosDeBusqueda.ServicioNoDisponible()) };
        await using var anfitrion = await Iniciar(RolWeb.Cliente, HostWeb.Tienda, falso);

        var (estado, cuerpo) = await Pedir(anfitrion, "/cuenta/devoluciones?q=soledad", HostWeb.Tienda);
        var html = WebUtility.HtmlDecode(cuerpo);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, estado);
        Assert.DoesNotContain("Sin coincidencias", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-DEV-23")]
    public async Task La_administracion_llega_a_los_reportes_desde_la_lista_y_vuelve_sin_escribir_direcciones()
    {
        await using var administracion = await Iniciar(RolWeb.AdministradorCentral, HostWeb.Gestion, new DevolucionesFalsas());
        await using var cliente = await Iniciar(RolWeb.Cliente, HostWeb.Tienda, new DevolucionesFalsas());

        // Con la lista vacía el enlace sigue: los reportes son otra lista.
        var (_, todas) = await Pedir(administracion, "/administracion/devoluciones", HostWeb.Gestion);
        var (_, reportes) = await Pedir(administracion, "/administracion/devoluciones/reportes", HostWeb.Gestion);
        var (_, propias) = await Pedir(cliente, "/cuenta/devoluciones", HostWeb.Tienda);

        Assert.Contains("href=\"/administracion/devoluciones/reportes\"", todas, StringComparison.Ordinal);
        Assert.Contains("href=\"/administracion/devoluciones\">Ver todas las devoluciones</a>", reportes, StringComparison.Ordinal);
        Assert.DoesNotContain("/devoluciones/reportes", propias, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-DEV-04")]
    public async Task La_pantalla_de_devolver_ofrece_los_impresos_entregados_con_su_plazo_los_digitales_con_su_politica_y_el_aviso_de_privacidad()
    {
        var entregada = new DateTimeOffset(2026, 11, 20, 15, 0, 0, TimeSpan.Zero);
        var impresa = new LineaVisibleDelPedido(Guid.NewGuid(), "Cien años de soledad", "9786123456789", false, 2, 42.75m, 85.50m, EstadoVisibleDeLaLinea.Entregado, "lima-central", null, null, entregada, null);
        var digital = new LineaVisibleDelPedido(Guid.NewGuid(), "Pedro Páramo", "9786123456790", true, 1, 20m, 20m, EstadoVisibleDeLaLinea.DisponibleEnLaBiblioteca, null, null, null, null, null);
        var resumen = new ResumenDePedido(Pedido, "BH-2026-001", entregada, EstadoVisibleDelPedido.Confirmado, TipoDeEntregaVisible.Domicilio, null, 105.50m, 2);
        var pedidos = new PedidosDelClienteDeDevolver(Resultado<DetalleDelPedidoDelCliente>.Exito(new DetalleDelPedidoDelCliente(resumen, 0m, null, [impresa, digital], null, false, AlternativaDeCancelacion.Ninguna, null)));
        await using var anfitrion = await AnfitrionConSesion.Iniciar(
            new SesionesWebDePrueba().ConSesionValida(RolWeb.Cliente, null),
            HostWeb.Tienda,
            servicios: s => s.AddSingleton<IPedidosDelCliente>(pedidos));

        var (estado, html) = await Pedir(anfitrion, $"/cuenta/pedidos/{Pedido:D}/devolver", HostWeb.Tienda);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains($"action=\"/cuenta/pedidos/{Pedido:D}/devoluciones\"", html, StringComparison.Ordinal);
        Assert.Contains($"name=\"cantidad.{impresa.LineaId:D}\"", html, StringComparison.Ordinal);
        Assert.Contains("No escribas datos innecesarios", html, StringComparison.Ordinal);
        Assert.Contains($"action=\"/cuenta/pedidos/{Pedido:D}/devoluciones/digital\"", html, StringComparison.Ordinal);
        Assert.Contains($"action=\"/cuenta/pedidos/{Pedido:D}/devoluciones/reporte\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("type=\"file\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("multipart", html, StringComparison.Ordinal);
    }

    private sealed class PedidosDelClienteDeDevolver(Resultado<DetalleDelPedidoDelCliente> detalle) : IPedidosDelCliente
    {
        public Task<Resultado<PaginaDePedidos>> Listar(FiltroDePedidos filtro, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<Resultado<DetalleDelPedidoDelCliente>> Obtener(Guid pedidoId, CancellationToken cancelacion = default) => Task.FromResult(detalle);

        public Task<Resultado<ResultadoDeCancelacionDePedido>> Cancelar(Guid pedidoId, CancellationToken cancelacion = default) => throw new NotSupportedException();
    }

    [Fact]
    [Trait("Criterio", "AC-PED-41")]
    public async Task La_pantalla_de_devolver_rotula_cada_linea_con_su_sucursal_y_no_preselecciona_la_receptora_ni_con_la_preferida_guardada()
    {
        var entregada = new DateTimeOffset(2026, 11, 20, 15, 0, 0, TimeSpan.Zero);
        LineaVisibleDelPedido Impresa(string sucursal) =>
            new(Guid.NewGuid(), "Cien años de soledad", "9786123456789", false, 2, 42.75m, 85.50m, EstadoVisibleDeLaLinea.Entregado, sucursal, null, null, entregada, null, CodigoDeSucursal: sucursal);
        var resumen = new ResumenDePedido(Pedido, "BH-2026-001", entregada, EstadoVisibleDelPedido.Entregado, TipoDeEntregaVisible.Recojo, null, 171m, 2);
        var pedidos = new PedidosDelClienteDeDevolver(Resultado<DetalleDelPedidoDelCliente>.Exito(new DetalleDelPedidoDelCliente(resumen, 0m, null, [Impresa("cusco"), Impresa("ayacucho")], null, false, AlternativaDeCancelacion.Ninguna, null)));
        await using var anfitrion = await AnfitrionConSesion.Iniciar(
            new SesionesWebDePrueba().ConSesionValida(RolWeb.Cliente, null),
            HostWeb.Tienda,
            servicios: s =>
            {
                s.AddSingleton<IPedidosDelCliente>(pedidos);
                s.AddSingleton<IListaDeSucursales>(new SucursalesParaDevolver());
            });
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, $"/cuenta/pedidos/{Pedido:D}/devolver");
        solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        solicitud.Headers.TryAddWithoutValidation("Cookie", AnfitrionConSesion.Cookie(HostWeb.Tienda) + "; bh-sucursal=cusco");

        using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);
        var html = System.Net.WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Matches(@"(?s)Cien años de soledad · Atiende: Sucursal Cusco.*?Cien años de soledad · Atiende: Sucursal Ayacucho", html);
        var receptora = System.Text.RegularExpressions.Regex.Match(html, @"(?s)<select name=""sucursalReceptora"".*?</select>").Value;
        Assert.Matches(@"<option value="""">Elige una sucursal</option>", receptora);
        Assert.Contains("value=\"cusco\"", receptora, StringComparison.Ordinal);
        Assert.DoesNotContain("selected", receptora, StringComparison.Ordinal);
    }

    private sealed class SucursalesParaDevolver : IListaDeSucursales
    {
        public Task<ListaDeSucursales?> Obtener(CancellationToken cancelacion = default) =>
            Task.FromResult<ListaDeSucursales?>(new ListaDeSucursales([new("ayacucho", "Sucursal Ayacucho"), new("cusco", "Sucursal Cusco")], true));
    }
}
