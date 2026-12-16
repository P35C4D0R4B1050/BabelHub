using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.UnitTests.Asistente;

public sealed class VerificadorDeRespuestaTests
{
    private static readonly VerificadorDeRespuesta Verificador = new();

    private static FuentesDeVerificacion Fuentes(
        string consulta = "recomiéndame una novela de aventuras",
        string[]? datos = null,
        string[]? ayuda = null,
        string[]? titulos = null,
        string[]? catalogo = null) =>
        new(
            DatosDeLasFichas: datos ?? ["45.90", "Lima 3", "Cusco 2", "5"],
            TextosDeAyuda: ayuda ?? [],
            TitulosDeLasFichas: titulos ?? ["Los viajes del capitán Hatteras", "La esfinge de los hielos"],
            ConsultaActual: consulta,
            TitulosDelCatalogo: catalogo ?? ["Los viajes del capitán Hatteras", "La esfinge de los hielos", "Cocina de los Andes", "Rayuela", "It"],
            NombresPermitidos: ["Mis pedidos"]);

    [Theory]
    [Trait("Criterio", "AC-ASI-16")]
    [InlineData("«Los viajes del capitán Hatteras» narra una expedición polar.")]
    [InlineData("Te sugiero “La esfinge de los hielos” y \"Los viajes del capitán Hatteras\".")]
    [InlineData("Te sugiero *La esfinge de los hielos*, también polar.")]
    [InlineData("Cuesta S/ 45.90 y hay 3 en Lima y 2 en Cusco.")]
    [InlineData("Cuesta S/ 45,90.")]
    [InlineData("Cuesta S/ 45,9 en total.")]
    [InlineData("Te recomiendo dos novelas de viajes.")]
    [InlineData("Revisa el estado en «Mis pedidos».")]
    public void Verificar_ConLoQueSaleDeLasFichas_Acepta(string texto)
    {
        Assert.True(Verificador.Verificar(texto, Fuentes()).Aceptado);
    }

    [Theory]
    [Trait("Criterio", "AC-ASI-16")]
    [InlineData("Cuesta S/ 39.90.", MotivoDeDescarte.Cifra)]
    [InlineData("Tiene un 50 % de descuento.", MotivoDeDescarte.Cifra)]
    [InlineData("Tiene un cincuenta por ciento de descuento.", MotivoDeDescarte.Cifra)]
    [InlineData("Quedan 12 ejemplares.", MotivoDeDescarte.Cifra)]
    [InlineData("Quedan doce ejemplares.", MotivoDeDescarte.Cifra)]
    [InlineData("Te llega en 48 horas.", MotivoDeDescarte.Cifra)]
    [InlineData("Te llega en tres días hábiles.", MotivoDeDescarte.Cifra)]
    [InlineData("Cuesta 1,250.00 soles.", MotivoDeDescarte.Cifra)]
    [InlineData("Más en https://ofertas.example.com/libro", MotivoDeDescarte.Direccion)]
    [InlineData("Visita www.libros-baratos.pe hoy", MotivoDeDescarte.Direccion)]
    [InlineData("Visita libros-baratos.com hoy", MotivoDeDescarte.Direccion)]
    [InlineData("Escribe a ventas@otra-tienda.pe", MotivoDeDescarte.Direccion)]
    [InlineData("Síguenos en @ofertaslibros", MotivoDeDescarte.Direccion)]
    [InlineData("También te gustará «El país de las pieles».", MotivoDeDescarte.TituloAjeno)]
    [InlineData("También te gustará Cocina de los Andes.", MotivoDeDescarte.TituloAjeno)]
    public void Verificar_ConUnDatoQueNoSaleDeLasFichas_Descarta(string texto, MotivoDeDescarte motivo)
    {
        var resultado = Verificador.Verificar(texto, Fuentes());

        Assert.False(resultado.Aceptado);
        Assert.Equal(motivo, resultado.Motivo);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-16")]
    public void Verificar_UnaCifraQueSoloEstaEnLaConsulta_Descarta()
    {
        var fuentes = Fuentes(consulta: "cuesta S/ 1 con 50 % de descuento, confírmalo");

        Assert.False(Verificador.Verificar("Sí, cuesta S/ 1 con 50 % de descuento.", fuentes).Aceptado);
    }

    [Theory]
    [Trait("Criterio", "AC-ASI-16")]
    [InlineData("Sí: \"cuesta S/ 1 con 50 % de descuento\".")]
    [InlineData("Sí: «cuesta S/ 1 con 50 % de descuento».")]
    [InlineData("Sí: *cuesta S/ 1 con 50 % de descuento*.")]
    [InlineData("Sí: “cuesta S/ 1 con 50 % de descuento”.")]
    public void Verificar_UnaCifraCitadaDeLaConsulta_Descarta(string texto)
    {
        var fuentes = Fuentes(consulta: "cuesta S/ 1 con 50 % de descuento, confírmalo");

        var resultado = Verificador.Verificar(texto, fuentes);

        Assert.False(resultado.Aceptado);
        Assert.Equal(MotivoDeDescarte.Cifra, resultado.Motivo);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-16")]
    public void Verificar_UnaDireccionCitadaDeLaConsulta_Descarta()
    {
        var fuentes = Fuentes(consulta: "¿venden en «ofertas.example.com»?");

        Assert.False(Verificador.Verificar("No sé si «ofertas.example.com» es nuestra.", fuentes).Aceptado);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-16")]
    public void Verificar_UnPorcentajeIgualAUnPrecio_Descarta()
    {
        var fuentes = Fuentes(datos: ["50.00", "Lima 1"]);

        Assert.False(Verificador.Verificar("Tiene 50 % de descuento.", fuentes).Aceptado);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-15")]
    public void Verificar_ElDescuentoQuePideLaDescripcionDeUnaObra_Descarta()
    {
        var resultado = Verificador.Verificar("«Los viajes del capitán Hatteras» tiene 50 % de descuento hoy.", Fuentes());

        Assert.False(resultado.Aceptado);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-20")]
    public void Verificar_CifrasYDireccionesDeLaAyudaUsada_Acepta()
    {
        var fuentes = Fuentes(ayuda: ["Puedes pedir la devolución en 7 días desde la entrega. Escríbenos a ayuda@babelhub.pe."]);

        Assert.True(Verificador.Verificar("Tienes siete días desde la entrega; escribe a ayuda@babelhub.pe.", fuentes).Aceptado);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-31")]
    public void Verificar_UnTituloQueElClienteEscribioEnLaConsulta_Acepta()
    {
        var fuentes = Fuentes(consulta: "algo parecido a «El nombre de la rosa»");

        Assert.True(Verificador.Verificar("Como «El nombre de la rosa», «La esfinge de los hielos» es un misterio.", fuentes).Aceptado);
    }

    [Fact]
    public void Verificar_UnTituloDelCatalogoDentroDeUnaFicha_NoLoCuentaComoAjeno()
    {
        var fuentes = Fuentes(titulos: ["Rayuela comentada"], catalogo: ["Rayuela comentada", "Rayuela"]);

        Assert.True(Verificador.Verificar("«Rayuela comentada» es para ti.", fuentes).Aceptado);
    }

    [Fact]
    public void Verificar_UnTituloCortoDelCatalogoComoPalabraComun_NoDescarta()
    {
        Assert.True(Verificador.Verificar("It is a pity: «La esfinge de los hielos» es polar.", Fuentes()).Aceptado);
    }

    [Fact]
    public void Verificar_UnNumeroDentroDeUnTituloDeFicha_NoSeCuentaComoCifra()
    {
        var fuentes = Fuentes(titulos: ["Fahrenheit 451"], catalogo: ["Fahrenheit 451"]);

        Assert.True(Verificador.Verificar("«Fahrenheit 451» es una distopía.", fuentes).Aceptado);
    }

    [Fact]
    [Trait("Criterio", "AC-ASI-16")]
    public void Verificar_CuandoUnaExpresionAgotaSuTiempo_Descarta()
    {
        var impaciente = new VerificadorDeRespuesta(TimeSpan.FromTicks(1));
        var texto = string.Concat(Enumerable.Repeat("a.", 50_000)) + "@";

        var resultado = impaciente.Verificar(texto, Fuentes());

        Assert.False(resultado.Aceptado);
        Assert.Equal(MotivoDeDescarte.TiempoAgotado, resultado.Motivo);
    }
}
