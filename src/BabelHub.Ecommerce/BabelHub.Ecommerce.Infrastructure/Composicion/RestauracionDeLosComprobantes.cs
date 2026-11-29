using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.Ecommerce.Infrastructure.Composicion;

/// <summary>
/// El paso de restauración de los comprobantes tal como lo ve el ejecutor de pasos, que es un singleton: cada ejecución crea su alcance como «sistema», igual que los trabajos de fondo (CPB-30).
/// </summary>
public sealed class PasoDeRestauracionDeComprobantesEnAlcance(AlcanceComoSistema alcance) : IPasoDeRestauracion
{
    public int Orden => OrdenDePasoDeRestauracion.Pedidos;

    public string Nombre => PasoDeRestauracionDeComprobantes.NombreDelPaso;

    public Task<ResultadoDePaso> Ejecutar(CancellationToken cancelacion = default) =>
        alcance.Ejecutar((servicios, token) => servicios.GetRequiredService<PasoDeRestauracionDeComprobantes>().Ejecutar(token), cancelacion);
}

/// <summary>La reaplicación al restaurar de una anonimización pedida, para el reaplicador del registro: en su alcance y como «sistema».</summary>
public sealed class AplicadorDeAnonimizacionEnAlcance(AlcanceComoSistema alcance) : IAplicadorDeAnonimizacionDeComprobante
{
    public Task<ResultadoDeAplicacionDeSupresion> Aplicar(string identificadorOpaco, CancellationToken cancelacion = default) =>
        alcance.Ejecutar((servicios, token) => servicios.GetRequiredService<ReaplicarAnonimizacionDeComprobante>().Aplicar(identificadorOpaco, token), cancelacion);
}
