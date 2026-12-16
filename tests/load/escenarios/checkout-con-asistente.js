// El checkout de la tienda con el asistente de compra cargado (asistente-compra-ia T24; AC-ASI-19, ASI-20). Corre contra la TIENDA (el E-commerce en Development con el
// sembrador de sesiones y el proveedor simulado lento: BABELHUB__Asistente__Adaptador=Simulado, BABELHUB__Asistente__Simulado__Modo=Lento), no contra el entorno del Inventario:
// ver «Checkout con el asistente cargado» en tests/load/README.md.
//
// Dos fases: primero solo compradores (la base) y luego los mismos compradores mientras CLIENTES_DEL_ASISTENTE clientes consultan al asistente sin parar, cada consulta
// detenida por el proveedor lento hasta el plazo de 30 s. Cada «compra» abre el carrito y la pantalla del checkout de un cliente con un libro en el carrito.
// Criterios: con el asistente cargado, el p95 del checkout queda bajo 3 s (el umbral de checkout-confirmacion) y no supera max(1 s, 5 × el p95 de la base) (la misma aserción
// relativa de la prueba de integración de T20); ninguna página del checkout falla.
import http from 'k6/http';
import { check, sleep } from 'k6';
import exec from 'k6/execution';
import { Trend, Counter } from 'k6/metrics';
import { resumen } from '../lib/resumen.js';

const BASE = __ENV.BASE_URL;
// El host que la tienda admite (Web:HostsPermitidos): desde el contenedor de k6 se llega por host.docker.internal.
const HOST = __ENV.HOST_DE_LA_TIENDA || 'localhost:8963';
const ORIGEN = `https://${HOST}`;
const CLAVE_DEL_SEMBRADOR = __ENV.SEMBRADOR;
const CLIENTES = Number(__ENV.CLIENTES_DEL_ASISTENTE || 50);
const COMPRADORES = Number(__ENV.COMPRADORES || 30);
const RITMO = Number(__ENV.RITMO || 5);
// Cada comprador revisa el checkout RITMO / COMPRADORES veces por segundo: con 5/s y 30 compradores, 10 por minuto, bajo el límite de 30 por cuenta (revision-del-checkout-por-cuenta).
// Cada cliente del asistente espera PAUSA_DEL_ASISTENTE_S tras cada respuesta: con 8 s queda bajo el límite de 10 consultas por minuto; sin pausa el origen acumula rechazos y la
// tienda le pide la verificación de persona (AC-ASI-33), que ya no mide el checkout sino el bloqueo de un robot.
const PAUSA_DEL_ASISTENTE_S = Number(__ENV.PAUSA_DEL_ASISTENTE_S || 8);
const BASE_S = Number(__ENV.SEGUNDOS_BASE || 40);
const CARGA_S = Number(__ENV.SEGUNDOS_CON_ASISTENTE || 90);
// «El zorro y el cóndor del Ande», impreso, con stock en Ayacucho (tests/e2e/entorno/sembrar-datos.sh).
const OBRA = __ENV.OBRA || 'a0000000-0000-0000-0000-000000000001';
const EDICION = __ENV.EDICION || 'b0000000-0000-0000-0000-000000000011';
const SUCURSAL = __ENV.SUCURSAL || 'ayacucho';

const checkout = new Trend('checkout_tienda', true);
const consultas = new Counter('consultas_al_asistente');
const ocupado = new Counter('asistente_ocupado');
const plazo = new Counter('asistente_plazo_vencido');
const duracionDelPlazo = new Trend('asistente_duracion_con_plazo', true);

export const options = {
  insecureSkipTLSVerify: true,
  setupTimeout: '180s',
  scenarios: {
    base: { executor: 'constant-arrival-rate', exec: 'comprar', rate: RITMO, timeUnit: '1s', duration: `${BASE_S}s`, preAllocatedVUs: 20, maxVUs: 40, tags: { fase: 'base' } },
    asistente: { executor: 'constant-vus', exec: 'consultar', vus: CLIENTES, startTime: `${BASE_S}s`, duration: `${CARGA_S}s`, gracefulStop: '35s', tags: { fase: 'con-asistente' } },
    // Los compradores entran 10 s después, cuando las consultas ya ocupan los cupos del asistente.
    con_asistente: { executor: 'constant-arrival-rate', exec: 'comprar', rate: RITMO, timeUnit: '1s', startTime: `${BASE_S + 10}s`, duration: `${CARGA_S - 10}s`, preAllocatedVUs: 20, maxVUs: 40, tags: { fase: 'con-asistente' } },
  },
  thresholds: {
    'checkout_tienda{fase:base}': ['p(95)>=0'],
    'checkout_tienda{fase:con-asistente}': ['p(95)<3000'],
    'http_req_failed{grupo:checkout}': ['rate<0.01'],
    'checks{grupo:checkout}': ['rate>0.99'],
    // Los estados de las consultas se informan (no son umbral): 200 respondida, 429 límite por cliente, 503 ocupado o el plazo de 30 s del proveedor lento.
    ...Object.fromEntries(['0', '200', '400', '403', '422', '429', '500', '503', '504'].map((e) => [`consultas_al_asistente{estado:${e}}`, ['count>=0']])),
    consultas_al_asistente: ['count>0'],
    asistente_ocupado: ['count>0'],
    asistente_plazo_vencido: ['count>0'],
    // Ninguna llamada al proveedor pasa de 30 s: la consulta entera termina antes de 35 s (AC-ASI-19).
    asistente_duracion_con_plazo: ['max<35000'],
  },
};

// Las direcciones de los rangos de documentación (RFC 5737), desplazadas al azar en cada corrida: un origen que acumuló rechazos en una corrida anterior queda marcado como
// automatizado durante un tiempo y la tienda le pediría la verificación de persona.
const REDES = ['192.0.2', '198.51.100', '203.0.113'];
let desplazo = 0;
function origenDe(n) {
  const k = (desplazo + n) % (REDES.length * 254);
  return `${REDES[Math.floor(k / 254)]}.${1 + (k % 254)}`;
}

function cookiesDe(respuesta) {
  return Object.entries(respuesta.cookies).map(([nombre, valores]) => `${nombre}=${valores[0].value}`);
}

// Un cliente nuevo por el sembrador de desarrollo (solo Development) y lo que la página le da: la cookie antifalsificación, el token y la marca del panel.
function cliente(n, pagina) {
  const cabeceras = { Host: HOST, 'X-Origen-Cliente': origenDe(n) };
  const sembrada = http.post(`${BASE}/desarrollo/sesion`, JSON.stringify({ rol: 'cliente' }), {
    headers: { ...cabeceras, 'Content-Type': 'application/json', 'X-Sembrador-De-Desarrollo': CLAVE_DEL_SEMBRADOR },
    jar: new http.CookieJar(),
  });
  if (sembrada.status !== 200) {
    throw new Error(`el sembrador respondió ${sembrada.status}: ¿la tienda corre en Development con BABELHUB__Sembrador__Clave?`);
  }

  const cookies = sembrada.json('cookies').map((c) => `${c.name}=${c.value}`);
  const vista = http.get(`${BASE}${pagina}`, { headers: { ...cabeceras, Cookie: cookies.join('; ') }, jar: new http.CookieJar(), redirects: 0 });
  const todas = [...cookies, ...cookiesDe(vista)];
  const token = (/<meta name="csrf-token" content="([^"]+)"/.exec(vista.body) || [])[1];
  const formulario = (/name="__RequestVerificationToken" type="hidden" value="([^"]+)"/.exec(vista.body) || /name="__RequestVerificationToken"[^>]*value="([^"]+)"/.exec(vista.body) || [])[1];
  const marca = (/data-marca="([^"]*)"/.exec(vista.body) || [])[1];
  return { origen: origenDe(n), cookie: todas.join('; '), token, formulario, marca };
}

export function setup() {
  desplazo = Math.floor(Math.random() * REDES.length * 254);
  const compradores = [];
  for (let i = 0; i < COMPRADORES; i++) {
    const c = cliente(i, `/catalogo/obras/${OBRA}?edicion=impresa`);
    const agregada = http.post(`${BASE}/carrito/lineas`, { __RequestVerificationToken: c.formulario, edicionId: EDICION, sucursal: SUCURSAL, cantidad: '1' }, {
      headers: { Host: HOST, Origin: ORIGEN, 'X-Origen-Cliente': c.origen, Cookie: c.cookie },
      jar: new http.CookieJar(),
      redirects: 0,
    });
    if (agregada.status !== 302 && agregada.status !== 303) {
      throw new Error(`agregar al carrito respondió ${agregada.status}`);
    }

    // Como «Continuar con la compra» del carrito: abre el checkout de este cliente.
    const carrito = http.get(`${BASE}/carrito`, { headers: { Host: HOST, 'X-Origen-Cliente': c.origen, Cookie: c.cookie }, jar: new http.CookieJar(), redirects: 0 });
    const token = (/name="__RequestVerificationToken"[^>]*value="([^"]+)"/.exec(carrito.body) || [])[1];
    const iniciado = http.post(`${BASE}/checkout/iniciar`, { __RequestVerificationToken: token }, {
      headers: { Host: HOST, Origin: ORIGEN, 'X-Origen-Cliente': c.origen, Cookie: c.cookie },
      jar: new http.CookieJar(),
      redirects: 0,
    });
    if (iniciado.status !== 302 && iniciado.status !== 303) {
      throw new Error(`iniciar el checkout respondió ${iniciado.status}`);
    }

    compradores.push(c);
  }

  const clientes = [];
  for (let i = 0; i < CLIENTES; i++) {
    clientes.push(cliente(1000 + i, '/catalogo'));
  }

  return { compradores, clientes };
}

export function comprar(datos) {
  const c = datos.compradores[exec.scenario.iterationInTest % datos.compradores.length];
  const parametros = { headers: { Host: HOST, 'X-Origen-Cliente': c.origen, Cookie: c.cookie }, jar: new http.CookieJar(), redirects: 0, tags: { grupo: 'checkout' } };
  const t0 = Date.now();
  const carrito = http.get(`${BASE}/carrito`, parametros);
  const pantalla = http.get(`${BASE}/checkout`, parametros);
  checkout.add(Date.now() - t0);
  if (__ENV.DEPURAR && (carrito.status !== 200 || pantalla.status !== 200)) {
    console.warn(`checkout ${carrito.status}/${pantalla.status} ${pantalla.headers.Location || ''} ${String(pantalla.status === 200 ? carrito.body : pantalla.body).slice(0, 160)}`);
  }
  check(carrito, { 'el carrito responde (200)': (r) => r.status === 200 }, { grupo: 'checkout' });
  check(pantalla, { 'el checkout responde (200)': (r) => r.status === 200 }, { grupo: 'checkout' });
}

export function consultar(datos) {
  const c = datos.clientes[(exec.vu.idInTest - 1) % datos.clientes.length];
  const r = http.post(`${BASE}/asistente/consultas`, { consulta: 'Quiero cuentos del río', marca: c.marca }, {
    headers: { Host: HOST, Origin: ORIGEN, 'Sec-Fetch-Site': 'same-origin', RequestVerificationToken: c.token, 'X-Origen-Cliente': c.origen, Cookie: c.cookie },
    jar: new http.CookieJar(),
    timeout: '60s',
    tags: { grupo: 'asistente' },
  });
  consultas.add(1, { estado: String(r.status) });
  let problema = {};
  try {
    problema = r.status === 200 ? {} : r.json();
  } catch (e) {
    problema = {};
  }
  if (problema.code === 'ECO-ASI-OCUPADO') {
    ocupado.add(1);
  } else if (problema.code === 'ECO-ASI-NO-DISPONIBLE' && (problema.errores || []).some((x) => x.clave === 'plazo')) {
    plazo.add(1);
    duracionDelPlazo.add(r.timings.duration);
  }
  if (r.status !== 200 && r.status !== 503 && r.status !== 429 && __ENV.DEPURAR) {
    console.warn(`consulta ${r.status}: ${String(r.body).slice(0, 200)}`);
  }
  sleep(PAUSA_DEL_ASISTENTE_S);
}

const base = resumen('checkout-con-asistente', `Checkout de la tienda (carrito y pantalla del checkout, ${RITMO}/s) sin y con ${CLIENTES} clientes consultando al asistente con el simulado lento; p95 con el asistente < 3 s y ≤ max(1 s, 5 × base) (AC-ASI-19, ASI-20).`);

export function handleSummary(todo) {
  // Los datos de la preparación llevan las cookies y los tokens de las sesiones de prueba: no van a la evidencia.
  const { setup_data: _sesiones, ...datos } = todo;
  const salida = base(datos);
  const p95 = (fase) => ((datos.metrics[`checkout_tienda{fase:${fase}}`] || {}).values || {})['p(95)'];
  const sin = p95('base');
  const con = p95('con-asistente');
  const tope = Math.max(1000, 5 * (sin || 0));
  const relativa = sin !== undefined && con !== undefined
    ? `Aserción relativa: p95 con el asistente ${con.toFixed(1)} ms frente a la base ${sin.toFixed(1)} ms; tope max(1 s, 5 × base) = ${tope.toFixed(1)} ms → **${con <= tope ? 'CUMPLE' : 'NO CUMPLE'}**.`
    : 'Aserción relativa: sin datos de alguna fase.';
  const md = `${salida.stdout}\n${relativa}\n`;
  return { ...salida, [Object.keys(salida).find((k) => k.endsWith('.md'))]: md, stdout: md };
}
