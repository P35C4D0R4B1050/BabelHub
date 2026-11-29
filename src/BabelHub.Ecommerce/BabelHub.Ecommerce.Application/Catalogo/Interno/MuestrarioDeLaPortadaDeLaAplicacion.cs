using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Catalogo;

namespace BabelHub.Ecommerce.Application.Catalogo.Interno;

/// <summary>Una categoría (agrupada sin tildes ni mayúsculas, con el nombre de su obra más reciente) y cuántas obras ofrecibles tiene.</summary>
public sealed record CategoriaOfrecible(string Nombre, int Obras);

/// <summary>La lectura de la portada (puerto que implementa la Infraestructura). Las condiciones de «ofrecible» van en la propia consulta.</summary>
public interface ILecturasDeLaPortada
{
    /// <summary>Hasta <paramref name="cantidad"/> obras ofrecibles con sus ediciones, de la más recientemente registrada a la más antigua y en empate por título.</summary>
    Task<IReadOnlyList<Obra>> ObrasOfreciblesMasRecientes(DateOnly hoyEnLima, int cantidad, CancellationToken cancelacion = default);

    Task<IReadOnlyList<CategoriaOfrecible>> CategoriasConObrasOfrecibles(DateOnly hoyEnLima, CancellationToken cancelacion = default);
}

/// <summary>Los códigos de alerta técnica de la portada; <c>Auditoria</c> los tiene en su catálogo cerrado (D06).</summary>
public static class MotivosDeFallaDeLaPortada
{
    public const string SinCatalogo = "portada-sin-catalogo";

    public const string SinDisponibilidad = "portada-sin-disponibilidad";
}

/// <summary>Registra una falla de la portada como falla técnica (MUE-17). No espera a que se escriba, no lanza y acota las repetidas (D04): la portada nunca se alarga por avisar.</summary>
public interface IRegistroDeFallasDeLaPortada
{
    void Registrar(string motivo);
}

/// <summary>
/// Cuánto se espera a cada servicio (D02): menos que en la búsqueda, para dejar margen a las metas de carga de la portada (MUE-14). La disponibilidad bajó de 800 a 500 ms al medir esas metas con el Inventario
/// lento (mitigación R04 del plan).
/// </summary>
public sealed record PlazosDeLaPortada(TimeSpan Catalogo, TimeSpan Disponibilidad)
{
    public static readonly PlazosDeLaPortada PorOmision = new(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(500));
}

/// <summary>
/// Arma el muestrario de la portada: las obras ofrecibles más recientes y las categorías dentro del plazo del catálogo, <b>a lo más una consulta de disponibilidad</b> (MUE-15) dentro del suyo y el reparto del
/// Dominio. No guarda la selección: una baja se refleja en la carga siguiente (MUE-11).
/// </summary>
internal sealed class MuestrarioDeLaPortadaDeLaAplicacion(
    ILecturasDeLaPortada lecturas,
    ResolutorDeDisponibilidad resolutor,
    IRegistroDeFallasDeLaPortada fallas,
    IReloj reloj,
    PlazosDeLaPortada? plazos = null) : IMuestrarioDeLaPortada
{
    private readonly PlazosDeLaPortada _plazos = plazos ?? PlazosDeLaPortada.PorOmision;

    public async Task<MuestrarioDeLaPortada> Obtener(CancellationToken cancelacion = default)
    {
        var hoy = reloj.HoyEnLima;
        IReadOnlyList<Obra> serie;
        IReadOnlyList<CategoriaOfrecible> categorias = [];
        try
        {
            using var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancelacion);
            plazo.CancelAfter(_plazos.Catalogo);
            var recientes = await lecturas.ObrasOfreciblesMasRecientes(hoy, SerieDeLaPortada.MaximoDeObras, plazo.Token).WaitAsync(plazo.Token).ConfigureAwait(false);
            serie = SerieDeLaPortada.Ordenar(recientes, hoy);
            if (serie.Count > 0)
            {
                categorias = await lecturas.CategoriasConObrasOfrecibles(hoy, plazo.Token).WaitAsync(plazo.Token).ConfigureAwait(false);
            }
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            fallas.Registrar(MotivosDeFallaDeLaPortada.SinCatalogo);
            return MuestrarioDeLaPortada.SinLibros(EstadoDelMuestrario.NoDisponible);
        }

        if (serie.Count == 0)
        {
            return MuestrarioDeLaPortada.SinLibros(EstadoDelMuestrario.Vacio);
        }

        var ofrecidas = serie.SelectMany(o => Ofrecidas(o, hoy)).ToList();
        var datos = await Disponibilidad(ofrecidas, cancelacion).ConfigureAwait(false);

        // Una impresa sin respuesta actual es una falla de la disponibilidad, aunque haya un dato anterior que mostrar (MUE-10, MUE-17).
        if (ofrecidas.Any(e => !e.EsDigital && datos[e.Id].Frescura != FrescuraDeLaDisponibilidad.Reciente))
        {
            fallas.Registrar(MotivosDeFallaDeLaPortada.SinDisponibilidad);
        }

        var conStock = datos.Values
            .Where(d => d.Estado == EstadoDeDisponibilidad.Disponible && d.Frescura == FrescuraDeLaDisponibilidad.Reciente)
            .Select(d => d.EdicionId)
            .ToHashSet();
        var reparto = SerieDeLaPortada.Repartir(serie, hoy, conStock);

        return new MuestrarioDeLaPortada(
            EstadoDelMuestrario.Disponible,
            reparto.Destacado is { } destacado ? Resumir(destacado, hoy, datos) : null,
            reparto.Estante.Select(o => Resumir(o, hoy, datos)).ToList(),
            reparto.NuevosYDestacados.Select(o => Resumir(o, hoy, datos)).ToList(),
            reparto.AlInstante.Select(o => Resumir(o, hoy, datos)).ToList(),
            categorias
                .OrderBy(c => c.Nombre, SerieDeLaPortada.OrdenDeTextos)
                .Select(c => new ColeccionDeLaPortada(c.Nombre, c.Obras))
                .ToList());
    }

    private async Task<IReadOnlyDictionary<Guid, DisponibilidadDeEdicion>> Disponibilidad(IReadOnlyCollection<Edicion> ediciones, CancellationToken cancelacion)
    {
        try
        {
            using var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancelacion);
            plazo.CancelAfter(_plazos.Disponibilidad);
            return await resolutor.Resolver(ediciones, new PresupuestoDeLlamadas(1), plazo.Token, cancelacion).ConfigureAwait(false);
        }
        catch (Exception) when (!cancelacion.IsCancellationRequested)
        {
            // Sin presupuesto no se llama a nadie: quedan las digitales y, de las impresas, el dato anterior o «no se puede confirmar» (CAT-12).
            return await resolutor.Resolver(ediciones, new PresupuestoDeLlamadas(0), cancelacion, cancelacion).ConfigureAwait(false);
        }
    }

    private static IEnumerable<Edicion> Ofrecidas(Obra obra, DateOnly hoy) => obra.Ediciones.Where(e => e.SeOfrece(hoy));

    private static ResumenDeObra Resumir(Obra obra, DateOnly hoy, IReadOnlyDictionary<Guid, DisponibilidadDeEdicion> datos) =>
        new(
            obra.Id,
            obra.Titulo,
            obra.Autor,
            obra.Editorial,
            obra.Categoria,
            obra.Portada.Huella.Hex,
            Ofrecidas(obra, hoy)
                .Select(e => new EdicionDeObra(e.Id, e.EsDigital ? FormatoDeEdicion.Digital : FormatoDeEdicion.Impresa, e.Isbn.Isbn13, e.Precio.Valor, datos[e.Id], e.Datos.AContrato()))
                .ToList(),
            obra.Descripcion);
}
