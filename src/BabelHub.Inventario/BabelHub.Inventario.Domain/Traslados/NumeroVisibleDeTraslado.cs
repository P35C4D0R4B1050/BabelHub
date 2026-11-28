using System.Globalization;

namespace BabelHub.Inventario.Domain.Traslados;

/// <summary>
/// El número de un traslado tal como lo muestran las pantallas («TR-0042»: al menos cuatro cifras) y las reglas para buscarlo por su comienzo (<c>web-busqueda-en-listas</c> BUS-03, BUS-21).
/// </summary>
public static class NumeroVisibleDeTraslado
{
    public const string Prefijo = "TR-";

    public const int Cifras = 4;

    public const int MinimoParaSugerir = 3;

    public const int MaximoDeCaracteres = 100;

    public const int MaximoDeSugerencias = 8;

    public static string De(long numero) => Prefijo + numero.ToString("D" + Cifras.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
}
