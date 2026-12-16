using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.UnitTests.Asistente;

public sealed class ConsultaDelClienteTests
{
    private static readonly string Obra = "3f2504e0-4f89-41d3-9a0c-0305e82c3301";

    [Fact]
    [Trait("Criterio", "AC-ASI-13")]
    public void Crear_DeQuinientosCaracteres_Acepta()
    {
        var validacion = ConsultaDelCliente.Crear(new string('a', 500), null, null);

        Assert.Null(validacion.Motivo);
        Assert.Equal(500, validacion.Consulta!.Texto.Length);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-13")]
    public void Crear_DeQuinientosUnCaracteres_RechazaPorElLimite()
    {
        var validacion = ConsultaDelCliente.Crear(new string('a', 501), null, null);

        Assert.Null(validacion.Consulta);
        Assert.Equal(MotivoDeConsultaInvalida.DemasiadoLarga, validacion.Motivo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \r\n ")]
    public void Crear_SinTexto_Rechaza(string? texto)
    {
        Assert.Equal(MotivoDeConsultaInvalida.Vacia, ConsultaDelCliente.Crear(texto, null, null).Motivo);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-13")]
    public void Crear_ContandoElSaltoDeLineaComoUnCaracter_Acepta()
    {
        var texto = new string('a', 249) + "\r\n" + new string('b', 250);

        Assert.Null(ConsultaDelCliente.Crear(texto, null, null).Motivo);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-30")]
    public void Crear_ConDosPreviasYSusObras_LasConserva()
    {
        var consulta = ConsultaDelCliente.Crear("¿algo parecido al segundo?", ["novelas de aventura", "algo de cocina"], [Obra, Obra]).Consulta!;

        Assert.Equal(new[] { "novelas de aventura", "algo de cocina" }, consulta.Previas);
        Assert.Equal(new[] { Guid.Parse(Obra) }, consulta.ObrasPrevias);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-13")]
    public void Crear_ConTresPrevias_DescartaTodaLaConversacion()
    {
        var consulta = ConsultaDelCliente.Crear("hola", ["a", "b", "c"], [Obra]).Consulta!;

        Assert.Empty(consulta.Previas);
        Assert.Empty(consulta.ObrasPrevias);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-13")]
    public void Crear_ConUnaPreviaDeQuinientosUnCaracteres_DescartaTodaLaConversacion()
    {
        var consulta = ConsultaDelCliente.Crear("hola", ["a", new string('b', 501)], [Obra]).Consulta!;

        Assert.Empty(consulta.Previas);
        Assert.Empty(consulta.ObrasPrevias);
    }

    [Theory]
    [InlineData("no-es-un-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("")]
    [InlineData(null)]
    public void Crear_ConUnIdentificadorMalFormado_DescartaTodaLaConversacion(string? identificador)
    {
        var consulta = ConsultaDelCliente.Crear("hola", ["a"], [Obra, identificador]).Consulta!;

        Assert.Empty(consulta.Previas);
        Assert.Empty(consulta.ObrasPrevias);
    }

    [Fact]
    public void Crear_ConMasObrasQueLasDeDosRespuestas_DescartaTodaLaConversacion()
    {
        var obras = Enumerable.Range(0, 11).Select(_ => Guid.NewGuid().ToString()).ToArray();

        var consulta = ConsultaDelCliente.Crear("hola", ["a"], obras).Consulta!;

        Assert.Empty(consulta.Previas);
        Assert.Empty(consulta.ObrasPrevias);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Crear_ConUnaPreviaVacia_DescartaTodaLaConversacion(string? previa)
    {
        var consulta = ConsultaDelCliente.Crear("hola", ["a", previa], [Obra]).Consulta!;

        Assert.Empty(consulta.Previas);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-30")]
    public void Crear_CuandoLasPreviasNoSonDeEstaSesion_LasDescartaYSigue()
    {
        var consulta = ConsultaDelCliente.Crear("hola", ["a"], [Obra], previasDeEstaSesion: false).Consulta!;

        Assert.Equal("hola", consulta.Texto);
        Assert.Empty(consulta.Previas);
        Assert.Empty(consulta.ObrasPrevias);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-17")]
    public void ToString_NoImprimeElTextoNiLasPrevias()
    {
        var consulta = ConsultaDelCliente.Crear("secreto de la consulta", ["secreto previo"], [Obra]).Consulta!;

        var impreso = consulta.ToString() + ConsultaDelCliente.Crear("secreto de la consulta", null, null);

        Assert.DoesNotContain("secreto", impreso);
    }
}
