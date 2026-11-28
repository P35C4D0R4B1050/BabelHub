// Genera el catálogo FICTICIO de la medición de la portada (`web-muestrario-de-portada` T05): N obras, cada una con una portada JPEG propia (la dibuja Chromium) y el SQL que las inserta.
// Una de cada tres obras es solo digital, otra tiene impresa y digital, y otra es solo impresa. Lo usa `sembrar-portada.sh`; no se ejecuta contra datos reales.
// Uso: node tests/e2e/entorno/sembrar-portada.mjs <carpeta de salida> [obras]
import { createHash } from 'node:crypto';
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { chromium } from '@playwright/test';

const [salida, cuantas = '200'] = process.argv.slice(2);
if (!salida) {
  console.error('uso: node sembrar-portada.mjs <carpeta de salida> [obras]');
  process.exit(2);
}

const CATEGORIAS = ['Narrativa', 'Poesía', 'Ensayo', 'Historia', 'Educación', 'Infantil'];
const hex = (texto) => createHash('sha256').update(texto).digest('hex');
const uuid = (texto) => hex(texto).replace(/^(.{8})(.{4})(.{4})(.{4})(.{12}).*$/, '$1-$2-$3-$4-$5');
const isbn = (n) => {
  const base = `978612${String(n).padStart(6, '0')}`;
  const suma = [...base].reduce((total, c, i) => total + Number(c) * (i % 2 === 0 ? 1 : 3), 0);
  return base + String((10 - (suma % 10)) % 10);
};

mkdirSync(join(salida, 'portadas'), { recursive: true });
const navegador = await chromium.launch();
const pagina = await navegador.newPage({ viewport: { width: 400, height: 600 } });
const sql = ['BEGIN;', 'TRUNCATE catalogo.ingresos_solicitados, catalogo.archivos_pendientes, catalogo.archivos_digitales, catalogo.licencias, catalogo.ediciones, catalogo.obras CASCADE;'];

for (let n = 1; n <= Number(cuantas); n++) {
  const titulo = `Libro de prueba ${String(n).padStart(3, '0')}`;
  const tono = (n * 47) % 360;
  await pagina.setContent(
    `<body style="margin:0;width:400px;height:600px;display:flex;flex-direction:column;justify-content:space-between;padding:0;font-family:Georgia,serif;color:#fff;background:linear-gradient(${tono}deg,hsl(${tono},55%,28%),hsl(${(tono + 70) % 360},60%,45%))">` +
      `<h1 style="margin:48px 36px;font-size:44px">${titulo}</h1><svg width="400" height="260" viewBox="0 0 400 260">${Array.from({ length: 40 }, (_, i) => `<circle cx="${(i * 73 + n * 11) % 400}" cy="${(i * 37 + n * 7) % 260}" r="${8 + ((i * n) % 30)}" fill="hsl(${(tono + i * 9) % 360},65%,60%)" opacity="0.55"/>`).join('')}</svg><p style="margin:24px 36px;font-size:22px">Autora Ficticia ${n % 17}</p></body>`,
  );
  const imagen = await pagina.screenshot({ type: 'jpeg', quality: 80 });
  const clave = hex(`portada-${n}`).slice(0, 32);
  writeFileSync(join(salida, 'portadas', clave), imagen);
  const huella = createHash('sha256').update(imagen).digest('hex');
  const obra = uuid(`obra-${n}`);
  sql.push(
    `INSERT INTO catalogo.obras (id, titulo, autor, editorial, categoria, portada_clave, portada_huella, portada_tipo, estado, version, creada_en) VALUES ('${obra}', '${titulo}', 'Autora Ficticia ${n % 17}', 'Ediciones de Prueba', '${CATEGORIAS[n % CATEGORIAS.length]}', '${clave}', decode('${huella}', 'hex'), 'jpeg', 'activa', 1, now() - interval '${n} minutes');`,
  );
  if (n % 3 !== 0) {
    sql.push(`INSERT INTO catalogo.ediciones (id, obra_id, tipo, isbn13, isbn_ingresado, precio, estado) VALUES ('${uuid(`impresa-${n}`)}', '${obra}', 'impresa', '${isbn(n)}', '${isbn(n)}', ${20 + (n % 60)}.90, 'activa');`);
  }
  if (n % 3 !== 2) {
    const edicion = uuid(`digital-${n}`);
    sql.push(
      `INSERT INTO catalogo.ediciones (id, obra_id, tipo, isbn13, isbn_ingresado, precio, estado) VALUES ('${edicion}', '${obra}', 'digital', '${isbn(n + 500000)}', '${isbn(n + 500000)}', ${9 + (n % 30)}.90, 'activa');`,
      `INSERT INTO catalogo.licencias (edicion_id, tipo, titular, territorios, vigente_hasta, formato) VALUES ('${edicion}', 'dominio_publico', 'Titular de prueba', ARRAY['PE'], NULL, 'epub');`,
      `INSERT INTO catalogo.archivos_digitales (edicion_id, clave_en_almacen, tipo_detectado, tamano, huella_sha256, subido_en, subido_por) VALUES ('${edicion}', '${hex(`libro-${n}`).slice(0, 32)}', 'epub', 1024, decode('${hex(`libro-${n}`)}', 'hex'), now(), '00000000-0000-0000-0000-000000000000');`,
    );
  }
}

sql.push('COMMIT;', '');
writeFileSync(join(salida, 'catalogo.sql'), sql.join('\n'));
await navegador.close();
console.log(`${cuantas} obras ficticias con su portada en ${salida}`);
