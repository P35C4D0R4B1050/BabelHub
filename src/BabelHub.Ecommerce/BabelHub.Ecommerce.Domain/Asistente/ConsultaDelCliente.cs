namespace BabelHub.Ecommerce.Domain.Asistente;

/// <summary>Por qué una consulta al asistente no se acepta (ASI-14). Una conversación previa que no cumple no es un motivo: se descarta y la consulta sigue.</summary>
public enum MotivoDeConsultaInvalida
{
    Vacia,

    /// <summary>Más de <see cref="ConsultaDelCliente.MaximoDeCaracteres"/> caracteres: se rechaza sin consultar al modelo ni contar en los límites.</summary>
    DemasiadoLarga,
}

/// <summary>El resultado de validar una consulta: la consulta aceptada o el motivo del rechazo. Nunca imprime el texto (ASI-18).</summary>
public sealed record ValidacionDeConsulta(ConsultaDelCliente? Consulta, MotivoDeConsultaInvalida? Motivo)
{
    public override string ToString() => $"ValidacionDeConsulta {{ Aceptada = {Consulta is not null}, Motivo = {Motivo} }}";
}

/// <summary>
/// Una consulta del cliente al asistente con su conversación previa (ASI-14, ASI-30): la consulta tiene a lo más 500 caracteres (un salto de línea cuenta
/// como uno). La conversación previa son las 2 preguntas anteriores del cliente y las obras mostradas en esas respuestas, que reenvía el navegador: si hay
/// más de 2 preguntas, alguna vacía o de más de 500 caracteres, un identificador de obra mal formado, más obras de las que caben en 2 respuestas, o la Api
/// indica que no son de esta sesión, <b>se descartan todas</b> (preguntas y obras) y la consulta sigue sin conversación. El texto nunca se imprime (ASI-18).
/// </summary>
public sealed class ConsultaDelCliente
{
    public const int MaximoDeCaracteres = 500;

    public const int MaximoDePrevias = 2;

    /// <summary>Hasta 5 obras por respuesta (ASI-01) en las 2 respuestas anteriores.</summary>
    public const int MaximoDeObrasPrevias = MaximoDePrevias * 5;

    private ConsultaDelCliente(string texto, IReadOnlyList<string> previas, IReadOnlyList<Guid> obrasPrevias)
    {
        Texto = texto;
        Previas = previas;
        ObrasPrevias = obrasPrevias;
    }

    /// <summary>La consulta como la escribió el cliente (con los saltos de línea normalizados); aún sin redactar.</summary>
    public string Texto { get; }

    /// <summary>Las preguntas anteriores, como las reenvió el navegador (ya redactadas por una respuesta anterior; se vuelven a redactar).</summary>
    public IReadOnlyList<string> Previas { get; }

    /// <summary>Las obras mostradas en las respuestas anteriores, sin repetir: el servidor las vuelve a buscar en el catálogo.</summary>
    public IReadOnlyList<Guid> ObrasPrevias { get; }

    public static ValidacionDeConsulta Crear(
        string? texto,
        IReadOnlyList<string?>? previas,
        IReadOnlyList<string?>? obrasPrevias,
        bool previasDeEstaSesion = true)
    {
        var normalizado = NormalizarSaltos(texto);
        if (string.IsNullOrWhiteSpace(normalizado))
        {
            return new ValidacionDeConsulta(null, MotivoDeConsultaInvalida.Vacia);
        }

        if (normalizado.Length > MaximoDeCaracteres)
        {
            return new ValidacionDeConsulta(null, MotivoDeConsultaInvalida.DemasiadoLarga);
        }

        var conversacion = previasDeEstaSesion ? Conversacion(previas ?? [], obrasPrevias ?? []) : null;
        var consulta = conversacion is { } c
            ? new ConsultaDelCliente(normalizado, c.Previas, c.Obras)
            : new ConsultaDelCliente(normalizado, [], []);
        return new ValidacionDeConsulta(consulta, null);
    }

    public override string ToString() => $"ConsultaDelCliente {{ Caracteres = {Texto.Length}, Previas = {Previas.Count}, ObrasPrevias = {ObrasPrevias.Count} }}";

    private static (IReadOnlyList<string> Previas, IReadOnlyList<Guid> Obras)? Conversacion(IReadOnlyList<string?> previas, IReadOnlyList<string?> obras)
    {
        if (previas.Count > MaximoDePrevias || obras.Count > MaximoDeObrasPrevias)
        {
            return null;
        }

        var preguntas = new List<string>(previas.Count);
        foreach (var previa in previas)
        {
            var normalizada = NormalizarSaltos(previa);
            if (string.IsNullOrWhiteSpace(normalizada) || normalizada.Length > MaximoDeCaracteres)
            {
                return null;
            }

            preguntas.Add(normalizada);
        }

        var identificadores = new List<Guid>(obras.Count);
        foreach (var obra in obras)
        {
            if (!Guid.TryParseExact(obra, "D", out var id) || id == Guid.Empty)
            {
                return null;
            }

            if (!identificadores.Contains(id))
            {
                identificadores.Add(id);
            }
        }

        return (preguntas.AsReadOnly(), identificadores.AsReadOnly());
    }

    private static string NormalizarSaltos(string? texto) => texto?.Replace("\r\n", "\n", StringComparison.Ordinal) ?? string.Empty;
}
