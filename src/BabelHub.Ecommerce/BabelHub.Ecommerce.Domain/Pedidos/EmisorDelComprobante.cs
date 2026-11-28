namespace BabelHub.Ecommerce.Domain.Pedidos;

/// <summary>El dato configurado del emisor que no cumple su regla; quien arranca el servicio nombra con él la variable, sin su valor (CPB-25).</summary>
public enum CampoDelEmisor
{
    RazonSocial,
    Ruc,
}

/// <summary>El emisor si lo configurado es válido (o falta); si no, los campos que no cumplen.</summary>
public sealed record ResultadoDelEmisor(EmisorDelComprobante? Emisor, IReadOnlyList<CampoDelEmisor> CamposInvalidos);

/// <summary>
/// Quien emite los comprobantes, tomado de la configuración (CPB-09, CPB-25; DD-192). Cada dato puede faltar —un valor vacío o solo con espacios cuenta como ausente— y entonces se dice que no está configurado, sin
/// inventar nada; un valor presente que no cumple su regla se rechaza.
/// </summary>
public sealed class EmisorDelComprobante
{
    public const string RazonSocialSinConfigurar = "Razón social no configurada — demostración";

    public const string RucSinConfigurar = "RUC no configurado — demostración";

    private EmisorDelComprobante(string? razonSocial, string? ruc)
    {
        RazonSocial = razonSocial;
        Ruc = ruc;
    }

    public string? RazonSocial { get; }

    public string? Ruc { get; }

    public string RazonSocialParaMostrar => RazonSocial ?? RazonSocialSinConfigurar;

    public string RucParaMostrar => Ruc ?? RucSinConfigurar;

    public static ResultadoDelEmisor Crear(string? razonSocial, string? ruc)
    {
        var razon = string.IsNullOrWhiteSpace(razonSocial) ? null : razonSocial.Trim();
        var numero = string.IsNullOrWhiteSpace(ruc) ? null : ruc.Trim();
        var invalidos = new List<CampoDelEmisor>();
        if (razon is not null && !DatosDelAdquirente.TextoValido(razon, 1, DatosDelAdquirente.LongitudMaximaDeLaRazonSocial))
        {
            invalidos.Add(CampoDelEmisor.RazonSocial);
        }

        if (numero is not null && !ReglaDelRuc.EsValido(numero))
        {
            invalidos.Add(CampoDelEmisor.Ruc);
        }

        return invalidos.Count == 0
            ? new ResultadoDelEmisor(new EmisorDelComprobante(razon, numero), [])
            : new ResultadoDelEmisor(null, invalidos);
    }
}
