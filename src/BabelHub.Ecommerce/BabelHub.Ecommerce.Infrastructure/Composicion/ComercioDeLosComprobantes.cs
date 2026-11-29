using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Domain.Pedidos;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.Ecommerce.Infrastructure.Composicion;

/// <summary>
/// El emisor de los comprobantes y la dirección de la tienda, tomados solo de la configuración del entorno (<c>ecommerce-comprobantes</c> CPB-09, CPB-13, CPB-25): <c>BABELHUB__Comercio__RazonSocial</c>, <c>…__Ruc</c> y <c>…__UrlDeLaTienda</c>, más el contacto
/// del comercio que ya se configura (<c>BABELHUB__Contacto__…</c>). Razón social y RUC pueden faltar, y la dirección solo en Development y Test; presentes y mal formados, el servicio no arranca y el error nombra la variable, nunca su valor.
/// </summary>
public sealed class OpcionesDelComercio : IEmisorDeLosComprobantes, IDireccionDeVerificacion
{
    private const string Raiz = "Comercio:";

    private readonly Uri? _tienda;

    private OpcionesDelComercio(EmisorEnElDocumento actual, Uri? tienda)
    {
        Actual = actual;
        _tienda = tienda;
    }

    public EmisorEnElDocumento Actual { get; }

    public static OpcionesDelComercio Cargar(IConfiguration configuracion, bool permitirHttp)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        var lector = new LectorDeSecretos(configuracion);
        var emisor = EmisorDelComprobante.Crear(configuracion[Raiz + "RazonSocial"], configuracion[Raiz + "Ruc"]);
        foreach (var campo in emisor.CamposInvalidos)
        {
            lector.Problema(
                Raiz + (campo == CampoDelEmisor.Ruc ? "Ruc" : "RazonSocial"),
                campo == CampoDelEmisor.Ruc ? "no es un RUC válido" : "no es una razón social de hasta 200 caracteres");
        }

        Uri? tienda = null;
        var escrita = configuracion[Raiz + "UrlDeLaTienda"]?.Trim();
        if (string.IsNullOrEmpty(escrita))
        {
            // Sin ella no habría dirección que imprimir en el QR: fuera de Development y Test es obligatoria (CPB-13; plan §6).
            if (!permitirHttp)
            {
                lector.Problema(Raiz + "UrlDeLaTienda", "es obligatoria: la dirección https de la tienda");
            }
        }
        else if (!(Uri.TryCreate(escrita, UriKind.Absolute, out tienda)
                 && (tienda.Scheme == Uri.UriSchemeHttps || (permitirHttp && tienda.Scheme == Uri.UriSchemeHttp))
                 && tienda.Query.Length == 0 && tienda.Fragment.Length == 0 && tienda.UserInfo.Length == 0))
        {
            lector.Problema(Raiz + "UrlDeLaTienda", "no es una dirección https de la tienda");
        }

        lector.ExigirValida();
        var contacto = string.Join(" · ", new[] { "Telefono", "Correo", "Direccion" }.Select(c => configuracion["Contacto:" + c]?.Trim()).Where(v => !string.IsNullOrEmpty(v)));
        return new OpcionesDelComercio(
            new EmisorEnElDocumento(emisor.Emisor!.RazonSocialParaMostrar, emisor.Emisor.RucParaMostrar, contacto.Length == 0 ? null : contacto), tienda);
    }

    /// <summary>Lanza si la dirección de la tienda no está configurada: no se inventa una ni se toma de la solicitud.</summary>
    public string De(CodigoDeVerificacion codigo)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        return _tienda is { } tienda
            ? $"{tienda.AbsoluteUri.TrimEnd('/')}/comprobante/{codigo.Valor}"
            : throw new InvalidOperationException("La dirección de la tienda (BABELHUB__Comercio__UrlDeLaTienda) no está configurada.");
    }
}

/// <summary>
/// La comprobación de la configuración del comercio al arrancar (CPB-25), en cualquier modo y sin ser un trabajo de fondo: el anfitrión valida las opciones antes de abrir y, al resolver <see cref="OpcionesDelComercio"/>, una configuración inválida lanza.
/// </summary>
public static class ValidacionDelComercio
{
    public static IServiceCollection ValidarElComercioAlArrancar(this IServiceCollection servicios)
    {
        servicios.AddOptions<ComercioValidado>().Validate<OpcionesDelComercio>((_, comercio) => comercio is not null).ValidateOnStart();
        return servicios;
    }

    private sealed class ComercioValidado;
}
