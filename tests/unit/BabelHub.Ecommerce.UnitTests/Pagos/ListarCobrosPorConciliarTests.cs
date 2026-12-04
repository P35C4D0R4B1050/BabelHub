using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pagos;

namespace BabelHub.Ecommerce.UnitTests.Pagos;

/// <summary>
/// La lista de cobros por conciliar de la administración central (T64; PAG-67, PAG-68, AC-PAG-59): solo la administración central, paginada, del más antiguo al más nuevo y <b>sin datos personales ni la orden de la pasarela</b>.
/// El entorno trae además una compra con un intento <c>iniciado</c>, que nunca debe aparecer en la lista.
/// </summary>
public sealed class ListarCobrosPorConciliarTests
{
    private sealed record Contexto(EntornoDeConfirmacion Base, ListarCobrosPorConciliar Listar, CobrosPorConciliarDePagos Fachada)
    {
        public EntornoDePagos E => Base.Entorno;
    }

    private static async Task<Contexto> Entorno()
    {
        var b = await EntornoDeConfirmacion.ConIntentoIniciado();
        var e = b.Entorno;
        var listar = new ListarCobrosPorConciliar(e.Autorizador, e.Repositorio, e.Unidad);
        var cerrar = new CerrarCobroPorConciliar(e.Autorizador, e.Repositorio, e.Unidad, new BloqueoDeIntenciones(e.Repositorio, e.Cuenta), e.Auditoria, e.Reloj);
        var reembolsar = new ReembolsarCobroPorConciliar(e.Autorizador, e.Repositorio, e.Unidad, new BloqueoDeIntenciones(e.Repositorio, e.Cuenta), e.Pasarela, e.Auditoria, e.Reloj, OpcionesDelCobro.PorDefecto);
        return new Contexto(b, listar, new CobrosPorConciliarDePagos(listar, cerrar, reembolsar));
    }

    private static async Task<IntentoDeCobro> Sembrar(EntornoDePagos e, DateTimeOffset detectado, decimal cobrado = 150m, string moneda = "PEN", string orden = "ORD-SECRETA-9")
    {
        var intento = IntentoDeCobro.Iniciar(Guid.NewGuid(), Guid.NewGuid(), Domain.Pagos.MedioDePago.Yape, Importe.De(140m), detectado.AddMinutes(-31));
        Assert.True(intento.MarcarPorConciliar(orden, Importe.De(cobrado), moneda, detectado));
        await e.Repositorio.AgregarIntento(intento);
        return intento;
    }

    private static void ComoAdministrador(EntornoDePagos e) => e.Actor.Establecer(ActorActual.DeUsuario(Guid.NewGuid(), "administrador-central"));

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task La_administracion_central_ve_los_cobros_por_conciliar_con_lo_cobrado_y_cuando_se_detectaron_sin_los_demas_intentos()
    {
        var c = await Entorno();
        var detectado = c.E.Reloj.Ahora;
        var intento = await Sembrar(c.E, detectado, 139.99m, "USD");
        ComoAdministrador(c.E);

        var resultado = await c.Listar.Ejecutar(new EntradaDeListarCobrosPorConciliar(1, 20));

        Assert.True(resultado.EsExito);
        var fila = Assert.Single(resultado.Valor.Cobros);
        Assert.Equal(new CobroPorConciliarVista(intento.Id, intento.IntencionId, 139.99m, "USD", detectado), fila);
        Assert.Equal(1, resultado.Valor.Total);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    [Trait("Criterio", "AC-PAG-58")]
    public async Task La_lista_no_lleva_datos_personales_ni_la_orden_de_la_pasarela()
    {
        var c = await Entorno();
        await Sembrar(c.E, c.E.Reloj.Ahora, orden: "ORD-SECRETA-9");
        ComoAdministrador(c.E);

        var pagina = (await c.Listar.Ejecutar(new EntradaDeListarCobrosPorConciliar(1, 20))).Valor;

        var propiedades = typeof(CobroPorConciliarVista).GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["DetectadoEn", "ImporteCobrado", "IntentoId", "Moneda", "PedidoId"], propiedades);
        Assert.DoesNotContain("ORD-SECRETA-9", pagina.Cobros.Single().ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task La_lista_va_del_mas_antiguo_al_mas_nuevo_y_se_pagina_con_su_total()
    {
        var c = await Entorno();
        var inicio = c.E.Reloj.Ahora;
        var tercero = await Sembrar(c.E, inicio.AddMinutes(30));
        var primero = await Sembrar(c.E, inicio.AddMinutes(10));
        var segundo = await Sembrar(c.E, inicio.AddMinutes(20));
        ComoAdministrador(c.E);

        var primera = (await c.Listar.Ejecutar(new EntradaDeListarCobrosPorConciliar(1, 2))).Valor;
        var ultima = (await c.Listar.Ejecutar(new EntradaDeListarCobrosPorConciliar(2, 2))).Valor;

        Assert.Equal([primero.Id, segundo.Id], primera.Cobros.Select(x => x.IntentoId));
        Assert.Equal([tercero.Id], ultima.Cobros.Select(x => x.IntentoId));
        Assert.Equal(3, primera.Total);
        Assert.Equal(3, ultima.Total);
        Assert.Equal((1, 2), (primera.Pagina, primera.Tamano));
        Assert.Equal((2, 2), (ultima.Pagina, ultima.Tamano));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-59")]
    [InlineData(0, 20, "pagina")]
    [InlineData(-1, 20, "pagina")]
    [InlineData(1, 0, "tamano")]
    [InlineData(1, 101, "tamano")]
    public async Task Una_pagina_o_un_tamano_invalidos_son_validacion_sin_leer_nada(int pagina, int tamano, string campo)
    {
        var c = await Entorno();
        ComoAdministrador(c.E);
        var operaciones = c.E.Repositorio.Operaciones;

        var resultado = await c.Listar.Ejecutar(new EntradaDeListarCobrosPorConciliar(pagina, tamano));

        Assert.Equal(CategoriaDeError.Validacion, resultado.Error!.Categoria);
        Assert.Equal(campo, Assert.Single(resultado.Error.Errores!).Campo);
        Assert.Equal(operaciones, c.E.Repositorio.Operaciones);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-59")]
    [InlineData("cliente")]
    [InlineData("encargado-de-sucursal")]
    [InlineData("logistica")]
    public async Task Cualquier_otro_rol_recibe_prohibido_sin_leer_nada_y_queda_el_acceso_denegado(string rol)
    {
        var c = await Entorno();
        await Sembrar(c.E, c.E.Reloj.Ahora);
        c.E.Actor.Establecer(ActorActual.DeUsuario(Guid.NewGuid(), rol, rol == "encargado-de-sucursal" ? Guid.NewGuid() : null));
        var operaciones = c.E.Repositorio.Operaciones;

        var directo = await c.Listar.Ejecutar(new EntradaDeListarCobrosPorConciliar(1, 20));
        var porLaFachada = await c.Fachada.Listar(1, 20);

        Assert.Equal(CategoriaDeError.Prohibido, directo.Error!.Categoria);
        Assert.Equal(CategoriaDeError.Prohibido, porLaFachada.Error!.Categoria);
        Assert.Equal(2, c.E.Denegaciones.Eventos.Count);
        Assert.Equal(operaciones, c.E.Repositorio.Operaciones);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task Un_visitante_sin_sesion_recibe_no_autenticado()
    {
        var c = await Entorno();
        c.E.Actor.Establecer(ActorActual.Anonimo());

        var resultado = await c.Listar.Ejecutar(new EntradaDeListarCobrosPorConciliar(1, 20));

        Assert.Equal(CategoriaDeError.NoAutenticado, resultado.Error!.Categoria);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-59")]
    public async Task La_fachada_cierra_un_cobro_con_su_motivo_y_este_sale_de_la_lista_y_otro_rol_no_puede_cerrarlo()
    {
        var c = await Entorno();
        var intento = c.Base.Intento;
        Assert.True(intento.MarcarPorConciliar("ORD-9", Importe.De(150m), "PEN", c.E.Reloj.Ahora));
        await c.E.Repositorio.GuardarIntento(intento);

        c.E.Actor.Establecer(ActorActual.DeUsuario(Guid.NewGuid(), "cliente"));
        var comoCliente = await c.Fachada.Cerrar(new EntradaDeCerrarCobroPorConciliar(c.Base.IntentoId, MotivoDeCierreDelCobro.ConciliadoConElPanel));
        ComoAdministrador(c.E);
        var antes = await c.Fachada.Listar(1, 20);
        var cerrado = await c.Fachada.Cerrar(new EntradaDeCerrarCobroPorConciliar(c.Base.IntentoId, MotivoDeCierreDelCobro.ConciliadoConElPanel));
        var despues = await c.Fachada.Listar(1, 20);

        Assert.Equal(CategoriaDeError.Prohibido, comoCliente.Error!.Categoria);
        Assert.Equal(c.Base.IntentoId, Assert.Single(antes.Valor.Cobros).IntentoId);
        Assert.True(cerrado.EsExito);
        Assert.Equal(c.Base.IntentoId, cerrado.Valor);
        Assert.Empty(despues.Valor.Cobros);
        Assert.Equal(0, despues.Valor.Total);
    }
}
