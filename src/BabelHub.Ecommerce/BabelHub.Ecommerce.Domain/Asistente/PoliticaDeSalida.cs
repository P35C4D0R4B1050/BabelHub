using System.Text.RegularExpressions;

namespace BabelHub.Ecommerce.Domain.Asistente;

/// <summary>
/// La política de salida del texto del modelo (ASI-12, ASI-16), que se aplica después del verificador: el texto es <b>texto plano</b> (el marcado no se quita ni se
/// interpreta: Razor lo codifica; solo se quitan las negritas de Markdown), se omiten las direcciones web, dominios, correos y @usuarios (los enlaces los pone la
/// tienda) y las secuencias de 7 o más dígitos (contados sin espacios, guiones, puntos ni paréntesis) que no salgan de las fuentes, y el total de la respuesta no
/// pasa de <see cref="MaximoDeCaracteres"/> sin partir un par sustituto.
/// </summary>
public sealed class PoliticaDeSalida
{
    public const int MaximoDeCaracteres = 1500;

    public const string Omitido = "…";

    private readonly Regex _direccion;
    private readonly Regex _secuencia;
    private readonly Regex _espacios;

    public PoliticaDeSalida()
        : this(TimeSpan.FromMilliseconds(250))
    {
    }

    public PoliticaDeSalida(TimeSpan tiempoMaximoPorExpresion)
    {
        const RegexOptions opciones = RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture;
        _direccion = new Regex(Direcciones.Patron, opciones | RegexOptions.IgnoreCase, tiempoMaximoPorExpresion);
        _secuencia = new Regex(@"\(?(?<!\d)\d(?:[ .\-()]*\d){6,}(?!\d)\)?", opciones, tiempoMaximoPorExpresion);
        _espacios = new Regex(@"[ \t]{2,}", opciones, tiempoMaximoPorExpresion);
    }

    /// <summary>
    /// Aplica la política a <paramref name="texto"/>. <paramref name="fuentes"/> son los textos de las fichas y de la ayuda de esa respuesta (de ahí puede salir una
    /// secuencia larga de dígitos, como un ISBN); <paramref name="largoDeLoAgregado"/> es lo que el servidor agrega a la respuesta (aclaraciones fijas), que cuenta
    /// para el tope. Si una expresión agota su tiempo, devuelve un texto vacío.
    /// </summary>
    public string Aplicar(string texto, IReadOnlyCollection<string> fuentes, int largoDeLoAgregado)
    {
        ArgumentNullException.ThrowIfNull(texto);
        ArgumentNullException.ThrowIfNull(fuentes);
        ArgumentOutOfRangeException.ThrowIfNegative(largoDeLoAgregado);
        try
        {
            var digitosValidos = fuentes.SelectMany(f => _secuencia.Matches(f).Select(m => SoloDigitos(m.Value))).ToHashSet(StringComparer.Ordinal);
            var limpio = texto.Replace("**", string.Empty, StringComparison.Ordinal).Replace("__", string.Empty, StringComparison.Ordinal);
            limpio = _direccion.Replace(limpio, Omitido);
            limpio = _secuencia.Replace(limpio, m => digitosValidos.Contains(SoloDigitos(m.Value)) ? m.Value : Omitido);
            limpio = _espacios.Replace(limpio, " ").Trim();
            return Recortar(limpio, Math.Max(0, MaximoDeCaracteres - largoDeLoAgregado));
        }
        catch (RegexMatchTimeoutException)
        {
            return string.Empty;
        }
    }

    private static string Recortar(string texto, int maximo)
    {
        if (texto.Length <= maximo)
        {
            return texto;
        }

        if (maximo == 0)
        {
            return string.Empty;
        }

        var corte = maximo - Omitido.Length;
        if (corte > 0 && char.IsHighSurrogate(texto[corte - 1]))
        {
            corte--;
        }

        return texto[..Math.Max(0, corte)].TrimEnd() + Omitido;
    }

    private static string SoloDigitos(string valor) => string.Concat(valor.Where(char.IsAsciiDigit));
}
