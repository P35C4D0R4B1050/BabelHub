using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BabelHub.Ecommerce.Domain.Pedidos;

/// <summary>
/// El contacto de entrega de un pedido a domicilio (PED-32, PED-40): nombre, teléfono y dirección. Es una <b>clase</b> y no un <c>record</c> para que su texto y su serialización estén siempre redactados: ningún registro, error ni auditoría los repite (RNF23).
/// Los límites coinciden con los que Envíos exige a su destinatario, de modo que un contacto guardado siempre sirve para la guía.
/// </summary>
[DebuggerDisplay("[redactado]")]
[JsonConverter(typeof(ConvertidorDeContactoDeEntrega))]
public sealed class ContactoDeEntrega
{
    public const string Redactado = "[redactado]";
    public const int LongitudMaximaDelNombre = 120;
    public const int LongitudMaximaDeLaDireccion = 200;
    public const int LongitudMaximaDelTelefono = 20;

    public const int LongitudMaximaDeLaProvinciaYElDistrito = 80;

    private ContactoDeEntrega(string nombre, string telefono, string direccion, string? provincia, string? distrito, string? codigoPostal)
    {
        Nombre = nombre;
        Telefono = telefono;
        Direccion = direccion;
        Provincia = provincia;
        Distrito = distrito;
        CodigoPostal = codigoPostal;
    }

    public string Nombre { get; }

    public string Telefono { get; }

    public string Direccion { get; }

    /// <summary>Provincia, distrito y código postal (CAR-54): los tres o ninguno; sin ninguno es una dirección heredada de antes de la cascada (PED-46). Se anonimizan con el contacto (PED-33, PED-34).</summary>
    public string? Provincia { get; }

    public string? Distrito { get; }

    public string? CodigoPostal { get; }

    /// <summary>Crea el contacto si los tres datos están y son válidos (sin caracteres de control ni exceder el largo); si no, <see langword="null"/>: el pedido a domicilio no se crea (PED-36).</summary>
    public static ContactoDeEntrega? Crear(string? nombre, string? telefono, string? direccion, string? provincia = null, string? distrito = null, string? codigoPostal = null)
    {
        // Un salto de línea o una tabulación es un carácter de control: se rechaza antes de recortar (solo se recortan los espacios de los extremos).
        var n = nombre?.Trim(' ');
        var t = telefono?.Trim(' ');
        var d = direccion?.Trim(' ');
        if (!Valido(n, LongitudMaximaDelNombre) || !TelefonoValido(t) || !Valido(d, LongitudMaximaDeLaDireccion))
        {
            return null;
        }

        // Los tres campos de la cascada se dan juntos o ninguno (PED-36, PED-46); el código postal son cinco dígitos ASCII exactos.
        if (provincia is null && distrito is null && codigoPostal is null)
        {
            return new ContactoDeEntrega(n!, t!, d!, null, null, null);
        }

        if (provincia is null || distrito is null || codigoPostal is null || !Valido(provincia, LongitudMaximaDeLaProvinciaYElDistrito) || !Valido(distrito, LongitudMaximaDeLaProvinciaYElDistrito)
            || codigoPostal.Length != 5 || !codigoPostal.All(char.IsAsciiDigit))
        {
            return null;
        }

        return new ContactoDeEntrega(n!, t!, d!, provincia, distrito, codigoPostal);
    }

    /// <summary>El teléfono admite solo dígitos, «+», espacios, guiones y paréntesis y al menos un dígito (la regla de Envíos para la guía).</summary>
    private static bool TelefonoValido(string? valor) => Valido(valor, LongitudMaximaDelTelefono) && valor is not null && valor.All(c => char.IsAsciiDigit(c) || c is '+' or ' ' or '-' or '(' or ')') && valor.Any(char.IsAsciiDigit);

    private static bool Valido(string? valor, int maximo) => !string.IsNullOrEmpty(valor) && valor.Length <= maximo && !valor.Any(char.IsControl);

    public override string ToString() => Redactado;
}

internal sealed class ConvertidorDeContactoDeEntrega : JsonConverter<ContactoDeEntrega>
{
    public override ContactoDeEntrega Read(ref Utf8JsonReader lector, Type tipo, JsonSerializerOptions opciones) =>
        throw new NotSupportedException("El contacto de la entrega no se lee de un texto.");

    public override void Write(Utf8JsonWriter escritor, ContactoDeEntrega valor, JsonSerializerOptions opciones) => escritor.WriteStringValue(ContactoDeEntrega.Redactado);
}
