using BabelHub.Ecommerce.Domain.Pagos;
using static BabelHub.Ecommerce.UnitTests.Pagos.IntencionesDePrueba;

namespace BabelHub.Ecommerce.UnitTests.Pagos;

/// <summary>El cobro «por conciliar» y su cierre manual (T56; PAG-58, PAG-67, D29): un cobro divergente que la pasarela confirma no vence ni se reembolsa solo.</summary>
public sealed class IntentoPorConciliarTests
{
    private static readonly Guid IntentoId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid Administrador = Guid.Parse("99999999-9999-9999-9999-999999999999");

    private static IntentoDeCobro Pendiente()
    {
        var intento = IntentoDeCobro.Iniciar(IntentoId, PedidoId, MedioDePago.Tarjeta, Importe.De(140m), Inicio);
        Assert.True(intento.MarcarPendiente(Inicio.AddSeconds(10)));
        return intento;
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-58")]
    public void Un_cobro_divergente_confirmado_pasa_de_inmediato_a_por_conciliar_con_lo_que_cobro_la_pasarela()
    {
        var intento = Pendiente();

        Assert.True(intento.MarcarPorConciliar("ORD-1", Importe.De(150m), "PEN", Inicio.AddMinutes(1)));

        Assert.Equal(EstadoDeIntento.PorConciliar, intento.Estado);
        Assert.Equal("ORD-1", intento.OrdenDeLaPasarela);
        Assert.Equal(Importe.De(150m), intento.ImporteCobrado);
        Assert.Equal("PEN", intento.MonedaCobrada);
        Assert.Equal(Inicio.AddMinutes(1), intento.ResueltoEn);
        Assert.False(intento.EsActivo);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-58")]
    public void Un_cobro_por_conciliar_no_vence_no_se_rechaza_y_no_se_vuelve_a_consultar()
    {
        var intento = Pendiente();
        intento.MarcarPorConciliar("ORD-1", Importe.De(150m), "PEN", Inicio.AddMinutes(1));
        var muchoDespues = Inicio.AddDays(3);

        Assert.False(intento.Vencer(muchoDespues));
        Assert.False(intento.MarcarRechazado(MotivoDeRechazo.Otro, muchoDespues));
        Assert.False(intento.DebeVencer(Inicio.AddMinutes(30), muchoDespues));
        Assert.False(intento.DebeConsultar(muchoDespues));
        Assert.False(intento.EsConciliable(muchoDespues));
        Assert.False(intento.MarcarPendiente(muchoDespues));
        Assert.Equal(EstadoDeIntento.PorConciliar, intento.Estado);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-58")]
    public void Un_intento_ya_vencido_que_la_pasarela_cobra_tarde_con_otro_importe_tambien_pasa_a_por_conciliar()
    {
        var intento = Pendiente();
        Assert.True(intento.Vencer(Inicio.AddMinutes(30)));

        Assert.True(intento.MarcarPorConciliar("ORD-2", Importe.De(139m), "PEN", Inicio.AddMinutes(90)));

        Assert.Equal(EstadoDeIntento.PorConciliar, intento.Estado);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-58")]
    public void Marcar_por_conciliar_es_idempotente_y_no_toca_un_cobro_aprobado()
    {
        var intento = Pendiente();
        Assert.True(intento.MarcarPorConciliar("ORD-1", Importe.De(150m), "PEN", Inicio.AddMinutes(1)));
        Assert.False(intento.MarcarPorConciliar("ORD-1", Importe.De(150m), "PEN", Inicio.AddMinutes(2)));
        Assert.Equal(Inicio.AddMinutes(1), intento.ResueltoEn);

        var aprobado = Pendiente();
        Assert.Equal(ResultadoDeAprobacion.Aprobado, aprobado.AplicarAprobacion("ch_1", Inicio.AddMinutes(1), laIntencionLaAcepta: true));
        Assert.False(aprobado.MarcarPorConciliar("ORD-3", Importe.De(150m), "PEN", Inicio.AddMinutes(2)));
        Assert.Equal(EstadoDeIntento.Aprobado, aprobado.Estado);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-58")]
    [InlineData("", "PEN")]
    [InlineData("ORD-1", "")]
    public void Por_conciliar_exige_la_orden_y_la_moneda_que_cobro_la_pasarela(string orden, string moneda)
    {
        var intento = Pendiente();

        Assert.Throws<ArgumentException>(() => intento.MarcarPorConciliar(orden, Importe.De(150m), moneda, Inicio.AddMinutes(1)));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public void El_cierre_manual_solo_vale_para_un_cobro_por_conciliar_y_guarda_motivo_actor_y_hora()
    {
        var intento = Pendiente();
        Assert.False(intento.CerrarManualmente(MotivoDeCierreManual.ReembolsoImposible, Administrador, Inicio.AddHours(1)));
        Assert.Equal(EstadoDeIntento.PendienteDeConfirmacion, intento.Estado);

        intento.MarcarPorConciliar("ORD-1", Importe.De(150m), "PEN", Inicio.AddMinutes(1));
        Assert.True(intento.CerrarManualmente(MotivoDeCierreManual.ReembolsoImposible, Administrador, Inicio.AddHours(1)));

        Assert.Equal(EstadoDeIntento.CerradoManualmente, intento.Estado);
        Assert.Equal(MotivoDeCierreManual.ReembolsoImposible, intento.MotivoDeCierre);
        Assert.Equal(Administrador, intento.CerradoPor);
        Assert.Equal(Inicio.AddHours(1), intento.CerradoEn);
        Assert.False(intento.EsActivo);
        Assert.False(intento.CerrarManualmente(MotivoDeCierreManual.ConciliadoConElPanel, Administrador, Inicio.AddHours(2)));
        Assert.Equal(MotivoDeCierreManual.ReembolsoImposible, intento.MotivoDeCierre);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public void El_cierre_manual_exige_un_actor()
    {
        var intento = Pendiente();
        intento.MarcarPorConciliar("ORD-1", Importe.De(150m), "PEN", Inicio.AddMinutes(1));

        Assert.Throws<ArgumentException>(() => intento.CerrarManualmente(MotivoDeCierreManual.Reembolsado, Guid.Empty, Inicio.AddHours(1)));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-50")]
    public void Un_aprobado_con_otro_importe_lleva_lo_que_cobro_la_pasarela_para_conciliar_y_uno_correcto_no()
    {
        var intento = IntentoDeCobro.Iniciar(IntentoId, PedidoId, MedioDePago.Tarjeta, Importe.De(140m), Inicio);

        var divergente = ResultadoDeCobro.Aprobado("ORD-1", Importe.De(150m), "PEN", IntentoId).Validar(intento);
        var correcto = ResultadoDeCobro.Aprobado("ORD-1", Importe.De(140m), "PEN", IntentoId).Validar(intento);
        var otraReferencia = ResultadoDeCobro.Aprobado("ORD-1", Importe.De(140m), "PEN", Guid.NewGuid()).Validar(intento);

        Assert.True(divergente.RequiereConciliacionManual);
        Assert.Equal("ORD-1", divergente.OrdenCobrada);
        Assert.Equal(Importe.De(150m), divergente.ImporteCobrado);
        Assert.Equal("PEN", divergente.MonedaCobrada);
        Assert.Null(correcto.ImporteCobrado);
        Assert.Null(otraReferencia.OrdenCobrada);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-02")]
    public void El_texto_de_un_intento_por_conciliar_no_lleva_la_orden_ni_el_importe_cobrado()
    {
        var intento = Pendiente();
        intento.MarcarPorConciliar("ORD-SECRETA", Importe.De(151.23m), "PEN", Inicio.AddMinutes(1));

        var texto = intento.ToString();

        Assert.DoesNotContain("ORD-SECRETA", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("151", texto, StringComparison.Ordinal);
    }
}
