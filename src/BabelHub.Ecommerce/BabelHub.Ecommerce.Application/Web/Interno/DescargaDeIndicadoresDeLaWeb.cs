using System.Globalization;
using BabelHub.Ecommerce.Application.Auditoria;
using BabelHub.Ecommerce.Application.Pedidos;
using BabelHub.Ecommerce.Application.Plataforma;
using BabelHub.Ecommerce.Domain.Web;

namespace BabelHub.Ecommerce.Application.Web.Interno;

/// <summary>
/// La descarga de un grupo (<c>ecommerce-indicadores</c> KPI-14 a KPI-18): mismo permiso, periodo y reglas que la pantalla, calculado al descargar. Solo si hay cifras se arma el archivo, <b>se registra en la auditoría y recién entonces se
/// entrega</b>: sin registro no hay archivo, y un grupo no disponible no deja registro. El archivo y el registro no llevan datos personales.
/// </summary>
internal sealed partial class IndicadoresDeLaWeb
{
    /// <summary>La clave del error de un límite cuyo detalle trae la espera en segundos.</summary>
    internal const string CampoDeEspera = "esperaEnSegundos";

    /// <summary>Lo que un grupo aporta a su archivo.</summary>
    private sealed record ContenidoDelArchivo(IReadOnlyList<string> Columnas, IReadOnlyList<IReadOnlyList<CeldaDeArchivo>> Filas);

    public async Task<Resultado<ArchivoDeIndicadores>> Descargar(DescargaDeIndicadores descarga, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(descarga);
        using var pagina = PlazoDeLaPagina(cancelacion);
        var preparado = await Preparar(descarga.SucursalDeLaPantalla, descarga.Sucursal, descarga.Periodo, pagina.Token, cancelacion).ConfigureAwait(false);
        if (!preparado.EsExito)
        {
            return Resultado<ArchivoDeIndicadores>.Fallo(preparado.Error!);
        }

        var (ambito, esAdministracion) = preparado.Valor;
        Func<IndicadoresDeLaWeb, CancellationToken, Task<ContenidoDelArchivo>>? calculo = descarga.Grupo switch
        {
            GruposDeCifras.Ventas => async (c, t) => DeVentas(ambito, await c.Ventas(ambito, t).ConfigureAwait(false)),
            GruposDeCifras.Pedidos => async (c, t) => DePedidos(await c.PedidosPorEstado(ambito, t).ConfigureAwait(false)),
            GruposDeCifras.Titulos => async (c, t) => DeTitulos(await c.Titulos(ambito, t).ConfigureAwait(false)),
            GruposDeCifras.Stock => async (c, t) => DeStock(await c.Stock(ambito, t).ConfigureAwait(false)),
            GruposDeCifras.Traslados => async (c, t) => DeTraslados(await c.Traslados(ambito, t).ConfigureAwait(false)),
            GruposDeCifras.Reembolsos => async (c, t) => DeReembolsos(await c.Reembolsos(ambito, t).ConfigureAwait(false)),
            _ => null,
        };
        if (calculo is null)
        {
            return Resultado<ArchivoDeIndicadores>.Fallo(Invalido("grupo"));
        }

        var calculadoEn = reloj.Ahora;
        var leeLaBase = descarga.Grupo is not (GruposDeCifras.Stock or GruposDeCifras.Traslados);
        var grupo = await Grupo(calculo, leeLaBase, pagina.Token, cancelacion).ConfigureAwait(false);
        if (grupo.SinPermiso is not null)
        {
            return Resultado<ArchivoDeIndicadores>.Fallo(grupo.SinPermiso);
        }

        if (grupo.Bloque.Estado == EstadoDeBloque.Limitado)
        {
            var espera = grupo.Bloque.EsperaEnSegundos!.Value.ToString(CultureInfo.InvariantCulture);
            return Resultado<ArchivoDeIndicadores>.Fallo(new ErrorDeAplicacion(CategoriaDeError.Limite, "limite-excedido", [new ErrorDeCampo(CampoDeEspera, espera)]));
        }

        if (!grupo.Bloque.Disponible)
        {
            return NoDisponible();
        }

        // Sin la lista, una sucursal pedida sin cifras no se distingue de una que no existe: no hay archivo en ceros (plan §8). El stock, como en la pantalla, es el que el Inventario reconoce.
        if (SucursalSinConfirmar(ambito, esAdministracion) && descarga.Grupo != GruposDeCifras.Stock
            && await ImpedimentoSinLaLista(ambito, pagina.Token, cancelacion).ConfigureAwait(false) is { } impedimento)
        {
            return Resultado<ArchivoDeIndicadores>.Fallo(impedimento);
        }

        var contenido = grupo.Bloque.Valor;
        var grupoPedido = descarga.Grupo!;
        var archivo = new ArchivoDeIndicadores(
            ArchivoDeCifras.NombreSeguro(grupoPedido, ambito.Sucursal, ambito.Periodo.Desde, ambito.Periodo.Hasta),
            ArchivoDeCifras.Escribir(new EncabezadoDeArchivo(ambito.Periodo.Desde, ambito.Periodo.Hasta, Alcance(ambito), calculadoEn), contenido.Columnas, contenido.Filas));
        try
        {
            await auditoria.Registrar(Registro(grupoPedido, ambito), cancelacion).ConfigureAwait(false);
        }
        catch (AuditoriaNoDisponibleException)
        {
            return NoDisponible();
        }

        return Resultado<ArchivoDeIndicadores>.Exito(archivo);

        static Resultado<ArchivoDeIndicadores> NoDisponible() => Resultado<ArchivoDeIndicadores>.Fallo(SinServicio());
    }

    private static ErrorDeAplicacion SinServicio() => new(CategoriaDeError.NoDisponible, ClavesDeLaGestion.ServicioNoDisponible);

    /// <summary>La misma regla que la pantalla: sin ninguna venta, pedido ni reembolso de la sucursal pedida no se entrega ningún grupo suyo.</summary>
    private async Task<ErrorDeAplicacion?> ImpedimentoSinLaLista(AmbitoDeCalculo ambito, CancellationToken plazo, CancellationToken cancelacion)
    {
        var ventas = Grupo((c, t) => c.Ventas(ambito, t), leeLaBase: true, plazo, cancelacion);
        var pedidos = Grupo((c, t) => c.PedidosPorEstado(ambito, t), leeLaBase: true, plazo, cancelacion);
        var reembolsos = Grupo((c, t) => c.Reembolsos(ambito, t), leeLaBase: true, plazo, cancelacion);
        await Task.WhenAll(ventas, pedidos, reembolsos).ConfigureAwait(false);
        return (await ventas).SinPermiso ?? (await pedidos).SinPermiso ?? (await reembolsos).SinPermiso
            ?? (HayCifras((await ventas).Bloque, (await pedidos).Bloque, (await reembolsos).Bloque) ? null : SinServicio());
    }

    private static SolicitudDeRegistro Registro(string grupo, AmbitoDeCalculo ambito) =>
        new(AccionesAuditables.IndicadoresDescargados)
        {
            SucursalOrigen = IdentificadorDeSucursal.DesdeCodigo(ambito.Sucursal),
            Detalle = new Dictionary<string, string?>
            {
                ["grupo"] = grupo,
                ["alcance"] = ambito.Sucursal ?? "red",
                ["dias"] = ambito.Periodo.Dias.ToString(CultureInfo.InvariantCulture),
                ["desde"] = ambito.Periodo.Desde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                ["hasta"] = ambito.Periodo.Hasta.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
        };

    private static string Alcance(AmbitoDeCalculo ambito)
    {
        var alcance = ambito.Sucursal is { } codigo ? $"Sucursal {NombreYCodigo(ambito.EnPantalla(codigo))}" : "Toda la red";
        return ambito.Red is null ? alcance + " (lista de sucursales no disponible: solo por código las que tienen cifras)" : alcance;
    }

    private static string NombreYCodigo(SucursalEnPantalla sucursal) => sucursal.Nombre is { } nombre ? $"{nombre} ({sucursal.Codigo})" : sucursal.Codigo;

    private static CeldaDeArchivo T(string texto) => CeldaDeArchivo.Texto(texto);

    private static CeldaDeArchivo N(int cifra) => CeldaDeArchivo.Entero(cifra);

    private static CeldaDeArchivo S(decimal importe) => CeldaDeArchivo.Importe(importe);

    private static string Etiqueta(FilaDeCifras fila) => fila.Tipo switch
    {
        TipoDeFilaDeCifras.Sucursal => NombreYCodigo(fila.Sucursal!),
        TipoDeFilaDeCifras.Digitales => "Digitales",
        TipoDeFilaDeCifras.SinSucursal => "Sin sucursal",
        TipoDeFilaDeCifras.Envio => "Envío",
        _ => "Sin pedido",
    };

    private static string Formato(FormatoDeCifras formato) => formato == FormatoDeCifras.Digital ? "Digital" : "Impreso";

    private static ContenidoDelArchivo DeVentas(AmbitoDeCalculo ambito, VentasEnPantalla ventas)
    {
        List<IReadOnlyList<CeldaDeArchivo>> filas = [.. ventas.Filas.Select(f => (IReadOnlyList<CeldaDeArchivo>)[T(Etiqueta(f.Fila)), T(Formato(f.Formato)), N(f.Unidades), S(f.Importe)])];
        filas.Add([T("Total"), T(ambito.Sucursal is null ? "Todos" : "Impreso"), N(ventas.Unidades), S(ventas.Importe)]);
        filas.AddRange(ventas.PorFormato.Select(f => (IReadOnlyList<CeldaDeArchivo>)[T("Total por formato"), T(Formato(f.Formato)), N(f.Unidades), S(f.Importe)]));
        if (ventas.Envio is { } envio)
        {
            filas.Add([T("Costo de envío (aparte de las ventas)"), T(string.Empty), CeldaDeArchivo.Vacia, S(envio)]);
        }

        return new ContenidoDelArchivo(["Sucursal o fila", "Formato", "Unidades vendidas (sin descontar devoluciones)", "Importe (S/)"], filas);
    }

    private static ContenidoDelArchivo DePedidos(PedidosPorEstadoEnPantalla pedidos)
    {
        List<IReadOnlyList<CeldaDeArchivo>> filas = [.. pedidos.Estados.Select(e => (IReadOnlyList<CeldaDeArchivo>)[T(Estado(e.Estado)), N(e.Pedidos)])];
        filas.Add([T("Total"), N(pedidos.Total)]);
        return new ContenidoDelArchivo(["Estado", "Pedidos"], filas);
    }

    private static ContenidoDelArchivo DeTitulos(TitulosMasVendidosEnPantalla titulos) =>
        new(
            ["Puesto", "Título", "Unidades vendidas (sin descontar devoluciones)", "Importe (S/)"],
            [.. titulos.Titulos.Select(t => (IReadOnlyList<CeldaDeArchivo>)[N(t.Puesto), T(t.Titulo), N(t.Unidades), S(t.Importe)])]);

    private static ContenidoDelArchivo DeStock(StockEnCifras stock)
    {
        List<IReadOnlyList<CeldaDeArchivo>> filas = [.. stock.Sucursales.Select(s => (IReadOnlyList<CeldaDeArchivo>)[T(NombreYCodigo(s.Sucursal)), N(s.Stock.Fisico), N(s.Stock.Reservado), N(s.Stock.Vendible)])];
        filas.Add([T("Total"), N(stock.Total.Fisico), N(stock.Total.Reservado), N(stock.Total.Vendible)]);
        // El stock es el actual: no depende del periodo y una sucursal sin existencias es un dato, no una ausencia.
        return new ContenidoDelArchivo(["Sucursal (stock actual, no depende del periodo)", "Físico", "Reservado", "Vendible"], filas);
    }

    private static ContenidoDelArchivo DeTraslados(TrasladosEnCifras traslados) =>
        new(
            ["Sucursal", "Estado", "Como origen", "Como destino"],
            [.. traslados.PorSucursal.Select(t => (IReadOnlyList<CeldaDeArchivo>)[T(NombreYCodigo(t.Sucursal)), T(Estado(t.Estado)), N(t.ComoOrigen), N(t.ComoDestino)])]);

    private static ContenidoDelArchivo DeReembolsos(ReembolsosEnCifras reembolsos)
    {
        List<IReadOnlyList<CeldaDeArchivo>> filas = [.. reembolsos.Filas.Select(f => (IReadOnlyList<CeldaDeArchivo>)[T(Etiqueta(f.Fila)), N(f.Reembolsos), S(f.Importe)])];
        filas.Add([T(reembolsos.FilasPuedenRepetir ? "Total (cada reembolso una vez; los conteos por fila pueden repetirlo)" : "Total"), N(reembolsos.Total), S(reembolsos.Importe)]);
        return new ContenidoDelArchivo(["Sucursal o fila", "Reembolsos", "Importe (S/)"], filas);
    }

    private static string Estado(EstadoVisibleDelPedido estado) => estado switch
    {
        EstadoVisibleDelPedido.EnTransito => "En tránsito",
        EstadoVisibleDelPedido.Recibido => "Recibido en la sucursal",
        EstadoVisibleDelPedido.EnPreparacion => "En preparación",
        EstadoVisibleDelPedido.ListoParaRecojo => "Listo para recojo",
        EstadoVisibleDelPedido.NoRecogido => "No recogido",
        _ => estado.ToString(),
    };

    private static string Estado(EstadoDeTrasladoDeGestion estado) => estado == EstadoDeTrasladoDeGestion.EnTransito ? "En tránsito" : estado.ToString();
}
