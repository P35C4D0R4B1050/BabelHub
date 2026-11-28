using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>
/// <see cref="IInventarioEnPantalla"/> (<c>web-paneles-de-gestion</c> PNL-07, PNL-08): el Inventario no guarda títulos, así que la búsqueda se hace en el catálogo (hasta 50 coincidencias) y se piden las existencias de esas ediciones.
/// </summary>
internal sealed class InventarioDeLaGestion(
    AutorizadorDeLaGestion autorizador, IClienteDeGestionDelInventario inventario, IEdicionesParaLaGestion catalogo, IListaDeSucursales sucursales) : IInventarioEnPantalla
{
    private const int TamanoDePagina = 20;
    private const int LargoMaximoDelTexto = 100;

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

        if (Sanear(consulta.Texto) is { } texto)
        {
            var coincidencias = await Buscar(texto, cancelacion).ConfigureAwait(false);
            if (coincidencias is null)
            {
                return await Pantalla(codigo, EstadoDeLaBusqueda.NoDisponible, BloqueDePantalla<PaginaEnPantalla<FilaDeInventario>>.NoDisponible(), cancelacion).ConfigureAwait(false);
            }

            if (coincidencias.Ediciones.Count == 0)
            {
                var vacia = BloqueDePantalla<PaginaEnPantalla<FilaDeInventario>>.ConValor(new PaginaEnPantalla<FilaDeInventario>([], 1, TamanoDePagina, 0));
                return await Pantalla(codigo, EstadoDeLaBusqueda.SinCoincidencias, vacia, cancelacion).ConfigureAwait(false);
            }

            encontradas = coincidencias.Ediciones;
            busqueda = coincidencias.HayMas ? EstadoDeLaBusqueda.Recortada : EstadoDeLaBusqueda.Completa;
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

    /// <summary>Sin caracteres de control, recortado al largo que admite el catálogo y sin partir un par sustituto; <see langword="null"/> si no queda texto.</summary>
    private static string? Sanear(string? texto)
    {
        var limpio = new string([.. (texto ?? string.Empty).Select(c => char.IsControl(c) ? ' ' : c)]).Trim();
        if (limpio.Length > LargoMaximoDelTexto)
        {
            limpio = limpio[..(char.IsHighSurrogate(limpio[LargoMaximoDelTexto - 1]) ? LargoMaximoDelTexto - 1 : LargoMaximoDelTexto)].TrimEnd();
        }

        return limpio.Length == 0 ? null : limpio;
    }

    private async Task<BusquedaDeEdicionesParaLaGestion?> Buscar(string texto, CancellationToken cancelacion)
    {
        try
        {
            var resultado = await catalogo.Buscar(texto, IEdicionesParaLaGestion.MaximoDeEdiciones, cancelacion).ConfigureAwait(false);
            return resultado.EsExito ? resultado.Valor : null;
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            return null;
        }
    }

    private async Task<Resultado<InventarioEnPantalla>> Pantalla(
        string codigo, EstadoDeLaBusqueda busqueda, BloqueDePantalla<PaginaEnPantalla<FilaDeInventario>> existencias, CancellationToken cancelacion)
    {
        var nombre = await NombresDeLaGestion.De(sucursales, cancelacion).ConfigureAwait(false);
        return Resultado<InventarioEnPantalla>.Exito(new InventarioEnPantalla(new SucursalEnPantalla(codigo, nombre(codigo)), busqueda, existencias));
    }
}
