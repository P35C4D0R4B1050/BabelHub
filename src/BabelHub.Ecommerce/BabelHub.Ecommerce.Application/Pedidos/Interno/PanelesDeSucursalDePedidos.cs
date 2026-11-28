using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Pedidos.Interno;

/// <summary>
/// <see cref="IPedidosParaPanelesDeSucursal"/> (<c>web-paneles-de-gestion</c> PNL-04, PNL-28, D08): con el orden fijo de Pedidos (rol → sucursal de la ruta → límite de consultas → entrada). El encargado solo opera en su sucursal; la administración central, en cualquiera. Los pedidos que quien mira no puede ver se
/// <b>omiten en silencio</b>: es la pantalla filtrando, no un intento de la persona, así que no dejan evento. Solo salen cifras y números de pedido.
/// </summary>
internal sealed class PanelesDeSucursalDePedidos(AutorizadorDePedidos autorizador, ControlesDeGestionDePedidos controles, IRepositorioDePedidos pedidos) : IPedidosParaPanelesDeSucursal
{
    public async Task<Resultado<int>> ContarPorPreparar(string codigoDeSucursal, CancellationToken cancelacion = default)
    {
        var (_, error) = await Admitir(codigoDeSucursal, cancelacion).ConfigureAwait(false);
        return error is null
            ? Resultado<int>.Exito(await pedidos.ContarDeRecojoPorPreparar(codigoDeSucursal.Trim(), cancelacion).ConfigureAwait(false))
            : Resultado<int>.Fallo(error);
    }

    public async Task<Resultado<IReadOnlyDictionary<Guid, string>>> NumerosVisibles(string codigoDeSucursal, IReadOnlyCollection<Guid> pedidoIds, CancellationToken cancelacion = default)
    {
        var (solicitante, error) = await Admitir(codigoDeSucursal, cancelacion).ConfigureAwait(false);
        if (error is not null)
        {
            return Resultado<IReadOnlyDictionary<Guid, string>>.Fallo(error);
        }

        if (pedidoIds is null || pedidoIds.Count > IPedidosParaPanelesDeSucursal.MaximoDeNumeros)
        {
            return Resultado<IReadOnlyDictionary<Guid, string>>.Fallo(Invalido("pedidoIds", ConstructorDeValidacion.DemasiadoLargo));
        }

        if (pedidoIds.Count == 0)
        {
            return Resultado<IReadOnlyDictionary<Guid, string>>.Exito(new Dictionary<Guid, string>());
        }

        return Resultado<IReadOnlyDictionary<Guid, string>>.Exito(
            await pedidos.NumerosDe([.. pedidoIds.Distinct()], solicitante!.EsEncargado ? codigoDeSucursal.Trim() : null, cancelacion).ConfigureAwait(false));
    }

    private async Task<(SolicitanteDePedidos? Solicitante, ErrorDeAplicacion? Error)> Admitir(string codigoDeSucursal, CancellationToken cancelacion)
    {
        var quien = await autorizador.ExigirRol(OperacionDePedidos.PanelesDeSucursal, cancelacion).ConfigureAwait(false);
        if (!quien.EsExito)
        {
            return (null, quien.Error);
        }

        if (quien.Valor.EsEncargado && await autorizador.ExigirSucursalDeLaRuta(quien.Valor, codigoDeSucursal, cancelacion).ConfigureAwait(false) is { } fueraDeSucursal)
        {
            return (null, fueraDeSucursal);
        }

        if (await controles.LimiteDeConsultas(quien.Valor, cancelacion).ConfigureAwait(false) is { } limite)
        {
            return (null, limite);
        }

        return string.IsNullOrWhiteSpace(codigoDeSucursal) ? (null, Invalido("codigoDeSucursal", ConstructorDeValidacion.Obligatorio)) : (quien.Valor, null);
    }

    private static ErrorDeAplicacion Invalido(string campo, string clave) => new(CategoriaDeError.Validacion, ClavesDePedidos.ValidacionFallida, [new ErrorDeCampo(campo, clave)]);
}
