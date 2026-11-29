using System.Diagnostics;
using System.Globalization;

namespace BabelHub.Ecommerce.Domain.Pedidos;

/// <summary>Una serie de documentos (<c>ecommerce-comprobantes</c> §5; CPB-05): boletas, facturas y las notas de cada una, con correlativos propios.</summary>
public sealed record SerieDeDocumento
{
    public static readonly SerieDeDocumento Boletas = new("B001", TipoDeComprobante.Boleta, false);

    public static readonly SerieDeDocumento Facturas = new("F001", TipoDeComprobante.Factura, false);

    public static readonly SerieDeDocumento NotasDeBoleta = new("BC01", TipoDeComprobante.Boleta, true);

    public static readonly SerieDeDocumento NotasDeFactura = new("FC01", TipoDeComprobante.Factura, true);

    private SerieDeDocumento(string codigo, TipoDeComprobante tipo, bool esNota) => (Codigo, Tipo, EsNota) = (codigo, tipo, esNota);

    public static IReadOnlyList<SerieDeDocumento> Todas { get; } = [Boletas, Facturas, NotasDeBoleta, NotasDeFactura];

    public string Codigo { get; }

    /// <summary>El comprobante al que pertenece: el suyo o el que anulan sus notas.</summary>
    public TipoDeComprobante Tipo { get; }

    public bool EsNota { get; }

    public static SerieDeDocumento DeComprobante(TipoDeComprobante tipo) => tipo == TipoDeComprobante.Factura ? Facturas : Boletas;

    public static SerieDeDocumento DeNota(TipoDeComprobante tipo) => tipo == TipoDeComprobante.Factura ? NotasDeFactura : NotasDeBoleta;

    public override string ToString() => Codigo;
}

/// <summary>Serie y correlativo desde 1, como se muestran y se citan: <c>B001-1</c>.</summary>
public sealed record NumeroDelDocumento
{
    private const int DigitosMaximos = 9;

    public NumeroDelDocumento(SerieDeDocumento serie, int correlativo)
    {
        ArgumentNullException.ThrowIfNull(serie);
        ArgumentOutOfRangeException.ThrowIfLessThan(correlativo, 1);
        Serie = serie;
        Correlativo = correlativo;
    }

    public SerieDeDocumento Serie { get; }

    public int Correlativo { get; }

    /// <summary>El número escrito por una persona (sin distinguir mayúsculas ni contar los espacios de los extremos); nulo si no es una serie de la plataforma seguida de un guion y un correlativo.</summary>
    public static NumeroDelDocumento? Leer(string? escrito)
    {
        var partes = escrito?.Trim().Split('-');
        if (partes is not [var codigo, var cifras]
            || SerieDeDocumento.Todas.FirstOrDefault(s => s.Codigo.Equals(codigo, StringComparison.OrdinalIgnoreCase)) is not { } serie
            || cifras.Length is 0 or > DigitosMaximos
            || !cifras.All(char.IsAsciiDigit))
        {
            return null;
        }

        var correlativo = int.Parse(cifras, CultureInfo.InvariantCulture);
        return correlativo < 1 ? null : new NumeroDelDocumento(serie, correlativo);
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Serie.Codigo}-{Correlativo}");
}

/// <summary>
/// El código propio de un documento para su dirección de verificación (CPB-13): 128 bits aleatorios en hexadecimal, sin relación con identificadores ni correlativos. La fuente aleatoria criptográfica vive en la Infraestructura. Su texto sale siempre redactado: no
/// va a registros (CPB-17).
/// </summary>
[DebuggerDisplay("[redactado]")]
public sealed record CodigoDeVerificacion
{
    public const int Bytes = 16;

    public const int Longitud = Bytes * 2;

    private CodigoDeVerificacion(string valor) => Valor = valor;

    public string Valor { get; }

    public static CodigoDeVerificacion DeBytes(IReadOnlyCollection<byte> aleatorios)
    {
        ArgumentNullException.ThrowIfNull(aleatorios);
        return aleatorios.Count == Bytes
            ? new CodigoDeVerificacion(Convert.ToHexString([.. aleatorios]).ToLowerInvariant())
            : throw new ArgumentException("El código de verificación se forma con 16 bytes aleatorios.", nameof(aleatorios));
    }

    /// <summary>El código si está bien formado; si no, nulo, sin distinguir por qué (CPB-16).</summary>
    public static CodigoDeVerificacion? Crear(string? valor) =>
        valor is { Length: Longitud } && valor.All(c => char.IsAsciiDigit(c) || c is >= 'a' and <= 'f') ? new CodigoDeVerificacion(valor) : null;

    public override string ToString() => DatosDelAdquirente.Redactado;
}

/// <summary>Quien emite, tal como se copia en un documento: razón social y RUC (o el texto de demostración si faltaban) y el contacto del comercio.</summary>
public sealed record EmisorEnElDocumento(string RazonSocial, string Ruc, string? Contacto);

/// <summary>
/// La copia fija de una fila (spec §5): una línea del pedido, con su ISBN, o el envío, sin ISBN ni línea. No hay descuentos. <see cref="LineaDePedidoId"/> permite que una nota cite la fila de lo reembolsado.
/// </summary>
public sealed record FilaDelDocumento(int Numero, Guid? LineaDePedidoId, string? Isbn, string Descripcion, int Cantidad, decimal PrecioUnitario, decimal Importe)
{
    public decimal Descuento => 0m;
}

/// <summary>
/// Lo común a un comprobante y a su nota (<c>ecommerce-comprobantes</c> CPB-07): una copia fija que no se edita ni se borra; solo se anonimizan el adquirente, la dirección de entrega y el código de cliente (CPB-18, CPB-31). Su texto no repite ningún dato.
/// </summary>
[DebuggerDisplay("Documento {Id}")]
public abstract partial class DocumentoEmitido
{
    private protected DocumentoEmitido(
        Guid id,
        Guid pedidoId,
        NumeroDelDocumento numero,
        DateTimeOffset emitidoEn,
        CodigoDeVerificacion codigo,
        EmisorEnElDocumento emisor,
        DatosDelAdquirente? adquirente,
        string? direccionDeEntrega,
        string? codigoDeCliente,
        IReadOnlyList<FilaDelDocumento> filas)
    {
        ArgumentNullException.ThrowIfNull(numero);
        ArgumentNullException.ThrowIfNull(codigo);
        ArgumentNullException.ThrowIfNull(emisor);
        Id = id;
        PedidoId = pedidoId;
        Numero = numero;
        EmitidoEn = emitidoEn;
        Codigo = codigo;
        Emisor = emisor;
        Adquirente = adquirente;
        DireccionDeEntrega = direccionDeEntrega;
        CodigoDeCliente = codigoDeCliente;
        Filas = filas;
        Importes = ImportesDelDocumento.DeFilas([.. filas.Select(f => f.Importe)]);
    }

    public Guid Id { get; }

    public Guid PedidoId { get; }

    public NumeroDelDocumento Numero { get; }

    public TipoDeComprobante Tipo => Numero.Serie.Tipo;

    public DateTimeOffset EmitidoEn { get; }

    public CodigoDeVerificacion Codigo { get; }

    public EmisorEnElDocumento Emisor { get; }

    /// <summary>Los datos de quien lo recibe; nulo si se anonimizó.</summary>
    public DatosDelAdquirente? Adquirente { get; private set; }

    /// <summary>Solo en una boleta (y sus notas) de un pedido a domicilio.</summary>
    public string? DireccionDeEntrega { get; private set; }

    /// <summary>El código opaco de la cuenta: sin nombre, correo ni documento.</summary>
    public string? CodigoDeCliente { get; private set; }

    public IReadOnlyList<FilaDelDocumento> Filas { get; }

    public ImportesDelDocumento Importes { get; }

    public DateTimeOffset? AnonimizadoEn { get; private protected set; }

    /// <summary>Cuándo se anonimizó por una solicitud sobre datos (CPB-31): lo que debe reaplicarse tras restaurar un respaldo.</summary>
    public DateTimeOffset? AnonimizadoAPedidoEn { get; private set; }

    /// <summary>Cuándo quedó anotado el cierre de esa anonimización en el registro de supresiones.</summary>
    public DateTimeOffset? CerradoEnElRegistroEn { get; private set; }

    /// <summary>Quita el adquirente, la dirección y el código de cliente, conservando lo demás. Idempotente: devuelve <see langword="true"/> solo si cambió algo.</summary>
    public bool Anonimizar(DateTimeOffset ahora)
    {
        if (AnonimizadoEn is not null)
        {
            return false;
        }

        Adquirente = null;
        DireccionDeEntrega = null;
        CodigoDeCliente = null;
        AnonimizadoEn = ahora;
        return true;
    }

    /// <summary>La anonimización de una solicitud sobre datos: queda marcada aunque el documento ya estuviera anonimizado por el plazo. Idempotente.</summary>
    public bool AnonimizarAPedido(DateTimeOffset ahora)
    {
        Anonimizar(ahora);
        if (AnonimizadoAPedidoEn is not null)
        {
            return false;
        }

        AnonimizadoAPedidoEn = ahora;
        return true;
    }

    public void CerrarEnElRegistro(DateTimeOffset ahora)
    {
        if (AnonimizadoAPedidoEn is null)
        {
            throw new InvalidOperationException("Solo se cierra en el registro una anonimización pedida.");
        }

        CerradoEnElRegistroEn ??= ahora;
    }

    public override string ToString() => $"Documento {{ Numero = {Numero} }}";
}

/// <summary>Un comprobante está anulado cuando sus notas suman su total (CPB-20); en otro caso, vigente.</summary>
public enum EstadoDelComprobante
{
    Vigente,
    Anulado,
}

/// <summary>Una línea del pedido con lo que se le reembolsó.</summary>
public sealed record LineaAAnular(Guid LineaDePedidoId, decimal Importe);

/// <summary>Un reembolso completado de lo comprado, visto desde el documento: líneas, envío e importe.</summary>
public sealed record ReembolsoAAnular(Guid ReembolsoId, Guid PedidoId, IReadOnlyList<LineaAAnular> Lineas, decimal Envio, decimal Importe);

/// <summary>Por qué no se puede emitir una nota; queda pendiente y se reintenta (CPB-26).</summary>
public enum RechazoDeNota
{
    DeOtroPedido,
    SinFilas,
    ImporteIncoherente,
    LineaAjena,
    SuperaElComprobante,
}

public sealed class ResultadoDeEmitirNota
{
    private ResultadoDeEmitirNota(NotaDeAnulacion? nota, RechazoDeNota? rechazo) => (Nota, Rechazo) = (nota, rechazo);

    public NotaDeAnulacion? Nota { get; }

    public RechazoDeNota? Rechazo { get; }

    internal static ResultadoDeEmitirNota Con(NotaDeAnulacion nota) => new(nota, null);

    internal static ResultadoDeEmitirNota Rechazada(RechazoDeNota rechazo) => new(null, rechazo);
}

/// <summary>La boleta o factura de un pedido (CPB-04, CPB-07): exactamente una por pedido, con la copia de lo cobrado.</summary>
public sealed partial class Comprobante : DocumentoEmitido
{
    private const int LargoDelCodigoDeCliente = 12;

    private Comprobante(
        Guid id,
        Guid pedidoId,
        NumeroDelDocumento numero,
        DateTimeOffset emitidoEn,
        CodigoDeVerificacion codigo,
        EmisorEnElDocumento emisor,
        DatosDelAdquirente? adquirente,
        string? direccionDeEntrega,
        string? codigoDeCliente,
        IReadOnlyList<FilaDelDocumento> filas)
        : base(id, pedidoId, numero, emitidoEn, codigo, emisor, adquirente, direccionDeEntrega, codigoDeCliente, filas)
    {
    }

    /// <summary>
    /// Emite el comprobante de un pedido recién creado: una fila por línea y una por el envío de cada sucursal. El total es el cobrado; si las filas no lo suman, no se emite y se lanza (la compra no crea el pedido, CPB-06).
    /// </summary>
    public static Comprobante Emitir(Guid id, Pedido pedido, DatosDelAdquirente adquirente, EmisorEnElDocumento emisor, NumeroDelDocumento numero, CodigoDeVerificacion codigo, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(adquirente);
        ArgumentNullException.ThrowIfNull(numero);
        if (numero.Serie != SerieDeDocumento.DeComprobante(adquirente.Tipo))
        {
            throw new ArgumentException("La serie no corresponde al comprobante elegido.", nameof(numero));
        }

        var filas = new List<FilaDelDocumento>();
        foreach (var linea in pedido.Lineas)
        {
            filas.Add(new FilaDelDocumento(filas.Count + 1, linea.Id, linea.Isbn, linea.Titulo, linea.Cantidad, linea.PrecioUnitario, linea.Importe));
        }

        var envios = pedido.EnviosPorSucursal is { Count: > 0 } porSucursal
            ? porSucursal.Select(e => ($"Envío — sucursal {e.CodigoDeSucursal}", e.Importe))
            : pedido.CostoDeEnvio > 0 ? [("Envío", pedido.CostoDeEnvio)] : [];
        foreach (var (descripcion, importe) in envios)
        {
            filas.Add(new FilaDelDocumento(filas.Count + 1, null, null, descripcion, 1, importe, importe));
        }

        var direccion = adquirente.Tipo == TipoDeComprobante.Boleta && pedido.Tipo == TipoDeEntregaDelPedido.Domicilio ? pedido.Contacto?.Direccion : null;
        var comprobante = new Comprobante(
            id, pedido.Id, numero, ahora, codigo, emisor, adquirente, direccion, pedido.CuentaId.ToString("N")[..LargoDelCodigoDeCliente], filas);
        return comprobante.Importes.Total == pedido.Total
            ? comprobante
            : throw new InvalidOperationException("Las filas del comprobante no suman lo cobrado.");
    }

    /// <summary>El estado según lo que suman sus notas (CPB-20).</summary>
    public EstadoDelComprobante EstadoCon(decimal sumaDeSusNotas) =>
        sumaDeSusNotas > 0 && sumaDeSusNotas >= Importes.Total ? EstadoDelComprobante.Anulado : EstadoDelComprobante.Vigente;

    /// <summary>Los dos años calendario, en hora de Lima, desde la emisión (CPB-18).</summary>
    public bool EstaVencido(DateOnly hoyEnLima) => PoliticaDeRetencion.EstaVencida(EmitidoEn, hoyEnLima);

    /// <summary>
    /// La nota de un reembolso (CPB-19; plan §5): una fila por línea reembolsada, copiada del comprobante, y una «Envío» si lo hay. La cantidad es el importe entre el precio unitario si es exacto y, si no, 1 con el importe como precio. Copia el adquirente que el
    /// comprobante conserve; si ya se anonimizó, la nota nace sin él. Las notas nunca suman más que el comprobante.
    /// </summary>
    public ResultadoDeEmitirNota EmitirNota(
        Guid id, decimal anuladoPorSusNotas, ReembolsoAAnular reembolso, EmisorEnElDocumento emisor, NumeroDelDocumento numero, CodigoDeVerificacion codigo, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(reembolso);
        ArgumentNullException.ThrowIfNull(numero);
        if (numero.Serie != SerieDeDocumento.DeNota(Tipo))
        {
            throw new ArgumentException("La serie no corresponde a la nota de este comprobante.", nameof(numero));
        }

        if (reembolso.PedidoId != PedidoId)
        {
            return ResultadoDeEmitirNota.Rechazada(RechazoDeNota.DeOtroPedido);
        }

        if (reembolso.Lineas.Count == 0 && reembolso.Envio == 0)
        {
            return ResultadoDeEmitirNota.Rechazada(RechazoDeNota.SinFilas);
        }

        var importes = reembolso.Lineas.Select(l => l.Importe).Append(reembolso.Envio).ToList();
        if (importes.Any(i => i < 0 || decimal.Round(i, 2) != i) || importes.Sum() != reembolso.Importe)
        {
            return ResultadoDeEmitirNota.Rechazada(RechazoDeNota.ImporteIncoherente);
        }

        var filas = new List<FilaDelDocumento>();
        foreach (var linea in reembolso.Lineas)
        {
            if (Filas.FirstOrDefault(f => f.LineaDePedidoId == linea.LineaDePedidoId) is not { } original)
            {
                return ResultadoDeEmitirNota.Rechazada(RechazoDeNota.LineaAjena);
            }

            var exacta = original.PrecioUnitario > 0 && linea.Importe > 0 && linea.Importe % original.PrecioUnitario == 0;
            filas.Add(original with
            {
                Cantidad = exacta ? (int)(linea.Importe / original.PrecioUnitario) : 1,
                PrecioUnitario = exacta ? original.PrecioUnitario : linea.Importe,
                Importe = linea.Importe,
            });
        }

        if (reembolso.Envio > 0)
        {
            var numeroDeFila = Filas.FirstOrDefault(f => f.LineaDePedidoId is null)?.Numero ?? Filas.Count + 1;
            filas.Add(new FilaDelDocumento(numeroDeFila, null, null, "Envío", 1, reembolso.Envio, reembolso.Envio));
        }

        if (anuladoPorSusNotas + reembolso.Importe > Importes.Total)
        {
            return ResultadoDeEmitirNota.Rechazada(RechazoDeNota.SuperaElComprobante);
        }

        return ResultadoDeEmitirNota.Con(new NotaDeAnulacion(this, id, reembolso.ReembolsoId, numero, ahora, codigo, emisor, filas));
    }
}

/// <summary>La nota de anulación de un reembolso (CPB-19): cita su comprobante y lleva solo lo reembolsado.</summary>
public sealed partial class NotaDeAnulacion : DocumentoEmitido
{
    internal NotaDeAnulacion(
        Comprobante comprobante,
        Guid id,
        Guid reembolsoId,
        NumeroDelDocumento numero,
        DateTimeOffset emitidoEn,
        CodigoDeVerificacion codigo,
        EmisorEnElDocumento emisor,
        IReadOnlyList<FilaDelDocumento> filas)
        : base(id, comprobante.PedidoId, numero, emitidoEn, codigo, emisor, comprobante.Adquirente, comprobante.DireccionDeEntrega, comprobante.CodigoDeCliente, filas)
    {
        ComprobanteId = comprobante.Id;
        ComprobanteCitado = comprobante.Numero;
        ReembolsoId = reembolsoId;
        AnonimizadoEn = comprobante.AnonimizadoEn is null ? null : emitidoEn;
    }

    public Guid ComprobanteId { get; }

    public NumeroDelDocumento ComprobanteCitado { get; }

    public Guid ReembolsoId { get; }
}

public sealed partial class Pedido
{
    /// <summary>
    /// La sucursal cuyo encargado puede ver los documentos del pedido (CPB-12): solo si <b>todas</b> sus líneas son impresos de recojo en ella. Nulo en un pedido a domicilio, digital o mixto.
    /// </summary>
    public string? SucursalQueRecogeTodo() =>
        Tipo == TipoDeEntregaDelPedido.Recojo && Lineas.All(l => !l.EsDigital) && Lineas.Select(SucursalDeLaLinea).Distinct().ToList() is [var unica] ? unica : null;
}
