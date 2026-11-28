using BabelHub.Ecommerce.Api.Gestion;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Admin.Controllers;

/// <summary>Los indicadores de la red o de una sucursal para la administración central (KPI-01). Quién puede verlos lo decide la Aplicación.</summary>
[Area("Admin")]
public sealed class IndicadoresDeAdministracionController(IIndicadores indicadores, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeIndicadores(indicadores, pagina, errores)
{
    private const string Ruta = "/administracion/indicadores";

    [HttpGet(Ruta)]
    public Task<IActionResult> Index(CancellationToken cancelacion) => Ver(null, Ruta, cancelacion);

    [HttpGet(Ruta + "/descarga")]
    public Task<IActionResult> Descarga(CancellationToken cancelacion) => Descargar(null, Ruta, cancelacion);
}
