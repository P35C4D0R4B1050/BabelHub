namespace BabelHub.Ecommerce.Domain.Pedidos;

/// <summary>El importe en letras en soles como lo muestra un comprobante (§5): «NOVECIENTOS DIECIOCHO CON 50/100 SOLES», con los céntimos en cifras sobre cien.</summary>
public static class ImporteEnLetras
{
    private const decimal Maximo = 999_999_999_999.99m;

    private static readonly string[] HastaVeintinueve =
    [
        "CERO", "UNO", "DOS", "TRES", "CUATRO", "CINCO", "SEIS", "SIETE", "OCHO", "NUEVE", "DIEZ", "ONCE", "DOCE", "TRECE", "CATORCE", "QUINCE", "DIECISÉIS", "DIECISIETE", "DIECIOCHO", "DIECINUEVE",
        "VEINTE", "VEINTIUNO", "VEINTIDÓS", "VEINTITRÉS", "VEINTICUATRO", "VEINTICINCO", "VEINTISÉIS", "VEINTISIETE", "VEINTIOCHO", "VEINTINUEVE",
    ];

    private static readonly string[] Decenas = ["", "", "", "TREINTA", "CUARENTA", "CINCUENTA", "SESENTA", "SETENTA", "OCHENTA", "NOVENTA"];

    private static readonly string[] Centenas = ["", "CIENTO", "DOSCIENTOS", "TRESCIENTOS", "CUATROCIENTOS", "QUINIENTOS", "SEISCIENTOS", "SETECIENTOS", "OCHOCIENTOS", "NOVECIENTOS"];

    public static string EnSoles(decimal importe)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(importe);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(importe, Maximo);
        if (decimal.Round(importe, 2) != importe)
        {
            throw new ArgumentException("El importe tiene a lo sumo dos decimales.", nameof(importe));
        }

        var soles = (long)decimal.Truncate(importe);
        var centimos = (int)((importe - soles) * 100);
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Entero(soles)} CON {centimos:00}/100 SOLES");
    }

    /// <summary>Hasta menos de un billón: los millones (hasta «novecientos noventa y nueve mil… millones») y el resto.</summary>
    private static string Entero(long numero)
    {
        if (numero < 1_000_000)
        {
            return HastaUnMillon(numero);
        }

        var millones = numero / 1_000_000;
        var resto = numero % 1_000_000;
        var cabeza = millones == 1 ? "UN MILLÓN" : $"{Apocopar(HastaUnMillon(millones))} MILLONES";
        return resto == 0 ? cabeza : $"{cabeza} {HastaUnMillon(resto)}";
    }

    private static string HastaUnMillon(long numero)
    {
        if (numero < 1_000)
        {
            return HastaMil((int)numero);
        }

        var miles = (int)(numero / 1_000);
        var resto = (int)(numero % 1_000);
        var cabeza = miles == 1 ? "MIL" : $"{Apocopar(HastaMil(miles))} MIL";
        return resto == 0 ? cabeza : $"{cabeza} {HastaMil(resto)}";
    }

    private static string HastaMil(int numero)
    {
        if (numero < 30)
        {
            return HastaVeintinueve[numero];
        }

        if (numero < 100)
        {
            return numero % 10 == 0 ? Decenas[numero / 10] : $"{Decenas[numero / 10]} Y {HastaVeintinueve[numero % 10]}";
        }

        if (numero == 100)
        {
            return "CIEN";
        }

        return numero % 100 == 0 ? Centenas[numero / 100] : $"{Centenas[numero / 100]} {HastaMil(numero % 100)}";
    }

    /// <summary>Delante de «mil» y de «millones», «uno» se acorta: «un», «veintiún», «treinta y un».</summary>
    private static string Apocopar(string palabras) =>
        palabras.EndsWith("VEINTIUNO", StringComparison.Ordinal) ? string.Concat(palabras.AsSpan(0, palabras.Length - "VEINTIUNO".Length), "VEINTIÚN")
        : palabras.EndsWith("UNO", StringComparison.Ordinal) ? palabras[..^1]
        : palabras;
}
