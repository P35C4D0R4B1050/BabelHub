using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web;

// Los indicadores en pantalla y en archivo (ecommerce-indicadores). El caso de uso recibe el actor por IActorActual y comprueba rol y sucursal ANTES de llamar a nadie (un solo acceso denegado, KPI-02). Cada grupo falla por separado
// (KPI-12) y no trae cifras parciales. Ningún modelo lleva datos personales ni identifica un pedido (KPI-17). «SucursalDeLaPantalla» es el código de /sucursal/{codigo}/…; nulo en la pantalla de la administración central.

/// <summary>Los grupos de cifras que se pueden descargar, tal como llegan en la dirección.</summary>
public static class GruposDeCifras
{
    public const string Ventas = "ventas";
    public const string Pedidos = "pedidos";
    public const string Titulos = "titulos";
    public const string Stock = "stock";
    public const string Traslados = "traslados";
    public const string Reembolsos = "reembolsos";
}

/// <summary>El periodo y la sucursal tal como se pidieron: la validez la decide el caso de uso (KPI-22). Sin periodo son 30 días.</summary>
public sealed record ConsultaDeIndicadores(string? SucursalDeLaPantalla, string? Sucursal = null, string? Periodo = null);

public sealed record DescargaDeIndicadores(string? SucursalDeLaPantalla, string? Sucursal, string? Periodo, string? Grupo);

/// <summary>Un archivo CSV listo para entregar: su nombre seguro y su contenido.</summary>
public sealed record ArchivoDeIndicadores(string Nombre, ReadOnlyMemory<byte> Contenido)
{
    public override string ToString() => $"{nameof(ArchivoDeIndicadores)} {{ Nombre = {Nombre} }}";
}

/// <summary>Los días de calendario de Lima que abarcan las cifras, ambos incluidos.</summary>
public sealed record PeriodoEnPantalla(int Dias, DateOnly Desde, DateOnly Hasta);

public enum TipoDeFilaDeCifras
{
    Sucursal,
    Digitales,
    SinSucursal,
    Envio,
    SinPedido,
}

/// <summary>De quién son las cifras de una fila; <see cref="Sucursal"/> solo en las filas de sucursal.</summary>
public sealed record FilaDeCifras(TipoDeFilaDeCifras Tipo, SucursalEnPantalla? Sucursal = null);

public enum FormatoDeCifras
{
    Impreso,
    Digital,
}

public sealed record VentaEnPantalla(FilaDeCifras Fila, FormatoDeCifras Formato, int Unidades, decimal Importe);

public sealed record TotalPorFormato(FormatoDeCifras Formato, int Unidades, decimal Importe);

/// <summary>Las ventas brutas: las unidades son vendidas sin descontar devoluciones. Envío y totales por formato solo en la red (<see cref="Envio"/> nulo y sin formatos en una sucursal).</summary>
public sealed record VentasEnPantalla(IReadOnlyList<VentaEnPantalla> Filas, int Unidades, decimal Importe, decimal? Envio, IReadOnlyList<TotalPorFormato> PorFormato, bool SinMovimiento);

public sealed record PedidosEnEstadoEnPantalla(EstadoVisibleDelPedido Estado, int Pedidos);

public sealed record PedidosPorEstadoEnPantalla(IReadOnlyList<PedidosEnEstadoEnPantalla> Estados, int Total, bool SinMovimiento);

public sealed record TituloMasVendidoEnPantalla(int Puesto, string Titulo, int Unidades, decimal Importe);

public sealed record TitulosMasVendidosEnPantalla(IReadOnlyList<TituloMasVendidoEnPantalla> Titulos, bool SinMovimiento);

public sealed record StockDeSucursalEnPantalla(SucursalEnPantalla Sucursal, TotalesDeStock Stock);

/// <summary>El stock actual (no depende del periodo) de cada sucursal consultada y su total.</summary>
public sealed record StockEnCifras(IReadOnlyList<StockDeSucursalEnPantalla> Sucursales, TotalesDeStock Total);

public sealed record TrasladosEnEstadoEnPantalla(EstadoDeTrasladoDeGestion Estado, int Traslados);

public sealed record TrasladosDeSucursalEnCifras(SucursalEnPantalla Sucursal, EstadoDeTrasladoDeGestion Estado, int ComoOrigen, int ComoDestino);

public sealed record TrasladosEnCifras(IReadOnlyList<TrasladosEnEstadoEnPantalla> PorEstado, IReadOnlyList<TrasladosDeSucursalEnCifras> PorSucursal, bool SinMovimiento);

public sealed record ReembolsosDeUnaFila(FilaDeCifras Fila, int Reembolsos, decimal Importe);

/// <summary>Los reembolsos completados; el total cuenta cada uno una vez y, si <see cref="FilasPuedenRepetir"/>, los conteos por fila pueden repetirlo (KPI-24).</summary>
public sealed record ReembolsosEnCifras(IReadOnlyList<ReembolsosDeUnaFila> Filas, int Total, decimal Importe, bool FilasPuedenRepetir, bool SinMovimiento);

/// <summary>
/// La pantalla: sin <see cref="Sucursal"/> es la red. <see cref="Sucursales"/> son las que la administración central puede elegir (nulo para el encargado); <see cref="FaltanNombresOSucursales"/>, que la lista de sucursales no respondió y solo
/// aparecen, por código, las que tienen cifras (KPI-21).
/// </summary>
public sealed record IndicadoresEnPantalla(
    PeriodoEnPantalla Periodo,
    DateTimeOffset CalculadoEn,
    SucursalEnPantalla? Sucursal,
    IReadOnlyList<OpcionDeSucursal>? Sucursales,
    bool FaltanNombresOSucursales,
    BloqueDePantalla<VentasEnPantalla> Ventas,
    BloqueDePantalla<PedidosPorEstadoEnPantalla> Pedidos,
    BloqueDePantalla<TitulosMasVendidosEnPantalla> Titulos,
    BloqueDePantalla<StockEnCifras> Stock,
    BloqueDePantalla<TrasladosEnCifras> Traslados,
    BloqueDePantalla<ReembolsosEnCifras> Reembolsos);

/// <summary>Los indicadores: la administración central, de la red o de una sucursal; el encargado, solo de la suya (spec §5).</summary>
public interface IIndicadores
{
    Task<Resultado<IndicadoresEnPantalla>> Consultar(ConsultaDeIndicadores consulta, CancellationToken cancelacion = default);

    /// <summary>El archivo de un grupo, registrado en la auditoría antes de entregarlo (KPI-16); un grupo no disponible es un fallo y no un archivo (KPI-18).</summary>
    Task<Resultado<ArchivoDeIndicadores>> Descargar(DescargaDeIndicadores descarga, CancellationToken cancelacion = default);
}
