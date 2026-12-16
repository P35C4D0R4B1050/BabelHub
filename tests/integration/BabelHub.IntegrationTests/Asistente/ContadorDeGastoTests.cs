using BabelHub.Ecommerce.Application.Asistente.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Asistente;
using BabelHub.Ecommerce.Infrastructure.Asistente;
using BabelHub.IntegrationTests.Limites;
using StackExchange.Redis;

namespace BabelHub.IntegrationTests.Asistente;

internal sealed class RelojDeLima(DateTimeOffset ahora) : IReloj
{
    public DateTimeOffset Ahora { get; set; } = ahora;

    public DateOnly HoyEnLima => DateOnly.FromDateTime(Ahora.ToOffset(TimeSpan.FromHours(-5)).DateTime);
}

/// <summary>El contador del gasto contra un Redis real con la ACL de producción (usuario <c>limites</c>), D08 y AC-ASI-24.</summary>
[Trait("Categoria", "Integracion")]
public sealed class ContadorDeGastoTests(RedisDeContadoresFixture redis) : IClassFixture<RedisDeContadoresFixture>
{
    private static readonly CostoDeConsulta Tope = CostoDeConsulta.DeDolares(2m);

    // Cada prueba usa un día distinto para no mezclar contadores.
    private static RelojDeLima Reloj() => new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero).AddDays(Random.Shared.Next(1, 300_000)));

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public async Task Reservar_HastaElTope_ReservaYLuegoRechazaConElUsuarioRestringido()
    {
        var reloj = Reloj();
        var contador = new RedisContadorDeGastoDelAsistente(redis.Limites, reloj);

        var primera = await contador.Reservar(new CostoDeConsulta(1_500_000), Tope, default);
        var segunda = await contador.Reservar(new CostoDeConsulta(600_000), Tope, default);
        var tercera = await contador.Reservar(new CostoDeConsulta(500_000), Tope, default);

        Assert.Equal(EstadoDeLaReservaDeGasto.Reservada, primera.Estado);
        Assert.Equal(EstadoDeLaReservaDeGasto.TopeAlcanzado, segunda.Estado);
        Assert.Equal(EstadoDeLaReservaDeGasto.Reservada, tercera.Estado);
        var clave = RedisContadorDeGastoDelAsistente.Clave(reloj.HoyEnLima);
        Assert.Equal(2_000_000, (long)await redis.Bd.StringGetAsync(clave));
        var vigencia = await redis.Bd.KeyTimeToLiveAsync(clave);
        Assert.InRange(vigencia!.Value, TimeSpan.FromHours(47), TimeSpan.FromHours(48));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public async Task Ajustar_ConElCostoReal_DejaElTotalRealSobreLaClaveDeLaReserva()
    {
        var reloj = Reloj();
        var contador = new RedisContadorDeGastoDelAsistente(redis.Limites, reloj);
        var reserva = (await contador.Reservar(new CostoDeConsulta(8_000), Tope, default)).Reserva!;

        // La consulta cruza la medianoche de Lima: el ajuste va a la clave del día de la reserva.
        reloj.Ahora = reloj.Ahora.AddDays(1);
        await contador.Ajustar(reserva, new CostoDeConsulta(1_750), default);

        Assert.Equal(1_750, (long)await redis.Bd.StringGetAsync(RedisContadorDeGastoDelAsistente.Clave(reserva.Dia)));
        Assert.False(await redis.Bd.KeyExistsAsync(RedisContadorDeGastoDelAsistente.Clave(reloj.HoyEnLima)));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public async Task Reservar_AlDiaSiguiente_VuelveAResponder()
    {
        var reloj = Reloj();
        var contador = new RedisContadorDeGastoDelAsistente(redis.Limites, reloj);
        await contador.Reservar(Tope, Tope, default);
        Assert.Equal(EstadoDeLaReservaDeGasto.TopeAlcanzado, (await contador.Reservar(new CostoDeConsulta(1), Tope, default)).Estado);

        reloj.Ahora = reloj.Ahora.AddDays(1);

        Assert.Equal(EstadoDeLaReservaDeGasto.Reservada, (await contador.Reservar(new CostoDeConsulta(1), Tope, default)).Estado);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public async Task Reservar_ConcurrentementeCercaDelTope_NuncaLoPasa()
    {
        var reloj = Reloj();
        var contador = new RedisContadorDeGastoDelAsistente(redis.Limites, reloj);
        await contador.Reservar(new CostoDeConsulta(1_950_000), Tope, default);

        var resultados = await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => contador.Reservar(new CostoDeConsulta(8_012), Tope, default)));

        Assert.Equal(6, resultados.Count(r => r.Estado == EstadoDeLaReservaDeGasto.Reservada));
        Assert.True((long)await redis.Bd.StringGetAsync(RedisContadorDeGastoDelAsistente.Clave(reloj.HoyEnLima)) <= Tope.Microdolares);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public async Task Reservar_SinPermisoSobreLaClave_NoEsMedible()
    {
        // Un usuario sin el prefijo lim: recibe NOPERM, como un permiso mal configurado.
        await redis.Bd.ExecuteAsync("ACL", "SETUSER", "sinpermiso", "on", ">clave-sin-permiso-0123456789abcdef", "~otra:*", "+@all");
        var opciones = ConfigurationOptions.Parse(redis.Administracion.GetEndPoints()[0].ToString()!);
        opciones.User = "sinpermiso";
        opciones.Password = "clave-sin-permiso-0123456789abcdef";
        await using var conexion = await ConnectionMultiplexer.ConnectAsync(opciones);

        var resultado = await new RedisContadorDeGastoDelAsistente(conexion, Reloj()).Reservar(new CostoDeConsulta(1), Tope, default);

        Assert.Equal(EstadoDeLaReservaDeGasto.NoMedible, resultado.Estado);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public async Task Reservar_SinConexion_NoEsMedible()
    {
        var opciones = ConfigurationOptions.Parse("127.0.0.1:1");
        opciones.AbortOnConnectFail = false;
        opciones.ConnectTimeout = 200;
        opciones.AsyncTimeout = 200;
        opciones.SyncTimeout = 200;
        await using var caida = await ConnectionMultiplexer.ConnectAsync(opciones);

        var resultado = await new RedisContadorDeGastoDelAsistente(caida, Reloj()).Reservar(new CostoDeConsulta(1), Tope, default);

        Assert.Equal(EstadoDeLaReservaDeGasto.NoMedible, resultado.Estado);
    }

    [Fact]
    public void ElNombreReservado_NoEsElDeNingunaPolitica()
    {
        Assert.DoesNotContain(PoliticasDeLimite.Todas.Concat(PoliticasDeLimite.Generales), p => p.Valor == RedisContadorDeGastoDelAsistente.NombreReservado);
        Assert.StartsWith("lim:asistente-gasto:", RedisContadorDeGastoDelAsistente.Clave(new DateOnly(2026, 12, 16)), StringComparison.Ordinal);
        Assert.Equal("lim:asistente-gasto:20261216", RedisContadorDeGastoDelAsistente.Clave(new DateOnly(2026, 12, 16)));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-24")]
    public async Task EnMemoria_ReservaAjustaYCambiaDeDia()
    {
        var reloj = Reloj();
        var contador = new MemoriaContadorDeGastoDelAsistente(reloj);

        var reserva = (await contador.Reservar(new CostoDeConsulta(1_999_000), Tope, default)).Reserva!;
        Assert.Equal(EstadoDeLaReservaDeGasto.TopeAlcanzado, (await contador.Reservar(new CostoDeConsulta(2_000), Tope, default)).Estado);
        await contador.Ajustar(reserva, new CostoDeConsulta(1_000), default);
        Assert.Equal(EstadoDeLaReservaDeGasto.Reservada, (await contador.Reservar(new CostoDeConsulta(2_000), Tope, default)).Estado);

        reloj.Ahora = reloj.Ahora.AddDays(1);
        Assert.Equal(EstadoDeLaReservaDeGasto.Reservada, (await contador.Reservar(Tope, Tope, default)).Estado);
    }
}
