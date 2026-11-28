using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary><see cref="IRutasEnPantalla"/> (<c>web-paneles-de-gestion</c> PNL-22): solo la administración central; las reglas de las rutas son del Inventario.</summary>
internal sealed class RutasDeLaGestion(AutorizadorDeLaGestion autorizador, IClienteDeGestionDelInventario inventario, IClienteDelInventario sucursales) : IRutasEnPantalla
{
    public async Task<Resultado<ListadoDeRutas>> Consultar(CancellationToken cancelacion = default)
    {
        var acceso = await autorizador.Exigir(cancelacion, RolesDeLaGestion.AdministradorCentral).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<ListadoDeRutas>.Fallo(acceso.Error!);
        }

        var definidas = inventario.ListarRutas(cancelacion);
        var consultadas = sucursales.ListarSucursales(cancelacion);
        await Task.WhenAll(definidas, consultadas).ConfigureAwait(false);
        var rutas = await definidas;
        var red = await consultadas;
        if (RespuestasDeLaGestion.ImpideLaPantalla(rutas) is { } impedimento)
        {
            return Resultado<ListadoDeRutas>.Fallo(impedimento);
        }

        var nombre = SucursalesDeLaRed.Nombres(red);
        var filas = RespuestasDeLaGestion.ABloque<IReadOnlyList<RutaDeGestion>, IReadOnlyList<FilaDeRuta>>(rutas, lista =>
            [.. lista.Where(r => r.Dias is not null).Select(r => new FilaDeRuta(
                new SucursalEnPantalla(r.CodigoDeOrigen, nombre(r.CodigoDeOrigen)), new SucursalEnPantalla(r.CodigoDeDestino, nombre(r.CodigoDeDestino)), r.Dias!.Value))]);
        return Resultado<ListadoDeRutas>.Exito(new ListadoDeRutas(filas, SucursalesDeLaRed.Opciones(red)));
    }

    public async Task<Resultado<EscrituraEnPantalla<RutaDefinida>>> Definir(DefinirRutaEnPantallaEntrada entrada, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        var acceso = await autorizador.Exigir(cancelacion, RolesDeLaGestion.AdministradorCentral).ConfigureAwait(false);
        if (!acceso.EsExito)
        {
            return Resultado<EscrituraEnPantalla<RutaDefinida>>.Fallo(acceso.Error!);
        }

        List<string> faltan = [];
        if (!AutorizadorDeLaGestion.EsUnCodigo(entrada.Origen))
        {
            faltan.Add("origen");
        }

        if (!AutorizadorDeLaGestion.EsUnCodigo(entrada.Destino))
        {
            faltan.Add("destino");
        }

        if (entrada.Dias is null)
        {
            faltan.Add("dias");
        }

        if (faltan.Count > 0)
        {
            return Escrita(EscrituraEnPantalla<RutaDefinida>.Rechazada(RechazosDeLaGestion.Invalido([.. faltan])));
        }

        var respuesta = await inventario.DefinirRuta(entrada.Origen!, entrada.Destino!, entrada.Dias!.Value, cancelacion).ConfigureAwait(false);
        if (respuesta.Exitosa)
        {
            return Escrita(EscrituraEnPantalla<RutaDefinida>.Aplicada(new RutaDefinida(entrada.Origen!, entrada.Destino!, entrada.Dias!.Value)));
        }

        if (respuesta.EstadoHttp is 401 or 403)
        {
            return Resultado<EscrituraEnPantalla<RutaDefinida>>.Fallo(RespuestasDeLaGestion.ImpideLaPantalla(respuesta)!);
        }

        return Escrita(respuesta.Estado == EstadoDeLlamadaAlInventario.NoDisponible
            ? EscrituraEnPantalla<RutaDefinida>.SinConfirmar()
            : EscrituraEnPantalla<RutaDefinida>.Rechazada(RechazosDeLaGestion.De(respuesta)));

        static Resultado<EscrituraEnPantalla<RutaDefinida>> Escrita(EscrituraEnPantalla<RutaDefinida> escritura) => Resultado<EscrituraEnPantalla<RutaDefinida>>.Exito(escritura);
    }
}
