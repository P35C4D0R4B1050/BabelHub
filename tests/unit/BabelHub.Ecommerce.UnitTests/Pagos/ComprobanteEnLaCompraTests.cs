using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pagos;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Pagos;

/// <summary><c>ecommerce-comprobantes</c> T12: los datos del comprobante se congelan en la intención, se entregan en la confirmación sin ir a la pasarela, y los reembolsos completados se entregan por páginas (CPB-03, CPB-19).</summary>
public sealed class ComprobanteEnLaCompraTests
{
    private const string Documento = "47474747";

    private static InstantaneaDeCompra Instantanea(DatosDeComprobante? comprobante) =>
        new(
            IntencionesDePrueba.PedidoId,
            IntencionesDePrueba.Cuenta,
            TipoDeEntregaDeCompra.Digital,
            null,
            null,
            25m,
            0m,
            25m,
            null,
            [
                new AceptacionDeCompra(TextoLegalDeCompra.Terminos, "t-1", IntencionesDePrueba.Inicio),
                new AceptacionDeCompra(TextoLegalDeCompra.Privacidad, "p-1", IntencionesDePrueba.Inicio),
                new AceptacionDeCompra(TextoLegalDeCompra.ReembolsoDigital, "r-1", IntencionesDePrueba.Inicio),
            ],
            [new LineaDeInstantanea(IntencionesDePrueba.LineaDigital, Guid.NewGuid(), true, "Rayuela", "9780306406164", 1, 25m, 25m, null, null, null)],
            "huella-c",
            null,
            comprobante);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "AC-CPB-03")]
    public void LaCompraAprobada_LlevaLosDatosCongelados(bool factura)
    {
        var datos = factura
            ? DatosDeComprobante.Factura("20123456786", "Librería S. A.", "Jr. Lima 123, Ayacucho")
            : DatosDeComprobante.Boleta("Ana Pérez", TipoDeDocumentoDeCompra.CarneDeExtranjeria, Documento);
        var intencion = IntencionDePago.Crear(IntencionesDePrueba.PedidoId, MapeoDeInstantaneas.ADominio(Instantanea(datos), "huella-c"), null, IntencionesDePrueba.Inicio);
        intencion.IniciarCobro(IntencionesDePrueba.Inicio.AddSeconds(1));
        intencion.MarcarAprobada(IntencionesDePrueba.Inicio.AddSeconds(2));

        var compra = CompletarCompra.CompraAprobadaDe(intencion);

        var entregado = compra.Comprobante!;
        Assert.False(compra.CompraAnterior);
        Assert.Equal(
            (datos.Tipo, datos.Nombre, datos.TipoDeDocumento, datos.NumeroDeDocumento, datos.Ruc, datos.RazonSocial, datos.DireccionFiscal),
            (entregado.Tipo, entregado.Nombre, entregado.TipoDeDocumento, entregado.NumeroDeDocumento, entregado.Ruc, entregado.RazonSocial, entregado.DireccionFiscal));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-23")]
    public void UnaCompraSinDatos_SeEntregaSinEllos()
    {
        var intencion = IntencionDePago.Crear(IntencionesDePrueba.PedidoId, MapeoDeInstantaneas.ADominio(Instantanea(null), "huella-c"), null, IntencionesDePrueba.Inicio);
        intencion.IniciarCobro(IntencionesDePrueba.Inicio.AddSeconds(1));
        intencion.MarcarAprobada(IntencionesDePrueba.Inicio.AddSeconds(2));

        Assert.Null(CompletarCompra.CompraAprobadaDe(intencion).Comprobante);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-03")]
    public void NingunaSolicitudALaPasarela_PuedeLlevarLosDatosDelComprobante()
    {
        var vistos = new HashSet<Type>();
        var pendientes = new Stack<Type>(typeof(IPasarelaDePago).GetMethods().SelectMany(m => m.GetParameters()).Select(p => p.ParameterType));
        while (pendientes.TryPop(out var tipo))
        {
            if (!vistos.Add(tipo) || tipo.Assembly != typeof(IPasarelaDePago).Assembly && tipo.Assembly != typeof(IntencionDePago).Assembly)
            {
                continue;
            }

            foreach (var propiedad in tipo.GetProperties())
            {
                pendientes.Push(propiedad.PropertyType);
            }
        }

        Assert.DoesNotContain(typeof(DatosDeComprobante), vistos);
        Assert.DoesNotContain(typeof(ComprobanteDeIntencion), vistos);
        Assert.DoesNotContain(typeof(IntencionDePago), vistos);
    }

    private sealed class LecturasEnMemoria(IReadOnlyList<Reembolso> reembolsos) : ILecturasDeReembolsosCompletados
    {
        public Task<IReadOnlyList<Reembolso>> CompletadosDeLoComprado(Guid? despuesDe, int maximo, CancellationToken cancelacion = default) =>
            Task.FromResult<IReadOnlyList<Reembolso>>([.. reembolsos.Where(r => despuesDe is null || r.Id.CompareTo(despuesDe.Value) > 0).OrderBy(r => r.Id).Take(maximo)]);
    }

    private static Reembolso Completado(int numero)
    {
        var reembolso = Reembolso.Crear(
            new Guid(numero, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1),
            OrigenDeReembolso.Anulacion,
            $"anul:{numero}",
            IntencionesDePrueba.PedidoId,
            Guid.NewGuid(),
            [new LineaDeReembolso(IntencionesDePrueba.LineaImpresa, Importe.De(50m))],
            Importe.De(5m),
            IntencionesDePrueba.Inicio);
        Assert.True(reembolso.Reclamar(IntencionesDePrueba.Inicio));
        Assert.True(reembolso.MarcarReembolsado("re_1", IntencionesDePrueba.Inicio.AddMinutes(numero)));
        return reembolso;
    }

    private static ReembolsosDeLoCompradoDeLaAplicacion Caso(ActorDePrueba actor, DenegacionesDelCatalogoEspia denegaciones, params Reembolso[] reembolsos) =>
        new(actor, denegaciones, new LecturasEnMemoria(reembolsos), new UnidadDeTrabajoReversible());

    [Fact]
    [Trait("Criterio", "AC-CPB-19")]
    public async Task LosReembolsosCompletados_SeEntreganPorPaginas_SinDatosDePago()
    {
        var caso = Caso(ActorDePrueba.DelSistema(), new DenegacionesDelCatalogoEspia(), Completado(3), Completado(1), Completado(2));

        var primera = (await caso.Listar(null, 2)).Valor;
        var segunda = (await caso.Listar(primera.Siguiente, 2)).Valor;

        Assert.Equal(2, primera.Reembolsos.Count);
        Assert.Equal(primera.Reembolsos[^1].ReembolsoId, primera.Siguiente);
        Assert.Single(segunda.Reembolsos);
        Assert.Null(segunda.Siguiente);
        var uno = primera.Reembolsos[0];
        Assert.Equal((IntencionesDePrueba.PedidoId, 55m, 5m, IntencionesDePrueba.Inicio.AddMinutes(1)), (uno.PedidoId, uno.Importe, uno.Envio, uno.CompletadoEn));
        Assert.Equal([new LineaReembolsada(IntencionesDePrueba.LineaImpresa, 50m)], uno.Lineas);
    }

    [Fact]
    public async Task SoloElSistemaLosLee_YElTamanoSeAcota()
    {
        var denegaciones = new DenegacionesDelCatalogoEspia();

        var ajeno = await Caso(ActorDePrueba.DeAdministradorCentral(), denegaciones).Listar(null);
        var grande = await Caso(ActorDePrueba.DelSistema(), denegaciones).Listar(null, IReembolsosCompletados.TamanoMaximoDePagina + 1);

        Assert.Equal(CategoriaDeError.Prohibido, ajeno.Error!.Categoria);
        Assert.Single(denegaciones.Eventos);
        Assert.Equal(CategoriaDeError.Validacion, grande.Error!.Categoria);
    }
}
