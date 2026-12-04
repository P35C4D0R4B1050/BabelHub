using Microsoft.Extensions.Configuration;

namespace BabelHub.Ecommerce.Infrastructure.Pagos;

/// <summary>
/// Lee de la configuración lo que decide el arranque de Pagos (PAG-12, T27): <c>Pagos:Pasarela</c> (<c>ninguna</c>, <c>simulador</c> o <c>mercadopago</c>), el ambiente declarado y la llave pública, y los secretos <c>BABELHUB__Pagos__LlavePrivada</c> (el Access Token), <c>BABELHUB__Pagos__ClaveDeIntentos</c> y <c>BABELHUB__Pagos__ClaveDeIntentosAnterior</c>
/// (el valor anterior sirve para rotar la clave: los tokens emitidos con él siguen valiendo hasta que vencen). Solo lee y entrega las opciones; <see cref="GuardaDeArranqueDePagos"/> decide si son válidas para el entorno y el modo. <b>En un modo que prohíbe llamadas
/// reales (<c>Restauracion</c> y <c>Ensayo</c>) el adaptador de la pasarela es siempre el nulo</b> y no se pide la llave privada: nunca se llama a un proveedor. Sin pasarela (<c>ninguna</c>, DD-110) el adaptador también es el nulo; una llave
/// puesta por error sí se lee, para que la guarda la rechace.
/// </summary>
public static class LectorDeOpcionesDePagos
{
    public static OpcionesDeArranqueDePagos Leer(IConfiguration configuracion, string entorno, bool sinLlamadasReales, bool pedidosDisponible)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        var pasarela = Texto(configuracion, "Pagos:Pasarela");
        var llave = sinLlamadasReales ? null : Texto(configuracion, "Pagos:LlavePrivada");
        return new OpcionesDeArranqueDePagos(
            pasarela,
            entorno ?? string.Empty,
            sinLlamadasReales,
            PasarelaEsNula: sinLlamadasReales || pasarela == GuardaDeArranqueDePagos.Ninguna,
            pedidosDisponible,
            llave,
            Texto(configuracion, "Pagos:ClaveDeIntentos"),
            Texto(configuracion, "Pagos:ClaveDeIntentosAnterior"),
            sinLlamadasReales ? null : Texto(configuracion, "Pagos:LlavePublica"),
            Texto(configuracion, "Pagos:Ambiente"));
    }

    /// <summary>
    /// El proveedor cuyo secreto de avisos hay que validar en <c>Integraciones</c> (PAG-60): <c>mercadopago</c> solo si la pasarela es Mercado Pago, el modo permite llamadas reales y el secreto <c>BABELHUB__Integraciones__mercadopago__Secreto</c> está puesto. El secreto es
    /// opcional (sin él la entrada de avisos no existe y rige solo la consulta de cada minuto); si está, se comprueba como cualquier otro secreto de firma y habilita la entrada.
    /// </summary>
    public static IReadOnlyCollection<string> ProveedoresDeFirma(IConfiguration configuracion, bool sinLlamadasReales)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        return !sinLlamadasReales
            && Texto(configuracion, "Pagos:Pasarela") == GuardaDeArranqueDePagos.MercadoPago
            && Texto(configuracion, "Integraciones:mercadopago:Secreto") is not null
                ? ["mercadopago"]
                : [];
    }

    private static string? Texto(IConfiguration configuracion, string ruta) => string.IsNullOrWhiteSpace(configuracion[ruta]) ? null : configuracion[ruta];
}
