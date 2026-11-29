using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Carrito;
using CarritoDeDominio = BabelHub.Ecommerce.Domain.Carrito.Carrito;

namespace BabelHub.Ecommerce.Application.Carrito.Interno;

/// <summary>El paso entre los datos del comprobante del contrato y los que guarda el checkout.</summary>
internal static class ComprobantesDelCarrito
{
    public static ComprobanteDelCheckout ADominio(DatosDeComprobante datos) =>
        datos.Tipo == TipoDeComprobanteDeCompra.Factura
            ? ComprobanteDelCheckout.DeFactura(datos.Ruc!, datos.RazonSocial!, datos.DireccionFiscal!)
            : ComprobanteDelCheckout.DeBoleta(
                datos.Nombre!,
                datos.TipoDeDocumento == TipoDeDocumentoDeCompra.CarneDeExtranjeria ? DocumentoDelCheckout.CarneDeExtranjeria : DocumentoDelCheckout.Dni,
                datos.NumeroDeDocumento!);

    public static DatosDeComprobante AContrato(ComprobanteDelCheckout datos) =>
        datos.EsFactura
            ? DatosDeComprobante.Factura(datos.Ruc, datos.RazonSocial, datos.DireccionFiscal)
            : DatosDeComprobante.Boleta(
                datos.Nombre,
                datos.TipoDeDocumento == DocumentoDelCheckout.CarneDeExtranjeria ? TipoDeDocumentoDeCompra.CarneDeExtranjeria : TipoDeDocumentoDeCompra.Dni,
                datos.NumeroDeDocumento);
}

/// <summary>
/// <c>RegistrarComprobante</c> (<c>ecommerce-comprobantes</c> CPB-01, CPB-02, CPB-27): guarda en el checkout los datos de boleta o factura. Los valida <b>por el puerto que implementa quien emite</b> y, si no cumplen, responde por campo sin
/// repetir lo escrito y sin guardar nada; si no se pueden validar, el servicio no está disponible. Con el checkout <c>en_pago</c> un cambio reabre la intención, como la entrega; sin variación no hace nada.
/// </summary>
internal sealed class RegistrarComprobante(ServiciosDelCheckout servicios, IReglasDelComprobante? reglas) : ICasoDeUso<RegistrarComprobanteEntrada, VistaDelCheckout>
{
    public async Task<Resultado<VistaDelCheckout>> Ejecutar(RegistrarComprobanteEntrada entrada, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        var carrito = servicios.Carrito;

        var entro = await servicios.EntrarAlCheckout(entrada.PedidoId, cancelacion).ConfigureAwait(false);
        if (!entro.EsExito)
        {
            return Resultado<VistaDelCheckout>.Fallo(entro.Error!);
        }

        var (cuenta, vivo, delCarrito) = entro.Valor;
        if (await servicios.ResolverCompraAnterior(cuenta, vivo, delCarrito, cancelacion).ConfigureAwait(false) is { } anterior)
        {
            return Resultado<VistaDelCheckout>.Fallo(anterior);
        }

        if (ServiciosDelCheckout.ErrorDeEstado(vivo.Estado) is { } estado)
        {
            return Resultado<VistaDelCheckout>.Fallo(estado);
        }

        if (entrada.Datos is not { } escritos)
        {
            return Invalido([new ErrorDeCampo("comprobante", ConstructorDeValidacion.Obligatorio)]);
        }

        // Quien emite decide qué se acepta; sin esa respuesta no se guarda nada.
        if (reglas?.Validar(escritos) is not { EsExito: true } validacion)
        {
            return ServiciosDelCarrito.ServicioNoDisponible<VistaDelCheckout>();
        }

        if (validacion.Valor.Datos is not { } aceptados || validacion.Valor.CamposInvalidos.Count > 0)
        {
            return Invalido([.. validacion.Valor.CamposInvalidos.Select(c => ErrorDe(c, escritos))]);
        }

        var datos = ComprobantesDelCarrito.ADominio(aceptados);
        if (datos.Equals(vivo.Comprobante))
        {
            return Resultado<VistaDelCheckout>.Exito(await servicios.VistaActual(vivo, delCarrito, null, cancelacion).ConfigureAwait(false));
        }

        var decidida = await carrito.Edicion.PrepararAntesDeBloquear(cuenta, cancelacion).ConfigureAwait(false);
        if (!decidida.EsExito)
        {
            return Resultado<VistaDelCheckout>.Fallo(decidida.Error!);
        }

        var transaccion = await carrito.Unidad.Ejecutar(token => EnLaTransaccion(cuenta, datos, decidida.Valor, token), cancelacion).ConfigureAwait(false);
        return transaccion.Resultado.EsExito
            ? Resultado<VistaDelCheckout>.Exito(await servicios.VistaActual(transaccion.Resultado.Valor, transaccion.Carrito, null, cancelacion).ConfigureAwait(false))
            : Resultado<VistaDelCheckout>.Fallo(transaccion.Resultado.Error!);
    }

    private async Task<(Resultado<Checkout> Resultado, CarritoDeDominio? Carrito)> EnLaTransaccion(Guid cuenta, ComprobanteDelCheckout datos, PuertaDeEdicion puerta, CancellationToken cancelacion)
    {
        var carrito = servicios.Carrito;
        var ahora = carrito.Reloj.Ahora;
        var checkout = await carrito.Checkouts.ObtenerVivoDeCuenta(cuenta, conBloqueo: true, cancelacion).ConfigureAwait(false);
        var delCarrito = await carrito.Carritos.ObtenerDeCuenta(cuenta, conBloqueo: true, cancelacion).ConfigureAwait(false);
        if (checkout is null || delCarrito is null)
        {
            return (Resultado<Checkout>.Fallo(carrito.Autorizador.NoEncontrado()), delCarrito);
        }

        var (cerrada, retiradas) = carrito.Edicion.AplicarDentroDeLaTransaccion(checkout, delCarrito, puerta, ahora);
        if (cerrada is not null)
        {
            return (Resultado<Checkout>.Fallo(cerrada), delCarrito);
        }

        if (!checkout.RegistrarComprobante(datos, ahora).EsExito)
        {
            return (Resultado<Checkout>.Fallo(new ErrorDeAplicacion(CategoriaDeError.Conflicto, ClavesDelCarrito.EnCurso)), delCarrito);
        }

        IReadOnlyList<EdicionRetirada> quitadas = [.. retiradas, .. delCarrito.QuitarRetirosHuerfanos(checkout.Estado, ahora)];
        await carrito.Checkouts.Guardar(checkout, cancelacion).ConfigureAwait(false);
        if (quitadas.Count > 0)
        {
            await carrito.Carritos.Guardar(delCarrito, cancelacion).ConfigureAwait(false);
            await carrito.Carritos.AgregarAvisos(cuenta, carrito.AvisosDeRetiro(quitadas, new Dictionary<Guid, EdicionConsultada>(), ahora), cancelacion).ConfigureAwait(false);
        }

        return (Resultado<Checkout>.Exito(checkout), delCarrito);
    }

    private static Resultado<VistaDelCheckout> Invalido(IReadOnlyList<ErrorDeCampo> errores) =>
        Resultado<VistaDelCheckout>.Fallo(new ErrorDeAplicacion(CategoriaDeError.Validacion, ClavesDelCarrito.ValidacionFallida, errores));

    /// <summary>El campo por su nombre y si falta o no cumple; nunca lo escrito (CPB-02).</summary>
    private static ErrorDeCampo ErrorDe(CampoDelComprobante campo, DatosDeComprobante escritos)
    {
        var (nombre, vacio) = campo switch
        {
            CampoDelComprobante.Nombre => ("nombre", string.IsNullOrWhiteSpace(escritos.Nombre)),
            CampoDelComprobante.TipoDeDocumento => ("tipoDeDocumento", escritos.TipoDeDocumento is null),
            CampoDelComprobante.NumeroDeDocumento => ("numeroDeDocumento", string.IsNullOrWhiteSpace(escritos.NumeroDeDocumento)),
            CampoDelComprobante.Ruc => ("ruc", string.IsNullOrWhiteSpace(escritos.Ruc)),
            CampoDelComprobante.RazonSocial => ("razonSocial", string.IsNullOrWhiteSpace(escritos.RazonSocial)),
            _ => ("direccionFiscal", string.IsNullOrWhiteSpace(escritos.DireccionFiscal)),
        };
        return new ErrorDeCampo(nombre, vacio ? ConstructorDeValidacion.Obligatorio : ConstructorDeValidacion.FormatoInvalido);
    }
}
