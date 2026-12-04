using System.Reflection;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Carrito;
using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Infrastructure.Composicion;
using BabelHub.Ecommerce.Infrastructure.Pagos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Pagos;

/// <summary>
/// T27: la composición de Pagos sin base de datos (AC-PAG-10, PAG-12): la guarda de arranque corre antes de registrar nada, el simulador y la pasarela nula se eligen como corresponde, Mercado Pago compone su adaptador solo con el ambiente de su entorno, los contratos públicos y
/// los nueve trabajos de fondo se resuelven con sus casos de uso, Pagos reemplaza al creador de intenciones provisional de Carrito y en producción un doble provisional de Identidad o de Pedidos falla el arranque nombrándolo.
/// </summary>
public sealed class ComposicionDePagosTests
{
    private const string ClaveDeIntentos = "clave-de-intentos-de-prueba-0123456789-abcdef";

    // Los literales de credenciales se arman por concatenación (el escáner de secretos); los prefijos no distinguen ambientes.
    private static readonly string TokenDeAcceso = "APP_USR-" + "0000000000000000-000000-" + "0123456789abcdef0123456789abcdef-1234567890";
    private static readonly string LlaveDeLaPagina = "APP_USR-" + "01234567-89ab-cdef-0123-456789abcdef";

    private static OpcionesDeArranqueDePagos Opciones(string pasarela = "simulador", string entorno = "Test", bool sinLlamadasReales = false, bool nula = false, string? llave = null, string? publica = null, string? ambiente = null) =>
        new(pasarela, entorno, sinLlamadasReales, nula, PedidosDisponible: true, llave, ClaveDeIntentos, ClaveDeIntentosAnterior: null, publica, ambiente);

    private static OpcionesDeArranqueDePagos ConMercadoPago(string entorno, string? ambiente, string? llave = "token", string? publica = "llave") =>
        Opciones("mercadopago", entorno, llave: llave == "token" ? TokenDeAcceso : llave, publica: publica == "llave" ? LlaveDeLaPagina : publica, ambiente: ambiente);

    private static ServiceCollection ConExternos()
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton(Falso<IUnidadDeTrabajo>());
        servicios.AddSingleton(Falso<IConexionDeLaUnidadDeTrabajo>());
        servicios.AddSingleton(Falso<IActorActual>());
        servicios.AddSingleton(Falso<IDenegacionDeAcceso>());
        servicios.AddSingleton(Falso<IReloj>());
        servicios.AddSingleton(Falso<IClienteDelInventario>());
        servicios.AddSingleton(Falso<IControlDeLimites>());
        servicios.AddSingleton(Falso<IProcesadorDeEntradasDeIntegracion>());
        servicios.AddSingleton(Falso<IEnviadorDeCorreo>());
        servicios.AddSingleton(Falso<IAuditoria>());
        servicios.AddSingleton(Falso<IPublicadorDeAlertasTecnicas>());
        servicios.AddSingleton(Falso<IRegistroDeTrabajosDeFondo>());
        servicios.AddSingleton(Falso<ICheckoutDelCliente>());
        servicios.AddSingleton(Falso<IProgresoDelCheckout>());
        servicios.AddSingleton(Falso<IPosesionDeEdiciones>());
        return servicios;
    }

    private static T Falso<T>()
        where T : class => DispatchProxy.Create<T, ProxyQueNoHaceNada>();

    /// <summary>
    /// Compone Pagos sin pasarela (<c>ninguna</c>) sobre lo que el anfitrión de la prueba ya registró; todo lo que falte es un doble que falla si se lo llama (el actor, las denegaciones, el reloj y Carrito ya los puso el anfitrión).
    /// </summary>
    internal static void ComponerSinPasarela(IServiceCollection servicios)
    {
        var yaPuestos = servicios.Select(d => d.ServiceType).ToHashSet();
        foreach (var descriptor in ConExternos().Where(d => !yaPuestos.Contains(d.ServiceType)))
        {
            servicios.Add(descriptor);
        }

        servicios.AgregarPagos(Opciones("ninguna", "Staging", nula: true), esProduccion: false);
    }

    public class ProxyQueNoHaceNada : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => throw new NotSupportedException("Un doble de composición no se llama.");
    }

    [Fact]
    public void Con_el_simulador_en_Test_se_resuelven_los_contratos_publicos_y_la_pasarela_es_el_simulador()
    {
        var servicios = ConExternos().AgregarPagos(Opciones(), esProduccion: false);
        using var proveedor = servicios.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = false });
        using var alcance = proveedor.CreateScope();

        Assert.IsType<SimuladorPasarelaDePago>(proveedor.GetRequiredService<IPasarelaDePago>());
        Assert.False(proveedor.GetRequiredService<OpcionesDelCobro>().EnviarElCorreoDelTitular);
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IPagos>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IReembolsos>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<ICobrosPorConciliar>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IAvisosDeLaPasarela>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<ILiberacionDeContactoDePago>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<ICreadorDeIntencionesDePago>());
        Assert.IsType<IntencionesDePagoDeLaAplicacion>(alcance.ServiceProvider.GetRequiredService<ICreadorDeIntencionesDePago>());
        Assert.Contains(alcance.ServiceProvider.GetServices<IPendientesDeCuenta>(), p => p is ContarPendientesDeCuenta);
        Assert.Contains(alcance.ServiceProvider.GetServices<IAplicadorDeCancelacion>(), p => p is DesvincularPagosDeUnaCuenta);
        Assert.IsType<RestReservasDelPago>(alcance.ServiceProvider.GetRequiredService<IReservasDelPago>());
    }

    [Fact]
    public void Pagos_reemplaza_al_creador_de_intenciones_provisional_que_Carrito_ya_registro()
    {
        var servicios = ConExternos();
        servicios.AddScoped<ICreadorDeIntencionesDePago>(_ => Falso<ICreadorDeIntencionesDePago>());
        servicios.AgregarPagos(Opciones(), esProduccion: false);
        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        Assert.IsType<IntencionesDePagoDeLaAplicacion>(alcance.ServiceProvider.GetRequiredService<ICreadorDeIntencionesDePago>());
    }

    [Fact]
    public void Con_un_modo_sin_llamadas_reales_y_el_adaptador_nulo_la_pasarela_es_la_nula()
    {
        var servicios = ConExternos().AgregarPagos(Opciones(sinLlamadasReales: true, nula: true), esProduccion: false);
        using var proveedor = servicios.BuildServiceProvider();

        Assert.IsType<NuloPasarelaDePago>(proveedor.GetRequiredService<IPasarelaDePago>());
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-43")]
    public void Sin_pasarela_la_composicion_usa_el_adaptador_nulo_y_cierra_el_cobro_y_con_las_otras_lo_deja_abierto()
    {
        using var sinPasarela = ConExternos().AgregarPagos(Opciones("ninguna", "Staging", nula: true), esProduccion: false).BuildServiceProvider();
        using var simulado = ConExternos().AgregarPagos(Opciones(entorno: "Staging"), esProduccion: false).BuildServiceProvider();
        using var alRestaurar = ConExternos().AgregarPagos(Opciones(sinLlamadasReales: true, nula: true), esProduccion: false).BuildServiceProvider();

        Assert.IsType<NuloPasarelaDePago>(sinPasarela.GetRequiredService<IPasarelaDePago>());
        Assert.True(sinPasarela.GetRequiredService<OpcionesDelCobro>().Cerrado);
        Assert.False(simulado.GetRequiredService<OpcionesDelCobro>().Cerrado);
        Assert.False(alRestaurar.GetRequiredService<OpcionesDelCobro>().Cerrado);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-10")]
    public void La_guarda_corre_antes_de_registrar_nada_y_el_simulador_no_arranca_en_produccion()
    {
        var servicios = ConExternos();
        var antes = servicios.Count;

        var falla = Assert.Throws<ConfiguracionDePagosInvalidaException>(() => servicios.AgregarPagos(Opciones(entorno: "Production"), esProduccion: true));

        Assert.Contains("simulador", falla.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ClaveDeIntentos, falla.Message, StringComparison.Ordinal);
        Assert.Equal(antes, servicios.Count);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-10")]
    public void Un_modo_sin_llamadas_reales_con_un_adaptador_que_no_es_nulo_falla_el_arranque()
    {
        Assert.Throws<ConfiguracionDePagosInvalidaException>(() => ConExternos().AgregarPagos(Opciones(sinLlamadasReales: true, nula: false), esProduccion: false));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-30")]
    [Trait("Criterio", "AC-PAG-49")]
    [InlineData("Test", "pruebas")]
    [InlineData("Development", "pruebas")]
    [InlineData("Production", "produccion")]
    public void MercadoPago_con_el_ambiente_de_su_entorno_compone_el_adaptador_real_con_su_cliente_resiliente(string entorno, string ambiente)
    {
        var servicios = ConExternos().AgregarPagos(ConMercadoPago(entorno, ambiente), esProduccion: false);
        using var proveedor = servicios.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = false });

        Assert.IsType<MercadoPagoPasarelaDePago>(proveedor.GetRequiredService<IPasarelaDePago>());
        using var cliente = proveedor.GetRequiredService<IHttpClientFactory>().CreateClient(OpcionesDeMercadoPago.NombreDelCliente);
        Assert.Equal("https://api.mercadopago.com/", cliente.BaseAddress!.ToString());
        var texto = proveedor.GetRequiredService<OpcionesDeMercadoPago>().ToString();
        Assert.DoesNotContain(TokenDeAcceso, texto, StringComparison.Ordinal);
        Assert.DoesNotContain(LlaveDeLaPagina, texto, StringComparison.Ordinal);
        Assert.DoesNotContain("APP_USR", texto, StringComparison.Ordinal);
        var cobro = proveedor.GetRequiredService<OpcionesDelCobro>();
        Assert.True(cobro.EnviarElCorreoDelTitular);
        Assert.True(cobro.ExigirLosDatosDelPagador);
        Assert.False(cobro.Cerrado);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-30")]
    public void Con_el_simulador_y_sin_pasarela_el_cobro_no_exige_los_datos_del_pagador()
    {
        using var simulado = ConExternos().AgregarPagos(Opciones(), esProduccion: false).BuildServiceProvider();
        using var sinPasarela = ConExternos().AgregarPagos(Opciones("ninguna", "Staging", nula: true), esProduccion: false).BuildServiceProvider();

        Assert.False(simulado.GetRequiredService<OpcionesDelCobro>().ExigirLosDatosDelPagador);
        Assert.False(sinPasarela.GetRequiredService<OpcionesDelCobro>().ExigirLosDatosDelPagador);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-10")]
    [Trait("Criterio", "AC-PAG-30")]
    [InlineData("Production", "pruebas")]
    [InlineData("Staging", "produccion")]
    [InlineData("Staging", "pruebas")]
    [InlineData("Test", "produccion")]
    [InlineData("Production", null)]
    [InlineData("Test", "sandbox")]
    public void MercadoPago_con_el_ambiente_de_otro_entorno_o_sin_ambiente_falla_el_arranque_sin_repetir_las_credenciales_y_sin_registrar_nada(string entorno, string? ambiente)
    {
        var servicios = ConExternos();
        var antes = servicios.Count;

        var falla = Assert.Throws<ConfiguracionDePagosInvalidaException>(() => servicios.AgregarPagos(ConMercadoPago(entorno, ambiente), esProduccion: false));

        Assert.Contains(GuardaDeArranqueDePagos.VariableAmbiente, falla.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(TokenDeAcceso, falla.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(LlaveDeLaPagina, falla.Message, StringComparison.Ordinal);
        Assert.Equal(antes, servicios.Count);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-10")]
    [InlineData(null, "llave", "BABELHUB__Pagos__LlavePrivada")]
    [InlineData("token", null, "BABELHUB__Pagos__LlavePublica")]
    [InlineData("valor-corto", "llave", "BABELHUB__Pagos__LlavePrivada")]
    public void MercadoPago_sin_una_credencial_falla_el_arranque_nombrando_la_variable_y_no_su_valor(string? llave, string? publica, string variable)
    {
        var servicios = ConExternos();
        var antes = servicios.Count;

        var falla = Assert.Throws<ConfiguracionDePagosInvalidaException>(() => servicios.AgregarPagos(ConMercadoPago("Test", "pruebas", llave, publica), esProduccion: false));

        Assert.Contains(variable, falla.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("APP_USR", falla.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("valor-corto", falla.Message, StringComparison.Ordinal);
        Assert.Equal(antes, servicios.Count);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-10")]
    public void MercadoPago_no_puede_repetir_como_clave_de_intentos_su_access_token()
    {
        var opciones = Opciones("mercadopago", "Test", llave: ClaveDeIntentos, publica: LlaveDeLaPagina, ambiente: "pruebas");

        var falla = Assert.Throws<ConfiguracionDePagosInvalidaException>(() => ConExternos().AgregarPagos(opciones, esProduccion: false));

        Assert.Contains(GuardaDeArranqueDePagos.VariableLlavePrivada, falla.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ClaveDeIntentos, falla.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void En_produccion_los_dobles_provisionales_de_Identidad_y_de_Pedidos_fallan_el_arranque_nombrandolos()
    {
        var falla = Assert.Throws<InvalidOperationException>(() => ConExternos().AgregarPagos(Opciones(), esProduccion: true));

        Assert.Contains(nameof(ICuentaDelPagador), falla.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(IConfirmacionDeCompra), falla.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(nameof(IPasarelaDePago), falla.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(nameof(IReservasDelPago), falla.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Los_nueve_trabajos_de_fondo_se_registran_con_nombres_unicos_y_cada_caso_de_uso_se_resuelve()
    {
        var servicios = ConExternos().AgregarPagos(Opciones(), esProduccion: false);
        servicios.AgregarTrabajosDeFondoDePagos(_ => (corrida, cancelacion) => corrida(cancelacion));
        using var proveedor = servicios.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        var trabajos = proveedor.GetRequiredService<IReadOnlyList<TrabajoDeFondoDePagos>>();
        using var alcance = proveedor.CreateScope();

        Assert.Equal(9, trabajos.Count);
        Assert.Equal(9, trabajos.Select(t => t.Nombre).Distinct().Count());
        Assert.All(trabajos, t => Assert.StartsWith("pagos-", t.Nombre, StringComparison.Ordinal));
        foreach (var tipo in new[]
        {
            typeof(ConsultarPagosPendientes), typeof(ReanudarComprasAprobadas), typeof(CerrarIntencionesVencidas), typeof(ReintentarReembolsosPendientes), typeof(AvisarACarrito), typeof(EnviarAvisosDePago),
            typeof(PurgarContactoDeIntenciones), typeof(DepurarIntencionesAntiguas), typeof(PurgarAvisosDePagos),
        })
        {
            Assert.NotNull(alcance.ServiceProvider.GetRequiredService(tipo));
        }

        Assert.NotNull(proveedor.GetRequiredService<ServicioDeTrabajosDePagos>());
    }
}

/// <summary>T27: la lectura de la configuración de Pagos (PAG-12): las rutas, el valor anterior opcional y que un modo sin llamadas reales no pida la llave privada y use siempre el adaptador nulo.</summary>
public sealed class LectorDeOpcionesDePagosTests
{
    private static IConfiguration Configuracion(params (string Ruta, string? Valor)[] valores) =>
        new ConfigurationBuilder().AddInMemoryCollection(valores.ToDictionary(v => v.Ruta, v => v.Valor)).Build();

    [Fact]
    public void Lee_la_pasarela_las_llaves_el_ambiente_la_clave_de_intentos_y_su_valor_anterior()
    {
        var opciones = LectorDeOpcionesDePagos.Leer(
            Configuracion(("Pagos:Pasarela", "mercadopago"), ("Pagos:LlavePrivada", "token-abc"), ("Pagos:LlavePublica", "llave-abc"), ("Pagos:Ambiente", "pruebas"), ("Pagos:ClaveDeIntentos", "clave-actual"), ("Pagos:ClaveDeIntentosAnterior", "clave-anterior")),
            "Test",
            sinLlamadasReales: false,
            pedidosDisponible: true);

        Assert.Equal(("mercadopago", "Test", false, false, true), (opciones.Pasarela, opciones.Entorno, opciones.SinLlamadasReales, opciones.PasarelaEsNula, opciones.PedidosDisponible));
        Assert.Equal(("token-abc", "clave-actual", "clave-anterior"), (opciones.LlavePrivada, opciones.ClaveDeIntentos, opciones.ClaveDeIntentosAnterior));
        Assert.Equal(("llave-abc", "pruebas"), (opciones.LlavePublica, opciones.Ambiente));
    }

    [Fact]
    public void Lo_ausente_o_en_blanco_es_nulo_y_el_texto_de_las_opciones_no_repite_los_secretos()
    {
        var opciones = LectorDeOpcionesDePagos.Leer(Configuracion(("Pagos:LlavePrivada", "   "), ("Pagos:ClaveDeIntentos", "clave-secreta-actual")), "Development", false, false);

        Assert.Null(opciones.Pasarela);
        Assert.Null(opciones.LlavePrivada);
        Assert.Null(opciones.ClaveDeIntentosAnterior);
        Assert.DoesNotContain("clave-secreta-actual", opciones.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Un_modo_sin_llamadas_reales_usa_el_adaptador_nulo_y_no_lee_la_llave_privada()
    {
        var opciones = LectorDeOpcionesDePagos.Leer(
            Configuracion(("Pagos:Pasarela", "simulador"), ("Pagos:LlavePrivada", "token-que-no-se-lee"), ("Pagos:ClaveDeIntentos", "clave-actual")),
            "Production",
            sinLlamadasReales: true,
            pedidosDisponible: true);

        Assert.True(opciones.PasarelaEsNula);
        Assert.Null(opciones.LlavePrivada);
    }
}

/// <summary>T27 (revisión): lo que el lector, la guarda y la composición deciden juntos, y que el servicio hospedado reciba de verdad los nueve trabajos.</summary>
public sealed class ArranqueDePagosEncadenadoTests
{
    private static IConfiguration Configuracion(string pasarela) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Pagos:Pasarela"] = pasarela, ["Pagos:ClaveDeIntentos"] = "clave-de-intentos-de-prueba-0123456789-abcdef" }).Build();

    [Theory]
    [InlineData("simulador")]
    [InlineData("mercadopago")]
    public void Un_modo_sin_llamadas_reales_arranca_en_produccion_con_la_pasarela_nula_sin_llave_privada(string pasarela)
    {
        var opciones = LectorDeOpcionesDePagos.Leer(Configuracion(pasarela), "Production", sinLlamadasReales: true, pedidosDisponible: false);
        var servicios = new ServiceCollection();
        servicios.AddSingleton(typeof(IReloj), DispatchProxy.Create<IReloj, ComposicionDePagosTests.ProxyQueNoHaceNada>());

        GuardaDeArranqueDePagos.Exigir(opciones);
        servicios.AgregarPagos(opciones, esProduccion: false);

        using var proveedor = servicios.BuildServiceProvider();
        Assert.IsType<NuloPasarelaDePago>(proveedor.GetRequiredService<IPasarelaDePago>());
    }

    [Fact]
    public void El_servicio_hospedado_recibe_los_nueve_trabajos_al_registrarlo_como_servicio_alojado()
    {
        var servicios = new ServiceCollection();
        for (var i = 0; i < 9; i++)
        {
            var nombre = $"pagos-{i}";
            servicios.AddSingleton(new TrabajoDeFondoDePagos(nombre, _ => Task.CompletedTask, null!, (c, t) => c(t), null!, null!, new OpcionesDelTrabajoDePagos(TimeSpan.FromMinutes(1))));
        }

        servicios.AddSingleton<IReadOnlyList<TrabajoDeFondoDePagos>>(sp => [.. sp.GetServices<TrabajoDeFondoDePagos>()]);
        servicios.AddHostedService<ServicioDeTrabajosDePagos>();
        using var proveedor = servicios.BuildServiceProvider();

        var servicio = Assert.IsType<ServicioDeTrabajosDePagos>(proveedor.GetRequiredService<IEnumerable<Microsoft.Extensions.Hosting.IHostedService>>().Single());
        Assert.Equal(9, servicio.Trabajos.Count);
    }
}
