using System.Net;
using System.Text.Json;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using BabelHub.IntegrationTests.Plataforma;
using BabelHub.IntegrationTests.Reservas;
using BabelHub.Shared.Contratos;
using BabelHub.Shared.Contratos.Inventario;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Traslados;

/// <summary>
/// <c>ecommerce-indicadores</c> T02: <c>GET /traslados/resumen</c> y las existencias totales por sucursal, por HTTP, con PostgreSQL real, el rol real de la aplicación (con su política de filas) y la cadena real de credenciales.
/// </summary>
public sealed class ApiDelResumenDeTrasladosTests(PostgresDeReservasFixture bd) : IClassFixture<PostgresDeReservasFixture>, IAsyncLifetime
{
    private const string Periodo = "desde=2026-10-29T05:00:00Z&hasta=2026-11-28T05:00:00Z";

    private static readonly JsonSerializerOptions Estricto = new(JsonSerializerDefaults.Web) { UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow };

    private ApiDeReservasHost _api = null!;

    public async Task InitializeAsync()
    {
        await bd.Limpiar();
        _api = await ApiDeReservasHost.Crear(bd, conTraslados: true);
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta)
    {
        var texto = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.IsSuccessStatusCode, $"{(int)respuesta.StatusCode}: {texto}");
        return JsonSerializer.Deserialize<T>(texto, Estricto)!;
    }

    private Task<HttpResponseMessage> Pedir(string ruta, string rol, Guid? sucursal = null) =>
        _api.Enviar(HttpMethod.Get, ruta, ApiDeReservasHost.CredencialDeUsuario, rol, sucursal, Guid.NewGuid());

    private async Task<(Guid Lima, Guid Cusco, Guid Ayacucho)> Escenario()
    {
        var lima = await bd.AgregarFuente("lima", recepcion: true);
        var cusco = await bd.AgregarFuente("cusco");
        var ayacucho = await bd.AgregarFuente("ayacucho");
        var libro = await bd.AgregarEdicion();
        await bd.PonerStock(lima, libro, 7, 0);
        await bd.PonerStock(cusco, libro, 9, 2);
        await bd.PonerStock(ayacucho, libro, 20, 3);

        // Un recibido lleva además su despacho, su recepción y su cierre (restricción de la tabla).
        Task Traslado(Guid origen, Guid destino, string estado, string solicitadoEn)
        {
            var cierre = estado == "recibido" ? $"'{solicitadoEn}'" : "NULL";
            return bd.Ejecutar(
                "INSERT INTO traslados.traslados (id, edicion_id, origen_id, destino_id, cantidad, estado, solicitado_en, despachado_en, recibido_en, cerrado_en) "
                + $"VALUES ('{Guid.NewGuid()}', '{libro}', '{origen}', '{destino}', 4, '{estado}', '{solicitadoEn}', {cierre}, {cierre}, {cierre})");
        }

        await Traslado(cusco, ayacucho, "solicitado", "2026-10-29T05:00:00Z");
        await Traslado(cusco, ayacucho, "recibido", "2026-11-10T12:00:00Z");
        await Traslado(cusco, ayacucho, "recibido", "2026-11-27T23:59:59Z");
        await Traslado(lima, cusco, "aprobado", "2026-11-01T12:00:00Z");
        // Fuera del periodo: justo antes de su inicio y justo en su final.
        await Traslado(cusco, ayacucho, "solicitado", "2026-10-29T04:59:59Z");
        await Traslado(lima, ayacucho, "solicitado", "2026-11-28T05:00:00Z");
        return (lima, cusco, ayacucho);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-10")]
    public async Task LaAdministracionVeLaRedOUnaSucursal_YElEncargadoSoloLasFilasDeLaSuya()
    {
        var (_, cusco, _) = await Escenario();

        var red = await Leer<ResumenDeTrasladosDto>(await Pedir($"/traslados/resumen?{Periodo}", RolesDeUsuario.AdministradorCentral));
        var unaSucursal = await Leer<ResumenDeTrasladosDto>(await Pedir($"/traslados/resumen?{Periodo}&codigoDeFuente=lima", RolesDeUsuario.AdministradorCentral));
        var delEncargado = await Leer<ResumenDeTrasladosDto>(await Pedir($"/traslados/resumen?{Periodo}&codigoDeFuente=cusco", RolesDeUsuario.EncargadoDeSucursal, cusco));

        Assert.Equal(
            [
                new FilaDeResumenDeTrasladosDto("ayacucho", "solicitado", 0, 1),
                new FilaDeResumenDeTrasladosDto("ayacucho", "recibido", 0, 2),
                new FilaDeResumenDeTrasladosDto("cusco", "solicitado", 1, 0),
                new FilaDeResumenDeTrasladosDto("cusco", "aprobado", 0, 1),
                new FilaDeResumenDeTrasladosDto("cusco", "recibido", 2, 0),
                new FilaDeResumenDeTrasladosDto("lima", "aprobado", 1, 0),
            ],
            red.Filas);
        Assert.Equal([new FilaDeResumenDeTrasladosDto("lima", "aprobado", 1, 0)], unaSucursal.Filas);
        Assert.Equal(red.Filas.Where(f => f.CodigoDeFuente == "cusco"), delEncargado.Filas);
        Assert.Empty(_api.Denegaciones.Registros);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-02")]
    [InlineData("logistica", "&codigoDeFuente=ayacucho")]
    [InlineData("cliente", "&codigoDeFuente=ayacucho")]
    [InlineData("encargado", "")]
    [InlineData("encargado", "&codigoDeFuente=cusco")]
    [InlineData("encargado", "&codigoDeFuente=ayacucho&codigoDeFuente=cusco")]
    public async Task QuienNoPuedeVerLasCifrasRecibeUn403ConUnUnicoEvento(string quien, string filtro)
    {
        var (_, _, ayacucho) = await Escenario();
        var (rol, sucursal) = quien switch
        {
            "logistica" => (RolesDeUsuario.PersonalDeLogistica, (Guid?)null),
            "cliente" => (RolesDeUsuario.Cliente, null),
            _ => (RolesDeUsuario.EncargadoDeSucursal, ayacucho),
        };

        var respuesta = await Pedir($"/traslados/resumen?{Periodo}{filtro}", rol, sucursal);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.DoesNotContain("comoOrigen", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Single(_api.Denegaciones.Registros);
    }

    [Fact]
    public async Task ElPeriodoAdmiteFraccionDeSegundoYDesfase()
    {
        await Escenario();

        var respuesta = await Leer<ResumenDeTrasladosDto>(await Pedir(
            "/traslados/resumen?desde=2026-10-29T00:00:00.0000000-05:00&hasta=2026-11-28T00:00:00.000%2B00:00&codigoDeFuente=lima", RolesDeUsuario.AdministradorCentral));

        Assert.Equal([new FilaDeResumenDeTrasladosDto("lima", "aprobado", 1, 0)], respuesta.Filas);
    }

    [Theory]
    [Trait("Criterio", "AC-KPI-02")]
    [InlineData("")]
    [InlineData("desde=ayer&hasta=2026-11-28T05:00:00Z")]
    [InlineData("desde=11/01/2026&hasta=2026-11-28T05:00:00Z")]
    [InlineData("desde=2026-11&hasta=05:00")]
    [InlineData("desde=2026-11-28T05:00:00Z&hasta=2026-11-28T05:00:00Z")]
    [InlineData("desde=2026-01-01T00:00:00Z&hasta=2026-11-28T05:00:00Z")]
    [InlineData(Periodo + "&hasta=2026-11-28T05:00:00Z")]
    public async Task UnPeriodoInvalidoEsUn400SinEvento_TambienParaElEncargadoQueNombraSuSucursal(string consulta)
    {
        var (_, _, ayacucho) = await Escenario();

        var deLaAdministracion = await Pedir($"/traslados/resumen?{consulta}", RolesDeUsuario.AdministradorCentral);
        var delEncargado = await Pedir($"/traslados/resumen?{consulta}&codigoDeFuente=ayacucho", RolesDeUsuario.EncargadoDeSucursal, ayacucho);

        Assert.All(new[] { deLaAdministracion, delEncargado }, r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Empty(_api.Denegaciones.Registros);
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-10")]
    public async Task ElAdaptadorDelEcommerceLeeElResumenDelInventarioReal()
    {
        var (_, cusco, _) = await Escenario();
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton(new OpcionesDeCredencialesDeSalida([new(AlcanceDeServicio.OperacionDeUsuario, new ValorSecreto(ApiDeReservasHost.CredencialDeUsuario))]));
        servicios.AddSingleton<IOrigenDeSolicitud>(new SinOrigen());
        servicios.AddSingleton<ITokenDelUsuarioDeLaSesion>(new TokenFijo());
        servicios.TryAddTransientDelToken();
        servicios.AgregarClienteDelInventario(new Uri("http://localhost/"));
        servicios.AddHttpClient(HttpClienteDelInventario.NombreDelCliente)
            .ConfigurePrimaryHttpMessageHandler(() => ((TestServer)_api.Servicios.GetRequiredService<IServer>()).CreateHandler())
            .AddHttpMessageHandler(() => new ComoEncargado(cusco));
        await using var proveedor = servicios.BuildServiceProvider();
        var cliente = proveedor.GetRequiredService<IClienteDeGestionDelInventario>();
        var desde = new DateTimeOffset(2026, 10, 29, 0, 0, 0, TimeSpan.FromHours(-5));

        var resumen = await cliente.ConsultarResumenDeTraslados(desde, desde.AddDays(30), "cusco");
        var ajeno = await cliente.ConsultarResumenDeTraslados(desde, desde.AddDays(30), "lima");

        Assert.Equal(
            [
                new FilaDeResumenDeTraslados("cusco", EstadoDeTrasladoDeGestion.Solicitado, 1, 0),
                new FilaDeResumenDeTraslados("cusco", EstadoDeTrasladoDeGestion.Aprobado, 0, 1),
                new FilaDeResumenDeTraslados("cusco", EstadoDeTrasladoDeGestion.Recibido, 2, 0),
            ],
            resumen.Valor);
        Assert.Equal((EstadoDeLlamadaAlInventario.Rechazada, 403), (ajeno.Estado, ajeno.EstadoHttp));
    }

    private sealed class SinOrigen : IOrigenDeSolicitud
    {
        public OrigenDeSolicitud Actual => OrigenDeSolicitud.Desconocido;
    }

    private sealed class TokenFijo : ITokenDelUsuarioDeLaSesion
    {
        public Task<ValorSecreto?> Actual(CancellationToken cancelacion = default) => Task.FromResult<ValorSecreto?>(new ValorSecreto("token-de-prueba"));
    }

    /// <summary>El host de pruebas del Inventario toma el actor de estas cabeceras en lugar de verificar un token.</summary>
    private sealed class ComoEncargado(Guid sucursal) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.Headers.Add(ApiDeReservasHost.CabeceraDeRol, RolesDeUsuario.EncargadoDeSucursal);
            request.Headers.Add(ApiDeReservasHost.CabeceraDeUsuario, Guid.NewGuid().ToString());
            request.Headers.Add(ApiDeReservasHost.CabeceraDeSucursal, sucursal.ToString());
            return base.SendAsync(request, cancellationToken);
        }
    }

    [Fact]
    [Trait("Criterio", "AC-KPI-09")]
    public async Task LasExistenciasTotalesPorSucursalLasVenLaAdministracionYElEncargadoLaSuya()
    {
        var (_, _, ayacucho) = await Escenario();

        var cusco = await Leer<FuenteDetalleDto>(await Pedir("/fuentes/cusco", RolesDeUsuario.AdministradorCentral));
        var propia = await Leer<FuenteDetalleDto>(await Pedir("/fuentes/ayacucho", RolesDeUsuario.EncargadoDeSucursal, ayacucho));
        var ajena = await Pedir("/fuentes/cusco", RolesDeUsuario.EncargadoDeSucursal, ayacucho);

        Assert.Equal((9, 2, 7), (cusco.FisicoTotal, cusco.ReservadoTotal, cusco.VendibleTotal));
        Assert.Equal((20, 3, 17, (string?)null), (propia.FisicoTotal, propia.ReservadoTotal, propia.VendibleTotal, propia.ContactoDeNotificacion));
        Assert.Equal(HttpStatusCode.Forbidden, ajena.StatusCode);
        Assert.Single(_api.Denegaciones.Registros);
    }
}
