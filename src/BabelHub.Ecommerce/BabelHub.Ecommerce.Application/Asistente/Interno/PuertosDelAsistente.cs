using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.Application.Asistente.Interno;

/// <summary>
/// Lo que se le pide al modelo en una sola llamada (D01, D02): las instrucciones fijas (el <c>system</c>, sin secretos), el bloque de datos que se marca para la caché
/// (ayuda publicada y catálogo compacto delimitados), el bloque de la consulta (previas, obras previas y consulta delimitadas), el esquema de la salida y el tope de
/// tokens de salida. Nunca se imprime.
/// </summary>
internal sealed record SolicitudAlModelo(string Instrucciones, string BloqueDeDatos, string BloqueDeLaConsulta, string EsquemaDeSalida, int MaximoDeTokensDeSalida)
{
    /// <summary>La solicitud completa como texto, para la cota superior del gasto (D08): cada parte que viaja al proveedor.</summary>
    public string Serializada => string.Concat(Instrucciones, EsquemaDeSalida, BloqueDeDatos, BloqueDeLaConsulta);

    public override string ToString() => $"SolicitudAlModelo {{ MaximoDeTokensDeSalida = {MaximoDeTokensDeSalida} }}";
}

/// <summary>
/// Lo que devolvió el proveedor: la salida estructurada (<see langword="null"/> si se negó, cortó por tope o no cumple el formato: una respuesta inválida, ASI-07) y el
/// consumo que informó (<see langword="null"/> si no lo informó: se conserva lo reservado).
/// </summary>
internal sealed record RespuestaDelModelo(SalidaCrudaDelModelo? Salida, ConsumoDelModelo? Consumo)
{
    public override string ToString() => $"RespuestaDelModelo {{ ConSalida = {Salida is not null}, ConConsumo = {Consumo is not null} }}";
}

/// <summary>El proveedor del modelo de lenguaje (D07): una llamada sin herramientas. Las fallas de red se propagan como excepciones sin datos de la solicitud.</summary>
internal interface IProveedorDeLenguaje
{
    Task<RespuestaDelModelo> Responder(SolicitudAlModelo solicitud, CancellationToken cancelacion);
}

/// <summary>Una sección de la ayuda publicada (D10): identificador, título, texto y la pantalla de la tienda que enlaza.</summary>
internal sealed record SeccionDeAyuda(string Id, string Titulo, string Texto, string Pantalla);

/// <summary>La versión publicada de la ayuda del asistente (ASI-22): su versión <c>fecha-huella</c>, el texto completo y sus secciones.</summary>
internal sealed record AyudaPublicada(string Version, string Texto, IReadOnlyList<SeccionDeAyuda> Secciones);

/// <summary>La ayuda del asistente: solo la versión publicada (D10).</summary>
internal interface IAyudaDelAsistente
{
    AyudaPublicada Publicada { get; }
}

internal enum EstadoDeLaReservaDeGasto
{
    Reservada,

    /// <summary>La reserva haría pasar el gasto del día del tope (ASI-24).</summary>
    TopeAlcanzado,

    /// <summary>El almacén no responde o niega el permiso: falla cerrada (D08).</summary>
    NoMedible,
}

/// <summary>Una reserva del gasto sobre la clave del día en que se hizo (D08): el ajuste usa la misma clave aunque la consulta cruce la medianoche.</summary>
internal sealed record ReservaDeGasto(DateOnly Dia, CostoDeConsulta Reservado);

internal sealed record ResultadoDeLaReservaDeGasto(EstadoDeLaReservaDeGasto Estado, ReservaDeGasto? Reserva)
{
    public static ResultadoDeLaReservaDeGasto TopeAlcanzado { get; } = new(EstadoDeLaReservaDeGasto.TopeAlcanzado, null);

    public static ResultadoDeLaReservaDeGasto NoMedible { get; } = new(EstadoDeLaReservaDeGasto.NoMedible, null);

    public static ResultadoDeLaReservaDeGasto Reservada(ReservaDeGasto reserva) => new(EstadoDeLaReservaDeGasto.Reservada, reserva);
}

/// <summary>
/// El contador del gasto diario en el almacén de contadores (D08): reserva la cota superior de la consulta si el total del día (hora de Lima) más la cota no pasa del
/// tope, y después ajusta con el costo real sobre la misma clave. Atómico; nunca lanza: un error es <see cref="EstadoDeLaReservaDeGasto.NoMedible"/>.
/// </summary>
internal interface IContadorDeGastoDelAsistente
{
    Task<ResultadoDeLaReservaDeGasto> Reservar(CostoDeConsulta cota, CostoDeConsulta tope, CancellationToken cancelacion);

    /// <summary>Reemplaza lo reservado por <paramref name="real"/> (que suele ser menor). Un error se ignora: se conserva lo reservado.</summary>
    Task Ajustar(ReservaDeGasto reserva, CostoDeConsulta real, CancellationToken cancelacion);
}
