using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Gestion;

public sealed class InventarioVista : ModeloBaseDePagina
{
    public required InventarioEnPantalla Datos { get; init; }

    /// <summary>La raíz de las pantallas de la sucursal que se mira, en la sucursal o en la administración (D07).</summary>
    public required string Raiz { get; init; }

    public string? Texto { get; init; }

    public string? Filtro { get; init; }
}

/// <summary>El inventario de una sucursal con búsqueda, filtro por estado y páginas (PNL-07, PNL-08): la misma pantalla para su encargado y para la administración central.</summary>
public abstract class ControladorDeInventario(IInventarioEnPantalla inventario, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeGestion(pagina, errores)
{
    private const int TextoMaximo = 100;

    protected async Task<IActionResult> Inventario(string codigo, string raiz, CancellationToken cancelacion)
    {
        var ruta = raiz + "/inventario";
        if (!LaConsultaSoloTrae("q", "estado", "pagina"))
        {
            return await DatoInvalido("consulta", ruta, cancelacion);
        }

        var texto = Request.Query["q"].ToString().Trim();
        if (texto.Length > TextoMaximo)
        {
            return await DatoInvalido("q", ruta, cancelacion);
        }

        var filtro = Request.Query["estado"].ToString();
        if (!EtiquetasDeGestion.Leer(EtiquetasDeGestion.Stock, filtro, out var estado))
        {
            return await DatoInvalido("estado", ruta, cancelacion);
        }

        if (NumeroDePagina(Request.Query["pagina"]) is not { } numero)
        {
            return await DatoInvalido("pagina", ruta, cancelacion);
        }

        var resultado = await inventario.Consultar(new ConsultaDeInventarioEnPantalla(codigo, texto.Length == 0 ? null : texto, estado, numero), cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, ruta, cancelacion);
        }

        var vista = new InventarioVista { Datos = resultado.Valor, Raiz = raiz, Texto = texto.Length == 0 ? null : texto, Filtro = estado is null ? null : filtro };
        return await Pantalla("~/Views/Gestion/Inventario.cshtml", vista, "Inventario", cancelacion);
    }
}
