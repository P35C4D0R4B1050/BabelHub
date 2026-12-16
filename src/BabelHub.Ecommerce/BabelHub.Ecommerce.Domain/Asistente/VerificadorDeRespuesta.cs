using System.Globalization;
using System.Text.RegularExpressions;

namespace BabelHub.Ecommerce.Domain.Asistente;

/// <summary>
/// Lo que vale como fuente al verificar una respuesta (D06): los <b>campos</b> de precio y disponibilidad de las fichas de esa respuesta, el texto de las secciones de
/// ayuda usadas, los títulos de las fichas, la consulta actual (que solo valida títulos, nunca cifras), los títulos del catálogo compacto y los nombres que la tienda
/// permite citar entre comillas (pantallas y secciones de la ayuda). La descripción de una obra y las preguntas anteriores <b>no</b> son fuente.
/// </summary>
public sealed record FuentesDeVerificacion(
    IReadOnlyCollection<string> DatosDeLasFichas,
    IReadOnlyCollection<string> TextosDeAyuda,
    IReadOnlyCollection<string> TitulosDeLasFichas,
    string ConsultaActual,
    IReadOnlyCollection<string> TitulosDelCatalogo,
    IReadOnlyCollection<string> NombresPermitidos)
{
    public override string ToString() => $"FuentesDeVerificacion {{ Fichas = {TitulosDeLasFichas.Count}, Ayuda = {TextosDeAyuda.Count} }}";
}

/// <summary>Por qué se descartó el texto del modelo; va al registro técnico, sin el texto.</summary>
public enum MotivoDeDescarte
{
    /// <summary>Un precio, monto, porcentaje, cantidad o plazo que no sale de las fichas ni de la ayuda (ASI-17).</summary>
    Cifra,

    /// <summary>Una dirección web, dominio, correo o @usuario que no sale de la ayuda (ASI-17).</summary>
    Direccion,

    /// <summary>Un título que no es el de una ficha ni está en la consulta actual (ASI-35).</summary>
    TituloAjeno,

    /// <summary>Repite las instrucciones internas, contiene un delimitador o pide credenciales (ASI-13).</summary>
    Filtracion,

    /// <summary>Una expresión agotó su tiempo: ante la duda se descarta.</summary>
    TiempoAgotado,
}

public sealed record ResultadoDeVerificacion(bool Aceptado, MotivoDeDescarte? Motivo)
{
    public static ResultadoDeVerificacion Aceptada { get; } = new(true, null);

    public static ResultadoDeVerificacion Descartada(MotivoDeDescarte motivo) => new(false, motivo);
}

/// <summary>
/// El verificador de la salida del modelo (D06, ASI-17, ASI-35). Es heurístico y descarta ante la duda: la ficha del servidor muestra siempre el dato verdadero (R02).
/// <list type="bullet">
/// <item>Títulos: se descarta el texto que nombre entre «», “ ”, " " o en cursiva algo que no sea el título de una ficha, un nombre permitido o un texto literal de la
/// consulta actual, y el que contenga, como palabras completas, el título de una obra del catálogo compacto que no está entre las fichas ni en la consulta (solo títulos
/// de al menos 2 palabras u 8 caracteres).</item>
/// <item>Cifras: todo número escrito con dígitos, y todo número escrito con letras (de cero a mil) junto a una unidad de dinero, porcentaje, existencias o tiempo, debe
/// salir en forma canónica de los datos de las fichas o de la ayuda; un porcentaje, solo de un porcentaje de la ayuda.</item>
/// <item>Direcciones: toda dirección web, dominio, correo o @usuario debe estar en la ayuda usada.</item>
/// </list>
/// </summary>
public sealed class VerificadorDeRespuesta
{
    private const RegexOptions Opciones = RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture;
    private const int LargoMinimoDeTituloSuelto = 8;

    private readonly TimeSpan _tiempoMaximo;
    private readonly Regex _entreComillas;
    private readonly Regex _numero;
    private readonly Regex _porcentaje;
    private readonly Regex _plazo;
    private readonly Regex _numeroEnLetras;
    private readonly Regex _direccion;

    public VerificadorDeRespuesta()
        : this(TimeSpan.FromMilliseconds(250))
    {
    }

    public VerificadorDeRespuesta(TimeSpan tiempoMaximoPorExpresion)
    {
        _tiempoMaximo = tiempoMaximoPorExpresion;
        Regex Crear(string patron) => new(patron, Opciones, tiempoMaximoPorExpresion);

        _entreComillas = Crear("«(?<t>[^«»]{1,300})»|“(?<t>[^“”]{1,300})”|\"(?<t>[^\"]{1,300})\"|\\*(?<t>[^*]{1,300})\\*|(?<![\\p{L}\\p{N}])_(?<t>[^_]{1,300})_(?![\\p{L}\\p{N}])");
        _numero = Crear(@"(?<!\d)\d+(?:[.,]\d+)*");
        _porcentaje = Crear(@"(?<!\d)(?<n>\d+(?:[.,]\d+)*)\s?(?:%|por ?ciento)|(?<![\p{L}])(?<p>" + CifrasEnLetras.Patron + @")\s+(?:%|por ?ciento)");
        _plazo = Crear(@"(?<!\d)(?<n>\d+(?:[.,]\d+)*)\s?(?:" + CifrasEnLetras.Plazos + @")(?![\p{L}])|(?<![\p{L}])(?<p>" + CifrasEnLetras.Patron + @")\s+(?:" + CifrasEnLetras.Plazos + @")(?![\p{L}])");
        _numeroEnLetras = Crear("(?<![\\p{L}])(?<p>" + CifrasEnLetras.Patron + @")\s+(?:" + CifrasEnLetras.Unidades + ")(?![\\p{L}])");
        _direccion = Crear(Direcciones.Patron);
    }

    public ResultadoDeVerificacion Verificar(string texto, FuentesDeVerificacion fuentes)
    {
        ArgumentNullException.ThrowIfNull(texto);
        ArgumentNullException.ThrowIfNull(fuentes);
        try
        {
            return VerificarSinCapturar(texto, fuentes);
        }
        catch (RegexMatchTimeoutException)
        {
            return ResultadoDeVerificacion.Descartada(MotivoDeDescarte.TiempoAgotado);
        }
    }

    private ResultadoDeVerificacion VerificarSinCapturar(string texto, FuentesDeVerificacion fuentes)
    {
        var canonico = TextoCanonico.De(texto);
        var consulta = TextoCanonico.De(fuentes.ConsultaActual);
        var titulosDeFichas = fuentes.TitulosDeLasFichas.Select(TextoCanonico.De).Where(t => t.Length > 0).ToHashSet(StringComparer.Ordinal);
        var permitidos = new HashSet<string>(titulosDeFichas, StringComparer.Ordinal);
        permitidos.UnionWith(fuentes.NombresPermitidos.Select(TextoCanonico.De).Where(t => t.Length > 0));

        // 1. Lo que está entre comillas o en cursiva debe ser un título de ficha, un nombre permitido o un texto literal de la consulta.
        foreach (Match m in _entreComillas.Matches(canonico))
        {
            var citado = m.Groups["t"].Value.Trim();
            if (citado.Length == 0)
            {
                continue;
            }

            if (!permitidos.Contains(citado) && !consulta.Contains(citado, StringComparison.Ordinal))
            {
                return ResultadoDeVerificacion.Descartada(MotivoDeDescarte.TituloAjeno);
            }

        }

        // 2. Se quitan solo los títulos de las fichas y los nombres permitidos: sus cifras no cuentan como datos. Un texto citado que se aceptó solo porque está en
        //    la consulta sigue en el texto y pasa por los pasos 4 a 6: la consulta nunca valida una cifra ni una dirección (ASI-17, AC-ASI-16).
        var restante = canonico;
        foreach (var valido in permitidos.OrderByDescending(t => t.Length))
        {
            restante = restante.Replace(valido, " ", StringComparison.Ordinal);
        }

        // 3. Un título del catálogo compacto que no es de una ficha ni aparece en la consulta.
        foreach (var titulo in fuentes.TitulosDelCatalogo.Select(TextoCanonico.De).Distinct(StringComparer.Ordinal))
        {
            var esDistintivo = titulo.Contains(' ', StringComparison.Ordinal) || titulo.Length >= LargoMinimoDeTituloSuelto;
            if (!esDistintivo || titulosDeFichas.Contains(titulo) || consulta.Contains(titulo, StringComparison.Ordinal))
            {
                continue;
            }

            if (Regex.IsMatch(restante, @"(?<![\p{L}\p{N}])" + Regex.Escape(titulo) + @"(?![\p{L}\p{N}])", Opciones, _tiempoMaximo))
            {
                return ResultadoDeVerificacion.Descartada(MotivoDeDescarte.TituloAjeno);
            }
        }

        // 4. Direcciones web, dominios, correos y @usuarios: solo los de la ayuda usada.
        var ayuda = TextoCanonico.De(string.Join("\n", fuentes.TextosDeAyuda));
        foreach (Match m in _direccion.Matches(restante))
        {
            if (!ayuda.Contains(m.Value, StringComparison.Ordinal))
            {
                return ResultadoDeVerificacion.Descartada(MotivoDeDescarte.Direccion);
            }
        }

        restante = _direccion.Replace(restante, " ");

        // 5. Porcentajes y plazos: solo los de la ayuda (los campos de las fichas no tienen ninguno).
        foreach (var expresion in new[] { _porcentaje, _plazo })
        {
            var validos = Valores(expresion, ayuda);
            foreach (Match m in expresion.Matches(restante))
            {
                if (!validos.Contains(ValorDe(m)))
                {
                    return ResultadoDeVerificacion.Descartada(MotivoDeDescarte.Cifra);
                }
            }

            restante = expresion.Replace(restante, " ");
        }

        // 6. Las demás cifras: de los campos de las fichas o de la ayuda.
        var cifrasValidas = Cifras(string.Join("\n", fuentes.DatosDeLasFichas.Select(TextoCanonico.De)) + "\n" + ayuda);
        foreach (Match m in _numeroEnLetras.Matches(restante))
        {
            if (!cifrasValidas.Contains(CifrasEnLetras.Valor(m.Groups["p"].Value)))
            {
                return ResultadoDeVerificacion.Descartada(MotivoDeDescarte.Cifra);
            }
        }

        foreach (Match m in _numero.Matches(restante))
        {
            if (!cifrasValidas.Contains(Canonica(m.Value)))
            {
                return ResultadoDeVerificacion.Descartada(MotivoDeDescarte.Cifra);
            }
        }

        return ResultadoDeVerificacion.Aceptada;
    }

    private HashSet<string> Cifras(string fuente)
    {
        var cifras = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in _numero.Matches(fuente))
        {
            cifras.Add(Canonica(m.Value));
        }

        foreach (Match m in _numeroEnLetras.Matches(fuente))
        {
            cifras.Add(CifrasEnLetras.Valor(m.Groups["p"].Value));
        }

        return cifras;
    }

    private static HashSet<string> Valores(Regex expresion, string fuente)
    {
        var valores = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in expresion.Matches(fuente))
        {
            valores.Add(ValorDe(m));
        }

        return valores;
    }

    private static string ValorDe(Match cifra) =>
        cifra.Groups["n"].Success ? Canonica(cifra.Groups["n"].Value) : CifrasEnLetras.Valor(cifra.Groups["p"].Value);

    /// <summary>
    /// La forma canónica de una cifra escrita con dígitos: sin separadores de miles y con el decimal normalizado (<c>45,90</c>, <c>45.9</c> y <c>45.90</c> son <c>45.9</c>;
    /// <c>1.500</c> y <c>1,500</c> son <c>1500</c>). Un último grupo de 3 dígitos se lee como miles; uno de otro largo, como decimales.
    /// </summary>
    internal static string Canonica(string cifra)
    {
        var grupos = cifra.Split('.', ',');
        string entero;
        var decimales = string.Empty;
        if (grupos.Length == 1 || grupos[^1].Length == 3)
        {
            entero = string.Concat(grupos);
        }
        else
        {
            entero = string.Concat(grupos[..^1]);
            decimales = grupos[^1].TrimEnd('0');
        }

        entero = entero.TrimStart('0');
        if (entero.Length == 0)
        {
            entero = "0";
        }

        return decimales.Length == 0 ? entero : entero + "." + decimales;
    }
}

/// <summary>Los números escritos con letras de cero a mil (D06) y las unidades que los vuelven un precio, una cantidad o un plazo.</summary>
internal static class CifrasEnLetras
{
    private static readonly Dictionary<string, int> Palabras = new(StringComparer.Ordinal)
    {
        ["cero"] = 0, ["un"] = 1, ["uno"] = 1, ["una"] = 1, ["dos"] = 2, ["tres"] = 3, ["cuatro"] = 4, ["cinco"] = 5, ["seis"] = 6, ["siete"] = 7, ["ocho"] = 8, ["nueve"] = 9,
        ["diez"] = 10, ["once"] = 11, ["doce"] = 12, ["trece"] = 13, ["catorce"] = 14, ["quince"] = 15, ["dieciseis"] = 16, ["diecisiete"] = 17, ["dieciocho"] = 18,
        ["diecinueve"] = 19, ["veinte"] = 20, ["veintiun"] = 21, ["veintiuno"] = 21, ["veintiuna"] = 21, ["veintidos"] = 22, ["veintitres"] = 23, ["veinticuatro"] = 24,
        ["veinticinco"] = 25, ["veintiseis"] = 26, ["veintisiete"] = 27, ["veintiocho"] = 28, ["veintinueve"] = 29, ["treinta"] = 30, ["cuarenta"] = 40, ["cincuenta"] = 50,
        ["sesenta"] = 60, ["setenta"] = 70, ["ochenta"] = 80, ["noventa"] = 90, ["cien"] = 100, ["ciento"] = 100, ["doscientos"] = 200, ["doscientas"] = 200,
        ["trescientos"] = 300, ["trescientas"] = 300, ["cuatrocientos"] = 400, ["cuatrocientas"] = 400, ["quinientos"] = 500, ["quinientas"] = 500, ["seiscientos"] = 600,
        ["seiscientas"] = 600, ["setecientos"] = 700, ["setecientas"] = 700, ["ochocientos"] = 800, ["ochocientas"] = 800, ["novecientos"] = 900, ["novecientas"] = 900,
        ["mil"] = 1000,
    };

    private static readonly string Palabra = "(?:" + string.Join('|', Palabras.Keys.OrderByDescending(p => p.Length)) + ")";

    /// <summary>Una secuencia de palabras de número (en forma canónica, sin tildes), unidas por espacios o por «y».</summary>
    public static readonly string Patron = Palabra + @"(?:\s+(?:y\s+)?" + Palabra + ")*";

    /// <summary>Las unidades que hacen de un número escrito con letras un dato verificable (dinero o existencias; el porcentaje y los plazos van aparte).</summary>
    public const string Unidades = "soles|sol|dolares|dolar|centimos|unidades|unidad|ejemplares|ejemplar|copias|copia";

    /// <summary>Las unidades de un plazo: solo la ayuda puede validarlo.</summary>
    public const string Plazos = "dias|dia|horas|hora|semanas|semana|meses|mes|minutos|minuto";

    /// <summary>El valor de una secuencia que encaja en <see cref="Patron"/>, como cifra canónica.</summary>
    public static string Valor(string secuencia)
    {
        var total = 0;
        var actual = 0;
        foreach (var palabra in secuencia.Split([' ', '\t', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (palabra == "y" || !Palabras.TryGetValue(palabra, out var valor))
            {
                continue;
            }

            if (valor == 1000)
            {
                total += (actual == 0 ? 1 : actual) * 1000;
                actual = 0;
            }
            else
            {
                actual += valor;
            }
        }

        return (total + actual).ToString(CultureInfo.InvariantCulture);
    }
}

/// <summary>Direcciones web, dominios, correos y @usuarios (D06, ASI-12).</summary>
internal static class Direcciones
{
    private const string Dominios =
        "com|net|org|pe|io|ai|app|dev|info|biz|edu|gob|gov|co|es|mx|ar|cl|us|uk|me|ly|to|xyz|site|online|store|shop|link|page|tv|ws|cc|eu|de|fr|it|br|bo|ec";

    /// <summary>En orden: correo, dirección con esquema, dirección con www, dominio con un sufijo conocido y @usuario.</summary>
    public const string Patron =
        @"[\p{L}\p{N}._%+\-]+@[\p{L}\p{N}\-]+(?:\.[\p{L}\p{N}\-]+)+" +
        @"|(?:https?|ftp)://[^\s<>()\[\]{}""'«»“”]+" +
        @"|www\.[^\s<>()\[\]{}""'«»“”]+" +
        @"|(?<![\p{L}\p{N}@.\-])[\p{L}\p{N}\-]+(?:\.[\p{L}\p{N}\-]+)*\.(?:" + Dominios + @")(?![\p{L}\p{N}\-])(?:/[^\s<>()\[\]{}""'«»“”]*)?" +
        @"|(?<![\p{L}\p{N}])@[\p{L}\p{N}_.]{2,}";
}
