using BabelHub.Ecommerce.Api.Devoluciones;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Application.Devoluciones;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Admin.Controllers;

/// <summary>
/// Las devoluciones de la administración central (T24, T28; DEV-13, DEV-14, DEV-20, DEV-24, DEV-28; AC-DEV-20, AC-DEV-23, AC-DEV-24): <c>GET /administracion/devoluciones</c> (todas, con filtro por tipo y página), <c>…/reportes</c>, el detalle y los <c>POST</c>
/// <c>…/{id}/aprobar</c>, <c>…/rechazar</c>, <c>…/recibir</c>, <c>…/aprobar-reporte</c> y <c>…/rechazar-reporte</c>. <b>Presentación pura</b>: quién puede (solo la administración central; un encargado no ve los reportes) lo decide la Aplicación con el actor verificado. Rechaza un cuerpo con campos
/// que no declara y no admite adjuntos. Llama a <see cref="IGestionDeDevoluciones"/>. Un fallo se pinta en pantalla para un navegador y sale como <c>application/problem+json</c> para quien no pide HTML. Cada respuesta es <c>no-store</c>.
/// </summary>
[Area("Admin")]
[RequestSizeLimit(4096)]
public sealed class AdministracionDeDevolucionesController(IGestionDeDevoluciones gestion, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDeDevoluciones(pagina, errores, AreaDeLaPagina.Admin)
{
    private const string RutaDeLaLista = "/administracion/devoluciones";

    private const string RutaDeLosReportes = RutaDeLaLista + "/reportes";

    private const string Titulo = "Devoluciones";

    private const string TituloDeLosReportes = "Reportes de archivos defectuosos";

    private static BuscadorVista BuscadorDeTodas(string? texto, string? tipo) =>
        BuscadorDeDevoluciones(RutaDeLaLista, ClavesDeListas.DevolucionesYReportes, texto, tipo);

    /// <summary>Los reportes son siempre de libros digitales: se buscan por número o título, sin filtro por tipo.</summary>
    private static BuscadorVista BuscadorDeReportes(string? texto) =>
        BuscadorDeDevoluciones(RutaDeLosReportes, ClavesDeListas.DevolucionesYReportes, texto, null) with { Nombre = "Buscar en los reportes", Filtros = [] };

    [HttpGet(RutaDeLaLista)]
    public async Task<IActionResult> Lista(CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var (invalida, numero, hecho) = await LeerLaConsulta(Request, ["q", "tipo", "pagina", "hecho"]);
        if (invalida is not null)
        {
            return await Falla(invalida, RutaDeLaLista, cancelacion);
        }

        var clave = Request.Query["tipo"].ToString() is { Length: > 0 } pedido ? pedido : null;
        var tipo = clave is null ? null : TipoDelFiltro(clave);
        if (clave is not null && tipo is null)
        {
            // El área de la administración ya comprobó el rol: solo queda explicar el filtro, sin buscar (BUS-15).
            return await BusquedaRechazada(Invalido("tipo"), BuscadorDeTodas(null, null), Titulo, cancelacion);
        }

        var texto = TextoEscrito();
        return await Listar(new ListarDevolucionesDeLaAdministracionEntrada(tipo, false, numero, TamanoDePagina, texto), Titulo, BuscadorDeTodas(texto, clave), BuscadorDeTodas(null, null), hecho, cancelacion);
    }

    [HttpGet(RutaDeLosReportes)]
    public async Task<IActionResult> Reportes(CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var (invalida, numero, hecho) = await LeerLaConsulta(Request, ["q", "pagina", "hecho"]);
        if (invalida is not null)
        {
            return await Falla(invalida, RutaDeLosReportes, cancelacion);
        }

        var texto = TextoEscrito();
        return await Listar(new ListarDevolucionesDeLaAdministracionEntrada(TipoDeLaDevolucion.Digital, true, numero, TamanoDePagina, texto), TituloDeLosReportes, BuscadorDeReportes(texto), BuscadorDeReportes(null), hecho, cancelacion);
    }

    private string? TextoEscrito() => Request.Query["q"].ToString().Trim() is { Length: > 0 } escrito ? escrito : null;

    [HttpGet(RutaDeLaLista + "/{devolucionId:guid}")]
    public async Task<IActionResult> Detalle(Guid devolucionId, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var ruta = $"{RutaDeLaLista}/{devolucionId:D}";
        var (invalida, _, hecho) = await LeerLaConsulta(Request, ["hecho"]);
        if (invalida is not null)
        {
            return await Falla(invalida, RutaDeLaLista, cancelacion);
        }

        var resultado = await gestion.Obtener(devolucionId, cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, RutaDeLaLista, cancelacion);
        }

        var vista = await Pagina.Completar(new DetalleDeDevolucionVista(), "Devolución", AreaDeLaPagina.Admin, cancelacion);
        vista.Devolucion = APantalla(resultado.Valor, RutaDeLaLista);
        vista.RutaDeLaLista = RutaDeLaLista;
        vista.Aviso = Aviso(hecho);
        vista.Acciones = [.. Acciones(resultado.Valor, ruta)];
        return View("~/Areas/Tienda/Views/Devoluciones/Detalle.cshtml", vista);
    }

    [HttpPost(RutaDeLaLista + "/{devolucionId:guid}/aprobar")]
    public Task<IActionResult> Aprobar(Guid devolucionId, CancellationToken cancelacion) => Operar(devolucionId, "aprobada", c => gestion.Aprobar(devolucionId, c), cancelacion);

    [HttpPost(RutaDeLaLista + "/{devolucionId:guid}/rechazar")]
    public Task<IActionResult> Rechazar(Guid devolucionId, CancellationToken cancelacion) => Operar(devolucionId, "rechazada", c => gestion.Rechazar(devolucionId, c), cancelacion);

    [HttpPost(RutaDeLaLista + "/{devolucionId:guid}/recibir")]
    public Task<IActionResult> ConfirmarRecepcion(Guid devolucionId, CancellationToken cancelacion) => Operar(devolucionId, "recibida", c => gestion.ConfirmarRecepcion(devolucionId, c), cancelacion);

    [HttpPost(RutaDeLaLista + "/{devolucionId:guid}/aprobar-reporte")]
    public Task<IActionResult> AprobarReporte(Guid devolucionId, CancellationToken cancelacion) => Operar(devolucionId, "reporte-aprobado", c => gestion.AprobarReporte(devolucionId, c), cancelacion);

    [HttpPost(RutaDeLaLista + "/{devolucionId:guid}/rechazar-reporte")]
    public Task<IActionResult> RechazarReporte(Guid devolucionId, CancellationToken cancelacion) => Operar(devolucionId, "reporte-rechazado", c => gestion.RechazarReporte(devolucionId, c), cancelacion);

    private async Task<IActionResult> Listar(ListarDevolucionesDeLaAdministracionEntrada entrada, string titulo, BuscadorVista buscador, BuscadorVista sinValores, string? hecho, CancellationToken cancelacion)
    {
        var ruta = buscador.Ruta;
        var resultado = await gestion.ListarDeLaAdministracion(entrada, cancelacion);
        if (!resultado.EsExito)
        {
            return await BusquedaRechazada(resultado.Error!, sinValores, titulo, cancelacion);
        }

        var vista = await ComoLista(
            resultado.Valor,
            titulo,
            "Todas las devoluciones y reportes, con el estado de cada línea y su reembolso. Un reembolso pendiente se concilia con la pasarela; la vista de reembolsos de Pagos muestra su estado.",
            ruta,
            RutaDeLaLista,
            hecho,
            "Las devoluciones y los reportes aparecerán aquí.",
            cancelacion,
            buscador);
        // Los reportes de archivos defectuosos son una lista aparte que se decide desde aquí (DEV-06, DEV-13): se enlazan entre sí.
        vista.OtraLista = ruta == RutaDeLosReportes
            ? new EnlaceDeDevoluciones("Ver todas las devoluciones", RutaDeLaLista)
            : new EnlaceDeDevoluciones("Ver los reportes de archivos defectuosos", RutaDeLosReportes);
        return View("~/Areas/Tienda/Views/Devoluciones/Lista.cshtml", vista);
    }

    private async Task<IActionResult> Operar(Guid devolucionId, string aviso, Func<CancellationToken, Task<Resultado<DevolucionVista>>> ejecutar, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var ruta = $"{RutaDeLaLista}/{devolucionId:D}";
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

    private static IEnumerable<AccionDeDevolucionVista> Acciones(DevolucionVista devolucion, string ruta)
    {
        var abierta = devolucion.Lineas.Any(l => l.Estado == EstadoDeLaLineaDeDevolucion.Solicitada);
        if (devolucion.Origen == OrigenDeLaDevolucion.Reporte)
        {
            if (abierta)
            {
                yield return new AccionDeDevolucionVista("Aprobar el reporte", ruta + "/aprobar-reporte", "exito", true);
                yield return new AccionDeDevolucionVista("Rechazar el reporte", ruta + "/rechazar-reporte", "candado", false);
            }

            yield break;
        }

        if (devolucion.Tipo != TipoDeLaDevolucion.Impreso)
        {
            yield break;
        }

        if (abierta)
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
