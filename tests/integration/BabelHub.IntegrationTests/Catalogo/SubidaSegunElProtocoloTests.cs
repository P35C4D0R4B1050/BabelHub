using System.Net;
using BabelHub.IntegrationTests.Plataforma;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Core.Features;
using Microsoft.Extensions.DependencyInjection;

namespace BabelHub.IntegrationTests.Catalogo;

/// <summary>
/// La subida de archivos exige una velocidad mínima por solicitud, y Kestrel solo deja cambiarla en HTTP/1.x: en HTTP/2 asignarla lanza <see cref="NotSupportedException"/> y la subida respondía «No pudimos completar la acción».
/// El servidor de pruebas no tiene esa característica: un filtro de arranque la pone con el mismo comportamiento que Kestrel.
/// </summary>
[Collection(ColeccionDeLaApiDelCatalogo.Nombre)]
public sealed class SubidaSegunElProtocoloTests(PostgresDelCatalogoYAuditoriaFixture bd, AlmacenDeObjetosFixture almacen)
{
    [Fact]
    [Trait("Criterio", "AC-CAT-12")]
    public async Task EnHttp2_LaPortadaSeSube_SinTocarLaVelocidadMinima()
    {
        var velocidad = new VelocidadComoKestrel("HTTP/2");
        await using var host = await CatalogoApiHost.Crear(bd, almacen.Cliente, s => s.AddSingleton<IStartupFilter>(velocidad));

        using var respuesta = await host.Subir("portada", ArchivosDeMuestra.Png(800, 600, 6000));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        Assert.Null(velocidad.Asignada);
    }

    [Fact]
    [Trait("Criterio", "AC-CAT-12")]
    public async Task EnHttp11_LaPortadaSeSube_ConLaVelocidadMinimaDeUnaSubida()
    {
        var velocidad = new VelocidadComoKestrel("HTTP/1.1");
        await using var host = await CatalogoApiHost.Crear(bd, almacen.Cliente, s => s.AddSingleton<IStartupFilter>(velocidad));

        using var respuesta = await host.Subir("portada", ArchivosDeMuestra.Png(800, 600, 6000));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        Assert.Equal((240d, TimeSpan.FromSeconds(30)), (velocidad.Asignada!.BytesPerSecond, velocidad.Asignada.GracePeriod));
    }

    private sealed class VelocidadComoKestrel(string protocolo) : IStartupFilter, IHttpMinRequestBodyDataRateFeature
    {
        private MinDataRate? _asignada;

        public MinDataRate? Asignada => _asignada;

        public MinDataRate? MinDataRate
        {
            get => _asignada;
            set => _asignada = protocolo.StartsWith("HTTP/1", StringComparison.Ordinal) || value is null
                ? value
                : throw new NotSupportedException("This feature is not supported for HTTP/2 and HTTP/3 requests except to disable it entirely by setting the rate to null.");
        }

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (contexto, siguiente) =>
            {
                contexto.Request.Protocol = protocolo;
                contexto.Features.Set<IHttpMinRequestBodyDataRateFeature>(this);
                await siguiente();
            });
            next(app);
        };
    }
}
