using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Domain.Pagos;

namespace BabelHub.Ecommerce.UnitTests.Pagos;

/// <summary><c>ecommerce-comprobantes</c> T13: la intención elimina los datos del comprobante a los 30 días y con la cuenta, con o sin contacto, y los conserva ante un rechazo que admite reintento (CPB-27).</summary>
public sealed class EliminacionDelComprobanteTests
{
    private static ComprobanteDeIntencion Boleta() => new(false, "Ana Pérez", DocumentoDeLaIntencion.Dni, "47474747", null, null, null);

    private static InstantaneaDeIntencion SoloDigital() =>
        InstantaneaDeIntencion.Crear(
            IntencionesDePrueba.Cuenta,
            TipoDeEntrega.SinEntrega,
            null,
            null,
            [IntencionesDePrueba.Digital()],
            Importe.Cero,
            Importe.De(25m),
            "huella-d",
            IntencionesDePrueba.Texto(),
            IntencionesDePrueba.Texto(),
            IntencionesDePrueba.Texto(),
            contacto: null,
            comprobante: Boleta());

    private static async Task<(EntornoDePagos Entorno, IntencionDePago Intencion)> Sembrada()
    {
        var e = new EntornoDePagos();
        var intencion = IntencionDePago.Crear(IntencionesDePrueba.PedidoId, SoloDigital(), null, IntencionesDePrueba.Inicio);
        await e.Repositorio.AgregarIntencion(intencion);
        return (e, intencion);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-27")]
    public async Task ALos30Dias_UnaCompraSinContactoPierdeSusDatos_SinAuditarUnContacto()
    {
        var (e, _) = await Sembrada();
        var purgar = new PurgarContactoDeIntenciones(e.Repositorio, e.Unidad, new BloqueoDeIntenciones(e.Repositorio, e.Cuenta), e.Auditoria, e.Alertas, e.Reloj);

        e.Reloj.Ahora = IntencionesDePrueba.Inicio.AddDays(29).AddHours(23);
        Assert.Equal(0, await purgar.Ejecutar(10));
        Assert.NotNull(e.Repositorio.Intenciones.Single().Comprobante);

        e.Reloj.Ahora = IntencionesDePrueba.Inicio.AddDays(30);
        Assert.Equal(1, await purgar.Ejecutar(10));

        Assert.Null(e.Repositorio.Intenciones.Single().Comprobante);
        Assert.Empty(e.Auditoria.Solicitudes);
        Assert.Equal(0, await purgar.Ejecutar(10));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-27")]
    public async Task AlCancelarLaCuenta_LaIntencionPierdeSusDatos_YSiNoPuedeLaCancelacionNoSigue()
    {
        var (e, _) = await Sembrada();
        var desvincular = new DesvincularPagosDeUnaCuenta(e.Repositorio, e.Auditoria, e.Reloj);
        e.Auditoria.Caida = true;

        await Assert.ThrowsAnyAsync<Exception>(() => e.Unidad.Ejecutar(async token =>
        {
            await desvincular.Aplicar(IntencionesDePrueba.Cuenta, Guid.NewGuid(), token);
            return true;
        }));
        Assert.NotNull(e.Repositorio.Intenciones.Single().Comprobante);

        e.Auditoria.Caida = false;
        await desvincular.Aplicar(IntencionesDePrueba.Cuenta, Guid.NewGuid());

        Assert.Null(e.Repositorio.Intenciones.Single().Comprobante);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-27")]
    public void ElReintentoAprobadoTrasUnRechazo_EntregaLosDatos()
    {
        var intencion = IntencionDePago.Crear(IntencionesDePrueba.PedidoId, SoloDigital(), null, IntencionesDePrueba.Inicio);
        intencion.IniciarCobro(IntencionesDePrueba.Inicio.AddSeconds(10));
        Assert.Equal(EstadoDeIntencion.Abierta, intencion.ResolverIntentoSinCobro(IntencionesDePrueba.Inicio.AddSeconds(20)));
        Assert.Equal(ValidacionDelCobro.Permitido, intencion.IniciarCobro(IntencionesDePrueba.Inicio.AddSeconds(30)));
        intencion.MarcarAprobada(IntencionesDePrueba.Inicio.AddSeconds(40));

        Assert.Equal("47474747", CompletarCompra.CompraAprobadaDe(intencion).Comprobante!.NumeroDeDocumento);
    }
}
