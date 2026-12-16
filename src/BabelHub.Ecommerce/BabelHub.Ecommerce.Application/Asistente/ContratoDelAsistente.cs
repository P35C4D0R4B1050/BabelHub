using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Asistente;

// El contrato público del Asistente (plan §2 y §4, D17). Modelos propios: ninguno expone el Dominio, el interior ni tipos de otros módulos o de la Web. El actor sale de
// `IActorActual`, nunca del llamador; la Api solo indica si las preguntas previas son de esta sesión (D13). Ningún modelo imprime el texto del cliente ni el del modelo (ASI-18).

/// <summary>
/// Una consulta del panel (ASI-14, ASI-30): el texto, las 2 preguntas anteriores y los identificadores de las obras mostradas que reenvía el navegador, y si la Api
/// comprobó que son de esta sesión (<see cref="PreviasDeEstaSesion"/>, D13). Lo que no cumple se descarta sin error; solo la consulta se valida.
/// </summary>
public sealed record ConsultaAlAsistente(string? Consulta, IReadOnlyList<string?>? Previas, IReadOnlyList<string?>? ObrasPrevias, bool PreviasDeEstaSesion)
{
    public override string ToString() => $"ConsultaAlAsistente {{ Previas = {Previas?.Count ?? 0}, ObrasPrevias = {ObrasPrevias?.Count ?? 0}, PreviasDeEstaSesion = {PreviasDeEstaSesion} }}";
}

/// <summary>De dónde sale lo que se muestra (spec §5): del catálogo, de la ayuda o de un texto fijo de la tienda.</summary>
public enum OrigenDeLaRespuesta
{
    Catalogo,
    Ayuda,
    Tienda,
}

public enum FormatoEnLaFicha
{
    Impreso,
    Digital,
}

/// <summary>La disponibilidad de una edición en la ficha (ASI-02, ASI-10), que se muestra con texto e icono.</summary>
public enum DisponibilidadEnLaFicha
{
    Disponible,

    /// <summary>Un impreso sin stock vendible: se señala como agotado (ASI-10).</summary>
    Agotado,

    /// <summary>El Inventario no responde y no hay un dato reciente (CAT-12).</summary>
    NoSePuedeConfirmar,

    /// <summary>Una digital vigente: «disponible al instante».</summary>
    DisponibleAlInstante,
}

/// <summary>El aviso de frescura que entrega el catálogo (ASI-02).</summary>
public enum FrescuraEnLaFicha
{
    Reciente,
    PuedeEstarDesactualizada,
    NoSePuedeConfirmar,
}

public sealed record UnidadesEnSucursal(string Sucursal, int Unidades);

/// <summary>Una edición que el catálogo ofrece, con su precio en soles y su disponibilidad leídos en esa consulta.</summary>
public sealed record EdicionEnLaFicha(FormatoEnLaFicha Formato, decimal Precio, DisponibilidadEnLaFicha Disponibilidad, FrescuraEnLaFicha Frescura, IReadOnlyList<UnidadesEnSucursal> PorSucursal);

/// <summary>Una obra sugerida, armada por el servidor desde el catálogo (ASI-01, ASI-12): título, autor, su ficha y sus ediciones ofrecidas.</summary>
public sealed record FichaDelAsistente(Guid ObraId, string Titulo, string Autor, string Ruta, string? PortadaHuella, IReadOnlyList<EdicionEnLaFicha> Ediciones);

/// <summary>Un enlace de la lista cerrada de pantallas de la tienda (ASI-12): nunca una dirección del modelo.</summary>
public sealed record EnlaceDelAsistente(string Texto, string Ruta);

/// <summary>
/// La respuesta (ASI-12): el texto plano ya verificado, las fichas, los enlaces de la lista cerrada, el origen, la pregunta ya redactada que el navegador guarda en la
/// conversación de la pestaña (ASI-30, D13) y las obras mostradas. Nada de esto se conserva en el servidor (ASI-18).
/// </summary>
public sealed record RespuestaDelAsistente(
    string Texto,
    IReadOnlyList<FichaDelAsistente> Fichas,
    IReadOnlyList<EnlaceDelAsistente> Enlaces,
    IReadOnlyList<OrigenDeLaRespuesta> Origen,
    string PreguntaRedactada)
{
    public override string ToString() => $"RespuestaDelAsistente {{ Fichas = {Fichas.Count}, Enlaces = {Enlaces.Count} }}";
}

/// <summary>Las claves de los errores del Asistente que la Api traduce a los códigos del plan §4.</summary>
public static class ClavesDelAsistente
{
    /// <summary><c>ECO-ASI-CONSULTA-DEMASIADO-LARGA</c> (422): más de 500 caracteres; no se consulta al modelo ni cuenta en los límites.</summary>
    public const string ConsultaDemasiadoLarga = "consulta-demasiado-larga";

    /// <summary><c>ECO-VALIDACION-INVALIDA</c> (400): la consulta falta o está vacía.</summary>
    public const string ValidacionInvalida = "validacion-invalida";

    /// <summary><c>ECO-ASI-SOLO-CLIENTES</c> (403): un visitante o una cuenta del personal (ASI-19).</summary>
    public const string SoloClientes = "solo-clientes";

    /// <summary><c>ECO-TEXTOS-PENDIENTES</c> (403): la cuenta no aceptó la versión vigente de los textos legales (ASI-32).</summary>
    public const string TextosPendientes = "textos-pendientes";

    /// <summary><c>ECO-LIMITE-EXCEDIDO</c> (429), con <see cref="EsperaEnSegundos"/> (ASI-09).</summary>
    public const string LimiteExcedido = "limite-excedido";

    /// <summary><c>ECO-ASI-OCUPADO</c> (503): hay 5 consultas en curso al modelo, o 2 del mismo cliente (ASI-20).</summary>
    public const string Ocupado = "ocupado";

    /// <summary><c>ECO-ASI-NO-DISPONIBLE</c> (503), con el <see cref="Motivo"/> estable de <see cref="MotivosDeNoDisponible"/>.</summary>
    public const string NoDisponible = "no-disponible";

    public const string EsperaEnSegundos = "espera-en-segundos";

    public const string Motivo = "motivo";
}

/// <summary>Los motivos estables de <see cref="ClavesDelAsistente.NoDisponible"/> (plan §4).</summary>
public static class MotivosDeNoDisponible
{
    /// <summary>El proveedor no responde, responde con un formato inesperado o se niega (ASI-07).</summary>
    public const string Proveedor = "proveedor";

    /// <summary>La consulta no terminó en su plazo total, o una expresión de la redacción agotó su tiempo.</summary>
    public const string Plazo = "plazo";

    /// <summary>El gasto del día alcanzó el tope (ASI-24): no disponible hasta mañana.</summary>
    public const string TopeDiario = "tope-diario";

    /// <summary>El asistente está apagado por configuración (ASI-25).</summary>
    public const string Apagado = "apagado";

    /// <summary>El gasto no se puede medir (D08): «no disponible por ahora».</summary>
    public const string GastoNoMedible = "gasto-no-medible";
}

/// <summary>
/// El asistente de compra (ASI-01 a ASI-35): solo consulta y nunca ejecuta acciones (ASI-11). El cliente sale de <c>IActorActual</c>; un visitante o una cuenta del
/// personal recibe <see cref="ClavesDelAsistente.SoloClientes"/> sin consultar al proveedor. Un fallo del proveedor, del gasto o del almacén nunca afecta la compra.
/// </summary>
public interface IAsistenteDeCompra
{
    Task<Resultado<RespuestaDelAsistente>> Consultar(ConsultaAlAsistente consulta, CancellationToken cancelacion = default);
}

/// <summary>Las rutas de la lista cerrada de pantallas que el asistente puede enlazar (ASI-12): la Api comprueba al arrancar que cada una es una pantalla mapeada.</summary>
public static class PantallasDelAsistente
{
    /// <summary>Las rutas fijas y, como ejemplo, la de una ficha (<c>/catalogo/obras/{id}</c>).</summary>
    public static IReadOnlyCollection<string> Rutas => [.. Interno.EnlacesDelAsistente.Rutas, Interno.EnlacesDelAsistente.RutaDeLaFicha(Guid.Empty)];
}
