using BabelHub.Inventario.Application.Fuentes;
using BabelHub.Inventario.Application.Fuentes.Interno;
using BabelHub.Inventario.Application.Plataforma;
using BabelHub.Inventario.Domain.Fuentes;
using BabelHub.Inventario.UnitTests.Soporte;

namespace BabelHub.Inventario.UnitTests.Fuentes;

/// <summary>T14: consultar una fuente, listarlas y sus existencias, con el alcance por sucursal comprobado en la Aplicación (FUE-08, FUE-09, FUE-11, FUE-18).</summary>
public sealed class ConsultasDeFuenteTests
{
    private static ConsultarFuente Consultar(EntornoDeFuentes e) => new(e.Autorizador, new ValidadorDeConsultarFuente(), e.Lectura, e.Fuentes, e.Totales);

    private static ListarFuentes Listar(EntornoDeFuentes e) => new(e.Autorizador, e.Lectura, e.Fuentes);

    private static ConsultarExistenciasDeSucursal Existencias(EntornoDeFuentes e) => e.ConsultarExistencias();

    private static ConsultarExistenciasDeSucursalEntrada De(string codigo, IReadOnlyCollection<Guid>? ediciones = null, EstadoDeExistencia? estado = null, int pagina = 1, int tamano = 20) =>
        new(codigo, ediciones, estado, pagina, tamano);

    // --- ConsultarFuente ---

    [Fact]
    [Trait("Criterio", "AC-FUE-09")]
    public async Task ConsultarFuente_ComoAdministrador_VeSusTotalesDeFisicoReservadoYVendible()
    {
        var entorno = new EntornoDeFuentes();
        var a = entorno.Impresa();
        var b = entorno.Impresa();
        entorno.Existencias.Poner(entorno.Cusco.Id, a, 9, 1);
        entorno.Existencias.Poner(entorno.Cusco.Id, b, 5, 5);
        entorno.Reservas.Vencidas.Add(new UnidadesVencidas(entorno.Cusco.Id, b, 2));
        entorno.Existencias.Poner(entorno.Lima.Id, a, 100, 0);

        var resultado = await Consultar(entorno).Ejecutar(new ConsultarFuenteEntrada("cusco"));

        var detalle = resultado.Valor;
        Assert.Equal(("cusco", entorno.Cusco.Id), (detalle.Codigo, detalle.Id));
        Assert.Equal((14, 6, 10), (detalle.FisicoTotal, detalle.ReservadoTotal, detalle.VendibleTotal));
    }

    [Fact]
    [Trait("Criterio", "AC-FUE-09")]
    public async Task ConsultarFuente_NoDependeDeNingunaOperacionQueEscribaStock()
    {
        var parametros = typeof(ConsultarFuente).GetConstructors().Single().GetParameters().Select(p => p.ParameterType).ToList();

        Assert.DoesNotContain(parametros, t => t == typeof(IMovimientosDeStock) || t == typeof(IAplicadorDeMovimientos) || t == typeof(IRepositorioDeExistencias));
        Assert.Contains(typeof(TotalesDeFuente), parametros);

        var entorno = new EntornoDeFuentes();
        await Consultar(entorno).Ejecutar(new ConsultarFuenteEntrada("cusco"));
        Assert.Empty(entorno.Existencias.Movimientos);
        Assert.Empty(entorno.Existencias.Liberaciones);
        Assert.DoesNotContain(entorno.Bitacora.Llamadas, l => l.StartsWith("existencias.Aplicar", StringComparison.Ordinal) || l.StartsWith("existencias.Bloquear", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "AC-FUE-09")]
    public async Task ConsultarFuente_UnaFuenteInexistente_EsNoEncontradaYElCodigoInvalidoEsValidacion()
    {
        var entorno = new EntornoDeFuentes();

        var inexistente = await Consultar(entorno).Ejecutar(new ConsultarFuenteEntrada("piura"));
        var invalido = await Consultar(entorno).Ejecutar(new ConsultarFuenteEntrada("Cusco"));

        Assert.Equal(CategoriaDeError.NoEncontrado, inexistente.Error!.Categoria);
        Assert.Equal(CategoriaDeError.Validacion, invalido.Error!.Categoria);
    }

    public static TheoryData<string, ActorDePrueba, CategoriaDeError, string> ActoresSinAccesoAUnaFuente() => new()
    {
        { "encargado de otra", ActorDePrueba.DeEncargadoDe(Guid.NewGuid()), CategoriaDeError.Prohibido, "fuera-de-sucursal" },
        { "logística", ActorDePrueba.DePersonalDeLogistica(), CategoriaDeError.Prohibido, "fuera-de-rol" },
        { "cliente", ActorDePrueba.DeCliente(), CategoriaDeError.Prohibido, "fuera-de-rol" },
        { "integración", ActorDePrueba.DeIntegracion("e-commerce"), CategoriaDeError.Prohibido, "fuera-de-rol" },
        { "sistema", ActorDePrueba.DelSistema(), CategoriaDeError.Prohibido, "fuera-de-rol" },
        { "visitante", ActorDePrueba.Anonimo(), CategoriaDeError.NoAutenticado, "sin-sesion" },
        { "sin contexto", ActorDePrueba.SinContexto(), CategoriaDeError.NoAutenticado, "sin-sesion" },
    };

    [Theory]
    [Trait("Criterio", "AC-FUE-09")]
    [Trait("Criterio", "AC-PNL-05")]
    [MemberData(nameof(ActoresSinAccesoAUnaFuente))]
    public async Task ConsultarFuente_SinAccesoAEsaFuente_SeRechazaConUnSoloEventoSinLeerTotales(string etiqueta, ActorDePrueba actor, CategoriaDeError categoria, string motivo)
    {
        var entorno = new EntornoDeFuentes(actor);

        var resultado = await Consultar(entorno).Ejecutar(new ConsultarFuenteEntrada("cusco"));

        Assert.Equal(categoria, resultado.Error!.Categoria);
        Assert.Equal([motivo], entorno.MotivosDeDenegacion);
        Assert.Equal(0, entorno.Lectura.Instantaneas);
        Assert.NotNull(etiqueta);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-05")]
    public async Task ConsultarFuente_ElEncargadoRecibeLosTotalesDeLaSuyaSinContacto_YLaAdministracionConEl()
    {
        var entorno = new EntornoDeFuentes();
        const string Numero = "+51 944 555 666";
        var piura = Fuente.Registrar(Fuente.IdentificadorDe("piura"), "piura", "Piura", "piura", Numero, false);
        entorno.Fuentes.Fuentes.Add(piura);
        entorno.Existencias.Poner(piura.Id, entorno.Impresa(), 20, 3);
        var delEncargado = new ConsultarFuente(
            new AutorizadorDeFuentes(ActorDePrueba.DeEncargadoDe(piura.Id), entorno.Denegaciones), new ValidadorDeConsultarFuente(), entorno.Lectura, entorno.Fuentes, entorno.Totales);

        var propia = (await delEncargado.Ejecutar(new ConsultarFuenteEntrada("piura"))).Valor;
        var comoAdministracion = (await Consultar(entorno).Ejecutar(new ConsultarFuenteEntrada("piura"))).Valor;

        Assert.Equal((20, 3, 17), (propia.FisicoTotal, propia.ReservadoTotal, propia.VendibleTotal));
        Assert.Null(propia.ContactoDeNotificacion);
        Assert.Equal(Numero, comoAdministracion.ContactoDeNotificacion);
        Assert.Empty(entorno.Denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-05")]
    public async Task ConsultarFuente_ElEncargadoQuePideOtraUnaInexistenteOUnCodigoMalFormado_RecibeElMismoRechazo()
    {
        var entorno = new EntornoDeFuentes();
        var caso = new ConsultarFuente(
            new AutorizadorDeFuentes(ActorDePrueba.DeEncargadoDe(entorno.Ayacucho.Id), entorno.Denegaciones), new ValidadorDeConsultarFuente(), entorno.Lectura, entorno.Fuentes, entorno.Totales);

        var ajena = await caso.Ejecutar(new ConsultarFuenteEntrada("cusco"));
        var inexistente = await caso.Ejecutar(new ConsultarFuenteEntrada("piura"));
        var malFormado = await caso.Ejecutar(new ConsultarFuenteEntrada("Cusco!"));

        Assert.All([ajena, inexistente, malFormado], r => Assert.Equal(CategoriaDeError.Prohibido, r.Error!.Categoria));
        Assert.Equal(["fuera-de-sucursal", "fuera-de-sucursal", "fuera-de-sucursal"], entorno.MotivosDeDenegacion);
        Assert.Equal(0, entorno.Lectura.Instantaneas);
    }

    // --- ListarFuentes ---

    [Fact]
    [Trait("Criterio", "AC-FUE-06")]
    public async Task ListarFuentes_LaAdministracionVeTodas_ElEncargadoSoloLaSuya()
    {
        var admin = new EntornoDeFuentes();
        var encargadoDeCusco = new EntornoDeFuentes(ActorDePrueba.DeEncargadoDe(Fuente.IdentificadorDe("cusco")));
        var encargadoDeOtra = new EntornoDeFuentes(ActorDePrueba.DeEncargadoDe(Fuente.IdentificadorDe("piura")));

        var todas = await Listar(admin).Ejecutar(new ListarFuentesEntrada());
        var suya = await Listar(encargadoDeCusco).Ejecutar(new ListarFuentesEntrada());
        var deOtraSucursal = await Listar(encargadoDeOtra).Ejecutar(new ListarFuentesEntrada());

        Assert.Equal(["ayacucho", "cusco", "lima"], todas.Valor.Select(f => f.Codigo));
        Assert.Equal(["cusco"], suya.Valor.Select(f => f.Codigo));
        Assert.Empty(deOtraSucursal.Valor); // el encargado de una sucursal que no está entre las fuentes no ve ninguna

        // El encargado de una sucursal que sí existe en su entorno ve exactamente la suya.
        var propio = new EntornoDeFuentes();
        var actor = ActorDePrueba.DeEncargadoDe(propio.Ayacucho.Id);
        var ve = await new ListarFuentes(new AutorizadorDeFuentes(actor, propio.Denegaciones), propio.Lectura, propio.Fuentes).Ejecutar(new ListarFuentesEntrada());
        Assert.Equal(["ayacucho"], ve.Valor.Select(f => f.Codigo));
    }

    [Fact]
    [Trait("Criterio", "AC-FUE-06")]
    public async Task ListarFuentes_UnEncargadoSinSucursalNoVeNinguna_YLogisticaYClienteSeRechazan()
    {
        var sinSucursal = new EntornoDeFuentes(ActorDePrueba.DeEncargadoDe(Guid.Empty));
        var logistica = new EntornoDeFuentes(ActorDePrueba.DePersonalDeLogistica());
        var cliente = new EntornoDeFuentes(ActorDePrueba.DeCliente());

        Assert.Empty((await Listar(sinSucursal).Ejecutar(new ListarFuentesEntrada())).Valor);
        Assert.Equal(CategoriaDeError.Prohibido, (await Listar(logistica).Ejecutar(new ListarFuentesEntrada())).Error!.Categoria);
        Assert.Equal(CategoriaDeError.Prohibido, (await Listar(cliente).Ejecutar(new ListarFuentesEntrada())).Error!.Categoria);
        Assert.Equal(["fuera-de-rol"], logistica.MotivosDeDenegacion);
    }

    // --- Existencias de una sucursal ---

    [Fact]
    [Trait("Criterio", "AC-FUE-06")]
    public async Task Existencias_ElEncargadoDeAyacuchoPideCusco_SeRechazaConSuEventoYNoSeLeeNada()
    {
        var entorno = new EntornoDeFuentes();
        var encargado = ActorDePrueba.DeEncargadoDe(entorno.Ayacucho.Id);
        var caso = entorno.ConsultarExistencias(encargado);

        var resultado = await caso.Ejecutar(De("cusco"));

        Assert.Equal(CategoriaDeError.Prohibido, resultado.Error!.Categoria);
        Assert.Equal(["fuera-de-sucursal"], entorno.MotivosDeDenegacion);
        Assert.Equal(0, entorno.Lectura.Instantaneas);
        Assert.DoesNotContain("existencias.LeerDeLaFuente", entorno.Bitacora.Llamadas);
    }

    [Fact]
    [Trait("Criterio", "AC-FUE-06")]
    public async Task Existencias_ElEncargadoPideUnaFuenteQueNoExiste_RecibeElMismoRechazoQueUnaAjena()
    {
        var entorno = new EntornoDeFuentes();
        var caso = entorno.ConsultarExistencias(ActorDePrueba.DeEncargadoDe(entorno.Ayacucho.Id));

        var inexistente = await caso.Ejecutar(De("piura"));
        var invalido = await caso.Ejecutar(De("Piura!"));
        var ajena = await caso.Ejecutar(De("cusco"));

        Assert.All([inexistente, invalido, ajena], r => Assert.Equal(CategoriaDeError.Prohibido, r.Error!.Categoria));
        Assert.Equal(["fuera-de-sucursal", "fuera-de-sucursal", "fuera-de-sucursal"], entorno.MotivosDeDenegacion);
    }

    [Theory]
    [Trait("Criterio", "AC-FUE-06")]
    [InlineData("logistica")]
    [InlineData("cliente")]
    [InlineData("integracion")]
    [InlineData("visitante")]
    [InlineData("sin-contexto")]
    public async Task Existencias_LogisticaClienteYLosQueNoSonDeLaSucursal_SeRechazanConSuEvento(string quien)
    {
        var actor = quien switch
        {
            "logistica" => ActorDePrueba.DePersonalDeLogistica(),
            "cliente" => ActorDePrueba.DeCliente(),
            "integracion" => ActorDePrueba.DeIntegracion("e-commerce"),
            "visitante" => ActorDePrueba.Anonimo(),
            _ => ActorDePrueba.SinContexto(),
        };
        var entorno = new EntornoDeFuentes(actor);

        var resultado = await Existencias(entorno).Ejecutar(De("cusco"));

        Assert.False(resultado.EsExito);
        Assert.Single(entorno.Denegaciones.Eventos);
        Assert.Equal(0, entorno.Lectura.Instantaneas);
    }

    [Fact]
    [Trait("Criterio", "AC-FUE-06")]
    public async Task Existencias_UnEncargadoSinSucursalNoEsComodin()
    {
        var entorno = new EntornoDeFuentes(ActorDePrueba.DeEncargadoDe(Guid.Empty));

        var resultado = await Existencias(entorno).Ejecutar(De("cusco"));

        Assert.Equal(CategoriaDeError.Prohibido, resultado.Error!.Categoria);
        Assert.Equal(["fuera-de-sucursal"], entorno.MotivosDeDenegacion);
    }

    [Fact]
    [Trait("Criterio", "AC-FUE-07")]
    public async Task Existencias_ElEncargadoDeLaFuente_VeSoloLosTitulosQueElCatalogoResolvio_ConSusCifras()
    {
        var entorno = new EntornoDeFuentes();
        var catedral = entorno.Impresa();
        var otro = entorno.Impresa();
        entorno.Existencias.Poner(entorno.Ayacucho.Id, catedral, 9, 1);
        entorno.Existencias.Poner(entorno.Ayacucho.Id, otro, 4, 0);
        entorno.Existencias.Poner(entorno.Cusco.Id, catedral, 50, 0);
        var caso = entorno.ConsultarExistencias(ActorDePrueba.DeEncargadoDe(entorno.Ayacucho.Id));

        var resultado = await caso.Ejecutar(De("ayacucho", [catedral, catedral]));

        var existencia = Assert.Single(resultado.Valor.Elementos);
        Assert.Equal((catedral, 9, 1, 8, EstadoDeExistencia.Normal), (existencia.EdicionId, existencia.Fisico, existencia.Reservado, existencia.Vendible, existencia.Estado));
        Assert.Equal(1, resultado.Valor.Total);
        Assert.Empty(entorno.Denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-FUE-15")]
    public async Task Existencias_ElEstadoSegunElVendible_SinStockBajoYNormal_YElFiltroPorEstado()
    {
        var entorno = new EntornoDeFuentes();
        var cero = entorno.Impresa();
        var dos = entorno.Impresa();
        var tres = entorno.Impresa();
        entorno.Existencias.Poner(entorno.Lima.Id, cero, 4, 4);
        entorno.Existencias.Poner(entorno.Lima.Id, dos, 2, 0);
        entorno.Existencias.Poner(entorno.Lima.Id, tres, 3, 0);

        var todas = await Existencias(entorno).Ejecutar(De("lima"));
        var soloBajo = await Existencias(entorno).Ejecutar(De("lima", estado: EstadoDeExistencia.Bajo));

        Assert.Equal(
            [(cero, EstadoDeExistencia.SinStock), (dos, EstadoDeExistencia.Bajo), (tres, EstadoDeExistencia.Normal)],
            todas.Valor.Elementos.OrderBy(e => new[] { cero, dos, tres }.ToList().IndexOf(e.EdicionId)).Select(e => (e.EdicionId, e.Estado)));
        Assert.Equal([dos], soloBajo.Valor.Elementos.Select(e => e.EdicionId));
    }

    [Fact]
    [Trait("Criterio", "AC-FUE-07")]
    public async Task Existencias_LaAdministracionPuedeVerCualquierFuente_YUnaInexistenteEsNoEncontrada()
    {
        var entorno = new EntornoDeFuentes();
        var libro = entorno.Impresa();
        entorno.Existencias.Poner(entorno.Cusco.Id, libro, 3, 0);

        var cusco = await Existencias(entorno).Ejecutar(De("cusco"));
        var inexistente = await Existencias(entorno).Ejecutar(De("piura"));

        Assert.Single(cusco.Valor.Elementos);
        Assert.Equal(CategoriaDeError.NoEncontrado, inexistente.Error!.Categoria);
        Assert.Empty(entorno.Denegaciones.Eventos);
    }

    // --- Paneles de gestión: unidades vendidas por edición y filtro «con físico» (PNL-06, PNL-07, PNL-09) ---

    [Fact]
    [Trait("Criterio", "AC-PNL-07")]
    [Trait("Criterio", "AC-PNL-09")]
    public async Task Existencias_CadaEdicionTraeSusUnidadesVendidasDeLaVentana_YSumanLaCifraDeLaSucursal()
    {
        var entorno = new EntornoDeFuentes();
        var rayuela = entorno.Impresa();
        var catedral = entorno.Impresa();
        var sinVentas = entorno.Impresa();
        foreach (var edicion in new[] { rayuela, catedral, sinVentas })
        {
            entorno.Existencias.Poner(entorno.Ayacucho.Id, edicion, 5, 0);
        }

        var repartido = Guid.NewGuid();
        var devuelto = Guid.NewGuid();
        entorno.Ventas.Ventas.Add(new VentaAtribuida(Guid.NewGuid(), rayuela, entorno.Ayacucho.Id, 3));
        entorno.Ventas.Ventas.Add(new VentaAtribuida(devuelto, catedral, entorno.Ayacucho.Id, 4));
        entorno.Ventas.Ventas.Add(new VentaAtribuida(repartido, rayuela, entorno.Ayacucho.Id, 1));
        entorno.Ventas.Ventas.Add(new VentaAtribuida(repartido, rayuela, entorno.Cusco.Id, 8));
        entorno.Reingresos.Reingresos.Add(new UnidadesReingresadas(devuelto, catedral, 1));

        var existencias = (await entorno.ConsultarExistencias(ActorDePrueba.DeEncargadoDe(entorno.Ayacucho.Id)).Ejecutar(De("ayacucho"))).Valor;
        var unidades = await new ConsultarUnidadesVendidas(
            entorno.Autorizador, new ValidadorDeConsultarUnidadesVendidas(), entorno.Fuentes, entorno.Ventas, entorno.Reingresos, entorno.Reloj).Ejecutar(new ConsultarUnidadesVendidasEntrada("ayacucho"));

        var porEdicion = existencias.Elementos.ToDictionary(e => e.EdicionId, e => e.Vendidas30);
        Assert.Equal(4, porEdicion[rayuela]);
        Assert.Equal(3, porEdicion[catedral]);
        Assert.Equal(0, porEdicion[sinVentas]);
        Assert.Equal(unidades.Valor.Total, porEdicion.Values.Sum());
        // La ventana es la de la cifra de la sucursal y se pide la red completa (SEL-46).
        var (fuente, desde, hasta) = entorno.Ventas.Consultas[0];
        Assert.Equal((null, EntornoDeFuentes.Ahora.AddDays(-30), EntornoDeFuentes.Ahora), (fuente, desde, hasta));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-07")]
    public async Task Existencias_VeinticincoEdiciones_EnPaginasDe20SinRepetirNiOmitir()
    {
        var entorno = new EntornoDeFuentes();
        var todas = Enumerable.Range(0, 25).Select(_ => entorno.Impresa()).ToList();
        todas.ForEach(e => entorno.Existencias.Poner(entorno.Ayacucho.Id, e, 3, 0));

        var primera = (await Existencias(entorno).Ejecutar(De("ayacucho"))).Valor;
        var segunda = (await Existencias(entorno).Ejecutar(De("ayacucho", pagina: 2))).Valor;

        Assert.Equal((20, 5, 25), (primera.Elementos.Count, segunda.Elementos.Count, segunda.Total));
        Assert.Equal(todas.Order(OrdenDeBloqueo.DeIdentificadores), primera.Elementos.Concat(segunda.Elementos).Select(e => e.EdicionId));
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-06")]
    public async Task Existencias_SinStockVendibleConFisico_DejaFueraALasDeFisicoCero()
    {
        var entorno = new EntornoDeFuentes();
        var reservadoTodo = entorno.Impresa();
        var sinFisico = entorno.Impresa();
        var bajo = entorno.Impresa();
        entorno.Existencias.Poner(entorno.Ayacucho.Id, reservadoTodo, 2, 2);
        entorno.Existencias.Poner(entorno.Ayacucho.Id, sinFisico, 0, 0);
        entorno.Existencias.Poner(entorno.Ayacucho.Id, bajo, 1, 0);

        var alerta = (await Existencias(entorno).Ejecutar(De("ayacucho", estado: EstadoDeExistencia.SinStock) with { ConFisico = true })).Valor;
        var conFisico = (await Existencias(entorno).Ejecutar(De("ayacucho") with { ConFisico = true })).Valor;
        var sinFiltro = (await Existencias(entorno).Ejecutar(De("ayacucho"))).Valor;

        Assert.Equal([reservadoTodo], alerta.Elementos.Select(e => e.EdicionId));
        Assert.Equal(1, alerta.Total);
        Assert.Equal(new[] { reservadoTodo, bajo }.Order(OrdenDeBloqueo.DeIdentificadores), conFisico.Elementos.Select(e => e.EdicionId));
        Assert.Equal(3, sinFiltro.Total);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-07")]
    public async Task Existencias_UnaPaginaVaciaOUnRechazo_NoConsultanLasVentas()
    {
        var entorno = new EntornoDeFuentes();

        await Existencias(entorno).Ejecutar(De("ayacucho"));
        await entorno.ConsultarExistencias(ActorDePrueba.DeEncargadoDe(entorno.Ayacucho.Id)).Ejecutar(De("cusco"));

        Assert.Empty(entorno.Ventas.Consultas);
    }

    [Theory]
    [Trait("Criterio", "AC-FUE-07")]
    [InlineData(0, 20, "pagina")]
    [InlineData(1, 0, "tamano")]
    [InlineData(1, 101, "tamano")]
    public async Task Existencias_ConPaginaOTamanoFueraDeRango_EsValidacion(int pagina, int tamano, string campo)
    {
        var resultado = await Existencias(new EntornoDeFuentes()).Ejecutar(De("cusco", pagina: pagina, tamano: tamano));

        Assert.Equal(CategoriaDeError.Validacion, resultado.Error!.Categoria);
        Assert.Contains(resultado.Error.Errores, e => e.Campo == campo);
    }

    [Fact]
    [Trait("Criterio", "AC-FUE-07")]
    public async Task Existencias_ConMasDeCincuentaEdicionesOUnaVacia_EsValidacion()
    {
        var entorno = new EntornoDeFuentes();

        var muchas = await Existencias(entorno).Ejecutar(De("cusco", [.. Enumerable.Range(0, 51).Select(_ => Guid.NewGuid())]));
        var vacia = await Existencias(entorno).Ejecutar(De("cusco", [Guid.Empty]));

        Assert.Contains(muchas.Error!.Errores, e => e.Campo == "edicionId");
        Assert.Contains(vacia.Error!.Errores, e => e.Campo == "edicionId");
    }

    [Fact]
    [Trait("Criterio", "AC-FUE-07")]
    public async Task Existencias_LaPaginacionTieneTopeYDevuelveElTotal()
    {
        var entorno = new EntornoDeFuentes();
        for (var i = 0; i < 5; i++)
        {
            entorno.Existencias.Poner(entorno.Lima.Id, entorno.Impresa(), 3, 0);
        }

        var segunda = await Existencias(entorno).Ejecutar(De("lima", pagina: 2, tamano: 2));

        Assert.Equal((5, 2, 2), (segunda.Valor.Total, segunda.Valor.Elementos.Count, segunda.Valor.Pagina));
    }
}
