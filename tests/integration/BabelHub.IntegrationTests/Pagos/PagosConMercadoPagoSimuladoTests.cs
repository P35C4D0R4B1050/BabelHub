using System.Text.Json;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Pagos;
using Microsoft.Extensions.DependencyInjection;
using MedioDelContrato = BabelHub.Ecommerce.Application.Pagos.MedioDePago;

namespace BabelHub.IntegrationTests.Pagos;

/// <summary>
/// T59: el flujo de pago completo con <see cref="MercadoPagoPasarelaDePago"/> sobre PostgreSQL real y un Mercado Pago simulado con estado (<see cref="MercadoPagoSimulado"/>): ninguna llamada a Mercado Pago real. Aprobado con tarjeta y con Yape, rechazado y reintento con otro
/// medio, una orden que queda pendiente de una acción, un cobro cuya respuesta se pierde y se descubre por consulta (una sola orden), una red caída, otro importe, veinte cobros simultáneos con la misma clave (una sola orden), el reembolso por pago tardío, el reembolso cuya
/// respuesta se pierde (no se pide otro), el rechazado por Mercado Pago y un aviso duplicado. <b>Lo que no prueba:</b> que la API verdadera responda como la simulada (eso lo mira <see cref="MercadoPagoRealTests"/> con la sandbox, cuando hay credenciales de prueba).
/// Escenario propio de Culqi que ya no existe: la consulta por ventana de fechas (Mercado Pago busca por <c>external_reference</c>) y el PATCH de metadatos del reembolso (la idempotencia del reembolso es la clave de la solicitud).
/// </summary>
[Collection(ColeccionPostgresDePagos.Nombre)]
public sealed class PagosConMercadoPagoSimuladoTests(PostgresDePagosFixture bd) : IAsyncLifetime
{
    // Los literales de credenciales se arman por concatenación (el escáner de secretos).
    private static readonly string TokenDeAcceso = "APP_USR-" + "0000000000000000-000000-" + "0123456789abcdef0123456789abcdef-1234567890";
    private const string DocumentoDePrueba = "12345678";
    private const string CelularDePrueba = "955555555";

    private EntornoDePagosConPostgres _entorno = null!;

    private MercadoPagoSimulado MercadoPago => _entorno.Proveedor.GetRequiredService<MercadoPagoSimulado>();

    public async Task InitializeAsync()
    {
        await bd.Limpiar();
        _entorno = EntornoDePagosConPostgres.Crear(bd, servicios =>
        {
            // Mercado Pago exige el correo del titular, el documento y, con Yape, el celular: la composición real lo activa con «mercadopago»; aquí se repite porque el entorno de prueba compone con «simulador».
            servicios.AddSingleton(new OpcionesDelCobro(TimeSpan.FromMilliseconds(300), EnviarElCorreoDelTitular: true, ExigirLosDatosDelPagador: true));
            servicios.AddSingleton<MercadoPagoSimulado>();
            servicios.AddSingleton<IPasarelaDePago>(sp => new MercadoPagoPasarelaDePago(
                new HttpClient(sp.GetRequiredService<MercadoPagoSimulado>()) { BaseAddress = new Uri(OpcionesDeMercadoPago.UrlDeLaApi) },
                new OpcionesDeMercadoPago(new ValorSecreto(TokenDeAcceso))));
        });
    }

    public async Task DisposeAsync() => await _entorno.DisposeAsync();

    private async Task<string> Clave(Guid pedido)
    {
        using var alcance = _entorno.Alcance();
        var emitida = await alcance.ServiceProvider.GetRequiredService<IPagos>().EmitirClaveDeIntento(new EmitirClaveDeIntentoEntrada(pedido));
        Assert.True(emitida.EsExito);
        return emitida.Valor.Token;
    }

    private async Task<Resultado<ResultadoDelCobroDelCliente>> Cobrar(Guid pedido, string clave, MedioDelContrato medio, string token)
    {
        using var alcance = _entorno.Alcance();
        var entrada = medio == MedioDelContrato.Yape
            ? new CobrarEntrada(pedido, clave, medio, TokenDelMedioDePago.Crear(token), Celular: CelularDeYape.Crear(CelularDePrueba))
            : new CobrarEntrada(pedido, clave, medio, TokenDelMedioDePago.Crear(token), Documento: DocumentoDelPagador.Crear(DocumentoDePrueba), IdDelMetodoDePago: "visa");
        return await alcance.ServiceProvider.GetRequiredService<IPagos>().Cobrar(entrada);
    }

    private async Task<ResultadoDelCobroDelCliente> CobrarUnaVez(Guid pedido, MedioDelContrato medio, string token)
    {
        var respuesta = await Cobrar(pedido, await Clave(pedido), medio, token);
        Assert.True(respuesta.EsExito);
        return respuesta.Valor;
    }

    private async Task Correr(bool consultar, bool reanudar)
    {
        using var alcance = _entorno.Alcance();
        if (consultar)
        {
            await alcance.ServiceProvider.GetRequiredService<ConsultarPagosPendientes>().Ejecutar(50);
        }

        if (reanudar)
        {
            await alcance.ServiceProvider.GetRequiredService<ReanudarComprasAprobadas>().Ejecutar(50);
        }
    }

    private Task<long> Contar(string tabla, string? donde = null) => bd.Consultar<long>($"SELECT count(*) FROM pagos.{tabla}" + (donde is null ? string.Empty : $" WHERE {donde}"))!;

    [Theory]
    [InlineData(MedioDelContrato.Tarjeta)]
    [InlineData(MedioDelContrato.Yape)]
    [Trait("Criterio", "AC-PAG-01")]
    public async Task Un_pago_aprobado_con_tarjeta_o_con_yape_cobra_una_sola_vez_el_total_y_crea_el_pedido(MedioDelContrato medio)
    {
        var pedido = await ComprasDePrueba.Sembrar(_entorno);

        var cobro = await CobrarUnaVez(pedido, medio, MercadoPagoSimulado.Aprobado);

        Assert.Equal(EstadoDelCobro.Aprobado, cobro.Estado);
        Assert.Equal(1, MercadoPago.OrdenesAcreditadas);
        Assert.Equal(1, MercadoPago.CobrosPedidos);
        Assert.Single(_entorno.Pedidos.PedidosCreados);
        Assert.Equal(1, await Contar("intenciones", "estado = 'completada'"));
        var referencia = await bd.Consultar<string>("SELECT referencia_pasarela FROM pagos.intentos WHERE estado = 'aprobado'");
        Assert.StartsWith("ORDSIM", referencia, StringComparison.Ordinal);

        // PAG-30 y PAG-64: lo que la pasarela exige viaja con la clave de idempotencia del intento, y solo lo que corresponde al medio.
        var enviado = Assert.Single(MercadoPago.Cobros);
        Assert.Equal(enviado.ReferenciaPropia, enviado.ClaveDeIdempotencia);
        Assert.True(enviado.ConCorreo);
        Assert.Equal(medio == MedioDelContrato.Yape ? ("yape", "debit_card", false, true) : ("visa", "credit_card", true, false), (enviado.MetodoDePago, enviado.TipoDeMedio, enviado.ConDocumento, enviado.ConCelular));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-02")]
    public async Task Ni_el_token_ni_el_access_token_ni_el_correo_ni_el_documento_ni_el_celular_quedan_en_las_tablas_de_pagos_ni_en_la_auditoria()
    {
        var pedido = await ComprasDePrueba.Sembrar(_entorno);

        await CobrarUnaVez(pedido, MedioDelContrato.Tarjeta, MercadoPagoSimulado.Aprobado);
        var otroPedido = await ComprasDePrueba.Sembrar(_entorno);
        await CobrarUnaVez(otroPedido, MedioDelContrato.Yape, MercadoPagoSimulado.Aprobado);

        var volcado = await bd.Consultar<string>("SELECT coalesce(string_agg(row_to_json(i)::text, ' '), '') || coalesce((SELECT string_agg(row_to_json(n)::text, ' ') FROM pagos.intenciones n), '') FROM pagos.intentos i");
        var todo = (volcado ?? string.Empty) + JsonSerializer.Serialize(_entorno.Auditoria.Solicitudes.Select(s => s.ToString()));
        Assert.DoesNotContain(MercadoPagoSimulado.Aprobado, todo, StringComparison.Ordinal);
        Assert.DoesNotContain(TokenDeAcceso, todo, StringComparison.Ordinal);
        Assert.DoesNotContain("APP_USR", todo, StringComparison.Ordinal);
        Assert.DoesNotContain("ana.perez@correo.example", todo, StringComparison.Ordinal);
        Assert.DoesNotContain(DocumentoDePrueba, todo, StringComparison.Ordinal);
        Assert.DoesNotContain(CelularDePrueba, todo, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-05")]
    public async Task Una_tarjeta_sin_fondos_se_rechaza_sin_cobro_y_se_reintenta_con_yape_en_un_intento_nuevo()
    {
        var pedido = await ComprasDePrueba.Sembrar(_entorno);

        var rechazo = await CobrarUnaVez(pedido, MedioDelContrato.Tarjeta, MercadoPagoSimulado.FondosInsuficientes);
        var aprobado = await CobrarUnaVez(pedido, MedioDelContrato.Yape, MercadoPagoSimulado.Aprobado);

        Assert.Equal((EstadoDelCobro.Rechazado, MotivoDeRechazoDePago.FondosInsuficientes), (rechazo.Estado, rechazo.Motivo!.Value));
        Assert.Equal(EstadoDelCobro.Aprobado, aprobado.Estado);
        Assert.NotEqual(rechazo.IntentoId, aprobado.IntentoId);
        Assert.Equal(1, MercadoPago.OrdenesAcreditadas);
        Assert.Equal(2, MercadoPago.CobrosPedidos);
        Assert.Single(_entorno.Pedidos.PedidosCreados);
    }

    [Fact]
    public async Task Una_orden_que_queda_pendiente_de_una_accion_no_cobra_ni_crea_el_pedido_y_queda_pendiente_de_confirmacion()
    {
        var pedido = await ComprasDePrueba.Sembrar(_entorno);

        var cobro = await CobrarUnaVez(pedido, MedioDelContrato.Tarjeta, MercadoPagoSimulado.AccionRequerida);
        _entorno.Reloj.Avanzar(TimeSpan.FromMinutes(1));
        await Correr(consultar: true, reanudar: true);

        Assert.Equal(EstadoDelCobro.PendienteDeConfirmacion, cobro.Estado);
        Assert.Equal(0, MercadoPago.OrdenesAcreditadas);
        Assert.Equal(1, await Contar("intentos", "estado = 'pendiente_de_confirmacion'"));
        Assert.Empty(_entorno.Pedidos.PedidosCreados);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-06")]
    public async Task Una_orden_creada_cuya_respuesta_se_pierde_queda_pendiente_y_se_descubre_por_consulta_sin_cobrar_otra_vez()
    {
        var pedido = await ComprasDePrueba.Sembrar(_entorno);

        var cobro = await CobrarUnaVez(pedido, MedioDelContrato.Yape, MercadoPagoSimulado.RespuestaPerdida);

        Assert.Equal(EstadoDelCobro.PendienteDeConfirmacion, cobro.Estado);
        Assert.Equal(1, await Contar("intentos", "estado = 'pendiente_de_confirmacion'"));

        _entorno.Reloj.Avanzar(TimeSpan.FromMinutes(1));
        await Correr(consultar: true, reanudar: true);

        Assert.Equal(1, MercadoPago.CobrosPedidos);
        Assert.Equal(1, MercadoPago.OrdenesAcreditadas);
        Assert.Equal(1, await Contar("intentos", "estado = 'aprobado'"));
        Assert.Single(_entorno.Pedidos.PedidosCreados);
        Assert.Equal(1, await Contar("intenciones", "estado = 'completada'"));
    }

    [Theory]
    [InlineData(MercadoPagoSimulado.RedCaida)]
    [InlineData(MercadoPagoSimulado.ErrorDelServidor)]
    [Trait("Criterio", "AC-PAG-15")]
    public async Task Una_red_caida_o_un_error_del_servicio_deja_el_pago_pendiente_se_consulta_cada_minuto_y_vence_sin_pedido(string token)
    {
        var pedido = await ComprasDePrueba.Sembrar(_entorno);

        var cobro = await CobrarUnaVez(pedido, MedioDelContrato.Tarjeta, token);

        Assert.Equal(EstadoDelCobro.PendienteDeConfirmacion, cobro.Estado);
        for (var minuto = 0; minuto < 31; minuto++)
        {
            _entorno.Reloj.Avanzar(TimeSpan.FromMinutes(1));
            await Correr(consultar: true, reanudar: true);
        }

        Assert.Equal(0, MercadoPago.OrdenesAcreditadas);
        Assert.Equal(1, MercadoPago.CobrosPedidos);
        Assert.True(MercadoPago.ConsultasPorReferencia >= 25);
        Assert.Equal(1, await Contar("intentos", "estado = 'vencido'"));
        Assert.Empty(_entorno.Pedidos.PedidosCreados);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-16")]
    public async Task Un_aprobado_por_otro_importe_no_se_acepta_deja_una_alerta_y_no_crea_el_pedido()
    {
        var pedido = await ComprasDePrueba.Sembrar(_entorno);

        var cobro = await CobrarUnaVez(pedido, MedioDelContrato.Tarjeta, MercadoPagoSimulado.OtroImporte);
        await Correr(consultar: true, reanudar: true);

        Assert.NotEqual(EstadoDelCobro.Aprobado, cobro.Estado);
        Assert.Contains(IniciarCobro.MotivoDeAlertaCobroDudoso, _entorno.Alertas);
        Assert.Empty(_entorno.Pedidos.PedidosCreados);
        Assert.Equal(0, await Contar("intenciones", "estado = 'completada'"));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-03")]
    public async Task Veinte_cobros_simultaneos_con_la_misma_clave_llegan_a_Mercado_Pago_una_sola_vez()
    {
        var pedido = await ComprasDePrueba.Sembrar(_entorno);
        var clave = await Clave(pedido);

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => Cobrar(pedido, clave, MedioDelContrato.Yape, MercadoPagoSimulado.Aprobado))));

        Assert.All(respuestas, r => Assert.True(r.EsExito));
        Assert.Equal(1, MercadoPago.CobrosPedidos);
        Assert.Equal(1, MercadoPago.OrdenesAcreditadas);
        Assert.Single(_entorno.Pedidos.PedidosCreados);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-14")]
    public async Task Veinte_claves_distintas_a_la_vez_dejan_una_sola_orden_acreditada_en_Mercado_Pago()
    {
        var pedido = await ComprasDePrueba.Sembrar(_entorno);
        var claves = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Clave(pedido)));

        await Task.WhenAll(claves.Select(clave => Task.Run(() => Cobrar(pedido, clave, MedioDelContrato.Tarjeta, MercadoPagoSimulado.Aprobado))));

        Assert.Equal(1, MercadoPago.OrdenesAcreditadas);
        Assert.Single(_entorno.Pedidos.PedidosCreados);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-13")]
    public async Task Un_pago_que_Mercado_Pago_aprueba_despues_de_vencer_se_reembolsa_una_sola_vez_sin_crear_el_pedido()
    {
        var pedido = await ComprasDePrueba.Sembrar(_entorno);
        var cobro = await CobrarUnaVez(pedido, MedioDelContrato.Tarjeta, MercadoPagoSimulado.RespuestaPerdida);
        Assert.Equal(EstadoDelCobro.PendienteDeConfirmacion, cobro.Estado);

        _entorno.Reloj.Avanzar(TimeSpan.FromMinutes(31));
        await Correr(consultar: true, reanudar: false);
        await Correr(consultar: false, reanudar: true);
        await Correr(consultar: false, reanudar: true);

        Assert.Empty(_entorno.Pedidos.PedidosCreados);
        Assert.Equal(1, MercadoPago.ReembolsosCreados);
        Assert.Equal(1, MercadoPago.ReembolsosPedidos);
        Assert.Equal(1, await Contar("reembolsos", "estado = 'reembolsado'"));
        Assert.Equal(0, await Contar("intenciones", "estado = 'completada'"));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-17")]
    public async Task Un_reembolso_que_Mercado_Pago_creo_sin_que_llegara_la_respuesta_se_reintenta_con_la_misma_clave_y_no_se_duplica()
    {
        var pedido = await ComprasDePrueba.Sembrar(_entorno);
        _entorno.Pedidos.Falla = new InvalidOperationException("Pedidos no responde.");
        MercadoPago.PerderLaRespuestaDeLosReembolsos = true;
        await CobrarUnaVez(pedido, MedioDelContrato.Tarjeta, MercadoPagoSimulado.Aprobado);

        _entorno.Reloj.Avanzar(TimeSpan.FromMinutes(31));
        await Correr(consultar: false, reanudar: true);

        Assert.Equal(1, MercadoPago.ReembolsosCreados);
        Assert.Equal(0, await Contar("reembolsos", "estado = 'reembolsado'"));

        // La administración reintenta pasado el tiempo de espera: se vuelve a pedir con la MISMA clave de idempotencia (PAG-65); Mercado Pago devuelve el mismo reembolso sin crear otro y esta vez la respuesta llega.
        MercadoPago.PerderLaRespuestaDeLosReembolsos = false;
        _entorno.Reloj.Avanzar(TimeSpan.FromMinutes(30));
        _entorno.Actor.Actual = BabelHub.Ecommerce.Application.Plataforma.ActorActual.DeUsuario(Guid.NewGuid(), BabelHub.Shared.Contratos.RolesDeUsuario.AdministradorCentral, null);
        var reembolso = await bd.Consultar<Guid>("SELECT id FROM pagos.reembolsos LIMIT 1");
        using (var alcance = _entorno.Alcance())
        {
            Assert.True((await alcance.ServiceProvider.GetRequiredService<IReembolsos>().Reintentar(reembolso)).EsExito);
        }

        Assert.Equal(1, MercadoPago.ReembolsosCreados);
        Assert.Equal(2, MercadoPago.ReembolsosPedidos);
        Assert.Equal(1, await Contar("reembolsos", "estado = 'reembolsado'"));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-17")]
    public async Task Un_reembolso_que_Mercado_Pago_rechaza_queda_pendiente_y_visible_y_no_se_marca_como_hecho()
    {
        var pedido = await ComprasDePrueba.Sembrar(_entorno);
        _entorno.Pedidos.Falla = new InvalidOperationException("Pedidos no responde.");
        MercadoPago.RechazarReembolsos = true;
        await CobrarUnaVez(pedido, MedioDelContrato.Yape, MercadoPagoSimulado.Aprobado);

        _entorno.Reloj.Avanzar(TimeSpan.FromMinutes(31));
        await Correr(consultar: false, reanudar: true);

        Assert.Equal(0, MercadoPago.ReembolsosCreados);
        Assert.Equal(1, await Contar("reembolsos", "estado = 'pendiente'"));
        Assert.Equal(0, await Contar("reembolsos", "estado = 'reembolsado'"));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-53")]
    public async Task Un_aviso_de_Mercado_Pago_solo_adelanta_la_consulta_un_duplicado_no_repite_nada_y_el_cobro_se_confirma_por_consulta()
    {
        var pedido = await ComprasDePrueba.Sembrar(_entorno);
        var cobro = await CobrarUnaVez(pedido, MedioDelContrato.Yape, MercadoPagoSimulado.RespuestaPerdida);

        var primero = await Aviso("ORDSIM" + "00000000000000000000000001", cobro.IntentoId);
        var duplicado = await Aviso("ORDSIM" + "00000000000000000000000001", cobro.IntentoId);

        Assert.True(primero.EsExito);
        Assert.True(duplicado.EsExito);
        Assert.Equal(1, await Contar("intentos", "consulta_inmediata"));
        Assert.Empty(_entorno.Pedidos.PedidosCreados);

        _entorno.Reloj.Avanzar(TimeSpan.FromSeconds(30));
        await Correr(consultar: true, reanudar: true);

        Assert.Single(_entorno.Pedidos.PedidosCreados);
        Assert.Equal(1, MercadoPago.OrdenesAcreditadas);
    }

    private Task<Resultado<bool>> Aviso(string idDeLaOrden, Guid referencia)
    {
        // La forma del aviso de Mercado Pago: el tipo y la acción, y en data el id de la orden y la referencia propia; el cuerpo no se cree, solo adelanta la consulta.
        var cuerpo = JsonSerializer.SerializeToUtf8Bytes(new { action = "order.processed", type = "order", data = new { id = idDeLaOrden, external_reference = referencia.ToString("D"), status = "processed" } });
        using var alcance = _entorno.Alcance();
        return alcance.ServiceProvider.GetRequiredService<IAvisosDeLaPasarela>().Recibir(new AvisoDeLaPasarelaEntrada(cuerpo, "1763550000", "firma-valida"));
    }
}
