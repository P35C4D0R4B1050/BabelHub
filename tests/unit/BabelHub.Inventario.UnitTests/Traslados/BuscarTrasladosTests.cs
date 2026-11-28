using BabelHub.Inventario.Application.Plataforma;
using BabelHub.Inventario.Application.Traslados;
using BabelHub.Inventario.Domain.Traslados;
using BabelHub.Inventario.UnitTests.Soporte;

namespace BabelHub.Inventario.UnitTests.Traslados;

/// <summary><c>web-busqueda-en-listas</c> T03: la lista de traslados con criterios de búsqueda: su forma y su alcance en la Aplicación (BUS-02, BUS-14, BUS-24).</summary>
public sealed class BuscarTrasladosTests
{
    private static (EntornoDeTraslados Entorno, Guid Edicion) ConTraslados()
    {
        var entorno = new EntornoDeTraslados(ActorDePrueba.DeAdministradorCentral());
        var uno = entorno.Impresa();
        var dos = entorno.Impresa();
        foreach (var (edicion, origen, destino) in new[] { (uno, entorno.Cusco, entorno.Ayacucho), (dos, entorno.Lima, entorno.Cusco), (dos, entorno.Lima, entorno.Ayacucho) })
        {
            entorno.Traslados.Sembrar(Traslado.SolicitarReposicion(Guid.NewGuid(), edicion, origen, destino, 1, "reposición", Guid.NewGuid(), EntornoDeTraslados.Ahora));
        }

        return (entorno, uno);
    }

    private static ListarTrasladosEntrada Busqueda(IReadOnlyList<Guid>? ediciones = null, string? numero = null, IReadOnlyList<string>? sucursales = null, string? estado = null) =>
        new(estado, null, null, null, 1, 20, EdicionIds: ediciones, Numero: numero, SucursalesCoincidentes: sucursales);

    private static async Task<IReadOnlyList<long>> Numeros(EntornoDeTraslados entorno, ListarTrasladosEntrada entrada) =>
        [.. (await entorno.Lista().Ejecutar(entrada)).Valor.Elementos.Select(t => t.Numero).Order()];

    [Fact]
    [Trait("Criterio", "AC-BUS-14")]
    public async Task CualquierCriterioBasta_ElEstadoSeInterseca_YUnaSucursalDesconocidaNoDaLaListaEntera()
    {
        var (entorno, uno) = ConTraslados();

        Assert.Equal([1L, 2L], await Numeros(entorno, Busqueda([uno], "tr-0002")));
        Assert.Equal([1L, 3L], await Numeros(entorno, Busqueda(sucursales: ["ayacucho", "puno"])));
        Assert.Empty(await Numeros(entorno, Busqueda(sucursales: ["puno"])));
        Assert.Empty(await Numeros(entorno, Busqueda([uno], estado: "recibido")));
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-24")]
    public async Task ElEncargadoBuscaDentroDeSuSucursalSinDenegacion_YForzarOtraEnElFiltroSeRechaza()
    {
        var (entorno, _) = ConTraslados();
        entorno.ComoEncargadoDe(entorno.Cusco);

        Assert.Equal([1L], await Numeros(entorno, Busqueda(sucursales: ["ayacucho"])));
        Assert.Empty(await Numeros(entorno, Busqueda(numero: "TR-0003")));
        Assert.Empty(entorno.Base.Denegaciones.Eventos);
        var forzado = await entorno.Lista().Ejecutar(Busqueda(sucursales: ["ayacucho"]) with { CodigoDeFuente = "lima" });

        Assert.Equal(CategoriaDeError.Prohibido, forzado.Error!.Categoria);
        Assert.Single(entorno.Base.Denegaciones.Eventos);
    }

    [Fact]
    [Trait("Criterio", "AC-BUS-15")]
    public async Task LosTopesDeCadaCriterioSeCompruebanEnElServidor()
    {
        var (entorno, _) = ConTraslados();
        var casos = new (ListarTrasladosEntrada Entrada, string Campo)[]
        {
            (Busqueda([.. Enumerable.Range(0, 51).Select(_ => Guid.NewGuid())]), "edicionId"),
            (Busqueda([Guid.Empty]), "edicionId"),
            (Busqueda(sucursales: [.. Enumerable.Range(0, 21).Select(i => $"sede-{i}")]), "sucursalCoincidente"),
            (Busqueda(sucursales: ["Con espacio"]), "sucursalCoincidente"),
            (Busqueda(numero: new string('T', 101)), "numero"),
            (Busqueda(numero: "   "), "numero"),
            (Busqueda(numero: "TR\u0000"), "numero"),
        };

        foreach (var (entrada, campo) in casos)
        {
            var resultado = await entorno.Lista().Ejecutar(entrada);
            Assert.Equal((CategoriaDeError.Validacion, campo), (resultado.Error!.Categoria, Assert.Single(resultado.Error.Errores).Campo));
        }

        Assert.Equal(3, (await Numeros(entorno, Busqueda([.. Enumerable.Range(0, 50).Select(_ => Guid.NewGuid())], "TR-", [.. Enumerable.Range(0, 20).Select(i => $"sede-{i}")]))).Count);
    }
}
