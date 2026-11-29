using System.Data.Common;
using BabelHub.Ecommerce.Api.Plataforma;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Ecommerce.Infrastructure.Composicion;
using BabelHub.Ecommerce.Infrastructure.Plataforma;
using BabelHub.IntegrationTests.Pagos;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BabelHub.IntegrationTests.Web;

/// <summary><c>ecommerce-comprobantes</c> T20: el código de verificación viaja en la ruta y no llega a registros ni eventos (CPB-17), y la dirección de la tienda con la que se forma es obligatoria fuera de Development y Test (CPB-13).</summary>
public sealed class CodigoDeVerificacionFueraDeRegistrosTests
{
    private const string Centinela = "c0de0000c0de0000c0de0000c0de0000";

    private sealed class Capturador : ILoggerProvider, ILogger
    {
        public List<string> Mensajes { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public void Dispose()
        {
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            lock (Mensajes)
            {
                Mensajes.Add(formatter(state, exception) + " " + exception);
            }
        }
    }

    private sealed class BaseCaida() : DbException("sin conexión")
    {
        public override bool IsTransient => true;
    }

    [Theory]
    [Trait("Criterio", "AC-CPB-17")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnErrorEnLaVerificacion_SeRegistraConLaPlantilla_NuncaConElCodigo(bool baseCaida)
    {
        var registros = new Capturador();
        var comprobantes = DobleDeMetodos.Crear<IComprobantesDelPedido>(out var doble);
        doble.Con(nameof(IComprobantesDelPedido.Verificar), _ => throw (baseCaida ? new BaseCaida() : new InvalidOperationException("falla de prueba")));
        await using var anfitrion = await AnfitrionConSesion.Iniciar(
            new SesionesWebDePrueba(),
            HostWeb.Tienda,
            servicios: s =>
            {
                s.AddSingleton(comprobantes);
                s.AddSingleton<ILoggerProvider>(registros);
            },
            antesDeLasRutas: app => app.UsarManejoDeErrores());

        await anfitrion.Cliente.GetAsync(new Uri($"/COMPROBANTE/{Centinela}", UriKind.Relative));

        var escrito = string.Join('\n', registros.Mensajes);
        Assert.Contains("/comprobante/{codigo}", escrito, StringComparison.Ordinal);
        Assert.DoesNotContain(Centinela, escrito, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [Trait("Criterio", "AC-CPB-17")]
    [InlineData("/comprobante/" + Centinela)]
    [InlineData("/Comprobante/" + Centinela + "/")]
    [InlineData("//comprobante//" + Centinela)]
    public void LaRutaDeUnAccesoDenegado_EsLaPlantilla(string ruta)
    {
        var contexto = new DefaultHttpContext();
        contexto.Request.Path = ruta;

        Assert.Equal("/comprobante/{codigo}", new RutaDeLaSolicitudHttp(new HttpContextAccessor { HttpContext = contexto }).Actual);
    }

    [Theory]
    [Trait("Criterio", "AC-CPB-17")]
    [InlineData("/comprobantes-de-otra-cosa")]
    [InlineData("/cuenta/pedidos")]
    public void ElRestoDeLasRutas_SeRegistranComoLlegan(string ruta) => Assert.Equal(ruta, RutaRegistrable.De(ruta));

    private static OpcionesDelComercio Cargar(string? tienda, bool permitirHttp) =>
        OpcionesDelComercio.Cargar(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Comercio:UrlDeLaTienda"] = tienda }).Build(), permitirHttp);

    [Theory]
    [Trait("Criterio", "AC-CPB-13")]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("http://tienda.example")]
    public void FueraDeDesarrolloYPrueba_SinDireccionHttpsDeLaTienda_NoArranca_NombrandoLaVariable(string? tienda)
    {
        var falla = Assert.Throws<ConfiguracionDeSecretosInvalidaException>(() => Cargar(tienda, permitirHttp: false));

        Assert.Contains("BABELHUB__Comercio__UrlDeLaTienda", falla.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-CPB-13")]
    public void EnDesarrolloYPrueba_LaDireccionDeLaTiendaPuedeFaltar() => Assert.NotNull(Cargar(null, permitirHttp: true));
}
