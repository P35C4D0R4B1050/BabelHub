// Indicadores: tablero de la administración central (red, sucursal o región) y del encargado (solo su sucursal).
// Solo datos que el sistema tiene o puede derivar: ventas, unidades, pedidos por estado, ventas por formato, títulos más
// vendidos, stock físico/reservado/vendible, traslados y reembolsos. No hay compras ni costos: no se muestran egresos
// ni utilidad; el único egreso son los reembolsos. Cifras ficticias y coherentes entre sí.
import { libros, sucursales } from './datos.mjs';
import { ic, soles, pagina, estado, noDisponible, alerta } from './base.mjs';
import { kpi, barras, apiladas, columnas, proporcion, num } from './graficos.mjs';

// Serie diaria determinista (30/10 a 28/11/2026)
let semilla = 7;
const azar = () => ((semilla = (semilla * 16807) % 2147483647) / 2147483647);
const DIAS = Array.from({ length: 30 }, (_, i) => { const d = new Date(Date.UTC(2026, 9, 30 + i)); return `${String(d.getUTCDate()).padStart(2, '0')}/${String(d.getUTCMonth() + 1).padStart(2, '0')}`; });
const serie = (base, var_) => DIAS.map((d, i) => [d, Math.round((base + azar() * var_ + (i % 7 === 5 || i % 7 === 6 ? base * 0.35 : 0)) * 10) / 10]);

const VENTAS_RED = serie(1450, 900);
const VENTAS_AYA = serie(260, 210);
const suma = (s) => s.reduce((a, [, v]) => a + v, 0);

const POR_SUCURSAL = [['Lima Centro', 15890.4], ['Arequipa', 8420.7], ['Cusco', 7302.1], ['Ayacucho', suma(VENTAS_AYA)], ['Trujillo', 5960.0], ['Piura', 3986.5]];
const TOTAL_RED = suma(VENTAS_RED);
const DIGITAL_RED = TOTAL_RED - POR_SUCURSAL.reduce((a, [, v]) => a + v, 0); // lo digital no tiene sucursal

const TITULOS_RED = [['Los ríos profundos', 96], ['Trilce', 81], ['Aves sin nido', 64], ['La ciudad y los perros', 58], ['Tradiciones peruanas', 47], ['Aprende C#', 39]];
const TITULOS_AYA = [['Los ríos profundos', 31], ['Aves sin nido', 24], ['Tradiciones peruanas', 12], ['Trilce', 9], ['El zorro de arriba y el zorro de abajo', 7]];

const PEDIDOS_RED = [['Confirmado', 18], ['En tránsito', 9], ['Recibido en la sucursal', 6], ['En preparación', 11], ['Listo para recojo', 8], ['Despachado', 14], ['Entregado', 212], ['No recogido', 3], ['Anulado', 7]];
const PEDIDOS_AYA = [['Confirmado', 4], ['En tránsito', 2], ['Recibido en la sucursal', 3], ['En preparación', 3], ['Listo para recojo', 5], ['Entregado', 46], ['No recogido', 1], ['Anulado', 1]];

// Stock por sucursal: [sucursal, reservado, vendible] (físico = reservado + vendible)
const stockSucursal = (c) => libros.reduce((a, l) => a + (l.impreso ? l.impreso.stock[c] : 0), 0);
const RESERVADO = { LIM: 14, AQP: 6, CUS: 9, AYA: 7, TRU: 3, PIU: 2 };
const STOCK_RED = sucursales.map((s) => [s.nombre, RESERVADO[s.codigo], stockSucursal(s.codigo)]);
const STOCK_AYA = libros.filter((l) => l.impreso).slice(0, 7).map((l, i) => [l.titulo, [2, 3, 0, 1, 0, 1, 0][i], l.impreso.stock.AYA]);

const TRASLADOS_RED = [['Solicitado', 5], ['Aprobado', 3], ['Despachado', 4], ['Recibido', 27], ['Rechazado', 2], ['Cancelado', 1]];
const TRASLADOS_AYA = [['Entrantes en camino', 2], ['Entrantes por aprobar', 1], ['Salientes por despachar', 1], ['Recibidos (30 días)', 6]];

const filtroPeriodo = (alcance) => `<form method="get" action="" class="bh-caja-suave flex flex-wrap items-end gap-3 mb-6" aria-label="Periodo${alcance ? ' y alcance' : ''} de los indicadores">
  <label class="flex flex-col gap-1"><span class="font-medium text-sm">Periodo</span><select name="periodo" class="select select-sm"><option value="7">Últimos 7 días</option><option value="30" selected>Últimos 30 días</option><option value="90">Últimos 90 días</option></select></label>
  ${alcance ? `<label class="flex flex-col gap-1"><span class="font-medium text-sm">Alcance</span><select name="alcance" class="select select-sm"><option value="red" selected>Toda la red</option><optgroup label="Región">${[...new Set(sucursales.map((s) => s.region).filter(Boolean))].map((r) => `<option value="region-${r}">${r}</option>`).join('')}</optgroup><optgroup label="Sucursal">${sucursales.map((s) => `<option value="${s.codigo}">${s.nombre}</option>`).join('')}</optgroup></select></label>` : ''}
  <button class="btn btn-primary btn-sm">Ver</button>
  <p class="text-sm bh-suave basis-full">Del 30/10/2026 al 28/11/2026 (hora de Lima). Se cuentan los pedidos pagados; los reembolsos restan.</p>
</form>`;

const nota = `<p class="text-sm bh-suave mt-8 max-w-3xl">${ic('info', 'size-4 inline -mt-0.5')} BabelHub no registra compras a proveedores ni costos: por eso aquí no hay egresos ni utilidad. El único dinero que sale son los reembolsos.</p>`;

export function adminIndicadores() {
  const reembolsos = 642.6;
  const unidades = 1287;
  const pedidos = PEDIDOS_RED.reduce((a, [, n]) => a + n, 0);
  const cuerpo = `
<div class="flex flex-wrap items-end justify-between gap-4 mb-6"><div class="max-w-3xl"><h1 class="bh-titulo">Indicadores</h1><p class="mt-2 bh-suave">Ventas, pedidos, stock y traslados de toda la red. Elige una región o una sucursal para ver solo la suya.</p></div></div>
${filtroPeriodo(true)}
<section aria-label="Resumen del periodo" class="bh-kpis">
  ${kpi('Ventas', soles(TOTAL_RED), '+8 % frente a los 30 días anteriores', ic('grafico'))}
  ${kpi('Unidades vendidas', num(unidades), 'Impresos y licencias digitales', ic('libro'))}
  ${kpi('Pedidos pagados', num(pedidos), `Ticket promedio: ${soles(TOTAL_RED / pedidos)}`, ic('bandeja'))}
  ${kpi('Reembolsos', soles(reembolsos), '9 reembolsos · único egreso', ic('devolver'))}
</section>
<div class="grid xl:grid-cols-2 gap-4 mt-4">
  ${columnas({ titulo: 'Ventas por día', desc: 'Toda la red, en soles', datos: VENTAS_RED, columnaValor: 'Ventas' })}
  ${barras({ titulo: 'Ventas por sucursal', desc: 'Lo que atendió cada sucursal; los digitales no tienen sucursal', datos: POR_SUCURSAL, formato: soles, columnaEtiqueta: 'Sucursal', columnaValor: 'Ventas' })}
  ${proporcion({ titulo: 'Ventas por formato', desc: 'Impresos y licencias digitales', datos: [['Impreso', TOTAL_RED - DIGITAL_RED], ['Digital', DIGITAL_RED]] })}
  ${barras({ titulo: 'Títulos más vendidos', desc: 'Unidades, ambos formatos', datos: TITULOS_RED, columnaEtiqueta: 'Título', columnaValor: 'Unidades' })}
  ${barras({ titulo: 'Pedidos por estado', desc: 'Estado actual de los pedidos del periodo', datos: PEDIDOS_RED, columnaEtiqueta: 'Estado', columnaValor: 'Pedidos' })}
  ${apiladas({ titulo: 'Stock impreso por sucursal', desc: 'Físico = vendible + reservado (hoy)', datos: STOCK_RED, nombres: ['Reservado', 'Vendible'], total: 'Físico' })}
  ${barras({ titulo: 'Traslados por estado', desc: 'Traslados creados en el periodo', datos: TRASLADOS_RED, columnaEtiqueta: 'Estado', columnaValor: 'Traslados' })}
</div>
${nota}`;
  return pagina({ id: 'admin-indicadores', titulo: 'Indicadores', area: 'gestion', rol: 'admin', activo: 'admin-indicadores', cuerpo, variantes: [
    ['Sin ventas en el periodo', estado({ icono: 'grafico', titulo: 'No hay ventas en este periodo', mensaje: 'Elige un periodo más largo u otra sucursal.' })],
    ['Inventario sin responder', alerta('warning', '', 'No pudimos leer el stock ni los traslados del Inventario. Las ventas y los pedidos sí están al día.', { rol: 'status' })],
    ['No disponible', noDisponible('No podemos mostrar los indicadores ahora.')]
  ] });
}

export function sucursalIndicadores() {
  const ventas = suma(VENTAS_AYA);
  const cuerpo = `
<div class="flex flex-wrap items-end justify-between gap-4 mb-6"><div class="max-w-3xl"><h1 class="bh-titulo">Indicadores de Ayacucho</h1><p class="mt-2 bh-suave">Solo lo que atiende esta sucursal: sus ventas de impresos, sus pedidos, su stock y sus traslados.</p></div></div>
${filtroPeriodo(false)}
<section aria-label="Resumen del periodo" class="bh-kpis">
  ${kpi('Ventas atendidas', soles(ventas), '+5 % frente a los 30 días anteriores', ic('grafico'))}
  ${kpi('Unidades vendidas', num(TITULOS_AYA.reduce((a, [, n]) => a + n, 0) + 21), 'Solo libros impresos', ic('libro'))}
  ${kpi('Pedidos', num(PEDIDOS_AYA.reduce((a, [, n]) => a + n, 0)), '5 listos para recojo hoy', ic('bandeja'))}
  ${kpi('Traslados en curso', '4', '2 entrantes en camino', ic('traslado'))}
</section>
<div class="grid xl:grid-cols-2 gap-4 mt-4">
  ${columnas({ titulo: 'Ventas por día', desc: 'Atendidas por Ayacucho, en soles', datos: VENTAS_AYA, columnaValor: 'Ventas' })}
  ${barras({ titulo: 'Títulos más vendidos', desc: 'Unidades impresas', datos: TITULOS_AYA, columnaEtiqueta: 'Título', columnaValor: 'Unidades' })}
  ${barras({ titulo: 'Pedidos por estado', desc: 'Pedidos del periodo con líneas de esta sucursal', datos: PEDIDOS_AYA, columnaEtiqueta: 'Estado', columnaValor: 'Pedidos' })}
  ${apiladas({ titulo: 'Stock por título', desc: 'Físico = vendible + reservado (hoy)', datos: STOCK_AYA, nombres: ['Reservado', 'Vendible'], total: 'Físico' })}
  ${barras({ titulo: 'Traslados', desc: 'Entrantes y salientes de la sucursal', datos: TRASLADOS_AYA, columnaEtiqueta: 'Traslados', columnaValor: 'Cantidad' })}
</div>
${nota}`;
  return pagina({ id: 'sucursal-indicadores', titulo: 'Indicadores de Ayacucho', area: 'gestion', rol: 'encargado', activo: 'sucursal-indicadores', cuerpo, variantes: [
    ['Sin ventas en el periodo', estado({ icono: 'grafico', titulo: 'No hay ventas en este periodo', mensaje: 'Elige un periodo más largo.' })],
    ['Otra sucursal (sin permiso)', estado({ icono: 'candado', titulo: 'No tienes acceso', mensaje: 'Solo puedes ver los indicadores de tu sucursal.' })],
    ['No disponible', noDisponible('No podemos mostrar los indicadores ahora.')]
  ] });
}
