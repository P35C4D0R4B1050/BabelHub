using System.Reflection;
using BabelHub.Ecommerce.Application.Web;
using BabelHub.Shared.Contratos;

namespace BabelHub.ArchitectureTests;

/// <summary>La Aplicación no referencia <c>Shared</c> (regla 6): las constantes de rol de las pantallas de gestión (<c>web-paneles-de-gestion</c> T14) se comparan aquí con <c>RolesDeUsuario</c>.</summary>
public class ReglasDeLaGestionWebTests
{
    [Theory]
    [InlineData("AdministradorCentral", RolesDeUsuario.AdministradorCentral)]
    [InlineData("EncargadoDeSucursal", RolesDeUsuario.EncargadoDeSucursal)]
    [InlineData("PersonalDeLogistica", RolesDeUsuario.PersonalDeLogistica)]
    public void Las_constantes_de_rol_de_la_gestion_son_las_de_Shared(string nombre, string esperado)
    {
        var roles = typeof(IResumenDeSucursal).Assembly.GetType("BabelHub.Ecommerce.Application.Web.Interno.RolesDeLaGestion", throwOnError: true)!;
        var campo = roles.GetField(nombre, BindingFlags.Public | BindingFlags.Static)!;

        Assert.True(campo.IsLiteral, "El rol debe ser una constante.");
        Assert.Equal(esperado, (string?)campo.GetRawConstantValue());
    }
}
