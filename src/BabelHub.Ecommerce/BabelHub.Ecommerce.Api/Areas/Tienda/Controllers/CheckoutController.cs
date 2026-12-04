using System.Globalization;
using System.Text.RegularExpressions;
using BabelHub.Ecommerce.Api.Carrito;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Errores;
using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Shared.Errores;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Tienda.Controllers;

/// <summary>
/// El checkout (plan §4, CAR-05 a CAR-18, CAR-26 a CAR-35): <c>POST /checkout/iniciar</c>, <c>GET /checkout</c> (sin efectos), <c>POST /checkout/entrega</c>, <c>POST /checkout</c> (pasar al pago, con la verificación de persona de Turnstile), <c>POST /checkout/volver</c> y
/// <c>POST /checkout/reiniciar</c>. Las rutas <c>/checkout</c> y <c>/checkout/pago</c> son de coincidencia <b>exacta</b>. <b>Presentación pura</b>: lee el cuerpo con esquema estricto (un campo desconocido o repetido es validación; <c>carritoId</c>, <c>checkoutId</c> o <c>cuentaId</c> se
/// rechazan y registran un acceso denegado), llama a <see cref="ICheckoutDelCliente"/> y traduce el resultado: una pantalla, una redirección <c>303</c> (o <c>HX-Redirect</c> con htmx) o un <c>application/problem+json</c> con el código <c>ECO-…</c>. El <c>pedidoId</c> oculto, cuando
/// el checkout ya lo tiene, detecta una pestaña obsoleta. <b>Pasar al pago falla cerrado:</b> sin verificación de persona (si se exige) o con el servicio de verificación caído no se llama a la Aplicación. Todo requiere una sesión; el token antifalsificación de cada <c>POST</c> lo valida
/// el filtro global antes de la acción.
/// </summary>
[Area("Tienda")]
[RequestSizeLimit(EntradasHttpDelCarrito.TopeDelCuerpo)]
[RequiereSesion]
public sealed partial class CheckoutController(
    ICheckoutDelCliente checkout, IExigenciaDeVerificacionDePersona verificacion, ITextosLegales textos, ContextoDePagina pagina, OpcionesDeErrores errores, IBorradoresDePantalla? borradores = null, ICuentaDelCliente? cuenta = null, IActorActual? actores = null) : Controller
{
    private static readonly string[] CamposDelComprobante = ["tipoDeComprobante", "nombreDelComprobante", "tipoDeDocumento", "numeroDeDocumento", "ruc", "razonSocial", "direccionFiscal"];

    public const string RutaDelPago = "/checkout/pago";

    public const string RutaDelEstadoDelPago = "/checkout/pago/estado";

    private static readonly string[] CamposDeIniciar = [];

    private static readonly string[] CamposDeEntrega = ["tipoDeEntrega", "direccion", "region", "provincia", "distrito", "codigoPostal", "nombre", "telefono", "pedidoId"];

    private static readonly string[] CamposDeSalir = ["pedidoId"];

    private static readonly string[] CamposDePasarAlPago =
    [
        "terminosVersion",
        "privacidadVersion",
        "reembolsoDigitalVersion",
        "consentimientoDeWhatsApp",
        "huellaDelNumero",
        "totalVisto",
        "pedidoId",
        VerificacionDePersonaWeb.CampoDelToken,
        .. CamposDelComprobante,
    ];

    // ---------- Iniciar y ver ----------

    [HttpPost("/checkout/iniciar")]
    public async Task<IActionResult> Iniciar(CancellationToken cancelacion)
    {
        var (campos, error) = await EntradasHttpDelCarrito.Leer(HttpContext, CamposDeIniciar, cancelacion);
        if (campos is null)
        {
            return await Falla(error!, cancelacion);
        }

        return await Terminar(await checkout.Iniciar(new IniciarCheckoutEntrada(), cancelacion), "/checkout", cancelacion);
    }

    [HttpGet("/checkout")]
    [VerificacionDePersona(AccionProtegida.Reserva)]
    public async Task<IActionResult> Index(CancellationToken cancelacion)
    {
        if (await EntradasHttpDelCarrito.RechazarConsulta(HttpContext) is { } consulta)
        {
            return await Falla(consulta, cancelacion);
        }

        var resultado = await checkout.Obtener(cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, cancelacion);
        }

        // Con un retiro pendiente la Aplicación no entrega el pedidoId: se muestra la revisión con su aviso, sin redirigir al pago (CAR-26).
        var vista = await Armar(resultado.Valor, cancelacion);
        await RecuperarLosBorradores(vista, cancelacion);
        Response.Headers.CacheControl = "no-store";
        return View("Index", vista);
    }

    /// <summary>
    /// Lo que la persona tenía escrito en los datos de entrega o del comprobante cuando venció su sesión (WEB-25): una sola vez, solo para ella y por 30 minutos como máximo. Recuperarlo es un favor: si falla, el formulario sale vacío.
    /// Las claves se leen sin distinguir mayúsculas (el borrador guarda el nombre de cada propiedad).
    /// </summary>
    private async Task RecuperarLosBorradores(CheckoutVista vista, CancellationToken cancelacion)
    {
        if (borradores is null || HttpContext.ActorDeLaSolicitud() is not { } actor)
        {
            return;
        }

        try
        {
            var valores = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var plantilla in new[] { "/checkout/entrega", "/checkout" })
            {
                foreach (var (campo, valor) in await borradores.Recuperar(actor.UsuarioId, plantilla, cancelacion) ?? new Dictionary<string, string>())
                {
                    valores[campo] = valor;
                }
            }

            if (valores.Count > 0)
            {
                vista.Valores = valores;
            }
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            // Sin el borrador la pantalla sigue con sus datos guardados.
        }
    }

    // ---------- Entrega ----------

    [HttpPost("/checkout/entrega")]
    public async Task<IActionResult> ElegirEntrega([FromForm] FormularioDeEntregaDelCheckout? formulario, CancellationToken cancelacion)
    {
        var (campos, error) = await EntradasHttpDelCarrito.Leer(HttpContext, CamposDeEntrega, cancelacion);
        if (campos is null)
        {
            return await Falla(error!, cancelacion);
        }

        if (!campos.TryGetValue("tipoDeEntrega", out var tipoTexto))
        {
            return await Falla(EntradasHttpDelCarrito.Falta("tipoDeEntrega"), cancelacion);
        }

        TipoDeEntregaDeCompra? tipo = tipoTexto switch
        {
            "recojo" => TipoDeEntregaDeCompra.Recojo,
            "domicilio" => TipoDeEntregaDeCompra.Domicilio,
            "digital" => TipoDeEntregaDeCompra.Digital,
            _ => null,
        };
        if (tipo is null)
        {
            return await Falla(EntradasHttpDelCarrito.Invalido("tipoDeEntrega"), cancelacion);
        }

        if (!PedidoOculto(campos, out var pedidoId, out var errorDelPedido))
        {
            return await Falla(errorDelPedido!, cancelacion);
        }

        // Solo el domicilio lleva contacto; con otro tipo, un campo de contacto es validación (nunca se ignora en silencio).
        var contactoEnviado = new[] { "direccion", "region", "provincia", "distrito", "codigoPostal", "nombre", "telefono" }.Where(campos.ContainsKey).ToList();
        if (tipo != TipoDeEntregaDeCompra.Domicilio && contactoEnviado.Count > 0)
        {
            return await Falla(EntradasHttpDelCarrito.Invalido(contactoEnviado[0]), cancelacion);
        }

        var contacto = tipo == TipoDeEntregaDeCompra.Domicilio
            ? new ContactoDeCompra(campos.GetValueOrDefault("nombre"), campos.GetValueOrDefault("telefono"), campos.GetValueOrDefault("direccion"), campos.GetValueOrDefault("region"), campos.GetValueOrDefault("provincia"), campos.GetValueOrDefault("distrito"), campos.GetValueOrDefault("codigoPostal"))
            : null;
        var elegida = await checkout.ElegirEntrega(new ElegirEntregaEntrada(tipo.Value, contacto, pedidoId), cancelacion);
        return elegida.EsExito ? Redirigir("/checkout") : await FallaEnLaPagina(elegida.Error!, campos, cancelacion);
    }

    // ---------- Pasar al pago ----------

    /// <summary>
    /// Pasa al pago: la verificación de persona (Turnstile) primero y <b>falla cerrada</b> (reserva stock), luego las aceptaciones con la versión de cada texto que la persona vio y el total visto, y por último el paso al pago. Con el pago en curso o ya iniciado redirige
    /// a la pantalla de Pagos; con una revisión (el carrito cambió o hay un intento activo) vuelve a <c>/checkout</c> sin pagar.
    /// </summary>
    [HttpPost("/checkout")]
    [VerificacionDePersona(AccionProtegida.Reserva)]
    public async Task<IActionResult> PasarAlPago([FromForm] FormularioDelComprobanteDelCheckout? comprobante, CancellationToken cancelacion)
    {
        var (campos, error) = await EntradasHttpDelCarrito.Leer(HttpContext, CamposDePasarAlPago, cancelacion);
        if (campos is null)
        {
            return await Falla(error!, cancelacion);
        }

        var token = campos.GetValueOrDefault(VerificacionDePersonaWeb.CampoDelToken) ?? Request.Headers["X-Verificacion-De-Persona"].FirstOrDefault();
        switch (await verificacion.Exigir(AccionProtegida.Reserva, token, cancelacion))
        {
            case ResultadoDeExigencia.Requerida:
                return await FallaEnLaPagina(new ErrorDeAplicacion(CategoriaDeError.Prohibido, "verificacion-requerida"), campos, cancelacion);
            case ResultadoDeExigencia.Fallida:
                return await FallaEnLaPagina(new ErrorDeAplicacion(CategoriaDeError.Prohibido, "verificacion-fallida"), campos, cancelacion);
            case ResultadoDeExigencia.NoDisponible:
                return await Falla(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "servicio-no-disponible"), cancelacion);
        }

        if (!PedidoOculto(campos, out var pedidoId, out var errorDelPedido))
        {
            return await Falla(errorDelPedido!, cancelacion);
        }

        if (!TryTotal(campos, out var total))
        {
            return await Falla(campos.ContainsKey("totalVisto") ? EntradasHttpDelCarrito.Invalido("totalVisto") : EntradasHttpDelCarrito.Falta("totalVisto"), cancelacion);
        }

        var vistos = new List<TextoVistoDeCompra>();
        foreach (var (campo, texto) in new[] { ("terminosVersion", TextoLegalDeCompra.Terminos), ("privacidadVersion", TextoLegalDeCompra.Privacidad), ("reembolsoDigitalVersion", TextoLegalDeCompra.ReembolsoDigital) })
        {
            if (!campos.TryGetValue(campo, out var version))
            {
                continue;
            }

            if (version.Length is 0 or > 40 || version.Any(char.IsControl))
            {
                return await Falla(EntradasHttpDelCarrito.Invalido(campo), cancelacion);
            }

            vistos.Add(new TextoVistoDeCompra(texto, version));
        }

        bool? whatsapp = null;
        if (campos.TryGetValue("consentimientoDeWhatsApp", out var consentimiento))
        {
            whatsapp = consentimiento switch
            {
                "true" => true,
                "false" => false,
                _ => null,
            };
            if (whatsapp is null)
            {
                return await Falla(EntradasHttpDelCarrito.Invalido("consentimientoDeWhatsApp"), cancelacion);
            }
        }

        var huella = campos.GetValueOrDefault("huellaDelNumero");
        if (huella is not null && (huella.Length is 0 or > 40 || huella.Any(char.IsControl)))
        {
            return await Falla(EntradasHttpDelCarrito.Invalido("huellaDelNumero"), cancelacion);
        }

        // Los datos del comprobante se validan y se guardan antes de todo lo demás: si no cumplen, no se inicia el pago (CPB-02).
        if (campos.TryGetValue("tipoDeComprobante", out var tipoDeComprobante))
        {
            if (LeerElComprobante(campos, tipoDeComprobante) is not { } datos)
            {
                return await Falla(EntradasHttpDelCarrito.Invalido("tipoDeComprobante"), cancelacion);
            }

            var registrado = await checkout.RegistrarComprobante(new RegistrarComprobanteEntrada(datos, pedidoId), cancelacion);
            if (!registrado.EsExito)
            {
                return await FallaEnLaPagina(ConLosNombresDelFormulario(registrado.Error!), campos, cancelacion);
            }
        }

        var aceptaciones = await checkout.RegistrarAceptaciones(new RegistrarAceptacionesEntrada(vistos, whatsapp, huella, pedidoId), cancelacion);
        if (!aceptaciones.EsExito)
        {
            return await FallaEnLaPagina(aceptaciones.Error!, campos, cancelacion);
        }

        var resultado = await checkout.PasarAlPago(new PasarAlPagoEntrada(total, vistos, pedidoId), cancelacion);
        if (!resultado.EsExito)
        {
            return await FallaEnLaPagina(resultado.Error!, campos, cancelacion);
        }

        var pago = resultado.Valor;
        Response.Headers.CacheControl = "no-store";
        if (pago.Revision is not null || pago.PedidoId is null)
        {
            return Redirigir("/checkout");
        }

        return Redirigir(pago.PagoEnCurso ? RutaDelEstadoDelPago : RutaDelPago);
    }

    /// <summary>Lo escrito para la boleta o la factura, sin validar (lo hace quien emite); nulo si el tipo no es uno de los dos.</summary>
    private static DatosDeComprobante? LeerElComprobante(IReadOnlyDictionary<string, string> campos, string tipo) => tipo switch
    {
        "boleta" => DatosDeComprobante.Boleta(
            campos.GetValueOrDefault("nombreDelComprobante"),
            campos.GetValueOrDefault("tipoDeDocumento") switch
            {
                "dni" => TipoDeDocumentoDeCompra.Dni,
                "ce" => TipoDeDocumentoDeCompra.CarneDeExtranjeria,
                _ => null,
            },
            campos.GetValueOrDefault("numeroDeDocumento")),
        "factura" => DatosDeComprobante.Factura(campos.GetValueOrDefault("ruc"), campos.GetValueOrDefault("razonSocial"), campos.GetValueOrDefault("direccionFiscal")),
        _ => null,
    };

    /// <summary>El «nombre» del comprobante se llama distinto en la pantalla para no confundirse con el del contacto de entrega.</summary>
    private static ErrorDeAplicacion ConLosNombresDelFormulario(ErrorDeAplicacion error) =>
        error.Categoria == CategoriaDeError.Validacion
            ? new ErrorDeAplicacion(error.Categoria, error.Clave, [.. error.Errores.Select(e => e.Campo == "nombre" ? new ErrorDeCampo("nombreDelComprobante", e.Clave) : e)])
            : error;

    // ---------- Volver y reiniciar ----------

    [HttpPost("/checkout/volver")]
    public async Task<IActionResult> Volver(CancellationToken cancelacion)
    {
        var (campos, error) = await EntradasHttpDelCarrito.Leer(HttpContext, CamposDeSalir, cancelacion);
        if (campos is null)
        {
            return await Falla(error!, cancelacion);
        }

        if (!PedidoOculto(campos, out var pedidoId, out var errorDelPedido))
        {
            return await Falla(errorDelPedido!, cancelacion);
        }

        var resultado = await checkout.VolverAlCarrito(new SalirDelCheckoutEntrada(pedidoId), cancelacion);
        return resultado.EsExito ? Redirigir("/carrito") : await Falla(resultado.Error!, cancelacion);
    }

    [HttpPost("/checkout/reiniciar")]
    public async Task<IActionResult> Reiniciar(CancellationToken cancelacion)
    {
        var (campos, error) = await EntradasHttpDelCarrito.Leer(HttpContext, CamposDeSalir, cancelacion);
        if (campos is null)
        {
            return await Falla(error!, cancelacion);
        }

        if (!PedidoOculto(campos, out var pedidoId, out var errorDelPedido))
        {
            return await Falla(errorDelPedido!, cancelacion);
        }

        var resultado = await checkout.Reiniciar(new SalirDelCheckoutEntrada(pedidoId), cancelacion);
        return resultado.EsExito ? Redirigir("/carrito") : await Falla(resultado.Error!, cancelacion);
    }

    // ---------- Piezas ----------

    /// <summary>El <c>pedidoId</c> oculto: ausente es válido (se usa el checkout vivo); presente debe ser un GUID.</summary>
    private static bool PedidoOculto(IReadOnlyDictionary<string, string> campos, out Guid? pedidoId, out ErrorDeAplicacion? error)
    {
        pedidoId = null;
        error = null;
        if (!campos.ContainsKey("pedidoId"))
        {
            return true;
        }

        if (!EntradasHttpDelCarrito.TryGuid(campos, "pedidoId", out var id))
        {
            error = EntradasHttpDelCarrito.Invalido("pedidoId");
            return false;
        }

        pedidoId = id;
        return true;
    }

    /// <summary>El total visto en soles con punto decimal y a lo más dos decimales (sin separadores, signo ni exponente); solo se compara con el del servidor.</summary>
    private static bool TryTotal(IReadOnlyDictionary<string, string> campos, out decimal total)
    {
        total = 0m;
        return campos.TryGetValue("totalVisto", out var texto)
            && FormaDelTotal().IsMatch(texto)
            && decimal.TryParse(texto, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out total);
    }

    [GeneratedRegex(@"^\d{1,10}(\.\d{1,2})?$", RegexOptions.CultureInvariant)]
    private static partial Regex FormaDelTotal();

    private async Task<IActionResult> Terminar(Resultado<VistaDelCheckout> resultado, string destino, CancellationToken cancelacion) =>
        resultado.EsExito ? Redirigir(destino) : await Falla(resultado.Error!, cancelacion);

    private IActionResult Redirigir(string destino)
    {
        Response.Headers.CacheControl = "no-store";
        if (Request.EsHtmx())
        {
            return new HxRedirectResult(destino);
        }

        // POST/Redirect/GET: 303 See Other, para que el navegador pida la pantalla con GET.
        Response.StatusCode = StatusCodes.Status303SeeOther;
        Response.Headers.Location = destino;
        return new EmptyResult();
    }

    private async Task<CheckoutVista> Armar(VistaDelCheckout vista, CancellationToken cancelacion)
    {
        var modelo = await pagina.Completar(new CheckoutVista(), "Tu compra", cancelacion: cancelacion);
        ConstructorDeLaVistaDelCheckout.Armar(modelo, vista);
        modelo.Textos = await TextosParaAceptar(vista, modelo.HayDigitales, cancelacion);
        if (vista.Comprobante is null && vista.Estado == EstadoVisibleDelCheckout.EnEdicion)
        {
            modelo.NombreDeLaCuenta = await NombreDeLaCuenta(cancelacion);
        }

        return modelo;
    }

    /// <summary>El nombre de la cuenta para precargar la boleta (CPB-01); es un favor: sin él, el campo sale vacío.</summary>
    private async Task<string?> NombreDeLaCuenta(CancellationToken cancelacion)
    {
        if (cuenta is null || actores?.Actual is not { UsuarioId: { } usuario })
        {
            return null;
        }

        try
        {
            var consultada = await cuenta.Consultar(usuario, cancelacion);
            return consultada.EsExito ? consultada.Valor.Nombre : null;
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <summary>
    /// Los textos que la persona debe aceptar con la <b>versión vigente</b> que informa Identidad (la que se manda para compararla, CAR-28): términos y privacidad siempre y el reembolso si hay digitales. Si Identidad no informa una versión no se inventa: la lista queda vacía y no se ofrece pagar.
    /// </summary>
    private async Task<IReadOnlyList<TextoParaAceptar>> TextosParaAceptar(VistaDelCheckout vista, bool hayDigitales, CancellationToken cancelacion)
    {
        var pedidos = new List<(TipoDeTextoLegal Tipo, TextoLegalDeCompra Texto, string Campo, string Titulo, string Ruta)>
        {
            (TipoDeTextoLegal.Terminos, TextoLegalDeCompra.Terminos, "terminosVersion", "los términos y condiciones", "/legal/" + TiposDeTextoLegal.Ruta(TipoDeTextoLegal.Terminos)),
            (TipoDeTextoLegal.Privacidad, TextoLegalDeCompra.Privacidad, "privacidadVersion", "la política de privacidad y el tratamiento de mis datos personales", "/legal/" + TiposDeTextoLegal.Ruta(TipoDeTextoLegal.Privacidad)),
        };
        if (hayDigitales)
        {
            pedidos.Add((TipoDeTextoLegal.Reembolso, TextoLegalDeCompra.ReembolsoDigital, "reembolsoDigitalVersion", "la política de cambios y devoluciones (reembolso de libros digitales)", "/legal/" + TiposDeTextoLegal.Ruta(TipoDeTextoLegal.Reembolso)));
        }

        var lista = new List<TextoParaAceptar>();
        foreach (var (tipo, texto, campo, titulo, ruta) in pedidos)
        {
            var obtenido = await textos.Obtener(tipo, cancelacion);
            if (!obtenido.EsExito)
            {
                return [];
            }

            var version = obtenido.Valor.Version;
            lista.Add(new TextoParaAceptar(campo, titulo, ruta, version, vista.Aceptaciones.Any(a => a.Texto == texto && a.Version == version)));
        }

        return lista;
    }

    /// <summary>
    /// El fallo de un formulario del checkout: un navegador vuelve a ver la pantalla con el aviso del bloqueo, <b>los errores junto a cada campo</b> y lo que escribió (solo en esta respuesta, nunca en un borrador); quien no pide HTML recibe el problema en JSON.
    /// </summary>
    private async Task<IActionResult> FallaEnLaPagina(ErrorDeAplicacion error, IReadOnlyDictionary<string, string> campos, CancellationToken cancelacion)
    {
        if (!PantallasDelCarrito.PrefiereHtml(Request))
        {
            return await Falla(error, cancelacion);
        }

        var actual = await checkout.Obtener(cancelacion);
        if (!actual.EsExito)
        {
            return await Falla(error, cancelacion);
        }

        var problema = ProblemasDelCarrito.Crear(HttpContext, errores, error);
        await DenegacionesHttp.Registrar(HttpContext, error.Categoria, error.Clave, problema.Code);
        var modelo = await Armar(actual.Valor, cancelacion);
        PantallasDelCarrito.AplicarElFallo(modelo, problema, error, campos, DetalleDeLaFalta(error, actual.Valor));
        Response.StatusCode = Request.EsHtmx() ? StatusCodes.Status200OK : problema.Status;
        Response.Headers.CacheControl = "no-store";
        if (error.Categoria == CategoriaDeError.Limite)
        {
            var espera = ProblemasDelCarrito.ReintentarEn(error) is { } hasta ? Math.Max(1, (int)Math.Ceiling((hasta - DateTimeOffset.UtcNow).TotalSeconds)) : 60;
            Response.Headers["Retry-After"] = espera.ToString(CultureInfo.InvariantCulture);
        }

        return View("Index", modelo);
    }

    /// <summary>El libro y la sucursal de un rechazo por falta de stock (CAR-27), tomados de las líneas de la compra.</summary>
    private static DetalleDelStock? DetalleDeLaFalta(ErrorDeAplicacion error, VistaDelCheckout vista)
    {
        var sucursal = error.Errores.FirstOrDefault(e => e.Campo == "sucursal")?.Clave;
        if (sucursal is null)
        {
            return null;
        }

        var edicion = Guid.TryParseExact(error.Errores.FirstOrDefault(e => e.Campo == "edicionId")?.Clave, "D", out var id) ? id : (Guid?)null;
        var linea = vista.Lineas.FirstOrDefault(l => l.CodigoDeSucursal == sucursal && (edicion is null || l.EdicionId == edicion));
        return linea is null ? null : new DetalleDelStock(linea.NombreDeSucursal, linea.Titulo);
    }

    private async Task<IActionResult> Falla(ErrorDeAplicacion error, CancellationToken cancelacion)
    {
        if (PantallasDelCarrito.PrefiereHtml(Request))
        {
            var vista = error.Errores.Any(e => e.Campo == "sucursal") ? await checkout.Obtener(cancelacion) : null;
            return await PantallasDelCarrito.Escribir(this, pagina, errores, error, "/checkout", cancelacion, vista is { EsExito: true } ? DetalleDeLaFalta(error, vista.Valor) : null);
        }

        await ProblemasDelCarrito.Escribir(HttpContext, errores, error);
        return new EmptyResult();
    }
}
