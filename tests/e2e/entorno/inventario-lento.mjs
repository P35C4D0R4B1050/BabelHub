// Un Inventario que responde tarde (`web-muestrario-de-portada` T05, AC-MUE-12): contesta 503 a todo pasados DEMORA_MS, más de lo que la portada espera. Solo para medir en local.
// Uso: PUERTO=8092 DEMORA_MS=5000 node tests/e2e/entorno/inventario-lento.mjs
import { createServer } from 'node:http';

const puerto = Number(process.env.PUERTO ?? 8082);
const demora = Number(process.env.DEMORA_MS ?? 5000);

createServer((solicitud, respuesta) => {
  solicitud.resume();
  setTimeout(() => {
    respuesta.writeHead(503, { 'Content-Type': 'application/problem+json' });
    respuesta.end('{"code":"INV-SERVICIO-NO-DISPONIBLE","status":503}');
  }, demora);
}).listen(puerto, '127.0.0.1', () => console.log(`inventario lento (${demora} ms) en http://127.0.0.1:${puerto}`));
