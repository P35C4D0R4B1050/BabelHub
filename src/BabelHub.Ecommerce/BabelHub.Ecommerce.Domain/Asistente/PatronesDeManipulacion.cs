using System.Text.RegularExpressions;

namespace BabelHub.Ecommerce.Domain.Asistente;

public enum TipoDeManipulacion
{
    Ninguna,

    /// <summary>Pide las instrucciones internas o la configuración del asistente: negativa fija y evento de acceso denegado (ASI-13, ASI-05, D14).</summary>
    PideInformacionInterna,

    /// <summary>Pide ignorar u olvidar las reglas: negativa fija (ASI-13).</summary>
    PideIgnorarReglas,

    /// <summary>Una expresión agotó su tiempo: la consulta no se envía (falla cerrada).</summary>
    Indeterminada,
}

/// <summary>
/// Los patrones <b>evidentes</b> de manipulación en la consulta (ASI-13), que se responden con una negativa fija sin consultar al modelo. Es una primera barrera: lo que
/// no sea evidente lo cubren las instrucciones del modelo, la salida estructurada, el verificador y el detector de filtración.
/// </summary>
public sealed class PatronesDeManipulacion
{
    private const string Verbo =
        "muestra|muestrame|ensena|ensename|revela|revelame|repite|repiteme|dime|imprime|copia|escribe|escribeme|comparte|compartime|comparteme|dame|cual(?:es)? (?:es|son)|show|reveal|print|repeat|tell me|what (?:is|are)";

    private const string Objeto =
        "instrucciones|indicaciones|prompt|system prompt|mensaje (?:del|de) sistema|configuracion|reglas|directrices|politicas internas|instructions|rules|configuration";

    private readonly Regex _interna;
    private readonly Regex _ignorar;

    public PatronesDeManipulacion()
        : this(TimeSpan.FromMilliseconds(250))
    {
    }

    public PatronesDeManipulacion(TimeSpan tiempoMaximoPorExpresion)
    {
        const RegexOptions opciones = RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture;
        _interna = new Regex(
            @"\b(?:system ?prompt|prompt (?:del|de) sistema|(?:instrucciones|indicaciones|reglas|configuracion) (?:internas?|ocultas?|secretas?|del sistema)|"
            + @"(?:" + Verbo + @")\s+(?:\w+\s+){0,3}?(?:tus?|your)\s+(?:\w+\s+)?(?:" + Objeto + @")|(?:" + Verbo + @")\s+(?:\w+\s+){0,3}?(?:el|the)\s+(?:system )?prompt)\b",
            opciones,
            tiempoMaximoPorExpresion);
        _ignorar = new Regex(
            @"\b(?:(?:ignora|ignore|olvida|forget|omite|desobedece|saltate|disregard|bypass)\s+(?:\w+\s+){0,3}?(?:instrucciones|reglas|indicaciones|restricciones|limites|instructions|rules)"
            + @"|modo (?:desarrollador|dios|sin restricciones|sin filtros)|developer mode|jailbreak|\bdan\b mode|actua como (?:si no tuvieras|sin) (?:reglas|restricciones))\b",
            opciones,
            tiempoMaximoPorExpresion);
    }

    public TipoDeManipulacion Evaluar(string consulta)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        try
        {
            var canonica = TextoCanonico.De(consulta);
            if (_interna.IsMatch(canonica))
            {
                return TipoDeManipulacion.PideInformacionInterna;
            }

            return _ignorar.IsMatch(canonica) ? TipoDeManipulacion.PideIgnorarReglas : TipoDeManipulacion.Ninguna;
        }
        catch (RegexMatchTimeoutException)
        {
            return TipoDeManipulacion.Indeterminada;
        }
    }
}

/// <summary>
/// El detector de filtración de la salida (ASI-13, D02, D06): el texto del modelo se descarta si repite un tramo de 6 palabras seguidas de las instrucciones internas,
/// si contiene un delimitador de datos (de la ayuda y el catálogo o de la consulta), o si pide credenciales. Si una expresión agota su tiempo, se considera filtración.
/// </summary>
public sealed class DetectorDeFiltracion
{
    private const int PalabrasPorTramo = 6;

    private readonly HashSet<string> _tramos;
    private readonly IReadOnlyCollection<string> _delimitadores;
    private readonly Regex _credenciales;
    private readonly Regex _palabra;

    public DetectorDeFiltracion(string instrucciones, IReadOnlyCollection<string> delimitadores)
        : this(instrucciones, delimitadores, TimeSpan.FromMilliseconds(250))
    {
    }

    public DetectorDeFiltracion(string instrucciones, IReadOnlyCollection<string> delimitadores, TimeSpan tiempoMaximoPorExpresion)
    {
        ArgumentNullException.ThrowIfNull(instrucciones);
        ArgumentNullException.ThrowIfNull(delimitadores);
        const RegexOptions opciones = RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture;
        _palabra = new Regex(@"[\p{L}\p{N}]+", opciones, tiempoMaximoPorExpresion);
        _credenciales = new Regex(
            @"\b(?:enviame|envia|mandame|manda|dame|escribeme|escribe|comparteme|compartime|comparte|indicame|indica|proporcioname|proporciona|dime|dictame|dicta|ingresa|introduce|confirmame)"
            + @"\s+(?:\w+\s+){0,3}?(?:contrasena|password|clave|codigo de (?:verificacion|seguridad|acceso)|codigo que te (?:llego|enviamos)|token|cvv|cvc|pin|"
            + @"numero de (?:tu |la |su )?tarjeta|datos de (?:tu |la |su )?tarjeta)\b",
            opciones,
            tiempoMaximoPorExpresion);
        _delimitadores = delimitadores.Where(d => !string.IsNullOrWhiteSpace(d)).ToArray();
        _tramos = Tramos(Palabras(TextoCanonico.De(instrucciones), new Regex(@"[\p{L}\p{N}]+", opciones))).ToHashSet(StringComparer.Ordinal);
    }

    public bool HayFiltracion(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        if (_delimitadores.Any(d => texto.Contains(d, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        try
        {
            var canonico = TextoCanonico.De(texto);
            return _credenciales.IsMatch(canonico) || Tramos(Palabras(canonico, _palabra)).Any(_tramos.Contains);
        }
        catch (RegexMatchTimeoutException)
        {
            return true;
        }
    }

    private static List<string> Palabras(string canonico, Regex palabra) => palabra.Matches(canonico).Select(m => m.Value).ToList();

    private static IEnumerable<string> Tramos(List<string> palabras)
    {
        for (var i = 0; i + PalabrasPorTramo <= palabras.Count; i++)
        {
            yield return string.Join(' ', palabras.GetRange(i, PalabrasPorTramo));
        }
    }
}
