using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pedidos;
using BabelHub.Ecommerce.UnitTests.Auditoria;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Plataforma;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Pedidos;

/// <summary><c>ecommerce-comprobantes</c> T08: la anonimización por cancelación, por plazo y a pedido, su registro de supresiones, la reaplicación al restaurar y las alertas.</summary>
public sealed class AnonimizacionDeComprobantesTests
{
    private static readonly DateTimeOffset Emision = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid Titular = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private readonly RepositorioDePedidosFalso _pedidos = new();
    private readonly RepositorioDeDocumentosEnMemoria _documentos = new();
    private readonly AuditoriaDePedidosEspia _auditoria = new();
    private readonly AlertasTecnicasEspia _alertas = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();
    private readonly RegistroDeAnonimizaciones _registro = new();
    private readonly SolicitudesFalsas _solicitudes = new();
    private readonly RelojFijo _reloj = new(Emision);

    /// <summary>El registro de supresiones en memoria, con clave determinista; puede caer en una etapa.</summary>
    private sealed class RegistroDeAnonimizaciones : IRegistroDeSupresiones
    {
        public List<(string Identificador, ClaseDeSupresion Clase, EtapaDeSupresion Etapa)> Entradas { get; } = [];

        public EtapaDeSupresion? CaeEn { get; set; }

        public Task<EntradaDeSupresionDto> Agregar(string identificadorOpaco, ClaseDeSupresion clase, EtapaDeSupresion etapa, DateTimeOffset fecha, CancellationToken cancelacion = default)
        {
            if (CaeEn == etapa)
            {
                return Task.FromException<EntradaDeSupresionDto>(new RegistroDeSupresionesNoDisponibleException("sin registro"));
            }

            var repetida = Entradas.Contains((identificadorOpaco, clase, etapa));
            if (!repetida)
            {
                Entradas.Add((identificadorOpaco, clase, etapa));
            }

            return Task.FromResult(new EntradaDeSupresionDto(identificadorOpaco, clase, etapa, fecha, new string('0', 64), repetida));
        }

        public Task<EntradaDeSupresionDto?> Obtener(string identificadorOpaco, ClaseDeSupresion clase, EtapaDeSupresion etapa, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<EntradaLeidaDto>> LeerConMetadatos(CancellationToken cancelacion = default) => throw new NotSupportedException();
    }

    private sealed class SolicitudesFalsas : ILecturaDeSolicitudesDeDatos
    {
        private readonly Dictionary<Guid, SolicitudDeDatosDeUnaCuenta> _solicitudes = [];

        public Guid Agregar(Guid cuenta, TipoDeSolicitudDeDatos tipo = TipoDeSolicitudDeDatos.Cancelacion, bool abierta = true)
        {
            var id = Guid.NewGuid();
            _solicitudes[id] = new SolicitudDeDatosDeUnaCuenta(id, cuenta, tipo, abierta ? "recibida" : "atendida", abierta);
            return id;
        }

        public Task<Resultado<SolicitudDeDatosDeUnaCuenta>> Leer(Guid solicitudId, CancellationToken cancelacion = default) =>
            Task.FromResult(_solicitudes.TryGetValue(solicitudId, out var s)
                ? Resultado<SolicitudDeDatosDeUnaCuenta>.Exito(s)
                : Resultado<SolicitudDeDatosDeUnaCuenta>.Fallo(new ErrorDeAplicacion(CategoriaDeError.NoEncontrado, "no-encontrado")));
    }

    private AutorizadorDePedidos Autorizador(ActorDePrueba actor) => new(actor, _denegaciones, new ResolucionDeSucursalFalsa());

    private CierreDeAnonimizaciones Cierre() => new(_documentos, _registro, new UnidadDeTrabajoEspia(), _reloj);

    private readonly LimitesPermisivosDePedidos _limites = new();

    private AnonimizarComprobanteAPedido APedido(ActorDePrueba? actor = null) => new(
        Autorizador(actor ?? ActorDePrueba.DeAdministradorCentral()), new ControlesDeGestionDePedidos(_limites, new EstadoDeCuentaFalso(), _pedidos), _solicitudes, _pedidos, _documentos, _registro, Cierre(), new UnidadDeTrabajoEspia(), _auditoria, _reloj);

    private DepurarComprobantesVencidos Depuracion(ActorDePrueba? actor = null) =>
        new(Autorizador(actor ?? ActorDePrueba.DelSistema()), _documentos, new UnidadDeTrabajoEspia(), _auditoria, _alertas, _reloj);

    private CerrarAnonimizacionesPendientes Cierres() => new(Autorizador(ActorDePrueba.DelSistema()), _documentos, Cierre(), _alertas, _reloj);

    private ReaplicarAnonimizacionDeComprobante Reaplicacion() => new(_documentos, new UnidadDeTrabajoEspia(), _auditoria, _reloj);

    /// <summary>Un comprobante de la cuenta con una nota emitida dentro de dos años.</summary>
    private (Comprobante Comprobante, NotaDeAnulacion Nota) Sembrar(Guid? cuenta = null)
    {
        var texto = new AceptacionDeTexto("t-1", Emision);
        var pedido = Pedido.Crear(new DatosDePedidoNuevo(
            Guid.NewGuid(), "ABCD234567", cuenta ?? Titular, TipoDeEntregaDelPedido.Recojo, "LIM", null, 0m, 50m, null, texto, texto, null,
            [new DatosDeLineaNueva(Guid.NewGuid(), Guid.NewGuid(), false, "Álgebra", "9780000000001", 1, 50m, 50m, "LIM", false, null, null)], Emision)).Pedido!;
        _pedidos.Poner(pedido);
        var numero = _documentos.Documentos.OfType<Comprobante>().Count() + 1;
        var comprobante = Comprobante.Emitir(
            Guid.NewGuid(), pedido, DatosDelAdquirente.DeBoleta("Ana Pérez", TipoDeDocumentoDeIdentidad.Dni, "12345678").Datos!, new EmisorFalso().Actual,
            new NumeroDelDocumento(SerieDeDocumento.Boletas, numero), CodigoDeVerificacion.DeBytes(new byte[16]), Emision);
        var nota = comprobante.EmitirNota(
            Guid.NewGuid(), 0m, new ReembolsoAAnular(Guid.NewGuid(), pedido.Id, [new LineaAAnular(pedido.Lineas[0].Id, 10m)], 0m, 10m), new EmisorFalso().Actual,
            new NumeroDelDocumento(SerieDeDocumento.NotasDeBoleta, numero), CodigoDeVerificacion.DeBytes(new byte[16]), Emision.AddDays(700)).Nota!;
        _documentos.Documentos.Add(comprobante);
        _documentos.Documentos.Add(nota);
        return (comprobante, nota);
    }

    private static void SinDatos(params DocumentoEmitido[] documentos) =>
        Assert.All(documentos, d => Assert.Equal((null, null), (d.Adquirente, d.CodigoDeCliente)));

    [Fact]
    [Trait("Criterio", "AC-CPB-18")]
    public async Task CancelarLaCuentaAnonimizaSusComprobantesYNotas_YSinAuditoriaLanza()
    {
        var (comprobante, nota) = Sembrar();
        var (ajeno, _) = Sembrar(Guid.NewGuid());
        var aplicador = new AnonimizarContactoDeUnaCuenta(_pedidos, _auditoria, _reloj, _documentos);

        _auditoria.Caida = true;
        await Assert.ThrowsAsync<AuditoriaNoDisponibleException>(() => aplicador.Aplicar(Titular, Guid.NewGuid()));
        Assert.Empty(_documentos.Actualizados);

        // La transacción de Identidad se revierte entera: se repite sobre documentos con sus datos.
        _documentos.Documentos.Clear();
        _auditoria.Caida = false;
        (comprobante, nota) = Sembrar();
        await aplicador.Aplicar(Titular, Guid.NewGuid());
        await aplicador.Aplicar(Titular, Guid.NewGuid());

        SinDatos(comprobante, nota);
        Assert.Equal((50m, "B001-1"), (comprobante.Importes.Total, comprobante.Numero.ToString()));
        Assert.NotNull(ajeno);
        var registro = Assert.Single(_auditoria.Solicitudes, s => s.Accion == AccionesAuditables.DocumentosDeCompraDepurados);
        Assert.Equal(["cantidad:2", "causa:cancelacion"], registro.Detalle!.Select(d => $"{d.Key}:{d.Value}").Order(StringComparer.Ordinal));
        Assert.Equal(new[] { comprobante.Id, nota.Id }.Order(), _documentos.Actualizados.Order());
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-18")]
    public async Task ALosDosAniosSeAnonimizaElComprobanteConSuNotaReciente_YAntesNada()
    {
        var (comprobante, nota) = Sembrar();

        _reloj.Ahora = Emision.AddYears(2).AddDays(-1);
        var antes = (await Depuracion().Depurar()).Valor;
        Assert.NotNull(comprobante.Adquirente);

        _reloj.Ahora = Emision.AddYears(2);
        var despues = (await Depuracion().Depurar()).Valor;

        Assert.Equal((0, 2), (antes.Anonimizados, despues.Anonimizados));
        SinDatos(comprobante, nota);
        Assert.Equal(_reloj.Ahora, _documentos.UltimaDepuracion);
        Assert.Equal(["0", "2"], _auditoria.Solicitudes.Select(s => s.Detalle!["cantidad"]));
        Assert.All(_auditoria.Solicitudes, s => Assert.Equal("plazo", s.Detalle!["causa"]));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-30")]
    public async Task UnaDepuracionQueFallaAlertaPasadas24Horas_YElPasoDeRestauracionNoDejaAbrir()
    {
        var (comprobante, _) = Sembrar();
        _reloj.Ahora = Emision.AddYears(2);
        _documentos.UltimaDepuracion = _reloj.Ahora.AddHours(-23);
        _auditoria.Caida = true;

        var primera = await Depuracion().Depurar();
        Assert.Empty(_alertas.Alertas);
        _reloj.Ahora = _reloj.Ahora.AddHours(2);
        var paso = new PasoDeRestauracionDeComprobantes(Depuracion());
        var cerrado = await paso.Ejecutar();

        Assert.Equal(CategoriaDeError.NoDisponible, primera.Error!.Categoria);
        Assert.Equal((OrdenDePasoDeRestauracion.Pedidos, ResultadoDePaso.Fallido), (paso.Orden, cerrado));
        Assert.True(paso.Orden > OrdenDePasoDeRestauracion.Identidad && paso.Orden < OrdenDePasoDeRestauracion.Auditoria);
        Assert.Equal(DepurarComprobantesVencidos.AlertaSinExito, Assert.Single(_alertas.Alertas).Motivo);

        _auditoria.Caida = false;
        Assert.Equal(ResultadoDePaso.Correcto, await paso.Ejecutar());
        Assert.NotNull(comprobante.AnonimizadoEn);
        Assert.Equal(CategoriaDeError.Prohibido, (await Depuracion(ActorDePrueba.DeAdministradorCentral()).Depurar()).Error!.Categoria);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-31")]
    public async Task LaAdministracionAnonimizaAPedido_ConIntencionAuditoriaYCierre_SinEditarNada()
    {
        var (comprobante, nota) = Sembrar();

        var solicitud = _solicitudes.Agregar(Titular, TipoDeSolicitudDeDatos.Rectificacion);

        var resumen = (await APedido().Anonimizar(solicitud, "b001-1")).Valor;

        SinDatos(comprobante, nota);
        Assert.Equal(("B001-1", 50m), (resumen.Numero, resumen.Total));
        var id = comprobante.Id.ToString("N");
        Assert.Equal(
            [(id, ClaseDeSupresion.AnonimizacionDeComprobante, EtapaDeSupresion.Intencion), (id, ClaseDeSupresion.AnonimizacionDeComprobante, EtapaDeSupresion.Cierre)],
            _registro.Entradas);
        Assert.NotNull(comprobante.CerradoEnElRegistroEn);
        var registro = Assert.Single(_auditoria.Solicitudes);
        Assert.Equal(AccionesAuditables.ComprobanteAnonimizado, registro.Accion);
        Assert.Equal(["cantidad:2", "numero:B001-1", $"solicitudId:{solicitud:D}"], registro.Detalle!.Select(d => $"{d.Key}:{d.Value}").Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-31")]
    public async Task ConElCupoDeGestionAgotadoNoSeAnonimiza()
    {
        var (comprobante, _) = Sembrar();
        _limites.Gestion = new ResultadoDeLimiteDePedidos(DecisionDeLimiteDePedidos.Excedido, Emision);

        var resultado = await APedido().Anonimizar(_solicitudes.Agregar(Titular), "B001-1");

        Assert.Equal(CategoriaDeError.Limite, resultado.Error!.Categoria);
        Assert.NotNull(comprobante.Adquirente);
        Assert.Empty(_registro.Entradas);
    }

    [Theory]
    [Trait("Criterio", "AC-CPB-31")]
    [InlineData("acceso", "B001-1", "solicitudId")]
    [InlineData("oposicion", "B001-1", "solicitudId")]
    [InlineData("cerrada", "B001-1", "solicitudId")]
    [InlineData("de-otra-cuenta", "B001-1", "numero")]
    [InlineData("abierta", "BC01-1", "numero")]
    [InlineData("abierta", "B001-9", "numero")]
    [InlineData("abierta", "cualquiera", "numero")]
    public async Task SinUnaSolicitudAbiertaDeEsaCuentaNoSeAnonimiza(string caso, string numero, string campo)
    {
        var (comprobante, _) = Sembrar();
        var solicitud = caso switch
        {
            "acceso" => _solicitudes.Agregar(Titular, TipoDeSolicitudDeDatos.Acceso),
            "oposicion" => _solicitudes.Agregar(Titular, TipoDeSolicitudDeDatos.Oposicion),
            "cerrada" => _solicitudes.Agregar(Titular, abierta: false),
            "de-otra-cuenta" => _solicitudes.Agregar(Guid.NewGuid()),
            _ => _solicitudes.Agregar(Titular),
        };

        var resultado = await APedido().Anonimizar(solicitud, numero);

        Assert.Equal(campo, Assert.Single(resultado.Error!.Errores).Campo);
        Assert.NotNull(comprobante.Adquirente);
        Assert.Empty(_registro.Entradas);
        Assert.Empty(_auditoria.Solicitudes);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-31")]
    public async Task SinRegistroOSinAuditoriaNoSeAnonimiza_YSoloLaAdministracionPuede()
    {
        var (comprobante, _) = Sembrar();
        var solicitud = _solicitudes.Agregar(Titular);

        var deUnCliente = await APedido(ActorDePrueba.DeCliente(Titular)).Anonimizar(solicitud, "B001-1");
        _registro.CaeEn = EtapaDeSupresion.Intencion;
        var sinRegistro = await APedido().Anonimizar(solicitud, "B001-1");
        _registro.CaeEn = null;
        _auditoria.Caida = true;
        var sinAuditoria = await APedido().Anonimizar(solicitud, "B001-1");

        Assert.Equal(CategoriaDeError.Prohibido, deUnCliente.Error!.Categoria);
        Assert.Equal((CategoriaDeError.NoDisponible, CategoriaDeError.NoDisponible), (sinRegistro.Error!.Categoria, sinAuditoria.Error!.Categoria));
        Assert.Empty(_documentos.Actualizados);
        Assert.DoesNotContain(_registro.Entradas, e => e.Etapa == EtapaDeSupresion.Cierre);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-31")]
    public async Task UnCierreQueFallaNoDeshaceNada_SeReintentaYAlertaPasadas24Horas()
    {
        var (comprobante, _) = Sembrar();
        _registro.CaeEn = EtapaDeSupresion.Cierre;

        var pedido = await APedido().Anonimizar(_solicitudes.Agregar(Titular), "B001-1");
        var temprano = (await Cierres().Cerrar()).Valor;
        Assert.Empty(_alertas.Alertas);
        _reloj.Ahora = _reloj.Ahora.AddHours(24);
        await Cierres().Cerrar();

        Assert.True(pedido.EsExito);
        Assert.Equal((0, 1), (temprano.Cerrados, temprano.Pendientes));
        Assert.Equal(CerrarAnonimizacionesPendientes.AlertaSinCierre, Assert.Single(_alertas.Alertas).Motivo);
        Assert.Null(comprobante.CerradoEnElRegistroEn);

        _registro.CaeEn = null;
        Assert.Equal((1, 0), ((await Cierres().Cerrar()).Valor.Cerrados, (await Cierres().Cerrar()).Valor.Pendientes));
        Assert.NotNull(comprobante.CerradoEnElRegistroEn);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-30")]
    public async Task LaReaplicacionAnonimizaLoRestaurado_EsIdempotente_YUnComprobanteAusenteEsExito()
    {
        var (comprobante, nota) = Sembrar();
        var id = comprobante.Id.ToString("N");

        _auditoria.Caida = true;
        var fallida = await Reaplicacion().Aplicar(id);
        _documentos.Documentos.Clear();
        _auditoria.Caida = false;
        (comprobante, nota) = Sembrar();
        id = comprobante.Id.ToString("N");
        var primera = await Reaplicacion().Aplicar(id);
        var segunda = await Reaplicacion().Aplicar(id);
        var ausente = await Reaplicacion().Aplicar(Guid.NewGuid().ToString("N"));
        var ilegible = await Reaplicacion().Aplicar("no-es-un-identificador");
        _documentos.Caido = true;
        var sinBase = await Reaplicacion().Aplicar(id);

        Assert.Equal(
            [ResultadoDeAplicacionDeSupresion.Fallida, ResultadoDeAplicacionDeSupresion.Aplicada, ResultadoDeAplicacionDeSupresion.YaEstabaAplicada, ResultadoDeAplicacionDeSupresion.YaEstabaAplicada],
            [fallida, primera, segunda, ausente]);
        Assert.Equal((ResultadoDeAplicacionDeSupresion.Fallida, ResultadoDeAplicacionDeSupresion.Fallida), (ilegible, sinBase));
        SinDatos(comprobante, nota);
        Assert.NotNull(comprobante.CerradoEnElRegistroEn);
    }
}
