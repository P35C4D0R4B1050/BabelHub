using BabelHub.Ecommerce.Application.Catalogo;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Web;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>
/// <see cref="ISugerenciasDeBusqueda"/> (<c>web-busqueda-en-listas</c> T08; plan §4). Orden fijo: el cupo propio (BUS-22), que cuenta también una petición que luego se rechaza; la lista; el acceso, que comprueba su dueño (BUS-19); la forma de lo
/// escrito, y los candidatos de los tipos que esa lista busca (BUS-08): lo del dueño (números o títulos propios), los títulos, autores e ISBN del catálogo y las sucursales de la lista pública. Si algo necesario no responde no hay sugerencias
/// parciales (BUS-10). Nunca datos de personas.
/// </summary>
internal sealed class SugerenciasDeLaBusqueda(
    IActorActual actores,
    IControlDeLimites limites,
    IEnumerable<IProveedorDeSugerencias> duenos,
    ISugerenciasDelCatalogo? catalogo = null,
    IClienteDelInventario? inventario = null) : ISugerenciasDeBusqueda
{
    /// <summary>Las listas cuyos títulos son los de una biblioteca y los da su dueño: el catálogo no suma los suyos.</summary>
    private static readonly string[] ConTitulosDelDueno = [ClavesDeListas.MiBiblioteca, ClavesDeListas.BibliotecaDeUnCliente];

    public async Task<Resultado<IReadOnlyList<Sugerencia>>> Sugerir(ConsultaDeSugerencias consulta, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        if (await Cupo(cancelacion).ConfigureAwait(false) is { } sinCupo)
        {
            return Fallo(sinCupo);
        }

        if (ListaBuscable.De(consulta.Lista) is not { CamposSugeridos.Count: > 0 } lista)
        {
            return Fallo(RechazosDeBusqueda.Campo("lista", ConstructorDeValidacion.FormatoInvalido));
        }

        var propios = duenos.Where(d => d.Listas.Contains(lista.Clave)).ToList();
        if (propios.Count != 1)
        {
            // Sin su dueño nadie ha comprobado el acceso: falla cerrada.
            return Fallo(RechazosDeBusqueda.ServicioNoDisponible());
        }

        var lectura = TextoBuscado.Leer(consulta.Texto);
        var suyas = await propios[0].Sugerir(
            new PeticionDeSugerencias(lista.Clave, lectura.Texto?.Valor ?? string.Empty, consulta.SucursalDeLaPantalla, consulta.CuentaDeLaPantalla), cancelacion).ConfigureAwait(false);
        if (!suyas.EsExito)
        {
            return Fallo(suyas.Error!);
        }

        if (lectura.DemasiadoLargo)
        {
            return Fallo(RechazosDeBusqueda.Campo("texto", ConstructorDeValidacion.DemasiadoLargo));
        }

        if (lectura.Texto is not { AdmiteSugerencias: true } texto)
        {
            return Fallo(RechazosDeBusqueda.Campo("texto", ConstructorDeValidacion.DemasiadoCorto));
        }

        var tipos = lista.CamposSugeridos.Select(Tipo).ToList();
        var candidatas = suyas.Valor.Where(s => tipos.Contains(s.Tipo)).ToList();

        var delCatalogo = tipos
            .Where(t => t is TipoDeSugerencia.Titulo or TipoDeSugerencia.Autor or TipoDeSugerencia.Isbn)
            .Where(t => t != TipoDeSugerencia.Titulo || !ConTitulosDelDueno.Contains(lista.Clave))
            .ToList();
        if (delCatalogo.Count > 0)
        {
            var encontradas = catalogo is null
                ? null
                : await catalogo.Sugerir(new PeticionDeSugerenciasDelCatalogo(texto.Valor, delCatalogo, lista.Clave == ClavesDeListas.CatalogoDeLaTienda), cancelacion).ConfigureAwait(false);
            if (encontradas is not { EsExito: true })
            {
                return Fallo(RechazosDeBusqueda.ServicioNoDisponible());
            }

            candidatas.AddRange(encontradas.Valor.Where(s => delCatalogo.Contains(s.Tipo)));
        }

        if (tipos.Contains(TipoDeSugerencia.Sucursal))
        {
            var red = inventario is null ? null : await inventario.ListarSucursales(cancelacion).ConfigureAwait(false);
            if (red is not { Exitosa: true })
            {
                return Fallo(RechazosDeBusqueda.ServicioNoDisponible());
            }

            candidatas.AddRange(red.Valor.Where(s => texto.SeEncuentraEn(s.Nombre)).Select(s => new Sugerencia(TipoDeSugerencia.Sucursal, s.Nombre)));
        }

        return Resultado<IReadOnlyList<Sugerencia>>.Exito(OrdenDeSugerencias.Ordenar(
            candidatas,
            s => TextoBuscado.Comparar(s.Texto),
            s => texto.EsComienzoDeTexto(s.Texto) || texto.EsComienzoDeIsbn(s.Texto) || texto.EsComienzoDeNumero(s.Texto)));

        static Resultado<IReadOnlyList<Sugerencia>> Fallo(ErrorDeAplicacion error) => Resultado<IReadOnlyList<Sugerencia>>.Fallo(error);
    }

    /// <summary>20 por minuto: de la persona con sesión o, sin ella, del origen (BUS-22). El rechazo deja su evento por la política.</summary>
    private async Task<ErrorDeAplicacion?> Cupo(CancellationToken cancelacion)
    {
        var resultado = actores.Actual is { Tipo: TipoDeActor.Usuario, UsuarioId: { } usuario }
            ? await limites.Reservar(PoliticasDeLimite.SugerenciasPorUsuario, usuario.ToString("D"), cancelacion: cancelacion).ConfigureAwait(false)
            : await limites.Reservar(PoliticasDeLimite.SugerenciasPorOrigen, cancelacion: cancelacion).ConfigureAwait(false);
        return resultado.Estado switch
        {
            EstadoDeLimite.Permitido => null,
            EstadoDeLimite.Excedido => RechazosDeBusqueda.LimiteExcedido(Math.Max(1, resultado.EsperaEnSegundos ?? 1)),
            _ => RechazosDeBusqueda.ServicioNoDisponible(),
        };
    }

    private static TipoDeSugerencia Tipo(CampoDeBusqueda campo) => campo switch
    {
        CampoDeBusqueda.Titulo => TipoDeSugerencia.Titulo,
        CampoDeBusqueda.Autor => TipoDeSugerencia.Autor,
        CampoDeBusqueda.Isbn => TipoDeSugerencia.Isbn,
        CampoDeBusqueda.Sucursal => TipoDeSugerencia.Sucursal,
        CampoDeBusqueda.NumeroDePedido => TipoDeSugerencia.NumeroDePedido,
        CampoDeBusqueda.NumeroDeTraslado => TipoDeSugerencia.NumeroDeTraslado,
        CampoDeBusqueda.NumeroDeDevolucion => TipoDeSugerencia.NumeroDeDevolucion,
        _ => throw new ArgumentOutOfRangeException(nameof(campo), "El campo no tiene sugerencias."),
    };
}
