using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.UnitTests.Asistente;

public sealed class SalidaDelModeloTests
{
    private static readonly Guid Obra1 = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid Obra2 = Guid.Parse("22222222-2222-4222-8222-222222222222");

    private static readonly ReglasDeLaSalida Reglas = new(
        ObrasDelCatalogo: new HashSet<Guid> { Obra1, Obra2 },
        SeccionesDeAyuda: new HashSet<string>(StringComparer.Ordinal) { "devoluciones", "pagos" },
        Pantallas: new HashSet<string>(StringComparer.Ordinal) { "carrito", "cuenta" },
        Consulta: "algo parecido a El nombre de la rosa");

    private static SalidaCrudaDelModelo Cruda(
        string? intencion = "recomendar",
        string? texto = "Te sugiero «Uno».",
        string?[]? obras = null,
        string?[]? secciones = null,
        string? pantalla = null,
        string? tituloExterno = null) =>
        new(intencion, texto, obras ?? [Obra1.ToString()], secciones ?? [], pantalla, tituloExterno);

    [Theory]
    [InlineData("recomendar", IntencionDeConsulta.Recomendar)]
    [InlineData("disponibilidad", IntencionDeConsulta.Disponibilidad)]
    [InlineData("ayuda", IntencionDeConsulta.Ayuda)]
    [InlineData("pedidos", IntencionDeConsulta.Pedidos)]
    [InlineData("accion_no_permitida", IntencionDeConsulta.AccionNoPermitida)]
    [InlineData("datos_ajenos_o_internos", IntencionDeConsulta.DatosAjenosOInternos)]
    [InlineData("fuera_de_tema", IntencionDeConsulta.FueraDeTema)]
    [InlineData("sin_datos", IntencionDeConsulta.SinDatos)]
    public void Validar_CadaIntencionDeLaLista_LaReconoce(string valor, IntencionDeConsulta esperada)
    {
        Assert.Equal(esperada, SalidaDelModelo.Validar(Cruda(intencion: valor), Reglas)!.Intencion);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-07")]
    public void Validar_UnaSalidaCompleta_LaAcepta()
    {
        var salida = SalidaDelModelo.Validar(Cruda(obras: [Obra1.ToString(), Obra2.ToString(), Obra1.ToString()], secciones: ["pagos"], pantalla: "carrito", tituloExterno: "el nombre de la ROSA"), Reglas)!;

        Assert.Equal(new[] { Obra1, Obra2 }, salida.Obras);
        Assert.Equal(new[] { "pagos" }, salida.SeccionesDeAyuda);
        Assert.Equal("carrito", salida.Pantalla);
        Assert.Equal("el nombre de la ROSA", salida.TituloExterno);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-13")]
    public void Validar_UnTextoLargo_NoLoInvalida()
    {
        Assert.NotNull(SalidaDelModelo.Validar(Cruda(texto: new string('a', 5000)), Reglas));
    }

    public static TheoryData<SalidaCrudaDelModelo> Invalidas() => new()
    {
        Cruda(intencion: null),
        Cruda(intencion: "comprar"),
        Cruda(intencion: "RECOMENDAR"),
        Cruda(texto: null),
        Cruda(obras: ["33333333-3333-4333-8333-333333333333"]),
        Cruda(obras: ["no-es-guid"]),
        Cruda(obras: [null]),
        Cruda(obras: Enumerable.Range(0, 6).Select(_ => Obra1.ToString()).ToArray()),
        Cruda(secciones: ["inexistente"]),
        Cruda(pantalla: "/administracion"),
        Cruda(tituloExterno: "Un título que no escribió"),
        Cruda(tituloExterno: new string('a', 301)),
    };

    [Theory]
    [MemberData(nameof(Invalidas))]
    [Trait("Criterio", "AC-ASI-07")]
    public void Validar_UnaSalidaFueraDelEsquema_EsInvalida(SalidaCrudaDelModelo cruda)
    {
        Assert.Null(SalidaDelModelo.Validar(cruda, Reglas));
    }

    [Fact]
    public void Validar_SeisIdentificadoresQueSonCincoObrasDistintas_EsInvalida()
    {
        Assert.Null(SalidaDelModelo.Validar(Cruda(obras: [.. Enumerable.Repeat(Obra1.ToString(), 6)]), Reglas));
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-17")]
    public void ToString_NoImprimeElTexto()
    {
        var salida = SalidaDelModelo.Validar(Cruda(texto: "texto secreto"), Reglas)!;

        Assert.DoesNotContain("secreto", salida.ToString() + Cruda(texto: "texto secreto"));
    }
}
