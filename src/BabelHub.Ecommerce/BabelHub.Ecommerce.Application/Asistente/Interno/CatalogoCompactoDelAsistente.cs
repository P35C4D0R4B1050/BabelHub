using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Asistente;

namespace BabelHub.Ecommerce.Application.Asistente.Interno;

/// <summary>
/// La copia en memoria del catálogo compacto (D02, D03, ASI-23): se lee de <see cref="IObrasParaElAsistente.ListarOfrecidas"/> y se refresca a lo más cada
/// <see cref="OpcionesDelAsistente.RefrescoDelCatalogo"/>, con un delimitador nuevo por refresco (estable mientras dura, así no rompe la caché del proveedor). El
/// reemplazo es atómico: una consulta usa siempre una copia entera. Si el refresco falla se sigue con la copia anterior (la vigencia, el precio y la disponibilidad
/// de las obras elegidas se leen igual en cada respuesta); sin copia, no hay catálogo. Un recorte emite una alerta técnica. La copia vive en
/// <see cref="EstadoDelCatalogoCompacto"/> (singleton); esta clase es por solicitud, como el contrato del Catálogo que lee.
/// </summary>
internal sealed class CatalogoCompactoDelAsistente(
    IObrasParaElAsistente obras,
    IReloj reloj,
    IPublicadorDeAlertasTecnicas alertas,
    OpcionesDelAsistente opciones,
    EstadoDelCatalogoCompacto estado)
{
    /// <summary>El catálogo vigente, o <see langword="null"/> si nunca se pudo leer.</summary>
    public async Task<CatalogoCompacto?> Obtener(CancellationToken cancelacion)
    {
        var copia = Volatile.Read(ref estado.Actual);
        if (copia is not null && reloj.Ahora - copia.LeidaEn < opciones.RefrescoDelCatalogo)
        {
            return copia.Catalogo;
        }

        // Con una copia vieja, quien no consigue el turno de refresco sigue con ella; sin copia, espera.
        if (copia is not null && !await estado.Refresco.WaitAsync(0, cancelacion).ConfigureAwait(false))
        {
            return copia.Catalogo;
        }

        if (copia is null)
        {
            await estado.Refresco.WaitAsync(cancelacion).ConfigureAwait(false);
        }

        try
        {
            var actual = Volatile.Read(ref estado.Actual);
            if (actual is not null && reloj.Ahora - actual.LeidaEn < opciones.RefrescoDelCatalogo)
            {
                return actual.Catalogo;
            }

            var nueva = await Leer(cancelacion).ConfigureAwait(false);
            if (nueva is null)
            {
                return actual?.Catalogo;
            }

            Volatile.Write(ref estado.Actual, nueva);
            return nueva.Catalogo;
        }
        finally
        {
            estado.Refresco.Release();
        }
    }

    private async Task<EstadoDelCatalogoCompacto.Copia?> Leer(CancellationToken cancelacion)
    {
        Resultado<IReadOnlyList<ObraParaElAsistente>> leidas;
        try
        {
            leidas = await obras.ListarOfrecidas(cancelacion).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }

        if (!leidas.EsExito)
        {
            return null;
        }

        var compactas = leidas.Valor.Select(o => new ObraCompacta(o.ObraId, o.Titulo, o.Autor, o.Categoria, o.Descripcion ?? string.Empty)).ToList();
        var catalogo = CatalogoCompacto.Crear(compactas, InstruccionesDelAsistente.NuevoDelimitador(InstruccionesDelAsistente.PrefijoDeDatos));
        if (catalogo.Recortado)
        {
            try
            {
                await alertas.Publicar(new AlertaTecnica(MotivosDeAlertaDelAsistente.CatalogoRecortado, reloj.Ahora), cancelacion).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Una alerta que no se publica no impide responder.
            }
        }

        return new EstadoDelCatalogoCompacto.Copia(catalogo, reloj.Ahora);
    }
}

/// <summary>La copia compartida del catálogo compacto y el turno de su refresco (un singleton).</summary>
internal sealed class EstadoDelCatalogoCompacto
{
    public SemaphoreSlim Refresco { get; } = new(1, 1);

    public Copia? Actual;

    internal sealed record Copia(CatalogoCompacto Catalogo, DateTimeOffset LeidaEn);
}
