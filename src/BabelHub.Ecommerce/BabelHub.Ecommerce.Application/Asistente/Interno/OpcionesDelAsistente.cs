using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.Application.Asistente.Interno;

/// <summary>
/// Los valores ajustables del asistente (spec §5, D04, D08, D11): los arma la composición desde la configuración (<c>Asistente:*</c>). El modelo y la llave son del
/// adaptador del proveedor, no de aquí.
/// </summary>
internal sealed record OpcionesDelAsistente
{
    /// <summary>Falso apaga el asistente (ASI-25); rige al reiniciar.</summary>
    public bool Activo { get; init; } = true;

    public int MaximoDeConsultasSimultaneas { get; init; } = 5;

    public int MaximoDeConsultasPorCliente { get; init; } = 2;

    /// <summary>El plazo total de una consulta (D04); cada llamada al proveedor tiene además los 30 s de <c>ProveedorDeLlm</c>.</summary>
    public TimeSpan PlazoDeLaConsulta { get; init; } = TimeSpan.FromSeconds(45);

    /// <summary>Cada cuánto, a lo más, se refresca el catálogo compacto (ASI-23).</summary>
    public TimeSpan RefrescoDelCatalogo { get; init; } = TimeSpan.FromMinutes(10);

    public CostoDeConsulta TopeDiario { get; init; } = CostoDeConsulta.DeDolares(2m);

    /// <summary>Los precios por millón de tokens de D08 (página oficial del 2026-12-08), que la persona contrasta antes de activar (D12).</summary>
    public PreciosDelModelo Precios { get; init; } = new(Entrada: 0.10m, EscrituraDeCache: 0.125m, LecturaDeCache: 0.01m, Salida: 0.50m);

    public int MaximoDeTokensDeSalida { get; init; } = 1024;
}

/// <summary>Los motivos de alerta técnica del asistente, del catálogo cerrado de Auditoría (D06 de <c>transversal-auditoria</c>).</summary>
internal static class MotivosDeAlertaDelAsistente
{
    /// <summary>El gasto del día alcanzó el tope (ASI-24, D08): una por día.</summary>
    public const string TopeDeGastoAlcanzado = "asistente-tope-de-gasto-alcanzado";

    /// <summary>El catálogo compacto pasó su tope y se recortó (D02).</summary>
    public const string CatalogoRecortado = "asistente-catalogo-recortado";
}
