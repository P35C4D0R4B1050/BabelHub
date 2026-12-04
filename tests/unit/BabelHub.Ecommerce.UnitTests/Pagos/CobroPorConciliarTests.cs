using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pagos;
using static BabelHub.Ecommerce.UnitTests.Pagos.EntornoDePagosExtensiones;
using static BabelHub.Ecommerce.UnitTests.Pagos.InstantaneasDeCompraDePrueba;
using AppMedio = BabelHub.Ecommerce.Application.Pagos.MedioDePago;

namespace BabelHub.Ecommerce.UnitTests.Pagos;

/// <summary>
/// El cobro «por conciliar» (T58; PAG-58, PAG-67, PAG-68, D29): un cobro con importe o moneda divergentes que la pasarela confirma no vence, no se reembolsa solo, no confirma el pedido y solo lo cierra la administración
/// central con una acción auditada en la misma transacción.
/// </summary>
public sealed class CobroPorConciliarTests
{
    private static async Task<CobrarEntrada> Pedir(EntornoDePagos e)
    {
        var clave = (await e.EmitirClave.Ejecutar(new EmitirClaveDeIntentoEntrada(Pedido))).Valor;
        return new CobrarEntrada(Pedido, clave.Token, AppMedio.Yape, TokenDelMedioDePago.Crear("tkn_test_abc123XYZ"));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-50")]
    [InlineData("PEN", "139.99")]
    [InlineData("USD", "140.00")]
    public async Task Un_cobro_confirmado_por_otro_importe_o_moneda_pasa_de_inmediato_a_por_conciliar_y_no_confirma_el_pedido(string moneda, string importe)
    {
        var e = await ConIntencionLista();
        var cobrado = Importe.De(decimal.Parse(importe, System.Globalization.CultureInfo.InvariantCulture));
        e.Pasarela.Respuesta = s => ResultadoDeCobro.Aprobado("ORD-9", cobrado, moneda, s.ReferenciaOpaca);

        var resultado = await e.Cobrar.Ejecutar(await Pedir(e));

        Assert.True(resultado.EsExito);
        Assert.Equal(EstadoDelCobro.PendienteDeConfirmacion, resultado.Valor.Estado);
        var intento = (await e.Repositorio.ObtenerUltimoIntento(Pedido))!;
        Assert.Equal(EstadoDeIntento.PorConciliar, intento.Estado);
        Assert.Equal("ORD-9", intento.OrdenDeLaPasarela);
        Assert.Equal(cobrado, intento.ImporteCobrado);
        Assert.Equal(moneda, intento.MonedaCobrada);
        Assert.Empty(e.Confirmador.Llamadas);
        var auditoria = e.Auditoria.Solicitudes.Single(s => s.Accion.Identificador == "CobroResuelto");
        Assert.Equal("por_conciliar", auditoria.Detalle["resultado"]);
        Assert.Contains(auditoria.Detalle["duda"], new[] { "importe", "moneda" });
        Assert.DoesNotContain("ORD-9", string.Join(' ', auditoria.Detalle.Values), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-50")]
    public async Task Una_referencia_distinta_no_es_por_conciliar_y_solo_deja_el_cobro_pendiente_con_su_alerta()
    {
        var e = await ConIntencionLista();
        e.Pasarela.Respuesta = s => ResultadoDeCobro.Aprobado("ORD-ajena", s.Importe, "PEN", Guid.NewGuid());

        await e.Cobrar.Ejecutar(await Pedir(e));

        var intento = (await e.Repositorio.ObtenerUltimoIntento(Pedido))!;
        Assert.Equal(EstadoDeIntento.PendienteDeConfirmacion, intento.Estado);
        Assert.Contains(e.Alertas.Publicadas, a => a.Motivo == IniciarCobro.MotivoDeAlertaCobroDudoso);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-58")]
    [Trait("Criterio", "AC-PAG-63")]
    public async Task Un_cobro_por_conciliar_mantiene_la_intencion_con_cobro_y_el_carrito_bloqueado_porque_no_se_puede_reabrir()
    {
        var e = await ConIntencionLista();
        e.Pasarela.Respuesta = s => ResultadoDeCobro.Aprobado("ORD-9", Importe.De(150m), "PEN", s.ReferenciaOpaca);
        await e.Cobrar.Ejecutar(await Pedir(e));

        var intencion = (await e.Repositorio.ObtenerIntencion(Pedido, false))!;

        Assert.Equal(EstadoDeIntencion.ConCobro, intencion.Estado);
        Assert.Equal(ResultadoDeReapertura.ConIntentoActivo, intencion.Reabrir());
    }

    // ---------- El cierre manual ----------

    private static async Task<(EntornoDeConfirmacion E, CerrarCobroPorConciliar Cerrar)> ConUnCobroPorConciliar()
    {
        var e = await EntornoDeConfirmacion.ConIntentoIniciado();
        var intento = e.Intento;
        Assert.True(intento.MarcarPorConciliar("ORD-9", Importe.De(150m), "PEN", e.Entorno.Reloj.Ahora));
        await e.Entorno.Repositorio.GuardarIntento(intento);
        var cerrar = new CerrarCobroPorConciliar(e.Entorno.Autorizador, e.Entorno.Repositorio, e.Entorno.Unidad, new BloqueoDeIntenciones(e.Entorno.Repositorio, e.Entorno.Cuenta), e.Entorno.Auditoria, e.Entorno.Reloj);
        return (e, cerrar);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    [Trait("Criterio", "AC-PAG-63")]
    public async Task La_administracion_central_cierra_un_cobro_por_conciliar_con_su_motivo_auditado_y_la_intencion_deja_de_estar_con_cobro()
    {
        var (e, cerrar) = await ConUnCobroPorConciliar();
        var administrador = Guid.NewGuid();
        e.Entorno.Actor.Establecer(ActorActual.DeUsuario(administrador, "administrador-central"));

        var resultado = await cerrar.Ejecutar(new EntradaDeCerrarCobroPorConciliar(e.IntentoId, MotivoDeCierreDelCobro.ReembolsoImposible));

        Assert.True(resultado.EsExito);
        Assert.Equal(EstadoDeIntento.CerradoManualmente, e.Intento.Estado);
        Assert.Equal(MotivoDeCierreManual.ReembolsoImposible, e.Intento.MotivoDeCierre);
        Assert.Equal(administrador, e.Intento.CerradoPor);
        Assert.NotEqual(EstadoDeIntencion.ConCobro, e.Intencion.Estado);
        var auditoria = e.Entorno.Auditoria.Solicitudes.Single(s => s.Accion.Identificador == "CobroResuelto");
        Assert.Equal("cerrado_manual", auditoria.Detalle["resultado"]);
        Assert.Equal("reembolso_imposible", auditoria.Detalle["motivo"]);
        Assert.Contains(e.Entorno.Repositorio.AvisosACarrito, a => a.IntentoId == e.IntentoId && a.Transicion == TransicionDeAviso.Rechazado);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Un_cliente_o_un_anonimo_no_pueden_cerrar_un_cobro_por_conciliar()
    {
        var (e, cerrar) = await ConUnCobroPorConciliar();

        var comoCliente = await cerrar.Ejecutar(new EntradaDeCerrarCobroPorConciliar(e.IntentoId, MotivoDeCierreDelCobro.Reembolsado));

        Assert.False(comoCliente.EsExito);
        Assert.Equal(EstadoDeIntento.PorConciliar, e.Intento.Estado);
        Assert.DoesNotContain(e.Entorno.Auditoria.Solicitudes, s => s.Accion.Identificador == "CobroResuelto");
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Cerrar_dos_veces_o_cerrar_lo_que_no_esta_por_conciliar_o_no_existe_se_rechaza_sin_cambios()
    {
        var (e, cerrar) = await ConUnCobroPorConciliar();
        e.Entorno.Actor.Establecer(ActorActual.DeUsuario(Guid.NewGuid(), "administrador-central"));
        Assert.True((await cerrar.Ejecutar(new EntradaDeCerrarCobroPorConciliar(e.IntentoId, MotivoDeCierreDelCobro.ConciliadoConElPanel))).EsExito);

        var otraVez = await cerrar.Ejecutar(new EntradaDeCerrarCobroPorConciliar(e.IntentoId, MotivoDeCierreDelCobro.Reembolsado));
        var inexistente = await cerrar.Ejecutar(new EntradaDeCerrarCobroPorConciliar(Guid.NewGuid(), MotivoDeCierreDelCobro.Reembolsado));

        Assert.Equal(CategoriaDeError.Conflicto, otraVez.Error!.Categoria);
        Assert.Equal(CategoriaDeError.NoEncontrado, inexistente.Error!.Categoria);
        Assert.Equal(MotivoDeCierreManual.ConciliadoConElPanel, e.Intento.MotivoDeCierre);
        Assert.Single(e.Entorno.Auditoria.Solicitudes, s => s.Accion.Identificador == "CobroResuelto");
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Si_no_se_puede_auditar_el_cierre_no_se_aplica()
    {
        var (e, cerrar) = await ConUnCobroPorConciliar();
        e.Entorno.Actor.Establecer(ActorActual.DeUsuario(Guid.NewGuid(), "administrador-central"));
        e.Entorno.Auditoria.Caida = true;

        await Assert.ThrowsAnyAsync<Exception>(() => cerrar.Ejecutar(new EntradaDeCerrarCobroPorConciliar(e.IntentoId, MotivoDeCierreDelCobro.Reembolsado)));

        Assert.Equal(EstadoDeIntento.PorConciliar, e.Intento.Estado);
        Assert.Equal(EstadoDeIntencion.ConCobro, e.Intencion.Estado);
    }

    // ---------- El reembolso desde el sistema (PAG-67, AC-PAG-59) ----------

    private static async Task<(EntornoDeConfirmacion E, ReembolsarCobroPorConciliar Reembolsar)> ParaReembolsar()
    {
        var (e, _) = await ConUnCobroPorConciliar();
        var reembolsar = new ReembolsarCobroPorConciliar(e.Entorno.Autorizador, e.Entorno.Repositorio, e.Entorno.Unidad, new BloqueoDeIntenciones(e.Entorno.Repositorio, e.Entorno.Cuenta), e.Entorno.Pasarela, e.Entorno.Auditoria, e.Entorno.Reloj, OpcionesDelCobro.PorDefecto);
        return (e, reembolsar);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    [Trait("Criterio", "AC-PAG-63")]
    public async Task Reembolsar_pide_a_la_pasarela_exactamente_lo_que_cobro_con_la_clave_del_intento_y_solo_entonces_cierra_el_cobro()
    {
        var (e, reembolsar) = await ParaReembolsar();
        e.Entorno.Actor.Establecer(ActorActual.DeUsuario(Guid.NewGuid(), "administrador-central"));

        var resultado = await reembolsar.Ejecutar(e.IntentoId);

        Assert.True(resultado.EsExito);
        var pedido = Assert.Single(e.Entorno.Pasarela.Reembolsos);
        Assert.Equal((ReembolsarCobroPorConciliar.ClaveDeIdempotencia(e.IntentoId), "ORD-9", 150m), (pedido.ReembolsoId, pedido.Cargo, pedido.Monto.Valor));
        Assert.Equal(0, e.Entorno.Pasarela.ReembolsosDentroDeUnaTransaccion);
        Assert.Equal(EstadoDeIntento.CerradoManualmente, e.Intento.Estado);
        Assert.Equal(MotivoDeCierreManual.Reembolsado, e.Intento.MotivoDeCierre);
        var auditoria = e.Entorno.Auditoria.Solicitudes.Single(s => s.Accion.Identificador == "CobroResuelto" && s.Detalle["resultado"] == "cerrado_manual");
        Assert.Equal(ReembolsarCobroPorConciliar.MotivoDeAuditoria, auditoria.Detalle["motivo"]);
        var solicitud = e.Entorno.Auditoria.Solicitudes.Single(s => s.Accion.Identificador == "CobroResuelto" && s.Detalle["resultado"] == "pendiente");
        Assert.Equal(ReembolsarCobroPorConciliar.MotivoDeSolicitud, solicitud.Detalle["motivo"]);
        Assert.Contains(e.Entorno.Repositorio.AvisosACarrito, a => a.IntentoId == e.IntentoId && a.Transicion == TransicionDeAviso.Rechazado);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Un_doble_clic_en_reembolsar_no_reembolsa_dos_veces_ni_falla()
    {
        var (e, reembolsar) = await ParaReembolsar();
        e.Entorno.Actor.Establecer(ActorActual.DeUsuario(Guid.NewGuid(), "administrador-central"));

        var primero = await reembolsar.Ejecutar(e.IntentoId);
        var segundo = await reembolsar.Ejecutar(e.IntentoId);

        Assert.True(primero.EsExito);
        Assert.True(segundo.EsExito);
        Assert.Single(e.Entorno.Pasarela.Reembolsos);
        Assert.Single(e.Entorno.Auditoria.Solicitudes, s => s.Accion.Identificador == "CobroResuelto" && s.Detalle["resultado"] == "cerrado_manual");
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-59")]
    [InlineData("Rechazado", CategoriaDeError.Conflicto)]
    [InlineData("NoSoportado", CategoriaDeError.Conflicto)]
    [InlineData("SinRespuesta", CategoriaDeError.NoDisponible)]
    public async Task Si_la_pasarela_no_puede_reembolsar_el_cobro_sigue_por_conciliar_y_solo_admite_el_cierre_manual(string tipo, CategoriaDeError categoria)
    {
        var (e, reembolsar) = await ParaReembolsar();
        e.Entorno.Actor.Establecer(ActorActual.DeUsuario(Guid.NewGuid(), "administrador-central"));
        var respuesta = Enum.Parse<TipoDeResultadoDeReembolsoEnPasarela>(tipo) switch
        {
            TipoDeResultadoDeReembolsoEnPasarela.Rechazado => ResultadoDeReembolsoEnPasarela.Rechazado,
            TipoDeResultadoDeReembolsoEnPasarela.NoSoportado => ResultadoDeReembolsoEnPasarela.NoSoportado,
            _ => ResultadoDeReembolsoEnPasarela.SinRespuesta,
        };
        e.Entorno.Pasarela.RespuestaDeReembolso = _ => respuesta;

        var resultado = await reembolsar.Ejecutar(e.IntentoId);

        Assert.Equal(categoria, resultado.Error!.Categoria);
        Assert.Equal(EstadoDeIntento.PorConciliar, e.Intento.Estado);
        // La solicitud queda auditada antes de pedirla (AGENTS §4), pero sin cierre.
        Assert.DoesNotContain(e.Entorno.Auditoria.Solicitudes, s => s.Accion.Identificador == "CobroResuelto" && s.Detalle["resultado"] == "cerrado_manual");
        Assert.Single(e.Entorno.Auditoria.Solicitudes, s => s.Accion.Identificador == "CobroResuelto" && s.Detalle["motivo"] == ReembolsarCobroPorConciliar.MotivoDeSolicitud);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Si_la_pasarela_lanza_el_cobro_sigue_por_conciliar()
    {
        var (e, reembolsar) = await ParaReembolsar();
        e.Entorno.Actor.Establecer(ActorActual.DeUsuario(Guid.NewGuid(), "administrador-central"));
        e.Entorno.Pasarela.ReembolsarLanza = true;

        var resultado = await reembolsar.Ejecutar(e.IntentoId);

        Assert.Equal(CategoriaDeError.NoDisponible, resultado.Error!.Categoria);
        Assert.Equal(EstadoDeIntento.PorConciliar, e.Intento.Estado);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Solo_la_administracion_central_reembolsa_y_un_cobro_inexistente_no_se_reembolsa()
    {
        var (e, reembolsar) = await ParaReembolsar();

        var comoCliente = await reembolsar.Ejecutar(e.IntentoId);
        e.Entorno.Actor.Establecer(ActorActual.DeUsuario(Guid.NewGuid(), "administrador-central"));
        var inexistente = await reembolsar.Ejecutar(Guid.NewGuid());

        Assert.False(comoCliente.EsExito);
        Assert.Equal(CategoriaDeError.NoEncontrado, inexistente.Error!.Categoria);
        Assert.Empty(e.Entorno.Pasarela.Reembolsos);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Si_no_se_puede_auditar_la_solicitud_no_se_pide_el_reembolso_a_la_pasarela()
    {
        var (e, reembolsar) = await ParaReembolsar();
        e.Entorno.Actor.Establecer(ActorActual.DeUsuario(Guid.NewGuid(), "administrador-central"));
        e.Entorno.Auditoria.Caida = true;

        await Assert.ThrowsAnyAsync<Exception>(() => reembolsar.Ejecutar(e.IntentoId));

        Assert.Empty(e.Entorno.Pasarela.Reembolsos);
        Assert.Equal(EstadoDeIntento.PorConciliar, e.Intento.Estado);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-59")]
    [Trait("Criterio", "AC-PAG-63")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cerrar_un_cobro_por_conciliar_no_suelta_la_intencion_ni_el_checkout_si_otro_intento_esta_en_curso(bool conReembolso)
    {
        var (e, cerrar) = await ConUnCobroPorConciliar();
        var otro = IntentoDeCobro.Iniciar(Guid.NewGuid(), e.Intento.IntencionId, Domain.Pagos.MedioDePago.Yape, Importe.De(140m), e.Entorno.Reloj.Ahora);
        await e.Entorno.Repositorio.AgregarIntento(otro);
        e.Entorno.Actor.Establecer(ActorActual.DeUsuario(Guid.NewGuid(), "administrador-central"));
        var estadoAntes = e.Intencion.Estado;

        var resultado = conReembolso
            ? await new ReembolsarCobroPorConciliar(e.Entorno.Autorizador, e.Entorno.Repositorio, e.Entorno.Unidad, new BloqueoDeIntenciones(e.Entorno.Repositorio, e.Entorno.Cuenta), e.Entorno.Pasarela, e.Entorno.Auditoria, e.Entorno.Reloj, OpcionesDelCobro.PorDefecto).Ejecutar(e.IntentoId)
            : await cerrar.Ejecutar(new EntradaDeCerrarCobroPorConciliar(e.IntentoId, MotivoDeCierreDelCobro.ConciliadoConElPanel));

        Assert.True(resultado.EsExito);
        Assert.Equal(EstadoDeIntento.CerradoManualmente, e.Intento.Estado);
        Assert.Equal(estadoAntes, e.Intencion.Estado);
        Assert.DoesNotContain(e.Entorno.Repositorio.AvisosACarrito, a => a.IntentoId == e.IntentoId && a.Transicion == TransicionDeAviso.Rechazado);
    }
}
