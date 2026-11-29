using System.Collections.Concurrent;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Plataforma.Interno;
using BabelHub.Ecommerce.Domain.Pedidos;
using BabelHub.Ecommerce.Infrastructure.Composicion;
using BabelHub.Ecommerce.Infrastructure.Pedidos;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace BabelHub.IntegrationTests.Pedidos;

/// <summary><c>ecommerce-comprobantes</c> T09 y T10: los documentos sobre PostgreSQL real, con sus permisos, el contador por serie, la restauración de las tres anonimizaciones y la configuración del comercio.</summary>
[Collection(ColeccionPostgresDePedidos.Nombre)]
public sealed class ComprobantesPostgresTests(PostgresDePedidosFixture bd) : IAsyncLifetime
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    private readonly RelojDePedidos _reloj = new(Ahora);
    private readonly AuditoriaConcurrente _auditoria = new();

    public Task InitializeAsync() => bd.Limpiar();

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>Una auditoría segura para hilos que puede negarse a registrar la emisión de ciertos pedidos.</summary>
    private sealed class AuditoriaConcurrente : IAuditoria
    {
        public ConcurrentBag<SolicitudDeRegistro> Solicitudes { get; } = [];

        public HashSet<string> SinEmision { get; } = [];

        public Task Registrar(SolicitudDeRegistro solicitud, CancellationToken cancelacion = default)
        {
            if (solicitud.Accion == AccionesAuditables.DocumentoDeCompraEmitido && SinEmision.Contains(solicitud.ObjetoId!))
            {
                return Task.FromException(new AuditoriaNoDisponibleException("sin auditoría"));
            }

            Solicitudes.Add(solicitud);
            return Task.CompletedTask;
        }
    }

    private sealed class SinAvisos : BabelHub.Ecommerce.Application.Notificaciones.INotificador
    {
        public Task<BabelHub.Ecommerce.Application.Notificaciones.ResultadoDeLaSolicitudDeAviso> Solicitar(
            BabelHub.Ecommerce.Application.Notificaciones.SolicitudDeAviso solicitud, CancellationToken cancelacion = default) =>
            Task.FromResult(BabelHub.Ecommerce.Application.Notificaciones.ResultadoDeLaSolicitudDeAviso.Creado);
    }

    private sealed class Reembolsos(params ReembolsoDeLoComprado[] completados) : IReembolsosCompletados
    {
        public Task<Resultado<PaginaDeReembolsosCompletados>> Listar(Guid? despuesDe, int tamano = 100, CancellationToken cancelacion = default) =>
            Task.FromResult(Resultado<PaginaDeReembolsosCompletados>.Exito(new PaginaDeReembolsosCompletados(completados, null)));
    }

    private sealed class Actor : IActorActual
    {
        public ActorActual? Actual => ActorActual.DelSistema();
    }

    private sealed class SinAlertas : IPublicadorDeAlertasTecnicas
    {
        public Task Publicar(AlertaTecnica alerta, CancellationToken cancelacion = default) => Task.CompletedTask;
    }

    private RepositorioDeDocumentosPostgres Documentos => new(new AccesoAlEsquemaDePedidos(bd.Unidad, bd.Unidad));

    private static OpcionesDelComercio Comercio(Dictionary<string, string?> valores, bool permitirHttp = false)
    {
        // Fuera de Development y Test la dirección de la tienda es obligatoria: la prueba que no habla de ella usa una.
        if (!permitirHttp)
        {
            valores.TryAdd("Comercio:UrlDeLaTienda", "https://tienda.example");
        }

        return OpcionesDelComercio.Cargar(new ConfigurationBuilder().AddInMemoryCollection(valores).Build(), permitirHttp);
    }

    private ConfirmarCompra Confirmacion() => new(
        bd.Pedidos, new MarcaDeCancelacionFalsa(), new AccesosDeBibliotecaFalsos(), new AleatorioGeneradorDeNumerosDePedido(), _auditoria, new SinAvisos(), _reloj,
        new EmisionDeComprobantes(Documentos, new AleatorioGeneradorDeCodigosDeVerificacion(), Comercio([]), _auditoria, _reloj));

    private Task<ResultadoDeConfirmarCompra> Confirmar(CompraAprobada compra) => bd.Unidad.Ejecutar(token => Confirmacion().Confirmar(compra, token));

    private static CompraAprobada Compra(bool factura = false, Guid? cuenta = null, bool aDomicilio = false)
    {
        var envio = aDomicilio ? 11.80m : 0m;
        return new CompraAprobada(
            Guid.NewGuid(),
            cuenta ?? Guid.NewGuid(),
            aDomicilio ? TipoDeEntregaDeCompra.Domicilio : TipoDeEntregaDeCompra.Recojo,
            aDomicilio ? null : "LIM",
            aDomicilio ? "ayacucho" : null,
            envio,
            50m + envio,
            aDomicilio ? new ContactoDeLaCompra("Quien recibe", "987654321", "Jr. Lima 123", "ayacucho") : null,
            [new(TextoLegalDeCompra.Terminos, "t-1", Ahora), new(TextoLegalDeCompra.Privacidad, "p-1", Ahora)],
            [new LineaDeCompraAprobada(Guid.NewGuid(), Guid.NewGuid(), false, "Álgebra", "9780000000001", 1, 50m, 50m, "LIM", false, null, null)],
            Comprobante: factura
                ? DatosDeComprobante.Factura("20123456786", "Empresa SAC", "Av. Los Libros 123, Lima")
                : DatosDeComprobante.Boleta("Ana Pérez", TipoDeDocumentoDeCompra.Dni, "12345678"));
    }

    private Task<IReadOnlyList<DocumentoEmitido>> DeUnPedido(Guid pedidoId) => Documentos.DeUnPedido(pedidoId, conBloqueo: false);

    private async Task<Comprobante> ComprobanteDe(CompraAprobada compra) => (await DeUnPedido(compra.PedidoId)).OfType<Comprobante>().Single();

    [Fact]
    [Trait("Criterio", "AC-CPB-05")]
    public async Task CincuentaPagosSimultaneosConFallosDejanCadaSerieCorrelativaSinHuecosNiRepetidos()
    {
        var compras = Enumerable.Range(0, 50).Select(i => Compra(factura: i % 2 == 0)).ToList();
        var fallan = compras.Where((_, i) => i % 7 == 0).Select(c => c.PedidoId).ToHashSet();
        foreach (var pedido in fallan)
        {
            _auditoria.SinEmision.Add(pedido.ToString("D"));
        }

        var terminadas = await Task.WhenAll(compras.Select(async compra =>
        {
            // Como la retoma de Pagos: una espera de bloqueo agotada se repite; la falla de auditoría no se arregla sola.
            for (var intento = 0; ; intento++)
            {
                try
                {
                    return await Confirmar(compra) == ResultadoDeConfirmarCompra.Creado;
                }
                catch (AuditoriaNoDisponibleException)
                {
                    return false;
                }
                catch (Exception) when (intento < 20)
                {
                    await Task.Delay(50);
                }
            }
        }));

        Assert.Equal(compras.Count - fallan.Count, terminadas.Count(t => t));
        foreach (var serie in new[] { "B001", "F001" })
        {
            var cuantos = await bd.Consultar<long>($"SELECT count(*) FROM pedidos.documentos WHERE serie = '{serie}'");
            Assert.True(cuantos > 0);
            Assert.Equal(cuantos, await bd.Consultar<long>($"SELECT count(DISTINCT correlativo) FROM pedidos.documentos WHERE serie = '{serie}' AND correlativo BETWEEN 1 AND {cuantos}"));
            Assert.Equal((int)cuantos, await bd.Consultar<int>($"SELECT ultimo FROM pedidos.series_de_comprobantes WHERE serie = '{serie}'"));
        }

        Assert.Equal(0L, await bd.Consultar<long>("SELECT count(*) FROM pedidos.pedidos p WHERE NOT EXISTS (SELECT 1 FROM pedidos.documentos d WHERE d.pedido_id = p.id)"));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-04")]
    public async Task ElMismoPagoAprobadoTresVecesALaVezDejaUnPedidoYUnComprobante()
    {
        var compra = Compra();

        var resultados = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Confirmar(compra)));

        Assert.All(resultados, r => Assert.Equal(ResultadoDeConfirmarCompra.Creado, r));
        Assert.Single(await DeUnPedido(compra.PedidoId));
        Assert.Equal(1, await bd.Consultar<int>("SELECT ultimo FROM pedidos.series_de_comprobantes WHERE serie = 'B001'"));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-07")]
    public async Task LoGuardadoSeLeeIgualPorPedidoNumeroCodigoEIdentificador_YLaNotaSeEmiteUnaVez()
    {
        var compra = Compra(aDomicilio: true);
        await Confirmar(compra);
        var comprobante = await ComprobanteDe(compra);
        var reembolso = new ReembolsoDeLoComprado(Guid.NewGuid(), compra.PedidoId, [new LineaReembolsada(compra.Lineas[0].LineaId, 50m)], 11.80m, 61.80m, Ahora);
        var trabajo = new EmitirNotasDeAnulacion(
            new AutorizadorDePedidos(new Actor(), new DenegacionesDePedidosEspia(), new ResolucionDeSucursalFalsa()), bd.Pedidos, Documentos, new Reembolsos(reembolso), bd.Unidad,
            new AleatorioGeneradorDeCodigosDeVerificacion(), Comercio([]), _auditoria, new SinAlertas(), _reloj);

        var una = (await trabajo.Emitir()).Valor;
        var otra = (await trabajo.Emitir()).Valor;

        Assert.Equal((1, 0), (una.Emitidas, otra.Emitidas));
        var porNumero = Assert.IsType<Comprobante>(await Documentos.PorNumero(comprobante.Numero));
        var porCodigo = Assert.IsType<Comprobante>(await Documentos.PorCodigo(comprobante.Codigo));
        Assert.Equal(comprobante.Id, Assert.IsType<Comprobante>(await Documentos.PorId(comprobante.Id)).Id);
        Assert.Equal((porNumero.Id, porCodigo.Numero), (comprobante.Id, comprobante.Numero));
        Assert.Equal(("B001-1", 61.80m, "Jr. Lima 123", compra.CuentaId.ToString("N")[..12], Ahora), (porCodigo.Numero.ToString(), porCodigo.Importes.Total, porCodigo.DireccionDeEntrega, porCodigo.CodigoDeCliente, porCodigo.EmitidoEn));
        Assert.Equal("12345678", Assert.IsType<AdquirenteDeBoleta>(porCodigo.Adquirente).NumeroDeDocumento);
        Assert.Equal((EmisorDelComprobante.RazonSocialSinConfigurar, EmisorDelComprobante.RucSinConfigurar), (porCodigo.Emisor.RazonSocial, porCodigo.Emisor.Ruc));
        Assert.Equal(comprobante.Filas, porCodigo.Filas);
        var nota = (await DeUnPedido(compra.PedidoId)).OfType<NotaDeAnulacion>().Single();
        Assert.Equal(("BC01-1", comprobante.Numero, comprobante.Id, reembolso.ReembolsoId, 61.80m), (nota.Numero.ToString(), nota.ComprobanteCitado, nota.ComprobanteId, nota.ReembolsoId, nota.Importes.Total));
        Assert.Contains(reembolso.ReembolsoId, await Documentos.ReembolsosConNota([reembolso.ReembolsoId, Guid.NewGuid()]));
        Assert.Equal([compra.PedidoId], await Documentos.PedidosConComprobante([compra.PedidoId, Guid.NewGuid()]));
        Assert.Empty(await Documentos.NotasPorEmitir(10));
        Assert.Null(await Documentos.PorCodigo(CodigoDeVerificacion.DeBytes(new byte[16])));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-31")]
    public async Task LaAplicacionNoPuedeBorrarNiEditarUnDocumento_SoloAnonimizarlo()
    {
        var compra = Compra(factura: true);
        await Confirmar(compra);

        async Task ComoLaAplicacion(string sentencia)
        {
            await using var conexion = await bd.Acceso.OpenConnectionAsync();
            await using var comando = new NpgsqlCommand("SET ROLE rol_pedidos; " + sentencia, conexion);
            await comando.ExecuteNonQueryAsync();
        }

        foreach (var sentencia in new[] { "DELETE FROM pedidos.documentos", "DELETE FROM pedidos.lineas_de_documento", "UPDATE pedidos.documentos SET total = 1", "UPDATE pedidos.lineas_de_documento SET importe = 1" })
        {
            Assert.Equal("42501", (await Assert.ThrowsAsync<PostgresException>(() => ComoLaAplicacion(sentencia))).SqlState);
        }

        Assert.Equal("23514", (await Assert.ThrowsAsync<PostgresException>(() => ComoLaAplicacion("UPDATE pedidos.documentos SET adquirente_razon_social = 'Otra'"))).SqlState);
        // Un dato no se vacía sin anonimizar el documento, y el contador solo avanza de uno en uno.
        foreach (var sentencia in new[] { "UPDATE pedidos.documentos SET codigo_de_cliente = NULL", "UPDATE pedidos.series_de_comprobantes SET ultimo = ultimo + 2", "UPDATE pedidos.series_de_comprobantes SET ultimo = 0" })
        {
            Assert.Equal("23514", (await Assert.ThrowsAsync<PostgresException>(() => ComoLaAplicacion(sentencia))).SqlState);
        }


        var comprobante = await ComprobanteDe(compra);
        comprobante.AnonimizarAPedido(Ahora.AddDays(1));
        await Documentos.Actualizar(comprobante);
        var pendiente = Assert.Single(await Documentos.SinCierreEnElRegistro(10));
        pendiente.CerrarEnElRegistro(Ahora.AddDays(2));
        await Documentos.Actualizar(pendiente);

        var leido = await ComprobanteDe(compra);
        Assert.Equal((null, null, (DateTimeOffset?)Ahora.AddDays(1), (DateTimeOffset?)Ahora.AddDays(2)), (leido.Adquirente, leido.CodigoDeCliente, leido.AnonimizadoAPedidoEn, leido.CerradoEnElRegistroEn));
        Assert.Empty(await Documentos.SinCierreEnElRegistro(10));
        Assert.Equal("23514", (await Assert.ThrowsAsync<PostgresException>(() => ComoLaAplicacion("UPDATE pedidos.documentos SET anonimizado_en = NULL"))).SqlState);
    }

    // ---------- Restauración ----------

    private sealed class Registro(params EntradaLeidaDto[] entradas) : IRegistroDeSupresiones
    {
        public Task<EntradaDeSupresionDto> Agregar(string identificadorOpaco, ClaseDeSupresion clase, EtapaDeSupresion etapa, DateTimeOffset fecha, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<EntradaDeSupresionDto?> Obtener(string identificadorOpaco, ClaseDeSupresion clase, EtapaDeSupresion etapa, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<EntradaLeidaDto>> LeerConMetadatos(CancellationToken cancelacion = default) => Task.FromResult<IReadOnlyList<EntradaLeidaDto>>(entradas);
    }

    private sealed class SinSellos : ISellosDelRegistro
    {
        public Task<SelloDelRegistroDto?> ObtenerAnteriorA(DateTimeOffset instante, CancellationToken cancelacion = default) => Task.FromResult<SelloDelRegistroDto?>(null);
    }

    private sealed class SinCuentas : IAplicadorDeSupresion
    {
        public Task<ResultadoDeAplicacionDeSupresion> Aplicar(string identificadorOpaco, ClaseDeSupresion clase, CancellationToken cancelacion = default) => throw new NotSupportedException();
    }

    private static EntradaLeidaDto[] Entradas(string identificador) =>
    [
        .. new[] { EtapaDeSupresion.Intencion, EtapaDeSupresion.Cierre }.Select(etapa =>
            new EntradaLeidaDto($"{identificador}-{etapa}", new EntradaDeSupresionDto(identificador, ClaseDeSupresion.AnonimizacionDeComprobante, etapa, Ahora, new string('0', 64), false), Ahora)),
    ];

    [Fact]
    [Trait("Criterio", "AC-CPB-18")]
    [Trait("Criterio", "AC-CPB-30")]
    public async Task UnaBaseRestauradaVuelveAAnonimizarLaCancelacionElPlazoYLoPedido()
    {
        // Lo que trae un respaldo anterior a las tres anonimizaciones: los documentos con sus datos.
        var cancelada = Compra();
        _reloj.Ahora = Ahora.AddYears(-2).AddDays(-1);
        var vencida = Compra(factura: true);
        await Confirmar(vencida);
        _reloj.Ahora = Ahora;
        await Confirmar(cancelada);
        var pedida = Compra();
        var vigente = Compra();
        await Confirmar(pedida);
        await Confirmar(vigente);
        var documentoPedido = await ComprobanteDe(pedida);
        var autorizador = new AutorizadorDePedidos(new Actor(), new DenegacionesDePedidosEspia(), new ResolucionDeSucursalFalsa());

        // La cuenta cancelada la reaplica el aplicador de Identidad, en su transacción.
        var aplicador = new AnonimizarContactoDeUnaCuenta(bd.Pedidos, _auditoria, _reloj, Documentos);
        await bd.Unidad.Ejecutar(async token =>
        {
            await aplicador.Aplicar(cancelada.CuentaId, Guid.NewGuid(), token);
            return 0;
        });
        // El plazo, por el paso de restauración de Pedidos.
        var paso = new PasoDeRestauracionDeComprobantes(new DepurarComprobantesVencidos(autorizador, Documentos, bd.Unidad, _auditoria, new SinAlertas(), _reloj));
        var abierto = await paso.Ejecutar();
        // Lo pedido, por el registro de supresiones; una entrada de un comprobante emitido después del respaldo no impide abrir.
        var entradas = Entradas(documentoPedido.Id.ToString("N")).Concat(Entradas(Guid.NewGuid().ToString("N"))).ToArray();
        var informe = await new ReaplicarSupresiones(
            new Registro(entradas), new SinCuentas(), new SinSellos(), new OpcionesDeReaplicacion(Ahora), new ReaplicarAnonimizacionDeComprobante(Documentos, bd.Unidad, _auditoria, _reloj)).Reaplicar();

        Assert.Equal(ResultadoDePaso.Correcto, abierto);
        Assert.Equal((true, 1, 1), (informe.PermiteAbrir, informe.Reaplicadas, informe.YaEstabanAplicadas));
        foreach (var compra in new[] { cancelada, vencida, pedida })
        {
            var documento = await ComprobanteDe(compra);
            Assert.Equal((null, null, null), (documento.Adquirente, documento.CodigoDeCliente, documento.DireccionDeEntrega));
        }

        Assert.NotNull((await ComprobanteDe(vigente)).Adquirente);
        Assert.Equal(Ahora, await Documentos.UltimaDepuracionExitosaEn());
        Assert.Empty(await Documentos.SinCierreEnElRegistro(10));
    }

    // ---------- La configuración del comercio ----------

    [Theory]
    [Trait("Criterio", "AC-CPB-09")]
    [InlineData(null)]
    [InlineData("   ")]
    public void SinRazonSocialNiRucSeDiceQueNoEstanConfigurados(string? valor)
    {
        var emisor = Comercio(new() { ["Comercio:RazonSocial"] = valor, ["Comercio:Ruc"] = valor, ["Contacto:Correo"] = "atencion@tienda.example", ["Contacto:Telefono"] = "987654321" }).Actual;

        Assert.Equal((EmisorDelComprobante.RazonSocialSinConfigurar, EmisorDelComprobante.RucSinConfigurar), (emisor.RazonSocial, emisor.Ruc));
        Assert.Equal("987654321 · atencion@tienda.example", emisor.Contacto);
    }

    [Theory]
    [Trait("Criterio", "AC-CPB-25")]
    [InlineData("Comercio:Ruc", "2012345678")]
    [InlineData("Comercio:Ruc", "20123456780")]
    [InlineData("Comercio:RazonSocial", "LARGA")]
    [InlineData("Comercio:UrlDeLaTienda", "http://tienda.example")]
    [InlineData("Comercio:UrlDeLaTienda", "tienda.example")]
    [InlineData("Comercio:UrlDeLaTienda", "https://tienda.example/?a=1")]
    public void UnValorQueNoCumpleImpideCargarYNombraLaVariableSinSuValor(string variable, string valor)
    {
        var escrito = valor == "LARGA" ? new string('R', 201) : valor;

        var falla = Assert.Throws<ConfiguracionDeSecretosInvalidaException>(() => Comercio(new() { [variable] = escrito }));

        Assert.Contains(variable.Split(':')[1], falla.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(escrito, falla.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-09")]
    public void LoConfiguradoSeUsa_YLaDireccionDeVerificacionSaleDeLaTiendaConfigurada()
    {
        var comercio = Comercio(new() { ["Comercio:RazonSocial"] = "Librería de prueba", ["Comercio:Ruc"] = "20123456786", ["Comercio:UrlDeLaTienda"] = "https://tienda.example/" });
        var codigo = CodigoDeVerificacion.DeBytes(new byte[16]);

        Assert.Equal(("Librería de prueba", "20123456786", null), (comercio.Actual.RazonSocial, comercio.Actual.Ruc, comercio.Actual.Contacto));
        Assert.Equal("https://tienda.example/comprobante/" + codigo.Valor, comercio.De(codigo));
        Assert.Throws<InvalidOperationException>(() => Comercio([], permitirHttp: true).De(codigo));
        Assert.StartsWith("http://localhost:5000/comprobante/", Comercio(new() { ["Comercio:UrlDeLaTienda"] = "http://localhost:5000" }, permitirHttp: true).De(codigo), StringComparison.Ordinal);
    }
}
