using System.Globalization;
using BabelHub.Ecommerce.Application.Asistente.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Asistente;
using StackExchange.Redis;

namespace BabelHub.Ecommerce.Infrastructure.Asistente;

/// <summary>
/// El contador del gasto diario del asistente en el almacén de contadores de límites (D08, ASI-24): la clave <c>lim:asistente-gasto:{AAAAMMDD de Lima}</c> (dentro del
/// prefijo <c>lim:</c> que ya permite el usuario ACL <c>limites</c>; no se amplía la ACL) guarda microdólares y vence a las 48 horas. Dos guiones Lua que solo usan
/// <c>GET</c> y <c>SET … PX</c> (dentro de lo que permite la ACL): la reserva suma la cota solo si el total no pasa del tope; el ajuste resta lo reservado y suma lo real sobre la misma
/// clave. <c>NOPERM</c>, la falta de conexión o cualquier error del almacén es «no medible» (falla cerrada).
/// </summary>
internal sealed class RedisContadorDeGastoDelAsistente(IConnectionMultiplexer conexion, IReloj reloj) : IContadorDeGastoDelAsistente
{
    /// <summary>El nombre reservado dentro de <c>lim:</c>: ninguna política de límite puede llamarse así (el motor arma <c>lim:{politica}:…</c>).</summary>
    public const string NombreReservado = "asistente-gasto";

    private const long VencimientoEnMilisegundos = 48L * 60 * 60 * 1000;

    /// <summary>KEYS: 1 la clave del día. ARGV: 1 cota, 2 tope, 3 vencimiento (ms). Devuelve 1 si reservó, 0 si se pasaría del tope.</summary>
    private const string GuionDeReserva = """
        local actual = tonumber(redis.call('GET', KEYS[1]) or '0')
        local cota = tonumber(ARGV[1])
        if actual + cota > tonumber(ARGV[2]) then
          return 0
        end
        redis.call('SET', KEYS[1], tostring(actual + cota), 'PX', ARGV[3])
        return 1
        """;

    /// <summary>KEYS: 1 la clave del día de la reserva. ARGV: 1 lo reservado, 2 lo real, 3 vencimiento (ms). Nunca deja el total bajo cero.</summary>
    private const string GuionDeAjuste = """
        local valor = redis.call('GET', KEYS[1])
        if not valor then
          return 0
        end
        local nuevo = tonumber(valor) - tonumber(ARGV[1]) + tonumber(ARGV[2])
        if nuevo < 0 then
          nuevo = 0
        end
        redis.call('SET', KEYS[1], tostring(nuevo), 'PX', ARGV[3])
        return 1
        """;

    public static string Clave(DateOnly dia) => $"lim:{NombreReservado}:{dia.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}";

    public async Task<ResultadoDeLaReservaDeGasto> Reservar(CostoDeConsulta cota, CostoDeConsulta tope, CancellationToken cancelacion)
    {
        var dia = reloj.HoyEnLima;
        try
        {
            var resultado = await conexion.GetDatabase().ScriptEvaluateAsync(
                GuionDeReserva,
                [Clave(dia)],
                [cota.Microdolares, tope.Microdolares, VencimientoEnMilisegundos]).ConfigureAwait(false);
            return (long)resultado == 1
                ? ResultadoDeLaReservaDeGasto.Reservada(new ReservaDeGasto(dia, cota))
                : ResultadoDeLaReservaDeGasto.TopeAlcanzado;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // NOPERM, sin conexión, tiempo agotado o memoria llena: no se puede medir, no se consulta.
            return ResultadoDeLaReservaDeGasto.NoMedible;
        }
    }

    public async Task Ajustar(ReservaDeGasto reserva, CostoDeConsulta real, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(reserva);
        try
        {
            await conexion.GetDatabase().ScriptEvaluateAsync(
                GuionDeAjuste,
                [Clave(reserva.Dia)],
                [reserva.Reservado.Microdolares, real.Microdolares, VencimientoEnMilisegundos]).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Se conserva lo reservado (mayor que lo real): el tope sigue protegido.
        }
    }
}

/// <summary>
/// El contador del gasto en memoria del proceso: <b>solo</b> Desarrollo y Pruebas sin el almacén de contadores (una guarda de arranque lo rechaza en los demás entornos,
/// D08): se pierde al reiniciar. Mismo comportamiento que el de Redis, por día de Lima.
/// </summary>
internal sealed class MemoriaContadorDeGastoDelAsistente(IReloj reloj) : IContadorDeGastoDelAsistente
{
    private readonly Dictionary<DateOnly, long> _porDia = [];
    private readonly Lock _cerrojo = new();

    public Task<ResultadoDeLaReservaDeGasto> Reservar(CostoDeConsulta cota, CostoDeConsulta tope, CancellationToken cancelacion)
    {
        var dia = reloj.HoyEnLima;
        lock (_cerrojo)
        {
            var actual = _porDia.GetValueOrDefault(dia);
            if (actual + cota.Microdolares > tope.Microdolares)
            {
                return Task.FromResult(ResultadoDeLaReservaDeGasto.TopeAlcanzado);
            }

            _porDia[dia] = actual + cota.Microdolares;
            return Task.FromResult(ResultadoDeLaReservaDeGasto.Reservada(new ReservaDeGasto(dia, cota)));
        }
    }

    public Task Ajustar(ReservaDeGasto reserva, CostoDeConsulta real, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(reserva);
        lock (_cerrojo)
        {
            if (_porDia.TryGetValue(reserva.Dia, out var actual))
            {
                _porDia[reserva.Dia] = Math.Max(0, actual - reserva.Reservado.Microdolares + real.Microdolares);
            }
        }

        return Task.CompletedTask;
    }
}
