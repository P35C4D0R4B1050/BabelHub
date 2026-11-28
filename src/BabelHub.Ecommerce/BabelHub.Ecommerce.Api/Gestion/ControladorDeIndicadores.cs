using System.Globalization;
using BabelHub.Ecommerce.Api.Controllers;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Estados;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Gestion;

/// <summary>El título de un grupo de cifras y su descarga; sin ella, el grupo no está disponible.</summary>
public sealed record CabeceraDeGrupo(string Grupo, string Titulo, string? Descarga);

public sealed class IndicadoresVista : ModeloBaseDePagina
{
    public required IndicadoresEnPantalla Datos { get; init; }

    /// <summary>La ruta de la pantalla (<c>…/indicadores</c>); las descargas cuelgan de ella.</summary>
    public required string Ruta { get; init; }

    /// <summary>La pantalla de la administración central, que elige sucursal.</summary>
    public bool EligeSucursal { get; init; }

    public string RutaDeDescarga(string grupo)
    {
        var consulta = $"?grupo={grupo}&periodo={Datos.Periodo.Dias.ToString(CultureInfo.InvariantCulture)}";
        return Ruta + "/descarga" + consulta + (EligeSucursal && Datos.Sucursal is { } s ? "&sucursal=" + Uri.EscapeDataString(s.Codigo) : string.Empty);
    }
}

/// <summary>
/// Los indicadores y su descarga (KPI-01, KPI-14, KPI-17, KPI-18, KPI-22), para la administración central y para el encargado. <b>Presentación pura</b>: la validez del periodo, la sucursal y el grupo, el alcance, el plazo y la auditoría son de la
/// Aplicación; aquí se rechaza un parámetro que la ruta no declara y se entrega el archivo sin caché.
/// </summary>
public abstract class ControladorDeIndicadores(IIndicadores indicadores, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeGestion(pagina, errores)
{
    private const string Titulo = "Indicadores";

    protected async Task<IActionResult> Ver(string? sucursalDeLaPantalla, string ruta, CancellationToken cancelacion)
    {
        if (!LaConsultaSoloTrae(sucursalDeLaPantalla is null ? ["periodo", "sucursal"] : ["periodo"]))
        {
            return await DatoInvalido("consulta", ruta, cancelacion);
        }

        var resultado = await indicadores.Consultar(new ConsultaDeIndicadores(sucursalDeLaPantalla, Parametro("sucursal"), Parametro("periodo")), cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, ruta, cancelacion);
        }

        var vista = new IndicadoresVista { Datos = resultado.Valor, Ruta = ruta, EligeSucursal = sucursalDeLaPantalla is null };
        return await Pantalla("~/Views/Gestion/Indicadores.cshtml", vista, Titulo, cancelacion);
    }

    protected async Task<IActionResult> Descargar(string? sucursalDeLaPantalla, string ruta, CancellationToken cancelacion)
    {
        // Una descarga que el navegador declara iniciada desde otro sitio no se calcula ni se registra como descarga (plan §6).
        if (string.Equals(Request.Headers["Sec-Fetch-Site"], "cross-site", StringComparison.OrdinalIgnoreCase))
        {
            return await SinPermisoDeGestion.Pantalla(HttpContext, StatusCodes.Status403Forbidden);
        }

        if (!LaConsultaSoloTrae(sucursalDeLaPantalla is null ? ["grupo", "periodo", "sucursal"] : ["grupo", "periodo"]))
        {
            return await DatoInvalido("consulta", ruta, cancelacion);
        }

        var resultado = await indicadores.Descargar(new DescargaDeIndicadores(sucursalDeLaPantalla, Parametro("sucursal"), Parametro("periodo"), Parametro("grupo")), cancelacion);
        if (!resultado.EsExito)
        {
            return await SinArchivo(resultado.Error!, ruta, cancelacion);
        }

        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(resultado.Valor.Contenido.ToArray(), "text/csv; charset=utf-8", resultado.Valor.Nombre);
    }

    // Un parámetro vacío (el «Toda la red» del formulario) es no pedido.
    private string? Parametro(string nombre) => Request.Query[nombre].ToString() is { Length: > 0 } valor ? valor : null;

    private async Task<IActionResult> SinArchivo(ErrorDeAplicacion error, string ruta, CancellationToken cancelacion)
    {
        if (error.Categoria is not (CategoriaDeError.NoDisponible or CategoriaDeError.Limite))
        {
            return await Falla(error, ruta, cancelacion);
        }

        var limitada = error.Categoria == CategoriaDeError.Limite;
        var espera = error.Errores.FirstOrDefault(e => e.Campo == "esperaEnSegundos") is { } campo && int.TryParse(campo.Clave, NumberStyles.None, CultureInfo.InvariantCulture, out var s) ? s : (int?)null;
        if (limitada && espera is { } segundos)
        {
            Response.Headers.RetryAfter = segundos.ToString(CultureInfo.InvariantCulture);
        }

        var estado = limitada
            ? new EstadoVista
            {
                Estado = EstadoDePantalla.Error,
                Titulo = "Demasiadas solicitudes",
                Mensaje = $"No se generó ningún archivo. Vuelve a intentarlo {(espera is { } e ? $"en {e.ToString(CultureInfo.InvariantCulture)} segundos" : "en unos minutos")}.",
                RutaDeReintento = ruta,
            }
            : EstadoVista.ServicioNoDisponible("Esas cifras no están disponibles ahora y no se generó ningún archivo.", ruta);
        return await Pantalla(
            "~/Views/Estados/Pantalla.cshtml",
            new PantallaDeEstadoVista { Estado = estado },
            estado.Titulo,
            cancelacion,
            limitada ? StatusCodes.Status429TooManyRequests : StatusCodes.Status503ServiceUnavailable);
    }
}
