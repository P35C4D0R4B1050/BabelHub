using System.Net;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Formato;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Application.Web.Interno;
using BabelHub.IntegrationTests.Web;
using BabelHub.Shared.Errores;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Pedidos;

/// <summary>
/// La Presentación de Pedidos con las vistas reales y la sesión web real (T31, T37 a T40; AC-PED-03, AC-PED-06, AC-PED-07, AC-PED-08, AC-PED-09, AC-PED-11, AC-PED-12, AC-PED-15, AC-PED-16, AC-PED-23, AC-PED-25, AC-PED-26):
/// rutas, <c>303</c>, el rechazo de entradas que no declara, la traducción de errores a <c>ECO-…</c>, el estado con texto e icono y <b>qué dato ve cada rol</b> (el contacto solo el titular y el personal; nunca la lista ni el
/// encargado de sucursal). Los contratos de la Aplicación son dobles que anotan cada llamada: la Aplicación y PostgreSQL se prueban aparte.
/// </summary>
public sealed class PantallasDePedidosTests
{
    private static readonly DateTimeOffset Creado = new(2026, 11, 20, 15, 0, 0, TimeSpan.Zero);

    private static readonly Guid Pedido = Guid.Parse("a1000000-0000-0000-0000-000000000001");

    private static readonly Guid LineaA = Guid.Parse("b1000000-0000-0000-0000-00000000000a");

    private static readonly Guid LineaB = Guid.Parse("b1000000-0000-0000-0000-00000000000b");

    private const string NombreDelContacto = "Rosa Quispe Huamán";

    private const string TelefonoDelContacto = "987654321";

    private const string DireccionDelContacto = "Jr. Los Pinos 123, Ayacucho";

    private static ResumenDePedido Resumen(EstadoVisibleDelPedido estado = EstadoVisibleDelPedido.Confirmado, TipoDeEntregaVisible tipo = TipoDeEntregaVisible.Recojo) =>
        new(Pedido, "BH-2026-001", Creado, estado, tipo, tipo == TipoDeEntregaVisible.Recojo ? "LIM-01" : null, 85.50m, 2);

    private static LineaVisibleDelPedido Linea(Guid id, string titulo, EstadoVisibleDeLaLinea estado = EstadoVisibleDeLaLinea.Confirmado, TrasladoVisible? traslado = null, bool digital = false) =>
        new(id, titulo, "9786123456789", digital, 1, 42.75m, 42.75m, estado, digital ? null : "LIM-01", traslado, null, null, null, Operable: !digital && estado is not (EstadoVisibleDeLaLinea.Entregado or EstadoVisibleDeLaLinea.Anulado or EstadoVisibleDeLaLinea.NoRecogido));

    private static ContactoDeEntrega Contacto() => new(NombreDelContacto, TelefonoDelContacto, DireccionDelContacto, "Ayacucho");

    private static ErrorDeAplicacion Error(CategoriaDeError categoria, string clave, params ErrorDeCampo[] campos) => new(categoria, clave, campos);

    // ---------- Dobles de los contratos ----------

    private sealed class PedidosDelClienteFalso : IPedidosDelCliente
    {
        public List<string> Llamadas { get; } = [];

        public FiltroDePedidos? UltimoFiltro { get; private set; }

        public Resultado<PaginaDePedidos> Lista { get; set; } = Resultado<PaginaDePedidos>.Exito(new PaginaDePedidos([], 1, 20, 0));

        public Resultado<DetalleDelPedidoDelCliente> Detalle { get; set; } = Resultado<DetalleDelPedidoDelCliente>.Exito(
            new DetalleDelPedidoDelCliente(Resumen(), 0m, null, [Linea(LineaA, "Cien años de soledad")], null, true, AlternativaDeCancelacion.Ninguna, null));

        public Resultado<ResultadoDeCancelacionDePedido> Cancelacion { get; set; } = Resultado<ResultadoDeCancelacionDePedido>.Exito(new ResultadoDeCancelacionDePedido(Pedido, EstadoVisibleDelPedido.Anulado, 85.50m));

        public Task<Resultado<PaginaDePedidos>> Listar(FiltroDePedidos filtro, CancellationToken cancelacion = default)
        {
            Llamadas.Add("listar");
            UltimoFiltro = filtro;
            return Task.FromResult(Lista);
        }

        public Task<Resultado<DetalleDelPedidoDelCliente>> Obtener(Guid pedidoId, CancellationToken cancelacion = default)
        {
            Llamadas.Add($"obtener:{pedidoId:D}");
            return Task.FromResult(Detalle);
        }

        public Task<Resultado<ResultadoDeCancelacionDePedido>> Cancelar(Guid pedidoId, CancellationToken cancelacion = default)
        {
            Llamadas.Add($"cancelar:{pedidoId:D}");
            return Task.FromResult(Cancelacion);
        }
    }

    private sealed class GestionDeRecojoFalsa : IGestionDeRecojo
    {
        public List<string> Llamadas { get; } = [];

        public Resultado<PaginaDePedidos> Lista { get; set; } = Resultado<PaginaDePedidos>.Exito(new PaginaDePedidos([], 1, 20, 0));

        public FiltroDePedidos? UltimoFiltro { get; private set; }

        public Resultado<DetalleDelPedidoDeSucursal> Detalle { get; set; } = Resultado<DetalleDelPedidoDeSucursal>.Exito(
            new DetalleDelPedidoDeSucursal(Resumen(), [Linea(LineaA, "Cien años de soledad"), Linea(LineaB, "La ciudad y los perros", EstadoVisibleDeLaLinea.EnTransito, new TrasladoVisible(new DateOnly(2026, 11, 25), true))]));

        public Resultado<LineasOperadas> Operacion { get; set; } = Resultado<LineasOperadas>.Exito(
            new LineasOperadas(Pedido, EstadoVisibleDelPedido.EnPreparacion, [new ResultadoDeLineaOperada(LineaA, ResultadoVisibleDeLinea.Aplicada), new ResultadoDeLineaOperada(LineaB, ResultadoVisibleDeLinea.EsperaElTraslado)]));

        public Task<Resultado<PaginaDePedidos>> Listar(string codigoDeSucursal, FiltroDePedidos filtro, CancellationToken cancelacion = default)
        {
            Llamadas.Add($"listar:{codigoDeSucursal}");
            UltimoFiltro = filtro;
            return Task.FromResult(Lista);
        }

        public Task<Resultado<DetalleDelPedidoDeSucursal>> Obtener(string codigoDeSucursal, Guid pedidoId, CancellationToken cancelacion = default)
        {
            Llamadas.Add($"obtener:{codigoDeSucursal}:{pedidoId:D}");
            return Task.FromResult(Detalle);
        }

        public Task<Resultado<LineasOperadas>> Preparar(string codigoDeSucursal, OperarLineasEntrada entrada, CancellationToken cancelacion = default) => Operar("preparar", codigoDeSucursal, entrada);

        public Task<Resultado<LineasOperadas>> MarcarListas(string codigoDeSucursal, OperarLineasEntrada entrada, CancellationToken cancelacion = default) => Operar("listas", codigoDeSucursal, entrada);

        public Task<Resultado<LineasOperadas>> Entregar(string codigoDeSucursal, OperarLineasEntrada entrada, CancellationToken cancelacion = default) => Operar("entregar", codigoDeSucursal, entrada);

        private Task<Resultado<LineasOperadas>> Operar(string accion, string codigo, OperarLineasEntrada entrada)
        {
            Llamadas.Add($"{accion}:{codigo}:{entrada.PedidoId:D}:{string.Join(',', entrada.LineaIds.Select(l => l.ToString("D")))}");
            return Task.FromResult(Operacion);
        }
    }

    private sealed class GestionDeDespachoFalsa : IGestionDeDespacho
    {
        public List<string> Llamadas { get; } = [];

        public FiltroDePedidos? UltimoFiltro { get; private set; }

        public Resultado<PaginaDePedidos> Lista { get; set; } = Resultado<PaginaDePedidos>.Exito(new PaginaDePedidos([Resumen(EstadoVisibleDelPedido.Confirmado, TipoDeEntregaVisible.Domicilio)], 1, 20, 1));

        public Resultado<DetalleDelPedidoDePersonal> Detalle { get; set; } = Resultado<DetalleDelPedidoDePersonal>.Exito(
            new DetalleDelPedidoDePersonal(Resumen(EstadoVisibleDelPedido.Confirmado, TipoDeEntregaVisible.Domicilio), 12m, "Ayacucho", [Linea(LineaA, "Cien años de soledad")], Contacto(), false, null));

        public Resultado<LineasOperadas> Operacion { get; set; } = Resultado<LineasOperadas>.Exito(
            new LineasOperadas(Pedido, EstadoVisibleDelPedido.EnPreparacion, [new ResultadoDeLineaOperada(LineaA, ResultadoVisibleDeLinea.Aplicada)]));

        public Task<Resultado<PaginaDePedidos>> Listar(FiltroDePedidos filtro, CancellationToken cancelacion = default)
        {
            Llamadas.Add("listar");
            UltimoFiltro = filtro;
            return Task.FromResult(Lista);
        }

        public Task<Resultado<DetalleDelPedidoDePersonal>> Obtener(Guid pedidoId, CancellationToken cancelacion = default)
        {
            Llamadas.Add($"obtener:{pedidoId:D}");
            return Task.FromResult(Detalle);
        }

        public Task<Resultado<LineasOperadas>> Preparar(OperarLineasEntrada entrada, CancellationToken cancelacion = default)
        {
            Llamadas.Add($"preparar:{entrada.PedidoId:D}:{entrada.LineaIds.Count}");
            return Task.FromResult(Operacion);
        }

        public Task<Resultado<LineasOperadas>> MarcarListas(OperarLineasEntrada entrada, CancellationToken cancelacion = default)
        {
            Llamadas.Add($"listas:{entrada.PedidoId:D}:{entrada.LineaIds.Count}");
            return Task.FromResult(Operacion);
        }
    }

    private sealed class AdministracionFalsa : IAdministracionDePedidos
    {
        public List<string> Llamadas { get; } = [];

        public Resultado<DetalleDelPedidoDePersonal> Detalle { get; set; } = Resultado<DetalleDelPedidoDePersonal>.Exito(
            new DetalleDelPedidoDePersonal(Resumen(EstadoVisibleDelPedido.Confirmado, TipoDeEntregaVisible.Domicilio), 12m, "Ayacucho", [Linea(LineaA, "Cien años de soledad")], Contacto(), false, new ReembolsoPendienteDelPedido(85.50m), PuedeAnular: true));

        public Resultado<ResultadoDeAnulacion> Anulacion { get; set; } = Resultado<ResultadoDeAnulacion>.Exito(new ResultadoDeAnulacion(Pedido, EstadoVisibleDelPedido.Anulado, 85.50m, false));

        public Resultado<PaginaDeOperacionesFallidas> Fallidas { get; set; } = Resultado<PaginaDeOperacionesFallidas>.Exito(new PaginaDeOperacionesFallidas([], 1, 20, 0));

        public Resultado<PaginaDePedidos> Lista { get; set; } = Resultado<PaginaDePedidos>.Exito(new PaginaDePedidos([Resumen()], 1, 20, 1));

        public FiltroDePedidos? UltimoFiltro { get; private set; }

        public Task<Resultado<PaginaDePedidos>> Listar(FiltroDePedidos filtro, CancellationToken cancelacion = default)
        {
            Llamadas.Add("listar");
            UltimoFiltro = filtro;
            return Task.FromResult(Lista);
        }

        public Task<Resultado<DetalleDelPedidoDePersonal>> Obtener(Guid pedidoId, CancellationToken cancelacion = default)
        {
            Llamadas.Add($"obtener:{pedidoId:D}");
            return Task.FromResult(Detalle);
        }

        public Task<Resultado<ResultadoDeAnulacion>> Anular(AnularPedidoEntrada entrada, CancellationToken cancelacion = default)
        {
            Llamadas.Add($"anular:{entrada.PedidoId:D}:{entrada.Motivo}");
            return Task.FromResult(Anulacion);
        }

        public Task<Resultado<ResultadoDeAnulacion>> ReintentarElReembolso(Guid pedidoId, CancellationToken cancelacion = default)
        {
            Llamadas.Add($"reintentar:{pedidoId:D}");
            return Task.FromResult(Anulacion);
        }

        public Task<Resultado<PaginaDeOperacionesFallidas>> ListarOperacionesFallidas(int pagina, int tamano, CancellationToken cancelacion = default)
        {
            Llamadas.Add($"fallidas:{pagina}");
            return Task.FromResult(Fallidas);
        }

        public Task<Resultado<PaginaDeOperacionesFallidas>> BuscarOperacionesFallidas(FiltroDeOperacionesFallidas filtro, CancellationToken cancelacion = default)
        {
            Busquedas.Add(filtro);
            return ListarOperacionesFallidas(filtro.Pagina, filtro.Tamano, cancelacion);
        }

        public List<FiltroDeOperacionesFallidas> Busquedas { get; } = [];
    }

    private sealed class ListaVacia : IListaDeSucursales
    {
        public Task<ListaDeSucursales?> Obtener(CancellationToken cancelacion = default) => Task.FromResult<ListaDeSucursales?>(new ListaDeSucursales([], true));
    }

    private sealed class ListaConSucursales : IListaDeSucursales
    {
        public Task<ListaDeSucursales?> Obtener(CancellationToken cancelacion = default) =>
            Task.FromResult<ListaDeSucursales?>(new ListaDeSucursales([new("ayacucho", "Sucursal Ayacucho"), new("cusco", "Sucursal Cusco")], true));
    }

    private static LineaVisibleDelPedido DeSucursal(Guid id, string titulo, string sucursal, string? fuente = null) =>
        Linea(id, titulo) with { CodigoDeSucursal = sucursal, CodigoDeFuente = fuente ?? sucursal };

    // ---------- Anfitriones y llamadas ----------

    private static async Task<AnfitrionWeb> Iniciar(RolWeb rol, HostWeb host, Action<IServiceCollection> servicios) =>
        await AnfitrionConSesion.Iniciar(
            new SesionesWebDePrueba().ConSesionValida(rol, rol == RolWeb.Cliente ? null : Guid.NewGuid()),
            host,
            servicios: s =>
            {
                s.AddSingleton<IListaDeSucursales>(new ListaVacia());
                servicios(s);
            });

    private static Task<AnfitrionWeb> ComoTitular(PedidosDelClienteFalso falso) => Iniciar(RolWeb.Cliente, HostWeb.Tienda, s => s.AddSingleton<IPedidosDelCliente>(falso));

    private static Task<AnfitrionWeb> ComoEncargado(GestionDeRecojoFalsa falso) => Iniciar(RolWeb.Encargado, HostWeb.Gestion, s => s.AddSingleton<IGestionDeRecojo>(falso));

    private static Task<AnfitrionWeb> ComoLogistica(GestionDeDespachoFalsa falso) => Iniciar(RolWeb.Logistica, HostWeb.Gestion, s => s.AddSingleton<IGestionDeDespacho>(falso));

    private static Task<AnfitrionWeb> ComoAdministracion(AdministracionFalsa falso) => Iniciar(RolWeb.AdministradorCentral, HostWeb.Gestion, s => s.AddSingleton<IAdministracionDePedidos>(falso));

    private static async Task<(HttpStatusCode Estado, string Html)> Pedir(AnfitrionWeb anfitrion, string ruta, HostWeb host, bool html = true)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
        if (html)
        {
            solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        }

        solicitud.Headers.TryAddWithoutValidation("Cookie", AnfitrionConSesion.Cookie(host));
        using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);
        return (respuesta.StatusCode, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
    }

    private static async Task<HttpResponseMessage> Enviar(AnfitrionWeb anfitrion, string ruta, HostWeb host, IEnumerable<KeyValuePair<string, string>>? campos = null, bool html = false)
    {
        using var solicitud = await AnfitrionConSesion.Post(anfitrion, ruta, AnfitrionConSesion.Cookie(host));
        if (html)
        {
            solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        }

        solicitud.Content = new FormUrlEncodedContent(campos ?? []);
        return await anfitrion.Cliente.SendAsync(solicitud);
    }

    private static KeyValuePair<string, string> Id(Guid linea) => new("lineaIds", linea.ToString("D"));

    // ---------- El titular ----------

    [Fact]
    [Trait("Criterio", "AC-PED-03")]
    [Trait("Criterio", "AC-PED-26")]
    public async Task La_lista_del_titular_pinta_el_estado_con_texto_e_icono_y_nunca_el_contacto()
    {
        var falso = new PedidosDelClienteFalso
        {
            Lista = Resultado<PaginaDePedidos>.Exito(new PaginaDePedidos(
                [Resumen(EstadoVisibleDelPedido.EnTransito), Resumen(EstadoVisibleDelPedido.Anulado, TipoDeEntregaVisible.Domicilio)], 1, 20, 2)),
        };
        await using var anfitrion = await ComoTitular(falso);

        var (estado, html) = await Pedir(anfitrion, "/cuenta/pedidos?estado=en-transito&pagina=1", HostWeb.Tienda);

        Assert.Equal(HttpStatusCode.OK, estado);
        foreach (var texto in new[] { "Mis pedidos", "BH-2026-001", "En tránsito", "Anulado", "Recojo en sucursal", "Entrega a domicilio", FormatoPeruano.Soles(85.50m), "2 pedidos" })
        {
            Assert.Contains(texto, html, StringComparison.Ordinal);
        }

        Assert.Contains($"href=\"/cuenta/pedidos/{Pedido:D}\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(NombreDelContacto, html, StringComparison.Ordinal);
        Assert.Equal(EstadoVisibleDelPedido.EnTransito, falso.UltimoFiltro!.Estado);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-03")]
    [Trait("Criterio", "AC-BUS-06")]
    public async Task Sin_pedidos_se_muestra_el_estado_vacio_y_sin_coincidencias_se_ofrece_quitar_la_busqueda_y_los_filtros()
    {
        await using var anfitrion = await ComoTitular(new PedidosDelClienteFalso());

        var (_, vacio) = await Pedir(anfitrion, "/cuenta/pedidos", HostWeb.Tienda);
        var (_, filtrado) = await Pedir(anfitrion, "/cuenta/pedidos?estado=entregado", HostWeb.Tienda);
        var (_, buscado) = await Pedir(anfitrion, "/cuenta/pedidos?q=zzz", HostWeb.Tienda);

        Assert.Contains("Aún no hay pedidos", vacio, StringComparison.Ordinal);
        Assert.DoesNotContain("Sin coincidencias", vacio, StringComparison.Ordinal);
        foreach (var html in new[] { filtrado, buscado })
        {
            Assert.Contains("Sin coincidencias", html, StringComparison.Ordinal);
            Assert.Matches(@"href=""/cuenta/pedidos""[^>]*>\s*Quitar la búsqueda y los filtros", WebUtility.HtmlDecode(html));
            Assert.DoesNotContain("Aún no hay pedidos", html, StringComparison.Ordinal);
        }
    }

    // ---------- El buscador de Mis pedidos (web-busqueda-en-listas T18) ----------

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-05")]
    [Trait("Criterio", "AC-BUS-26")]
    public async Task Mis_pedidos_busca_por_texto_y_estado_a_la_vez_conserva_ambos_al_paginar_y_no_se_guarda()
    {
        var falso = new PedidosDelClienteFalso { Lista = Resultado<PaginaDePedidos>.Exito(new PaginaDePedidos([Resumen(EstadoVisibleDelPedido.Entregado)], 2, 20, 45)) };
        await using var anfitrion = await ComoTitular(falso);

        using var solicitud = new HttpRequestMessage(HttpMethod.Get, "/cuenta/pedidos?q=+soledad+&estado=entregado&pagina=2");
        solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        solicitud.Headers.TryAddWithoutValidation("Cookie", AnfitrionConSesion.Cookie(HostWeb.Tienda));
        using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        Assert.Equal(new FiltroDePedidos(EstadoVisibleDelPedido.Entregado, 2, 20, "soledad"), falso.UltimoFiltro);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Contains("<form method=\"get\" action=\"/cuenta/pedidos\" role=\"search\"", html, StringComparison.Ordinal);
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=mis-pedidos\"", html, StringComparison.Ordinal);
        Assert.Contains("value=\"soledad\"", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"entregado\" selected>", html, StringComparison.Ordinal);
        Assert.Contains("1 aplicado", html, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">45 pedidos</p>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/cuenta/pedidos?q=soledad&estado=entregado\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/cuenta/pedidos?q=soledad&estado=entregado&pagina=3\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"pagina\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData("estado=valor-rechazado", "no existe en esta lista", false)]
    [InlineData("q=valor-rechazado", "demasiado largo", true)]
    public async Task Una_busqueda_de_pedidos_que_no_se_hace_se_explica_sin_repetir_el_valor(string consulta, string explicacion, bool laRechazaLaAplicacion)
    {
        var falso = new PedidosDelClienteFalso();
        if (laRechazaLaAplicacion)
        {
            falso.Lista = Resultado<PaginaDePedidos>.Fallo(RechazosDeBusqueda.Campo("texto", ConstructorDeValidacion.DemasiadoLargo));
        }

        await using var anfitrion = await ComoTitular(falso);

        var (estado, cuerpo) = await Pedir(anfitrion, "/cuenta/pedidos?" + consulta, HostWeb.Tienda);
        var html = WebUtility.HtmlDecode(cuerpo);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Contains(explicacion, html, StringComparison.Ordinal);
        Assert.Contains("role=\"search\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("valor-rechazado", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Sin coincidencias", html, StringComparison.Ordinal);
        Assert.Equal(laRechazaLaAplicacion ? 1 : 0, falso.Llamadas.Count);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-17")]
    [InlineData("/cuenta/pedidos?q=soledad")]
    [InlineData("/cuenta/pedidos?estado=entregado")]
    public async Task Si_la_busqueda_de_pedidos_no_se_puede_hacer_es_servicio_no_disponible_y_no_sin_coincidencias(string ruta)
    {
        var falso = new PedidosDelClienteFalso { Lista = Resultado<PaginaDePedidos>.Fallo(RechazosDeBusqueda.ServicioNoDisponible()) };
        await using var anfitrion = await ComoTitular(falso);

        var (estado, html) = await Pedir(anfitrion, ruta, HostWeb.Tienda);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, estado);
        Assert.Contains("ECO-SERVICIO-NO-DISPONIBLE", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Sin coincidencias", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-24")]
    public async Task Una_sucursal_forzada_en_Mis_pedidos_llega_a_la_Aplicacion_para_que_la_rechace()
    {
        var falso = new PedidosDelClienteFalso { Lista = Resultado<PaginaDePedidos>.Fallo(Error(CategoriaDeError.Prohibido, "prohibido")) };
        await using var anfitrion = await ComoTitular(falso);

        var (estado, html) = await Pedir(anfitrion, "/cuenta/pedidos?sucursal=cusco", HostWeb.Tienda);

        Assert.Equal(HttpStatusCode.Forbidden, estado);
        Assert.Equal("cusco", falso.UltimoFiltro!.CodigoDeSucursal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-03")]
    [Trait("Criterio", "AC-PED-26")]
    public async Task El_detalle_del_titular_muestra_el_traslado_con_su_fecha_el_contacto_y_el_reembolso_pendiente()
    {
        var falso = new PedidosDelClienteFalso
        {
            Detalle = Resultado<DetalleDelPedidoDelCliente>.Exito(new DetalleDelPedidoDelCliente(
                Resumen(EstadoVisibleDelPedido.EnTransito, TipoDeEntregaVisible.Domicilio),
                12m,
                "Ayacucho",
                [Linea(LineaA, "Cien años de soledad", EstadoVisibleDeLaLinea.EnTransito, new TrasladoVisible(new DateOnly(2026, 11, 25), true)), Linea(LineaB, "El libro digital", EstadoVisibleDeLaLinea.DisponibleEnLaBiblioteca, digital: true)],
                Contacto(),
                false,
                AlternativaDeCancelacion.Devolucion,
                new ReembolsoPendienteDelPedido(30m))),
        };
        await using var anfitrion = await ComoTitular(falso);

        var (estado, html) = await Pedir(anfitrion, $"/cuenta/pedidos/{Pedido:D}?hecho=cancelar", HostWeb.Tienda);

        Assert.Equal(HttpStatusCode.OK, estado);
        foreach (var texto in new[] { "Traslado en camino, llega el 25/11/2026", "Disponible en tu biblioteca", NombreDelContacto, DireccionDelContacto, $"{FormatoPeruano.Soles(30m)} pendiente", "puedes pedir una devolución" })
        {
            Assert.Contains(texto, html, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("/cancelar\"", html, StringComparison.Ordinal);
        // El titular no ve la sucursal de origen de cada línea.
        Assert.DoesNotContain("Sucursal de origen", html, StringComparison.Ordinal);
        Assert.Contains($"/cuenta/pedidos/{Pedido:D}/envios", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-15")]
    public async Task El_detalle_ofrece_cancelar_solo_donde_procede_y_con_su_token()
    {
        await using var anfitrion = await ComoTitular(new PedidosDelClienteFalso());

        var (_, html) = await Pedir(anfitrion, $"/cuenta/pedidos/{Pedido:D}", HostWeb.Tienda);

        Assert.Contains($"action=\"/cuenta/pedidos/{Pedido:D}/cancelar\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"__RequestVerificationToken\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(NombreDelContacto, html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-15")]
    public async Task Un_enlace_con_hecho_cancelar_no_afirma_una_cancelacion_que_no_ocurrio()
    {
        await using var anfitrion = await ComoTitular(new PedidosDelClienteFalso());

        var (_, html) = await Pedir(anfitrion, $"/cuenta/pedidos/{Pedido:D}?hecho=cancelar", HostWeb.Tienda);

        Assert.DoesNotContain("El pedido se canceló", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-15")]
    public async Task Cancelar_responde_303_al_detalle_y_llama_una_sola_vez()
    {
        var falso = new PedidosDelClienteFalso();
        await using var anfitrion = await ComoTitular(falso);

        using var respuesta = await Enviar(anfitrion, $"/cuenta/pedidos/{Pedido:D}/cancelar", HostWeb.Tienda);

        Assert.Equal(HttpStatusCode.SeeOther, respuesta.StatusCode);
        Assert.Equal($"/cuenta/pedidos/{Pedido:D}?hecho=cancelar", respuesta.Headers.Location!.OriginalString);
        Assert.Equal([$"cancelar:{Pedido:D}"], falso.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PED-16")]
    [InlineData("devolucion")]
    [InlineData("politica-de-reembolso-digital")]
    public async Task Un_pedido_no_cancelable_responde_409_con_la_alternativa_y_sin_datos_del_pedido(string alternativa)
    {
        var falso = new PedidosDelClienteFalso { Cancelacion = Resultado<ResultadoDeCancelacionDePedido>.Fallo(Error(CategoriaDeError.Conflicto, "pedido-no-cancelable", new ErrorDeCampo("alternativa", alternativa))) };
        await using var anfitrion = await ComoTitular(falso);

        using var respuesta = await Enviar(anfitrion, $"/cuenta/pedidos/{Pedido:D}/cancelar", HostWeb.Tienda);
        var json = JsonDePrueba.Leer(await respuesta.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Equal("ECO-PEDIDO-NO-CANCELABLE", json.GetProperty("code").GetString());
        Assert.Equal(alternativa, json.GetProperty("errores")[0].GetProperty("clave").GetString());
        Assert.Equal("no-store", respuesta.Headers.CacheControl!.ToString());
    }

    [Theory]
    [Trait("Criterio", "AC-PED-03")]
    [InlineData(CategoriaDeError.NoEncontrado, "no-encontrado", 404, "ECO-NO-ENCONTRADO")]
    [InlineData(CategoriaDeError.Conflicto, "pedido-estado-invalido", 409, "ECO-PEDIDO-ESTADO-INVALIDO")]
    [InlineData(CategoriaDeError.Conflicto, "pedido-operacion-en-curso", 409, "ECO-PEDIDO-OPERACION-EN-CURSO")]
    [InlineData(CategoriaDeError.Conflicto, "conflicto", 409, "ECO-CONFLICTO")]
    [InlineData(CategoriaDeError.NoDisponible, "servicio-no-disponible", 503, "ECO-SERVICIO-NO-DISPONIBLE")]
    public async Task Los_fallos_de_cancelar_salen_como_problem_json_con_el_codigo_y_el_estado_del_plan(CategoriaDeError categoria, string clave, int estado, string codigo)
    {
        var falso = new PedidosDelClienteFalso { Cancelacion = Resultado<ResultadoDeCancelacionDePedido>.Fallo(Error(categoria, clave)) };
        await using var anfitrion = await ComoTitular(falso);

        using var respuesta = await Enviar(anfitrion, $"/cuenta/pedidos/{Pedido:D}/cancelar", HostWeb.Tienda);
        var json = JsonDePrueba.Leer(await respuesta.Content.ReadAsStringAsync());

        Assert.Equal(estado, (int)respuesta.StatusCode);
        Assert.Equal(codigo, json.GetProperty("code").GetString());
    }

    [Fact]
    [Trait("Criterio", "AC-PED-03")]
    public async Task Un_pedido_ajeno_o_inexistente_se_pinta_como_no_encontrado_sin_pistas()
    {
        var falso = new PedidosDelClienteFalso { Detalle = Resultado<DetalleDelPedidoDelCliente>.Fallo(Error(CategoriaDeError.NoEncontrado, "no-encontrado")) };
        await using var anfitrion = await ComoTitular(falso);

        var (estado, html) = await Pedir(anfitrion, $"/cuenta/pedidos/{Pedido:D}", HostWeb.Tienda);

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Contains("No encontramos ese pedido", html, StringComparison.Ordinal);
        Assert.Contains("ECO-NO-ENCONTRADO", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PED-03")]
    [InlineData("/cuenta/pedidos?estado=inventado")]
    [InlineData("/cuenta/pedidos?pagina=0")]
    [InlineData("/cuenta/pedidos?otra=1")]
    [InlineData("/cuenta/pedidos?estado=anulado&estado=entregado")]
    public async Task Una_consulta_con_valores_o_claves_que_no_declara_es_validacion_y_no_llega_a_la_Aplicacion(string ruta)
    {
        var falso = new PedidosDelClienteFalso();
        await using var anfitrion = await ComoTitular(falso);

        var (estado, cuerpo) = await Pedir(anfitrion, ruta, HostWeb.Tienda, html: false);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Contains("ECO-VALIDACION-INVALIDA", cuerpo, StringComparison.Ordinal);
        Assert.Empty(falso.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-24")]
    [InlineData(RolWeb.Cliente, "/cuenta/pedidos?cuenta=0a1b2c3d-0000-0000-0000-000000000001")]
    [InlineData(RolWeb.Cliente, "/cuenta/pedidos?q=A1B2&cuentaId=0a1b2c3d-0000-0000-0000-000000000001")]
    [InlineData(RolWeb.Encargado, "/sucursal/LIM-01/pedidos?cuenta=0a1b2c3d-0000-0000-0000-000000000001")]
    [InlineData(RolWeb.Logistica, "/logistica/pedidos?otra=1&usuarioId=0a1b2c3d-0000-0000-0000-000000000001")]
    [InlineData(RolWeb.AdministradorCentral, "/administracion/pedidos?cuenta=0a1b2c3d-0000-0000-0000-000000000001")]
    public async Task Forzar_la_cuenta_en_una_lista_de_pedidos_se_rechaza_y_queda_un_solo_acceso_denegado(RolWeb rol, string ruta)
    {
        var denegaciones = new DenegacionesDePrueba();
        var cliente = new PedidosDelClienteFalso();
        var recojo = new GestionDeRecojoFalsa();
        var despacho = new GestionDeDespachoFalsa();
        var administracion = new AdministracionFalsa();
        var host = rol == RolWeb.Cliente ? HostWeb.Tienda : HostWeb.Gestion;
        await using var anfitrion = await Iniciar(rol, host, s =>
        {
            s.AddSingleton<IPedidosDelCliente>(cliente);
            s.AddSingleton<IGestionDeRecojo>(recojo);
            s.AddSingleton<IGestionDeDespacho>(despacho);
            s.AddSingleton<IAdministracionDePedidos>(administracion);
            s.AddSingleton<IDenegacionDeAcceso>(denegaciones);
            s.AgregarRegistroDeDenegaciones();
        });

        var (estado, _) = await Pedir(anfitrion, ruta, host, html: false);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Equal("recurso-ajeno", Assert.Single(denegaciones.Registradas).Motivo);
        Assert.Empty(cliente.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-15")]
    public async Task Un_POST_de_cancelar_con_campos_que_no_declara_es_validacion()
    {
        var falso = new PedidosDelClienteFalso();
        await using var anfitrion = await ComoTitular(falso);

        using var respuesta = await Enviar(anfitrion, $"/cuenta/pedidos/{Pedido:D}/cancelar", HostWeb.Tienda, [new("cuentaId", Guid.NewGuid().ToString("D"))]);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Empty(falso.Llamadas);
    }

    // ---------- El encargado de la sucursal ----------

    [Fact]
    [Trait("Criterio", "AC-PED-07")]
    public async Task La_lista_de_la_sucursal_lleva_el_codigo_de_la_ruta_a_la_Aplicacion_y_no_muestra_contacto()
    {
        var falso = new GestionDeRecojoFalsa { Lista = Resultado<PaginaDePedidos>.Exito(new PaginaDePedidos([Resumen(EstadoVisibleDelPedido.ListoParaRecojo)], 1, 20, 1)) };
        await using var anfitrion = await ComoEncargado(falso);

        var (estado, html) = await Pedir(anfitrion, "/sucursal/LIM-01/pedidos", HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal(["listar:LIM-01"], falso.Llamadas);
        Assert.Contains("Listo para recojo", html, StringComparison.Ordinal);
        Assert.Contains($"href=\"/sucursal/LIM-01/pedidos/{Pedido:D}\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(NombreDelContacto, html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-08")]
    public async Task El_detalle_de_la_sucursal_ofrece_elegir_lineas_con_las_tres_acciones_y_el_aviso_del_traslado()
    {
        await using var anfitrion = await ComoEncargado(new GestionDeRecojoFalsa());

        var (_, html) = await Pedir(anfitrion, $"/sucursal/LIM-01/pedidos/{Pedido:D}?hecho=preparar&omitidas=1", HostWeb.Gestion);

        foreach (var ruta in new[] { "preparar", "listas", "entregar" })
        {
            Assert.Contains($"formaction=\"/sucursal/LIM-01/pedidos/{Pedido:D}/{ruta}\"", html, StringComparison.Ordinal);
        }

        Assert.Contains($"value=\"{LineaA:D}\"", html, StringComparison.Ordinal);
        Assert.Contains("Traslado en camino, llega el 25/11/2026", html, StringComparison.Ordinal);
        Assert.Contains("1 línea no cambió", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Entrega a domicilio", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PED-08")]
    [InlineData("preparar")]
    [InlineData("listas")]
    [InlineData("entregar")]
    public async Task Operar_lineas_responde_303_al_detalle_con_cuantas_no_cambiaron_y_lleva_solo_los_identificadores_pedidos(string accion)
    {
        var falso = new GestionDeRecojoFalsa();
        await using var anfitrion = await ComoEncargado(falso);

        using var respuesta = await Enviar(anfitrion, $"/sucursal/LIM-01/pedidos/{Pedido:D}/{accion}", HostWeb.Gestion, [Id(LineaA), Id(LineaB)]);

        Assert.Equal(HttpStatusCode.SeeOther, respuesta.StatusCode);
        Assert.Equal($"/sucursal/LIM-01/pedidos/{Pedido:D}?hecho={accion}&omitidas=1", respuesta.Headers.Location!.OriginalString);
        Assert.Equal([$"{accion}:LIM-01:{Pedido:D}:{LineaA:D},{LineaB:D}"], falso.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PED-25")]
    [InlineData("")]
    [InlineData("lineaIds=no-es-un-guid")]
    [InlineData("lineaIds=00000000-0000-0000-0000-000000000000")]
    [InlineData("lineaIds=b1000000-0000-0000-0000-00000000000a&lineaIds=b1000000-0000-0000-0000-00000000000a")]
    [InlineData("lineaIds=b1000000-0000-0000-0000-00000000000a&pedidoId=a1000000-0000-0000-0000-000000000001")]
    public async Task Un_cuerpo_invalido_es_validacion_y_no_llega_a_la_Aplicacion(string cuerpo)
    {
        var falso = new GestionDeRecojoFalsa();
        await using var anfitrion = await ComoEncargado(falso);
        var campos = cuerpo.Length == 0 ? [] : cuerpo.Split('&').Select(p => p.Split('=')).Select(p => new KeyValuePair<string, string>(p[0], p[1])).ToList();

        using var respuesta = await Enviar(anfitrion, $"/sucursal/LIM-01/pedidos/{Pedido:D}/preparar", HostWeb.Gestion, campos);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Empty(falso.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-25")]
    public async Task Mas_lineas_que_el_tope_de_un_pedido_es_validacion()
    {
        var falso = new GestionDeRecojoFalsa();
        await using var anfitrion = await ComoEncargado(falso);
        var demasiadas = Enumerable.Range(0, 31).Select(_ => Id(Guid.NewGuid())).ToList();

        using var respuesta = await Enviar(anfitrion, $"/sucursal/LIM-01/pedidos/{Pedido:D}/entregar", HostWeb.Gestion, demasiadas);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Empty(falso.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PED-09")]
    [InlineData(CategoriaDeError.Conflicto, "linea-espera-traslado", 409, "ECO-LINEA-ESPERA-TRASLADO", "El libro aún espera su traslado")]
    [InlineData(CategoriaDeError.Conflicto, "pedido-operacion-en-curso", 409, "ECO-PEDIDO-OPERACION-EN-CURSO", "Ya hay una operación en curso")]
    [InlineData(CategoriaDeError.NoDisponible, "servicio-no-disponible", 503, "ECO-SERVICIO-NO-DISPONIBLE", "El servicio no respondió")]
    public async Task Los_fallos_de_una_operacion_se_pintan_con_su_codigo_y_el_enlace_para_volver_al_pedido(CategoriaDeError categoria, string clave, int estado, string codigo, string texto)
    {
        var falso = new GestionDeRecojoFalsa { Operacion = Resultado<LineasOperadas>.Fallo(Error(categoria, clave)) };
        await using var anfitrion = await ComoEncargado(falso);

        using var respuesta = await Enviar(anfitrion, $"/sucursal/LIM-01/pedidos/{Pedido:D}/entregar", HostWeb.Gestion, [Id(LineaA)], html: true);
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        Assert.Equal(estado, (int)respuesta.StatusCode);
        Assert.Contains(texto, html, StringComparison.Ordinal);
        Assert.Contains(codigo, html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-07")]
    public async Task Un_pedido_de_otra_sucursal_o_un_rol_fuera_de_alcance_se_pinta_igual_que_uno_inexistente()
    {
        var falso = new GestionDeRecojoFalsa { Detalle = Resultado<DetalleDelPedidoDeSucursal>.Fallo(Error(CategoriaDeError.NoEncontrado, "no-encontrado")) };
        await using var anfitrion = await ComoEncargado(falso);

        var (estado, html) = await Pedir(anfitrion, $"/sucursal/CUS-03/pedidos/{Pedido:D}", HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Contains("ECO-NO-ENCONTRADO", html, StringComparison.Ordinal);
        Assert.DoesNotContain("LIM-01", html, StringComparison.Ordinal);
    }

    // ---------- Logística ----------

    [Fact]
    [Trait("Criterio", "AC-PED-06")]
    public async Task El_detalle_de_logistica_muestra_el_contacto_y_la_lista_nunca()
    {
        var falso = new GestionDeDespachoFalsa();
        await using var anfitrion = await ComoLogistica(falso);

        var (_, lista) = await Pedir(anfitrion, "/logistica/pedidos", HostWeb.Gestion);
        var (estado, detalle) = await Pedir(anfitrion, $"/logistica/pedidos/{Pedido:D}", HostWeb.Gestion);

        Assert.DoesNotContain(NombreDelContacto, lista, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, estado);
        foreach (var texto in new[] { NombreDelContacto, TelefonoDelContacto, DireccionDelContacto })
        {
            Assert.Contains(texto, detalle, StringComparison.Ordinal);
        }

        Assert.Contains($"formaction=\"/logistica/pedidos/{Pedido:D}/listas\"", detalle, StringComparison.Ordinal);
        Assert.DoesNotContain("/entregar\"", detalle, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-23")]
    public async Task Si_la_lectura_del_contacto_no_se_pudo_auditar_se_oculta_solo_el_contacto()
    {
        var falso = new GestionDeDespachoFalsa
        {
            Detalle = Resultado<DetalleDelPedidoDePersonal>.Exito(new DetalleDelPedidoDePersonal(Resumen(EstadoVisibleDelPedido.Confirmado, TipoDeEntregaVisible.Domicilio), 12m, "Ayacucho", [Linea(LineaA, "Cien años de soledad")], null, true, null, ContactoAnonimizado: false)),
        };
        await using var anfitrion = await ComoLogistica(falso);

        var (estado, html) = await Pedir(anfitrion, $"/logistica/pedidos/{Pedido:D}", HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("No pudimos mostrar los datos de contacto ahora", html, StringComparison.Ordinal);
        Assert.Contains("Cien años de soledad", html, StringComparison.Ordinal);
        Assert.DoesNotContain(NombreDelContacto, html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-25")]
    public async Task Marcar_listas_a_domicilio_responde_303_y_sin_permiso_el_rechazo_es_el_mismo_403()
    {
        var falso = new GestionDeDespachoFalsa();
        await using var anfitrion = await ComoLogistica(falso);

        using var respuesta = await Enviar(anfitrion, $"/logistica/pedidos/{Pedido:D}/listas", HostWeb.Gestion, [Id(LineaA)]);

        Assert.Equal(HttpStatusCode.SeeOther, respuesta.StatusCode);
        Assert.Equal($"/logistica/pedidos/{Pedido:D}?hecho=listas", respuesta.Headers.Location!.OriginalString);

        falso.Operacion = Resultado<LineasOperadas>.Fallo(Error(CategoriaDeError.Prohibido, "prohibido"));
        using var rechazada = await Enviar(anfitrion, $"/logistica/pedidos/{Pedido:D}/preparar", HostWeb.Gestion, [Id(LineaA)]);
        var json = JsonDePrueba.Leer(await rechazada.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Forbidden, rechazada.StatusCode);
        Assert.Equal("ECO-PROHIBIDO", json.GetProperty("code").GetString());
    }

    // ---------- El buscador de las listas del personal (web-busqueda-en-listas T19) ----------

    private static PaginaDePedidos Paginada() => new([Resumen(EstadoVisibleDelPedido.ListoParaRecojo)], 2, 20, 45);

    private static Task<AnfitrionWeb> ComoLogisticaConSucursales(GestionDeDespachoFalsa falso) => Iniciar(RolWeb.Logistica, HostWeb.Gestion, s =>
    {
        s.AddSingleton<IGestionDeDespacho>(falso);
        s.AddSingleton<IListaDeSucursales>(new ListaConSucursales());
    });

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-05")]
    public async Task Los_pedidos_de_recojo_buscan_por_texto_y_estado_a_la_vez_y_la_paginacion_los_conserva()
    {
        var falso = new GestionDeRecojoFalsa { Lista = Resultado<PaginaDePedidos>.Exito(Paginada()) };
        await using var anfitrion = await ComoEncargado(falso);

        var (estado, html) = await Pedir(anfitrion, "/sucursal/LIM-01/pedidos?q=+soledad+&estado=listo-para-recojo&pagina=2", HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal(new FiltroDePedidos(EstadoVisibleDelPedido.ListoParaRecojo, 2, 20, "soledad"), falso.UltimoFiltro);
        Assert.Contains("<form method=\"get\" action=\"/sucursal/LIM-01/pedidos\" role=\"search\"", html, StringComparison.Ordinal);
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=pedidos-de-recojo&sucursal=LIM-01\"", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"listo-para-recojo\" selected>", html, StringComparison.Ordinal);
        Assert.Contains("1 aplicado", html, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">45 pedidos</p>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/sucursal/LIM-01/pedidos?q=soledad&estado=listo-para-recojo\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/sucursal/LIM-01/pedidos?q=soledad&estado=listo-para-recojo&pagina=3\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"pagina\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-05")]
    public async Task Los_pedidos_a_domicilio_buscan_por_texto_estado_y_sucursal_a_la_vez_y_la_paginacion_los_conserva()
    {
        var falso = new GestionDeDespachoFalsa { Lista = Resultado<PaginaDePedidos>.Exito(Paginada()) };
        await using var anfitrion = await ComoLogisticaConSucursales(falso);

        var (estado, html) = await Pedir(anfitrion, "/logistica/pedidos?q=soledad&estado=en-transito&sucursal=cusco&pagina=2", HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal(new FiltroDePedidos(EstadoVisibleDelPedido.EnTransito, 2, 20, "soledad", "cusco"), falso.UltimoFiltro);
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=pedidos-a-domicilio\"", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"cusco\" selected>Sucursal Cusco</option>", html, StringComparison.Ordinal);
        Assert.Contains("2 aplicados", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/logistica/pedidos?q=soledad&estado=en-transito&sucursal=cusco&pagina=3\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-06")]
    [InlineData(RolWeb.Encargado, "/sucursal/LIM-01/pedidos")]
    [InlineData(RolWeb.Logistica, "/logistica/pedidos")]
    public async Task Sin_coincidencias_en_las_listas_del_personal_se_ofrece_quitar_la_busqueda_y_los_filtros(RolWeb rol, string ruta)
    {
        var vacia = Resultado<PaginaDePedidos>.Exito(new PaginaDePedidos([], 1, 20, 0));
        await using var anfitrion = await Iniciar(rol, HostWeb.Gestion, s =>
        {
            s.AddSingleton<IGestionDeRecojo>(new GestionDeRecojoFalsa { Lista = vacia });
            s.AddSingleton<IGestionDeDespacho>(new GestionDeDespachoFalsa { Lista = vacia });
        });

        var (_, sinCriterio) = await Pedir(anfitrion, ruta, HostWeb.Gestion);
        var (_, buscada) = await Pedir(anfitrion, ruta + "?q=zzz", HostWeb.Gestion);

        Assert.Contains("Aún no hay pedidos", sinCriterio, StringComparison.Ordinal);
        Assert.DoesNotContain("Sin coincidencias", sinCriterio, StringComparison.Ordinal);
        Assert.Contains("Sin coincidencias", buscada, StringComparison.Ordinal);
        Assert.Contains("Quitar la búsqueda y los filtros", buscada, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData(RolWeb.Encargado, "/sucursal/LIM-01/pedidos?estado=valor-rechazado", "estado", "no existe en esta lista")]
    [InlineData(RolWeb.Encargado, "/sucursal/LIM-01/pedidos?q=valor-rechazado", "texto", "demasiado largo")]
    [InlineData(RolWeb.Logistica, "/logistica/pedidos?estado=valor-rechazado", "estado", "no existe en esta lista")]
    [InlineData(RolWeb.Logistica, "/logistica/pedidos?sucursal=valor-rechazado", "sucursal", "no existe en esta lista")]
    [InlineData(RolWeb.Logistica, "/logistica/pedidos?q=valor-rechazado", "texto", "demasiado largo")]
    public async Task Una_busqueda_del_personal_que_no_se_hace_se_explica_sin_repetir_el_valor(RolWeb rol, string ruta, string campo, string explicacion)
    {
        var rechazo = Resultado<PaginaDePedidos>.Fallo(RechazosDeBusqueda.Campo(campo, campo == "texto" ? ConstructorDeValidacion.DemasiadoLargo : ConstructorDeValidacion.FormatoInvalido));
        await using var anfitrion = await Iniciar(rol, HostWeb.Gestion, s =>
        {
            s.AddSingleton<IGestionDeRecojo>(new GestionDeRecojoFalsa { Lista = rechazo });
            s.AddSingleton<IGestionDeDespacho>(new GestionDeDespachoFalsa { Lista = rechazo });
        });

        var (estado, html) = await Pedir(anfitrion, ruta, HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Contains(explicacion, html, StringComparison.Ordinal);
        Assert.Contains("role=\"search\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("valor-rechazado", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-17")]
    [InlineData(RolWeb.Encargado, "/sucursal/LIM-01/pedidos?q=soledad")]
    [InlineData(RolWeb.Logistica, "/logistica/pedidos?q=soledad")]
    public async Task Si_la_busqueda_del_personal_no_se_puede_hacer_es_servicio_no_disponible(RolWeb rol, string ruta)
    {
        var caido = Resultado<PaginaDePedidos>.Fallo(RechazosDeBusqueda.ServicioNoDisponible());
        await using var anfitrion = await Iniciar(rol, HostWeb.Gestion, s =>
        {
            s.AddSingleton<IGestionDeRecojo>(new GestionDeRecojoFalsa { Lista = caido });
            s.AddSingleton<IGestionDeDespacho>(new GestionDeDespachoFalsa { Lista = caido });
        });

        var (estado, html) = await Pedir(anfitrion, ruta, HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, estado);
        Assert.Contains("ECO-SERVICIO-NO-DISPONIBLE", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Sin coincidencias", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-24")]
    [InlineData("sucursal=cusco")]
    [InlineData("sucursal=cusco&estado=valor-rechazado")]
    [InlineData("sucursal=cusco&pagina=0")]
    [InlineData("sucursal=cusco&otra=1")]
    public async Task Una_sucursal_forzada_en_recojo_llega_a_la_Aplicacion_y_el_rechazo_va_antes_que_el_dato_invalido(string consulta)
    {
        var falso = new GestionDeRecojoFalsa { Lista = Resultado<PaginaDePedidos>.Fallo(Error(CategoriaDeError.Prohibido, "prohibido")) };
        await using var anfitrion = await ComoEncargado(falso);

        var (estado, html) = await Pedir(anfitrion, "/sucursal/LIM-01/pedidos?" + consulta, HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.Forbidden, estado);
        Assert.Equal(["listar:LIM-01"], falso.Llamadas);
        Assert.Equal("cusco", falso.UltimoFiltro!.CodigoDeSucursal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
        Assert.DoesNotContain("valor-rechazado", html, StringComparison.Ordinal);
    }

    // ---------- Los buscadores de la administración (web-busqueda-en-listas T20) ----------

    private static Task<AnfitrionWeb> ComoAdministracionConSucursales(AdministracionFalsa falso) => Iniciar(RolWeb.AdministradorCentral, HostWeb.Gestion, s =>
    {
        s.AddSingleton<IAdministracionDePedidos>(falso);
        s.AddSingleton<IListaDeSucursales>(new ListaConSucursales());
    });

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-05")]
    [Trait("Criterio", "AC-BUS-26")]
    public async Task Los_pedidos_de_la_administracion_buscan_por_texto_estado_y_sucursal_a_la_vez_y_la_paginacion_los_conserva()
    {
        var falso = new AdministracionFalsa { Lista = Resultado<PaginaDePedidos>.Exito(Paginada()) };
        await using var anfitrion = await ComoAdministracionConSucursales(falso);
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, "/administracion/pedidos?q=soledad&estado=en-transito&sucursal=cusco&pagina=2");
        solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        solicitud.Headers.TryAddWithoutValidation("Cookie", AnfitrionConSesion.Cookie(HostWeb.Gestion));

        using var respuesta = await anfitrion.Cliente.SendAsync(solicitud);
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal(new FiltroDePedidos(EstadoVisibleDelPedido.EnTransito, 2, 20, "soledad", "cusco"), falso.UltimoFiltro);
        Assert.Contains("<form method=\"get\" action=\"/administracion/pedidos\" role=\"search\"", html, StringComparison.Ordinal);
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=pedidos\"", html, StringComparison.Ordinal);
        Assert.Contains("Buscar por número, título, ISBN o sucursal", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"cusco\" selected>Sucursal Cusco</option>", html, StringComparison.Ordinal);
        Assert.Contains("2 aplicados", html, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">45 pedidos</p>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/administracion/pedidos?q=soledad&estado=en-transito&sucursal=cusco&pagina=3\"", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    [Trait("Criterio", "AC-BUS-05")]
    public async Task Las_operaciones_fallidas_buscan_por_numero_de_pedido_y_operacion_y_muestran_el_numero()
    {
        var falso = new AdministracionFalsa
        {
            Fallidas = Resultado<PaginaDeOperacionesFallidas>.Exito(new PaginaDeOperacionesFallidas(
                [new OperacionFallidaVisible(Guid.NewGuid(), Pedido, "entrega", null, [], Creado, "A1B2C3D4E5")], 2, 20, 45)),
        };
        await using var anfitrion = await ComoAdministracion(falso);

        var (estado, html) = await Pedir(anfitrion, "/administracion/pedidos/operaciones-fallidas?q=+a1b2+&operacion=entrega&pagina=2", HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Equal(new FiltroDeOperacionesFallidas("a1b2", TipoDeOperacionFallida.Entrega, 2, 20), Assert.Single(falso.Busquedas));
        Assert.Contains(">A1B2C3D4E5</a>", html, StringComparison.Ordinal);
        Assert.Contains("data-bh-sugerencias=\"/sugerencias?lista=operaciones-fallidas\"", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"entrega\" selected>", html, StringComparison.Ordinal);
        Assert.Contains("role=\"status\">45 operaciones fallidas</p>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/administracion/pedidos/operaciones-fallidas?q=a1b2&operacion=entrega&pagina=3\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-06")]
    [InlineData("/administracion/pedidos", "Aún no hay pedidos")]
    [InlineData("/administracion/pedidos/operaciones-fallidas", "No hay operaciones fallidas")]
    public async Task Sin_coincidencias_en_la_administracion_no_es_lo_mismo_que_una_lista_vacia(string ruta, string vacia)
    {
        var falso = new AdministracionFalsa { Lista = Resultado<PaginaDePedidos>.Exito(new PaginaDePedidos([], 1, 20, 0)) };
        await using var anfitrion = await ComoAdministracion(falso);

        var (_, sinCriterio) = await Pedir(anfitrion, ruta, HostWeb.Gestion);
        var (_, buscada) = await Pedir(anfitrion, ruta + "?q=zzz", HostWeb.Gestion);

        Assert.Contains(vacia, sinCriterio, StringComparison.Ordinal);
        Assert.DoesNotContain("Sin coincidencias", sinCriterio, StringComparison.Ordinal);
        Assert.Contains("Sin coincidencias", buscada, StringComparison.Ordinal);
        Assert.Contains($"href=\"{ruta}\"", buscada, StringComparison.Ordinal);
        Assert.Contains("Quitar la búsqueda y los filtros", buscada, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData("/administracion/pedidos?estado=valor-rechazado", "estado", "no existe en esta lista")]
    [InlineData("/administracion/pedidos?q=valor-rechazado", "texto", "demasiado largo")]
    [InlineData("/administracion/pedidos/operaciones-fallidas?operacion=valor-rechazado", "operacion", "no existe en esta lista")]
    [InlineData("/administracion/pedidos/operaciones-fallidas?q=valor-rechazado", "texto", "demasiado largo")]
    public async Task Una_busqueda_de_la_administracion_que_no_se_hace_se_explica_sin_repetir_el_valor(string ruta, string campo, string explicacion)
    {
        var rechazo = RechazosDeBusqueda.Campo(campo, campo == "texto" ? ConstructorDeValidacion.DemasiadoLargo : ConstructorDeValidacion.FormatoInvalido);
        var falso = new AdministracionFalsa { Lista = Resultado<PaginaDePedidos>.Fallo(rechazo), Fallidas = Resultado<PaginaDeOperacionesFallidas>.Fallo(rechazo) };
        await using var anfitrion = await ComoAdministracion(falso);

        var (estado, html) = await Pedir(anfitrion, ruta, HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.BadRequest, estado);
        Assert.Contains(explicacion, html, StringComparison.Ordinal);
        Assert.Contains("role=\"search\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("valor-rechazado", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-17")]
    [InlineData("/administracion/pedidos?q=soledad")]
    [InlineData("/administracion/pedidos/operaciones-fallidas?q=a1b2")]
    public async Task Si_la_busqueda_de_la_administracion_no_se_puede_hacer_es_servicio_no_disponible(string ruta)
    {
        var caido = RechazosDeBusqueda.ServicioNoDisponible();
        var falso = new AdministracionFalsa { Lista = Resultado<PaginaDePedidos>.Fallo(caido), Fallidas = Resultado<PaginaDeOperacionesFallidas>.Fallo(caido) };
        await using var anfitrion = await ComoAdministracion(falso);

        var (estado, html) = await Pedir(anfitrion, ruta, HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, estado);
        Assert.Contains("ECO-SERVICIO-NO-DISPONIBLE", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Sin coincidencias", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<table", html, StringComparison.Ordinal);
    }

    // ---------- Administración ----------

    [Fact]
    [Trait("Criterio", "AC-PED-11")]
    public async Task El_detalle_de_administracion_ofrece_anular_con_la_lista_cerrada_de_motivos_y_reintentar_el_reembolso()
    {
        await using var anfitrion = await ComoAdministracion(new AdministracionFalsa());

        var (estado, html) = await Pedir(anfitrion, $"/administracion/pedidos/{Pedido:D}", HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains($"action=\"/administracion/pedidos/{Pedido:D}/anular\"", html, StringComparison.Ordinal);
        Assert.Contains($"action=\"/administracion/pedidos/{Pedido:D}/reembolso/reintentar\"", html, StringComparison.Ordinal);
        foreach (var motivo in new[] { "value=\"pago-duplicado\"", "value=\"no-recogido\"", "value=\"otro\"" })
        {
            Assert.Contains(motivo, html, StringComparison.Ordinal);
        }

        Assert.Contains($"{FormatoPeruano.Soles(85.50m)} pendiente", html, StringComparison.Ordinal);
        Assert.Contains("/administracion/reembolsos", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"nota\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PED-20")]
    [InlineData(EstadoVisibleDeLaLinea.Anulado, true)]
    [InlineData(EstadoVisibleDeLaLinea.EnPreparacion, false)]
    public async Task Una_anulacion_parcial_se_avisa_solo_si_alguna_linea_quedo_anulada(EstadoVisibleDeLaLinea otraLinea, bool seAvisa)
    {
        var falso = new AdministracionFalsa
        {
            Detalle = Resultado<DetalleDelPedidoDePersonal>.Exito(new DetalleDelPedidoDePersonal(
                Resumen(EstadoVisibleDelPedido.Despachado, TipoDeEntregaVisible.Domicilio),
                12m,
                "Ayacucho",
                [Linea(LineaA, "Cien años de soledad", EstadoVisibleDeLaLinea.Despachado), Linea(LineaB, "Aves sin nido", otraLinea)],
                Contacto(),
                false,
                null,
                PuedeAnular: false)),
        };
        await using var anfitrion = await ComoAdministracion(falso);

        var (_, html) = await Pedir(anfitrion, $"/administracion/pedidos/{Pedido:D}?hecho=anular", HostWeb.Gestion);

        Assert.Equal(seAvisa, html.Contains("Se anularon las líneas que no habían salido", StringComparison.Ordinal));
        Assert.DoesNotContain("El pedido se anuló", html, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-11")]
    public async Task Anular_con_un_motivo_responde_303_y_llama_una_sola_vez()
    {
        var falso = new AdministracionFalsa();
        await using var anfitrion = await ComoAdministracion(falso);

        using var respuesta = await Enviar(anfitrion, $"/administracion/pedidos/{Pedido:D}/anular", HostWeb.Gestion, [new("motivo", "pago-duplicado")]);

        Assert.Equal(HttpStatusCode.SeeOther, respuesta.StatusCode);
        Assert.Equal($"/administracion/pedidos/{Pedido:D}?hecho=anular", respuesta.Headers.Location!.OriginalString);
        Assert.Equal([$"anular:{Pedido:D}:pago-duplicado"], falso.Llamadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PED-12")]
    [InlineData("")]
    [InlineData("motivo=")]
    [InlineData("motivo=otro&nota=texto-libre")]
    [InlineData("motivo=otro&motivo=no-recogido")]
    public async Task Anular_sin_un_motivo_unico_y_sin_campos_extra_es_validacion(string cuerpo)
    {
        var falso = new AdministracionFalsa();
        await using var anfitrion = await ComoAdministracion(falso);
        var campos = cuerpo.Length == 0 ? [] : cuerpo.Split('&').Select(p => p.Split('=')).Select(p => new KeyValuePair<string, string>(p[0], p.Length > 1 ? p[1] : string.Empty)).ToList();

        using var respuesta = await Enviar(anfitrion, $"/administracion/pedidos/{Pedido:D}/anular", HostWeb.Gestion, campos);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Empty(falso.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-12")]
    public async Task Un_motivo_fuera_de_la_lista_lo_rechaza_la_Aplicacion_con_validacion_y_un_pedido_sin_lineas_anulables_es_422()
    {
        var falso = new AdministracionFalsa { Anulacion = Resultado<ResultadoDeAnulacion>.Fallo(Error(CategoriaDeError.Validacion, "validacion-fallida", new ErrorDeCampo("motivo", "no-permitido"))) };
        await using var anfitrion = await ComoAdministracion(falso);

        using var fueraDeLista = await Enviar(anfitrion, $"/administracion/pedidos/{Pedido:D}/anular", HostWeb.Gestion, [new("motivo", "porque-si")]);
        falso.Anulacion = Resultado<ResultadoDeAnulacion>.Fallo(Error(CategoriaDeError.ReglaDeNegocio, "pedido-sin-lineas-anulables"));
        using var sinLineas = await Enviar(anfitrion, $"/administracion/pedidos/{Pedido:D}/anular", HostWeb.Gestion, [new("motivo", "otro")]);

        Assert.Equal(HttpStatusCode.BadRequest, fueraDeLista.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, sinLineas.StatusCode);
        Assert.Equal("ECO-PEDIDO-SIN-LINEAS-ANULABLES", JsonDePrueba.Leer(await sinLineas.Content.ReadAsStringAsync()).GetProperty("code").GetString());
    }

    [Fact]
    [Trait("Criterio", "AC-PED-19")]
    public async Task Reintentar_el_reembolso_responde_303_y_un_rol_sin_permiso_recibe_el_mismo_403()
    {
        var falso = new AdministracionFalsa();
        await using var anfitrion = await ComoAdministracion(falso);

        using var respuesta = await Enviar(anfitrion, $"/administracion/pedidos/{Pedido:D}/reembolso/reintentar", HostWeb.Gestion);

        Assert.Equal(HttpStatusCode.SeeOther, respuesta.StatusCode);
        Assert.Equal($"/administracion/pedidos/{Pedido:D}?hecho=reembolso", respuesta.Headers.Location!.OriginalString);
        Assert.Equal([$"reintentar:{Pedido:D}"], falso.Llamadas);

        falso.Anulacion = Resultado<ResultadoDeAnulacion>.Fallo(Error(CategoriaDeError.Prohibido, "prohibido"));
        using var rechazada = await Enviar(anfitrion, $"/administracion/pedidos/{Pedido:D}/reembolso/reintentar", HostWeb.Gestion);
        Assert.Equal(HttpStatusCode.Forbidden, rechazada.StatusCode);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-19")]
    public async Task Las_operaciones_fallidas_se_listan_con_sus_pasos_y_sin_datos_personales_y_vacias_dicen_que_no_hay()
    {
        var falso = new AdministracionFalsa();
        await using var anfitrion = await ComoAdministracion(falso);
        var (_, vacio) = await Pedir(anfitrion, "/administracion/pedidos/operaciones-fallidas", HostWeb.Gestion);

        falso.Fallidas = Resultado<PaginaDeOperacionesFallidas>.Exito(new PaginaDeOperacionesFallidas(
            [new OperacionFallidaVisible(Guid.NewGuid(), Pedido, "anulacion", "pago-duplicado", ["envios-cancelados", "reservas-liberadas"], Creado)], 1, 20, 1));
        var (estado, html) = await Pedir(anfitrion, "/administracion/pedidos/operaciones-fallidas", HostWeb.Gestion);

        Assert.Contains("No hay operaciones fallidas", vacio, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, estado);
        foreach (var texto in new[] { "Anulación", "pago-duplicado", "envios-cancelados", "reservas-liberadas", $"href=\"/administracion/pedidos/{Pedido:D}\"" })
        {
            Assert.Contains(texto, html, StringComparison.Ordinal);
        }
    }

    // ---------- La sucursal de cada línea (T47) ----------

    private static ResumenDePedido PorSucursal(params string[] sucursales) => Resumen() with { CodigoDeSucursalDeRecojo = null, CodigosDeSucursales = sucursales };

    [Fact]
    [Trait("Criterio", "AC-PED-36")]
    public async Task El_titular_ve_en_el_detalle_y_en_la_lista_la_sucursal_que_atiende_cada_linea_con_su_nombre()
    {
        var resumen = PorSucursal("cusco", "ayacucho");
        var falso = new PedidosDelClienteFalso
        {
            Lista = Resultado<PaginaDePedidos>.Exito(new PaginaDePedidos([resumen], 1, 20, 1)),
            Detalle = Resultado<DetalleDelPedidoDelCliente>.Exito(new DetalleDelPedidoDelCliente(
                resumen, 0m, null, [DeSucursal(LineaA, "El de Cusco", "cusco"), DeSucursal(LineaB, "El de Ayacucho", "ayacucho")], null, false, AlternativaDeCancelacion.Ninguna, null)),
        };
        await using var anfitrion = await Iniciar(RolWeb.Cliente, HostWeb.Tienda, s =>
        {
            s.AddSingleton<IPedidosDelCliente>(falso);
            s.AddSingleton<IListaDeSucursales>(new ListaConSucursales());
        });

        var (_, lista) = await Pedir(anfitrion, "/cuenta/pedidos", HostWeb.Tienda);
        var (_, detalle) = await Pedir(anfitrion, $"/cuenta/pedidos/{Pedido:D}", HostWeb.Tienda);

        Assert.Contains("Atiende: Sucursal Cusco, Sucursal Ayacucho", lista, StringComparison.Ordinal);
        Assert.Matches(@"(?s)El de Cusco.*?Atiende: Sucursal Cusco.*?El de Ayacucho.*?Atiende: Sucursal Ayacucho", detalle);
        Assert.DoesNotContain("Sucursal de origen", detalle, StringComparison.Ordinal);
        Assert.DoesNotContain("Sucursal de recojo</dt>", detalle, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PED-37")]
    public async Task El_encargado_ve_la_sucursal_de_sus_lineas_y_el_origen_solo_cuando_es_otra()
    {
        var falso = new GestionDeRecojoFalsa
        {
            Detalle = Resultado<DetalleDelPedidoDeSucursal>.Exito(new DetalleDelPedidoDeSucursal(
                PorSucursal("ayacucho") with { CodigoDeSucursalDeRecojo = "ayacucho" },
                [DeSucursal(LineaA, "El propio", "ayacucho"), DeSucursal(LineaB, "El trasladado", "ayacucho", fuente: "cusco")])),
        };
        await using var anfitrion = await ComoEncargado(falso);

        var (_, detalle) = await Pedir(anfitrion, $"/sucursal/ayacucho/pedidos/{Pedido:D}", HostWeb.Gestion);

        Assert.Matches(@"(?s)El propio.*?Atiende: ayacucho.*?El trasladado.*?Sucursal de origen cusco.*?Atiende: ayacucho", detalle);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(detalle, "Sucursal de origen"));
    }

    // ---------- Comprobantes (ecommerce-comprobantes T17) ----------

    private static readonly Guid Documento = Guid.Parse("c1000000-0000-0000-0000-000000000001");

    private const string DireccionDeVerificacion = "https://tienda.ejemplo.test/comprobante/0123456789abcdef0123456789abcdef";

    private sealed class ComprobantesFalsos : IComprobantesDelPedido
    {
        public List<string> Llamadas { get; } = [];

        public Resultado<DocumentosDelPedido?> ParaElDetalle { get; set; } = Resultado<DocumentosDelPedido?>.Exito(
            new DocumentosDelPedido(Pedido, [new ResumenDeDocumento(Documento, ClaseDeDocumento.Boleta, "B001-1", Creado, 85.50m, EstadoDeDocumento.Vigente, null)], false));

        public Resultado<DocumentoCompleto> Completo { get; set; } = Resultado<DocumentoCompleto>.Exito(DeBoleta(new AdquirenteDeDocumento("Lectora de Ejemplo", BabelHub.Ecommerce.Application.Carrito.TipoDeDocumentoDeCompra.Dni, "87654321", "Jr. Entrega 45", null, null, null)));

        public Task<Resultado<DocumentosDelPedido?>> ListarParaElDetalle(Guid pedidoId, CancellationToken cancelacion = default) => Task.FromResult(ParaElDetalle);

        public Task<Resultado<DocumentoCompleto>> Abrir(Guid pedidoId, Guid documentoId, CancellationToken cancelacion = default)
        {
            Llamadas.Add($"abrir:{pedidoId:D}:{documentoId:D}");
            return Task.FromResult(Completo);
        }

        public Task<Resultado<DocumentosDelPedido>> Listar(Guid pedidoId, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<Resultado<VerificacionDeDocumento>> Verificar(string? codigo, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<Resultado<IReadOnlyList<NotaPendiente>>> NotasPendientes(CancellationToken cancelacion = default) => Task.FromResult(Pendientes);

        public Resultado<IReadOnlyList<NotaPendiente>> Pendientes { get; set; } = Resultado<IReadOnlyList<NotaPendiente>>.Exito([]);

        public Task<Resultado<ResumenDeDocumento>> Anonimizar(Guid solicitudId, string numero, CancellationToken cancelacion = default) => throw new NotSupportedException();
    }

    private static DocumentoCompleto DeBoleta(AdquirenteDeDocumento? adquirente) => new(
        new ResumenDeDocumento(Documento, ClaseDeDocumento.Boleta, "B001-1", Creado, 85.50m, EstadoDeDocumento.Vigente, null),
        new EmisorDeDocumento("Razón social no configurada — demostración", "RUC no configurado — demostración", "987654321 · atencion@tienda.example"),
        adquirente,
        adquirente is null ? null : "4e7b21d04e7b",
        [new FilaDeDocumento(1, "9786123456789", "Cien años de soledad", 2, 42.75m, 0m, 85.50m)],
        85.50m,
        0m,
        85.50m,
        "OCHENTA Y CINCO CON 50/100 SOLES",
        DireccionDeVerificacion);

    private static Task<AnfitrionWeb> ComoTitularConComprobantes(PedidosDelClienteFalso pedidos, ComprobantesFalsos comprobantes) => AnfitrionConSesion.Iniciar(
        new SesionesWebDePrueba().ConSesionValida(RolWeb.Cliente, null),
        HostWeb.Tienda,
        servicios: s =>
        {
            s.AddSingleton<IListaDeSucursales>(new ListaVacia());
            s.AgregarCabecerasDeSeguridad();
        s.AddSingleton<IPedidosDelCliente>(pedidos);
        s.AddSingleton<IComprobantesDelPedido>(comprobantes);
        s.AddSingleton<IGeneradorDeCodigoQr, BabelHub.Ecommerce.Infrastructure.Web.CodecreteGeneradorDeCodigoQr>();
        },
        antesDeLasRutas: app => app.UsarCabecerasDeSeguridad());

    [Fact]
    [Trait("Criterio", "AC-CPB-11")]
    public async Task El_detalle_enlaza_los_documentos_dice_si_no_hay_comprobante_y_no_pinta_nada_a_quien_no_los_ve()
    {
        var comprobantes = new ComprobantesFalsos();
        await using var anfitrion = await ComoTitularConComprobantes(new PedidosDelClienteFalso(), comprobantes);
        var ruta = $"/cuenta/pedidos/{Pedido:D}";

        var (_, conDocumento) = await Pedir(anfitrion, ruta, HostWeb.Tienda);
        comprobantes.ParaElDetalle = Resultado<DocumentosDelPedido?>.Exito(new DocumentosDelPedido(Pedido, [], true));
        var (_, anterior) = await Pedir(anfitrion, ruta, HostWeb.Tienda);
        comprobantes.ParaElDetalle = Resultado<DocumentosDelPedido?>.Exito(null);
        var (_, sinPermiso) = await Pedir(anfitrion, ruta, HostWeb.Tienda);
        comprobantes.ParaElDetalle = Resultado<DocumentosDelPedido?>.Fallo(Error(CategoriaDeError.NoDisponible, "servicio-no-disponible"));
        var (estado, caido) = await Pedir(anfitrion, ruta, HostWeb.Tienda);

        Assert.Contains($"href=\"{ruta}/comprobantes/{Documento:D}\">Boleta de venta B001-1</a>", conDocumento, StringComparison.Ordinal);
        Assert.Contains("Este pedido no tiene comprobante", anterior, StringComparison.Ordinal);
        Assert.DoesNotContain(">Comprobante</h2>", sinPermiso, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("No podemos mostrar los comprobantes ahora", caido, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-10")]
    [Trait("Criterio", "AC-CPB-11")]
    [Trait("Criterio", "AC-CPB-13")]
    [Trait("Criterio", "AC-CPB-24")]
    public async Task El_documento_completo_se_pinta_con_su_leyenda_y_un_qr_que_otro_lector_lee_sin_cache_ni_referencia()
    {
        var comprobantes = new ComprobantesFalsos();
        await using var anfitrion = await ComoTitularConComprobantes(new PedidosDelClienteFalso(), comprobantes);
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, $"/cuenta/pedidos/{Pedido:D}/comprobantes/{Documento:D}");
        solicitud.Headers.TryAddWithoutValidation("Accept", "text/html");
        solicitud.Headers.TryAddWithoutValidation("Cookie", AnfitrionConSesion.Cookie(HostWeb.Tienda));

        var respuesta = await anfitrion.Cliente.SendAsync(solicitud);
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal([$"abrir:{Pedido:D}:{Documento:D}"], comprobantes.Llamadas);
        foreach (var texto in new[]
        {
            "Boleta de venta", "B001-1", "Razón social no configurada — demostración", "RUC no configurado — demostración", "987654321 · atencion@tienda.example", "Lectora de Ejemplo", "87654321", "Jr. Entrega 45",
            "4e7b21d04e7b", "Cien años de soledad", "9786123456789", "OCHENTA Y CINCO CON 50/100 SOLES", FormatoPeruano.Soles(0m), "(hora de Lima)", DireccionDeVerificacion,
        })
        {
            Assert.Contains(texto, html, StringComparison.Ordinal);
        }

        // Sin RUC configurado, su texto de reemplazo va solo (CPB-09): la etiqueta no se antepone otra vez.
        Assert.DoesNotContain("RUC RUC", html, StringComparison.Ordinal);
        // Con «no-referrer» el navegador enviaría «Origin: null» y un envío se rechazaría: aquí no hay formularios y la sesión se cierra desde «Mi cuenta».
        Assert.DoesNotContain("method=\"post\"", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("href=\"/cuenta\"", html, StringComparison.Ordinal);
        Assert.Equal(2, html.Split("Documento de demostración, sin valor tributario").Length - 1);
        // La parte accesible que se ve en el marcado (el teclado, los 375 px y el contraste los revisa tests/e2e/pedidos/comprobantes.spec.ts): la tabla se desplaza con el teclado y se nombra, y el documento tiene su título.
        Assert.Contains("class=\"bh-tabla\" tabindex=\"0\" role=\"region\" aria-label=\"Detalle del documento (se desplaza en horizontal)\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-labelledby=\"titulo-del-documento\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("SUNAT", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("resolución", html, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(DireccionDeVerificacion, CodigoQrDelSegundoFactorTests.LeerElQr(html).Texto);
        Assert.Contains("aria-label=\"Código QR con la dirección para verificar este documento\"", html, StringComparison.Ordinal);
        Assert.Contains("no-store", respuesta.Headers.CacheControl!.ToString(), StringComparison.Ordinal);
        Assert.Equal("no-referrer", respuesta.Headers.GetValues("Referrer-Policy").Single());
        Assert.Equal("noindex", respuesta.Headers.GetValues("X-Robots-Tag").Single());
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-26")]
    public async Task La_administracion_ve_las_notas_pendientes_con_su_atraso_en_texto()
    {
        var comprobantes = new ComprobantesFalsos();
        await using var anfitrion = await Iniciar(RolWeb.AdministradorCentral, HostWeb.Gestion, s =>
        {
            s.AddSingleton<IAdministracionDePedidos>(new AdministracionFalsa());
            s.AddSingleton<IComprobantesDelPedido>(comprobantes);
        });

        var (_, vacia) = await Pedir(anfitrion, "/administracion/pedidos/notas-pendientes", HostWeb.Gestion);
        comprobantes.Pendientes = Resultado<IReadOnlyList<NotaPendiente>>.Exito([new NotaPendiente(Guid.NewGuid(), Pedido, Creado, true), new NotaPendiente(Guid.NewGuid(), Pedido, Creado, false)]);
        var (estado, llena) = await Pedir(anfitrion, "/administracion/pedidos/notas-pendientes", HostWeb.Gestion);

        Assert.Contains("No hay notas pendientes.", vacia, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains($"href=\"/administracion/pedidos/{Pedido:D}\"", llena, StringComparison.Ordinal);
        Assert.Contains("Atrasada: más de 24 horas", llena, StringComparison.Ordinal);
        Assert.Contains("En reintento", llena, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-12")]
    public async Task Un_documento_anonimizado_lo_dice_y_uno_que_no_se_puede_ver_responde_no_encontrado()
    {
        var comprobantes = new ComprobantesFalsos { Completo = Resultado<DocumentoCompleto>.Exito(DeBoleta(null)) };
        await using var anfitrion = await ComoTitularConComprobantes(new PedidosDelClienteFalso(), comprobantes);
        var ruta = $"/cuenta/pedidos/{Pedido:D}/comprobantes/{Documento:D}";

        var (_, anonimizado) = await Pedir(anfitrion, ruta, HostWeb.Tienda);
        comprobantes.Completo = Resultado<DocumentoCompleto>.Fallo(Error(CategoriaDeError.NoEncontrado, "no-encontrado"));
        var (estado, ajeno) = await Pedir(anfitrion, ruta, HostWeb.Tienda);

        Assert.Contains("Datos anonimizados", anonimizado, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.DoesNotContain("B001-1", ajeno, StringComparison.Ordinal);
    }
}
