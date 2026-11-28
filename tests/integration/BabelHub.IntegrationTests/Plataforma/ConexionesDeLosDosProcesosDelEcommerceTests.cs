using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Infrastructure.Composicion;
using BabelHub.IntegrationTests.Api;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace BabelHub.IntegrationTests.Plataforma;

/// <summary>
/// En el despliegue de dos VMs la tienda (VM-VENTAS) y la réplica de gestión (VM-INVENTARIO) son <b>dos procesos con la misma cuenta</b> de la base, <c>ecommerce_acceso</c>, con <c>CONNECTION LIMIT 20</c>. Con 16 conexiones por proceso sumaban 32
/// y, a ratos, la base rechazaba con «too many connections for role» y una pantalla respondía 503 (hallazgo del E2E de web-paneles-de-gestion, 2026-11-28). Cada proceso toma ahora su parte del límite y deja sitio a los comandos de consola.
/// </summary>
public sealed class ConexionesDeLosDosProcesosDelEcommerceTests
{
    private const int LimiteDeLaCuenta = 20;

    private static int Tope(NpgsqlDataSource fuente) => new NpgsqlConnectionStringBuilder(fuente.ConnectionString).MaxPoolSize;

    private static string CadenaSinTope()
    {
        var pruebaClave = Clave();
        return new NpgsqlConnectionStringBuilder { Host = "localhost", Port = 5432, Database = "ecommerce", Username = "cuenta", Password = pruebaClave }.ConnectionString;
    }

    private static string Clave() => Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(18));

    [Fact]
    public void LosDosProcesos_SumanMenosQueElLimiteDeLaCuenta_ConSitioParaLaConsola()
    {
        using var tienda = BasesDelEcommerce.Abrir(CadenaSinTope(), HostWeb.Tienda);
        using var gestion = BasesDelEcommerce.Abrir(CadenaSinTope(), HostWeb.Gestion);

        Assert.InRange(Tope(tienda) + Tope(gestion), 2, LimiteDeLaCuenta - 2);
        // La tienda atiende al público: se queda con la parte mayor. La gestión conserva holgura para sus trabajos y una auditoría dentro de otra transacción.
        Assert.True(Tope(tienda) > Tope(gestion));
        Assert.True(Tope(gestion) >= 4);
    }

    [Fact]
    public void UnTopeEscritoEnLaCadena_SigueMandando()
    {
        using var fuente = BasesDelEcommerce.Abrir(CadenaSinTope() + ";Maximum Pool Size=9", HostWeb.Gestion);

        Assert.Equal(9, Tope(fuente));
    }

    [Theory]
    [InlineData("tienda", HostWeb.Tienda)]
    [InlineData("gestion", HostWeb.Gestion)]
    public async Task CadaAnfitrion_AbreSuBaseConElTopeDeSuRol(string rol, HostWeb esperado)
    {
        await using var app = AnfitrionDelEcommerceTests.CompuestoComo(rol);
        using var deReferencia = BasesDelEcommerce.Abrir(CadenaSinTope(), esperado);

        Assert.Equal(Tope(deReferencia), Tope(app.Services.GetRequiredService<NpgsqlDataSource>()));
    }

    [Fact]
    public async Task ConLaTiendaYLaGestionAPlenoUso_LaBaseNoRechazaANadie()
    {
        await using var contenedor = new PostgreSqlBuilder("postgres:17-alpine").Build();
        await contenedor.StartAsync();
        var pruebaClave = Clave();
        await using (var propietaria = NpgsqlDataSource.Create(contenedor.GetConnectionString()))
        await using (var crear = propietaria.CreateCommand($"CREATE ROLE ecommerce_acceso LOGIN PASSWORD '{pruebaClave}' CONNECTION LIMIT {LimiteDeLaCuenta}"))
        {
            await crear.ExecuteNonQueryAsync();
        }

        var cadena = new NpgsqlConnectionStringBuilder(contenedor.GetConnectionString()) { Username = "ecommerce_acceso", Password = pruebaClave }.ConnectionString;
        await using var tienda = BasesDelEcommerce.Abrir(cadena, HostWeb.Tienda);
        await using var gestion = BasesDelEcommerce.Abrir(cadena, HostWeb.Gestion);

        // 40 consultas lentas a la vez por proceso: lo que no cabe espera su turno en el grupo; ninguna llega a la base por encima del límite.
        async Task Consultar(NpgsqlDataSource fuente)
        {
            await using var orden = fuente.CreateCommand("SELECT pg_sleep(0.2)");
            await orden.ExecuteNonQueryAsync();
        }

        var todas = Enumerable.Range(0, 40).SelectMany(_ => new[] { Consultar(tienda), Consultar(gestion) });

        await Task.WhenAll(todas);
    }
}
