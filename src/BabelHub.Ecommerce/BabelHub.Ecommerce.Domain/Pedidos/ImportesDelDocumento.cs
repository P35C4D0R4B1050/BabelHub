namespace BabelHub.Ecommerce.Domain.Pedidos;

/// <summary>
/// Los importes de un documento (CPB-08, DD-190): el total es la suma de sus filas (líneas y envíos), el IGV es S/ 0,00 en todo documento —no se calcula ni se desglosa en ningún concepto— y el subtotal es exactamente el total.
/// </summary>
public sealed record ImportesDelDocumento
{
    private ImportesDelDocumento(decimal total) => Total = total;

    public decimal Subtotal => Total;

    public decimal Igv => 0m;

    public decimal Total { get; }

    public string TotalEnLetras => ImporteEnLetras.EnSoles(Total);

    public static ImportesDelDocumento DeFilas(IReadOnlyCollection<decimal> importesDeLasFilas)
    {
        ArgumentNullException.ThrowIfNull(importesDeLasFilas);
        if (importesDeLasFilas.Count == 0 || importesDeLasFilas.Any(i => i < 0 || decimal.Round(i, 2) != i))
        {
            throw new ArgumentException("Un documento tiene al menos una fila y cada importe es de cero o más, con a lo sumo dos decimales.", nameof(importesDeLasFilas));
        }

        return new ImportesDelDocumento(importesDeLasFilas.Sum());
    }
}
