namespace BabelHub.Ecommerce.Api.Web;

/// <summary>
/// Una respuesta que no se guarda en caché, no se indexa y no envía su dirección a terceros: los documentos completos y la verificación de un comprobante (<c>ecommerce-comprobantes</c> CPB-17). Las cabeceras las escribe
/// <see cref="CabecerasDeSeguridadMiddleware"/>, que es quien tiene la última palabra.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class SinCacheNiReferenciaAttribute : Attribute;
