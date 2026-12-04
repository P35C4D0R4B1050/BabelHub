using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Pagos;

namespace BabelHub.Ecommerce.Api.Areas.Tienda.Controllers;

/// <summary>El motivo de un rechazo en palabras de la persona: nunca el texto de la pasarela (D13).</summary>
public static class TextosDelPago
{
    /// <summary>El título cuando la tienda no tiene ninguna pasarela (DD-110): lo repiten la pantalla del pago, la del estado y el rechazo de un cobro.</summary>
    public const string TituloSinPasarela = "El pago en línea estará disponible pronto";

    /// <summary>«Te quedan N min»: minutos enteros hacia arriba, al menos uno (CAR-25, AC-CAR-23).</summary>
    public static string Restante(TimeSpan restante) => $"Te quedan {Math.Max(1, (int)Math.Ceiling(restante.TotalMinutes))} min.";

    public static string Motivo(MotivoDeRechazoDePago motivo) => motivo switch
    {
        MotivoDeRechazoDePago.TarjetaRechazada => "Tu tarjeta fue rechazada. Prueba con otra tarjeta o con Yape.",
        MotivoDeRechazoDePago.FondosInsuficientes => "Tu medio de pago no tiene fondos suficientes.",
        MotivoDeRechazoDePago.TarjetaVencida => "Tu tarjeta está vencida.",
        MotivoDeRechazoDePago.CodigoDeSeguridadInvalido => "El código de seguridad no es válido.",
        MotivoDeRechazoDePago.YapeRechazado => "Yape rechazó el pago. Revisa tu aplicación o prueba con otro medio.",
        MotivoDeRechazoDePago.MedioNoPermitido => "Ese medio de pago no está permitido para esta compra.",
        MotivoDeRechazoDePago.AutenticacionRequerida => "Tu banco pidió una verificación que no se completó.",
        _ => "No pudimos procesar el pago con ese medio.",
    };

    public static string Estado(EstadoDelPagoDeLaCompra estado) => estado switch
    {
        EstadoDelPagoDeLaCompra.ListoParaPagar => "Listo para pagar",
        EstadoDelPagoDeLaCompra.ConfirmandoElPago => "Estamos confirmando tu pago",
        EstadoDelPagoDeLaCompra.Aprobado => "Pago aprobado: estamos terminando tu compra",
        EstadoDelPagoDeLaCompra.Completado => "Compra confirmada",
        _ => "Esta compra ya no admite pagos",
    };
}

/// <summary>La pantalla de pago (T28, T33): el resumen, la clave firmada del intento, la cuenta regresiva y el estado.</summary>
public sealed class PagoVista : ModeloBaseDePagina
{
    public Guid PedidoId { get; set; }

    /// <summary>La llave pública de Mercado Pago (lo único de la pasarela que llega al navegador, PAG-62): con ella la pantalla monta el formulario de la pasarela; sin ella (simulador) pide el identificador a mano.</summary>
    public string? LlavePublica { get; set; }

    public ClaveDeIntentoEmitida? Clave { get; set; }

    public EstadoDelPagoVista Estado { get; set; } = null!;

    /// <summary>Sin ninguna pasarela (DD-110) una compra que estaría lista para pagar no se puede pagar: la pantalla lo dice en lugar de ofrecerlo. Un pago de cuando sí la había conserva su estado.</summary>
    public bool SinPagoEnLinea => !Estado.CobroDisponible && Estado.Estado == EstadoDelPagoDeLaCompra.ListoParaPagar;

    public string EstadoTexto => SinPagoEnLinea ? TextosDelPago.TituloSinPasarela : TextosDelPago.Estado(Estado.Estado);

    /// <summary>El instante en que se armó la pantalla (el reloj del servidor): con él se calcula el tiempo restante hasta la hora límite de la confirmación (CAR-25).</summary>
    public DateTimeOffset Ahora { get; set; }

    /// <summary>El tiempo que queda hasta la hora límite, redondeado hacia arriba a minutos y nunca por debajo de un minuto mientras no venza; <see langword="null"/> si no hay límite o ya pasó.</summary>
    public string? RestanteTexto => Estado.LimiteEn is { } limite && limite > Ahora ? TextosDelPago.Restante(limite - Ahora) : null;

    public string? MotivoTexto => Estado.UltimoMotivo is { } motivo ? TextosDelPago.Motivo(motivo) : null;
}
