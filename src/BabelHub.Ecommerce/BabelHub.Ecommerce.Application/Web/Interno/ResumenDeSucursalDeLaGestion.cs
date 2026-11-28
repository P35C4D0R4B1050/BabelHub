using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>
/// <see cref="IResumenDeSucursal"/> (<c>web-paneles-de-gestion</c> PNL-04, PNL-06, PNL-27): siete consultas al Inventario a la vez (presupuesto de 8, plan §5) y después Pedidos y el catálogo, en serie. Cada bloque falla por separado.
/// </summary>
internal sealed class ResumenDeSucursalDeLaGestion(
    AutorizadorDeLaGestion autorizador, IClienteDeGestionDelInventario inventario, IEdicionesParaLaGestion catalogo, IPedidosParaPanelesDeSucursal pedidos) : IResumenDeSucursal
{
    public async Task<Resultado<ResumenDeSucursalEnPantalla>> Consultar(string codigoDeSucursal, CancellationToken cancelacion = default)
    {
        var acceso = await autorizador.ExigirSobreLaSucursal(codigoDeSucursal, cancelacion, RolesDeLaGestion.EncargadoDeSucursal).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<ResumenDeSucursalEnPantalla>.Fallo(acceso.Error!);
        }

        var fuente = inventario.ConsultarFuente(codigoDeSucursal, cancelacion);
        var unidades = inventario.ConsultarUnidadesVendidas(codigoDeSucursal, cancelacion);
        var porAprobar = Traslados(new FiltroDeTrasladosDeGestion(EstadoDeTrasladoDeGestion.Solicitado, CodigoDeOrigen: codigoDeSucursal, MasAntiguosPrimero: true), cancelacion);
        var porDespachar = Traslados(new FiltroDeTrasladosDeGestion(EstadoDeTrasladoDeGestion.Aprobado, CodigoDeOrigen: codigoDeSucursal, MasAntiguosPrimero: true), cancelacion);
        var enCamino = Traslados(new FiltroDeTrasladosDeGestion(EstadoDeTrasladoDeGestion.EnTransito, CodigoDeDestino: codigoDeSucursal, MasAntiguosPrimero: true), cancelacion);
        var sinVendible = inventario.ListarExistencias(codigoDeSucursal, new FiltroDeExistenciasDeGestion(Estado: EstadoDeStockDeGestion.SinStock, ConFisico: true), cancelacion);
        var bajo = inventario.ListarExistencias(codigoDeSucursal, new FiltroDeExistenciasDeGestion(Estado: EstadoDeStockDeGestion.Bajo), cancelacion);
        await Task.WhenAll(fuente, unidades, porAprobar, porDespachar, enCamino, sinVendible, bajo).ConfigureAwait(false);

        ResultadoDelInventario[] respuestas = [await fuente, await unidades, await porAprobar, await porDespachar, await enCamino, await sinVendible, await bajo];
        if (respuestas.Select(RespuestasDeLaGestion.ImpideLaPantalla).FirstOrDefault(e => e is not null) is { } impedimento)
        {
            return Resultado<ResumenDeSucursalEnPantalla>.Fallo(impedimento);
        }

        var (porPreparar, sinPermiso) = await PorPreparar(codigoDeSucursal, cancelacion).ConfigureAwait(false);
        if (sinPermiso is not null)
        {
            return Resultado<ResumenDeSucursalEnPantalla>.Fallo(sinPermiso);
        }

        var listasDeTraslados = new[] { await porAprobar, await porDespachar, await enCamino };
        var listasDeStock = new[] { await sinVendible, await bajo };
        var libro = await LibrosDeLaGestion.Describir(
            catalogo,
            [
                .. listasDeTraslados.Where(l => l.Exitosa).SelectMany(l => l.Valor.Elementos).Select(t => t.EdicionId),
                .. listasDeStock.Where(l => l.Exitosa).SelectMany(l => l.Valor.Elementos).Select(e => e.EdicionId),
            ],
            cancelacion).ConfigureAwait(false);

        BloqueDePantalla<GrupoDeAlertas<AlertaDeTraslado>> DeTraslados(ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>> lista) =>
            RespuestasDeLaGestion.ABloque(lista, p => Grupo(p, t => new AlertaDeTraslado(t.TrasladoId, t.Numero, libro(t.EdicionId), t.Cantidad, t.SolicitadoEn)));

        BloqueDePantalla<GrupoDeAlertas<AlertaDeStock>> DeStock(ResultadoDelInventario<PaginaDeGestion<ExistenciaDeGestion>> lista) =>
            RespuestasDeLaGestion.ABloque(lista, p => Grupo(p, e => new AlertaDeStock(libro(e.EdicionId), e.Fisico, e.Vendible)));

        var deLaFuente = await fuente;
        return Resultado<ResumenDeSucursalEnPantalla>.Exito(new ResumenDeSucursalEnPantalla(
            new SucursalEnPantalla(codigoDeSucursal, deLaFuente.Exitosa ? deLaFuente.Valor.Nombre : null),
            RespuestasDeLaGestion.ABloque(deLaFuente, f => new TotalesDeStock(f.Fisico, f.Reservado, f.Vendible)),
            RespuestasDeLaGestion.ABloque(await unidades, u => u.Total),
            porPreparar,
            PorAtender([DeTraslados(listasDeTraslados[0]), DeTraslados(listasDeTraslados[1]), DeTraslados(listasDeTraslados[2])], listasDeTraslados),
            DeTraslados(listasDeTraslados[0]),
            DeTraslados(listasDeTraslados[1]),
            DeTraslados(listasDeTraslados[2]),
            DeStock(listasDeStock[0]),
            DeStock(listasDeStock[1])));
    }

    private Task<ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>>> Traslados(FiltroDeTrasladosDeGestion filtro, CancellationToken cancelacion) => inventario.ListarTraslados(filtro, cancelacion);

    private static GrupoDeAlertas<TAlerta> Grupo<T, TAlerta>(PaginaDeGestion<T> pagina, Func<T, TAlerta> alerta)
    {
        var alertas = pagina.Elementos.Take(IResumenDeSucursal.AlertasPorTipo).Select(alerta).ToList();
        return new GrupoDeAlertas<TAlerta>(alertas, Math.Max(0, pagina.Total - alertas.Count));
    }

    /// <summary>Los traslados por atender son la suma de las tres listas: si falta una, no hay cifra (nunca una parcial).</summary>
    private static BloqueDePantalla<int> PorAtender(
        BloqueDePantalla<GrupoDeAlertas<AlertaDeTraslado>>[] bloques, ResultadoDelInventario<PaginaDeGestion<TrasladoDeGestion>>[] listas)
    {
        if (bloques.All(b => b.Disponible))
        {
            return BloqueDePantalla<int>.ConValor(listas.Sum(l => l.Valor.Total));
        }

        return bloques.Any(b => b.Estado == EstadoDeBloque.NoDisponible)
            ? BloqueDePantalla<int>.NoDisponible()
            : BloqueDePantalla<int>.Limitado(bloques.Max(b => b.EsperaEnSegundos ?? 0));
    }

    private async Task<(BloqueDePantalla<int> Bloque, ErrorDeAplicacion? SinPermiso)> PorPreparar(string codigoDeSucursal, CancellationToken cancelacion)
    {
        try
        {
            var cuenta = await pedidos.ContarPorPreparar(codigoDeSucursal, cancelacion).ConfigureAwait(false);
            if (cuenta.EsExito)
            {
                return (BloqueDePantalla<int>.ConValor(cuenta.Valor), null);
            }

            var sinPermiso = cuenta.Error!.Categoria is CategoriaDeError.NoAutenticado or CategoriaDeError.Prohibido ? cuenta.Error : null;
            return (BloqueDePantalla<int>.NoDisponible(), sinPermiso);
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            return (BloqueDePantalla<int>.NoDisponible(), null);
        }
    }
}
