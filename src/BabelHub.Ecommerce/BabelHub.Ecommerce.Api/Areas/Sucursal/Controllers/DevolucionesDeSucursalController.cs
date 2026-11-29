using BabelHub.Ecommerce.Api.Devoluciones;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Application.Devoluciones;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Sucursal.Controllers;

/// <summary>
/// Las devoluciones de impresos de la sucursal receptora (T24, T27; DEV-07, DEV-13, DEV-28; AC-DEV-12, AC-DEV-30): <c>GET /sucursal/{codigo}/devoluciones</c> (lista), el detalle y los <c>POST</c> <c>…/{id}/aprobar</c>, <c>…/rechazar</c> y <c>…/recibir</c>.
/// <b>Presentación pura</b>: el código de la ruta se declara con <c>[ParametroDeSucursal]</c> y lo compara la Aplicación con la sucursal del actor (otra sucursal, sin sucursal resoluble o un rol que no es el del encargado responden <b>igual</b>); un encargado
/// nunca ve un reporte ni un libro digital. Rechaza un cuerpo con campos que no declara y no admite adjuntos. Llama a <see cref="IGestionDeDevoluciones"/>. Tras operar responde <c>303</c> al detalle; con el Inventario caído la recepción no pasa a recibida y se pinta el
/// error reintentable. Cada respuesta es <c>no-store</c>.
/// </summary>
[Area("Sucursal")]
[RequestSizeLimit(4096)]
public sealed class DevolucionesDeSucursalController(IGestionDeDevoluciones gestion, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeDevoluciones(pagina, errores, AreaDeLaPagina.Sucursal)
{
    private const string Plantilla = "/sucursal/{codigo:minlength(1):maxlength(40)}/devoluciones";

    /// <summary>El código de la ruta que no tiene la forma de un código de sucursal se rechaza antes de reflejarlo en un enlace; el alcance real lo comprueba la Aplicación con la sucursal del actor y la de la devolución.</summary>
    private static bool CodigoInvalido(string codigo) => IdentificadorDeSucursal.DesdeCodigo(codigo) is null;

    private static string Lista(string codigo) => $"/sucursal/{codigo}/devoluciones";

    private const string Titulo = "Devoluciones de impresos";

    private static BuscadorVista BuscadorDeLaSucursal(string codigo, string? texto, string? tipo) =>
        BuscadorDeDevoluciones(Lista(codigo), ClavesDeListas.DevolucionesDeLaSucursal, texto, tipo, codigo);

    /// <summary>
    /// Una consulta que no se busca (BUS-15), pero antes la Aplicación comprueba el acceso a la lista de <paramref name="sucursal"/> (BUS-19, BUS-24): pedir lo ajeno con un dato mal escrito sigue siendo un acceso denegado. La comprobación va con un tipo
    /// que no existe, que la Aplicación rechaza después de autorizar y sin leer ninguna devolución.
    /// </summary>
    private async Task<IActionResult> SinBuscar(string sucursal, ErrorDeAplicacion invalido, BuscadorVista buscador, CancellationToken cancelacion)
    {
        var comprobacion = await gestion.ListarDeLaSucursal(sucursal, new ListarDevolucionesEntrada(Tipo: (TipoDeLaDevolucion)(-1)), cancelacion);
        return !comprobacion.EsExito && comprobacion.Error!.Categoria != CategoriaDeError.Validacion
            ? await Falla(comprobacion.Error, buscador.Ruta, cancelacion)
            : await BusquedaRechazada(invalido, buscador, Titulo, cancelacion);
    }

    [HttpGet(Plantilla)]
    [ParametroDeSucursal("codigo")]
    public async Task<IActionResult> ListaDeLaSucursal(string codigo, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var lista = Lista(codigo);
        var vacio = BuscadorDeLaSucursal(codigo, null, null);
        // «sucursal» no es un filtro de esta lista: nombrar otra se pregunta a la Aplicación con ella, para que la rechace y la anote (BUS-24).
        var forzada = Request.Query["sucursal"].ToString() is { Length: > 0 } otra && otra != codigo ? otra : null;
        var (invalida, numero, hecho) = await LeerLaConsulta(Request, ["q", "tipo", "pagina", "hecho", "sucursal"]);
        if (invalida is not null)
        {
            return await SinBuscar(forzada ?? codigo, invalida, vacio, cancelacion);
        }

        if (forzada is not null)
        {
            return await SinBuscar(forzada, Invalido("consulta"), vacio, cancelacion);
        }

        var clave = Request.Query["tipo"].ToString() is { Length: > 0 } pedido ? pedido : null;
        var tipo = clave is null ? null : TipoDelFiltro(clave);
        if (clave is not null && tipo is null)
        {
            return await SinBuscar(codigo, Invalido("tipo"), vacio, cancelacion);
        }

        var texto = Request.Query["q"].ToString().Trim() is { Length: > 0 } escrito ? escrito : null;
        var resultado = await gestion.ListarDeLaSucursal(codigo, new ListarDevolucionesEntrada(numero, TamanoDePagina, texto, tipo), cancelacion);
        if (!resultado.EsExito)
        {
            return await BusquedaRechazada(resultado.Error!, vacio, Titulo, cancelacion);
        }

        var vista = await ComoLista(
            resultado.Valor,
            Titulo,
            "Los libros impresos que los clientes devuelven a esta sucursal. Aprueba o rechaza cada solicitud y confirma la recepción cuando el libro llegue.",
            lista,
            lista,
            hecho,
            "Las devoluciones de impresos de esta sucursal aparecerán aquí.",
            cancelacion,
            BuscadorDeLaSucursal(codigo, texto, clave));
        return View("~/Areas/Tienda/Views/Devoluciones/Lista.cshtml", vista);
    }

    [HttpGet(Plantilla + "/{devolucionId:guid}")]
    [ParametroDeSucursal("codigo")]
    public async Task<IActionResult> Detalle(string codigo, Guid devolucionId, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var lista = Lista(codigo);
        if (CodigoInvalido(codigo))
        {
            return await Falla(Invalido("codigo"), "/", cancelacion);
        }

        var (invalida, _, hecho) = await LeerLaConsulta(Request, ["hecho"]);
        if (invalida is not null)
        {
            return await Falla(invalida, lista, cancelacion);
        }

        var resultado = await gestion.Obtener(devolucionId, cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, lista, cancelacion);
        }

        var vista = await Pagina.Completar(new DetalleDeDevolucionVista(), "Devolución", AreaDeLaPagina.Sucursal, cancelacion);
        var devolucion = APantalla(resultado.Valor, lista);
        vista.Devolucion = devolucion;
        vista.RutaDeLaLista = lista;
        vista.Aviso = Aviso(hecho);
        vista.Acciones = [.. AccionesDeLaSucursal(resultado.Valor, devolucion.Ruta)];
        return View("~/Areas/Tienda/Views/Devoluciones/Detalle.cshtml", vista);
    }

    [HttpPost(Plantilla + "/{devolucionId:guid}/aprobar")]
    [ParametroDeSucursal("codigo")]
    public Task<IActionResult> Aprobar(string codigo, Guid devolucionId, CancellationToken cancelacion) =>
        Operar(codigo, devolucionId, "aprobada", c => gestion.Aprobar(devolucionId, c), cancelacion);

    [HttpPost(Plantilla + "/{devolucionId:guid}/rechazar")]
    [ParametroDeSucursal("codigo")]
    public Task<IActionResult> Rechazar(string codigo, Guid devolucionId, CancellationToken cancelacion) =>
        Operar(codigo, devolucionId, "rechazada", c => gestion.Rechazar(devolucionId, c), cancelacion);

    [HttpPost(Plantilla + "/{devolucionId:guid}/recibir")]
    [ParametroDeSucursal("codigo")]
    public Task<IActionResult> ConfirmarRecepcion(string codigo, Guid devolucionId, CancellationToken cancelacion) =>
        Operar(codigo, devolucionId, "recibida", c => gestion.ConfirmarRecepcion(devolucionId, c), cancelacion);

    private async Task<IActionResult> Operar(string codigo, Guid devolucionId, string aviso, Func<CancellationToken, Task<Resultado<DevolucionVista>>> ejecutar, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var ruta = $"{Lista(codigo)}/{devolucionId:D}";
        if (CodigoInvalido(codigo))
        {
            return await Falla(Invalido("codigo"), "/", cancelacion);
        }

        var (_, error) = await LeerFormulario(_ => false);
        if (error is not null)
        {
            return await Falla(error, ruta, cancelacion);
        }

        var resultado = await ejecutar(cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, ruta, cancelacion);
        }

        return Redirigir($"{ruta}?hecho={aviso}");
    }

    private static IEnumerable<AccionDeDevolucionVista> AccionesDeLaSucursal(DevolucionVista devolucion, string ruta)
    {
        if (devolucion.Lineas.Any(l => l.Estado == EstadoDeLaLineaDeDevolucion.Solicitada))
        {
            yield return new AccionDeDevolucionVista("Aprobar", ruta + "/aprobar", "exito", true);
            yield return new AccionDeDevolucionVista("Rechazar", ruta + "/rechazar", "candado", false);
        }

        if (devolucion.Lineas.Any(l => l.Estado == EstadoDeLaLineaDeDevolucion.Aprobada))
        {
            yield return new AccionDeDevolucionVista("Confirmar recepción", ruta + "/recibir", "sucursal", true);
        }
    }
}
