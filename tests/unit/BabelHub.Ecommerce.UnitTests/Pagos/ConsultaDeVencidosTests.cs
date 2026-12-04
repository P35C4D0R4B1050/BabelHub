using BabelHub.Ecommerce.Domain.Pagos;
using static BabelHub.Ecommerce.UnitTests.Pagos.IntencionesDePrueba;

namespace BabelHub.Ecommerce.UnitTests.Pagos;

/// <summary>
/// Sin webhooks, un pago que vence a los 30 minutos se sigue consultando cada hora hasta 24 horas desde su vencimiento (T68; PAG-69, D33): un aprobado tardío entra como cobro sobrante (PAG-15) y se reembolsa.
/// </summary>
public sealed class ConsultaDeVencidosTests
{
    private static readonly Guid IntentoId = Guid.Parse("55555555-5555-5555-5555-555555555555");

    private static (IntentoDeCobro Intento, DateTimeOffset VencioEn) Vencido()
    {
        var intento = IntentoDeCobro.Iniciar(IntentoId, PedidoId, MedioDePago.Tarjeta, Importe.De(140m), Inicio);
        intento.MarcarPendiente(Inicio.AddSeconds(10));
        var vencioEn = Inicio.AddMinutes(30);
        Assert.True(intento.Vencer(vencioEn));
        return (intento, vencioEn);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-61")]
    public void Un_pago_vencido_se_consulta_cada_minuto_los_primeros_quince_minutos_y_despues_cada_hora()
    {
        var (intento, vencioEn) = Vencido();

        Assert.True(intento.DebeConsultar(vencioEn.AddMinutes(1)));
        intento.RegistrarConsulta(vencioEn.AddMinutes(14));

        Assert.False(intento.DebeConsultar(vencioEn.AddMinutes(20)), "pasados los 15 minutos ya no se consulta cada minuto");
        Assert.False(intento.DebeConsultar(vencioEn.AddMinutes(14 + 59)), "antes de una hora desde la última consulta no toca");
        Assert.True(intento.DebeConsultar(vencioEn.AddMinutes(14 + 60)));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-61")]
    public void La_consulta_horaria_llega_hasta_las_veinticuatro_horas_del_vencimiento_y_no_mas()
    {
        var (intento, vencioEn) = Vencido();
        intento.RegistrarConsulta(vencioEn.AddHours(22));

        Assert.True(intento.DebeConsultar(vencioEn.AddHours(23).AddMinutes(1)));
        Assert.True(intento.DebeConsultar(vencioEn.AddHours(24)));
        Assert.False(intento.DebeConsultar(vencioEn.AddHours(24).AddMinutes(1)));
        Assert.False(intento.EsConciliable(vencioEn.AddHours(24).AddMinutes(1)));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-61")]
    public void Un_vencido_sin_ninguna_consulta_se_consulta_en_cuanto_toca()
    {
        var (intento, vencioEn) = Vencido();

        Assert.True(intento.DebeConsultar(vencioEn.AddHours(5)));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-61")]
    public void Un_aprobado_tardio_de_un_vencido_es_un_cobro_sobrante_que_solo_se_reembolsa()
    {
        var (intento, vencioEn) = Vencido();

        var resultado = intento.AplicarAprobacion("ORD-9", vencioEn.AddMinutes(60), laIntencionLaAcepta: true);

        Assert.Equal(ResultadoDeAprobacion.Sobrante, resultado);
        Assert.Equal(EstadoDeIntento.AprobadoSobrante, intento.Estado);
        Assert.False(intento.EsActivo);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-61")]
    public void Un_pago_rechazado_no_se_consulta_cada_hora()
    {
        var intento = IntentoDeCobro.Iniciar(IntentoId, PedidoId, MedioDePago.Tarjeta, Importe.De(140m), Inicio);
        Assert.True(intento.MarcarRechazado(MotivoDeRechazo.Otro, Inicio.AddSeconds(5)));

        Assert.False(intento.DebeConsultar(Inicio.AddHours(3)));
    }
}
