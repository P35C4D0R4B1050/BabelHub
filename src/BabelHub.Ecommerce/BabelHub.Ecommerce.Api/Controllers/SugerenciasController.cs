using System.Globalization;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Controllers;

/// <summary>
/// <c>GET /sugerencias?lista=&amp;q=</c> (<c>web-busqueda-en-listas</c> T16; BUS-07, BUS-10, BUS-22, BUS-26): las sugerencias de una lista para el guion del buscador, en los dos hosts. Es una consulta automática (no renueva la sesión ni
/// borra su cookie vencida) con su propio límite, no el general, que el pipeline reserva antes de llegar aquí. El acceso a la lista y lo que se sugiere son de la Aplicación; aquí se rechaza un parámetro de más, se traduce el resultado y se prohíbe la caché.
/// </summary>
public sealed class SugerenciasController(ISugerenciasDeBusqueda sugerencias, OpcionesDeErrores errores) : Controller
{
    public const string Ruta = "/sugerencias";

    private static readonly string[] Admitidos = ["lista", "q", "sucursal", "cuenta"];

    [HttpGet(Ruta)]
    [ConsultaAutomatica]
    [ConservaLaSesionVencida]
    public async Task<IActionResult> Listar(CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var consulta = Request.Query;
        Guid? cuenta = null;
        if (consulta.Any(p => !Admitidos.Contains(p.Key, StringComparer.Ordinal) || p.Value.Count != 1)
            || (consulta.ContainsKey("cuenta") && !TryCuenta(consulta["cuenta"].ToString(), out cuenta)))
        {
            return await Problema(RechazosDeBusqueda.Campo("consulta", ConstructorDeValidacion.FormatoInvalido));
        }

        var resultado = await sugerencias.Sugerir(
            new ConsultaDeSugerencias(
                consulta["lista"].ToString(),
                consulta["q"].ToString(),
                consulta.ContainsKey("sucursal") ? consulta["sucursal"].ToString() : null,
                cuenta),
            cancelacion);
        return resultado.EsExito
            ? Json(new RespuestaDeSugerencias([.. resultado.Valor.Select(s => new SugerenciaEnRespuesta(s.Texto))]))
            : await Problema(resultado.Error!);
    }

    private static bool TryCuenta(string texto, out Guid? cuenta)
    {
        var valida = Guid.TryParseExact(texto, "D", out var id);
        cuenta = valida ? id : null;
        return valida;
    }

    /// <summary>El rechazo de una sugerencia, sin caché y con la espera si es el límite: lo usan la acción y el cupo del pipeline.</summary>
    internal static Task EscribirRechazo(HttpContext contexto, OpcionesDeErrores errores, ErrorDeAplicacion error)
    {
        // La respuesta del problema se escribe de cero: sus cabeceras van aquí.
        var cabeceras = new Dictionary<string, string> { ["Cache-Control"] = "no-store" };
        if (error.Errores.FirstOrDefault(e => e.Campo == RechazosDeBusqueda.CampoDeEspera) is { } espera)
        {
            cabeceras["Retry-After"] = int.Parse(espera.Clave, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
        }

        return ProblemasHttp.Escribir(contexto, ProblemasHttp.Crear(contexto, errores, error), cabeceras);
    }

    private async Task<IActionResult> Problema(ErrorDeAplicacion error)
    {
        await EscribirRechazo(HttpContext, errores, error);
        return new EmptyResult();
    }

    /// <summary>Lo que lee el guion: solo el texto de cada sugerencia, en el orden en que se muestran.</summary>
    public sealed record RespuestaDeSugerencias(IReadOnlyList<SugerenciaEnRespuesta> Sugerencias);

    public sealed record SugerenciaEnRespuesta(string Texto);
}
