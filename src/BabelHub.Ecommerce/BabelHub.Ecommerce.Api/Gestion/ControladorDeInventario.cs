using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Gestion;

public sealed class InventarioVista : ModeloBaseDePagina
{
    public required InventarioEnPantalla Datos { get; init; }

    /// <summary>La raíz de las pantallas de la sucursal que se mira, en la sucursal o en la administración (D07).</summary>
    public required string Raiz { get; init; }

    public required BuscadorVista Buscador { get; init; }
}

/// <summary>El inventario de una sucursal con búsqueda, filtro por estado y páginas (PNL-07, PNL-08): la misma pantalla para su encargado y para la administración central.</summary>
public abstract class ControladorDeInventario(IInventarioEnPantalla inventario, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeGestion(pagina, errores)
{
    private const string Titulo = "Inventario";

    protected async Task<IActionResult> Inventario(string codigo, string raiz, CancellationToken cancelacion)
    {
        var ruta = raiz + "/inventario";
        if (!LaConsultaSoloTrae("q", "estado", "pagina"))
        {
            return await DatoInvalido("consulta", ruta, cancelacion);
        }

        var texto = Request.Query["q"].ToString().Trim() is { Length: > 0 } escrito ? escrito : null;
        var filtro = Request.Query["estado"].ToString();
        if (!EtiquetasDeGestion.Leer(EtiquetasDeGestion.Stock, filtro, out var estado))
        {
            return await BusquedaRechazada(Buscador(ruta, codigo, null, null), RechazoDeBusquedaEnPantalla.FiltroDesconocido, Titulo, cancelacion);
        }

        if (NumeroDePagina(Request.Query["pagina"]) is not { } numero)
        {
            return await DatoInvalido("pagina", ruta, cancelacion);
        }

        var resultado = await inventario.Consultar(new ConsultaDeInventarioEnPantalla(codigo, texto, estado, numero), cancelacion);
        if (!resultado.EsExito)
        {
            return RechazoDeBusquedaEnPantalla.Mensaje(resultado.Error!) is { } mensaje
                ? await BusquedaRechazada(Buscador(ruta, codigo, null, null), mensaje, Titulo, cancelacion)
                : await Falla(resultado.Error!, ruta, cancelacion);
        }

        var vista = new InventarioVista { Datos = resultado.Valor, Raiz = raiz, Buscador = Buscador(ruta, codigo, texto, estado is null ? null : filtro) };
        return await Pantalla("~/Views/Gestion/Inventario.cshtml", vista, Titulo, cancelacion);
    }

    private static BuscadorVista Buscador(string ruta, string codigo, string? texto, string? estado) => new(
        ruta,
        "Buscar en el inventario",
        new CampoDeBusquedaEnPantalla("Buscar por título, autor o ISBN", texto, BuscadorVista.SugerenciasDe(ClavesDeListas.InventarioDeSucursal, codigo)),
        [new FiltroDeLista("estado", "Estado del stock", estado, [.. EtiquetasDeGestion.Stock.Select(e => new OpcionDeFiltro(e.Clave, e.Texto))])]);
}
