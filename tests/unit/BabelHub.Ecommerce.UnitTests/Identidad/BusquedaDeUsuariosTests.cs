using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Identidad.Interno;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Identidad;
using TipoDeSolicitudDeDatos = BabelHub.Ecommerce.Application.Identidad.TipoDeSolicitudDeDatos;

namespace BabelHub.Ecommerce.UnitTests.Identidad;

/// <summary>La búsqueda en Usuarios y en las solicitudes sobre datos (<c>web-busqueda-en-listas</c> T11; BUS-11 a BUS-13, BUS-23, BUS-27).</summary>
public sealed class BusquedaDeUsuariosTests
{
    private static (EntornoDeIdentidad E, Func<FiltroDeUsuarios, Task<Resultado<PaginaDeUsuarios>>> Listar) Escenario()
    {
        var e = new EntornoDeIdentidad();
        var admin = e.ActuarComoAdministrador();
        var quispe = e.Cuenta("aquispe@example.com", RolDeUsuario.Logistica);
        quispe.Nombre = "Ana Quispe";
        var rojas = e.Cuenta("anarojas@correo.pe", RolDeUsuario.Cliente);
        rojas.Nombre = "Ana Rojas";
        var encargado = e.Cuenta("sede@example.com", RolDeUsuario.EncargadoDeSucursal, sucursal: IdentificadorDeSucursal.DesdeCodigo("lima"));
        encargado.Nombre = "Beto Sede";
        var administracion = e.Administracion();
        return (e, filtro => administracion.Listar(admin.Usuario.Id, filtro));
    }

    private static string[] Correos(Resultado<PaginaDeUsuarios> pagina) => [.. pagina.Valor.Usuarios.Select(u => u.Correo)];

    [Theory]
    [InlineData("quis", "aquispe@example.com")]
    [InlineData("ANA", "aquispe@example.com")]
    [InlineData("Rojas", "")]
    [InlineData("correo.pe", "")]
    [InlineData("anarojas", "")]
    [InlineData(" AnaRojas@Correo.PE ", "anarojas@correo.pe")]
    [InlineData("sede@example.com", "sede@example.com")]
    [Trait("Criterio", "AC-BUS-12")]
    public async Task ElPersonalSeEncuentraPorUnaParte_YElClienteSoloPorSuCorreoExacto(string texto, string esperados)
    {
        var (_, listar) = Escenario();

        Assert.Equal(esperados, string.Join(',', Correos(await listar(new FiltroDeUsuarios(Texto: texto)))));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-12")]
    public async Task NingunFiltroNiPagina_ListaClientes()
    {
        var (_, listar) = Escenario();

        var porSucursal = await listar(new FiltroDeUsuarios(Sucursal: "lima"));
        var porEstado = await listar(new FiltroDeUsuarios(Activo: true, Tamano: 1));
        var siguiente = await listar(new FiltroDeUsuarios(Activo: true, Tamano: 10, Despues: porEstado.Valor.Siguiente));
        var porRol = await listar(new FiltroDeUsuarios(Rol: RolDeCuenta.Cliente, Texto: "ana"));

        Assert.Equal(["sede@example.com"], Correos(porSucursal));
        Assert.DoesNotContain(Correos(porEstado).Concat(Correos(siguiente)), c => c.Contains("correo.pe", StringComparison.Ordinal));
        Assert.Equal("cliente-solo-por-correo", Assert.Single(porRol.Error!.Errores).Clave);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-13")]
    public async Task LasPaginasDeUnaBusqueda_SeSiguenConUnCursorSinCorreoNiNombre_QueSoloValeParaQuienLoPidio()
    {
        var (e, listar) = Escenario();

        var primera = await listar(new FiltroDeUsuarios(Texto: "example", Tamano: 1));
        var segunda = await listar(new FiltroDeUsuarios(Texto: "example", Tamano: 1, Despues: primera.Valor.Siguiente));
        var inventado = await listar(new FiltroDeUsuarios(Texto: "example", Despues: "aquispe@example.com"));
        var enorme = await listar(new FiltroDeUsuarios(Despues: new string('c', 601)));
        var otro = e.ActuarComoAdministrador("otra@example.com");
        var ajeno = await e.Administracion().Listar(otro.Usuario.Id, new FiltroDeUsuarios(Despues: primera.Valor.Siguiente));

        Assert.NotNull(primera.Valor.Siguiente);
        Assert.DoesNotContain("@", primera.Valor.Siguiente, StringComparison.Ordinal);
        Assert.NotEqual(Correos(primera), Correos(segunda));
        Assert.All([inventado, enorme, ajeno], r => Assert.Equal("despues", Assert.Single(r.Error!.Errores).Campo));
    }

    [Theory]
    [InlineData(255, null, "q")]
    [InlineData(0, "no es un código!", "sucursal")]
    [Trait("Criterio", "AC-BUS-15")]
    public async Task UnTextoDemasiadoLargoOUnaSucursalInexistente_NoSeBuscan(int largo, string? sucursal, string campo)
    {
        var (e, listar) = Escenario();

        var resultado = await listar(new FiltroDeUsuarios(Texto: new string('a', largo), Sucursal: sucursal));

        Assert.Equal(campo, Assert.Single(resultado.Error!.Errores).Campo);
        Assert.Empty(e.Auditoria.Registradas);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-15")]
    public async Task UnCorreoDe120Caracteres_SeBusca()
    {
        var (e, listar) = Escenario();
        var correo = new string('a', 60) + "@" + new string('b', 56) + ".pe";
        e.Cuenta(correo, RolDeUsuario.Cliente);

        Assert.Equal([correo], Correos(await listar(new FiltroDeUsuarios(Texto: correo))));
    }

    [Theory]
    [InlineData("logistica", RolDeUsuario.Logistica)]
    [InlineData("encargado-de-sucursal", RolDeUsuario.EncargadoDeSucursal)]
    [Trait("Criterio", "AC-BUS-11")]
    public async Task SoloLaAdministracion_BuscaEnUsuarios(string rol, RolDeUsuario deUsuario)
    {
        var e = new EntornoDeIdentidad();
        var cuenta = e.Cuenta("personal@example.com", deUsuario, sucursal: deUsuario == RolDeUsuario.EncargadoDeSucursal ? Guid.NewGuid() : null);
        e.Actor.Actual = ActorActual.DeUsuario(cuenta.Usuario.Id, rol);

        var resultado = await e.Administracion().Listar(cuenta.Usuario.Id, new FiltroDeUsuarios(Texto: "personal@example.com"));

        Assert.Equal(CategoriaDeError.Prohibido, resultado.Error!.Categoria);
        Assert.Single(e.Denegaciones.Registradas);
        Assert.Empty(e.Auditoria.Registradas);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-23")]
    public void LoBuscadoEnUsuarios_NoSeImprime()
    {
        const string Secreto = "secreto@example.com";

        Assert.DoesNotContain(Secreto, new FiltroDeUsuarios(Correo: Secreto, Despues: Secreto, Texto: Secreto, Sucursal: Secreto).ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(Secreto, new BusquedaDeCuentas(CorreoExacto: Secreto, Parte: Secreto, CorreoDeCliente: Secreto, DespuesDelCorreo: Secreto).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-01")]
    public async Task LasSolicitudesSobreDatos_SeFiltranPorTipoYEstado()
    {
        var e = new EntornoDeIdentidad();
        var cliente = e.Cuenta("cliente@example.com", RolDeUsuario.Cliente);
        e.ActuarComo(cliente);
        var solicitudes = e.Solicitudes();
        Assert.True((await solicitudes.Presentar(cliente.Usuario.Id, TipoDeSolicitudDeDatos.Acceso)).EsExito);
        Assert.True((await solicitudes.Presentar(cliente.Usuario.Id, TipoDeSolicitudDeDatos.Oposicion)).EsExito);

        var propias = await solicitudes.FiltrarLasDelCliente(cliente.Usuario.Id, new FiltroDeSolicitudes(TipoDeSolicitudDeDatos.Oposicion, "recibida"));
        var atendidas = await solicitudes.FiltrarLasDelCliente(cliente.Usuario.Id, new FiltroDeSolicitudes(Estado: "atendida"));
        var mala = await solicitudes.FiltrarLasDelCliente(cliente.Usuario.Id, new FiltroDeSolicitudes(Estado: "perdida"));
        var admin = e.ActuarComoAdministrador();
        var todas = await solicitudes.Filtrar(admin.Usuario.Id, new FiltroDeSolicitudes(TipoDeSolicitudDeDatos.Acceso));
        var malTipo = await solicitudes.Filtrar(admin.Usuario.Id, new FiltroDeSolicitudes((TipoDeSolicitudDeDatos)9));

        Assert.Equal(TipoDeSolicitudDeDatos.Oposicion, Assert.Single(propias.Valor).Solicitud.Tipo);
        Assert.Empty(atendidas.Valor);
        Assert.Equal("estado", Assert.Single(mala.Error!.Errores).Campo);
        Assert.Equal(TipoDeSolicitudDeDatos.Acceso, Assert.Single(todas.Valor).Tipo);
        Assert.Equal("tipo", Assert.Single(malTipo.Error!.Errores).Campo);
    }
}
