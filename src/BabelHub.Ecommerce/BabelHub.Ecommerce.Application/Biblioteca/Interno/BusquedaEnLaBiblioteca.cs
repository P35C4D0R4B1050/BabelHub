using BabelHub.Ecommerce.Application.Plataforma;

namespace BabelHub.Ecommerce.Application.Biblioteca.Interno;

/// <summary>
/// La búsqueda en una biblioteca (<c>web-busqueda-en-listas</c> BUS-02, BUS-03, BUS-14): sobre <b>todos</b> los libros de la cuenta, con el título y el formato que la lista muestra, sin recortar antes de filtrar. No autoriza: quien la llama ya
/// comprobó de quién es la biblioteca.
/// </summary>
internal sealed class BuscadorEnLaBiblioteca(IRepositorioDeAccesos accesos, ProyectorDeAccesos proyector)
{
    /// <summary>Un filtro sin texto, formato ni estado es la lista sin buscar.</summary>
    public static bool Filtra(FiltroDeBiblioteca? filtro) => filtro is not null && (!string.IsNullOrWhiteSpace(filtro.Texto) || filtro.Formato is not null || filtro.Estado is not null);

    /// <summary>El texto cabe en su tope y los filtros son valores de la lista (BUS-15).</summary>
    public static bool EsValido(FiltroDeBiblioteca? filtro) =>
        filtro is null
        || (!TextoBuscado.Leer(filtro.Texto).DemasiadoLargo
            && (filtro.Formato is not { } formato || Enum.IsDefined(formato))
            && (filtro.Estado is not { } estado || Enum.IsDefined(estado)));

    public async Task<Resultado<IReadOnlyList<AccesoDeBiblioteca>>> Buscar(Guid cuentaId, FiltroDeBiblioteca filtro, CancellationToken cancelacion)
    {
        IReadOnlyList<Domain.Biblioteca.Acceso> todos;
        try
        {
            todos = await accesos.TodosDeLaCuenta(cuentaId, cancelacion).ConfigureAwait(false);
        }
        catch (BibliotecaNoDisponibleException)
        {
            return FallosDeBiblioteca.NoDisponible<IReadOnlyList<AccesoDeBiblioteca>>();
        }

        var proyectados = await proyector.Proyectar(todos, cancelacion).ConfigureAwait(false);
        if (!proyectados.EsExito)
        {
            return proyectados;
        }

        var texto = TextoBuscado.Leer(filtro.Texto).Texto;
        return Resultado<IReadOnlyList<AccesoDeBiblioteca>>.Exito(
        [
            .. proyectados.Valor.Where(a => (texto is null || texto.SeEncuentraEn(a.Titulo))
                && (filtro.Formato is null || a.Formato == filtro.Formato)
                && (filtro.Estado is null || a.Estado == filtro.Estado)),
        ]);
    }
}

/// <summary>
/// Biblioteca como dueña de listas con sugerencias (BUS-08, BUS-19, BUS-21): solo títulos de la biblioteca que la pantalla muestra. La propia exige ser cliente con los textos al día; la de un cliente es una consulta de la administración: se
/// audita como cualquier otra y falla cerrada (BIB-12, BUS-25).
/// </summary>
internal sealed class ProveedorDeSugerenciasDeBiblioteca(AutorizadorDeBiblioteca autorizador, BuscadorEnLaBiblioteca buscador, ConsultarBibliotecaDeUnCliente consulta) : IProveedorDeSugerencias
{
    private const string MiBiblioteca = "mi-biblioteca";

    private const string BibliotecaDeUnCliente = "biblioteca-de-un-cliente";

    public IReadOnlyCollection<string> Listas { get; } = [MiBiblioteca, BibliotecaDeUnCliente];

    public async Task<Resultado<IReadOnlyList<Sugerencia>>> Sugerir(PeticionDeSugerencias peticion, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(peticion);
        var texto = TextoBuscado.Leer(peticion.Texto).Texto is { AdmiteSugerencias: true } leido ? leido : null;
        if (peticion.Lista == MiBiblioteca)
        {
            var cliente = await autorizador.ExigirCliente(cancelacion).ConfigureAwait(false);
            if (!cliente.EsExito)
            {
                return FallosDeBiblioteca.Fallo<IReadOnlyList<Sugerencia>>(cliente.Error!);
            }

            if (await autorizador.ExigirTextosAlDia(cliente.Valor, cancelacion).ConfigureAwait(false) is { } pendiente)
            {
                return FallosDeBiblioteca.Fallo<IReadOnlyList<Sugerencia>>(pendiente);
            }

            return texto is null ? Ninguna() : Titulos(await buscador.Buscar(cliente.Valor, new FiltroDeBiblioteca(texto.Valor), cancelacion).ConfigureAwait(false), texto);
        }

        if (peticion.Lista != BibliotecaDeUnCliente)
        {
            return FallosDeBiblioteca.Validacion<IReadOnlyList<Sugerencia>>();
        }

        if (texto is null)
        {
            // Sin nada que leer no hay consulta que auditar, pero el acceso se comprueba igual.
            return await autorizador.ExigirAdministradorCentral(cancelacion).ConfigureAwait(false) is { } rechazo ? FallosDeBiblioteca.Fallo<IReadOnlyList<Sugerencia>>(rechazo) : Ninguna();
        }

        return Titulos(await consulta.Consultar(peticion.CuentaDeLaPantalla ?? Guid.Empty, new FiltroDeBiblioteca(texto.Valor), cancelacion).ConfigureAwait(false), texto);
    }

    private static Resultado<IReadOnlyList<Sugerencia>> Ninguna() => Resultado<IReadOnlyList<Sugerencia>>.Exito([]);

    private static Resultado<IReadOnlyList<Sugerencia>> Titulos(Resultado<IReadOnlyList<AccesoDeBiblioteca>> encontrados, TextoBuscado texto) =>
        encontrados.EsExito
            ? Resultado<IReadOnlyList<Sugerencia>>.Exito(
            [
                .. encontrados.Valor.Select(a => a.Titulo)
                    .DistinctBy(TextoBuscado.Comparar, StringComparer.Ordinal)
                    .OrderBy(t => texto.EsComienzoDeTexto(t) ? 0 : 1)
                    .ThenBy(TextoBuscado.Comparar, StringComparer.Ordinal)
                    .Take(ReglasDeBusqueda.MaximoDeSugerencias)
                    .Select(t => new Sugerencia(TipoDeSugerencia.Titulo, t)),
            ])
            : FallosDeBiblioteca.Fallo<IReadOnlyList<Sugerencia>>(encontrados.Error!);
}
