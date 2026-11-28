using System.Globalization;
using System.Text;

namespace BabelHub.Ecommerce.Domain.Plataforma;

/// <summary>Lo leído de un campo de búsqueda: el texto (nulo si no hay nada que buscar) o que pasa de su tope y no se busca (BUS-15).</summary>
public readonly record struct LecturaDeBusqueda(TextoDeBusqueda? Texto, bool DemasiadoLargo);

/// <summary>
/// Lo que una persona escribe en la búsqueda de una lista (<c>web-busqueda-en-listas</c> BUS-03, BUS-15, BUS-20), recortado y nunca vacío. Todo carácter es literal. Los títulos, autores, editoriales, sucursales y nombres se encuentran por una
/// parte, sin distinguir mayúsculas ni tildes; los ISBN, por su comienzo sin guiones ni espacios; los números, por su comienzo sin distinguir mayúsculas. <b>Nunca se imprime</b> (BUS-23).
/// </summary>
public sealed class TextoDeBusqueda
{
    public const int MaximoDeCaracteres = 100;

    /// <summary>En Usuarios cabe un correo completo.</summary>
    public const int MaximoEnUsuarios = 254;

    public const int MinimoParaSugerir = 3;

    private TextoDeBusqueda(string valor)
    {
        Valor = valor;
        Comparable = Comparar(valor);
        Isbn = ComoIsbn(valor);
    }

    /// <summary>Lo escrito, sin los espacios de los extremos.</summary>
    public string Valor { get; }

    /// <summary>La forma con la que se compara: sin tildes y en minúsculas.</summary>
    public string Comparable { get; }

    /// <summary>La forma con la que se compara un ISBN (solo dígitos y «X»); vacía si lo escrito no puede ser su comienzo.</summary>
    public string Isbn { get; }

    public bool AdmiteSugerencias => Valor.Length >= MinimoParaSugerir;

    public static LecturaDeBusqueda Leer(string? escrito, int maximo = MaximoDeCaracteres)
    {
        var valor = Limpiar(escrito ?? string.Empty).Trim();
        return valor.Length == 0
            ? new LecturaDeBusqueda(null, DemasiadoLargo: false)
            : valor.Length > maximo ? new LecturaDeBusqueda(null, DemasiadoLargo: true) : new LecturaDeBusqueda(new TextoDeBusqueda(valor), DemasiadoLargo: false);
    }

    /// <summary>Sin tildes y en minúsculas: la misma comparación que la de la base de datos (sin <c>unaccent</c> para las listas que se filtran en memoria).</summary>
    public static string Comparar(string? texto)
    {
        var descompuesto = Limpiar(texto ?? string.Empty).Normalize(NormalizationForm.FormD);
        var sinMarcas = new StringBuilder(descompuesto.Length);
        foreach (var caracter in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
            {
                sinMarcas.Append(char.ToLowerInvariant(caracter));
            }
        }

        return sinMarcas.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Antepone «\» a los comodines de un patrón <c>LIKE</c> (<c>\ % _</c>) para que valgan como texto.</summary>
    public static string EscaparComodines(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        return texto.Replace(@"\", @"\\", StringComparison.Ordinal).Replace("%", @"\%", StringComparison.Ordinal).Replace("_", @"\_", StringComparison.Ordinal);
    }

    public bool SeEncuentraEn(string? texto) => Comparar(texto).Contains(Comparable, StringComparison.Ordinal);

    public bool EsComienzoDeTexto(string? texto) => Comparar(texto).StartsWith(Comparable, StringComparison.Ordinal);

    public bool EsComienzoDeIsbn(string? isbn) => Isbn.Length > 0 && ComoIsbn(isbn ?? string.Empty).StartsWith(Isbn, StringComparison.Ordinal);

    public bool EsComienzoDeNumero(string? numero) => numero is not null && numero.StartsWith(Valor, StringComparison.OrdinalIgnoreCase);

    public override string ToString() => nameof(TextoDeBusqueda);

    private static string ComoIsbn(string texto)
    {
        var sin = new StringBuilder(texto.Length);
        foreach (var caracter in texto)
        {
            if (caracter == '-' || char.IsWhiteSpace(caracter))
            {
                continue;
            }

            if (!char.IsAsciiDigit(caracter) && caracter is not ('x' or 'X'))
            {
                return string.Empty;
            }

            sin.Append(char.ToUpperInvariant(caracter));
        }

        return sin.ToString();
    }

    /// <summary>Los puntos de código que Unicode reserva como «no carácter»: la normalización de .NET los rechaza.</summary>
    private static bool EsNoCaracter(int punto) => (punto & 0xFFFE) == 0xFFFE || punto is >= 0xFDD0 and <= 0xFDEF;

    /// <summary>Lo que no se puede comparar ni guardar: un carácter de control pasa a espacio y un sustituto suelto o un no carácter, al carácter de reemplazo.</summary>
    private static string Limpiar(string texto)
    {
        var limpio = new StringBuilder(texto.Length);
        for (var i = 0; i < texto.Length; i++)
        {
            var caracter = texto[i];
            if (char.IsHighSurrogate(caracter) && i + 1 < texto.Length && char.IsLowSurrogate(texto[i + 1]))
            {
                var bajo = texto[++i];
                if (EsNoCaracter(char.ConvertToUtf32(caracter, bajo)))
                {
                    limpio.Append((char)0xFFFD);
                }
                else
                {
                    limpio.Append(caracter).Append(bajo);
                }
            }
            else if (EsNoCaracter(caracter))
            {
                limpio.Append((char)0xFFFD);
            }
            else
            {
                limpio.Append(char.IsSurrogate(caracter) ? (char)0xFFFD : char.IsControl(caracter) ? ' ' : caracter);
            }
        }

        return limpio.ToString();
    }
}

/// <summary>El número corto con el que las listas muestran un envío o una devolución: los 8 primeros hexadecimales de su identificador, definido una sola vez.</summary>
public static class NumeroCorto
{
    public const int Largo = 8;

    public static string De(Guid id) => id.ToString("N", CultureInfo.InvariantCulture)[..Largo].ToUpperInvariant();

    /// <summary>El comienzo hexadecimal en minúsculas con el que se busca un identificador; nulo si lo escrito no puede ser el comienzo de un número corto.</summary>
    public static string? PrefijoDe(TextoDeBusqueda texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        return texto.Valor.Length <= Largo && texto.Valor.All(char.IsAsciiHexDigit) ? texto.Valor.ToLowerInvariant() : null;
    }
}
