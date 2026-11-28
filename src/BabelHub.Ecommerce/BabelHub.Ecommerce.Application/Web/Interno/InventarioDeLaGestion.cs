using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>
/// <see cref="IInventarioEnPantalla"/> (<c>web-paneles-de-gestion</c> PNL-07, PNL-08): el Inventario no guarda títulos, así que la búsqueda se hace en el catálogo (hasta 50 coincidencias) y se piden las existencias de esas ediciones.
/// </summary>
internal sealed class InventarioDeLaGestion(
    AutorizadorDeLaGestion autorizador, IClienteDeGestionDelInventario inventario, IEdicionesParaLaGestion catalogo, IClienteDelInventario sucursales) : IInventarioEnPantalla
{
    private const int TamanoDePagina = 20;

    public async Task<Resultado<InventarioEnPantalla>> Consultar(ConsultaDeInventarioEnPantalla consulta, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var acceso = await autorizador
            .ExigirSobreLaSucursal(consulta.CodigoDeSucursal, cancelacion, RolesDeLaGestion.EncargadoDeSucursal, RolesDeLaGestion.AdministradorCentral)
            .ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<InventarioEnPantalla>.Fallo(acceso.Error!);
        }

        var codigo = consulta.CodigoDeSucursal;
        var pagina = Math.Max(consulta.Pagina, 1);
        var busqueda = EstadoDeLaBusqueda.SinTexto;
        IReadOnlyList<EdicionParaLaGestion>? encontradas = null;

        var lectura = TextoBuscado.Leer(consulta.Texto);
        if (lectura.DemasiadoLargo)
        {
            return Resultado<InventarioEnPantalla>.Fallo(RechazosDeBusqueda.Campo("texto", ConstructorDeValidacion.DemasiadoLargo));
        }

        if (lectura.Texto is { } texto)
        {
            var criterios = await BusquedaDeLaGestion.Resolver(texto, CamposDeEdicion.Titulo | CamposDeEdicion.Autor | CamposDeEdicion.Isbn, catalogo, cancelacion).ConfigureAwait(false);
            if (criterios.Busqueda == EstadoDeLaBusqueda.NoDisponible)
            {
                return await Pantalla(codigo, EstadoDeLaBusqueda.NoDisponible, BloqueDePantalla<PaginaEnPantalla<FilaDeInventario>>.NoDisponible(), cancelacion).ConfigureAwait(false);
            }

            if (criterios.NadaQuePedir)
            {
                var vacia = BloqueDePantalla<PaginaEnPantalla<FilaDeInventario>>.ConValor(new PaginaEnPantalla<FilaDeInventario>([], 1, TamanoDePagina, 0));
                return await Pantalla(codigo, EstadoDeLaBusqueda.SinCoincidencias, vacia, cancelacion).ConfigureAwait(false);
            }

            encontradas = criterios.Ediciones;
            busqueda = criterios.Busqueda;
        }

        var filtro = new FiltroDeExistenciasDeGestion(
            encontradas is null ? null : [.. encontradas.Select(e => e.EdicionId)], consulta.Estado, Pagina: pagina, Tamano: TamanoDePagina);
        var existencias = await inventario.ListarExistencias(codigo, filtro, cancelacion).ConfigureAwait(false);
        if (RespuestasDeLaGestion.ImpideLaPantalla(existencias) is { } impedimento)
        {
            return Resultado<InventarioEnPantalla>.Fallo(impedimento);
        }

        Func<Guid, LibroEnPantalla> libro;
        if (encontradas is not null)
        {
            // La ficha ya vino con la búsqueda.
            var fichas = encontradas.ToDictionary(e => e.EdicionId, LibrosDeLaGestion.Ficha);
            libro = id => new LibroEnPantalla(id, fichas.GetValueOrDefault(id));
        }
        else
        {
            libro = await LibrosDeLaGestion.Describir(catalogo, existencias.Exitosa ? existencias.Valor.Elementos.Select(e => e.EdicionId) : [], cancelacion).ConfigureAwait(false);
        }

        var filas = RespuestasDeLaGestion.ABloque(existencias, p => new PaginaEnPantalla<FilaDeInventario>(
            [.. p.Elementos.Select(e => new FilaDeInventario(libro(e.EdicionId), e.Fisico, e.Reservado, e.Vendible, e.Vendidas30, e.Estado))], p.Pagina, p.Tamano, p.Total));
        return await Pantalla(codigo, busqueda, filas, cancelacion).ConfigureAwait(false);
    }

    private async Task<Resultado<InventarioEnPantalla>> Pantalla(
        string codigo, EstadoDeLaBusqueda busqueda, BloqueDePantalla<PaginaEnPantalla<FilaDeInventario>> existencias, CancellationToken cancelacion)
    {
        var nombre = SucursalesDeLaRed.Nombres(await sucursales.ListarSucursales(cancelacion).ConfigureAwait(false));
        return Resultado<InventarioEnPantalla>.Exito(new InventarioEnPantalla(new SucursalEnPantalla(codigo, nombre(codigo)), busqueda, existencias));
    }
}
