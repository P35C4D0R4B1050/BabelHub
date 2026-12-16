using System.Text;

namespace BabelHub.Ecommerce.Domain.Asistente;

/// <summary>Los precios del modelo en dólares por millón de tokens (D08), configurables: entrada, escritura de caché, lectura de caché y salida.</summary>
public sealed record PreciosDelModelo
{
    public PreciosDelModelo(decimal Entrada, decimal EscrituraDeCache, decimal LecturaDeCache, decimal Salida)
    {
        foreach (var (precio, nombre) in new[] { (Entrada, nameof(Entrada)), (EscrituraDeCache, nameof(EscrituraDeCache)), (LecturaDeCache, nameof(LecturaDeCache)), (Salida, nameof(Salida)) })
        {
            ArgumentOutOfRangeException.ThrowIfNegative(precio, nombre);
        }

        this.Entrada = Entrada;
        this.EscrituraDeCache = EscrituraDeCache;
        this.LecturaDeCache = LecturaDeCache;
        this.Salida = Salida;
    }

    public decimal Entrada { get; }

    public decimal EscrituraDeCache { get; }

    public decimal LecturaDeCache { get; }

    public decimal Salida { get; }

    /// <summary>El precio unitario de entrada más alto (con la caché, el de escritura): el de la cota superior.</summary>
    public decimal EntradaMasCara => Math.Max(Entrada, Math.Max(EscrituraDeCache, LecturaDeCache));
}

/// <summary>Los tokens que informa el proveedor para una llamada.</summary>
public sealed record ConsumoDelModelo
{
    public ConsumoDelModelo(long Entrada, long EscrituraDeCache, long LecturaDeCache, long Salida)
    {
        foreach (var (tokens, nombre) in new[] { (Entrada, nameof(Entrada)), (EscrituraDeCache, nameof(EscrituraDeCache)), (LecturaDeCache, nameof(LecturaDeCache)), (Salida, nameof(Salida)) })
        {
            ArgumentOutOfRangeException.ThrowIfNegative(tokens, nombre);
        }

        this.Entrada = Entrada;
        this.EscrituraDeCache = EscrituraDeCache;
        this.LecturaDeCache = LecturaDeCache;
        this.Salida = Salida;
    }

    public long Entrada { get; }

    public long EscrituraDeCache { get; }

    public long LecturaDeCache { get; }

    public long Salida { get; }
}

/// <summary>
/// El costo de una consulta en microdólares (D08). La <see cref="CotaSuperior"/> se reserva antes de llamar: cada byte UTF-8 de la solicitud completa serializada cuenta
/// como un token (un token nunca tiene menos de un byte) al precio de entrada más alto, más la salida máxima al precio de salida; así el total real nunca pasa del
/// tope. <see cref="Real"/> es el costo con el consumo que informa el proveedor. Ambos se redondean hacia arriba.
/// </summary>
public readonly record struct CostoDeConsulta(long Microdolares)
{
    public static CostoDeConsulta Cero => new(0);

    public static CostoDeConsulta DeDolares(decimal dolares)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dolares);
        return new CostoDeConsulta((long)Math.Ceiling(dolares * 1_000_000m));
    }

    public static CostoDeConsulta CotaSuperior(string solicitudSerializada, int maximoDeTokensDeSalida, PreciosDelModelo precios)
    {
        ArgumentNullException.ThrowIfNull(solicitudSerializada);
        ArgumentOutOfRangeException.ThrowIfNegative(maximoDeTokensDeSalida);
        ArgumentNullException.ThrowIfNull(precios);
        long bytes = Encoding.UTF8.GetByteCount(solicitudSerializada);
        return Redondear((bytes * precios.EntradaMasCara) + (maximoDeTokensDeSalida * precios.Salida));
    }

    public static CostoDeConsulta Real(ConsumoDelModelo consumo, PreciosDelModelo precios)
    {
        ArgumentNullException.ThrowIfNull(consumo);
        ArgumentNullException.ThrowIfNull(precios);
        return Redondear(
            (consumo.Entrada * precios.Entrada)
            + (consumo.EscrituraDeCache * precios.EscrituraDeCache)
            + (consumo.LecturaDeCache * precios.LecturaDeCache)
            + (consumo.Salida * precios.Salida));
    }

    // Un precio por millón de tokens, multiplicado por los tokens, ya está en microdólares.
    private static CostoDeConsulta Redondear(decimal microdolares) => new((long)Math.Ceiling(microdolares));
}
