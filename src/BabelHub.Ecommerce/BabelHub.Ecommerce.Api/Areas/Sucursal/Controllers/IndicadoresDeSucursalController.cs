using BabelHub.Ecommerce.Api.Gestion;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Sucursal.Controllers;

/// <summary>
/// Los indicadores del encargado, solo de su sucursal (KPI-01, KPI-02): la ruta declara su sucursal, así que la política de acceso de la web compara la del actor antes de la acción; la Aplicación lo vuelve a comprobar.
/// </summary>
[Area("Sucursal")]
public sealed class IndicadoresDeSucursalController(IIndicadores indicadores, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeIndicadores(indicadores, pagina, errores)
{
    private const string Plantilla = "/sucursal/" + RestriccionDeCodigo + "/indicadores";

    [HttpGet(Plantilla)]
    [ParametroDeSucursal("codigo")]
    public Task<IActionResult> Index(string codigo, CancellationToken cancelacion) => Ver(codigo, Ruta(codigo), cancelacion);

    [HttpGet(Plantilla + "/descarga")]
    [ParametroDeSucursal("codigo")]
    public Task<IActionResult> Descarga(string codigo, CancellationToken cancelacion) => Descargar(codigo, Ruta(codigo), cancelacion);

    // Ante una consulta mal escrita, primero el alcance: la misma regla del resumen (solo el encargado, solo su sucursal).
    protected override Task<ErrorDeAplicacion?> AlcanceDeLaPantalla(CancellationToken cancelacion) => Alcance(PantallaDeGestion.Resumen, cancelacion);

    private static string Ruta(string codigo) => $"/sucursal/{Uri.EscapeDataString(codigo)}/indicadores";
}
