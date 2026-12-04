using System.Globalization;

namespace BabelHub.Ecommerce.Api.Web.Formato;

/// <summary>El nombre en español de una región a partir de su identificador (<c>la-libertad</c> → «La Libertad»): solo presentación; el valor que viaja sigue siendo el identificador.</summary>
public static class NombresDeRegiones
{
    private static readonly Dictionary<string, string> Conocidos = new(StringComparer.Ordinal)
    {
        ["amazonas"] = "Amazonas",
        ["ancash"] = "Áncash",
        ["apurimac"] = "Apurímac",
        ["arequipa"] = "Arequipa",
        ["ayacucho"] = "Ayacucho",
        ["cajamarca"] = "Cajamarca",
        ["callao"] = "Callao",
        ["cusco"] = "Cusco",
        ["huancavelica"] = "Huancavelica",
        ["huanuco"] = "Huánuco",
        ["ica"] = "Ica",
        ["junin"] = "Junín",
        ["la-libertad"] = "La Libertad",
        ["lambayeque"] = "Lambayeque",
        ["lima"] = "Lima",
        ["loreto"] = "Loreto",
        ["madre-de-dios"] = "Madre de Dios",
        ["moquegua"] = "Moquegua",
        ["pasco"] = "Pasco",
        ["piura"] = "Piura",
        ["puno"] = "Puno",
        ["san-martin"] = "San Martín",
        ["tacna"] = "Tacna",
        ["tumbes"] = "Tumbes",
        ["ucayali"] = "Ucayali",
    };

    /// <summary>Un identificador desconocido se muestra con espacios y cada palabra en mayúscula inicial.</summary>
    public static string De(string identificador)
    {
        ArgumentNullException.ThrowIfNull(identificador);
        return Conocidos.TryGetValue(identificador, out var nombre)
            ? nombre
            : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(identificador.Replace('-', ' '));
    }
}
