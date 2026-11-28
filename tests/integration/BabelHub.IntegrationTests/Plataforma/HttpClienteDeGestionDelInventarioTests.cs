using System.Net;
using System.Text;
using System.Text.Json;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Composicion;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using BabelHub.Shared.Contratos;
using BabelHub.Shared.Contratos.Inventario;
using BabelHub.Shared.Errores;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BabelHub.IntegrationTests.Plataforma;

/// <summary>
/// El cliente de gestión del Inventario (<see cref="IClienteDeGestionDelInventario"/>, <c>web-paneles-de-gestion</c> T13) con la cadena real (resiliencia y manejadores de salida) y un servidor simulado: cada operación sale como la declara el
/// contrato y en nombre de la persona, las respuestas se validan contra lo pedido, una escritura sin clave nunca se repite y rechazo, límite y respuesta perdida se distinguen (PNL-23, PNL-24).
/// </summary>
public sealed class HttpClienteDeGestionDelInventarioTests
{
    private static readonly string SecretoDeUsuario = "usuario-" + Guid.NewGuid().ToString("N");
    private static readonly string TokenDelUsuario = "jwt." + Guid.NewGuid().ToString("N");
    private static readonly string Clave = Guid.NewGuid().ToString("N");

    private static readonly Guid Edicion = Guid.NewGuid();
    private static readonly Guid Traslado = Guid.NewGuid();
    private static readonly DateTimeOffset Instante = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private sealed record Enviada(HttpMethod Metodo, string Ruta, string? Cuerpo, Dictionary<string, string> Cabeceras);

    private sealed class ServidorSimulado(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<Enviada> Enviadas { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var cabeceras = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
            var cuerpo = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Enviadas.Add(new Enviada(request.Method, request.RequestUri!.PathAndQuery, cuerpo, cabeceras));
            return responder(request);
        }
    }

    private sealed class OrigenDePrueba : IOrigenDeSolicitud
    {
        public OrigenDeSolicitud Actual => OrigenDeSolicitud.Desconocido;
    }

    private sealed class TokenDePrueba(string? token) : ITokenDelUsuarioDeLaSesion
    {
        public Task<ValorSecreto?> Actual(CancellationToken cancelacion = default) => Task.FromResult(token is null ? null : new ValorSecreto(token));
    }

    private static ServiceProvider Componer(ServidorSimulado servidor, string? token, int reintentos, int llamadasParaCortar = 100, ILoggerProvider? registros = null)
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging(r =>
        {
            if (registros is not null)
            {
                r.SetMinimumLevel(LogLevel.Trace).AddProvider(registros);
            }
        });
        servicios.AddSingleton(new OpcionesDeCredencialesDeSalida([new(AlcanceDeServicio.OperacionDeUsuario, new ValorSecreto(SecretoDeUsuario))]));
        servicios.AddSingleton<IOrigenDeSolicitud>(new OrigenDePrueba());
        servicios.AddSingleton<ITokenDelUsuarioDeLaSesion>(new TokenDePrueba(token));
        servicios.TryAddTransientDelToken();
        servicios.AgregarClienteDelInventario(new Uri("https://inventario.interno/"), new OpcionesDelClienteDeServicio
        {
            ReintentosMaximos = reintentos,
            RetrasoDelReintento = TimeSpan.FromMilliseconds(1),
            LlamadasMinimasParaCortar = llamadasParaCortar,
            DuracionDelCorte = TimeSpan.FromSeconds(30),
        });
        servicios.AddHttpClient(HttpClienteDelInventario.NombreDelCliente).ConfigurePrimaryHttpMessageHandler(() => servidor);
        return servicios.BuildServiceProvider();
    }

    private static IClienteDeGestionDelInventario Crear(ServidorSimulado servidor, int reintentos = 0, string? token = "el-del-usuario", int llamadasParaCortar = 100) =>
        Componer(servidor, token == "el-del-usuario" ? TokenDelUsuario : token, reintentos, llamadasParaCortar).GetRequiredService<IClienteDeGestionDelInventario>();

    private static HttpResponseMessage Json(object cuerpo, HttpStatusCode estado = HttpStatusCode.OK) =>
        new(estado) { Content = new StringContent(cuerpo as string ?? JsonSerializer.Serialize(cuerpo, cuerpo.GetType(), Web), Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Problema(HttpStatusCode estado, string codigo) =>
        Json(new ProblemaDto { Status = (int)estado, Code = codigo, Title = "texto remoto", Detail = "detalle remoto", TraceId = "t" }, estado);

    private static FuenteDetalleDto Detalle(string codigo = "ayacucho", int fisico = 20, string? contacto = null) => new(codigo, "Ayacucho", "ayacucho", contacto, false, fisico, 3, 17);

    private static AjusteRegistradoDto Ajuste(string codigo = "ayacucho", string motivo = MotivosDeAjuste.Merma, Guid? edicion = null) =>
        new(Guid.NewGuid(), codigo, edicion ?? Edicion, motivo, Guid.NewGuid(), Instante, 9, 7, "se mojaron", null);

    private static TrasladoDto UnTraslado(string estado = EstadosDeTraslado.Solicitado, Guid? id = null, string origen = "ayacucho", string destino = "cusco", int cantidad = 2) =>
        new(id ?? Traslado, Edicion, cantidad, origen, destino, estado, "reposición", null, null, false, "GR-1", Instante, new DateOnly(2026, 12, 1), 42);

    private static PaginaDto<T> Pagina<T>(params T[] elementos) => new(elementos, 1, 20, elementos.Length);

    private static AjusteARegistrar Merma() => new("ayacucho", Edicion, MotivoDeAjusteDeGestion.Merma, 2, null, "se mojaron");

    private static SolicitudDeTraslado Solicitud() => new(Edicion, 2, "ayacucho", "cusco", "reposición");

    /// <summary>Cada operación del puerto: su nombre en el contrato, la llamada, la ruta esperada y la respuesta correcta.</summary>
    private static readonly Dictionary<string, (Func<IClienteDeGestionDelInventario, Task<ResultadoDelInventario>> Llamar, string Ruta, Func<HttpResponseMessage> Correcta)> Operaciones = new(StringComparer.Ordinal)
    {
        ["inventario.fuentes.listar"] = (async c => await c.ListarFuentes(), "/fuentes", () => Json(new ListaDeFuentesDto([new FuenteDto("ayacucho", "Ayacucho", "ayacucho", true)]))),
        ["inventario.fuentes.consultar"] = (async c => await c.ConsultarFuente("ayacucho"), "/fuentes/ayacucho", () => Json(Detalle())),
        ["inventario.fuentes.registrar"] = (async c => await c.RegistrarFuente(new FuenteARegistrar("ayacucho", "Ayacucho", "ayacucho", "987654321")), "/fuentes", () => Json(Detalle(), HttpStatusCode.Created)),
        ["inventario.fuentes.editar"] = (async c => await c.EditarFuente("ayacucho", new CambiosDeFuente("Ayacucho", "ayacucho", null)), "/fuentes/ayacucho", () => Json(Detalle())),
        ["inventario.fuentes.designar-recepcion"] = (c => c.DesignarFuenteDeRecepcion("ayacucho"), "/fuentes-de-recepcion", () => new HttpResponseMessage(HttpStatusCode.NoContent)),
        ["inventario.fuentes.existencias"] = (async c => await c.ListarExistencias("ayacucho", new FiltroDeExistenciasDeGestion()), "/fuentes/ayacucho/existencias?pagina=1&tamano=20",
            () => Json(Pagina(new ExistenciaDto(Edicion, 5, 1, 4, EstadosDeStock.Normal, 3)))),
        ["inventario.unidades-vendidas.consultar"] = (async c => await c.ConsultarUnidadesVendidas("ayacucho"), "/unidades-vendidas?codigoDeFuente=ayacucho",
            () => Json(new UnidadesVendidasDto(30, 5, [new UnidadesDeFuenteDto("ayacucho", 5)]))),
        ["inventario.rutas.listar"] = (async c => await c.ListarRutas(), "/rutas", () => Json(new ListaDeRutasDto([new RutaDto("ayacucho", "cusco", 3)]))),
        ["inventario.rutas.definir"] = (async c => await c.DefinirRuta("ayacucho", "cusco", 3), "/rutas/ayacucho/cusco", () => Json(new RutaDto("ayacucho", "cusco", 3))),
        ["inventario.ajustes.registrar"] = (async c => await c.RegistrarAjuste(Merma(), Clave), "/ajustes", () => Json(Ajuste(), HttpStatusCode.Created)),
        ["inventario.ajustes.historial"] = (async c => await c.ListarAjustes("ayacucho", null, 1, 20), "/ajustes?codigoDeFuente=ayacucho&pagina=1&tamano=20", () => Json(Pagina(Ajuste()))),
        ["inventario.traslados.listar"] = (async c => await c.ListarTraslados(new FiltroDeTrasladosDeGestion()), "/traslados?pagina=1&tamano=20", () => Json(Pagina(UnTraslado()))),
        ["inventario.traslados.sugerir-numeros"] = (async c => await c.SugerirNumerosDeTraslado("TR-00"), "/traslados/sugerencias?numero=TR-00", () => Json(new SugerenciasDeNumeroDto(["TR-0042"]))),
        ["inventario.traslados.resumen"] = (async c => await c.ConsultarResumenDeTraslados(Instante.AddDays(-30), Instante, "ayacucho"),
            "/traslados/resumen?desde=2026-10-29T15:00:00.0000000Z&hasta=2026-11-28T15:00:00.0000000Z&codigoDeFuente=ayacucho",
            () => Json(new ResumenDeTrasladosDto([new FilaDeResumenDeTrasladosDto("ayacucho", EstadosDeTraslado.Recibido, 2, 1)]))),
        ["inventario.traslados.consultar"] = (async c => await c.ConsultarTraslado(Traslado), $"/traslados/{Traslado:D}", () => Json(UnTraslado())),
        ["inventario.traslados.origenes-posibles"] = (async c => await c.ConsultarOrigenesPosibles(Edicion, "cusco"), $"/ediciones/{Edicion:D}/origenes-posibles?codigoDeDestino=cusco",
            () => Json(new OrigenesPosiblesDto([new OrigenPosibleDto("ayacucho", "Ayacucho")]))),
        ["inventario.traslados.solicitar"] = (async c => await c.SolicitarTraslado(Solicitud()), "/traslados", () => Json(UnTraslado(), HttpStatusCode.Created)),
        ["inventario.traslados.aprobar"] = (async c => await c.AprobarTraslado(Traslado), $"/traslados/{Traslado:D}/aprobar", () => Json(UnTraslado(EstadosDeTraslado.Aprobado))),
        ["inventario.traslados.rechazar"] = (async c => await c.RechazarTraslado(Traslado, "no hay"), $"/traslados/{Traslado:D}/rechazar", () => Json(UnTraslado(EstadosDeTraslado.Rechazado))),
        ["inventario.traslados.cancelar"] = (async c => await c.CancelarTraslado(Traslado, "no va"), $"/traslados/{Traslado:D}/cancelar", () => Json(UnTraslado(EstadosDeTraslado.Cancelado))),
        ["inventario.traslados.despachar"] = (async c => await c.DespacharTraslado(Traslado), $"/traslados/{Traslado:D}/despachar", () => Json(UnTraslado(EstadosDeTraslado.EnTransito))),
        ["inventario.traslados.recibir"] = (async c => await c.RecibirTraslado(Traslado), $"/traslados/{Traslado:D}/recibir", () => Json(UnTraslado(EstadosDeTraslado.Recibido))),
        ["inventario.traslados.registrar-guia"] = (async c => await c.RegistrarGuiaDeTraslado(Traslado, "GR-1"), $"/traslados/{Traslado:D}/guia", () => Json(UnTraslado(EstadosDeTraslado.Aprobado))),
    };

    public static TheoryData<string> Todas() => [.. Operaciones.Keys];

    public static TheoryData<string> EscriturasSinClave() => [.. Operaciones.Keys.Where(n => n != "inventario.ajustes.registrar" && !DelContrato(n).EsLectura)];

    public static TheoryData<string> Lecturas() => [.. Operaciones.Keys.Where(n => DelContrato(n).EsLectura)];

    private static OperacionDeContrato DelContrato(string nombre) => OperacionesDelInventario.Todas.Single(o => o.Nombre == nombre);

    [Theory]
    [MemberData(nameof(Todas))]
    public async Task CadaOperacionSaleComoLaDeclaraElContrato_EnNombreDeLaPersonaYSinCabecerasDeActor(string nombre)
    {
        var (llamar, ruta, correcta) = Operaciones[nombre];
        var servidor = new ServidorSimulado(_ => correcta());
        var contrato = DelContrato(nombre);

        var resultado = await llamar(Crear(servidor));

        Assert.True(resultado.Exitosa);
        var enviada = Assert.Single(servidor.Enviadas);
        Assert.Equal(contrato.Metodo, enviada.Metodo.Method);
        Assert.Equal(RutasDeServicio.Inventario + ruta, enviada.Ruta);
        Assert.Equal(SecretoDeUsuario, enviada.Cabeceras[CredencialesDeSalidaHandler.CabeceraDeCredencial]);
        Assert.Equal("Bearer " + TokenDelUsuario, enviada.Cabeceras["Authorization"]);
        Assert.DoesNotContain(enviada.Cabeceras.Keys, k => k.StartsWith("X-Actor", StringComparison.OrdinalIgnoreCase) || k.StartsWith("X-Rol", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(contrato.RequiereClaveDeIdempotencia, enviada.Cabeceras.ContainsKey(CabecerasDeServicio.ClaveDeIdempotencia));
        Assert.Equal(contrato.Solicitud is not null, enviada.Cuerpo is not null);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-16")]
    public async Task LaBusquedaViajaConLosNombresDelContrato_YElNumeroCodificado()
    {
        var servidor = new ServidorSimulado(s => Json(s.RequestUri!.AbsolutePath.EndsWith("/ajustes", StringComparison.Ordinal) ? new PaginaDto<AjusteRegistradoDto>([], 1, 20, 0) : new PaginaDto<TrasladoDto>([], 1, 20, 0)));
        var cliente = Crear(servidor);
        Guid[] ediciones = [Guid.NewGuid(), Guid.NewGuid()];

        await cliente.ListarTraslados(new FiltroDeTrasladosDeGestion(Numero: "tr-0 &=%", EdicionIds: ediciones, SucursalesCoincidentes: ["cusco", "lima"]));
        await cliente.ListarAjustesDeEdiciones("ayacucho", ediciones, MotivoDeAjusteDeGestion.Merma, 1, 20);

        Assert.Equal(
            [
                $"{RutasDeServicio.Inventario}/traslados?edicionId={ediciones[0]:D}&edicionId={ediciones[1]:D}&numero=tr-0%20%26%3D%25&sucursalCoincidente=cusco&sucursalCoincidente=lima&pagina=1&tamano=20",
                $"{RutasDeServicio.Inventario}/ajustes?codigoDeFuente=ayacucho&motivo=merma&edicionId={ediciones[0]:D}&edicionId={ediciones[1]:D}&pagina=1&tamano=20",
            ],
            servidor.Enviadas.Select(e => e.Ruta));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-17")]
    public async Task UnaRespuestaQueNoCumpleLaBusquedaNoSeMuestra()
    {
        var servidor = new ServidorSimulado(s => s.RequestUri!.AbsolutePath switch
        {
            var r when r.EndsWith("/ajustes", StringComparison.Ordinal) => Json(Pagina(Ajuste())),
            var r when r.EndsWith("/sugerencias", StringComparison.Ordinal) => Json(new SugerenciasDeNumeroDto(["TR-0042", "TR-9999"])),
            _ => Json(Pagina(UnTraslado())),
        });
        var cliente = Crear(servidor);

        var porNumero = await cliente.ListarTraslados(new FiltroDeTrasladosDeGestion(Numero: "TR-9"));
        var porSuNumero = await cliente.ListarTraslados(new FiltroDeTrasladosDeGestion(Numero: "tr-00"));
        var porSucursal = await cliente.ListarTraslados(new FiltroDeTrasladosDeGestion(SucursalesCoincidentes: ["cusco"]));
        var ajustes = await cliente.ListarAjustesDeEdiciones("ayacucho", [Guid.NewGuid()], null, 1, 20);
        var numeros = await cliente.SugerirNumerosDeTraslado("TR-00");

        Assert.Equal((false, true, true), (porNumero.Exitosa, porSuNumero.Exitosa, porSucursal.Exitosa));
        Assert.False(ajustes.Exitosa);
        Assert.False(numeros.Exitosa);
        await Assert.ThrowsAsync<ArgumentException>(() => cliente.ListarAjustesDeEdiciones("ayacucho", [], null, 1, 20));
        await Assert.ThrowsAsync<ArgumentException>(() => cliente.ListarTraslados(new FiltroDeTrasladosDeGestion(EdicionIds: [.. Enumerable.Range(0, 51).Select(_ => Guid.NewGuid())])));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-23")]
    public async Task ElTextoBuscadoNoLlegaALosRegistrosDelCliente_AunConElInventarioCaido()
    {
        const string Marca = "ZQX9137MARCA";
        var registros = new RegistrosCapturados();
        var servidor = new ServidorSimulado(_ => Problema(HttpStatusCode.ServiceUnavailable, "INV-SERVICIO-NO-DISPONIBLE"));
        using var proveedor = Componer(servidor, TokenDelUsuario, reintentos: 1, registros: registros);
        var cliente = proveedor.GetRequiredService<IClienteDeGestionDelInventario>();

        var lista = await cliente.ListarTraslados(new FiltroDeTrasladosDeGestion(Numero: Marca));
        var sugerencias = await cliente.SugerirNumerosDeTraslado(Marca);

        Assert.Equal((EstadoDeLlamadaAlInventario.NoDisponible, EstadoDeLlamadaAlInventario.NoDisponible), (lista.Estado, sugerencias.Estado));
        Assert.NotEmpty(registros.Lineas);
        Assert.DoesNotContain(registros.Lineas, l => l.Contains(Marca, StringComparison.OrdinalIgnoreCase));
    }

    private sealed class RegistrosCapturados : ILoggerProvider, ILogger
    {
        public System.Collections.Concurrent.ConcurrentQueue<string> Lineas { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Lineas.Enqueue(formatter(state, exception) + exception);

        public void Dispose()
        {
        }
    }

    [Fact]
    public async Task LosFiltrosViajanEnLaConsultaConLosNombresDelContrato()
    {
        var servidor = new ServidorSimulado(s => s.RequestUri!.AbsolutePath.EndsWith("/existencias", StringComparison.Ordinal)
            ? Json(new PaginaDto<ExistenciaDto>([], 2, 50, 0))
            : s.RequestUri.AbsolutePath.EndsWith("/ajustes", StringComparison.Ordinal) ? Json(new PaginaDto<AjusteRegistradoDto>([], 3, 10, 0)) : Json(new PaginaDto<TrasladoDto>([], 1, 21, 0)));
        var cliente = Crear(servidor);
        Guid[] ediciones = [Guid.NewGuid(), Guid.NewGuid()];

        await cliente.ListarExistencias("ayacucho", new FiltroDeExistenciasDeGestion(ediciones, EstadoDeStockDeGestion.Bajo, true, 2, 50));
        await cliente.ListarAjustes("ayacucho", MotivoDeAjusteDeGestion.CorreccionDeConteo, 3, 10);
        await cliente.ListarTraslados(new FiltroDeTrasladosDeGestion(EstadoDeTrasladoDeGestion.EnTransito, "lima", "ayacucho", "cusco", false, 48, true, 1, 21));

        Assert.Equal(
            [
                $"{RutasDeServicio.Inventario}/fuentes/ayacucho/existencias?edicionId={ediciones[0]:D}&edicionId={ediciones[1]:D}&estado=bajo&conFisico=true&pagina=2&tamano=50",
                $"{RutasDeServicio.Inventario}/ajustes?codigoDeFuente=ayacucho&motivo=correccion-de-conteo&pagina=3&tamano=10",
                $"{RutasDeServicio.Inventario}/traslados?estado=en-transito&codigoDeFuente=lima&codigoDeOrigen=ayacucho&codigoDeDestino=cusco&vinculado=false&demoraMinimaHoras=48&orden=antiguos&pagina=1&tamano=21",
            ],
            servidor.Enviadas.Select(e => e.Ruta));
    }

    [Fact]
    public async Task LosValoresSeTraducenALosModelosDelPuerto()
    {
        var pedido = Guid.NewGuid();
        var cliente = Crear(new ServidorSimulado(s => s.RequestUri!.AbsolutePath switch
        {
            var r when r.EndsWith("/existencias", StringComparison.Ordinal) => Json(Pagina(new ExistenciaDto(Edicion, 2, 2, 0, EstadosDeStock.SinStock))),
            var r when r.EndsWith("/fuentes/ayacucho", StringComparison.Ordinal) => Json(Detalle(contacto: "987654321")),
            _ => Json(UnTraslado() with { PedidoId = pedido, Numero = null }),
        }));

        var existencia = Assert.Single((await cliente.ListarExistencias("ayacucho", new FiltroDeExistenciasDeGestion())).Valor.Elementos);
        var fuente = (await cliente.ConsultarFuente("ayacucho")).Valor;
        var traslado = (await cliente.ConsultarTraslado(Traslado)).Valor;

        // Sin «vendidas30» en la respuesta no hay cifra: nunca cero por omisión (PNL-23).
        Assert.Equal(new ExistenciaDeGestion(Edicion, 2, 2, 0, EstadoDeStockDeGestion.SinStock, null), existencia);
        Assert.Equal(new FuenteConTotales("ayacucho", "Ayacucho", "ayacucho", false, 20, 3, 17, "987654321"), fuente);
        Assert.Equal(new TrasladoDeGestion(Traslado, null, Edicion, 2, "ayacucho", "cusco", EstadoDeTrasladoDeGestion.Solicitado, "reposición", null, pedido, false, "GR-1", Instante, new DateOnly(2026, 12, 1)), traslado);
    }

    public static TheoryData<string, string> RespuestasQueNoCumplen()
    {
        static string Texto<T>(T valor) => JsonSerializer.Serialize(valor, Web);
        return new TheoryData<string, string>
        {
            { "inventario.fuentes.consultar", Texto(Detalle("cusco")) },
            { "inventario.fuentes.consultar", Texto(Detalle(fisico: -1)) },
            // Un total que falta no es un cero.
            { "inventario.fuentes.consultar", """{"codigo":"ayacucho","nombre":"Ayacucho","region":"ayacucho","contactoDeNotificacion":null,"esFuenteDeRecepcion":false,"reservadoTotal":3,"vendibleTotal":17}""" },
            { "inventario.fuentes.listar", "{}" },
            { "inventario.fuentes.existencias", Texto(Pagina(new ExistenciaDto(Edicion, 5, 1, 4, "mucho"))) },
            { "inventario.fuentes.existencias", Texto(Pagina(new ExistenciaDto(Edicion, 5, 1, -4, EstadosDeStock.Normal))) },
            { "inventario.unidades-vendidas.consultar", Texto(new UnidadesVendidasDto(30, 5, [new UnidadesDeFuenteDto("cusco", 5)])) },
            { "inventario.rutas.definir", Texto(new RutaDto("ayacucho", "lima", 3)) },
            { "inventario.rutas.listar", Texto(new ListaDeRutasDto([new RutaDto("ayacucho", "cusco", 0)])) },
            { "inventario.ajustes.registrar", Texto(Ajuste("cusco")) },
            { "inventario.ajustes.registrar", Texto(Ajuste(edicion: Guid.NewGuid())) },
            { "inventario.ajustes.historial", Texto(Pagina(Ajuste("cusco"))) },
            { "inventario.ajustes.historial", Texto(Pagina(Ajuste(motivo: "capricho"))) },
            { "inventario.traslados.listar", Texto(Pagina(UnTraslado("perdido"))) },
            { "inventario.traslados.resumen", Texto(new ResumenDeTrasladosDto([new FilaDeResumenDeTrasladosDto("cusco", EstadosDeTraslado.Recibido, 2, 1)])) },
            { "inventario.traslados.resumen", Texto(new ResumenDeTrasladosDto([new FilaDeResumenDeTrasladosDto("ayacucho", "perdido", 2, 1)])) },
            { "inventario.traslados.resumen", Texto(new ResumenDeTrasladosDto([new FilaDeResumenDeTrasladosDto("ayacucho", EstadosDeTraslado.Recibido, -2, 1)])) },
            { "inventario.traslados.consultar", Texto(UnTraslado(id: Guid.NewGuid())) },
            { "inventario.traslados.solicitar", Texto(UnTraslado(cantidad: 3)) },
            { "inventario.traslados.aprobar", Texto(UnTraslado(id: Guid.NewGuid())) },
            { "inventario.traslados.origenes-posibles", Texto(new OrigenesPosiblesDto([new OrigenPosibleDto("cusco", "Cusco")])) },
            { "inventario.traslados.despachar", "<html>proxy</html>" },
        };
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-23")]
    [MemberData(nameof(RespuestasQueNoCumplen))]
    public async Task UnaRespuestaQueNoCumpleElContratoONoEsLoPedido_EsNoDisponible(string nombre, string cuerpo)
    {
        var exito = (HttpStatusCode)DelContrato(nombre).CodigoDeExito;
        var cliente = Crear(new ServidorSimulado(_ => Json(cuerpo, exito)));

        var resultado = await Operaciones[nombre].Llamar(cliente);

        Assert.Equal(EstadoDeLlamadaAlInventario.NoDisponible, resultado.Estado);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-24")]
    [MemberData(nameof(Todas))]
    public async Task UnaRespuestaPerdidaOUn503_EsNoDisponibleEnTodaOperacion_SalvoElAjusteConElCodigoDelInventario(string nombre)
    {
        var llamar = Operaciones[nombre].Llamar;

        var perdida = await llamar(Crear(new ServidorSimulado(_ => throw new HttpRequestException("corte"))));
        var sinServicio = await llamar(Crear(new ServidorSimulado(_ => Problema(HttpStatusCode.ServiceUnavailable, CodigosDeErrorDelInventario.ServicioNoDisponible))));
        var otroExito = await llamar(Crear(new ServidorSimulado(_ => new HttpResponseMessage(HttpStatusCode.Accepted))));

        Assert.Equal((EstadoDeLlamadaAlInventario.NoDisponible, EstadoDeLlamadaAlInventario.NoDisponible), (perdida.Estado, otroExito.Estado));
        if (nombre == "inventario.ajustes.registrar")
        {
            Assert.Equal((EstadoDeLlamadaAlInventario.Rechazada, CodigosDeErrorDelInventario.ServicioNoDisponible), (sinServicio.Estado, sinServicio.Codigo));
        }
        else
        {
            Assert.Equal(EstadoDeLlamadaAlInventario.NoDisponible, sinServicio.Estado);
        }
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-24")]
    [InlineData(HttpStatusCode.InternalServerError, "INV-SERVICIO-NO-DISPONIBLE")]
    [InlineData(HttpStatusCode.BadGateway, "INV-SERVICIO-NO-DISPONIBLE")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "INV-ERROR-INTERNO")]
    public async Task ElAjusteConOtro5xx_QuedaSinConfirmar(HttpStatusCode estado, string codigo)
    {
        var resultado = await Crear(new ServidorSimulado(_ => Problema(estado, codigo))).RegistrarAjuste(Merma(), Clave);

        Assert.Equal(EstadoDeLlamadaAlInventario.NoDisponible, resultado.Estado);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-24")]
    [MemberData(nameof(EscriturasSinClave))]
    public async Task UnaEscrituraSinClaveNoSeRepiteNunca_TampocoSiEsUnPut(string nombre)
    {
        var caida = new ServidorSimulado(_ => throw new HttpRequestException("corte"));
        var sinServicio = new ServidorSimulado(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        await Operaciones[nombre].Llamar(Crear(caida, reintentos: 2));
        await Operaciones[nombre].Llamar(Crear(sinServicio, reintentos: 2));

        Assert.Single(caida.Enviadas);
        Assert.Single(sinServicio.Enviadas);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-23")]
    [MemberData(nameof(Lecturas))]
    public async Task UnaLecturaSeReintenta(string nombre)
    {
        var servidor = new ServidorSimulado(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        await Operaciones[nombre].Llamar(Crear(servidor, reintentos: 2));

        Assert.Equal(3, servidor.Enviadas.Count);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-24")]
    public async Task ElAjusteSeReintentaConLaMismaClave()
    {
        var intentos = 0;
        var servidor = new ServidorSimulado(_ => ++intentos < 3 ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : Json(Ajuste(), HttpStatusCode.Created));

        var resultado = await Crear(servidor, reintentos: 2).RegistrarAjuste(Merma(), Clave);

        Assert.True(resultado.Exitosa);
        Assert.Equal([Clave, Clave, Clave], servidor.Enviadas.Select(e => e.Cabeceras[CabecerasDeServicio.ClaveDeIdempotencia]));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "INV-VALIDACION-INVALIDA")]
    [InlineData(HttpStatusCode.Unauthorized, "INV-NO-AUTENTICADO")]
    [InlineData(HttpStatusCode.Forbidden, "INV-PROHIBIDO")]
    [InlineData(HttpStatusCode.NotFound, "INV-NO-ENCONTRADO")]
    [InlineData(HttpStatusCode.Conflict, "INV-TRASLADO-ESTADO-INVALIDO")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "INV-SIN-CAMBIOS")]
    public async Task UnRechazoLlegaConSuCodigoEstable_SinElTextoRemoto(HttpStatusCode estado, string codigo)
    {
        var resultado = await Crear(new ServidorSimulado(_ => Problema(estado, codigo))).AprobarTraslado(Traslado);

        Assert.Equal((EstadoDeLlamadaAlInventario.Rechazada, codigo, (int?)estado), (resultado.Estado, resultado.Codigo, resultado.EstadoHttp));
    }

    [Fact]
    public async Task UnDatoInvalidoTraeSusCamposYUnConteoMenorQueLoReservado_LosPedidosYSuTotal()
    {
        var pedidos = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var invalido = new ProblemaDto { Status = 422, Code = CodigosDeErrorDelInventario.ValidacionInvalida, Errores = [new ErrorDeCampoDto("cantidad", "fuera-de-rango")] };
        var conteo = new ProblemaDeConteoDto { Status = 422, Code = CodigosDeErrorDelInventario.ConteoMenorQueReservas, PedidosQueReservan = pedidos, TotalDePedidos = 22 };

        var delDato = await Crear(new ServidorSimulado(_ => Json(invalido, HttpStatusCode.UnprocessableEntity))).RegistrarAjuste(Merma(), Clave);
        var delConteo = await Crear(new ServidorSimulado(_ => Json(conteo, HttpStatusCode.UnprocessableEntity))).RegistrarAjuste(Merma(), Clave);

        Assert.Equal([new ErrorDeCampo("cantidad", "fuera-de-rango")], delDato.CamposInvalidos);
        Assert.Null(delDato.Conteo);
        Assert.Equal(pedidos, delConteo.Conteo!.PedidoIds);
        Assert.Equal(22, delConteo.Conteo.TotalDePedidos);
        Assert.Null(delConteo.CamposInvalidos);
    }

    [Fact]
    public async Task UnLimiteTraeSuEspera()
    {
        var limite = new RespuestaDeLimiteDto { Status = 429, Code = CodigosDeErrorDelInventario.LimiteExcedido, Motivo = "inventario-por-usuario", RetryAfterSeconds = 40, DisponibleDesde = Instante };

        var resultado = await Crear(new ServidorSimulado(_ => Json(limite, HttpStatusCode.TooManyRequests))).ListarExistencias("ayacucho", new FiltroDeExistenciasDeGestion());

        Assert.Equal(EstadoDeLlamadaAlInventario.LimiteExcedido, resultado.Estado);
        Assert.Equal(new RechazoPorLimiteDelInventario("inventario-por-usuario", 40, Instante), resultado.Limite);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-11")]
    [InlineData("inventario.ajustes.registrar")]
    [InlineData("inventario.fuentes.existencias")]
    public async Task UnLimiteConRetryAfterNoSeReintentaNiAbreElCortacircuitos(string nombre)
    {
        var servidor = new ServidorSimulado(_ =>
        {
            var respuesta = Json(
                new RespuestaDeLimiteDto { Status = 429, Code = CodigosDeErrorDelInventario.LimiteExcedido, Motivo = "inventario-por-usuario", RetryAfterSeconds = 1800, DisponibleDesde = Instante },
                HttpStatusCode.TooManyRequests);
            respuesta.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(1800));
            return respuesta;
        });
        var cliente = Crear(servidor, reintentos: 2, llamadasParaCortar: 2);

        var resultados = new List<ResultadoDelInventario>();
        for (var i = 0; i < 4; i++)
        {
            resultados.Add(await Operaciones[nombre].Llamar(cliente));
        }

        Assert.All(resultados, r => Assert.Equal((EstadoDeLlamadaAlInventario.LimiteExcedido, 1800), (r.Estado, r.Limite!.EsperaEnSegundos)));
        Assert.Equal(4, servidor.Enviadas.Count);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-23")]
    public async Task ConElInventarioCaidoElCortacircuitosDejaDeLlamarYSigueSiendoNoDisponible()
    {
        var servidor = new ServidorSimulado(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var cliente = Crear(servidor, llamadasParaCortar: 2);

        var resultados = new List<EstadoDeLlamadaAlInventario>();
        for (var i = 0; i < 4; i++)
        {
            resultados.Add((await cliente.ListarFuentes()).Estado);
        }

        Assert.All(resultados, e => Assert.Equal(EstadoDeLlamadaAlInventario.NoDisponible, e));
        Assert.Equal(2, servidor.Enviadas.Count);
    }

    [Theory]
    [MemberData(nameof(Todas))]
    public async Task SinSesionNoSaleNingunaOperacion(string nombre)
    {
        var servidor = new ServidorSimulado(_ => Operaciones[nombre].Correcta());

        var resultado = await Operaciones[nombre].Llamar(Crear(servidor, token: null));

        Assert.Equal(EstadoDeLlamadaAlInventario.NoDisponible, resultado.Estado);
        Assert.Empty(servidor.Enviadas);
    }

    [Fact]
    public async Task UnCodigoQueNoEsDeSucursalUnIdentificadorVacioOUnaClaveMalFormada_NoSalen()
    {
        var servidor = new ServidorSimulado(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var cliente = Crear(servidor);
        Func<Task>[] llamadas =
        [
            () => cliente.ConsultarFuente("../fuentes"),
            () => cliente.ListarExistencias("a/b", new FiltroDeExistenciasDeGestion()),
            () => cliente.ListarExistencias("ayacucho", new FiltroDeExistenciasDeGestion([.. Enumerable.Range(0, 51).Select(_ => Guid.NewGuid())])),
            () => cliente.ListarExistencias("ayacucho", new FiltroDeExistenciasDeGestion(Tamano: 101)),
            () => cliente.DefinirRuta("ayacucho", "cusco?x=1", 3),
            () => cliente.ListarAjustes("ayacucho", null, 0, 20),
            () => cliente.ListarTraslados(new FiltroDeTrasladosDeGestion(CodigoDeDestino: "a b")),
            () => cliente.ConsultarTraslado(Guid.Empty),
            () => cliente.ConsultarOrigenesPosibles(Guid.Empty, "cusco"),
            () => cliente.RegistrarAjuste(Merma(), "corta"),
        ];

        foreach (var llamada in llamadas)
        {
            await Assert.ThrowsAnyAsync<ArgumentException>(llamada);
        }

        Assert.Empty(servidor.Enviadas);
    }

    [Fact]
    public void ElAnfitrionComponeElAdaptadorReal_YElDoblePendienteNoLoPisa()
    {
        var servicios = new ServiceCollection();
        servicios.AgregarClienteDelInventario(new Uri("https://inventario.interno/"));
        servicios.AgregarContratosPendientesDeLosPaneles(esProduccion: false);

        Assert.Equal(typeof(HttpClienteDeGestionDelInventario), Assert.Single(servicios, d => d.ServiceType == typeof(IClienteDeGestionDelInventario)).ImplementationType);
    }
}
