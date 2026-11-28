using System.Globalization;
using System.Text;

namespace BabelHub.Ecommerce.Domain.Web;

/// <summary>Una celda del archivo: texto (entrecomillado y neutralizado) o una cifra (sin comillas, con punto decimal).</summary>
public sealed record CeldaDeArchivo
{
    private CeldaDeArchivo(string valor, bool esCifra)
    {
        Valor = valor;
        EsCifra = esCifra;
    }

    public string Valor { get; }

    public bool EsCifra { get; }

    /// <summary>Una celda de cifra sin dato (una fila que no tiene unidades).</summary>
    public static CeldaDeArchivo Vacia { get; } = new(string.Empty, esCifra: true);

    public static CeldaDeArchivo Texto(string? valor) => new(valor ?? string.Empty, esCifra: false);

    public static CeldaDeArchivo Entero(int valor) => new(valor.ToString(CultureInfo.InvariantCulture), esCifra: true);

    /// <summary>Un importe en soles con dos decimales.</summary>
    public static CeldaDeArchivo Importe(decimal valor) => new(valor.ToString("0.00", CultureInfo.InvariantCulture), esCifra: true);
}

/// <summary>Lo que encabeza todo archivo: los días que abarca, de quién son las cifras y cuándo se calcularon.</summary>
public sealed record EncabezadoDeArchivo(DateOnly Desde, DateOnly Hasta, string Alcance, DateTimeOffset CalculadoEn);

/// <summary>
/// El archivo CSV de las cifras (<c>ecommerce-indicadores</c> KPI-14, KPI-15, plan §6): separador coma, UTF-8 con marca de orden de bytes, todo texto entre comillas y con las comillas duplicadas, y un apóstrofo delante de cada tramo que una
/// hoja de cálculo podría leer como fórmula: al comienzo del texto y después de cada «;», cuando quitados los espacios y los caracteres invisibles empieza por <c>= + - @</c>, tabulador, retorno, salto de línea o sus formas de ancho completo.
/// </summary>
public static class ArchivoDeCifras
{
    private const string FinDeLinea = "\r\n";

    /// <summary>Lo que, al comienzo de un tramo, hace que se lea como fórmula o abra otra celda: los signos ASCII y de ancho completo, el tabulador y los saltos.</summary>
    private const string Peligrosos = "=+-@\t\r\n＝＋－＠";

    private static readonly TimeSpan DesfaseDeLima = TimeSpan.FromHours(-5);

    public static byte[] Escribir(EncabezadoDeArchivo encabezado, IReadOnlyList<string> columnas, IEnumerable<IReadOnlyList<CeldaDeArchivo>> filas)
    {
        ArgumentNullException.ThrowIfNull(encabezado);
        ArgumentNullException.ThrowIfNull(columnas);
        ArgumentNullException.ThrowIfNull(filas);
        var texto = new StringBuilder();
        var calculado = encabezado.CalculadoEn.ToOffset(DesfaseDeLima);
        Fila(texto, [CeldaDeArchivo.Texto("Periodo"), CeldaDeArchivo.Texto($"{Fecha(encabezado.Desde)} al {Fecha(encabezado.Hasta)}")]);
        Fila(texto, [CeldaDeArchivo.Texto("Alcance"), CeldaDeArchivo.Texto(encabezado.Alcance)]);
        Fila(texto, [CeldaDeArchivo.Texto("Calculado"), CeldaDeArchivo.Texto(calculado.ToString("dd'/'MM'/'yyyy HH':'mm' (hora de Lima)'", CultureInfo.InvariantCulture))]);
        texto.Append(FinDeLinea);
        Fila(texto, [.. columnas.Select(CeldaDeArchivo.Texto)]);
        foreach (var fila in filas)
        {
            Fila(texto, fila);
        }

        var codificacion = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        return [.. codificacion.GetPreamble(), .. codificacion.GetBytes(texto.ToString())];
    }

    /// <summary>El nombre del archivo, solo con el grupo, el código de la sucursal ya validado (o «red») y las fechas; otro texto es un error de programación.</summary>
    public static string NombreSeguro(string grupo, string? codigoDeSucursal, DateOnly desde, DateOnly hasta)
    {
        if (string.IsNullOrEmpty(grupo) || !grupo.All(char.IsAsciiLetterLower))
        {
            throw new ArgumentException("El grupo no admite ese texto en un nombre de archivo.", nameof(grupo));
        }

        if (codigoDeSucursal is not null && (codigoDeSucursal.Length is < 2 or > 20 || !codigoDeSucursal.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')))
        {
            throw new ArgumentException("El código de sucursal no admite ese texto en un nombre de archivo.", nameof(codigoDeSucursal));
        }

        return string.Create(CultureInfo.InvariantCulture, $"indicadores-{grupo}-{codigoDeSucursal ?? "red"}-{desde:yyyyMMdd}-{hasta:yyyyMMdd}.csv");
    }

    private static string Fecha(DateOnly fecha) => fecha.ToString("dd'/'MM'/'yyyy", CultureInfo.InvariantCulture);

    private static void Fila(StringBuilder texto, IReadOnlyList<CeldaDeArchivo> celdas)
    {
        for (var i = 0; i < celdas.Count; i++)
        {
            if (i > 0)
            {
                texto.Append(',');
            }

            if (celdas[i].EsCifra)
            {
                texto.Append(celdas[i].Valor);
            }
            else
            {
                texto.Append('"').Append(Neutralizar(celdas[i].Valor).Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
            }
        }

        texto.Append(FinDeLinea);
    }

    private static string Neutralizar(string texto) => string.Join(';', texto.Split(';').Select(tramo => EsPeligroso(tramo) ? "'" + tramo : tramo));

    private static bool EsPeligroso(string tramo)
    {
        foreach (var caracter in tramo.EnumerateRunes())
        {
            if (!EsInvisible(caracter))
            {
                return caracter.IsBmp && Peligrosos.Contains((char)caracter.Value, StringComparison.Ordinal);
            }
        }

        return false;
    }

    /// <summary>Espacios y caracteres que no se ven. El tabulador, el retorno y el salto de línea no cuentan: son peligrosos por sí mismos.</summary>
    private static bool EsInvisible(Rune caracter) =>
        caracter.Value is not ('\t' or '\r' or '\n')
        && (Rune.GetUnicodeCategory(caracter) is UnicodeCategory.SpaceSeparator or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.Format or UnicodeCategory.Control
            // Rellenos, uniones y selectores de variación que Unicode no clasifica como espacio ni como formato.
            || caracter.Value is 0x034F or 0x115F or 0x1160 or 0x17B4 or 0x17B5 or 0x2800 or 0x3164 or 0xFFA0 or (>= 0xFE00 and <= 0xFE0F) or (>= 0xE0100 and <= 0xE01EF));
}
