using BabelHub.Ecommerce.Application.Pagos;
using BabelHub.Ecommerce.Application.Pagos.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Pagos;
using BabelHub.Ecommerce.Infrastructure.Pagos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Pagos;

/// <summary>La guarda de arranque de Pagos y sus dobles provisionales (T08; PAG-12, AC-PAG-10, D05): la lista blanca por entorno, los secretos y que nunca se publique con un cobro simulado.</summary>
public sealed class GuardaYDoblesDePagosTests
{
    private const string ClaveDeIntentos = "clave-de-intentos-de-prueba-de-32-caracteres-aprox";
    private const string Anterior = "clave-anterior-de-intentos-de-32-caracteres-aprox!";
    // Los literales de credenciales se arman por concatenación (el escáner de secretos). Los prefijos no distinguen ambientes: lo decide el ambiente declarado.
    private static readonly string TokenDeAcceso = "APP_USR-" + "0000000000000000-000000-" + "0123456789abcdef0123456789abcdef-1234567890";
    private static readonly string LlaveDeLaPagina = "APP_USR-" + "01234567-89ab-cdef-0123-456789abcdef";
    private const string Pruebas = "pruebas";
    private const string Produccion = "produccion";

    private static OpcionesDeArranqueDePagos Opciones(
        string? pasarela = "simulador",
        string entorno = "Development",
        bool sinLlamadasReales = false,
        bool nula = false,
        bool pedidos = true,
        string? llave = null,
        string? clave = ClaveDeIntentos,
        string? anterior = null,
        string? publica = null,
        string? ambiente = null) =>
        new(pasarela, entorno, sinLlamadasReales, nula, pedidos, llave, clave, anterior, publica, ambiente);

    /// <summary>Las opciones de Mercado Pago completas y válidas para el entorno; cada prueba cambia lo que ejercita («token» y «llave» son los valores de prueba por defecto).</summary>
    private static OpcionesDeArranqueDePagos ConMercadoPago(
        string entorno = "Development",
        string? ambiente = Pruebas,
        string? llave = "token",
        string? publica = "llave",
        bool pedidos = true,
        bool sinLlamadasReales = false,
        bool nula = false,
        string? clave = ClaveDeIntentos,
        string? anterior = null) =>
        Opciones(pasarela: GuardaDeArranqueDePagos.MercadoPago, entorno: entorno, sinLlamadasReales: sinLlamadasReales, nula: nula, pedidos: pedidos, llave: llave == "token" ? TokenDeAcceso : llave, clave: clave, anterior: anterior, publica: publica == "llave" ? LlaveDeLaPagina : publica, ambiente: ambiente);

    private static ConfiguracionDePagosInvalidaException Rechaza(OpcionesDeArranqueDePagos opciones) =>
        Assert.Throws<ConfiguracionDePagosInvalidaException>(() => GuardaDeArranqueDePagos.Exigir(opciones));

    [Theory]
    [Trait("Criterio", "AC-PAG-10")]
    [Trait("Criterio", "AC-PAG-30")]
    [InlineData("Development")]
    [InlineData("Test")]
    [InlineData("Staging")]
    [InlineData("staging")]
    public void El_simulador_se_acepta_en_desarrollo_en_pruebas_y_en_staging(string entorno)
    {
        GuardaDeArranqueDePagos.Exigir(Opciones(entorno: entorno));
        Assert.True(GuardaDeArranqueDePagos.AdmiteElSimulador(entorno));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-10")]
    [Trait("Criterio", "AC-PAG-30")]
    [InlineData("Production")]
    [InlineData("production")]
    [InlineData("")]
    [InlineData("Qa")]
    [InlineData("Staging2")]
    public void El_simulador_se_rechaza_en_produccion_y_en_cualquier_otro_entorno(string entorno)
    {
        var error = Rechaza(Opciones(entorno: entorno));

        Assert.Contains("simulador", error.Message, StringComparison.Ordinal);
        Assert.False(GuardaDeArranqueDePagos.AdmiteElSimulador(entorno));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-30")]
    public void Staging_nunca_cobra_a_ciegas_sin_pasarela_ni_con_mercadopago_ni_con_un_ambiente_real()
    {
        // Sin pasarela declarada o con una desconocida, también en Staging: no hay valor por defecto que cobre.
        Assert.Contains(GuardaDeArranqueDePagos.VariablePasarela, Rechaza(Opciones(pasarela: null, entorno: "Staging")).Message, StringComparison.Ordinal);
        Assert.Contains(GuardaDeArranqueDePagos.VariablePasarela, Rechaza(Opciones(pasarela: "stripe", entorno: "Staging")).Message, StringComparison.Ordinal);
        // Con «mercadopago», Staging no tiene adaptador real en revisión: rechaza el ambiente de pruebas y el de producción.
        Assert.Contains(GuardaDeArranqueDePagos.VariableAmbiente, Rechaza(ConMercadoPago(entorno: "Staging", ambiente: Pruebas)).Message, StringComparison.Ordinal);
        Assert.Contains(GuardaDeArranqueDePagos.VariableAmbiente, Rechaza(ConMercadoPago(entorno: "Staging", ambiente: Produccion)).Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-30")]
    public void Produccion_solo_acepta_la_pasarela_real_con_el_ambiente_de_produccion()
    {
        Assert.Contains("simulador", Rechaza(Opciones(entorno: "Production")).Message, StringComparison.Ordinal);
        Assert.Contains(GuardaDeArranqueDePagos.VariableAmbiente, Rechaza(ConMercadoPago(entorno: "Production", ambiente: Pruebas)).Message, StringComparison.Ordinal);
        Assert.Contains(GuardaDeArranqueDePagos.VariableAmbiente, Rechaza(ConMercadoPago(entorno: "Production", ambiente: null)).Message, StringComparison.Ordinal);
        Assert.Contains(GuardaDeArranqueDePagos.VariableLlavePrivada, Rechaza(ConMercadoPago(entorno: "Production", ambiente: Produccion, llave: null)).Message, StringComparison.Ordinal);
        GuardaDeArranqueDePagos.Exigir(ConMercadoPago(entorno: "Production", ambiente: Produccion));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-10")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("stripe")]
    [InlineData("culqi")]
    [InlineData("MercadoPago")]
    [InlineData("SIMULADOR")]
    public void Una_pasarela_ausente_o_desconocida_falla_el_arranque(string? pasarela)
    {
        var error = Rechaza(Opciones(pasarela: pasarela));

        Assert.Contains(GuardaDeArranqueDePagos.VariablePasarela, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-10")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("corta")]
    public void La_clave_de_intentos_ausente_o_corta_falla_el_arranque_tambien_con_el_simulador(string? clave)
    {
        var error = Rechaza(Opciones(clave: clave));

        Assert.Contains(GuardaDeArranqueDePagos.VariableClaveDeIntentos, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-10")]
    public void La_clave_anterior_de_intentos_corta_o_repetida_falla_el_arranque()
    {
        Assert.Contains(GuardaDeArranqueDePagos.VariableClaveDeIntentosAnterior, Rechaza(Opciones(anterior: "corta")).Message, StringComparison.Ordinal);
        Assert.Contains(GuardaDeArranqueDePagos.VariableClaveDeIntentosAnterior, Rechaza(Opciones(anterior: ClaveDeIntentos)).Message, StringComparison.Ordinal);
        GuardaDeArranqueDePagos.Exigir(Opciones(anterior: Anterior));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-10")]
    [InlineData("Development", Pruebas)]
    [InlineData("Test", Pruebas)]
    [InlineData("Production", Produccion)]
    public void MercadoPago_acepta_el_ambiente_que_corresponde_al_entorno(string entorno, string ambiente)
    {
        GuardaDeArranqueDePagos.Exigir(ConMercadoPago(entorno: entorno, ambiente: ambiente));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-10")]
    [InlineData("Production", Pruebas)]
    [InlineData("Development", Produccion)]
    [InlineData("Test", Produccion)]
    [InlineData("Staging", Pruebas)]
    [InlineData("Staging", Produccion)]
    [InlineData("Qa", Pruebas)]
    [InlineData("Qa", Produccion)]
    public void MercadoPago_rechaza_el_ambiente_de_otro_entorno_y_cualquier_ambiente_en_un_entorno_distinto_de_los_tres(string entorno, string ambiente)
    {
        var error = Rechaza(ConMercadoPago(entorno: entorno, ambiente: ambiente));

        Assert.Contains(GuardaDeArranqueDePagos.VariableAmbiente, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-10")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sandbox")]
    [InlineData("Pruebas")]
    [InlineData("PRODUCCION")]
    public void MercadoPago_rechaza_un_ambiente_ausente_o_desconocido(string? ambiente)
    {
        var error = Rechaza(ConMercadoPago(ambiente: ambiente));

        Assert.Contains(GuardaDeArranqueDePagos.VariableAmbiente, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-10")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("corta")]
    public void MercadoPago_rechaza_un_access_token_ausente_o_corto_nombrando_la_variable(string? llave)
    {
        var error = Rechaza(ConMercadoPago(llave: llave));

        Assert.Contains(GuardaDeArranqueDePagos.VariableLlavePrivada, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-10")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("corta")]
    public void MercadoPago_rechaza_una_llave_publica_ausente_o_corta_nombrando_la_variable(string? publica)
    {
        var error = Rechaza(ConMercadoPago(publica: publica));

        Assert.Contains(GuardaDeArranqueDePagos.VariableLlavePublica, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-10")]
    public void MercadoPago_exige_el_modulo_pedidos_y_un_access_token_distinto_de_las_claves_de_intentos()
    {
        Assert.Contains("Pedidos", Rechaza(ConMercadoPago(pedidos: false)).Message, StringComparison.Ordinal);
        Assert.Contains("repetir", Rechaza(ConMercadoPago(clave: TokenDeAcceso)).Message, StringComparison.Ordinal);
        Assert.Contains("repetir", Rechaza(ConMercadoPago(anterior: TokenDeAcceso)).Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-10")]
    public void En_restauracion_y_ensayo_solo_se_acepta_el_adaptador_nulo_de_la_pasarela()
    {
        var conSimulador = Rechaza(Opciones(sinLlamadasReales: true, nula: false));
        var conMercadoPago = Rechaza(ConMercadoPago(sinLlamadasReales: true, nula: false));

        Assert.Contains("nulo", conSimulador.Message, StringComparison.Ordinal);
        Assert.Contains("nulo", conMercadoPago.Message, StringComparison.Ordinal);
        GuardaDeArranqueDePagos.Exigir(Opciones(sinLlamadasReales: true, nula: true));
        GuardaDeArranqueDePagos.Exigir(ConMercadoPago(sinLlamadasReales: true, nula: true));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-10")]
    public void El_mensaje_de_rechazo_nombra_la_variable_y_nunca_repite_un_secreto()
    {
        var errores = new[]
        {
            Rechaza(ConMercadoPago(entorno: "Production", ambiente: Pruebas)),
            Rechaza(ConMercadoPago(clave: TokenDeAcceso)),
            Rechaza(ConMercadoPago(llave: "corta-secreta")),
            Rechaza(ConMercadoPago(publica: "corta-secreta")),
            Rechaza(ConMercadoPago(ambiente: null)),
            Rechaza(Opciones(clave: "corta-secreta")),
        };

        foreach (var error in errores)
        {
            Assert.DoesNotContain("secreta", error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(TokenDeAcceso, error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(LlaveDeLaPagina, error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("APP_USR", error.Message, StringComparison.Ordinal);
        }

        var texto = ConMercadoPago().ToString();
        Assert.DoesNotContain(TokenDeAcceso, texto, StringComparison.Ordinal);
        Assert.DoesNotContain(LlaveDeLaPagina, texto, StringComparison.Ordinal);
        Assert.DoesNotContain("APP_USR", texto, StringComparison.Ordinal);
    }

    // ---------- Sin pasarela (DD-110) ----------

    [Theory]
    [Trait("Criterio", "AC-PAG-30")]
    [InlineData("Development")]
    [InlineData("Test")]
    [InlineData("Staging")]
    [InlineData("staging")]
    public void Sin_pasarela_se_acepta_en_desarrollo_en_pruebas_y_en_staging_sin_llave_y_sin_pedidos(string entorno)
    {
        GuardaDeArranqueDePagos.Exigir(Opciones(pasarela: "ninguna", entorno: entorno, nula: true, pedidos: false));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-30")]
    [InlineData("Production")]
    [InlineData("production")]
    [InlineData("")]
    [InlineData("Qa")]
    [InlineData("Staging2")]
    public void Sin_pasarela_se_rechaza_en_produccion_y_en_cualquier_otro_entorno(string entorno)
    {
        var error = Rechaza(Opciones(pasarela: "ninguna", entorno: entorno, nula: true));

        Assert.Contains(GuardaDeArranqueDePagos.VariablePasarela, error.Message, StringComparison.Ordinal);
        Assert.Contains("ninguna", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-30")]
    [InlineData("Staging", "llave-de-produccion-larga-de-sobra")]
    [InlineData("Staging", "llave-de-pruebas-larga-de-sobra-1")]
    [InlineData("Development", "llave-de-pruebas-larga-de-sobra-2")]
    [InlineData("Test", "llave-sin-prefijo-pero-larga-de-sobra")]
    public void Sin_pasarela_no_admite_ninguna_llave_privada_y_no_la_repite_en_el_mensaje(string entorno, string llave)
    {
        var error = Rechaza(Opciones(pasarela: "ninguna", entorno: entorno, nula: true, llave: llave));

        Assert.Contains(GuardaDeArranqueDePagos.VariableLlavePrivada, error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(llave, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-30")]
    public void Sin_pasarela_el_adaptador_tiene_que_ser_el_nulo_y_la_clave_de_intentos_se_sigue_exigiendo()
    {
        Assert.Contains("nulo", Rechaza(Opciones(pasarela: "ninguna", entorno: "Staging", nula: false)).Message, StringComparison.Ordinal);
        Assert.Contains(GuardaDeArranqueDePagos.VariableClaveDeIntentos, Rechaza(Opciones(pasarela: "ninguna", entorno: "Staging", nula: true, clave: null)).Message, StringComparison.Ordinal);
        // Al restaurar o ensayar, con la configuración de una tienda sin pasarela, el adaptador nulo basta.
        GuardaDeArranqueDePagos.Exigir(Opciones(pasarela: "ninguna", entorno: "Staging", sinLlamadasReales: true, nula: true));
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-30")]
    [InlineData("Ninguna")]
    [InlineData("NINGUNA")]
    [InlineData("ninguno")]
    public void El_nombre_de_sin_pasarela_es_exacto(string pasarela)
    {
        Assert.Contains(GuardaDeArranqueDePagos.VariablePasarela, Rechaza(Opciones(pasarela: pasarela, entorno: "Staging", nula: true)).Message, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PAG-30")]
    [InlineData("ninguna", false, true)]
    [InlineData("simulador", false, false)]
    [InlineData("mercadopago", false, false)]
    [InlineData("simulador", true, true)]
    [InlineData("ninguna", true, true)]
    [InlineData("mercadopago", true, true)]
    public void El_lector_pide_el_adaptador_nulo_sin_pasarela_y_en_los_modos_sin_llamadas_reales(string pasarela, bool sinLlamadasReales, bool nula)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Pagos:Pasarela"] = pasarela, ["Pagos:ClaveDeIntentos"] = ClaveDeIntentos }).Build();

        var opciones = LectorDeOpcionesDePagos.Leer(configuracion, "Staging", sinLlamadasReales, pedidosDisponible: true);

        Assert.Equal(nula, opciones.PasarelaEsNula);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-10")]
    public void El_lector_lee_la_llave_publica_y_el_ambiente_de_mercadopago_y_los_omite_en_los_modos_sin_llamadas_reales()
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Pagos:Pasarela"] = "mercadopago",
            ["Pagos:ClaveDeIntentos"] = ClaveDeIntentos,
            ["Pagos:LlavePrivada"] = TokenDeAcceso,
            ["Pagos:LlavePublica"] = LlaveDeLaPagina,
            ["Pagos:Ambiente"] = Pruebas,
        }).Build();

        var real = LectorDeOpcionesDePagos.Leer(configuracion, "Development", sinLlamadasReales: false, pedidosDisponible: true);
        var ensayo = LectorDeOpcionesDePagos.Leer(configuracion, "Development", sinLlamadasReales: true, pedidosDisponible: true);

        Assert.Equal((LlaveDeLaPagina, Pruebas), (real.LlavePublica, real.Ambiente));
        Assert.Null(ensayo.LlavePublica);
        Assert.False(real.PasarelaEsNula);
        Assert.True(ensayo.PasarelaEsNula);
        GuardaDeArranqueDePagos.Exigir(real);
        GuardaDeArranqueDePagos.Exigir(ensayo);
    }

    // ---------- Dobles provisionales ----------

    private sealed class RelojDePrueba(DateTimeOffset ahora) : IReloj
    {
        public DateTimeOffset Ahora { get; set; } = ahora;

        public DateOnly HoyEnLima => DateOnly.FromDateTime(Ahora.ToOffset(TimeSpan.FromHours(-5)).DateTime);
    }

    private sealed class CuentaReal : ICuentaDelPagador
    {
        public Task<EstadoDeLaCuentaParaPagar?> Consultar(Guid cuentaId, CancellationToken cancelacion = default) => Task.FromResult<EstadoDeLaCuentaParaPagar?>(new(true, null));

        public Task<bool> CancelacionEnEjecucion(Guid cuentaId, bool bloquear, CancellationToken cancelacion = default) => Task.FromResult(false);

        public Task<string?> CorreoDelTitular(Guid cuentaId, CancellationToken cancelacion = default) => Task.FromResult<string?>(null);
    }

    private sealed class ConfirmacionReal : IConfirmacionDeCompra
    {
        public Task<ResultadoDeConfirmarCompra> Confirmar(CompraAprobada compra, CancellationToken cancelacion = default) => Task.FromResult(ResultadoDeConfirmarCompra.Creado);
    }

    private sealed class PasarelaReal : IPasarelaDePago
    {
        public Task<ResultadoDeCobro> Cobrar(SolicitudDeCobroEnPasarela solicitud, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<ResultadoDeCobro> ConsultarEstado(Guid referenciaOpaca, CancellationToken cancelacion = default, DateTimeOffset? iniciadoEn = null) => throw new NotSupportedException();

        public Task<ResultadoDeReembolsoEnPasarela> Reembolsar(Guid reembolsoId, string referenciaDelCargo, Importe monto, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<ReembolsoEnPasarela>?> ConsultarReembolsos(string referenciaDelCargo, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public AvisoDeLaPasarela? InterpretarAviso(ReadOnlyMemory<byte> cuerpo) => throw new NotSupportedException();
    }

    private sealed class ReservasReales : IReservasDelPago
    {
        public Task<RespuestaDeReserva<EstadoDeLaReserva>> Consultar(Guid pedidoId, Guid cuentaId, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<RespuestaDeReserva<ResultadoDeExtension>> Extender(Guid pedidoId, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<RespuestaDeReserva<IReadOnlyList<LineaConfirmadaDeReserva>>> Confirmar(Guid pedidoId, string claveDeIdempotencia, CancellationToken cancelacion = default) => throw new NotSupportedException();

        public Task<RespuestaDeReserva<bool>> Liberar(Guid pedidoId, MotivoDeLiberacion motivo, CancellationToken cancelacion = default) => throw new NotSupportedException();
    }

    private static ServiceCollection ConReloj()
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton<IReloj>(new RelojDePrueba(new DateTimeOffset(2026, 11, 18, 15, 0, 0, TimeSpan.Zero)));
        return servicios;
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-10")]
    public void En_desarrollo_los_dobles_se_registran_sin_pisar_a_los_reales()
    {
        var servicios = ConReloj();
        servicios.AddSingleton<ICuentaDelPagador, CuentaReal>();
        servicios.AgregarDoblesProvisionalesDePagos(esProduccion: false);
        using var proveedor = servicios.BuildServiceProvider();

        Assert.IsType<CuentaReal>(proveedor.GetRequiredService<ICuentaDelPagador>());
        Assert.NotNull(proveedor.GetRequiredService<IConfirmacionDeCompra>());
        Assert.NotNull(proveedor.GetRequiredService<IPasarelaDePago>());
        Assert.NotNull(proveedor.GetRequiredService<IReservasDelPago>());
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-10")]
    public void En_produccion_el_arranque_falla_nombrando_cada_puerto_que_queda_con_un_doble()
    {
        var servicios = ConReloj();

        var error = Assert.Throws<InvalidOperationException>(() => servicios.AgregarDoblesProvisionalesDePagos(esProduccion: true));

        foreach (var puerto in new[] { nameof(ICuentaDelPagador), nameof(IConfirmacionDeCompra), nameof(IPasarelaDePago), nameof(IReservasDelPago) })
        {
            Assert.Contains(puerto, error.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-10")]
    public void En_produccion_el_arranque_pasa_cuando_los_cuatro_puertos_tienen_su_implementacion_real()
    {
        var servicios = ConReloj();
        servicios.AddSingleton<ICuentaDelPagador, CuentaReal>();
        servicios.AddSingleton<IConfirmacionDeCompra, ConfirmacionReal>();
        servicios.AddSingleton<IPasarelaDePago, PasarelaReal>();
        servicios.AddSingleton<IReservasDelPago, ReservasReales>();

        Assert.Same(servicios, servicios.AgregarDoblesProvisionalesDePagos(esProduccion: true));
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-10")]
    public async Task Identidad_y_pedidos_sin_modulo_real_fallan_cerrado_y_la_pasarela_sin_proveedor_nunca_aprueba()
    {
        var servicios = ConReloj();
        servicios.AgregarDoblesProvisionalesDePagos(esProduccion: false);
        using var proveedor = servicios.BuildServiceProvider();

        await Assert.ThrowsAsync<DependenciaProvisionalDePagosNoDisponibleException>(() => proveedor.GetRequiredService<ICuentaDelPagador>().Consultar(Guid.NewGuid()));
        await Assert.ThrowsAsync<DependenciaProvisionalDePagosNoDisponibleException>(() => proveedor.GetRequiredService<ICuentaDelPagador>().CancelacionEnEjecucion(Guid.NewGuid(), bloquear: true));
        await Assert.ThrowsAsync<DependenciaProvisionalDePagosNoDisponibleException>(() => proveedor.GetRequiredService<IConfirmacionDeCompra>().Confirmar(
            new CompraAprobada(Guid.NewGuid(), Guid.NewGuid(), BabelHub.Ecommerce.Application.Carrito.TipoDeEntregaDeCompra.Digital, null, null, 0m, 10m, null, [], [])));
        var pasarela = proveedor.GetRequiredService<IPasarelaDePago>();
        Assert.Equal(TipoDeResultadoDeCobro.SinRespuesta, (await pasarela.Cobrar(new SolicitudDeCobroEnPasarela(Guid.NewGuid(), Importe.De(10m), BabelHub.Ecommerce.Domain.Pagos.MedioDePago.Yape, TokenDelMedioDePago.Crear("tkn_test_abc123XYZ"), null))).Tipo);
        Assert.Equal(TipoDeResultadoDeCobro.SinRespuesta, (await pasarela.ConsultarEstado(Guid.NewGuid())).Tipo);
        Assert.Equal(TipoDeResultadoDeReembolsoEnPasarela.SinRespuesta, (await pasarela.Reembolsar(Guid.NewGuid(), "ch_1", Importe.De(5m))).Tipo);
        Assert.Null(await pasarela.ConsultarReembolsos("ch_1"));
    }

    // ---------- El Inventario simulado ----------

    private static readonly Guid Pedido = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Cuenta = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static (ReservasSimuladasDelPago Inventario, RelojDePrueba Reloj) Inventario()
    {
        var reloj = new RelojDePrueba(new DateTimeOffset(2026, 11, 18, 15, 0, 0, TimeSpan.Zero));
        var inventario = new ReservasSimuladasDelPago(reloj);
        inventario.Sembrar(Pedido, reloj.Ahora.AddMinutes(15), [new LineaConfirmadaDeReserva(Guid.NewGuid(), "AYA-01", false, null, null)]);
        return (inventario, reloj);
    }

    // ---------- La llave pública llega al navegador: no puede ser el Access Token (PAG-62) ----------

    private static readonly string PublicaConLaForma = "APP_USR-" + "f4787247-8ab7-4fbf-81fc-dd1abe50e622";
    private static readonly string TokenConLaForma = "APP_USR-" + "4650485560424067-120210-" + "0123456789abcdef0123456789abcdef" + "-3889977565";

    [Fact]
    [Trait("Criterio", "AC-PAG-54")]
    public void Mercadopago_rechaza_las_credenciales_intercambiadas_o_repetidas_sin_repetir_su_valor()
    {
        var intercambiadas = Rechaza(Opciones(pasarela: "mercadopago", entorno: "Development", llave: PublicaConLaForma, publica: TokenConLaForma, ambiente: "pruebas"));
        var igual = Rechaza(Opciones(pasarela: "mercadopago", entorno: "Development", llave: "token-de-acceso-de-prueba-0123456789", publica: "token-de-acceso-de-prueba-0123456789", ambiente: "pruebas"));

        Assert.Contains(GuardaDeArranqueDePagos.VariableLlavePublica, intercambiadas.Message, StringComparison.Ordinal);
        Assert.Contains(GuardaDeArranqueDePagos.VariableLlavePublica, igual.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(TokenConLaForma, intercambiadas.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(PublicaConLaForma, intercambiadas.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PAG-54")]
    public void Mercadopago_acepta_una_llave_publica_y_un_token_con_sus_formas()
    {
        GuardaDeArranqueDePagos.Exigir(Opciones(pasarela: "mercadopago", entorno: "Development", llave: TokenConLaForma, publica: PublicaConLaForma, ambiente: "pruebas"));
    }
}
