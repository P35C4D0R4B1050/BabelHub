using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Envios.Interno;

/// <summary>
/// <c>Envios</c> como dueño de la lista de envíos (<c>web-busqueda-en-listas</c> BUS-08, BUS-19): solo logística y la administración central. Sugiere los números de pedido tal como la lista los muestra (los 8 primeros hexadecimales); las sucursales las
/// agrega la composición. No consume el límite de consultas de envíos (BUS-22).
/// </summary>
internal sealed class ProveedorDeSugerenciasDeLaListaDeEnvios(AutorizadorDeEnvios autorizador, IRepositorioDeEnvios envios) : IProveedorDeSugerencias
{
    private const string ListaDeEnvios = "envios";

    private const int EnviosLeidos = 50;

    public IReadOnlyCollection<string> Listas { get; } = [ListaDeEnvios];

    public async Task<Resultado<IReadOnlyList<Sugerencia>>> Sugerir(PeticionDeSugerencias peticion, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(peticion);
        if (peticion.Lista != ListaDeEnvios)
        {
            return Resultado<IReadOnlyList<Sugerencia>>.Fallo(RechazosDeBusqueda.Campo("lista", ConstructorDeValidacion.FormatoInvalido));
        }

        if (await autorizador.ExigirLogisticaOAdministracion(cancelacion).ConfigureAwait(false) is { } rechazo)
        {
            return Resultado<IReadOnlyList<Sugerencia>>.Fallo(rechazo);
        }

        if (TextoBuscado.Leer(peticion.Texto).Texto is not { AdmiteSugerencias: true, PrefijoDeNumeroCorto: { } prefijo } texto)
        {
            return Resultado<IReadOnlyList<Sugerencia>>.Exito([]);
        }

        try
        {
            var listado = await envios.Listar(null, 1, EnviosLeidos, new CriterioDeEnvios(true, prefijo), cancelacion).ConfigureAwait(false);
            return Resultado<IReadOnlyList<Sugerencia>>.Exito(
            [
                .. listado.Envios.Select(e => NumerosDeLista.Corto(e.PedidoId)).Where(texto.EsComienzoDeNumero).Distinct(StringComparer.Ordinal)
                    .Take(ReglasDeBusqueda.MaximoDeSugerencias).Select(n => new Sugerencia(TipoDeSugerencia.NumeroDePedido, n)),
            ]);
        }
        catch (EnviosNoDisponiblesException)
        {
            return Resultado<IReadOnlyList<Sugerencia>>.Fallo(RechazosDeBusqueda.ServicioNoDisponible());
        }
    }
}
