using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pagos.Interno;
using Npgsql;
using NpgsqlTypes;

namespace BabelHub.Ecommerce.Infrastructure.Pagos;

/// <summary>
/// Las cifras de Pagos sobre su esquema, solo de lectura y con parámetros (<c>ecommerce-indicadores</c> T07): los cobros por el instante de aprobación de la intención (un cobro sobrante no cambia ese instante ni añade una fila) y los
/// reembolsos completados por el instante en que se resolvieron. Una compensación no trae líneas. No lee ningún dato personal ni del medio de pago.
/// </summary>
internal sealed class LecturasDeCifrasDePagosPostgres(AccesoAlEsquemaDePagos acceso) : ILecturasDeCifrasDePagos
{
    public Task<IReadOnlyList<CobroAprobado>> CobrosAprobados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default) =>
        acceso.Ejecutar<IReadOnlyList<CobroAprobado>>(
            async (conexion, transaccion, token) =>
            {
                await using var comando = new NpgsqlCommand(
                    "SELECT id, aprobado_en FROM pagos.intenciones WHERE aprobado_en >= @desde AND aprobado_en < @hasta ORDER BY aprobado_en, id", conexion, transaccion);
                Periodo(comando, desde, hasta);
                var cobros = new List<CobroAprobado>();
                await using var filas = await comando.ExecuteReaderAsync(token).ConfigureAwait(false);
                while (await filas.ReadAsync(token).ConfigureAwait(false))
                {
                    cobros.Add(new CobroAprobado(filas.GetGuid(0), filas.GetFieldValue<DateTimeOffset>(1)));
                }

                return cobros;
            },
            cancelacion);

    public Task<IReadOnlyList<ReembolsoCompletado>> ReembolsosCompletados(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancelacion = default) =>
        acceso.Ejecutar<IReadOnlyList<ReembolsoCompletado>>(
            async (conexion, transaccion, token) =>
            {
                // Una sola sentencia: cada reembolso con sus líneas (ninguna si es una compensación).
                await using var comando = new NpgsqlCommand(
                    """
                    SELECT r.id, r.intencion_id, r.origen = 'compensacion', r.monto, r.envio, l.linea_id, l.monto
                    FROM pagos.reembolsos r
                    LEFT JOIN pagos.reembolso_lineas l ON l.reembolso_id = r.id AND r.origen <> 'compensacion'
                    WHERE r.estado = 'reembolsado' AND r.resuelto_en >= @desde AND r.resuelto_en < @hasta
                    ORDER BY r.resuelto_en, r.id, l.linea_id
                    """,
                    conexion,
                    transaccion);
                Periodo(comando, desde, hasta);
                var reembolsos = new List<ReembolsoCompletado>();
                var lineas = new List<LineaAReembolsar>();
                var anterior = Guid.Empty;
                await using var filas = await comando.ExecuteReaderAsync(token).ConfigureAwait(false);
                while (await filas.ReadAsync(token).ConfigureAwait(false))
                {
                    var id = filas.GetGuid(0);
                    if (id != anterior)
                    {
                        anterior = id;
                        lineas = [];
                        reembolsos.Add(new ReembolsoCompletado(filas.GetGuid(1), filas.GetBoolean(2), filas.GetDecimal(3), filas.GetDecimal(4), lineas));
                    }

                    if (!await filas.IsDBNullAsync(5, token).ConfigureAwait(false))
                    {
                        lineas.Add(new LineaAReembolsar(filas.GetGuid(5), filas.GetDecimal(6)));
                    }
                }

                return reembolsos;
            },
            cancelacion);

    private static void Periodo(NpgsqlCommand comando, DateTimeOffset desde, DateTimeOffset hasta)
    {
        comando.Parameters.Add(new NpgsqlParameter("desde", NpgsqlDbType.TimestampTz) { Value = desde.ToUniversalTime() });
        comando.Parameters.Add(new NpgsqlParameter("hasta", NpgsqlDbType.TimestampTz) { Value = hasta.ToUniversalTime() });
    }
}
