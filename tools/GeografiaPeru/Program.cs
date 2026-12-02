using BabelHub.Tools.GeografiaPeru;

// Uso: GeografiaPeru <carpeta-con-los-3-csv-de-ubigeo> <codigos-postales.csv> <salida.json> <fecha-de-la-fuente>
// Genera el catálogo geográfico incrustado en el E-commerce. No se ejecuta en producción.
if (args.Length != 4)
{
    Console.Error.WriteLine("Uso: GeografiaPeru <carpeta-con-los-3-csv-de-ubigeo> <codigos-postales.csv> <salida.json> <fecha-de-la-fuente>");
    return 2;
}

var archivos = new[] { "1_ubigeo_departamentos.csv", "2_ubigeo_provincias.csv", "3_ubigeo_distritos.csv" }.Select(n => Path.Combine(args[0], n)).Append(args[1]).ToArray();
var huellas = archivos.ToDictionary(a => Path.GetFileName(a), a => ConstructorDelCatalogo.Huella(File.ReadAllBytes(a)));
var textos = archivos.Select(File.ReadAllText).ToArray();

var catalogo = ConstructorDelCatalogo.Construir(textos[0], textos[1], textos[2], textos[3]);
File.WriteAllText(args[2], ConstructorDelCatalogo.ComoJson(catalogo, huellas, args[3]), new System.Text.UTF8Encoding(false));
var i = catalogo.Informe;
Console.WriteLine($"Regiones {i.Regiones}, provincias {i.Provincias}, distritos {i.Distritos} (sin código {i.DistritosSinCodigo}, con varios {i.DistritosConVarios}); nombres que no coinciden {i.NombresQueNoCoinciden}; códigos de distritos desconocidos {i.CodigosDeDistritosDesconocidos}.");
return 0;
