using System.Net;
using System.Text.Json;
using BabelHub.IntegrationTests.Reservas;
using BabelHub.Shared.Contratos;
using BabelHub.Shared.Contratos.Inventario;
using Microsoft.Extensions.Logging;

namespace BabelHub.IntegrationTests.Traslados;

/// <summary>
/// <c>web-busqueda-en-listas</c> T04: los parámetros de búsqueda y las sugerencias por HTTP, con PostgreSQL real y la cadena de credenciales: el alcance (BUS-24), el cupo propio que no resta el general (BUS-22) y ningún texto buscado en los
/// registros (BUS-23).
/// </summary>
public sealed class ApiDeBusquedaDeTrasladosTests(PostgresDeReservasFixture bd) : IClassFixture<PostgresDeReservasFixture>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private readonly RegistrosCapturados _registros = new();

    private ApiDeReservasHost _api = null!;

    private Guid _cusco;

    private Guid _libro;

    public async Task InitializeAsync()
    {
        await bd.Limpiar();
        await bd.Ejecutar("SELECT setval(pg_get_serial_sequence('traslados.traslados', 'numero'), 1, false)");
        _api = await ApiDeReservasHost.Crear(bd, conTraslados: true, conLimitesGenerales: true, registros: _registros);
        var lima = await bd.AgregarFuente("lima", recepcion: true);
        _cusco = await bd.AgregarFuente("cusco");
        var ayacucho = await bd.AgregarFuente("ayacucho");
        _libro = await bd.AgregarEdicion();
        var otro = await bd.AgregarEdicion();
        foreach (var (edicion, origen, destino) in new[] { (_libro, _cusco, ayacucho), (otro, lima, _cusco), (otro, lima, ayacucho) })
        {
            await bd.Ejecutar(
                "INSERT INTO traslados.traslados (id, edicion_id, origen_id, destino_id, cantidad, estado, solicitado_en) "
                + $"VALUES ('{Guid.NewGuid()}', '{edicion}', '{origen}', '{destino}', 1, 'solicitado', now())");
        }

        await bd.PonerStock(lima, _libro, 5, 0);
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private Task<HttpResponseMessage> Pedir(string ruta, string rol, Guid? sucursal = null, Guid? usuario = null) =>
        _api.Enviar(HttpMethod.Get, ruta, ApiDeReservasHost.CredencialDeUsuario, rol, sucursal, usuario ?? Guid.NewGuid());

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta)
    {
        var texto = await respuesta.Content.ReadAsStringAsync();
        Assert.True(respuesta.IsSuccessStatusCode, $"{(int)respuesta.StatusCode}: {texto}");
        return JsonSerializer.Deserialize<T>(texto, Web)!;
    }

    private async Task<IReadOnlyList<long?>> Numeros(string consulta, string rol = RolesDeUsuario.AdministradorCentral, Guid? sucursal = null) =>
        [.. (await Leer<PaginaDto<TrasladoDto>>(await Pedir($"/traslados?{consulta}", rol, sucursal))).Elementos.Select(t => t.Numero).Order()];

    [Fact]
    [Trait("Criterio", "AC-BUS-14")]
    [Trait("Criterio", "AC-BUS-24")]
    public async Task LosCriteriosViajanEnLaConsulta_ConElAlcanceDelEncargado()
    {
        Assert.Equal(new long?[] { 1, 2 }, await Numeros($"edicionId={_libro}&numero=tr-0002"));
        Assert.Equal(new long?[] { 1, 3 }, await Numeros("sucursalCoincidente=ayacucho&sucursalCoincidente=puno"));
        Assert.Equal(new long?[] { 1 }, await Numeros("sucursalCoincidente=ayacucho", RolesDeUsuario.EncargadoDeSucursal, _cusco));
        Assert.Empty(await Numeros("numero=TR-0003", RolesDeUsuario.EncargadoDeSucursal, _cusco));
        Assert.Empty(_api.Denegaciones.Registros);
        var forzada = await Pedir("/traslados?codigoDeFuente=lima&numero=TR-", RolesDeUsuario.EncargadoDeSucursal, _cusco);
        Assert.Equal(HttpStatusCode.Forbidden, forzada.StatusCode);
        Assert.Single(_api.Denegaciones.Registros);

        var ajustes = await Pedir($"/ajustes?codigoDeFuente=lima&edicionId={_libro}&edicionId={Guid.NewGuid()}", RolesDeUsuario.AdministradorCentral);
        Assert.Equal(0, (await Leer<PaginaDto<AjusteRegistradoDto>>(ajustes)).Total);
    }

    [Theory]
    [Trait("Criterio", "AC-BUS-15")]
    [InlineData("/traslados?edicionId=no-es-un-guid", "edicionId")]
    [InlineData("/traslados?numero=", "numero")]
    [InlineData("/traslados?numero=a&numero=b", "numero")]
    [InlineData("/traslados?sucursalCoincidente=Con%20espacio", "sucursalCoincidente")]
    [InlineData("/ajustes?codigoDeFuente=lima&edicionId=no-es-un-guid", "edicionId")]
    [InlineData("/traslados/sugerencias?numero=TR", "numero")]
    [InlineData("/traslados/sugerencias", "numero")]
    [InlineData("/traslados/sugerencias?numero=TR-0&numero=TR-1", "numero")]
    public async Task UnParametroMalEscritoSeExplicaSinRepetirSuValor(string ruta, string campo)
    {
        var respuesta = await Pedir(ruta, RolesDeUsuario.AdministradorCentral);
        var texto = await respuesta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains($"\"{campo}\"", texto, StringComparison.Ordinal);
        // El valor no puede parecerse a un hexadecimal: la respuesta lleva un «traceId» al azar y con «abc» coincidía de vez en cuando.
        Assert.DoesNotContain("no-es-un-guid", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("Con espacio", texto, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-22")]
    public async Task VeinteSugerenciasNoRestanCupoGeneral_YLaSiguienteSeRechazaConSuEspera()
    {
        var persona = Guid.NewGuid();
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(["TR-0003", "TR-0002", "TR-0001"], (await Leer<SugerenciasDeNumeroDto>(await Pedir("/traslados/sugerencias?numero=tr-0", RolesDeUsuario.AdministradorCentral, usuario: persona))).Numeros);
        }

        var sobrante = await Pedir("/Traslados/Sugerencias?numero=TR-0", RolesDeUsuario.AdministradorCentral, usuario: persona);

        Assert.Equal(HttpStatusCode.TooManyRequests, sobrante.StatusCode);
        Assert.Contains("INV-LIMITE-EXCEDIDO", await sobrante.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.True(sobrante.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Contains(_api.Eventos.Eventos, e => e.Limite == "sugerencias-por-usuario");
        // El cupo general (100 por minuto) sigue entero: ni las 20 ni la rechazada le restaron. El primer conteo confirma la forma de la clave con la que se busca.
        Assert.Equal(20L, await Anotadas("sugerencias-por-usuario", persona));
        Assert.Equal(0L, await Anotadas("solicitudes-por-usuario", persona));
        // En vez de gastar las 100 solicitudes una a una (en un equipo cargado tardaban más que la ventana de un minuto y la 101.ª pasaba), se anotan 99 de ahora mismo: la 100.ª pasa y la 101.ª no.
        await bd.Ejecutar(
            "INSERT INTO plataforma.eventos_limite (id, clave, instante) "
            + $"SELECT gen_random_uuid(), 'solicitudes-por-usuario|u:s:{persona:D}', clock_timestamp() FROM generate_series(1, 99)");
        Assert.Equal(HttpStatusCode.OK, (await Pedir("/traslados", RolesDeUsuario.AdministradorCentral, usuario: persona)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Pedir("/traslados", RolesDeUsuario.AdministradorCentral, usuario: persona)).StatusCode);
    }

    private Task<long> Anotadas(string politica, Guid persona) =>
        bd.Consultar<long>($"SELECT count(*) FROM plataforma.eventos_limite WHERE clave = '{politica}|u:s:{persona:D}'");

    [Fact]
    [Trait("Criterio", "AC-BUS-23")]
    public async Task ElTextoBuscadoNoApareceEnLosRegistros()
    {
        const string Marca = "ZQX9137MARCA";

        await Pedir($"/traslados?numero={Marca}", RolesDeUsuario.AdministradorCentral);
        await Pedir($"/traslados/sugerencias?numero={Marca}", RolesDeUsuario.AdministradorCentral);
        await Pedir($"/traslados?numero={Marca}&codigoDeFuente=lima", RolesDeUsuario.EncargadoDeSucursal, _cusco);
        await Pedir($"/traslados/sugerencias?numero={Marca}", RolesDeUsuario.Cliente);
        await Pedir($"/ajustes?codigoDeFuente=lima&edicionId={Marca}", RolesDeUsuario.AdministradorCentral);

        Assert.NotEmpty(_api.Denegaciones.Registros);
        Assert.NotEmpty(_registros.Lineas);
        var escrito = string.Join("\n", _registros.Lineas)
            + JsonSerializer.Serialize(_api.Denegaciones.Registros) + JsonSerializer.Serialize(_api.Eventos.Eventos.Select(e => e.ToString())) + JsonSerializer.Serialize(_api.Auditoria.Registros.Select(r => r.ToString()));
        Assert.DoesNotContain(Marca, escrito, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Todo lo que el servidor escribe en sus registros técnicos, a cualquier nivel que dejen pasar sus filtros.</summary>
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
}
