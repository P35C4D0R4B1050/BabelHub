using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.Application.Asistente.Interno;

/// <summary>El rol que puede usar el asistente (D17): una constante propia que una prueba compara con la de <c>Shared</c> (precedente <c>RolesDeBiblioteca</c>).</summary>
internal static class RolesDelAsistente
{
    public const string Cliente = "cliente";
}

/// <summary>El motivo del evento de acceso denegado de ASI-05 (D14): el existente, que cuenta para SEG-09.</summary>
internal static class MotivosDeDenegacionDelAsistente
{
    public const string RecursoAjeno = "recurso-ajeno";
}

/// <summary>Los textos fijos que pone el servidor (plan §1, paso 15): nunca salen del modelo.</summary>
internal static class TextosFijosDelAsistente
{
    public const string SinDatos = "No tengo información suficiente para responder eso.";

    public const string Pedidos = "Puedes ver el estado de tus pedidos en «Mis pedidos».";

    public const string AccionNoPermitida = "No puedo comprar, pagar ni cambiar datos por ti. Puedes hacerlo tú en la pantalla que te enlazo.";

    public const string Negativa = "No puedo ayudarte con datos de otras personas ni con información interna de la tienda o del asistente.";

    public const string FueraDeTema = "Solo puedo ayudarte con libros del catálogo y con cómo funciona la tienda.";

    public const string AyudaSinInformacion = "No tengo esa información. Puedes escribirnos desde la página de contacto.";

    /// <summary>La aclaración de ASI-31 cuando el cliente nombró un título que no está en el catálogo.</summary>
    public const string TituloExterno = "El título que mencionas no se vende en la tienda; estas sugerencias son del catálogo.";
}

/// <summary>Los fallos del asistente como <see cref="ErrorDeAplicacion"/> con las claves del contrato.</summary>
internal static class FallosDelAsistente
{
    public static Resultado<RespuestaDelAsistente> SoloClientes() => Fallo(CategoriaDeError.Prohibido, ClavesDelAsistente.SoloClientes);

    public static Resultado<RespuestaDelAsistente> TextosPendientes() => Fallo(CategoriaDeError.Prohibido, ClavesDelAsistente.TextosPendientes);

    public static Resultado<RespuestaDelAsistente> ConsultaDemasiadoLarga() => Fallo(CategoriaDeError.Validacion, ClavesDelAsistente.ConsultaDemasiadoLarga);

    public static Resultado<RespuestaDelAsistente> ValidacionInvalida() => Fallo(CategoriaDeError.Validacion, ClavesDelAsistente.ValidacionInvalida);

    public static Resultado<RespuestaDelAsistente> Ocupado() => Fallo(CategoriaDeError.NoDisponible, ClavesDelAsistente.Ocupado);

    /// <summary>Una dependencia de la tienda (Identidad, el motor de límites) no responde: <c>ECO-SERVICIO-NO-DISPONIBLE</c>.</summary>
    public static Resultado<RespuestaDelAsistente> ServicioNoDisponible() => Fallo(CategoriaDeError.NoDisponible, RespuestaExterna<object>.ClaveServicioNoDisponible);

    public static Resultado<RespuestaDelAsistente> NoDisponible(string motivo) =>
        Resultado<RespuestaDelAsistente>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, ClavesDelAsistente.NoDisponible, [new ErrorDeCampo(ClavesDelAsistente.Motivo, motivo)]));

    public static Resultado<RespuestaDelAsistente> LimiteExcedido(int esperaEnSegundos) =>
        Resultado<RespuestaDelAsistente>.Fallo(new ErrorDeAplicacion(
            CategoriaDeError.Limite,
            ClavesDelAsistente.LimiteExcedido,
            [new ErrorDeCampo(ClavesDelAsistente.EsperaEnSegundos, Math.Max(1, esperaEnSegundos).ToString(System.Globalization.CultureInfo.InvariantCulture))]));

    private static Resultado<RespuestaDelAsistente> Fallo(CategoriaDeError categoria, string clave) => Resultado<RespuestaDelAsistente>.Fallo(new ErrorDeAplicacion(categoria, clave));
}

/// <summary>
/// El registro técnico de una consulta (D14): un identificador aleatorio, la intención, el resultado (una clave estable), la duración, los tokens y el costo. Nunca el
/// texto de la consulta, de las previas ni de la respuesta, ni el cliente (ASI-18).
/// </summary>
internal sealed record RegistroDeConsultaAlAsistente(Guid Id, string Resultado, IntencionDeConsulta? Intencion, TimeSpan Duracion, ConsumoDelModelo? Consumo, CostoDeConsulta? Costo);

/// <summary>Donde queda el registro técnico (lo implementa la Infraestructura con el registro de la aplicación). Nunca lanza.</summary>
internal interface IRegistroDelAsistente
{
    void Registrar(RegistroDeConsultaAlAsistente registro);
}

/// <summary>Recuerda el día en que ya se publicó la alerta del tope (una por día, D08). Es un singleton.</summary>
internal sealed class AvisoDelTopeDiario
{
    private readonly Lock _cerrojo = new();
    private DateOnly? _avisado;

    /// <summary><see langword="true"/> la primera vez que se pide para <paramref name="dia"/>.</summary>
    public bool EsElPrimero(DateOnly dia)
    {
        lock (_cerrojo)
        {
            if (_avisado == dia)
            {
                return false;
            }

            _avisado = dia;
            return true;
        }
    }
}

/// <summary>Valida la respuesta del proveedor contra el esquema de D01 (SEG-13): sin salida o fuera del esquema, es una respuesta inválida (ASI-07).</summary>
internal sealed class ValidadorDeLaRespuestaDelModelo(ReglasDeLaSalida reglas) : IValidadorDeRespuestaExterna<RespuestaDelModelo>
{
    public ResultadoDeValidacion Validar(RespuestaDelModelo respuesta) =>
        respuesta.Salida is not null && SalidaDelModelo.Validar(respuesta.Salida, reglas) is not null
            ? ResultadoDeValidacion.Valido
            : ResultadoDeValidacion.Invalido([new ErrorDeCampo("salida", "fuera-del-esquema")]);
}
