using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BabelHub.Ecommerce.Domain.Asistente;

/// <summary>
/// Redacta los datos personales que el cliente escriba antes de enviar el texto al proveedor del modelo (D05, ASI-08): normaliza con NFKC, pasa a dígitos ASCII los
/// dígitos de otros sistemas, quita los caracteres de control, de formato (ancho cero, bidireccionales), de uso privado y los sustitutos sueltos, junta los espacios, y
/// reemplaza correos, teléfonos (con y sin +51), DNI de 8 dígitos, RUC de 11, carné de extranjería de 9 y números de tarjeta que pasan el dígito verificador de Luhn. Un
/// ISBN válido (10 o 13, con o sin separadores) no se toca. Es heurística: dígitos espaciados de otra forma, números en letras, nombres y direcciones no se detectan
/// (riesgo R08, mitigado por el aviso de ASI-28). Cada expresión tiene un tiempo máximo y, si se agota, la redacción <b>falla cerrada</b>: no hay texto que enviar.
/// </summary>
public sealed class RedactorDeDatosPersonales
{
    public const string Correo = "[correo]";
    public const string Telefono = "[teléfono]";
    public const string Documento = "[documento]";
    public const string Tarjeta = "[tarjeta]";

    private const RegexOptions Opciones = RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture;
    private const char InicioDeReserva = '';
    private const char PrimeraReserva = '';
    private const int MaximoDeReservas = 0x700;

    private readonly Regex _correo;
    private readonly Regex _isbn13;
    private readonly Regex _isbn10;
    private readonly Regex _tarjetaContinua;
    private readonly Regex _tarjetaAgrupada;
    private readonly Regex _celular;
    private readonly Regex _fijoConCodigo;
    private readonly Regex _fijo;
    private readonly Regex _ruc;
    private readonly Regex _nueveDigitos;
    private readonly Regex _dni;
    private readonly Regex _reserva;

    /// <summary>El redactor con el tiempo máximo por expresión de 250 ms (una consulta tiene a lo más 500 caracteres).</summary>
    public RedactorDeDatosPersonales()
        : this(TimeSpan.FromMilliseconds(250))
    {
    }

    public RedactorDeDatosPersonales(TimeSpan tiempoMaximoPorExpresion)
    {
        Regex Crear(string patron) => new(patron, Opciones, tiempoMaximoPorExpresion);

        _correo = Crear(@"[\p{L}\p{N}._%+\-]+@[\p{L}\p{N}\-]+(?:\.[\p{L}\p{N}\-]+)*\.\p{L}{2,}");
        _isbn13 = Crear(@"(?<!\d)97[89](?:[ \-]?\d){10}(?!\d)");
        _isbn10 = Crear(@"(?<!\d)\d(?:[ \-]?\d){8}[ \-]?[\dXx](?![\dXx])");
        _tarjetaContinua = Crear(@"(?<!\d)\d{13,19}(?!\d)");
        _tarjetaAgrupada = Crear(@"(?<!\d)(?:\d{4}(?<s>[ \-])\d{4}\k<s>\d{4}\k<s>\d{4}|\d{4}(?<s>[ \-])\d{6}\k<s>\d{5})(?!\d)");
        _celular = Crear(@"(?<![\d+])(?:\+?51[ \-]?)?9\d{2}[ \-]?\d{3}[ \-]?\d{3}(?!\d)");
        _fijoConCodigo = Crear(@"(?<![\d+])(?:\+?51[ \-]?\(?0?\d{1,2}\)?|\(0?\d{1,2}\)|0\d{1,2})[ \-]?\d{3}[ \-]?\d{3,4}(?!\d)");
        _fijo = Crear(@"(?<!\d)\d{3}[ \-]?\d{4}(?!\d)");
        _ruc = Crear(@"(?<!\d)(?:10|15|16|17|20)\d{9}(?!\d)");
        _nueveDigitos = Crear(@"(?<!\d)\d{9}(?!\d)");
        _dni = Crear(@"(?<!\d)\d{8}(?!\d)");
        _reserva = Crear("(?<i>[-])");
    }

    /// <summary>Redacta <paramref name="texto"/>. Devuelve <see langword="false"/> (y un texto vacío) si una expresión agotó su tiempo: la consulta no se envía.</summary>
    public bool TryRedactar(string texto, out string redactado)
    {
        ArgumentNullException.ThrowIfNull(texto);
        try
        {
            redactado = Redactar(texto);
            return true;
        }
        catch (RegexMatchTimeoutException)
        {
            // La excepción lleva la entrada: no se registra ni se propaga (ASI-18).
            redactado = string.Empty;
            return false;
        }
    }

    /// <summary>La normalización de D05 sin redactar: NFKC, dígitos ASCII, sin controles, formato, uso privado ni sustitutos sueltos, y con los espacios juntos.</summary>
    public static string Normalizar(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        var nfkc = SinSustitutosSueltos(texto).Normalize(NormalizationForm.FormKC);
        var limpio = new StringBuilder(nfkc.Length);
        var espacioPendiente = false;
        foreach (var c in nfkc)
        {
            if (char.IsWhiteSpace(c))
            {
                espacioPendiente = limpio.Length > 0;
                continue;
            }

            var categoria = CharUnicodeInfo.GetUnicodeCategory(c);
            if (categoria is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.PrivateUse)
            {
                continue;
            }

            if (espacioPendiente)
            {
                limpio.Append(' ');
                espacioPendiente = false;
            }

            limpio.Append(categoria == UnicodeCategory.DecimalDigitNumber ? (char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c)) : c);
        }

        return limpio.ToString();
    }

    private string Redactar(string texto)
    {
        var reservados = new List<string>();
        var resultado = Normalizar(texto);
        resultado = _correo.Replace(resultado, Correo);
        resultado = _isbn13.Replace(resultado, m => EsIsbn13(Digitos(m.Value)) ? Reservar(reservados, m.Value) : m.Value);
        resultado = _tarjetaContinua.Replace(resultado, m => PasaLuhn(m.Value) ? Tarjeta : m.Value);
        resultado = _tarjetaAgrupada.Replace(resultado, m => PasaLuhn(Digitos(m.Value)) ? Tarjeta : m.Value);
        resultado = _isbn10.Replace(resultado, m => EsIsbn10(Digitos(m.Value)) ? Reservar(reservados, m.Value) : m.Value);
        resultado = _celular.Replace(resultado, Telefono);
        resultado = _fijoConCodigo.Replace(resultado, Telefono);
        resultado = _ruc.Replace(resultado, Documento);
        resultado = _nueveDigitos.Replace(resultado, Documento);
        resultado = _dni.Replace(resultado, Documento);
        resultado = _fijo.Replace(resultado, Telefono);
        return reservados.Count == 0 ? resultado : _reserva.Replace(resultado, m => reservados[m.Groups["i"].Value[0] - PrimeraReserva]);
    }

    private static string Reservar(List<string> reservados, string valor)
    {
        if (reservados.Count >= MaximoDeReservas)
        {
            return valor;
        }

        reservados.Add(valor);
        return string.Concat(InicioDeReserva, (char)(PrimeraReserva + reservados.Count - 1));
    }

    private static string SinSustitutosSueltos(string texto)
    {
        var limpio = new StringBuilder(texto.Length);
        for (var i = 0; i < texto.Length; i++)
        {
            var c = texto[i];
            if (char.IsHighSurrogate(c) && i + 1 < texto.Length && char.IsLowSurrogate(texto[i + 1]))
            {
                limpio.Append(c).Append(texto[++i]);
            }
            else if (!char.IsSurrogate(c))
            {
                limpio.Append(c);
            }
        }

        return limpio.ToString();
    }

    private static string Digitos(string valor) => string.Concat(valor.Where(c => char.IsAsciiDigit(c) || c is 'X' or 'x'));

    private static bool EsIsbn13(string digitos)
    {
        if (digitos.Length != 13 || !digitos.All(char.IsAsciiDigit))
        {
            return false;
        }

        var suma = 0;
        for (var i = 0; i < 12; i++)
        {
            suma += (digitos[i] - '0') * (i % 2 == 0 ? 1 : 3);
        }

        return (10 - (suma % 10)) % 10 == digitos[12] - '0';
    }

    private static bool EsIsbn10(string digitos)
    {
        if (digitos.Length != 10)
        {
            return false;
        }

        var suma = 0;
        for (var i = 0; i < 10; i++)
        {
            var c = digitos[i];
            int valor;
            if (char.IsAsciiDigit(c))
            {
                valor = c - '0';
            }
            else if (i == 9 && c is 'X' or 'x')
            {
                valor = 10;
            }
            else
            {
                return false;
            }

            suma += valor * (10 - i);
        }

        return suma % 11 == 0;
    }

    private static bool PasaLuhn(string digitos)
    {
        if (digitos.Length is < 13 or > 19 || !digitos.All(char.IsAsciiDigit))
        {
            return false;
        }

        var suma = 0;
        var doble = false;
        for (var i = digitos.Length - 1; i >= 0; i--)
        {
            var d = digitos[i] - '0';
            if (doble)
            {
                d *= 2;
                if (d > 9)
                {
                    d -= 9;
                }
            }

            suma += d;
            doble = !doble;
        }

        return suma % 10 == 0;
    }
}
