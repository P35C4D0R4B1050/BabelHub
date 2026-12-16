using System.Globalization;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Application.Asistente;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Shared.Errores;

namespace BabelHub.Ecommerce.Api.Asistente;

/// <summary>
/// La traducción de los fallos del asistente a los códigos y estados de <c>plan.md</c> §4: siempre <c>application/problem+json</c> con <c>code</c> y <c>traceId</c>, sin el texto
/// de la consulta (ASI-18). El motivo de <c>ECO-ASI-NO-DISPONIBLE</c> va en <c>errores</c> (<c>campo: motivo</c>); el límite lleva <c>Retry-After</c>.
/// </summary>
public static class ProblemasDelAsistente
{
    public const string CodigoCuerpoDemasiadoGrande = "ECO-ASI-CUERPO-DEMASIADO-GRANDE";

    private sealed record Publicada(string Codigo, int Estado, bool ConMotivo = false);

    private static readonly Dictionary<string, Publicada> PorClave = new(StringComparer.Ordinal)
    {
        [ClavesDelAsistente.ConsultaDemasiadoLarga] = new("ECO-ASI-CONSULTA-DEMASIADO-LARGA", StatusCodes.Status422UnprocessableEntity),
        [ClavesDelAsistente.ValidacionInvalida] = new("ECO-VALIDACION-INVALIDA", StatusCodes.Status400BadRequest),
        [ClavesDelAsistente.SoloClientes] = new("ECO-ASI-SOLO-CLIENTES", StatusCodes.Status403Forbidden),
        [ClavesDelAsistente.TextosPendientes] = new("ECO-TEXTOS-PENDIENTES", StatusCodes.Status403Forbidden),
        [ClavesDelAsistente.LimiteExcedido] = new("ECO-LIMITE-EXCEDIDO", StatusCodes.Status429TooManyRequests),
        [ClavesDelAsistente.Ocupado] = new("ECO-ASI-OCUPADO", StatusCodes.Status503ServiceUnavailable),
        [ClavesDelAsistente.NoDisponible] = new("ECO-ASI-NO-DISPONIBLE", StatusCodes.Status503ServiceUnavailable, ConMotivo: true),
        [RespuestaExterna<object>.ClaveServicioNoDisponible] = new("ECO-SERVICIO-NO-DISPONIBLE", StatusCodes.Status503ServiceUnavailable),
        ["verificacion-requerida"] = new("ECO-VERIFICACION-REQUERIDA", StatusCodes.Status403Forbidden),
        ["verificacion-fallida"] = new("ECO-VERIFICACION-FALLIDA", StatusCodes.Status403Forbidden),
        ["cuerpo-demasiado-grande"] = new(CodigoCuerpoDemasiadoGrande, StatusCodes.Status413PayloadTooLarge),
    };

    private static readonly Dictionary<string, string> Detalles = new(StringComparer.Ordinal)
    {
        ["ECO-ASI-CONSULTA-DEMASIADO-LARGA"] = "Escribe 500 caracteres como máximo.",
        ["ECO-ASI-SOLO-CLIENTES"] = "El asistente es para clientes con cuenta.",
        ["ECO-ASI-OCUPADO"] = "El asistente está ocupado. Inténtalo de nuevo en unos segundos.",
        ["ECO-ASI-NO-DISPONIBLE"] = "El asistente no está disponible. Puedes seguir comprando con normalidad.",
        [CodigoCuerpoDemasiadoGrande] = "La consulta es demasiado grande.",
    };

    public static async Task Escribir(HttpContext contexto, OpcionesDeErrores opciones, ErrorDeAplicacion error)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(error);
        var generico = ProblemasHttp.Crear(contexto, opciones, error.Categoria, error.Clave, error.Errores);
        if (!PorClave.TryGetValue(error.Clave, out var publicada))
        {
            await ProblemasHttp.Escribir(contexto, generico with { Errores = [] }).ConfigureAwait(false);
            return;
        }

        var motivo = error.Errores.FirstOrDefault(e => e.Campo == ClavesDelAsistente.Motivo)?.Clave;
        var problema = generico with
        {
            Code = publicada.Codigo,
            Status = publicada.Estado,
            Detail = Detalles.GetValueOrDefault(publicada.Codigo, generico.Detail),
            Errores = publicada.ConMotivo && motivo is not null ? [new ErrorDeCampoDto(ClavesDelAsistente.Motivo, motivo)] : [],
        };

        if (error.Categoria == CategoriaDeError.Limite)
        {
            var espera = int.TryParse(error.Errores.FirstOrDefault(e => e.Campo == ClavesDelAsistente.EsperaEnSegundos)?.Clave, NumberStyles.None, CultureInfo.InvariantCulture, out var s) ? Math.Max(1, s) : 1;
            await ProblemasHttp.Escribir(
                contexto,
                new RespuestaDeLimiteDto
                {
                    Type = problema.Type,
                    Title = problema.Title,
                    Status = problema.Status,
                    Detail = $"Hiciste muchas consultas seguidas. Espera {espera} segundos antes de volver a preguntar.",
                    Code = problema.Code,
                    TraceId = problema.TraceId,
                    Motivo = "asistente",
                    RetryAfterSeconds = espera,
                    DisponibleDesde = DateTimeOffset.UtcNow.AddSeconds(espera),
                },
                new Dictionary<string, string> { ["Retry-After"] = espera.ToString(CultureInfo.InvariantCulture) }).ConfigureAwait(false);
            return;
        }

        await ProblemasHttp.Escribir(contexto, problema).ConfigureAwait(false);
    }

    public static Task Escribir(HttpContext contexto, OpcionesDeErrores opciones, CategoriaDeError categoria, string clave) =>
        Escribir(contexto, opciones, new ErrorDeAplicacion(categoria, clave));
}
