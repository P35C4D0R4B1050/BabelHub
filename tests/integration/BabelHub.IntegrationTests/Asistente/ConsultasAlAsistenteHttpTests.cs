#if DEBUG
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Asistente.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Asistente;
using BabelHub.IntegrationTests.Api;
using BabelHub.IntegrationTests.Despliegue;
using BabelHub.IntegrationTests.Imagenes;
using BabelHub.IntegrationTests.Limites;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using StackExchange.Redis;

namespace BabelHub.IntegrationTests.Asistente;

/// <summary>El proveedor de estas pruebas: el simulado de verdad, con un modo que se cambia en la prueba y un conteo de llamadas.</summary>
internal sealed class ProveedorEspia : IProveedorDeLenguaje
{
    private int _llamadas;

    public ModoDelProveedorSimulado Modo { get; set; } = ModoDelProveedorSimulado.Normal;

    public int Llamadas => Volatile.Read(ref _llamadas);

    public SolicitudAlModelo? Ultima { get; private set; }

    public Task<RespuestaDelModelo> Responder(SolicitudAlModelo solicitud, CancellationToken cancelacion)
    {
        Interlocked.Increment(ref _llamadas);
        Ultima = solicitud;
        return new SimuladoProveedorDeLenguaje(new OpcionesDelProveedorSimulado { Modo = Modo, Demora = TimeSpan.FromSeconds(40) }).Responder(solicitud, cancelacion);
    }
}

/// <summary>La verificación de persona de estas pruebas: por omisión no se exige; una prueba la vuelve obligatoria (el criterio del origen automatizado se prueba en Plataforma).</summary>
internal sealed class ExigenciaFija : IExigenciaDeVerificacionDePersona
{
    public ResultadoDeExigencia Resultado { get; set; } = ResultadoDeExigencia.NoExigida;

    public Task<ResultadoDeExigencia> Exigir(AccionProtegida accion, string? tokenDeVerificacion, CancellationToken cancelacion = default) => Task.FromResult(Resultado);
}

/// <summary>Todo lo que escribe el registro de la aplicación, para la prueba de siembra.</summary>
internal sealed class RegistroEnMemoria : ILoggerProvider
{
    private readonly List<string> _lineas = [];

    public IReadOnlyList<string> Lineas
    {
        get
        {
            lock (_lineas)
            {
                return [.. _lineas];
            }
        }
    }

    public ILogger CreateLogger(string categoryName) => new Registrador(this, categoryName);

    public void Dispose()
    {
    }

    private sealed class Registrador(RegistroEnMemoria destino, string categoria) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (destino._lineas)
            {
                destino._lineas.Add($"{categoria} {formatter(state, exception)} {exception}");
            }
        }
    }
}

/// <summary>
/// <c>POST /asistente/consultas</c> de punta a punta (T19; AC-ASI-07, AC-ASI-09, AC-ASI-17, AC-ASI-18, AC-ASI-24, AC-ASI-25, AC-ASI-32, AC-ASI-33): el anfitrión real en modo normal con
/// PostgreSQL migrado, el almacén de contadores con la ACL de producción, la sesión de un cliente del sembrador de desarrollo y el proveedor simulado. Comprueba los códigos, que no se consulta al
/// proveedor cuando no corresponde, que la tienda sigue respondiendo y que ni la consulta, ni las previas, ni la respuesta, ni la llave quedan en registros, auditoría, eventos ni claves.
/// </summary>
[Trait("Categoria", "Integracion")]
[Collection(ProcesosPesadosCollection.Nombre)]
public sealed class ConsultasAlAsistenteHttpTests(InstanciaParaMigrar postgres, RedisDeContadoresFixture redis) : IClassFixture<InstanciaParaMigrar>, IClassFixture<RedisDeContadoresFixture>, IAsyncLifetime
{
    private const string Origen = "https://localhost";
    private static readonly string ClaveDelSembrador = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
    private static readonly string LlaveFicticia = string.Concat("sk-", "ant-", "siembra-", Guid.NewGuid().ToString("N"));

    private static RegistroEnMemoria? _ultimoRegistro;
    private string _propietaria = string.Empty;
    private Dictionary<string, string?> _configuracion = [];

    private sealed record Servicio(WebApplication App, HttpClient Cliente, ProveedorEspia Proveedor, ExigenciaFija Exigencia, RegistroEnMemoria Registro) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Cliente.Dispose();
            await App.DisposeAsync();

            // Las cuentas del servicio tienen un tope de conexiones: lo que dejó este anfitrión no debe quitarle sitio al siguiente.
            NpgsqlConnection.ClearAllPools();
        }
    }

    private sealed record Sesion(string Cookies, string Token)
    {
        public string Marca { get; init; } = string.Empty;
    }

    // Una sola base migrada por clase: las cuentas del servicio son del clúster y migrar otra base rota sus contraseñas bajo las conexiones del pool.
    private static readonly SemaphoreSlim Preparacion = new(1, 1);
    private static (InstanciaParaMigrar Instancia, string Propietaria, Dictionary<string, string?> Configuracion)? _compartida;

    public async Task InitializeAsync()
    {
        await Preparacion.WaitAsync();
        try
        {
            if (_compartida is not { } compartida || !ReferenceEquals(compartida.Instancia, postgres))
            {
                await Preparar();
                _compartida = (postgres, _propietaria, _configuracion);
            }
            else
            {
                _propietaria = compartida.Propietaria;
                _configuracion = new Dictionary<string, string?>(compartida.Configuracion);
            }
        }
        finally
        {
            Preparacion.Release();
        }
    }

    private async Task Preparar()
    {
        _propietaria = await postgres.NuevaBase();
        var baseDeDatos = new NpgsqlConnectionStringBuilder(_propietaria).Database!;
        _configuracion = AnfitrionDelEcommerceTests.ConfiguracionCompleta();
        foreach (var (ruta, usuario) in new[]
        {
            (OpcionesDelAnfitrionDelEcommerce.RutaDeLaBaseDeLaAplicacion, "ecommerce_asistente"),
            (OpcionesDelAnfitrionDelEcommerce.RutaDeLaBaseDeDepuracionDeAuditoria, "ecommerce_asistente_aud"),
            (OpcionesDelAnfitrionDelEcommerce.RutaDeLaBaseDeDepuracionDeRegistros, "ecommerce_asistente_reg"),
        })
        {
            // Con pool, como en el despliegue: sin él, 50 solicitudes a la vez abren más conexiones de las que admite la instancia de prueba.
            _configuracion[ruta] = new NpgsqlConnectionStringBuilder(postgres.Cadena(baseDeDatos, usuario, Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24)))) { Pooling = true, MaxPoolSize = 6, ConnectionIdleLifetime = 1, ConnectionPruningInterval = 1 }.ConnectionString;
        }

        _configuracion[OpcionesDelAnfitrionDelEcommerce.RutaDelRedis] = redis.Limites.GetEndPoints()[0].ToString()!.Replace("Unspecified/", string.Empty, StringComparison.Ordinal);
        _configuracion["Seguridad:ClaveDeRedisDeLimites"] = RedisDeContadoresFixture.ClaveDelUsuarioDeLimites;
        _configuracion[SembradorDeSesionesEnLaApi.ClaveDeConfiguracion] = ClaveDelSembrador;
        _configuracion["Web:ClaveDeSesionesGestion"] = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(36));
        _configuracion["Web:HostsPermitidos"] = "localhost";
        _configuracion["Asistente:Adaptador"] = "Simulado";
        _configuracion["Asistente:Limites:PorMinuto"] = "3";
        // La llave está en el entorno aunque el adaptador sea el simulado: la siembra comprueba que no aparece en ningún lado.
        _configuracion["Asistente:Credencial:Llave"] = LlaveFicticia;

        var migracion = new Dictionary<string, string?> { ["Migrador:Ecommerce:Propietaria"] = _propietaria };
        foreach (var (ruta, valor) in _configuracion.Where(p => p.Key.StartsWith("Ecommerce:Base:", StringComparison.Ordinal)))
        {
            migracion[ruta] = valor;
        }

        var error = new StringWriter();
        Assert.True(await ModoMigrar.Ejecutar(new ConfigurationBuilder().AddInMemoryCollection(migracion).Build(), new StringWriter(), error) == 0, error.ToString());
        await using var administracion = NpgsqlDataSource.Create(_propietaria);
        await using var semilla = administracion.CreateCommand("""
            INSERT INTO identidad.versiones_de_textos (id, terminos, privacidad, reembolso) VALUES (1, 't1', 'p1', 'r1') ON CONFLICT DO NOTHING;
            INSERT INTO catalogo.obras (id, titulo, autor, editorial, categoria, portada_clave, portada_huella, portada_tipo, estado, version, creada_en) VALUES
              ('a1000000-0000-0000-0000-000000000002', 'Cuentos del río Pampas', 'Luis Huamán Ficticio', 'Ediciones de Prueba', 'Narrativa', 'a5100000000000000000000000000002', decode(repeat('02', 32), 'hex'), 'jpeg', 'activa', 1, now());
            INSERT INTO catalogo.ediciones (id, obra_id, tipo, isbn13, isbn_ingresado, precio, estado) VALUES
              ('b1000000-0000-0000-0000-000000000022', 'a1000000-0000-0000-0000-000000000002', 'digital', '9786123450045', '9786123450045', 15.00, 'activa');
            INSERT INTO catalogo.licencias (edicion_id, tipo, titular, territorios, vigente_hasta, formato) VALUES
              ('b1000000-0000-0000-0000-000000000022', 'dominio_publico', 'Titular de prueba', ARRAY['PE'], NULL, 'epub');
            INSERT INTO catalogo.archivos_digitales (edicion_id, clave_en_almacen, tipo_detectado, tamano, huella_sha256, subido_en, subido_por) VALUES
              ('b1000000-0000-0000-0000-000000000022', 'f5100000000000000000000000000022', 'epub', 1024, decode(repeat('22', 32), 'hex'), now(), '00000000-0000-0000-0000-000000000000');
            """);
        await semilla.ExecuteNonQueryAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<Servicio> Levantar(Dictionary<string, string?>? cambios = null, string host = "tienda")
    {
        var configuracion = new Dictionary<string, string?>(_configuracion) { ["Web:Host"] = host };
        foreach (var (ruta, valor) in cambios ?? [])
        {
            configuracion[ruta] = valor;
        }

        // Todas las pruebas de la clase llegan desde 127.0.0.1 y comparten el almacén de contadores: cada anfitrión empieza sin los contadores de las anteriores
        // (el límite de solicitudes sin sesión por origen, los del asistente y el gasto, que cada prueba fija después si lo necesita).
        var servidor = redis.Administracion.GetServer(redis.Administracion.GetEndPoints()[0]);
        await foreach (var clave in servidor.KeysAsync(pattern: "lim:*"))
        {
            await redis.Bd.KeyDeleteAsync(clave);
        }

        var registro = new RegistroEnMemoria();
        _ultimoRegistro = registro;
        var builder = AnfitrionDelEcommerceTests.Constructor(configuracion, "Development");
        builder.Logging.SetMinimumLevel(LogLevel.Trace);
        builder.Logging.AddProvider(registro);
        builder.WebHost.UseTestServer();
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(BabelHub.Ecommerce.Api.AssemblyMarker).Assembly);
        builder.Services.AddSingleton(typeof(ModoDeArranque), ModoDeArranque.Normal);
        builder.AgregarEcommerce(ModoDeArranque.Normal);
        var proveedor = new ProveedorEspia();
        var exigencia = new ExigenciaFija();
        builder.Services.AddSingleton<IProveedorDeLenguaje>(proveedor);
        builder.Services.AddSingleton<IExigenciaDeVerificacionDePersona>(exigencia);
        var app = builder.Build();
        app.Use(async (contexto, siguiente) =>
        {
            contexto.Connection.RemoteIpAddress = IPAddress.Loopback;
            contexto.Connection.LocalIpAddress = IPAddress.Loopback;
            await siguiente(contexto);
        });
        app.UsarEcommerce();
        await app.StartAsync();
        var cliente = app.GetTestClient();
        cliente.BaseAddress = new Uri(Origen);
        return new Servicio(app, cliente, proveedor, exigencia, registro);
    }

    /// <summary>Una sesión: la cookie del sembrador (si hay rol), y la cookie y el token antifalsificación de la página del asistente.</summary>
    private static async Task<Sesion> Ingresar(HttpClient cliente, string? rol, string pagina = "/asistente")
    {
        var cookies = new List<string>();
        if (rol is not null)
        {
            using var peticion = new HttpRequestMessage(HttpMethod.Post, SembradorDeSesionesEnLaApi.Ruta) { Content = JsonContent.Create(new { rol }) };
            peticion.Headers.TryAddWithoutValidation(SembradorDeSesionesEnLaApi.CabeceraDeAutorizacion, ClaveDelSembrador);
            var sembrada = await cliente.SendAsync(peticion);
            Assert.True(sembrada.IsSuccessStatusCode, await sembrada.Content.ReadAsStringAsync() + "\n" + string.Join("\n", _ultimoRegistro?.Lineas.Where(l => l.Contains("xception", StringComparison.Ordinal) || l.Contains("Warn", StringComparison.Ordinal)).TakeLast(4) ?? []));
            using var json = JsonDocument.Parse(await sembrada.Content.ReadAsStringAsync());
            var cookie = json.RootElement.GetProperty("cookies")[0];
            cookies.Add($"{cookie.GetProperty("name").GetString()}={cookie.GetProperty("value").GetString()}");
        }

        using var solicitudDePagina = new HttpRequestMessage(HttpMethod.Get, pagina);
        if (cookies.Count > 0)
        {
            solicitudDePagina.Headers.Add("Cookie", string.Join("; ", cookies));
        }

        var respuesta = await cliente.SendAsync(solicitudDePagina);
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        Assert.True(respuesta.StatusCode == HttpStatusCode.OK, html);
        foreach (var valor in respuesta.Headers.TryGetValues("Set-Cookie", out var puestas) ? puestas : [])
        {
            cookies.Add(valor.Split(';')[0]);
        }

        var token = Regex.Match(html, "<meta name=\"csrf-token\" content=\"([^\"]+)\"").Groups[1].Value;
        var marca = Regex.Match(html, "data-marca=\"([^\"]*)\"").Groups[1].Value;
        return new Sesion(string.Join("; ", cookies), token) { Marca = marca };
    }

    private static async Task<HttpResponseMessage> Consultar(HttpClient cliente, Sesion sesion, string consulta, string[]? previas = null, string? marca = null)
    {
        var campos = new List<KeyValuePair<string, string>> { new("consulta", consulta), new("marca", marca ?? sesion.Marca) };
        campos.AddRange((previas ?? []).Select(p => new KeyValuePair<string, string>("previas", p)));
        using var peticion = new HttpRequestMessage(HttpMethod.Post, "/asistente/consultas") { Content = new FormUrlEncodedContent(campos) };
        peticion.Headers.Add("Cookie", sesion.Cookies);
        peticion.Headers.Add("RequestVerificationToken", sesion.Token);
        peticion.Headers.Add("Origin", Origen);
        peticion.Headers.Add("Sec-Fetch-Site", "same-origin");
        return await cliente.SendAsync(peticion);
    }

    private static async Task<(string Codigo, string? Motivo, string Cuerpo)> Problema(HttpResponseMessage respuesta)
    {
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(cuerpo);
        var motivo = json.RootElement.TryGetProperty("errores", out var errores) && errores.GetArrayLength() > 0 ? errores[0].GetProperty("clave").GetString() : null;
        return (json.RootElement.GetProperty("code").GetString()!, motivo, cuerpo);
    }

    private static async Task Estado(HttpStatusCode esperado, HttpResponseMessage respuesta)
    {
        if (respuesta.StatusCode != esperado)
        {
            var registro = _ultimoRegistro is null ? string.Empty : string.Join("\n", _ultimoRegistro.Lineas.Where(l => l.Contains("Warn", StringComparison.OrdinalIgnoreCase) || l.Contains("deneg", StringComparison.OrdinalIgnoreCase) || l.Contains("ntiforgery", StringComparison.OrdinalIgnoreCase) || l.Contains("xception", StringComparison.Ordinal)).TakeLast(8));
            Assert.Fail($"Se esperaba {esperado} y llegó {respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}\n{registro}");
        }
    }

    private static string Hoy() => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-5)).DateTime).ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    [Trait("Criterio", "AC-ASI-18")]
    [Trait("Criterio", "AC-ASI-17")]
    public async Task UnCliente_RecibeElFragmento_YNadaDeLaConsultaQuedaEnElServidor()
    {
        await using var servicio = await Levantar();
        var sesion = await Ingresar(servicio.Cliente, "cliente");
        const string Secreto = "Quiero cuentos del río, mi correo es siembra.secreta@correo.pe";
        const string PreviaSecreta = "pregunta previa siembra-previa-secreta";

        var respuesta = await Consultar(servicio.Cliente, sesion, Secreto, [PreviaSecreta]);
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

        await Estado(HttpStatusCode.OK, respuesta);
        Assert.Contains("data-asi-respuesta", html, StringComparison.Ordinal);
        Assert.Contains("Cuentos del río Pampas", html, StringComparison.Ordinal);
        Assert.Contains("[correo]", html, StringComparison.Ordinal);
        Assert.DoesNotContain("siembra.secreta@correo.pe", html, StringComparison.Ordinal);
        Assert.Equal("no-store", respuesta.Headers.CacheControl?.ToString());
        Assert.Equal(1, servicio.Proveedor.Llamadas);

        // Siembra (AC-ASI-17): ni la consulta, ni la previa, ni el texto de la respuesta, ni la llave en el registro, la base ni el almacén de contadores.
        var buscados = new[] { "siembra.secreta", "siembra-previa-secreta", "Te sugiero", LlaveFicticia };
        var registro = string.Join("\n", servicio.Registro.Lineas);
        Assert.Contains("Asistente: consulta", registro, StringComparison.Ordinal);
        foreach (var buscado in buscados)
        {
            Assert.DoesNotContain(buscado, registro, StringComparison.Ordinal);
        }

        await using var administracion = NpgsqlDataSource.Create(_propietaria);
        var tablas = new List<string>();
        await using (var listar = administracion.CreateCommand("SELECT table_schema || '.' || table_name FROM information_schema.tables WHERE table_schema IN ('auditoria', 'identidad', 'web') AND table_type = 'BASE TABLE'"))
        await using (var lector = await listar.ExecuteReaderAsync())
        {
            while (await lector.ReadAsync())
            {
                tablas.Add(lector.GetString(0));
            }
        }

        Assert.NotEmpty(tablas);
        var volcados = new List<string>();
        foreach (var tabla in tablas)
        {
            await using var volcado = administracion.CreateCommand($"SELECT coalesce(string_agg(to_jsonb(t)::text, E'\\n'), '') FROM {tabla} t");
            volcados.Add((await volcado.ExecuteScalarAsync()) as string ?? string.Empty);
        }

        var base_ = string.Join("\n", volcados);
        var servidor = redis.Administracion.GetServer(redis.Administracion.GetEndPoints()[0]);
        var claves = new List<string>();
        await foreach (var clave in servidor.KeysAsync(pattern: "*"))
        {
            claves.Add(clave.ToString());
            if (await redis.Bd.KeyTypeAsync(clave) == RedisType.String)
            {
                claves.Add((string?)await redis.Bd.StringGetAsync(clave) ?? string.Empty);
            }
        }

        foreach (var buscado in buscados)
        {
            Assert.DoesNotContain(buscado, base_, StringComparison.Ordinal);
            Assert.DoesNotContain(claves, c => c.Contains(buscado, StringComparison.Ordinal));
        }

        Assert.Contains(claves, c => c.StartsWith("lim:asistente-gasto:" + Hoy(), StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-18")]
    public async Task UnaCuentaDelPersonal_NoConsultaAlProveedor()
    {
        await using var servicio = await Levantar(host: "gestion");
        var sesion = await Ingresar(servicio.Cliente, "administrador", pagina: "/cuenta");

        var respuesta = await Consultar(servicio.Cliente, sesion, "Quiero cuentos del río");

        Assert.NotEqual(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True((int)respuesta.StatusCode is 403 or 404, $"{respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        Assert.Equal(0, servicio.Proveedor.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-18")]
    public async Task UnVisitante_RecibeSoloClientes_SinConsultarAlProveedor()
    {
        await using var servicio = await Levantar();
        var sesion = await Ingresar(servicio.Cliente, rol: null);

        var respuesta = await Consultar(servicio.Cliente, sesion, "Quiero cuentos del río");

        await Estado(HttpStatusCode.Forbidden, respuesta);
        Assert.Equal("ECO-ASI-SOLO-CLIENTES", (await Problema(respuesta)).Codigo);
        Assert.Equal(0, servicio.Proveedor.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-09")]
    public async Task AlSuperarElLimitePorMinuto_PideEsperarConRetryAfter()
    {
        await using var servicio = await Levantar();
        var sesion = await Ingresar(servicio.Cliente, "cliente");
        for (var i = 0; i < 3; i++)
        {
            await Estado(HttpStatusCode.OK, await Consultar(servicio.Cliente, sesion, "Quiero cuentos del río"));
        }

        var excedida = await Consultar(servicio.Cliente, sesion, "Quiero cuentos del río");

        await Estado(HttpStatusCode.TooManyRequests, excedida);
        Assert.Equal("ECO-LIMITE-EXCEDIDO", (await Problema(excedida)).Codigo);
        Assert.True(excedida.Headers.RetryAfter is not null);
        Assert.Equal(3, servicio.Proveedor.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public async Task ConElTopeDelDiaAlcanzado_NoEstaDisponibleYLaTiendaSigue()
    {
        await using var servicio = await Levantar();
        var sesion = await Ingresar(servicio.Cliente, "cliente");
        var clave = "lim:asistente-gasto:" + Hoy();
        await redis.Bd.StringSetAsync(clave, 2_000_000, TimeSpan.FromHours(1));
        try
        {
            var respuesta = await Consultar(servicio.Cliente, sesion, "Quiero cuentos del río");

            await Estado(HttpStatusCode.ServiceUnavailable, respuesta);
            var (codigo, motivo, _) = await Problema(respuesta);
            Assert.Equal("ECO-ASI-NO-DISPONIBLE", codigo);
            Assert.Equal("tope-diario", motivo);
            Assert.Equal(0, servicio.Proveedor.Llamadas);
            Assert.Equal(HttpStatusCode.OK, (await servicio.Cliente.GetAsync("/legal/privacidad")).StatusCode);
        }
        finally
        {
            await redis.Bd.KeyDeleteAsync(clave);
        }
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public async Task ConUnErrorDelAlmacen_ElGastoNoEsMedibleYNoSeConsulta()
    {
        await using var servicio = await Levantar();
        var sesion = await Ingresar(servicio.Cliente, "cliente");
        // Un valor que el guion no puede sumar: el almacén responde con un error, como ante un permiso o un dato dañado.
        var clave = "lim:asistente-gasto:" + Hoy();
        await redis.Bd.StringSetAsync(clave, "dañado", TimeSpan.FromHours(1));
        try
        {
            var respuesta = await Consultar(servicio.Cliente, sesion, "Quiero cuentos del río");

            await Estado(HttpStatusCode.ServiceUnavailable, respuesta);
            Assert.Equal("gasto-no-medible", (await Problema(respuesta)).Motivo);
            Assert.Equal(0, servicio.Proveedor.Llamadas);
        }
        finally
        {
            await redis.Bd.KeyDeleteAsync(clave);
        }
    }

    [Theory]
    [Trait("Criterio", "AC-ASI-07")]
    [InlineData(ModoDelProveedorSimulado.Caido)]
    [InlineData(ModoDelProveedorSimulado.Invalido)]
    [InlineData(ModoDelProveedorSimulado.Rechazo)]
    public async Task ConElProveedorCaidoOInvalido_NoEstaDisponibleYLaTiendaSigue(ModoDelProveedorSimulado modo)
    {
        await using var servicio = await Levantar();
        servicio.Proveedor.Modo = modo;
        var sesion = await Ingresar(servicio.Cliente, "cliente");

        var respuesta = await Consultar(servicio.Cliente, sesion, "Quiero cuentos del río, siembra-caida");

        await Estado(HttpStatusCode.ServiceUnavailable, respuesta);
        var (codigo, motivo, cuerpo) = await Problema(respuesta);
        Assert.Equal("ECO-ASI-NO-DISPONIBLE", codigo);
        Assert.Equal("proveedor", motivo);
        Assert.DoesNotContain("siembra-caida", cuerpo, StringComparison.Ordinal);
        Assert.DoesNotContain(servicio.Registro.Lineas, l => l.Contains("siembra-caida", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.OK, (await servicio.Cliente.GetAsync("/legal/privacidad")).StatusCode);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-25")]
    public async Task ApagadoPorConfiguracion_NoEstaDisponibleSinConsultar()
    {
        await using var servicio = await Levantar(new() { ["Asistente:Activo"] = "false" });
        var sesion = await Ingresar(servicio.Cliente, "cliente");

        var respuesta = await Consultar(servicio.Cliente, sesion, "Quiero cuentos del río");

        await Estado(HttpStatusCode.ServiceUnavailable, respuesta);
        Assert.Equal("apagado", (await Problema(respuesta)).Motivo);
        Assert.Equal(0, servicio.Proveedor.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-32")]
    public async Task ConTextosPendientes_SeRechazaSinConsultar()
    {
        await using var servicio = await Levantar();
        var sesion = await Ingresar(servicio.Cliente, "cliente");
        await using (var administracion = NpgsqlDataSource.Create(_propietaria))
        await using (var nueva = administracion.CreateCommand("UPDATE identidad.versiones_de_textos SET privacidad = 'p2' WHERE id = 1"))
        {
            await nueva.ExecuteNonQueryAsync();
        }

        try
        {
            var respuesta = await Consultar(servicio.Cliente, sesion, "Quiero cuentos del río");

            await Estado(HttpStatusCode.Forbidden, respuesta);
            Assert.Equal("ECO-TEXTOS-PENDIENTES", (await Problema(respuesta)).Codigo);
            Assert.Equal(0, servicio.Proveedor.Llamadas);
        }
        finally
        {
            await using var administracion = NpgsqlDataSource.Create(_propietaria);
            await using var vuelta = administracion.CreateCommand("UPDATE identidad.versiones_de_textos SET privacidad = 'p1' WHERE id = 1");
            await vuelta.ExecuteNonQueryAsync();
        }
    }

    [Theory]
    [Trait("Criterio", "AC-ASI-33")]
    [InlineData(ResultadoDeExigencia.Requerida, "ECO-VERIFICACION-REQUERIDA")]
    [InlineData(ResultadoDeExigencia.Fallida, "ECO-VERIFICACION-FALLIDA")]
    public async Task UnOrigenAutomatizado_DebeVerificarseAntesDeConsultar(ResultadoDeExigencia exigencia, string esperado)
    {
        await using var servicio = await Levantar();
        var sesion = await Ingresar(servicio.Cliente, "cliente");
        servicio.Exigencia.Resultado = exigencia;

        var respuesta = await Consultar(servicio.Cliente, sesion, "Quiero cuentos del río");

        await Estado(HttpStatusCode.Forbidden, respuesta);
        Assert.Equal(esperado, (await Problema(respuesta)).Codigo);
        Assert.Equal(0, servicio.Proveedor.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-19")]
    public async Task CincuentaConsultasALaVezConElProveedorLento_EntranCincoYLaTiendaNoQuedaDetras()
    {
        await using var servicio = await Levantar(new() { ["Asistente:Limites:PorMinuto"] = "1000", ["Asistente:Limites:PorDia"] = "1000" });
        servicio.Proveedor.Modo = ModoDelProveedorSimulado.Lento;
        var sesiones = new List<Sesion>();
        for (var i = 0; i < 50; i++)
        {
            sesiones.Add(await Ingresar(servicio.Cliente, "cliente"));
        }

        var comprador = sesiones[0];
        async Task<TimeSpan> Medir()
        {
            using var peticion = new HttpRequestMessage(HttpMethod.Get, "/carrito");
            peticion.Headers.Add("Cookie", comprador.Cookies);
            var inicio = System.Diagnostics.Stopwatch.GetTimestamp();
            var respuesta = await servicio.Cliente.SendAsync(peticion);
            Assert.True(respuesta.IsSuccessStatusCode || (int)respuesta.StatusCode is >= 300 and < 400, respuesta.StatusCode.ToString());
            return System.Diagnostics.Stopwatch.GetElapsedTime(inicio);
        }

        var antes = new List<TimeSpan>();
        for (var i = 0; i < 10; i++)
        {
            antes.Add(await Medir());
        }

        var reloj = System.Diagnostics.Stopwatch.StartNew();
        var consultas = sesiones.Select(async s =>
        {
            var inicio = reloj.Elapsed;
            var respuesta = await Consultar(servicio.Cliente, s, "Quiero cuentos del río");
            return (Respuesta: respuesta, Duracion: reloj.Elapsed - inicio, Problema: respuesta.IsSuccessStatusCode ? default : await Problema(respuesta));
        }).ToList();

        while (servicio.Proveedor.Llamadas < 5 && reloj.Elapsed < TimeSpan.FromSeconds(10))
        {
            await Task.Delay(50);
        }

        var durante = new List<TimeSpan>();
        for (var i = 0; i < 10; i++)
        {
            durante.Add(await Medir());
        }

        var resultados = await Task.WhenAll(consultas);

        // Entran 5 (la capacidad del proceso) y cada llamada se corta a los 30 s; las demás reciben «ocupado» al instante.
        var distribucion = string.Join(", ", resultados.GroupBy(r => $"{(int)r.Respuesta.StatusCode} {r.Problema.Codigo} {r.Problema.Motivo}").Select(g => $"{g.Key}: {g.Count()}"));
        Assert.True(servicio.Proveedor.Llamadas == 5, distribucion);
        Assert.True(resultados.Count(r => r.Problema.Codigo == "ECO-ASI-OCUPADO") == 45, distribucion);
        var ocupadas = resultados.Where(r => r.Problema.Codigo == "ECO-ASI-OCUPADO").ToList();
        var cortadas = resultados.Where(r => r.Problema.Codigo == "ECO-ASI-NO-DISPONIBLE").ToList();
        Assert.Equal(45, ocupadas.Count);
        Assert.Equal(5, cortadas.Count);
        Assert.All(cortadas, r => Assert.Equal("plazo", r.Problema.Motivo));
        Assert.All(ocupadas, r => Assert.True(r.Duracion < TimeSpan.FromSeconds(10), $"«ocupado» tardó {r.Duracion}"));
        Assert.All(cortadas, r => Assert.InRange(r.Duracion, TimeSpan.FromSeconds(25), TimeSpan.FromSeconds(33)));

        // La tienda no queda detrás del asistente: el percentil 95 durante la carga no se aleja del de antes (aserción relativa, con un piso de 1 s).
        static TimeSpan P95(List<TimeSpan> tiempos) => tiempos.Order().ElementAt((int)Math.Ceiling(tiempos.Count * 0.95) - 1);
        var tope = TimeSpan.FromTicks(Math.Max(TimeSpan.FromSeconds(1).Ticks, P95(antes).Ticks * 5));
        Assert.True(P95(durante) < tope, $"p95 antes {P95(antes)}, durante {P95(durante)}");
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-30")]
    public async Task PreviasConLaMarcaDeOtraSesion_SeDescartan()
    {
        await using var servicio = await Levantar();
        var sesion = await Ingresar(servicio.Cliente, "cliente");

        var ajena = await Consultar(servicio.Cliente, sesion, "Quiero cuentos del río", ["previa-de-otra-sesion"], marca: "marca-ajena");
        var bloqueAjeno = servicio.Proveedor.Ultima!.BloqueDeLaConsulta;
        var propia = await Consultar(servicio.Cliente, sesion, "Quiero cuentos del río", ["previa-propia"]);

        Assert.False(string.IsNullOrEmpty(sesion.Marca));
        await Estado(HttpStatusCode.OK, ajena);
        await Estado(HttpStatusCode.OK, propia);
        Assert.DoesNotContain("previa-de-otra-sesion", bloqueAjeno, StringComparison.Ordinal);
        Assert.Contains("previa-propia", servicio.Proveedor.Ultima!.BloqueDeLaConsulta, StringComparison.Ordinal);
    }

    private static async Task<(HttpStatusCode Estado, string Html)> Pagina(HttpClient cliente, Sesion sesion, string ruta)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, ruta);
        if (sesion.Cookies.Length > 0)
        {
            solicitud.Headers.Add("Cookie", sesion.Cookies);
        }

        var respuesta = await cliente.SendAsync(solicitud);
        return (respuesta.StatusCode, WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync()));
    }

    private static string Archivo(params string[] partes)
    {
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (raiz is not null && !File.Exists(Path.Combine(raiz.FullName, "BabelHub.sln")))
        {
            raiz = raiz.Parent;
        }

        return File.ReadAllText(Path.Combine([raiz!.FullName, "src", "BabelHub.Ecommerce", "BabelHub.Ecommerce.Api", .. partes]));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-26")]
    public async Task ElBoton_EstaEnElCatalogoLaFichaElCarritoYLaCuenta_YNoEnElCheckoutElPagoElIngresoNiElContacto()
    {
        await using var servicio = await Levantar();
        var cliente = await Ingresar(servicio.Cliente, "cliente");
        var visitante = new Sesion(string.Empty, string.Empty);

        foreach (var ruta in new[] { "/catalogo", "/catalogo/obras/a1000000-0000-0000-0000-000000000002", "/carrito", "/cuenta" })
        {
            var (estado, html) = await Pagina(servicio.Cliente, cliente, ruta);
            Assert.True(estado == HttpStatusCode.OK, $"{ruta}: {estado}");
            Assert.Contains("id=\"asi-boton\"", html, StringComparison.Ordinal);
        }

        foreach (var (sesion, ruta) in new[] { (visitante, "/ingreso"), (visitante, "/contacto"), (visitante, "/registro"), (cliente, "/contacto"), (cliente, "/checkout"), (cliente, "/checkout/pago") })
        {
            var (_, html) = await Pagina(servicio.Cliente, sesion, ruta);
            Assert.DoesNotContain("id=\"asi-boton\"", html, StringComparison.Ordinal);
        }

        // El checkout y el pago redirigen sin carrito: la regla del layout se comprueba también sobre la ruta misma.
        foreach (var ruta in new[] { "/checkout", "/checkout/pago", "/checkout/pago/estado", "/ingreso", "/contacto", "/textos/aceptar" })
        {
            Assert.True(BabelHub.Ecommerce.Api.Asistente.PanelDelAsistenteWeb.OcultaElBoton(ruta), ruta);
        }

        foreach (var ruta in new[] { "/catalogo", "/catalogo/obras/x", "/carrito", "/cuenta", "/cuenta/pedidos", "/biblioteca" })
        {
            Assert.False(BabelHub.Ecommerce.Api.Asistente.PanelDelAsistenteWeb.OcultaElBoton(ruta), ruta);
        }

        // No tapa un precio ni una acción: abajo a la derecha, y el pie deja libre esa franja.
        var estilos = Archivo("Web", "Estilos", "app.css");
        Assert.Matches(@"body:has\(#asi-boton\) > footer \{\s*padding-bottom: 5rem;", estilos);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-27")]
    [Trait("Criterio", "AC-ASI-28")]
    public async Task ElPanel_EsAccesible_YElAvisoVaAntesDelCampo_AntesYDespuesDeConsultar()
    {
        await using var servicio = await Levantar();
        var cliente = await Ingresar(servicio.Cliente, "cliente");

        var (_, html) = await Pagina(servicio.Cliente, cliente, "/catalogo");
        Assert.Matches("<button id=\"asi-boton\"[^>]*aria-label=\"Abrir el asistente de compra\"[^>]*aria-expanded=\"false\"[^>]*aria-controls=\"asi-panel\"", html);
        Assert.Matches("id=\"asi-panel\"[^>]*role=\"dialog\"[^>]*aria-modal=\"false\"", html.ReplaceLineEndings(" "));
        Assert.Matches("id=\"asi-log\"[^>]*aria-live=\"polite\"", html);
        var aviso = html.IndexOf("fuera del Perú", StringComparison.Ordinal);
        Assert.True(aviso > 0 && html.IndexOf("No escribas datos personales", StringComparison.Ordinal) > aviso, "el aviso completo");
        Assert.True(aviso < html.IndexOf("id=\"asi-texto\"", StringComparison.Ordinal), "el aviso va antes del campo");
        // El aviso no está dentro del registro de la conversación, que es lo único que cambia al consultar: sigue visible después.
        Assert.True(html.IndexOf("id=\"asi-aviso\"", StringComparison.Ordinal) < html.IndexOf("id=\"asi-log\"", StringComparison.Ordinal), "el aviso queda fuera del registro");
        await Estado(HttpStatusCode.OK, await Consultar(servicio.Cliente, cliente, "Quiero cuentos del río"));
        var (_, despues) = await Pagina(servicio.Cliente, cliente, "/asistente");
        Assert.True(despues.IndexOf("fuera del Perú", StringComparison.Ordinal) < despues.IndexOf("id=\"asi-texto\"", StringComparison.Ordinal));

        // Sin animaciones con «reducir movimiento»: la del panel solo existe con no-preference y el giro se apaga con reduce.
        var estilos = Archivo("Web", "Estilos", "app.css");
        Assert.Matches(@"@media \(prefers-reduced-motion: no-preference\) \{\s*\.bh-asi-panel\[data-abierto\] \{\s*animation:", estilos);
        Assert.Matches(@"@media \(prefers-reduced-motion: reduce\) \{\s*\.bh-asi-giro \{\s*animation: none !important;", estilos);
        // Escape cierra y devuelve el foco al botón.
        var guion = Archivo("wwwroot", "js", "asistente.js");
        Assert.Matches(@"function cerrarPanel\(\)[\s\S]*?boton\.focus\(\)", guion);
        Assert.Matches(@"evento\.key === 'Escape'[\s\S]{0,120}cerrarPanel\(\)", guion);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-34")]
    public void UnaConsultaEnCurso_BloqueaElEnvioYMuestraQueBusca()
    {
        var guion = Archivo("wwwroot", "js", "asistente.js");

        Assert.Matches(@"function consultar\(valor\) \{\s*if \(buscando \|\| !formulario\) \{\s*return;", guion);
        Assert.Matches(@"function ocupado\(si\) \{\s*buscando = si;\s*if \(enviar\) \{\s*enviar\.disabled = si;", guion);
    }
}

#endif
