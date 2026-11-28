// Revisión automática del prototipo con Edge o Chromium sin interfaz (protocolo CDP, sin dependencias):
// desbordamiento horizontal a 375 px, axe-core (WCAG 2.1 AA) en claro y oscuro, y capturas de página completa.
//   node prototype/ui-v3/fuente/revisar.mjs --navegador <msedge.exe> --axe <axe.min.js> [--capturas <carpeta>] [--solo id1,id2] [--url http://127.0.0.1:8083]
// El servidor (fuente/servir.mjs) debe estar corriendo. axe-core no se versiona: se pasa su ruta (p. ej. el que trae Deque.AxeCore).
import { spawn } from 'node:child_process';
import { readFileSync, writeFileSync, mkdirSync, mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { ENTRADAS } from './pantallas.mjs';

const arg = (n, d) => { const i = process.argv.indexOf('--' + n); return i > 0 ? process.argv[i + 1] : d; };
const NAVEGADOR = arg('navegador', 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe');
const AXE = readFileSync(arg('axe'), 'utf8');
const BASE = arg('url', 'http://127.0.0.1:8083');
const CAPTURAS = arg('capturas', '');
const SOLO = arg('solo', '');
const PUERTO = 9333;

const espera = (ms) => new Promise((r) => setTimeout(r, ms));
const nav = spawn(NAVEGADOR, ['--headless=new', `--remote-debugging-port=${PUERTO}`, `--user-data-dir=${mkdtempSync(join(tmpdir(), 'bh3-'))}`, '--no-first-run', '--hide-scrollbars', 'about:blank'], { stdio: 'ignore' });

let objetivo;
for (let i = 0; i < 150 && !objetivo; i++) {
  await espera(200);
  try { objetivo = (await (await fetch(`http://127.0.0.1:${PUERTO}/json/list`)).json()).find((t) => t.type === 'page'); } catch { /* aún no */ }
}
const ws = new WebSocket(objetivo.webSocketDebuggerUrl);
await new Promise((r) => ws.addEventListener('open', r));
let n = 0; const pendientes = new Map(); const oyentes = [];
ws.addEventListener('message', (e) => {
  const m = JSON.parse(e.data);
  if (m.id && pendientes.has(m.id)) { pendientes.get(m.id)(m); pendientes.delete(m.id); }
  else oyentes.forEach((f) => f(m));
});
const cdp = (method, params = {}) => new Promise((r) => { const id = ++n; pendientes.set(id, r); ws.send(JSON.stringify({ id, method, params })); });
const evaluar = async (expr) => (await cdp('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true })).result?.result?.value;
await cdp('Page.enable');
await cdp('Log.enable');
let csp = [];
oyentes.push((m) => { if (m.method === 'Log.entryAdded' && /Content Security Policy/.test(m.params.entry.text)) csp.push(m.params.entry.text.slice(0, 120)); });

async function abrir(id, ancho, oscuro) {
  csp.length = 0;
  await cdp('Emulation.setDeviceMetricsOverride', { width: ancho, height: 900, deviceScaleFactor: 1, mobile: ancho < 768 });
  await cdp('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-color-scheme', value: oscuro ? 'dark' : 'light' }, { name: 'prefers-reduced-motion', value: 'reduce' }] });
  const cargada = new Promise((r) => { const f = (m) => { if (m.method === 'Page.loadEventFired') { oyentes.splice(oyentes.indexOf(f), 1); r(); } }; oyentes.push(f); });
  await cdp('Page.navigate', { url: `${BASE}/${id === 'index' || id === 'componentes' ? id + '.html' : 'pantallas/' + id + '.html'}?tema=dispositivo` });
  await cargada; await espera(250);
}

const ids = SOLO ? SOLO.split(',') : ['index', 'componentes', ...ENTRADAS.map((e) => e[1])];
const informe = [];
if (CAPTURAS) mkdirSync(CAPTURAS, { recursive: true });
await evaluar('1');
for (const id of ids) {
  for (const [ancho, oscuro] of [[1280, false], [1280, true], [375, false], [375, true]]) {
    await abrir(id, ancho, oscuro);
    const desborde = await evaluar(`Math.max(document.documentElement.scrollWidth - innerWidth, ...[...document.querySelectorAll('body *')].filter((e) => !e.closest('.bh-tabla, .overflow-x-auto, .bh-greca, .sr-only, details:not([open])') && e.getClientRects().length).map((e) => Math.ceil(e.getBoundingClientRect().right - innerWidth)), 0)`);
    let violaciones = [];
    if (ancho === 1280 || !oscuro) {
      await evaluar(AXE);
      violaciones = await evaluar(`axe.run(document, { runOnly: { type: 'tag', values: ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'] } }).then(r => r.violations.map(v => ({ id: v.id, impacto: v.impact, nodos: v.nodes.slice(0, 3).map(x => x.target.join(' ') + ' :: ' + (x.failureSummary || '').split('\\n').slice(1, 2).join(' ')) })))`);
    }
    informe.push({ id, ancho, tema: oscuro ? 'oscuro' : 'claro', desborde, violaciones, csp: [...csp] });
    if (CAPTURAS) {
      const { cssContentSize } = (await cdp('Page.getLayoutMetrics')).result;
      const alto = Math.min(Math.ceil(cssContentSize.height), 9000);
      const { result } = await cdp('Page.captureScreenshot', { format: 'webp', quality: 72, captureBeyondViewport: true, clip: { x: 0, y: 0, width: ancho, height: alto, scale: 1 } });
      writeFileSync(join(CAPTURAS, `${id}--${ancho === 375 ? 'telefono' : 'escritorio'}-${oscuro ? 'oscuro' : 'claro'}.webp`), Buffer.from(result.data, 'base64'));
    }
    const mal = desborde > 0 || violaciones?.length || csp.length;
    console.log(`${mal ? '✗' : '✓'} ${id} ${ancho} ${oscuro ? 'oscuro' : 'claro'}${desborde > 0 ? ` desborde ${desborde}px` : ''}${csp.length ? ` CSP: ${csp.length} (${csp[0]})` : ''}${violaciones?.length ? ' axe: ' + violaciones.map((v) => `${v.id}(${v.nodos.length})`).join(', ') : ''}`);
  }
}
writeFileSync(join(tmpdir(), 'bh3-revision.json'), JSON.stringify(informe, null, 1));
console.log(`Detalle: ${join(tmpdir(), 'bh3-revision.json')}`);
ws.close(); nav.kill();
process.exit(0);
