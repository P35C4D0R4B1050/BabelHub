// Genera el prototipo v3 estático: pantallas/, index.html, componentes.html e img/ (logotipo, icono del sitio, iconos y portadas).
// Uso: node prototype/ui-v3/fuente/construir.mjs   (sin dependencias). Después, construir.sh compila la hoja de estilos.
import { writeFileSync, readFileSync, mkdirSync, readdirSync, rmSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { libros } from './datos.mjs';
import { portadaSvg } from './portadas.mjs';
import { ICONOS, MARCA_TRAZOS } from './base.mjs';
import { ENTRADAS, indice, componentes } from './pantallas.mjs';

const RAIZ = join(dirname(fileURLToPath(import.meta.url)), '..');
const escribir = (ruta, texto) => { mkdirSync(dirname(join(RAIZ, ruta)), { recursive: true }); writeFileSync(join(RAIZ, ruta), texto); };

// Portadas
for (const l of libros) escribir(`img/portadas/${l.id}.svg`, portadaSvg(l));

// Iconos sueltos con currentColor (los nombres de la aplicación y los nuevos)
for (const [nombre, d] of Object.entries(ICONOS)) {
  escribir(`img/iconos/${nombre}.svg`, `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d="${d}"/></svg>\n`);
}

// Logotipo: símbolo con currentColor y versiones con nombre (claro y oscuro) que llevan la fuente incrustada (OFL-1.1)
const fuente = readFileSync(join(RAIZ, 'fuentes/dm-serif-display-latin-400-normal.woff2')).toString('base64');
const conNombre = (tinta) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 300 64" width="600" height="128">
<style>@font-face{font-family:"BH Serif";src:url(data:font/woff2;base64,${fuente}) format("woff2")}text{font-family:"BH Serif",Georgia,serif}</style>
<g fill="${tinta}">${MARCA_TRAZOS.replace('stroke="currentColor"', `stroke="${tinta}"`)}<text x="70" y="50" font-size="46" stroke="${tinta}" stroke-width="1.6" paint-order="stroke" letter-spacing="-0.5">BabelHub</text></g>
</svg>
`;
escribir('img/logo.svg', `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64" fill="currentColor">${MARCA_TRAZOS}</svg>\n`);
escribir('img/logo-claro.svg', conNombre('#172554'));
escribir('img/logo-oscuro.svg', conNombre('#F5EBD8'));
escribir('img/favicon.svg', `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">
<rect width="64" height="64" rx="12" fill="#F5EBD8"/>
<g fill="#172554" transform="translate(3.2 3.2) scale(.9)">${MARCA_TRAZOS.replace('stroke="currentColor"', 'stroke="#172554"')}</g>
</svg>
`);
// Nota: logo-claro.svg y logo-oscuro.svg llevan la fuente en un <style>: son para documentos y redes, no para páginas con la CSP de la aplicación.

// Pantallas
const dir = join(RAIZ, 'pantallas');
mkdirSync(dir, { recursive: true });
for (const f of readdirSync(dir)) if (f.endsWith('.html')) rmSync(join(dir, f));
for (const [, id, , , fn] of ENTRADAS) escribir(`pantallas/${id}.html`, fn());
escribir('index.html', indice());
escribir('componentes.html', componentes());
console.log(`Prototipo v3: ${ENTRADAS.length} pantallas, ${libros.length} portadas, ${Object.keys(ICONOS).length} iconos.`);
