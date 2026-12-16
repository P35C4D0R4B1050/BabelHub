using System.Text;
using System.Text.Json;
using BabelHub.Ecommerce.Api.Asistente;
using BabelHub.Ecommerce.Api.Plataforma;
using Microsoft.AspNetCore.Http;

namespace BabelHub.IntegrationTests.Asistente;

/// <summary>El tope del cuerpo de <c>POST /asistente/consultas</c> (plan §4) antes del antifalsificación: 413 con su código, solo formulario urlencoded y el tope fijado para un cuerpo sin longitud.</summary>
public sealed class LimiteDeCuerpoDelAsistenteTests
{
    private static async Task<(HttpContext Contexto, bool Siguio)> Invocar(string metodo, string ruta, long? longitud, string? tipo)
    {
        var siguio = false;
        var contexto = new DefaultHttpContext();
        contexto.Request.Method = metodo;
        contexto.Request.Path = ruta;
        contexto.Request.ContentLength = longitud;
        contexto.Request.ContentType = tipo;
        contexto.Response.Body = new MemoryStream();
        var limite = new LimiteDeCuerpoDelAsistente(_ => { siguio = true; return Task.CompletedTask; }, new OpcionesDeErrores("ECO"));
        await limite.InvokeAsync(contexto);
        return (contexto, siguio);
    }

    private static string Codigo(HttpContext contexto)
    {
        contexto.Response.Body.Position = 0;
        using var json = JsonDocument.Parse(new StreamReader(contexto.Response.Body, Encoding.UTF8).ReadToEnd());
        return json.RootElement.GetProperty("code").GetString()!;
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-13")]
    public async Task UnCuerpoDeclaradoMayorQue16KiB_Es413SinLlegarAlControlador()
    {
        var (contexto, siguio) = await Invocar("POST", "/asistente/consultas", 16 * 1024 + 1, "application/x-www-form-urlencoded");

        Assert.False(siguio);
        Assert.Equal(StatusCodes.Status413PayloadTooLarge, contexto.Response.StatusCode);
        Assert.Equal("ECO-ASI-CUERPO-DEMASIADO-GRANDE", Codigo(contexto));
    }

    [Theory]
    [InlineData("multipart/form-data; boundary=x")]
    [InlineData("application/json")]
    [InlineData(null)]
    public async Task OtroTipoDeContenido_SeRechaza(string? tipo)
    {
        var (contexto, siguio) = await Invocar("POST", "/asistente/consultas", 10, tipo);

        Assert.False(siguio);
        Assert.Equal(StatusCodes.Status400BadRequest, contexto.Response.StatusCode);
    }

    [Theory]
    [InlineData("POST", "/asistente/consultas", "application/x-www-form-urlencoded")]
    [InlineData("GET", "/asistente", null)]
    [InlineData("POST", "/carrito/lineas", "application/json")]
    public async Task LoDemas_Sigue(string metodo, string ruta, string? tipo)
    {
        var (_, siguio) = await Invocar(metodo, ruta, 100, tipo);

        Assert.True(siguio);
    }
}
