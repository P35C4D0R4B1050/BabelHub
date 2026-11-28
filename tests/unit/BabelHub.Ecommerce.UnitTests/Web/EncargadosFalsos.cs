using BabelHub.Ecommerce.Application.Identidad;
using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.UnitTests.Web;

/// <summary>Los encargados activos que Identidad lista, por páginas; las pantallas de gestión no usan nada más de ese contrato.</summary>
internal sealed class EncargadosFalsos : IAdministracionDeUsuarios
{
    private readonly List<UsuarioAdministrado> _usuarios = [];

    public bool Caida { get; set; }

    public int PorPagina { get; set; } = FiltroDeUsuarios.TamanoMaximo;

    public List<FiltroDeUsuarios> Filtros { get; } = [];

    public void Sembrar(string nombre, string codigoDeSucursal) =>
        _usuarios.Add(new UsuarioAdministrado(
            Guid.NewGuid(), nombre, $"{_usuarios.Count:000}@example.test", RolDeCuenta.EncargadoDeSucursal, IdentificadorDeSucursal.DesdeCodigo(codigoDeSucursal), true, true));

    public Task<Resultado<PaginaDeUsuarios>> Listar(Guid administradorId, FiltroDeUsuarios filtro, CancellationToken cancelacion = default)
    {
        if (Caida)
        {
            throw new InvalidOperationException("Identidad no responde.");
        }

        Filtros.Add(filtro);
        var desde = filtro.Despues is null ? 0 : _usuarios.FindIndex(u => u.Correo == filtro.Despues) + 1;
        var pagina = _usuarios.Skip(desde).Take(PorPagina).ToList();
        var siguiente = desde + pagina.Count < _usuarios.Count ? pagina[^1].Correo : null;
        return Task.FromResult(Resultado<PaginaDeUsuarios>.Exito(new PaginaDeUsuarios(pagina, siguiente)));
    }

    public Task<Resultado<ContrasenaTemporalEntregada>> Crear(Guid administradorId, string nombre, string correo, RolDeCuenta rol, string? codigoDeSucursal, CancellationToken cancelacion = default) =>
        throw new NotSupportedException();

    public Task<Resultado<UsuarioAdministrado>> CambiarElRol(Guid administradorId, Guid usuarioId, RolDeCuenta rol, string? codigoDeSucursal, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<Resultado<UsuarioAdministrado>> Desactivar(Guid administradorId, Guid usuarioId, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<Resultado<UsuarioAdministrado>> Reactivar(Guid administradorId, Guid usuarioId, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<Resultado<ContrasenaTemporalEntregada>> RestablecerLaContrasena(Guid administradorId, Guid usuarioId, CancellationToken cancelacion = default) => throw new NotSupportedException();

    public Task<Resultado<RespuestaUniforme>> RestablecerElSegundoFactor(Guid administradorId, Guid usuarioId, CancellationToken cancelacion = default) => throw new NotSupportedException();
}
