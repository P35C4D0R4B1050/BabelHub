using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Pedidos.Interno;

/// <summary>
/// <c>Pedidos</c> como dueño de sus listas con sugerencias (<c>web-busqueda-en-listas</c> BUS-19, BUS-21): comprueba el rol y, en recojo, la sucursal de la pantalla, y da solo los números que quien escribe ya ve en esa lista. No consume el límite
/// de consultas: las sugerencias tienen su propio cupo (BUS-22). Las claves son las de las listas buscables.
/// </summary>
internal sealed class ProveedorDeSugerenciasDePedidos(AutorizadorDePedidos autorizador, IRepositorioDePedidos pedidos) : IProveedorDeSugerencias
{
    private const string MisPedidos = "mis-pedidos";
    private const string PedidosDeRecojo = "pedidos-de-recojo";
    private const string PedidosADomicilio = "pedidos-a-domicilio";
    private const string TodosLosPedidos = "pedidos";
    private const string OperacionesFallidas = "operaciones-fallidas";

    /// <summary>Cuántas operaciones fallidas se leen para reunir hasta 8 números distintos.</summary>
    private const int OperacionesLeidas = 50;

    public IReadOnlyCollection<string> Listas { get; } = [MisPedidos, PedidosDeRecojo, PedidosADomicilio, TodosLosPedidos, OperacionesFallidas];

    public async Task<Resultado<IReadOnlyList<Sugerencia>>> Sugerir(PeticionDeSugerencias peticion, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(peticion);
        if (!Listas.Contains(peticion.Lista))
        {
            return Resultado<IReadOnlyList<Sugerencia>>.Fallo(RechazosDeBusqueda.Campo("lista", ConstructorDeValidacion.FormatoInvalido));
        }

        var operacion = peticion.Lista switch
        {
            MisPedidos => OperacionDePedidos.PedidosDelCliente,
            PedidosDeRecojo => OperacionDePedidos.GestionDeRecojo,
            PedidosADomicilio => OperacionDePedidos.GestionDeDespacho,
            _ => OperacionDePedidos.Administracion,
        };
        var quien = await autorizador.ExigirRol(operacion, cancelacion).ConfigureAwait(false);
        if (!quien.EsExito)
        {
            return Resultado<IReadOnlyList<Sugerencia>>.Fallo(quien.Error!);
        }

        var sucursal = peticion.SucursalDeLaPantalla?.Trim();
        if (peticion.Lista == PedidosDeRecojo
            && await autorizador.ExigirSucursalDeLaRuta(quien.Valor, sucursal ?? string.Empty, cancelacion).ConfigureAwait(false) is { } fueraDeSucursal)
        {
            return Resultado<IReadOnlyList<Sugerencia>>.Fallo(fueraDeSucursal);
        }

        if (TextoBuscado.Leer(peticion.Texto).Texto is not { AdmiteSugerencias: true } texto)
        {
            return Resultado<IReadOnlyList<Sugerencia>>.Exito([]);
        }

        IEnumerable<string?> numeros;
        if (peticion.Lista == OperacionesFallidas)
        {
            numeros = (await pedidos.OperacionesFallidas(1, OperacionesLeidas, texto.Valor, null, cancelacion).ConfigureAwait(false)).Operaciones.Select(o => o.Numero);
        }
        else
        {
            var criterio = new CriterioDeListado(
                peticion.Lista == MisPedidos ? quien.Valor.UsuarioId : null,
                peticion.Lista == PedidosDeRecojo ? sucursal : null,
                peticion.Lista == PedidosADomicilio,
                Estado: null,
                Pagina: 1,
                Tamano: ReglasDeBusqueda.MaximoDeSugerencias,
                Busqueda: new BusquedaDePedidos(texto.Valor, Titulo: null, Isbn: null));
            numeros = (await pedidos.Listar(criterio, cancelacion).ConfigureAwait(false)).Pedidos.Select(p => p.Numero.Valor);
        }

        return Resultado<IReadOnlyList<Sugerencia>>.Exito(
        [
            .. numeros.OfType<string>().Where(texto.EsComienzoDeNumero).Distinct(StringComparer.Ordinal).Take(ReglasDeBusqueda.MaximoDeSugerencias)
                .Select(n => new Sugerencia(TipoDeSugerencia.NumeroDePedido, n)),
        ]);
    }
}
