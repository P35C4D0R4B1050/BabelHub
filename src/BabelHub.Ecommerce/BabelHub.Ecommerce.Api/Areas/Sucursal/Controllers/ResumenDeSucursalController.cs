using BabelHub.Ecommerce.Api.Gestion;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Sucursal.Controllers;

public sealed class ResumenDeSucursalVista : ModeloBaseDePagina
{
    public required ResumenDeSucursalEnPantalla Datos { get; init; }

    /// <summary>La raíz de las pantallas de la sucursal que se mira.</summary>
    public string Raiz => $"/sucursal/{Uri.EscapeDataString(Datos.Sucursal.Codigo)}";
}

/// <summary><c>GET /sucursal/{codigo}</c>: el resumen y las alertas de la sucursal (PNL-04, PNL-06, PNL-27). Quién puede verlo lo decide la Aplicación.</summary>
[Area("Sucursal")]
public sealed class ResumenDeSucursalController(IResumenDeSucursal resumen, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeGestion(pagina, errores)
{
    [HttpGet("/sucursal/" + RestriccionDeCodigo)]
    public async Task<IActionResult> Index(string codigo, CancellationToken cancelacion)
    {
        var ruta = $"/sucursal/{Uri.EscapeDataString(codigo)}";
        if (!LaConsultaSoloTrae())
        {
            return await DatoInvalido("consulta", ruta, cancelacion);
        }

        var resultado = await resumen.Consultar(codigo, cancelacion);
        return resultado.EsExito
            ? await Pantalla("~/Areas/Sucursal/Views/ResumenDeSucursal/Index.cshtml", new ResumenDeSucursalVista { Datos = resultado.Valor }, "Resumen de la sucursal", cancelacion)
            : await Falla(resultado.Error!, ruta, cancelacion);
    }

    protected override Task<ErrorDeAplicacion?> AlcanceDeLaPantalla(CancellationToken cancelacion) => Alcance(PantallaDeGestion.Resumen, cancelacion);
}
