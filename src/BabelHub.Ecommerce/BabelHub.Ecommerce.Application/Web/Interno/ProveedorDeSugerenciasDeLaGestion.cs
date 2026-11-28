using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>
/// <c>Web</c> como dueña de las listas que compone (<c>web-busqueda-en-listas</c> BUS-19, BUS-21): las del Inventario y las de la administración, con el mismo acceso por rol y sucursal que sus pantallas. Aporta los números: los de traslado, que
/// el Inventario limita a lo que ve quien pregunta, y los de pedido de los reembolsos pendientes. Los títulos, ISBN y sucursales los agrega la composición.
/// </summary>
internal sealed class ProveedorDeSugerenciasDeLaGestion(
    AutorizadorDeLaGestion autorizador, IClienteDeGestionDelInventario inventario, IReembolsos reembolsos, IBusquedaEnPedidos pedidos) : IProveedorDeSugerencias
{
    public IReadOnlyCollection<string> Listas { get; } =
    [
        ClavesDeListas.InventarioDeSucursal, ClavesDeListas.HistorialDeAjustes, ClavesDeListas.TrasladosDeSucursal, ClavesDeListas.TrasladosDeLaRed,
        ClavesDeListas.Sucursales, ClavesDeListas.Rutas, ClavesDeListas.Reembolsos,
    ];

    public async Task<Resultado<IReadOnlyList<Sugerencia>>> Sugerir(PeticionDeSugerencias peticion, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(peticion);
        var sucursal = peticion.SucursalDeLaPantalla ?? string.Empty;
        var acceso = peticion.Lista switch
        {
            ClavesDeListas.InventarioDeSucursal or ClavesDeListas.HistorialDeAjustes => await autorizador
                .ExigirSobreLaSucursal(sucursal, cancelacion, RolesDeLaGestion.EncargadoDeSucursal, RolesDeLaGestion.AdministradorCentral).ConfigureAwait(false),
            ClavesDeListas.TrasladosDeSucursal => await autorizador.ExigirSobreLaSucursal(sucursal, cancelacion, RolesDeLaGestion.EncargadoDeSucursal).ConfigureAwait(false),
            ClavesDeListas.TrasladosDeLaRed => await autorizador.Exigir(cancelacion, RolesDeLaGestion.PersonalDeLogistica, RolesDeLaGestion.AdministradorCentral).ConfigureAwait(false),
            _ => await autorizador.Exigir(cancelacion, RolesDeLaGestion.AdministradorCentral).ConfigureAwait(false),
        };
        if (!acceso.EsExito)
        {
            return Fallo(acceso.Error!);
        }

        if (TextoBuscado.Leer(peticion.Texto).Texto is not { AdmiteSugerencias: true } texto)
        {
            return Ninguna([]);
        }

        return peticion.Lista switch
        {
            ClavesDeListas.TrasladosDeSucursal or ClavesDeListas.TrasladosDeLaRed => await Traslados(texto, cancelacion).ConfigureAwait(false),
            ClavesDeListas.Reembolsos => await Reembolsos(texto, cancelacion).ConfigureAwait(false),
            _ => Ninguna([]),
        };
    }

    private async Task<Resultado<IReadOnlyList<Sugerencia>>> Traslados(TextoBuscado texto, CancellationToken cancelacion)
    {
        // Solo lo que puede ser el comienzo de «TR-0042» se pregunta.
        if (!NumeroDeTrasladoBuscado.PuedeSerlo(texto))
        {
            return Ninguna([]);
        }

        var respuesta = await inventario.SugerirNumerosDeTraslado(texto.Valor, cancelacion).ConfigureAwait(false);
        if (respuesta.Exitosa)
        {
            return Ninguna([.. respuesta.Valor.Select(n => new Sugerencia(TipoDeSugerencia.NumeroDeTraslado, n))]);
        }

        return Fallo(RespuestasDeLaGestion.ImpideLaPantalla(respuesta)
            ?? (respuesta.Estado == EstadoDeLlamadaAlInventario.LimiteExcedido
                ? RechazosDeBusqueda.LimiteExcedido(Math.Max(1, respuesta.Limite?.EsperaEnSegundos ?? 60))
                : RechazosDeBusqueda.ServicioNoDisponible()));
    }

    /// <summary>Los números de los pedidos con algún reembolso pendiente: solo lo que la lista muestra.</summary>
    private async Task<Resultado<IReadOnlyList<Sugerencia>>> Reembolsos(TextoBuscado texto, CancellationToken cancelacion)
    {
        var coinciden = await pedidos.PedidosPorNumero(texto.Valor, cancelacion).ConfigureAwait(false);
        if (!coinciden.EsExito)
        {
            return Fallo(coinciden.Error!);
        }

        if (coinciden.Valor.Count == 0)
        {
            return Ninguna([]);
        }

        var pendientes = await reembolsos.BuscarPendientes(new FiltroDeReembolsos(PedidoIds: coinciden.Valor, Tamano: ReglasDeBusqueda.MaximoDeSugerencias), cancelacion).ConfigureAwait(false);
        if (!pendientes.EsExito)
        {
            return Fallo(pendientes.Error!);
        }

        var numeros = await pedidos.Numeros([.. pendientes.Valor.Reembolsos.Select(r => r.PedidoId).OfType<Guid>().Distinct()], cancelacion).ConfigureAwait(false);
        return numeros.EsExito
            ? Ninguna([.. numeros.Valor.Where(n => texto.EsComienzoDeNumero(n.Numero)).Select(n => new Sugerencia(TipoDeSugerencia.NumeroDePedido, n.Numero))])
            : Fallo(numeros.Error!);
    }

    private static Resultado<IReadOnlyList<Sugerencia>> Ninguna(IReadOnlyList<Sugerencia> sugeridas) => Resultado<IReadOnlyList<Sugerencia>>.Exito(sugeridas);

    private static Resultado<IReadOnlyList<Sugerencia>> Fallo(ErrorDeAplicacion error) => Resultado<IReadOnlyList<Sugerencia>>.Fallo(error);
}
