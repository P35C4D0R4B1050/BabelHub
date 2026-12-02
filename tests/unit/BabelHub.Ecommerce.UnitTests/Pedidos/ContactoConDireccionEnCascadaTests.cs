using BabelHub.Ecommerce.Domain.Pedidos;

namespace BabelHub.Ecommerce.UnitTests.Pedidos;

/// <summary>T70 (v0.1.6): el contacto del pedido con provincia, distrito y código postal (PED-32, PED-36, PED-46): los tres o ninguno, el código de cinco dígitos ASCII, y todo redactado al imprimirlo o serializarlo.</summary>
public sealed class ContactoConDireccionEnCascadaTests
{
    [Fact]
    [Trait("Criterio", "AC-PED-27")]
    public void Con_los_tres_campos_el_contacto_los_guarda()
    {
        var contacto = ContactoDeEntrega.Crear("Ana Pérez", "987654321", "Jr. Lima 123", "Huamanga", "Ayacucho", "05001");

        Assert.Equal(("Huamanga", "Ayacucho", "05001"), (contacto!.Provincia, contacto.Distrito, contacto.CodigoPostal));
    }

    [Fact]
    [Trait("Criterio", "AC-PED-44")]
    public void Sin_ninguno_es_una_direccion_heredada_y_se_acepta()
    {
        var contacto = ContactoDeEntrega.Crear("Ana Pérez", "987654321", "Jr. Lima 123");

        Assert.NotNull(contacto);
        Assert.Null(contacto.Provincia);
        Assert.Null(contacto.CodigoPostal);
    }

    [Theory]
    [Trait("Criterio", "AC-PED-30")]
    [InlineData("Huamanga", "Ayacucho", null)]
    [InlineData("Huamanga", null, "05001")]
    [InlineData(null, "Ayacucho", "05001")]
    [InlineData("Huamanga", "Ayacucho", "0500")]
    [InlineData("Huamanga", "Ayacucho", "05001\n")]
    [InlineData("Huamanga", "Ayacucho", "٠٥٠٠١")]
    [InlineData("Huaman\nga", "Ayacucho", "05001")]
    public void Con_solo_alguno_de_los_tres_campos_o_un_codigo_invalido_no_se_crea(string? provincia, string? distrito, string? codigo)
    {
        Assert.Null(ContactoDeEntrega.Crear("Ana Pérez", "987654321", "Jr. Lima 123", provincia, distrito, codigo));
    }

    [Fact]
    [Trait("Criterio", "AC-PED-34")]
    public void El_texto_y_la_serializacion_no_revelan_provincia_distrito_ni_codigo_postal()
    {
        var contacto = ContactoDeEntrega.Crear("Ana Pérez", "987654321", "Jr. Lima 123", "Huamanga", "Ayacucho", "05001")!;

        var texto = contacto.ToString() + System.Text.Json.JsonSerializer.Serialize(contacto);

        Assert.DoesNotContain("Huamanga", texto);
        Assert.DoesNotContain("05001", texto);
    }
}
