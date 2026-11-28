using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary><see cref="IReembolsosEnPantalla"/> (<c>web-busqueda-en-listas</c> T07): el permiso antes de llamar a nadie (un solo acceso denegado), el texto, los pedidos que coinciden, la página de Pagos y sus números.</summary>
internal sealed class ReembolsosDeLaGestion(AutorizadorDeLaGestion autorizador, IReembolsos reembolsos, IBusquedaEnPedidos pedidos) : IReembolsosEnPantalla
{
    public async Task<Resultado<PaginaDeReembolsosEnPantalla>> Consultar(ConsultaDeReembolsos consulta, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        var acceso = await autorizador.Exigir(cancelacion, RolesDeLaGestion.AdministradorCentral).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Fallo(acceso.Error!);
        }

        if (consulta.Estado is { } estado && !Enum.IsDefined(estado))
        {
            return Fallo(RechazosDeBusqueda.Campo("estado", ConstructorDeValidacion.FormatoInvalido));
        }

        var texto = TextoBuscado.Leer(consulta.Texto);
        if (texto.DemasiadoLargo)
        {
            return Fallo(RechazosDeBusqueda.Campo("texto", ConstructorDeValidacion.DemasiadoLargo));
        }

        IReadOnlyList<Guid>? coinciden = null;
        if (texto.Texto is { } buscado)
        {
            var encontrados = await pedidos.PedidosPorNumero(buscado.Valor, cancelacion).ConfigureAwait(false);
            if (!encontrados.EsExito)
            {
                return Fallo(encontrados.Error!);
            }

            coinciden = encontrados.Valor;
        }

        // Sin coincidencias también se pregunta a Pagos: la página vacía es suya, con su propio permiso (nunca la lista sin criterio).
        var pagina = await reembolsos.BuscarPendientes(new FiltroDeReembolsos(consulta.Estado, coinciden, consulta.Pagina, consulta.Tamano), cancelacion).ConfigureAwait(false);
        if (!pagina.EsExito)
        {
            return Fallo(pagina.Error!);
        }

        var numeros = await pedidos.Numeros([.. pagina.Valor.Reembolsos.Select(r => r.PedidoId).OfType<Guid>().Distinct()], cancelacion).ConfigureAwait(false);
        if (!numeros.EsExito)
        {
            return Fallo(numeros.Error!);
        }

        var porPedido = numeros.Valor.ToDictionary(n => n.PedidoId, n => n.Numero);
        return Resultado<PaginaDeReembolsosEnPantalla>.Exito(new PaginaDeReembolsosEnPantalla(
            [.. pagina.Valor.Reembolsos.Select(r => new FilaDeReembolso(r, r.PedidoId is { } id ? porPedido.GetValueOrDefault(id) : null))],
            pagina.Valor.Pagina, pagina.Valor.Tamano, pagina.Valor.Total));

        static Resultado<PaginaDeReembolsosEnPantalla> Fallo(ErrorDeAplicacion error) => Resultado<PaginaDeReembolsosEnPantalla>.Fallo(error);
    }
}
