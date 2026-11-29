using System.Text;
using Docker.DotNet.Models;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;

namespace BabelHub.IntegrationTests.Api;

/// <summary>
/// Prueba el <c>infra/nginx/nginx.conf</c> real: un Nginx con esa configuración delante de un servidor que devuelve las cabeceras que le
/// llegan. Un contenedor hace de cloudflared (con la dirección fija en la que Nginx confía) y otro de cualquier otro equipo de la red.
/// Lo único que se cambia del archivo es esa dirección, por una de una red de prueba que no choque con la de un ensayo en marcha; que sea la de
/// cloudflared en el Compose lo comprueba <c>ComposePorVmTests</c>.
/// </summary>
public sealed class NginxDelBordeTests : IAsyncLifetime
{
    private const string DireccionDeCloudflaredEnElArchivo = "10.213.10.2";
    private const string DireccionDeCloudflaredEnLaPrueba = "10.214.10.2";

    private const string ConfiguracionDelServidorDeEco = """
        events {}
        http {
            server {
                listen 8080;
                listen 8081;
                location ~ ^/(css|js|lib|img)/no-existe {
                    default_type text/html;
                    return 404 "<html>relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno secreto-de-pagina</html>";
                }
                location ~ \.css$ { default_type text/css; return 200 "relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno "; }
                location ~ \.js$ { default_type text/javascript; return 200 "relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno "; }
                location ~ \.svg$ { default_type image/svg+xml; return 200 "relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno "; }
                location = /pagina { default_type text/html; return 200 "relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno "; }
                location = /api/problema { default_type application/problem+json; return 200 "relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno relleno "; }
                location = /catalogo-que-falla { return 444; }
                location = /css/falla.css { return 444; }
                location / {
                    default_type text/plain;
                    return 200 "origen=[$http_x_origen_cliente];xff=[$http_x_forwarded_for];fwd=[$http_forwarded];real=[$http_x_real_ip];servicio=[$http_x_credencial_de_servicio];reenviado=[$http_x_origen_reenviado];credorigen=[$http_x_credencial_de_origen];puerto=[$server_port]";
                }
            }
        }
        """;

    private INetwork? _red;
    private IContainer? _eco;
    private IContainer? _borde;
    private IContainer? _tunel;

    public async Task InitializeAsync()
    {
        _red = new NetworkBuilder()
            .WithCreateParameterModifier(p => p.IPAM = new IPAM { Config = [new IPAMConfig { Subnet = "10.214.10.0/28", IPRange = "10.214.10.8/29" }] })
            .Build();
        await _red.CreateAsync();

        _eco = new ContainerBuilder("nginx:1.27-alpine")
            .WithNetwork(_red)
            .WithNetworkAliases("ecommerce", "ecommerce-gestion")
            .WithResourceMapping(Encoding.UTF8.GetBytes(ConfiguracionDelServidorDeEco), "/etc/nginx/nginx.conf")
            .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("wget", "-qO-", "-T", "2", "http://127.0.0.1:8080/"))
            .Build();
        await _eco.StartAsync();

        var configuracion = await File.ReadAllTextAsync(Path.Combine(BuscarRaiz(), "infra", "nginx", "nginx.conf"));
        Assert.Contains($"set_real_ip_from {DireccionDeCloudflaredEnElArchivo};", configuracion, StringComparison.Ordinal);
        configuracion = configuracion.Replace(DireccionDeCloudflaredEnElArchivo, DireccionDeCloudflaredEnLaPrueba, StringComparison.Ordinal);

        _borde = new ContainerBuilder("nginx:1.27-alpine")
            .WithNetwork(_red)
            .WithNetworkAliases("borde")
            .WithResourceMapping(Encoding.UTF8.GetBytes(configuracion), "/etc/nginx/nginx.conf")
            .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("wget", "-qO-", "-T", "2", "http://127.0.0.1:8080/health"))
            .Build();
        await _borde.StartAsync();

        var nombreDeLaRed = _red.Name;
        _tunel = new ContainerBuilder("nginx:1.27-alpine")
            .WithNetwork(_red)
            .WithCreateParameterModifier(p => p.NetworkingConfig!.EndpointsConfig![nombreDeLaRed].IPAMConfig = new EndpointIPAMConfig { IPv4Address = DireccionDeCloudflaredEnLaPrueba })
            .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("true"))
            .Build();
        await _tunel.StartAsync();
    }

    public async Task DisposeAsync()
    {
        if (_tunel is not null)
        {
            await _tunel.DisposeAsync();
        }

        if (_borde is not null)
        {
            await _borde.DisposeAsync();
        }

        if (_eco is not null)
        {
            await _eco.DisposeAsync();
        }

        if (_red is not null)
        {
            await _red.DeleteAsync();
        }
    }

    /// <summary>Hace una solicitud al borde desde el contenedor dado, con las cabeceras dadas, y devuelve lo que vio el servidor de eco.</summary>
    private static async Task<Dictionary<string, string>> PedirDesde(IContainer cliente, params string[] cabeceras)
    {
        var argumentos = new List<string> { "wget", "-qO-", "-T", "5" };
        argumentos.AddRange(cabeceras.Select(c => "--header=" + c));
        argumentos.Add("http://borde:8080/cualquier-ruta");

        var resultado = await cliente.ExecAsync(argumentos);
        Assert.True(resultado.ExitCode == 0, resultado.Stderr + resultado.Stdout);

        return resultado.Stdout.Trim().Split(';')
            .Select(par => par.Split('=', 2))
            .ToDictionary(p => p[0], p => p[1].Trim('[', ']'));
    }

    /// <summary>Como cloudflared: desde la dirección en la que Nginx confía.</summary>
    private Task<Dictionary<string, string>> Pedir(params string[] cabeceras) => PedirDesde(_tunel!, cabeceras);

    /// <summary>El código HTTP que da el borde a una ruta, desde el contenedor que hace de cloudflared.</summary>
    private async Task<string> EstadoDe(string servidor, string ruta)
    {
        var resultado = await _tunel!.ExecAsync(["sh", "-c", $"wget -S -O /dev/null -T 5 --header='Host: {servidor}' http://borde:8080{ruta} 2>&1"]);
        var coincidencia = System.Text.RegularExpressions.Regex.Match(resultado.Stdout + resultado.Stderr, @"HTTP/\S+\s+(\d{3})", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(2));
        return coincidencia.Success ? coincidencia.Groups[1].Value : resultado.Stdout.Replace('\n', ' ') + "|" + resultado.ExitCode;
    }

    [Fact]
    [Trait("Criterio", "AC-SEG-15")]
    public async Task LaGestion_SoloSeSirveALoQueLlegaPorElTunel()
    {
        var resultado = await _eco!.ExecAsync(["sh", "-c", "wget -S -O /dev/null -T 5 --header='Host: gestion.example.org' http://borde:8080/ingreso 2>&1"]);

        Assert.Contains("403", resultado.Stdout + resultado.Stderr, StringComparison.Ordinal);
        Assert.Equal("200", await EstadoDe("gestion.example.org", "/ingreso"));
    }

    [Theory]
    [InlineData("tienda.example.org")]
    [InlineData("gestion.example.org")]
    [Trait("Criterio", "AC-BUS-23")]
    public async Task ElTextoBuscado_NoQuedaEnElRegistroDeAcceso_NiEnElDeErrores(string servidor)
    {
        Assert.Equal("200", await EstadoDe(servidor, "/catalogo?q=buscado-acceso-7431"));
        // El destino corta la conexión: el servidor web escribiría el fallo con la línea de la solicitud y su referente.
        var resultado = await _tunel!.ExecAsync(["sh", "-c", $"wget -S -O /dev/null -T 5 --header='Host: {servidor}' --header='Referer: https://{servidor}/catalogo?q=buscado-referente-7431' 'http://borde:8080/catalogo-que-falla?q=buscado-error-7431' 2>&1"]);

        Assert.Contains(" 502", resultado.Stdout + resultado.Stderr, StringComparison.Ordinal);
        var (salida, errores) = await _borde!.GetLogsAsync(timestampsEnabled: false);
        Assert.Contains("\"GET /catalogo HTTP/1.1\" 200", salida, StringComparison.Ordinal);
        Assert.Contains("\"GET /catalogo-que-falla HTTP/1.1\" 502", salida, StringComparison.Ordinal);
        Assert.DoesNotContain("buscado-", salida + errores, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("tienda.example.org")]
    [InlineData("gestion.example.org")]
    [Trait("Criterio", "AC-BUS-23")]
    public async Task LoBuscadoEnElReferente_NoQuedaEnLosRegistros_CuandoFallaUnArchivoFijo(string servidor)
    {
        // La página de resultados pide sus estilos con la dirección completa como referente.
        var resultado = await _tunel!.ExecAsync(["sh", "-c", $"wget -S -O /dev/null -T 5 --header='Host: {servidor}' --header='Referer: https://{servidor}/catalogo?q=buscado-estatico-7431' 'http://borde:8080/css/falla.css' 2>&1"]);

        Assert.Contains(" 502", resultado.Stdout + resultado.Stderr, StringComparison.Ordinal);
        var (salida, errores) = await _borde!.GetLogsAsync(timestampsEnabled: false);
        var linea = Assert.Single(salida.Split('\n'), l => l.Contains("\"GET /css/falla.css HTTP/1.1\" 502", StringComparison.Ordinal));
        // Sin el registro de errores, el de acceso dice qué pasó: el estado del destino, el del límite y el identificador de la solicitud.
        Assert.Matches(@"destino=\S*502\S* limite=\S+ id=[0-9a-f]{32}", linea);
        Assert.DoesNotContain("buscado-", salida + errores, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("tienda.example.org", "8080")]
    [InlineData("gestion.example.org", "8081")]
    [Trait("Criterio", "AC-PLA-04")]
    public async Task LaTiendaVaAlEcommerceDeEstaVm_YLaGestionSoloALaReplicaDeGestion(string servidor, string puerto)
    {
        var visto = await Pedir("Host: " + servidor);

        Assert.Equal(puerto, visto["puerto"]);
    }

    [Fact]
    [Trait("Criterio", "AC-SEG-15")]
    public async Task QuienNoEsCloudflared_NoPuedeFijarElOrigen_NiConCfConnectingIpNiConXOrigenCliente()
    {
        var visto = await PedirDesde(_eco!, "CF-Connecting-IP: 203.0.113.7", "X-Origen-Cliente: 198.51.100.99", "X-Forwarded-For: 198.51.100.99");

        Assert.Equal(string.Empty, visto["origen"]);
        Assert.Equal(string.Empty, visto["xff"]);
    }

    [Theory]
    [InlineData("tienda.example.org")]
    [InlineData("gestion.example.org")]
    [Trait("Criterio", "AC-NOT-11")]
    public async Task LasIntegracionesInternasDeNotificaciones_NoExistenEnElBordePublico_ElRestoSiPasa(string servidor)
    {
        Assert.Equal("404", await EstadoDe(servidor, "/api/ecommerce/v1/integraciones/n8n/estados"));
        Assert.Equal("404", await EstadoDe(servidor, "/api/ecommerce/v1/integraciones/n8n/otra-cosa"));
        Assert.Equal("404", await EstadoDe(servidor, "/api/ecommerce/v1/integraciones/inventario/avisos"));
        // El enrutado de la aplicación no distingue mayúsculas: tampoco el borde.
        Assert.Equal("404", await EstadoDe(servidor, "/API/ecommerce/v1/integraciones/N8N/estados"));
        Assert.Equal("404", await EstadoDe(servidor, "/api/ecommerce/v1/Integraciones/Inventario/avisos"));
        Assert.Equal("200", await EstadoDe(servidor, "/api/ecommerce/v1/integraciones/pasarela/avisos"));
    }

    /// <summary>El código de un comprobante viaja en la ruta: ni el registro de acceso ni el de errores lo anotan, tampoco con la dirección en mayúsculas, con un límite excedido o con la aplicación caída.</summary>
    [Theory]
    [InlineData("tienda.example.org")]
    [InlineData("gestion.example.org")]
    [Trait("Criterio", "AC-CPB-17")]
    public async Task ElCodigoDeUnComprobante_NoQuedaEnLosRegistrosDelBorde(string servidor)
    {
        const string centinela = "c0de0000c0de0000c0de0000c0de0000";
        Assert.Equal("200", await EstadoDe(servidor, $"/comprobante/{centinela}"));
        await EstadoDe(servidor, $"/COMPROBANTE/{centinela}");
        await EstadoDe(servidor, $"//comprobante/{centinela}");
        // Más pedidos seguidos que la ráfaga: el rechazo del límite tampoco anota la ruta.
        var rafaga = await _tunel!.ExecAsync(["sh", "-c", $"for i in $(seq 1 80); do wget -q -O /dev/null -T 5 --header='Host: {servidor}' http://borde:8080/comprobante/{centinela} 2>/dev/null & done; wait"]);
        Assert.Equal(0, rafaga.ExitCode);
        await Task.Delay(TimeSpan.FromSeconds(5));
        await _eco!.StopAsync();
        Assert.NotEqual("200", await EstadoDe(servidor, $"/comprobante/{centinela}"));
        await EstadoDe(servidor, "/testigo-de-los-registros");

        var (salida, errores) = await _borde!.GetLogsAsync();
        var registros = salida + errores;
        Assert.Contains("testigo-de-los-registros", registros, StringComparison.Ordinal);
        Assert.DoesNotContain(centinela, registros, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Criterio", "AC-SEG-15")]
    public async Task ConLaDireccionDelClienteEntregadaPorElTunel_ElBordeLaFijaComoXOrigenCliente()
    {
        var visto = await Pedir("CF-Connecting-IP: 203.0.113.7");

        Assert.Equal("203.0.113.7", visto["origen"]);
    }

    [Fact]
    [Trait("Criterio", "AC-SEG-15")]
    public async Task ConUnaDireccionIPv6_LaFijaTalCual()
    {
        var visto = await Pedir("CF-Connecting-IP: 2001:db8:85a3:1::1");

        Assert.Equal("2001:db8:85a3:1::1", visto["origen"]);
    }

    [Fact]
    [Trait("Criterio", "AC-SEG-15")]
    public async Task LasCabecerasDeReenvioYDeOrigenDelCliente_NuncaLleganALaAplicacion()
    {
        var visto = await Pedir(
            "CF-Connecting-IP: 203.0.113.7",
            "X-Origen-Cliente: 198.51.100.99",
            "X-Forwarded-For: 198.51.100.99",
            "Forwarded: for=198.51.100.99",
            "X-Real-IP: 198.51.100.99",
            "X-Origen-Reenviado: 198.51.100.99",
            "X-Credencial-De-Origen: credencial-falsa",
            "X-Credencial-De-Servicio: credencial-falsa");

        Assert.Equal("203.0.113.7", visto["origen"]);
        Assert.Equal(string.Empty, visto["xff"]);
        Assert.Equal(string.Empty, visto["fwd"]);
        Assert.Equal(string.Empty, visto["real"]);
        Assert.Equal(string.Empty, visto["reenviado"]);
        Assert.Equal(string.Empty, visto["credorigen"]);
        Assert.Equal(string.Empty, visto["servicio"]);
    }

    [Fact]
    [Trait("Criterio", "AC-SEG-15")]
    public async Task SinCfConnectingIpAunqueElClienteEnvieXOrigenCliente_NoSeFijaNingunOrigen()
    {
        var visto = await Pedir("X-Origen-Cliente: 198.51.100.99", "X-Forwarded-For: 198.51.100.99");

        Assert.Equal(string.Empty, visto["origen"]);
        Assert.Equal(string.Empty, visto["xff"]);
    }

    [Theory]
    [Trait("Criterio", "AC-SEG-20")]
    [InlineData("no-es-una-ip")]
    [InlineData("203.0.113.7, 198.51.100.1")]
    [InlineData("203.0.113.7 198.51.100.1")]
    [InlineData("<script>")]
    [InlineData("203.0.113.7:8080")]
    public async Task ConUnaCfConnectingIpInvalidaOConVariasDirecciones_NoSeFijaNingunOrigen(string valor)
    {
        var visto = await Pedir("CF-Connecting-IP: " + valor);

        Assert.Equal(string.Empty, visto["origen"]);
    }

    /// <summary>Las cabeceras con las que el borde responde a una ruta pedida con <c>Accept-Encoding: gzip</c> (o sin ella).</summary>
    private async Task<string> Respuesta(string servidor, string ruta, bool aceptaGzip = true)
    {
        var codificacion = aceptaGzip ? "--header='Accept-Encoding: gzip'" : string.Empty;
        var resultado = await _tunel!.ExecAsync(["sh", "-c", $"wget -S -O /dev/null -T 5 --header='Host: {servidor}' {codificacion} http://borde:8080{ruta} 2>&1; true"]);
        return resultado.Stdout + resultado.Stderr;
    }

    [Theory]
    [Trait("Criterio", "AC-WEB-16")]
    [InlineData("tienda.example.org", "/css/app.css")]
    [InlineData("tienda.example.org", "/js/bh.js")]
    [InlineData("tienda.example.org", "/lib/htmx/htmx.min.js")]
    [InlineData("tienda.example.org", "/img/logo.svg")]
    [InlineData("gestion.example.org", "/css/app.css")]
    public async Task LosEstilosGuionesEImagenesVectoriales_SalenComprimidosEnLosDosHosts(string servidor, string ruta)
    {
        var respuesta = await Respuesta(servidor, ruta);

        Assert.Contains("200 OK", respuesta, StringComparison.Ordinal);
        Assert.Contains("Content-Encoding: gzip", respuesta, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Vary: Accept-Encoding", respuesta, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Content-Encoding", await Respuesta(servidor, ruta, aceptaGzip: false), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// BREACH: nada que pueda llevar un secreto (una página con su token antifalsificación, un problema, una respuesta de la API) se comprime, aunque lo pida el cliente y aunque la dirección imite la de un archivo.
    /// </summary>
    [Theory]
    [Trait("Criterio", "AC-WEB-16")]
    [InlineData("tienda.example.org", "/pagina")]
    [InlineData("tienda.example.org", "/api/problema")]
    [InlineData("tienda.example.org", "/pagina?x=/css/app.css")]
    [InlineData("tienda.example.org", "/cuenta/estilo.css")]
    [InlineData("gestion.example.org", "/pagina")]
    [InlineData("gestion.example.org", "/api/problema")]
    public async Task LasPaginasYLosProblemas_NuncaSeComprimen(string servidor, string ruta)
    {
        var respuesta = await Respuesta(servidor, ruta);

        Assert.Contains("200 OK", respuesta, StringComparison.Ordinal);
        Assert.DoesNotContain("Content-Encoding", respuesta, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [Trait("Criterio", "AC-WEB-16")]
    [InlineData("tienda.example.org")]
    [InlineData("gestion.example.org")]
    public async Task UnArchivoEstaticoQueNoExiste_Es404DelBorde_SinLaPaginaDeLaAplicacionNiCompresion(string servidor)
    {
        var respuesta = await _tunel!.ExecAsync(["sh", "-c", $"(printf 'GET /css/no-existe.css HTTP/1.1\r\nHost: {servidor}\r\nAccept-Encoding: gzip\r\nConnection: close\r\n\r\n'; sleep 2) | nc -w 5 borde 8080"]);

        Assert.Contains("404 Not Found", respuesta.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("Content-Encoding", respuesta.Stdout, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secreto-de-pagina", respuesta.Stdout, StringComparison.Ordinal);
        Assert.Contains("Content-Security-Policy: default-src 'none'", respuesta.Stdout, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Strict-Transport-Security: max-age=31536000", respuesta.Stdout, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("X-Content-Type-Options: nosniff", respuesta.Stdout, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>nginx decide la ruta con la dirección normalizada y reenvía la original: una que solo normalizada parece un archivo no pasa, o una página de la aplicación saldría comprimida.</summary>
    [Theory]
    [Trait("Criterio", "AC-WEB-16")]
    [InlineData("tienda.example.org", "/pagina/..%2Fcss%2Fa.css")]
    [InlineData("tienda.example.org", "/indice-infinito/..%2fjs%2fa.js")]
    [InlineData("gestion.example.org", "/pagina/..%2Fcss%2Fa.css")]
    [InlineData("tienda.example.org", "/css/%61pp.css")]
    public async Task UnaDireccionQueSoloNormalizadaPareceUnArchivo_NoLlegaALaAplicacionNiSeComprime(string servidor, string ruta)
    {
        var respuesta = await _tunel!.ExecAsync(["sh", "-c", $"(printf '%s\r\n' 'GET {ruta} HTTP/1.1' 'Host: {servidor}' 'Accept-Encoding: gzip' 'Connection: close' ''; sleep 2) | nc -w 5 borde 8080"]);

        Assert.Contains("404 Not Found", respuesta.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("Content-Encoding", respuesta.Stdout, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("relleno", respuesta.Stdout, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-WEB-16")]
    public async Task UnArchivoPedidoConSuVersionEnLaConsulta_SaleComprimido()
    {
        Assert.Contains("Content-Encoding: gzip", await Respuesta("tienda.example.org", "/css/app.css?v=abc123"), StringComparison.OrdinalIgnoreCase);
    }

    private static string BuscarRaiz()
    {
        var directorio = new DirectoryInfo(AppContext.BaseDirectory);
        while (directorio is not null && !File.Exists(Path.Combine(directorio.FullName, "AGENTS.md")))
        {
            directorio = directorio.Parent;
        }

        return directorio?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }
}
