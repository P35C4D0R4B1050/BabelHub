using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>Los códigos del Inventario que las pantallas distinguen. La Aplicación no referencia <c>Shared</c> (regla 6): una prueba de arquitectura los compara con <c>CodigosDeErrorDelInventario</c>.</summary>
internal static class CodigosDelInventarioEnLaGestion
{
    public const string NoEncontrado = "INV-NO-ENCONTRADO";
    public const string ValidacionInvalida = "INV-VALIDACION-INVALIDA";
    public const string ServicioNoDisponible = "INV-SERVICIO-NO-DISPONIBLE";
    public const string StockInsuficiente = "INV-STOCK-INSUFICIENTE";
    public const string EdicionNoImpresa = "INV-EDICION-NO-IMPRESA";
    public const string IdempotenciaEnConflicto = "INV-IDEMPOTENCIA-EN-CONFLICTO";
    public const string IdempotenciaEnCurso = "INV-IDEMPOTENCIA-EN-CURSO";
    public const string FuenteDuplicada = "INV-FUENTE-DUPLICADA";
    public const string RutaInvalida = "INV-RUTA-INVALIDA";
    public const string ConteoMenorQueReservas = "INV-CONTEO-MENOR-QUE-RESERVAS";
    public const string SinCambios = "INV-SIN-CAMBIOS";
    public const string TrasladoEstadoInvalido = "INV-TRASLADO-ESTADO-INVALIDO";
    public const string TrasladoVinculadoNoSeRechaza = "INV-TRASLADO-VINCULADO-NO-SE-RECHAZA";
}

/// <summary>Cómo se cuenta en una pantalla que una escritura no se aplicó (PNL-11, PNL-16, PNL-29): el motivo, los campos y la espera; nunca el texto remoto ni cifras de stock.</summary>
internal static class RechazosDeLaGestion
{
    public static RechazoEnPantalla Invalido(params string[] campos) =>
        new(MotivoDeRechazoEnPantalla.DatoInvalido, [.. campos.Select(c => new ErrorDeCampo(c, ConstructorDeValidacion.Obligatorio))]);

    public static RechazoEnPantalla De(ResultadoDelInventario respuesta)
    {
        if (respuesta.Estado == EstadoDeLlamadaAlInventario.LimiteExcedido)
        {
            return new RechazoEnPantalla(MotivoDeRechazoEnPantalla.LimiteExcedido, [], respuesta.Limite?.EsperaEnSegundos);
        }

        var causa = respuesta.Codigo switch
        {
            CodigosDelInventarioEnLaGestion.NoEncontrado => MotivoDeRechazoEnPantalla.NoEncontrado,
            CodigosDelInventarioEnLaGestion.ValidacionInvalida => MotivoDeRechazoEnPantalla.DatoInvalido,
            CodigosDelInventarioEnLaGestion.ServicioNoDisponible => MotivoDeRechazoEnPantalla.ServicioNoDisponible,
            CodigosDelInventarioEnLaGestion.StockInsuficiente => MotivoDeRechazoEnPantalla.StockInsuficiente,
            CodigosDelInventarioEnLaGestion.EdicionNoImpresa => MotivoDeRechazoEnPantalla.EdicionNoImpresa,
            CodigosDelInventarioEnLaGestion.IdempotenciaEnConflicto => MotivoDeRechazoEnPantalla.EnvioEnConflicto,
            CodigosDelInventarioEnLaGestion.IdempotenciaEnCurso => MotivoDeRechazoEnPantalla.EnvioEnCurso,
            CodigosDelInventarioEnLaGestion.FuenteDuplicada => MotivoDeRechazoEnPantalla.SucursalDuplicada,
            CodigosDelInventarioEnLaGestion.RutaInvalida => MotivoDeRechazoEnPantalla.RutaInvalida,
            CodigosDelInventarioEnLaGestion.ConteoMenorQueReservas => MotivoDeRechazoEnPantalla.ConteoMenorQueReservas,
            CodigosDelInventarioEnLaGestion.SinCambios => MotivoDeRechazoEnPantalla.SinCambios,
            CodigosDelInventarioEnLaGestion.TrasladoEstadoInvalido => MotivoDeRechazoEnPantalla.EstadoDeTrasladoCambiado,
            CodigosDelInventarioEnLaGestion.TrasladoVinculadoNoSeRechaza => MotivoDeRechazoEnPantalla.TrasladoDePedidoNoSeDetiene,
            _ => MotivoDeRechazoEnPantalla.Otro,
        };
        return new RechazoEnPantalla(causa, respuesta.CamposInvalidos ?? []);
    }
}

internal static class TextoDeBusqueda
{
    public const int LargoMaximo = 100;

    /// <summary>Sin caracteres de control, recortado al largo que admite el catálogo y sin partir un par sustituto; <see langword="null"/> si no queda texto.</summary>
    public static string? Sanear(string? texto)
    {
        var limpio = new string([.. (texto ?? string.Empty).Select(c => char.IsControl(c) ? ' ' : c)]).Trim();
        if (limpio.Length > LargoMaximo)
        {
            limpio = limpio[..(char.IsHighSurrogate(limpio[LargoMaximo - 1]) ? LargoMaximo - 1 : LargoMaximo)].TrimEnd();
        }

        return limpio.Length == 0 ? null : limpio;
    }
}
