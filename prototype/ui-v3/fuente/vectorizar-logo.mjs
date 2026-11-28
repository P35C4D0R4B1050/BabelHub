// Vectoriza el logotipo desde la imagen autorizada (referencias/25-logotipo.webp), sin redibujarlo:
// 1) Edge sin interfaz decodifica la imagen y calcula, píxel a píxel, cuánta «tinta» tiene (0 = fondo crema, 1 = azul);
// 2) aquí se trazan los contornos con marching squares al 50 % de tinta (precisión de subpíxel por interpolación);
// 3) se simplifican con Douglas-Peucker (tolerancia 0,3 px de la imagen) y se separan símbolo y nombre.
// Resultado: fuente/logo-trazos.mjs, que usa construir.mjs.
//   node prototype/ui-v3/fuente/vectorizar-logo.mjs [--navegador <msedge.exe>]
import { spawn } from 'node:child_process';
import { readFileSync, writeFileSync, mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const RAIZ = join(dirname(fileURLToPath(import.meta.url)), '..');
const arg = (n, d) => { const i = process.argv.indexOf('--' + n); return i > 0 ? process.argv[i + 1] : d; };
const NAVEGADOR = arg('navegador', 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe');
const TOLERANCIA = 0.3;
const PUERTO = 9334;

// ---------- 1. Decodificar en el navegador ----------
const espera = (ms) => new Promise((r) => setTimeout(r, ms));
const nav = spawn(NAVEGADOR, ['--headless=new', `--remote-debugging-port=${PUERTO}`, `--user-data-dir=${mkdtempSync(join(tmpdir(), 'bh3-logo-'))}`, '--no-first-run', 'about:blank'], { stdio: 'ignore' });
let objetivo;
for (let i = 0; i < 50 && !objetivo; i++) {
  await espera(200);
  try { objetivo = (await (await fetch(`http://127.0.0.1:${PUERTO}/json/list`)).json()).find((t) => t.type === 'page'); } catch { /* aún no */ }
}
const ws = new WebSocket(objetivo.webSocketDebuggerUrl);
await new Promise((r) => ws.addEventListener('open', r));
let n = 0; const pendientes = new Map();
ws.addEventListener('message', (e) => { const m = JSON.parse(e.data); if (m.id && pendientes.has(m.id)) { pendientes.get(m.id)(m); pendientes.delete(m.id); } });
const cdp = (method, params = {}) => new Promise((r) => { const id = ++n; pendientes.set(id, r); ws.send(JSON.stringify({ id, method, params })); });

const datos = 'data:image/webp;base64,' + readFileSync(join(RAIZ, 'referencias/25-logotipo.webp')).toString('base64');
const r = await cdp('Runtime.evaluate', { awaitPromise: true, returnByValue: true, expression: `(async () => {
  const img = new Image(); img.src = ${JSON.stringify(datos)}; await img.decode();
  const c = document.createElement('canvas'); c.width = img.naturalWidth; c.height = img.naturalHeight;
  const x = c.getContext('2d'); x.drawImage(img, 0, 0);
  const p = x.getImageData(0, 0, c.width, c.height).data;
  // Fondo: mediana de las esquinas; tinta: promedio de los píxeles más oscuros
  const lum = (i) => p[i] * 0.299 + p[i + 1] * 0.587 + p[i + 2] * 0.114;
  const total = c.width * c.height;
  const ls = new Float32Array(total); for (let i = 0; i < total; i++) ls[i] = lum(i * 4);
  const orden = Float32Array.from(ls).sort();
  const umbralTinta = orden[Math.floor(total * 0.05)];
  let tr = 0, tg = 0, tb = 0, tn = 0, fr = 0, fg = 0, fb = 0, fn = 0;
  const umbralFondo = orden[Math.floor(total * 0.6)];
  for (let i = 0; i < total; i++) {
    if (ls[i] <= umbralTinta) { tr += p[i*4]; tg += p[i*4+1]; tb += p[i*4+2]; tn++; }
    else if (ls[i] >= umbralFondo) { fr += p[i*4]; fg += p[i*4+1]; fb += p[i*4+2]; fn++; }
  }
  const T = [tr / tn, tg / tn, tb / tn], F = [fr / fn, fg / fn, fb / fn];
  const d = [T[0] - F[0], T[1] - F[1], T[2] - F[2]]; const dd = d[0] * d[0] + d[1] * d[1] + d[2] * d[2];
  const cob = new Uint8Array(total);
  for (let i = 0; i < total; i++) {
    const t = ((p[i*4] - F[0]) * d[0] + (p[i*4+1] - F[1]) * d[1] + (p[i*4+2] - F[2]) * d[2]) / dd;
    cob[i] = Math.max(0, Math.min(255, Math.round(t * 255)));
  }
  let s = ''; for (let i = 0; i < total; i += 8192) s += String.fromCharCode.apply(null, cob.subarray(i, i + 8192));
  return { w: c.width, h: c.height, tinta: T.map(Math.round), fondo: F.map(Math.round), cob: btoa(s) };
})()` });
ws.close(); nav.kill();
const { w, h, tinta, fondo, cob: cob64 } = r.result.result.value;
const cob = Buffer.from(cob64, 'base64');
console.log(`Imagen ${w}×${h}; tinta rgb(${tinta}), fondo rgb(${fondo})`);

// ---------- 2. Marching squares al nivel 0,5 ----------
const NIVEL = 127.5;
const W = w + 2, H = h + 2; // con un borde de fondo para que todo contorno se cierre
const v = (x, y) => (x <= 0 || y <= 0 || x >= W - 1 || y >= H - 1 ? 0 : cob[(y - 1) * w + (x - 1)]);
const segs = []; // [claveA, puntoA, claveB, puntoB]
const ph = (x, y) => { const a = v(x, y), b = v(x + 1, y); return [x + (NIVEL - a) / (b - a), y]; };
const pv = (x, y) => { const a = v(x, y), b = v(x, y + 1); return [x, y + (NIVEL - a) / (b - a)]; };
for (let y = 0; y < H - 1; y++) {
  for (let x = 0; x < W - 1; x++) {
    const a = v(x, y) > NIVEL, b = v(x + 1, y) > NIVEL, c = v(x + 1, y + 1) > NIVEL, d = v(x, y + 1) > NIVEL;
    const caso = (a ? 8 : 0) | (b ? 4 : 0) | (c ? 2 : 0) | (d ? 1 : 0);
    if (caso === 0 || caso === 15) continue;
    const T = ['h', x, y], R = ['v', x + 1, y], B = ['h', x, y + 1], L = ['v', x, y];
    const P = (e) => (e[0] === 'h' ? ph(e[1], e[2]) : pv(e[1], e[2]));
    const k = (e) => e.join(',');
    const agregar = (e1, e2) => segs.push([k(e1), P(e1), k(e2), P(e2)]);
    const centro = (v(x, y) + v(x + 1, y) + v(x + 1, y + 1) + v(x, y + 1)) / 4 > NIVEL;
    switch (caso) {
      case 1: case 14: agregar(L, B); break;
      case 2: case 13: agregar(B, R); break;
      case 3: case 12: agregar(L, R); break;
      case 4: case 11: agregar(T, R); break;
      case 6: case 9: agregar(T, B); break;
      case 7: case 8: agregar(L, T); break;
      case 5: if (centro) { agregar(L, T); agregar(B, R); } else { agregar(L, B); agregar(T, R); } break;
      case 10: if (centro) { agregar(T, R); agregar(L, B); } else { agregar(L, T); agregar(B, R); } break;
    }
  }
}
const porClave = new Map();
segs.forEach((s, i) => { for (const kk of [s[0], s[2]]) { if (!porClave.has(kk)) porClave.set(kk, []); porClave.get(kk).push(i); } });
const usado = new Uint8Array(segs.length);
const lazos = [];
for (let i = 0; i < segs.length; i++) {
  if (usado[i]) continue;
  usado[i] = 1;
  const lazo = [segs[i][1]]; let clave = segs[i][2]; let punto = segs[i][3];
  const inicio = segs[i][0];
  while (clave !== inicio) {
    lazo.push(punto);
    const sig = porClave.get(clave).find((j) => !usado[j]);
    if (sig === undefined) break;
    usado[sig] = 1;
    const s = segs[sig];
    if (s[0] === clave) { clave = s[2]; punto = s[3]; } else { clave = s[0]; punto = s[1]; }
  }
  lazos.push(lazo.map(([px, py]) => [px - 1 + 0.5, py - 1 + 0.5])); // centros de píxel → coordenadas de imagen
}

// ---------- 3. Simplificar, filtrar y separar ----------
const area = (l) => Math.abs(l.reduce((s, p, i) => { const q = l[(i + 1) % l.length]; return s + p[0] * q[1] - q[0] * p[1]; }, 0) / 2);
function dp(pts, tol) {
  if (pts.length < 3) return pts;
  const [ax, ay] = pts[0], [bx, by] = pts[pts.length - 1];
  const dx = bx - ax, dy = by - ay, L = Math.hypot(dx, dy) || 1e-9;
  let max = 0, idx = 0;
  for (let i = 1; i < pts.length - 1; i++) { const dd = Math.abs(dy * pts[i][0] - dx * pts[i][1] + bx * ay - by * ax) / L; if (dd > max) { max = dd; idx = i; } }
  if (max <= tol) return [pts[0], pts[pts.length - 1]];
  return [...dp(pts.slice(0, idx + 1), tol).slice(0, -1), ...dp(pts.slice(idx), tol)];
}
function simplificarLazo(l) {
  // Partir el lazo en el punto más lejano al primero y simplificar cada mitad
  let lejos = 0, dmax = 0;
  l.forEach((p, i) => { const d = Math.hypot(p[0] - l[0][0], p[1] - l[0][1]); if (d > dmax) { dmax = d; lejos = i; } });
  const a = dp(l.slice(0, lejos + 1), TOLERANCIA), b = dp([...l.slice(lejos), l[0]], TOLERANCIA);
  return [...a.slice(0, -1), ...b.slice(0, -1)];
}
const buenos = lazos.filter((l) => area(l) > 40).map(simplificarLazo);
const caja = (ls) => { const xs = ls.flat().map((p) => p[0]), ys = ls.flat().map((p) => p[1]); return [Math.min(...xs), Math.min(...ys), Math.max(...xs), Math.max(...ys)]; };
const [x0, y0, x1, y1] = caja(buenos);
// El símbolo termina antes del hueco que lo separa del nombre (la «B» empieza a la derecha de ese hueco)
const hueco = (() => { const cols = new Array(w).fill(0); for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) if (cob[y * w + x] > 127) cols[x] = 1; let mejor = [0, 0], ini = -1; for (let x = Math.floor(x0); x < x1; x++) { if (!cols[x]) { if (ini < 0) ini = x; } else if (ini >= 0) { if (x - ini > mejor[1] - mejor[0]) mejor = [ini, x]; ini = -1; } } return (mejor[0] + mejor[1]) / 2; })();
const simbolo = buenos.filter((l) => caja([l])[2] < hueco);
const nombre = buenos.filter((l) => caja([l])[0] > hueco);
const M = 4; // margen en píxeles de la imagen
const f = (num) => (Math.round(num * 10) / 10).toString();
const ruta = (ls, ox, oy) => ls.map((l) => 'M' + l.map(([px, py]) => `${f(px - ox)} ${f(py - oy)}`).join('L') + 'Z').join('');
const cs = caja(simbolo), cn = caja(nombre);
const salida = {
  fuente: 'referencias/25-logotipo.webp',
  tinta, fondo,
  // Logotipo completo (símbolo y nombre) en coordenadas de la imagen menos el margen
  logo: { ancho: +f(x1 - x0 + 2 * M), alto: +f(y1 - y0 + 2 * M), d: ruta(buenos, x0 - M, y0 - M) },
  // Solo el símbolo, cuadrado y centrado
  simbolo: (() => { const lado = Math.max(cs[2] - cs[0], cs[3] - cs[1]) + 2 * M; const ox = cs[0] - (lado - (cs[2] - cs[0])) / 2, oy = cs[1] - (lado - (cs[3] - cs[1])) / 2; return { lado: +f(lado), d: ruta(simbolo, ox, oy) }; })(),
  // Posición del nombre dentro del logotipo (para medir)
  nombre: { x: +f(cn[0] - x0 + M), ancho: +f(cn[2] - cn[0]) },
  original: { x: +f(x0 - M), y: +f(y0 - M), ancho: w, alto: h }
};
writeFileSync(join(RAIZ, 'fuente/logo-trazos.mjs'), `// Generado por fuente/vectorizar-logo.mjs a partir de ${salida.fuente}. No editar a mano.\nexport const LOGO = ${JSON.stringify(salida, null, 1)};\n`);
console.log(`Lazos: ${lazos.length} → ${buenos.length} (símbolo ${simbolo.length}, nombre ${nombre.length}); puntos ${buenos.reduce((s, l) => s + l.length, 0)}; logo ${salida.logo.ancho}×${salida.logo.alto}; ruta ${salida.logo.d.length} caracteres`);
process.exit(0);
