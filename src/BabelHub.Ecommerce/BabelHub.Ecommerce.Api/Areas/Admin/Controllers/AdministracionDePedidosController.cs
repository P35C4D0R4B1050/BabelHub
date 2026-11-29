using System.Globalization;
using BabelHub.Ecommerce.Api.Pedidos;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Api.Web;
using BabelHub.Ecommerce.Api.Web.Busqueda;
using BabelHub.Ecommerce.Api.Web.Estados;
using BabelHub.Ecommerce.Api.Web.Formato;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using Microsoft.AspNetCore.Mvc;

namespace BabelHub.Ecommerce.Api.Areas.Admin.Controllers;

/// <summary>
/// Los pedidos de la administración central (T31, T40; PED-13, PED-14, PED-16, PED-24, PED-40, PED-41; AC-PED-11, AC-PED-12, AC-PED-19): <c>GET /administracion/pedidos</c> (todos, con filtro por estado y página, sin
/// contacto), el detalle (con el contacto auditado), <c>POST …/{pedidoId}/anular</c> con el <c>motivo</c> de la lista cerrada, <c>POST …/{pedidoId}/reembolso/reintentar</c> y <c>GET …/operaciones-fallidas</c> (sin datos
/// personales). <b>Presentación pura</b>: quién puede (solo la administración central) lo decide la Aplicación con el actor verificado; el motivo se valida allí contra la lista cerrada y no hay nota libre. Rechaza un cuerpo con
/// campos que no declara y llama a <see cref="IAdministracionDePedidos"/>. Un fallo se pinta en pantalla para un navegador y sale como <c>application/problem+json</c> para quien no pide HTML. Cada respuesta es <c>no-store</c>.
/// </summary>
[Area("Admin")]
[RequestSizeLimit(4096)]
public sealed class AdministracionDePedidosController(IAdministracionDePedidos administracion, IPreferenciaDeSucursal sucursales, ContextoDePagina pagina, OpcionesDeErrores errores) : ControladorDePedidos(pagina, errores, AreaDeLaPagina.Admin)
{
    private const string RutaDeLaLista = "/administracion/pedidos";

    private const string RutaDeLasOperacionesFallidas = RutaDeLaLista + "/operaciones-fallidas";

    private const string Titulo = "Pedidos";

    private const string TituloDeLasOperacionesFallidas = "Operaciones fallidas";

    /// <summary>El buscador con las sucursales de la lista pública para su filtro; quién ve la lista y qué sucursal vale lo decide la Aplicación.</summary>
    private async Task<BuscadorVista> BuscadorDeTodos(string? texto, string? estado, string? sucursal, CancellationToken cancelacion)
    {
        var conocidas = await sucursales.Resolver(null, cancelacion);
        var filtro = FiltroDeLista.DeSucursal("sucursal", "Sucursal", sucursal, [.. conocidas.Sucursales.Select(s => new OpcionDeFiltro(s.Codigo, s.Nombre))]);
        return BuscadorDePedidos(RutaDeLaLista, ClavesDeListas.Pedidos, texto, estado, filtroDeSucursal: filtro);
    }

    private static BuscadorVista BuscadorDeOperaciones(string? texto, string? operacion) => new(
        RutaDeLasOperacionesFallidas,
        "Buscar en las operaciones fallidas",
        new CampoDeBusquedaEnPantalla("Buscar por número de pedido", texto, BuscadorVista.SugerenciasDe(ClavesDeListas.OperacionesFallidas)),
        [new FiltroDeLista("operacion", "Operación", operacion, [new OpcionDeFiltro("anulacion", "Anulación"), new OpcionDeFiltro("entrega", "Entrega")], "Todas")]);

    [HttpGet(RutaDeLaLista)]
    public async Task<IActionResult> Lista(CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        if (await RechazarConsulta(Request, ["q", "estado", "sucursal", "pagina"]) is { } consulta)
        {
            return await Falla(consulta, RutaDeLaLista, cancelacion);
        }

        if (LeerElFiltro(Request, out var clave, out var filtro) is { } invalido)
        {
            var vacio = await BuscadorDeTodos(null, null, null, cancelacion);
            return await SinBuscar(invalido, f => administracion.Listar(f, cancelacion), null, vacio, Titulo, cancelacion);
        }

        var texto = Request.Query["q"].ToString().Trim() is { Length: > 0 } escrito ? escrito : null;
        var sucursal = Request.Query["sucursal"].ToString() is { Length: > 0 } elegida ? elegida : null;
        var resultado = await administracion.Listar(filtro with { Texto = texto, CodigoDeSucursal = sucursal }, cancelacion);
        if (!resultado.EsExito)
        {
            return await BusquedaRechazada(resultado.Error!, await BuscadorDeTodos(null, null, null, cancelacion), Titulo, cancelacion);
        }

        var vista = await ListaComoVista(
            resultado.Valor,
            clave,
            Titulo,
            "Todos los pedidos de la red. La lista no muestra datos de contacto: se ven en el detalle del pedido y cada lectura queda auditada.",
            RutaDeLaLista,
            id => $"{RutaDeLaLista}/{id:D}",
            "Los pedidos aparecerán aquí cuando los clientes compren.",
            cancelacion,
            await BuscadorDeTodos(texto, clave, sucursal, cancelacion));
        return View("~/Areas/Admin/Views/AdministracionDePedidos/Lista.cshtml", vista);
    }

    [HttpGet(RutaDeLaLista + "/{pedidoId:guid}")]
    public async Task<IActionResult> Detalle(Guid pedidoId, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var ruta = $"{RutaDeLaLista}/{pedidoId:D}";
        if (await RechazarConsulta(Request, ["hecho", "omitidas"]) is { } consulta)
        {
            return await Falla(consulta, ruta, cancelacion);
        }

        if (LeerElAviso(Request, out var aviso) is { } invalido)
        {
            return await Falla(invalido, ruta, cancelacion);
        }

        var resultado = await administracion.Obtener(pedidoId, cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, ruta, cancelacion);
        }

        var detalle = resultado.Valor;
        var vista = await DetalleDePersonalComoVista(detalle, RutaDeLaLista, ruta, aviso, cancelacion);
        if (!vista.TextosPendientes)
        {
            if (detalle.PuedeAnular)
            {
                vista.RutaDeAnular = ruta + "/anular";
            }

            if (detalle.ReembolsoPendiente is not null)
            {
                vista.RutaDeReintentarElReembolso = ruta + "/reembolso/reintentar";
            }
        }

        vista.Comprobantes = await ComprobantesDelDetalle(pedidoId, ruta, cancelacion);
        return View("~/Areas/Admin/Views/AdministracionDePedidos/Detalle.cshtml", vista);
    }

    [HttpGet(RutaDeLaLista + "/{pedidoId:guid}/comprobantes/{documentoId:guid}")]
    [SinCacheNiReferencia]
    public Task<IActionResult> Comprobante(Guid pedidoId, Guid documentoId, CancellationToken cancelacion) =>
        MostrarElDocumento(pedidoId, documentoId, $"{RutaDeLaLista}/{pedidoId:D}", cancelacion);

    [HttpPost(RutaDeLaLista + "/{pedidoId:guid}/anular")]
    public async Task<IActionResult> Anular(Guid pedidoId, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var ruta = $"{RutaDeLaLista}/{pedidoId:D}";
        var (motivo, invalido) = await LeerElMotivo();
        if (invalido is not null)
        {
            return await Falla(invalido, ruta, cancelacion);
        }

        var resultado = await administracion.Anular(new AnularPedidoEntrada(pedidoId, motivo!), cancelacion);
        return resultado.EsExito ? Redirigir($"{ruta}?hecho=anular") : await Falla(resultado.Error!, ruta, cancelacion);
    }

    [HttpPost(RutaDeLaLista + "/{pedidoId:guid}/reembolso/reintentar")]
    public async Task<IActionResult> ReintentarElReembolso(Guid pedidoId, CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        var ruta = $"{RutaDeLaLista}/{pedidoId:D}";
        if (await CuerpoVacio() is { } invalido)
        {
            return await Falla(invalido, ruta, cancelacion);
        }

        var resultado = await administracion.ReintentarElReembolso(pedidoId, cancelacion);
        return resultado.EsExito ? Redirigir($"{ruta}?hecho=reembolso") : await Falla(resultado.Error!, ruta, cancelacion);
    }

    [HttpGet(RutaDeLaLista + "/notas-pendientes")]
    public async Task<IActionResult> NotasPendientes(CancellationToken cancelacion)
    {
        const string ruta = RutaDeLaLista + "/notas-pendientes";
        Response.Headers.CacheControl = "no-store";
        if (await RechazarConsulta(Request, []) is { } consulta)
        {
            return await Falla(consulta, ruta, cancelacion);
        }

        if (HttpContext.RequestServices.GetService<IComprobantesDelPedido>() is not { } comprobantes)
        {
            return await Falla(new ErrorDeAplicacion(CategoriaDeError.NoDisponible, "servicio-no-disponible"), ruta, cancelacion);
        }

        var resultado = await comprobantes.NotasPendientes(cancelacion);
        if (!resultado.EsExito)
        {
            return await Falla(resultado.Error!, ruta, cancelacion);
        }

        var vista = await Pagina.Completar(new NotasPendientesVista(), "Notas pendientes", AreaDeLaPagina.Admin, cancelacion);
        vista.Notas = [.. resultado.Valor.Select(n => new NotaPendienteVista(Corto(n.PedidoId), $"{RutaDeLaLista}/{n.PedidoId:D}", FormatoPeruano.FechaYHora(n.ReembolsoCompletadoEn), n.Atrasada))];
        return View("~/Areas/Admin/Views/AdministracionDePedidos/NotasPendientes.cshtml", vista);
    }

    [HttpGet(RutaDeLasOperacionesFallidas)]
    public async Task<IActionResult> OperacionesFallidas(CancellationToken cancelacion)
    {
        Response.Headers.CacheControl = "no-store";
        if (await RechazarConsulta(Request, ["q", "operacion", "pagina"]) is { } consulta)
        {
            return await Falla(consulta, RutaDeLasOperacionesFallidas, cancelacion);
        }

        var numero = 1;
        if (Request.Query["pagina"].ToString() is { Length: > 0 } p && (!int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out numero) || numero is < 1 or > PaginaMaxima))
        {
            return await Falla(Invalido("pagina"), RutaDeLasOperacionesFallidas, cancelacion);
        }

        var clave = Request.Query["operacion"].ToString() is { Length: > 0 } pedida ? pedida : null;
        TipoDeOperacionFallida? operacion = clave switch { "anulacion" => TipoDeOperacionFallida.Anulacion, "entrega" => TipoDeOperacionFallida.Entrega, _ => null };
        if (clave is not null && operacion is null)
        {
            // El área de la administración ya comprobó el rol: solo queda explicar el filtro, sin buscar (BUS-15).
            return await OperacionesRechazadas(Invalido("operacion"), cancelacion);
        }

        var texto = Request.Query["q"].ToString().Trim() is { Length: > 0 } escrito ? escrito : null;
        var resultado = await administracion.BuscarOperacionesFallidas(new FiltroDeOperacionesFallidas(texto, operacion, numero, TamanoDePagina), cancelacion);
        if (!resultado.EsExito)
        {
            return await OperacionesRechazadas(resultado.Error!, cancelacion);
        }

        var buscador = BuscadorDeOperaciones(texto, clave);
        var vista = await Pagina.Completar(new OperacionesFallidasVista { Buscador = buscador }, TituloDeLasOperacionesFallidas, AreaDeLaPagina.Admin, cancelacion);
        vista.Total = resultado.Valor.Total;
        vista.Pagina = resultado.Valor.Pagina;
        vista.TotalDePaginas = Math.Max(1, (int)Math.Ceiling(resultado.Valor.Total / (double)Math.Max(1, resultado.Valor.Tamano)));
        vista.Operaciones =
        [
            .. resultado.Valor.Operaciones.Select(o => new OperacionFallidaVista(
                o.Tipo == "anulacion" ? "Anulación" : o.Tipo == "entrega" ? "Entrega" : "Operación",
                o.Numero ?? Corto(o.PedidoId),
                $"{RutaDeLaLista}/{o.PedidoId:D}",
                o.Motivo,
                o.PasosHechos,
                FormatoPeruano.FechaYHora(o.CreadaEn))),
        ];
        if (resultado.Valor.Total == 0 || vista.Operaciones.Count == 0)
        {
            vista.Estado = buscador.HayCriterio
                ? EstadoVista.Vacio("Sin coincidencias", "Ninguna operación fallida coincide con tu búsqueda y tus filtros.", "Quitar la búsqueda y los filtros", buscador.RutaSinNada)
                : EstadoVista.Vacio("No hay operaciones fallidas", "Cuando una anulación o una entrega quede a medias, aparecerá aquí con los pasos que alcanzó a hacer.");
        }

        return View("~/Areas/Admin/Views/AdministracionDePedidos/OperacionesFallidas.cshtml", vista);
    }

    /// <summary>Un texto demasiado largo o un filtro desconocido se explican en pantalla sin repetirlos (BUS-15); cualquier otro fallo sigue su camino.</summary>
    private async Task<IActionResult> OperacionesRechazadas(ErrorDeAplicacion error, CancellationToken cancelacion) =>
        PantallasDePedidos.PrefiereHtml(Request) && RechazoDeBusquedaEnPantalla.Mensaje(error, "texto", "operacion") is { } mensaje
            ? await this.PintarBusquedaRechazada(Pagina, BuscadorDeOperaciones(null, null), mensaje, TituloDeLasOperacionesFallidas, cancelacion, AreaDeLaPagina.Admin)
            : await Falla(error, RutaDeLasOperacionesFallidas, cancelacion);

    /// <summary>El cuerpo de la anulación: solo <c>motivo</c> y el token. El motivo (lista cerrada) lo valida la Aplicación; aquí solo se exige que venga una vez y acotado.</summary>
    private async Task<(string? Motivo, ErrorDeAplicacion? Error)> LeerElMotivo()
    {
        if (await RechazarConsulta(Request, []) is { } consulta)
        {
            return (null, consulta);
        }

        if (!Request.HasFormContentType)
        {
            return (null, Invalido("cuerpo"));
        }

        var formulario = await Request.ReadFormAsync();
        if (formulario.Keys.Any(k => !string.Equals(k, "motivo", StringComparison.Ordinal) && !string.Equals(k, ProteccionContraFalsificacion.NombreDelCampo, StringComparison.Ordinal)))
        {
            return (null, Invalido("cuerpo"));
        }

        var valores = formulario["motivo"];
        return valores.Count == 1 && valores[0] is { Length: > 0 and <= 32 } motivo ? (motivo, null) : (null, Invalido("motivo"));
    }
}
