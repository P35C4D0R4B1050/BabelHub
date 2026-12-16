using System.Globalization;
using System.Text;

namespace BabelHub.Ecommerce.Domain.Asistente;

/// <summary>
/// La forma en que el Asistente compara textos (D06): la normalización de <see cref="RedactorDeDatosPersonales.Normalizar"/>, sin tildes ni diéresis, en
/// minúsculas invariantes y con los espacios juntos. Sirve para comparar títulos, cifras y direcciones, nunca para mostrar.
/// </summary>
public static class TextoCanonico
{
    public static string De(string texto)
    {
        ArgumentNullException.ThrowIfNull(texto);
        var descompuesto = RedactorDeDatosPersonales.Normalizar(texto).Normalize(NormalizationForm.FormD);
        var limpio = new StringBuilder(descompuesto.Length);
        foreach (var c in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                limpio.Append(char.ToLowerInvariant(c));
            }
        }

        return limpio.ToString().Normalize(NormalizationForm.FormC);
    }
}
