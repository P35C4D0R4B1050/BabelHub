using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Devoluciones;

namespace BabelHub.Ecommerce.Application.Devoluciones.Interno;

/// <summary>
/// <c>Devoluciones</c> como dueño de sus listas con sugerencias (<c>web-busqueda-en-listas</c> BUS-19, BUS-21): las propias del cliente, las de la sucursal del encargado y las de la administración, con el mismo acceso que cada lista. Sugiere los
/// números cortos de devolución y de pedido que esa lista ya muestra; los títulos los agrega la composición. No consume el límite de consultas (BUS-22).
/// </summary>
internal sealed class ProveedorDeSugerenciasDeDevoluciones(
    AutorizadorDeDevoluciones autorizador, LocalizadorDeDevolucionesDeUnaCuenta localizador, IRepositorioDeDevoluciones repositorio) : IProveedorDeSugerencias
{
    private const string MisDevoluciones = "mis-devoluciones";
    private const string DeLaSucursal = "devoluciones-de-la-sucursal";
    private const string DeLaAdministracion = "devoluciones-y-reportes";

    private const int DevolucionesLeidas = 50;

    public IReadOnlyCollection<string> Listas { get; } = [MisDevoluciones, DeLaSucursal, DeLaAdministracion];

    public async Task<Resultado<IReadOnlyList<Sugerencia>>> Sugerir(PeticionDeSugerencias peticion, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(peticion);
        if (!Listas.Contains(peticion.Lista))
        {
            return Resultado<IReadOnlyList<Sugerencia>>.Fallo(RechazosDeBusqueda.Campo("lista", ConstructorDeValidacion.FormatoInvalido));
        }

        var sucursal = peticion.SucursalDeLaPantalla ?? string.Empty;
        var rechazo = peticion.Lista switch
        {
            MisDevoluciones => await autorizador.ExigirCliente(cancelacion).ConfigureAwait(false),
            DeLaSucursal => await autorizador.ExigirPersonal(cancelacion).ConfigureAwait(false)
                ?? await autorizador.ExigirSucursalDeLaRuta(sucursal, cancelacion).ConfigureAwait(false),
            _ => await autorizador.ExigirAdministracion(cancelacion).ConfigureAwait(false),
        };
        if (rechazo is not null)
        {
            return Resultado<IReadOnlyList<Sugerencia>>.Fallo(rechazo);
        }

        if (TextoBuscado.Leer(peticion.Texto).Texto is not { AdmiteSugerencias: true, PrefijoDeNumeroCorto: { } prefijo } texto)
        {
            return Resultado<IReadOnlyList<Sugerencia>>.Exito([]);
        }

        try
        {
            var busqueda = new BusquedaDeDevoluciones(true, prefijo);
            PaginaDeDevolucionesDelDominio pagina;
            if (peticion.Lista == MisDevoluciones)
            {
                var suyos = await localizador.PedidosDeLaCuenta(autorizador.Actor!.UsuarioId!.Value, cancelacion).ConfigureAwait(false);
                pagina = suyos.Count == 0
                    ? new PaginaDeDevolucionesDelDominio([], 0)
                    : await repositorio.ListarDePedidos(suyos, 1, DevolucionesLeidas, busqueda, cancelacion).ConfigureAwait(false);
            }
            else
            {
                pagina = peticion.Lista == DeLaSucursal
                    ? await repositorio.ListarDeLaSucursal(sucursal, 1, DevolucionesLeidas, busqueda, cancelacion).ConfigureAwait(false)
                    : await repositorio.ListarDeLaAdministracion(new FiltroDeLaAdministracion(null, false), 1, DevolucionesLeidas, busqueda, cancelacion).ConfigureAwait(false);
            }

            return Resultado<IReadOnlyList<Sugerencia>>.Exito(
            [
                .. Numeros(pagina.Devoluciones.Select(d => d.Id), TipoDeSugerencia.NumeroDeDevolucion, texto)
                    .Concat(Numeros(pagina.Devoluciones.Select(d => d.PedidoId), TipoDeSugerencia.NumeroDePedido, texto))
                    .Take(ReglasDeBusqueda.MaximoDeSugerencias),
            ]);
        }
        catch (Exception ex) when (ex is DevolucionesNoDisponiblesException or PendientesNoDisponiblesException)
        {
            return Resultado<IReadOnlyList<Sugerencia>>.Fallo(RechazosDeBusqueda.ServicioNoDisponible());
        }
    }

    private static IEnumerable<Sugerencia> Numeros(IEnumerable<Guid> identificadores, TipoDeSugerencia tipo, TextoBuscado texto) =>
        identificadores.Select(NumerosDeLista.Corto).Where(texto.EsComienzoDeNumero).Distinct(StringComparer.Ordinal).Select(n => new Sugerencia(tipo, n));
}
