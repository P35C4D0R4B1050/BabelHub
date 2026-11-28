using System.Net;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Application.Web;

namespace BabelHub.IntegrationTests.Gestion;

/// <summary>El historial de ajustes en pantalla (web-paneles-de-gestion T21; AC-PNL-12, AC-PNL-13).</summary>
public sealed class HistorialDeAjustesPantallaTests
{
    private static readonly Guid OtraCuenta = Guid.Parse("a1b2c3d4-0000-0000-0000-000000000009");

    private static FilaDeAjuste Fila(string titulo, ResponsableEnPantalla responsable, string? nota = null) =>
        new(Guid.NewGuid(), new DateTimeOffset(2026, 11, 27, 20, 15, 0, TimeSpan.Zero), Muestras.Libro(titulo), MotivoDeAjusteDeGestion.Merma, responsable, 9, 7, nota);

    private static PantallasFalsas Pantallas(bool muestraNotas, params FilaDeAjuste[] filas) => new()
    {
        Historial = c => Resultado<HistorialDeAjustesEnPantalla>.Exito(new HistorialDeAjustesEnPantalla(
            Muestras.Ayacucho, muestraNotas, Muestras.Con(Muestras.Pagina<FilaDeAjuste>(filas, c.Pagina, 25)))),
    };

    [Fact]
    [Trait("Criterio", "AC-PNL-13")]
    public async Task ElResponsable_EsTuElIdentificadorDeLaAuditoriaOUnUsuarioAnonimizado()
    {
        var pantallas = Pantallas(
            false,
            Fila("Trilce", new ResponsableEnPantalla(TipoDeResponsable.QuienMira)),
            Fila("Matalaché", new ResponsableEnPantalla(TipoDeResponsable.OtraCuenta, OtraCuenta)),
            Fila("Aves sin nido", new ResponsableEnPantalla(TipoDeResponsable.Anonimizado)));
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho/ajustes");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Matches(">\\s*tú\\s*<", principal);
        Assert.Contains("Usuario a1b2c3d4", principal, StringComparison.Ordinal);
        Assert.DoesNotContain(OtraCuenta.ToString("D"), principal, StringComparison.Ordinal);
        Assert.Contains("usuario anonimizado", principal, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("Criterio", "AC-PNL-12")]
    [InlineData(RolWeb.Encargado, "/sucursal/ayacucho/ajustes", false)]
    [InlineData(RolWeb.AdministradorCentral, "/administracion/sucursales/ayacucho/ajustes", true)]
    public async Task ElHistorial_MuestraSusColumnasYLaNotaSoloALaAdministracion(RolWeb rol, string ruta, bool muestraNotas)
    {
        var pantallas = Pantallas(muestraNotas, Fila("Trilce", new ResponsableEnPantalla(TipoDeResponsable.QuienMira), muestraNotas ? "caja mojada" : null));
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas, rol);

        var (estado, html, respuesta) = await AnfitrionDeGestion.Pedir(anfitrion, ruta + "?motivo=merma&pagina=2");
        var principal = AnfitrionDeGestion.Principal(html);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("no-store", respuesta.Headers.CacheControl?.ToString(), StringComparison.Ordinal);
        Assert.Equal(new ConsultaDeAjustesEnPantalla("ayacucho", MotivoDeAjusteDeGestion.Merma, 2), pantallas.UltimaConsultaDeAjustes);
        foreach (var columna in new[] { "Fecha", "Título", "Motivo", "Responsable", "Físico" })
        {
            Assert.Contains($">{columna}</th>", principal, StringComparison.Ordinal);
        }

        Assert.Contains("27/11/2026 15:15", principal, StringComparison.Ordinal);
        Assert.Contains("9 → 7", principal, StringComparison.Ordinal);
        Assert.Equal(muestraNotas, principal.Contains(">Nota</th>", StringComparison.Ordinal));
        Assert.Equal(muestraNotas, principal.Contains("caja mojada", StringComparison.Ordinal));
        Assert.Contains($"href=\"{ruta}?motivo=merma\"", principal, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-PNL-12")]
    public async Task SinAjustes_LoDice_YUnMotivoDesconocidoNoLlamaANadie()
    {
        var pantallas = new PantallasFalsas
        {
            Historial = _ => Resultado<HistorialDeAjustesEnPantalla>.Exito(new HistorialDeAjustesEnPantalla(Muestras.Ayacucho, false, Muestras.Con(Muestras.Pagina<FilaDeAjuste>([])))),
        };
        await using var anfitrion = await AnfitrionDeGestion.Iniciar(pantallas);

        var (_, html, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho/ajustes?motivo=");
        var (invalido, _, _) = await AnfitrionDeGestion.Pedir(anfitrion, "/sucursal/ayacucho/ajustes?motivo=regalo");

        Assert.Contains("Sin ajustes", html, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, invalido);
        Assert.Equal(["historial:ayacucho"], pantallas.Llamadas);
    }
}
