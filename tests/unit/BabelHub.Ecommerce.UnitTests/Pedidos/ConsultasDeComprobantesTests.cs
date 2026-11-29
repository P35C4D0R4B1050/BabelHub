using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Pedidos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pedidos;
using BabelHub.Ecommerce.UnitTests.Catalogo;
using BabelHub.Ecommerce.UnitTests.Soporte;

namespace BabelHub.Ecommerce.UnitTests.Pedidos;

/// <summary><c>ecommerce-comprobantes</c> T07: quién ve los documentos, el rechazo uniforme, la auditoría y el presupuesto del personal y la verificación por código.</summary>
public sealed class ConsultasDeComprobantesTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 29, 3, 0, 0, TimeSpan.Zero);
    private static readonly Guid Titular = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private readonly RepositorioDePedidosFalso _pedidos = new();
    private readonly RepositorioDeDocumentosEnMemoria _documentos = new();
    private readonly AuditoriaDePedidosEspia _auditoria = new();
    private readonly DenegacionesDelCatalogoEspia _denegaciones = new();
    private readonly LimitesPermisivosDePedidos _limites = new();
    private readonly EstadoDeCuentaFalso _cuentas = new();

    private sealed class Direccion : IDireccionDeVerificacion
    {
        public string De(CodigoDeVerificacion codigo) => "https://tienda.ejemplo.test/comprobante/" + codigo.Valor;
    }

    private ConsultasDeComprobantes Consultas(ActorDePrueba actor) => new(
        new AutorizadorDePedidos(actor, _denegaciones, new ResolucionDeSucursalFalsa()),
        new ControlesDeGestionDePedidos(_limites, _cuentas, _pedidos),
        _pedidos,
        _documentos,
        new Direccion(),
        actor,
        _auditoria);

    private Comprobante Sembrar(params string[] sucursales)
    {
        var texto = new AceptacionDeTexto("t-1", Ahora);
        var lineas = sucursales
            .Select(s => new DatosDeLineaNueva(Guid.NewGuid(), Guid.NewGuid(), false, "Álgebra", "9780000000001", 1, 50m, 50m, s, false, null, null))
            .ToList();
        var pedido = Pedido.Crear(new DatosDePedidoNuevo(
            Guid.NewGuid(), "ABCD234567", Titular, TipoDeEntregaDelPedido.Recojo, null, null, 0m, lineas.Sum(l => l.Importe), null, texto, texto, null, lineas, Ahora)).Pedido!;
        _pedidos.Poner(pedido);
        var comprobante = Comprobante.Emitir(
            Guid.NewGuid(), pedido, DatosDelAdquirente.DeBoleta("Nombre-Centinela", TipoDeDocumentoDeIdentidad.Dni, "87654321").Datos!, new EmisorFalso().Actual,
            new NumeroDelDocumento(SerieDeDocumento.Boletas, _documentos.Documentos.Count + 1), CodigoDeVerificacion.DeBytes(Enumerable.Repeat((byte)(_documentos.Documentos.Count + 1), 16).ToArray()), Ahora);
        _documentos.Documentos.Add(comprobante);
        return comprobante;
    }

    private NotaDeAnulacion Anular(Comprobante comprobante, decimal importe)
    {
        var nota = comprobante.EmitirNota(
            Guid.NewGuid(), 0m, new ReembolsoAAnular(Guid.NewGuid(), comprobante.PedidoId, [new LineaAAnular(comprobante.Filas[0].LineaDePedidoId!.Value, importe)], 0m, importe),
            new EmisorFalso().Actual, new NumeroDelDocumento(SerieDeDocumento.NotasDeBoleta, 1), CodigoDeVerificacion.DeBytes(Enumerable.Repeat((byte)200, 16).ToArray()), Ahora).Nota!;
        _documentos.Documentos.Add(nota);
        return nota;
    }

    [Theory]
    [Trait("Criterio", "AC-CPB-12")]
    [InlineData("titular", true, true)]
    [InlineData("administracion", true, true)]
    [InlineData("encargado-de-ayacucho", true, false)]
    [InlineData("encargado-de-cusco", false, false)]
    [InlineData("logistica", false, false)]
    [InlineData("otro-cliente", false, false)]
    [InlineData("visitante", false, false)]
    [InlineData("sin-contexto", false, false)]
    public async Task VenElPedidoDeAyacuchoSuTitularLaAdministracionYSuEncargado_YElMixtoSoloLosDosPrimeros(string quien, bool veElDeAyacucho, bool veElMixto)
    {
        var deAyacucho = Sembrar("AYA");
        var mixto = Sembrar("AYA", "CUS");
        ActorDePrueba Actor() => quien switch
        {
            "titular" => ActorDePrueba.DeCliente(Titular),
            "administracion" => ActorDePrueba.DeAdministradorCentral(),
            "encargado-de-ayacucho" => ActorDePrueba.DeEncargadoDe(ResolucionDeSucursalFalsa.Ayacucho),
            "encargado-de-cusco" => ActorDePrueba.DeEncargadoDe(ResolucionDeSucursalFalsa.Cusco),
            "logistica" => ActorDePrueba.DePersonalDeLogistica(),
            "otro-cliente" => ActorDePrueba.DeCliente(),
            "visitante" => ActorDePrueba.Anonimo(),
            _ => ActorDePrueba.SinContexto(),
        };

        foreach (var (comprobante, puede) in new[] { (deAyacucho, veElDeAyacucho), (mixto, veElMixto) })
        {
            var denegadas = _denegaciones.Eventos.Count;
            var lista = await Consultas(Actor()).Listar(comprobante.PedidoId);
            var abierto = await Consultas(Actor()).Abrir(comprobante.PedidoId, comprobante.Id);

            Assert.Equal((puede, puede), (lista.EsExito, abierto.EsExito));
            if (!puede)
            {
                var inexistente = await Consultas(Actor()).Listar(Guid.NewGuid());
                Assert.Equal((inexistente.Error!.Categoria, inexistente.Error.Clave), (lista.Error!.Categoria, lista.Error.Clave));
                Assert.Equal(CategoriaDeError.NoEncontrado, abierto.Error!.Categoria);
                Assert.Equal(denegadas + 3, _denegaciones.Eventos.Count);
            }
        }
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-12")]
    public async Task UnDocumentoDeOtroPedidoNoSeAbre_YLaListaNoLlevaDatosDelAdquirente()
    {
        var propio = Sembrar("AYA");
        var otro = Sembrar("CUS");
        var nota = Anular(propio, 50m);

        var ajeno = await Consultas(ActorDePrueba.DeCliente(Titular)).Abrir(propio.PedidoId, otro.Id);
        var lista = (await Consultas(ActorDePrueba.DeCliente(Titular)).Listar(propio.PedidoId)).Valor;
        var sinDocumentos = Sembrar("AYA");
        _documentos.Documentos.Remove(sinDocumentos);
        var anterior = (await Consultas(ActorDePrueba.DeCliente(Titular)).Listar(sinDocumentos.PedidoId)).Valor;

        Assert.Equal(CategoriaDeError.NoEncontrado, ajeno.Error!.Categoria);
        Assert.Single(_denegaciones.Eventos);
        Assert.Equal(
            [(ClaseDeDocumento.Boleta, "B001-1", EstadoDeDocumento.Anulado, null), (ClaseDeDocumento.NotaDeBoleta, "BC01-1", EstadoDeDocumento.Emitida, "B001-1")],
            lista.Documentos.Select(d => (d.Clase, d.Numero, d.Estado, d.ComprobanteCitado)));
        Assert.Equal(nota.Id, lista.Documentos[1].DocumentoId);
        Assert.Equal((false, true), (lista.SinComprobantePorCompraAnterior, anterior.SinComprobantePorCompraAnterior));
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-29")]
    public async Task ElPersonalQuedaAuditadoSinDatos_ElExcesoSeRechazaYSinAuditoriaNoSeMuestra_ElTitularNoConsumeNada()
    {
        var comprobante = Sembrar("AYA");

        var abierto = (await Consultas(ActorDePrueba.DeAdministradorCentral()).Abrir(comprobante.PedidoId, comprobante.Id)).Valor;
        var registro = Assert.Single(_auditoria.Solicitudes);
        _limites.Contacto = new ResultadoDeLimiteDePedidos(DecisionDeLimiteDePedidos.Excedido, Ahora);
        var excedido = await Consultas(ActorDePrueba.DeEncargadoDe(ResolucionDeSucursalFalsa.Ayacucho)).Abrir(comprobante.PedidoId, comprobante.Id);
        var delTitular = await Consultas(ActorDePrueba.DeCliente(Titular)).Abrir(comprobante.PedidoId, comprobante.Id);
        _limites.Contacto = ResultadoDeLimiteDePedidos.Permitido;
        _auditoria.Caida = true;
        var sinAuditoria = await Consultas(ActorDePrueba.DeAdministradorCentral()).Abrir(comprobante.PedidoId, comprobante.Id);

        Assert.Equal("Nombre-Centinela", abierto.Adquirente!.Nombre);
        Assert.Equal("https://tienda.ejemplo.test/comprobante/" + comprobante.Codigo.Valor, abierto.DireccionDeVerificacion);
        Assert.Equal((50m, 0m, 50m, "CINCUENTA CON 00/100 SOLES"), (abierto.Subtotal, abierto.Igv, abierto.Total, abierto.ImporteEnLetras));
        Assert.Equal(AccionesAuditables.DocumentoDeCompraConsultado, registro.Accion);
        Assert.Equal(
            ["numero:B001-1", "rol:administrador-central", "tipo:boleta"], registro.Detalle!.Select(d => $"{d.Key}:{d.Value}").Order(StringComparer.Ordinal));
        Assert.Equal(CategoriaDeError.Limite, excedido.Error!.Categoria);
        Assert.True(delTitular.EsExito);
        Assert.Equal(CategoriaDeError.NoDisponible, sinAuditoria.Error!.Categoria);
        Assert.Single(_auditoria.Solicitudes);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-12")]
    public async Task ConElCupoDeConsultasAgotadoNiSiquieraSeSondeaUnPedidoAjeno()
    {
        var comprobante = Sembrar("AYA");
        _limites.Consultas = new ResultadoDeLimiteDePedidos(DecisionDeLimiteDePedidos.Excedido, Ahora);
        _pedidos.Llamadas.Clear();

        var ajeno = await Consultas(ActorDePrueba.DeCliente()).Listar(comprobante.PedidoId);
        var inexistente = await Consultas(ActorDePrueba.DeCliente()).Abrir(Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal((CategoriaDeError.Limite, CategoriaDeError.Limite), (ajeno.Error!.Categoria, inexistente.Error!.Categoria));
        Assert.Empty(_pedidos.Llamadas);
        Assert.Empty(_denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-14")]
    public async Task CualquieraVerificaSinDatosNiDenegaciones_YSoloElTitularConSusTextosAlDiaRecibeSuDocumento()
    {
        var comprobante = Sembrar("AYA");
        Anular(comprobante, 20m);
        var codigo = comprobante.Codigo.Valor;

        var visitante = (await Consultas(ActorDePrueba.Anonimo()).Verificar(codigo)).Valor;
        var otro = (await Consultas(ActorDePrueba.DeCliente()).Verificar(codigo)).Valor;
        var administracion = (await Consultas(ActorDePrueba.DeAdministradorCentral()).Verificar(codigo)).Valor;
        var titular = (await Consultas(ActorDePrueba.DeCliente(Titular)).Verificar(codigo)).Valor;
        _cuentas.Estado = new EstadoDeCuenta(Titular, true, EstadoDeAceptacionDeLosTextos.Pendiente, true, false, false);
        var conTextosPendientes = (await Consultas(ActorDePrueba.DeCliente(Titular)).Verificar(codigo)).Valor;

        // La fecha es la de Lima: emitido a las 03:00 UTC del 29, es 28 en Lima.
        Assert.Equal(new VerificacionDeDocumento(ClaseDeDocumento.Boleta, "B001-1", new DateOnly(2026, 11, 28), 50m, EstadoDeDocumento.Vigente, null), visitante);
        Assert.Equal([visitante, visitante, visitante], [otro, administracion, conTextosPendientes]);
        Assert.Equal(new DocumentoDelTitular(comprobante.PedidoId, comprobante.Id), titular.DelTitular);
        Assert.Empty(_denegaciones.Eventos);
        Assert.Empty(_auditoria.Solicitudes);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-16")]
    public async Task UnCodigoInexistenteYUnoMalFormadoRespondenIgual_SinDenegaciones()
    {
        Sembrar("AYA");

        var respuestas = new List<(CategoriaDeError, string)>();
        foreach (var codigo in new[] { new string('a', 32), null, "", "xyz", new string('A', 32), new string('a', 5000) })
        {
            var resultado = await Consultas(ActorDePrueba.Anonimo()).Verificar(codigo);
            respuestas.Add((resultado.Error!.Categoria, resultado.Error.Clave));
        }

        Assert.Equal((CategoriaDeError.NoEncontrado, "no-encontrado"), Assert.Single(respuestas.Distinct()));
        Assert.Empty(_denegaciones.Eventos);
    }
}
