// Un borde local que comprime con gzip el texto (HTML, CSS, JavaScript, SVG y JSON), como el que el diseño pone delante de la aplicación (docs/06-experiencia-de-usuario/07-rendimiento-y-movil.md §
// «Compresión»), y reenvía el resto sin tocarlo. Solo para medir en local con el host por HTTP.
// Uso: PUERTO=8091 DESTINO=8090 node tests/e2e/entorno/borde-con-compresion.mjs   (el host debe permitir «localhost:<PUERTO>» en BABELHUB__Web__HostsPermitidos)
import { createServer, request } from 'node:http';
import { createGzip } from 'node:zlib';

const puerto = Number(process.env.PUERTO ?? 8091);
const destino = Number(process.env.DESTINO ?? 8080);
const COMPRIMIBLE = /^(text\/|application\/(javascript|json|problem\+json)|image\/svg\+xml)/;

createServer((entrada, salida) => {
  const reenvio = request({ host: 'localhost', port: destino, path: entrada.url, method: entrada.method, headers: entrada.headers }, (respuesta) => {
    const comprimir = COMPRIMIBLE.test(respuesta.headers['content-type'] ?? '') && !respuesta.headers['content-encoding'] && /\bgzip\b/.test(entrada.headers['accept-encoding'] ?? '');
    const cabeceras = { ...respuesta.headers };
    if (comprimir) {
      delete cabeceras['content-length'];
      cabeceras['content-encoding'] = 'gzip';
      cabeceras.vary = 'Accept-Encoding';
    }
    salida.writeHead(respuesta.statusCode ?? 502, cabeceras);
    (comprimir ? respuesta.pipe(createGzip({ level: 5 })) : respuesta).pipe(salida);
  });
  reenvio.on('error', () => {
    salida.writeHead(502);
    salida.end();
  });
  entrada.pipe(reenvio);
}).listen(puerto, () => console.log(`borde con compresión en http://localhost:${puerto} -> ${destino}`));
