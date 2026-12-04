using BabelHub.Ecommerce.Application.Carrito;

namespace BabelHub.Ecommerce.Api.Areas.Tienda.Controllers;

/// <summary>
/// Lo que la pantalla de entrega a domicilio muestra de la cascada región → provincia → distrito → código postal (CAR-51, CAR-53): las listas ya recortadas a lo que existe, los valores elegidos que siguen siendo válidos y los
/// errores por campo. Se arma siempre desde el catálogo en el servidor: un valor enviado que no existe se descarta (nunca se devuelve ni se confía en él, CAR-52) y un código postal con error no se devuelve al campo.
/// </summary>
public sealed class CascadaDeEntregaVista
{
    private CascadaDeEntregaVista()
    {
    }

    public string Region { get; private init; } = string.Empty;

    public string Provincia { get; private init; } = string.Empty;

    public string Distrito { get; private init; } = string.Empty;

    public string CodigoPostal { get; private init; } = string.Empty;

    public IReadOnlyList<RegionDeEntregaDeLaLista> Regiones { get; private init; } = [];

    public IReadOnlyList<string> Provincias { get; private init; } = [];

    public IReadOnlyList<string> Distritos { get; private init; } = [];

    /// <summary>Los códigos postales del distrito elegido (vacío si no tiene o aún no se eligió).</summary>
    public IReadOnlyList<string> Codigos { get; private init; } = [];

    public IReadOnlyDictionary<string, string> Errores { get; private init; } = new Dictionary<string, string>();

    public string? Error(string campo) => Errores.GetValueOrDefault(campo);

    /// <summary>El aviso del código postal según cuántos tiene el distrito (CAR-53); <see langword="null"/> mientras no hay distrito.</summary>
    public string? AvisoDelCodigoPostal => Distrito.Length == 0
        ? null
        : Codigos.Count switch
        {
            0 => "No tenemos un código postal para tu distrito: escríbelo (5 dígitos).",
            1 => "Lo rellenamos con el código postal de tu distrito, pero puede estar desactualizado: corrígelo si hace falta.",
            _ => "Tu distrito tiene varios códigos postales: elige el de tu zona o escribe el correcto.",
        };

    /// <summary>Arma la cascada: cada nivel solo conserva su valor si existe bajo el anterior; el código postal se rellena solo si el distrito tiene uno y la persona aún no lo escribió.</summary>
    public static CascadaDeEntregaVista De(IGeografiaDeEntrega geografia, string? region, string? provincia, string? distrito, string? codigoPostal, IReadOnlyDictionary<string, string>? errores = null)
    {
        ArgumentNullException.ThrowIfNull(geografia);
        var regiones = geografia.Regiones();
        var r = regiones.FirstOrDefault(x => string.Equals(x.Codigo, region, StringComparison.Ordinal))?.Codigo ?? string.Empty;
        var provincias = r.Length == 0 ? [] : geografia.Provincias(r);
        var p = provincias.FirstOrDefault(x => string.Equals(x, provincia?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
        var distritos = p.Length == 0 ? [] : geografia.Distritos(r, p);
        var d = distritos.FirstOrDefault(x => string.Equals(x, distrito?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? string.Empty;
        var codigos = d.Length == 0 ? [] : geografia.CodigosPostales(r, p, d);
        var mapa = errores ?? new Dictionary<string, string>();
        var escrito = mapa.ContainsKey("codigoPostal") ? string.Empty : (codigoPostal ?? string.Empty).Trim();
        return new CascadaDeEntregaVista
        {
            Region = r,
            Provincia = p,
            Distrito = d,
            CodigoPostal = escrito.Length == 0 && codigos.Count == 1 ? codigos[0] : escrito,
            Regiones = regiones,
            Provincias = provincias,
            Distritos = distritos,
            Codigos = codigos,
            Errores = mapa,
        };
    }
}
