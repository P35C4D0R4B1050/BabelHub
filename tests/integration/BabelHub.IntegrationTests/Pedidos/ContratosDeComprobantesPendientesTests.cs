using System.Text.Json;
using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Composicion;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Pedidos;

/// <summary>Los contratos entre módulos de <c>ecommerce-comprobantes</c> (T02, plan §4) mientras no existan sus implementaciones: fallan cerrado, nunca se componen en producción y no imprimen datos personales.</summary>
public sealed class ContratosDeComprobantesPendientesTests
{
    private static readonly Type[] Contratos =
    [
        typeof(IReglasDelComprobante),
        typeof(IReembolsosCompletados),
        typeof(IComprobantesDelPedido),
        typeof(ILecturaDeSolicitudesDeDatos),
        typeof(IAplicadorDeAnonimizacionDeComprobante),
    ];

    private static ServiceProvider Componer() => new ServiceCollection().AgregarContratosPendientesDeLosComprobantes(esProduccion: false).BuildServiceProvider();

    private static void NoDisponible<T>(Resultado<T> resultado)
    {
        Assert.False(resultado.EsExito);
        Assert.Equal(CategoriaDeError.NoDisponible, resultado.Error!.Categoria);
    }

    [Fact]
    public void EnProduccion_NoSeComponeNingunDoble_YNuncaPisanUnaImplementacionRegistrada()
    {
        var produccion = new ServiceCollection().AgregarContratosPendientesDeLosComprobantes(esProduccion: true);
        var propia = new ServiceCollection().AddSingleton<IReglasDelComprobante, ReglasDePrueba>().AgregarContratosPendientesDeLosComprobantes(esProduccion: false);

        Assert.Empty(produccion);
        Assert.IsType<ReglasDePrueba>(propia.BuildServiceProvider().GetRequiredService<IReglasDelComprobante>());
        Assert.All(Contratos, c => Assert.Single(propia, s => s.ServiceType == c));
    }

    [Fact]
    public async Task LosDobles_FallanCerrado_SinInventarDocumentosNiExitos()
    {
        await using var servicios = Componer();
        var documentos = servicios.GetRequiredService<IComprobantesDelPedido>();

        NoDisponible(servicios.GetRequiredService<IReglasDelComprobante>().Validar(DatosDeComprobante.Boleta("Ana", TipoDeDocumentoDeCompra.Dni, "12345678")));
        NoDisponible(await servicios.GetRequiredService<IReembolsosCompletados>().Listar(null));
        NoDisponible(await documentos.Listar(Guid.NewGuid()));
        NoDisponible(await documentos.Abrir(Guid.NewGuid(), Guid.NewGuid()));
        NoDisponible(await documentos.Verificar("0123456789abcdef0123456789abcdef"));
        NoDisponible(await documentos.NotasPendientes());
        NoDisponible(await documentos.Anonimizar(Guid.NewGuid(), "B001-1"));
        NoDisponible(await servicios.GetRequiredService<ILecturaDeSolicitudesDeDatos>().Leer(Guid.NewGuid()));
        Assert.Equal(ResultadoDeAplicacionDeSupresion.Fallida, await servicios.GetRequiredService<IAplicadorDeAnonimizacionDeComprobante>().Aplicar("opaco"));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-22")]
    public void LosDatosDelComprobante_NoSeImprimenNiSeSerializan()
    {
        const string Secreto = "valor-secreto";
        object[] datos =
        [
            DatosDeComprobante.Boleta(Secreto, TipoDeDocumentoDeCompra.Dni, Secreto),
            DatosDeComprobante.Factura(Secreto, Secreto, Secreto),
            new AdquirenteDeDocumento(Secreto, TipoDeDocumentoDeCompra.Dni, Secreto, Secreto, Secreto, Secreto, Secreto),
        ];

        Assert.All(datos, d =>
        {
            Assert.DoesNotContain(Secreto, d.ToString()!, StringComparison.Ordinal);
            Assert.DoesNotContain(Secreto, JsonSerializer.Serialize(d, d.GetType()), StringComparison.Ordinal);
        });
        Assert.DoesNotContain(Secreto, new VerificacionDeDocumento(ClaseDeDocumento.Boleta, "B001-1", default, 1m, EstadoDeDocumento.Vigente, null).ToString() + new DocumentoDelTitular(Guid.NewGuid(), Guid.NewGuid()), StringComparison.Ordinal);
    }

    private sealed class ReglasDePrueba : IReglasDelComprobante
    {
        public Resultado<ValidacionDeComprobante> Validar(DatosDeComprobante datos) => Resultado<ValidacionDeComprobante>.Exito(new ValidacionDeComprobante(datos, []));
    }
}
