// Genera el prototipo v3 estático: pantallas/, index.html, componentes.html e img/ (logotipo, icono del sitio, iconos y portadas).
// Uso: node prototype/ui-v3/fuente/construir.mjs   (sin dependencias). Después, construir.sh compila la hoja de estilos.
import { writeFileSync, mkdirSync, readdirSync, rmSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { libros } from './datos.mjs';
import { portadaSvg } from './portadas.mjs';
import { ICONOS } from './base.mjs';
import { LOGO } from './logo-trazos.mjs';
import { ENTRADAS, indice, componentes } from './pantallas.mjs';

const RAIZ = join(dirname(fileURLToPath(import.meta.url)), '..');
const escribir = (ruta, texto) => { mkdirSync(dirname(join(RAIZ, ruta)), { recursive: true }); writeFileSync(join(RAIZ, ruta), texto); };

// Portadas
for (const l of libros) escribir(`img/portadas/${l.id}.svg`, portadaSvg(l));

// Iconos sueltos con currentColor (los nombres de la aplicación y los nuevos)
for (const [nombre, d] of Object.entries(ICONOS)) {
  escribir(`img/iconos/${nombre}.svg`, `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d="${d}"/></svg>\n`);
}

// Logotipo vectorizado de la imagen autorizada (fuente/logo-trazos.mjs): sin fuentes ni <style>, apto para la CSP
const caja = `0 0 ${LOGO.logo.ancho} ${LOGO.logo.alto}`, lado = LOGO.simbolo.lado;
const logo = (relleno, ancho = 600) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="${caja}" width="${ancho}" height="${Math.round(ancho * LOGO.logo.alto / LOGO.logo.ancho)}"><title>BabelHub</title><path fill="${relleno}" fill-rule="evenodd" d="${LOGO.logo.d}"/></svg>\n`;
escribir('img/logo.svg', logo('currentColor'));
escribir('img/logo-claro.svg', logo('#172554'));
escribir('img/logo-oscuro.svg', logo('#F5EBD8'));
escribir('img/simbolo.svg', `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${lado} ${lado}"><title>BabelHub</title><path fill="currentColor" fill-rule="evenodd" d="${LOGO.simbolo.d}"/></svg>\n`);
escribir('img/favicon.svg', `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${lado} ${lado}">
<rect width="${lado}" height="${lado}" rx="${Math.round(lado * 0.18)}" fill="#F5EBD8"/>
<path fill="#172554" fill-rule="evenodd" transform="translate(${lado * 0.06} ${lado * 0.06}) scale(.88)" d="${LOGO.simbolo.d}"/>
</svg>
`);
// Pantallas
const dir = join(RAIZ, 'pantallas');
mkdirSync(dir, { recursive: true });
for (const f of readdirSync(dir)) if (f.endsWith('.html')) rmSync(join(dir, f));
for (const [, id, , , fn] of ENTRADAS) escribir(`pantallas/${id}.html`, fn());
escribir('index.html', indice());
escribir('componentes.html', componentes());
console.log(`Prototipo v3: ${ENTRADAS.length} pantallas, ${libros.length} portadas, ${Object.keys(ICONOS).length} iconos.`);
