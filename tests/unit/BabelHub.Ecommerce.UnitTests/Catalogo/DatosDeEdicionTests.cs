using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Domain.Catalogo;

namespace BabelHub.Ecommerce.UnitTests.Catalogo;

/// <summary>Los datos adicionales de una edición (<c>web-ficha-ampliada</c>): límites, rechazo de lo físico en una digital, completado y los casos de uso.</summary>
public sealed class DatosDeEdicionTests
{
    private static readonly DatosAdicionalesDeEdicion Completos = new(320, "Tapa blanda", 23m, 15m, 400, "Español", 2020, "Andanzas");

    private static IReadOnlyList<string> Invalidos(DatosDeEdicion datos, bool digital = false) => datos.Normalizar().Validar(digital, 2027);

    [Fact]
    [Trait("Criterio", "AC-FIC-02")]
    public void Validar_LosExtremosSeAceptanYLoQueExcedeSeRechazaNombrandoElCampo()
    {
        Assert.Empty(Invalidos(new DatosDeEdicion(1, new string('a', 40), 1.0m, 100.0m, 20000, new string('i', 40), 1450, new string('c', 100))));
        Assert.Empty(Invalidos(new DatosDeEdicion(Paginas: 5000, PesoG: 1, Anio: 2027, Coleccion: "   ")));
        Assert.Equal(["paginas"], Invalidos(new DatosDeEdicion(Paginas: 0)));
        Assert.Equal(["paginas"], Invalidos(new DatosDeEdicion(Paginas: 5001)));
        Assert.Equal(["anio"], Invalidos(new DatosDeEdicion(Anio: 1449)));
        Assert.Equal(["anio"], Invalidos(new DatosDeEdicion(Anio: 2028)));
        Assert.Equal(["anchoCm"], Invalidos(new DatosDeEdicion(AltoCm: 20m)));
        Assert.Equal(["anchoCm"], Invalidos(new DatosDeEdicion(AltoCm: 20m, AnchoCm: 100.1m)));
        Assert.Equal(["altoCm"], Invalidos(new DatosDeEdicion(AltoCm: 10.25m, AnchoCm: 10m)));
        Assert.Equal(["altoCm"], Invalidos(new DatosDeEdicion(AltoCm: 0.9m, AnchoCm: 10m)));
        Assert.Equal(["pesoG"], Invalidos(new DatosDeEdicion(PesoG: 20001)));
        Assert.Equal(["coleccion"], Invalidos(new DatosDeEdicion(Coleccion: new string('c', 101))));
        Assert.Equal(["encuadernacion"], Invalidos(new DatosDeEdicion(Encuadernacion: new string('e', 41))));
        Assert.Equal(["idioma"], Invalidos(new DatosDeEdicion(Idioma: "uno" + (char)7 + "dos")));
        Assert.Equal(["idioma"], Invalidos(new DatosDeEdicion(Idioma: "uno\ndos")));
        Assert.Equal(["coleccion"], Invalidos(new DatosDeEdicion(Coleccion: "a" + (char)0x202E + "b")));
    }

    [Fact]
    [Trait("Criterio", "AC-FIC-03")]
    public void Validar_UnaDigitalRechazaLoFisicoYAceptaIdiomaAnioYColeccion()
    {
        Assert.Equal(["paginas"], Invalidos(new DatosDeEdicion(Paginas: 10), digital: true));
        Assert.Empty(Invalidos(new DatosDeEdicion(Idioma: "Español", Anio: 2020, Coleccion: "Serie"), digital: true));
    }

    [Fact]
    [Trait("Criterio", "AC-CIN-14")]
    public void CompletarCon_SoloLlenaLoVacio()
    {
        var registrados = new DatosDeEdicion(Paginas: 100);

        var completados = registrados.CompletarCon(new DatosDeEdicion(Paginas: 999, Anio: 2001));

        Assert.Equal(new DatosDeEdicion(Paginas: 100, Anio: 2001), completados);
        Assert.Equal(["anio"], completados.CamposDistintos(registrados));
    }

    [Fact]
    [Trait("Criterio", "AC-FIC-01")]
    [Trait("Criterio", "AC-FIC-04")]
    public async Task Editar_ReemplazaLosDatosAuditaLosCamposYCambiarSoloElPrecioLosConserva()
    {
        var entorno = new EntornoDelCatalogo();
        var obra = await entorno.ObraRegistrada("Base", entorno.EdicionImpresa() with { Datos = Completos });
        var edicionId = obra.Ediciones[0].Id;
        Assert.Equal(320, obra.Ediciones[0].Datos.Paginas);
        entorno.Auditoria.Solicitudes.Clear();

        var cambio = await entorno.EditarEdicion().Ejecutar(new EditarEdicionEntrada(obra.Id, edicionId, obra.Version, null, null, null, Completos with { Paginas = 330, Coleccion = " " }));

        Assert.True(cambio.EsExito);
        var guardada = (await entorno.Obras.Obtener(obra.Id, false))!.Ediciones[0].Datos;
        Assert.Equal(330, guardada.Paginas);
        Assert.Null(guardada.Coleccion);
        Assert.Equal("Español", guardada.Idioma);
        Assert.Equal("paginas,coleccion", Assert.Single(entorno.Auditoria.Solicitudes).Detalle["camposCambiados"]);

        var precio = await entorno.EditarEdicion().Ejecutar(new EditarEdicionEntrada(obra.Id, edicionId, cambio.Valor.Version, 55m, null, null));
        Assert.True(precio.EsExito);
        Assert.Equal(guardada, (await entorno.Obras.Obtener(obra.Id, false))!.Ediciones[0].Datos);

        var invalido = await entorno.EditarEdicion().Ejecutar(new EditarEdicionEntrada(obra.Id, edicionId, precio.Valor.Version, null, null, null, new DatosAdicionalesDeEdicion(Paginas: 0)));
        Assert.Contains(invalido.Error!.Errores!, e => e.Campo == "datos.paginas");
        Assert.Equal(guardada, (await entorno.Obras.Obtener(obra.Id, false))!.Ediciones[0].Datos);
    }
}
