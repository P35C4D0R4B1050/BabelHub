// Encargado de sucursal (Ayacucho), traslados de logística y «Sucursales y rutas» de la administración.
// Fuentes: prototype/ui-v2/sucursal, logistica y admin/sucursales; specs inventario-fuentes, inventario-ajustes e
// inventario-traslados; contratos del Inventario (src/BabelHub.Shared/Contratos/Inventario). Lo que no tiene API va al README.
import { libros, sucursales } from './datos.mjs';
import { ic, chip, esc, soles, pagina, estado, noDisponible, alerta, tabla, tablaBuscable, nombreSucursal } from './base.mjs';
import { kpi, num } from './graficos.mjs';

const g = (id, titulo, rol, activo, cuerpo, variantes = []) => pagina({ id, titulo, area: 'gestion', rol, activo, cuerpo, variantes });
const cabeza = (titulo, texto = '', accion = '') => `<div class="flex flex-wrap items-end justify-between gap-4 mb-6"><div class="max-w-3xl"><h1 class="bh-titulo">${titulo}</h1>${texto ? `<p class="mt-2 bh-suave">${texto}</p>` : ''}</div>${accion}</div>`;
const MI = 'AYA';

// ---------- Existencias de Ayacucho (físico = vendible + reservado) ----------
const RESERVADO_AYA = { 'los-rios-profundos': 2, 'trilce': 1, 'aves-sin-nido': 3, 'tradiciones-peruanas': 0, 'el-zorro-de-arriba': 1, 'pantaleon-y-las-visitadoras': 0, 'los-heraldos-negros': 0, 'matalache': 1, 'conversacion-en-la-catedral': 2, 'aprende-csharp': 0, 'la-ciudad-y-los-perros': 1, 'el-mundo-es-ancho-y-ajeno': 0 };
const VENDIDOS_AYA = { 'los-rios-profundos': 31, 'trilce': 9, 'aves-sin-nido': 24, 'tradiciones-peruanas': 12, 'el-zorro-de-arriba': 7, 'pantaleon-y-las-visitadoras': 3, 'los-heraldos-negros': 4, 'matalache': 2, 'conversacion-en-la-catedral': 5, 'aprende-csharp': 6, 'la-ciudad-y-los-perros': 3, 'el-mundo-es-ancho-y-ajeno': 0 };
const existencias = libros.filter((l) => l.impreso).map((l) => {
  const vendible = l.impreso.stock[MI], reservado = RESERVADO_AYA[l.id] ?? 0;
  const estadoStock = vendible === 0 ? 'sin-stock' : vendible <= 2 ? 'bajo' : 'normal';
  return { l, fisico: vendible + reservado, reservado, vendible, vendidos: VENDIDOS_AYA[l.id] ?? 0, estadoStock };
});
const ESTADO_STOCK = { 'sin-stock': ['error', 'agotado', 'Sin vendible'], bajo: ['aviso', 'aviso', 'Stock bajo'], normal: ['exito', 'exito', 'Normal'] };
const tot = (k) => existencias.reduce((a, e) => a + e[k], 0);

// ---------- Traslados (estados del contrato: solicitado, aprobado, en-transito, recibido, rechazado, cancelado) ----------
const ESTADO_TRASLADO = { solicitado: ['info', 'reloj', 'Solicitado'], aprobado: ['info', 'exito', 'Aprobado'], 'en-transito': ['info', 'camion', 'En tránsito'], recibido: ['exito', 'exito', 'Recibido'], rechazado: ['error', 'candado', 'Rechazado'], cancelado: ['neutro', 'cerrar', 'Cancelado'] };
const TRASLADOS = [
  { id: 'TR-0148', fecha: '28/11/2026', libro: 'aves-sin-nido', cant: 4, org: 'LIM', dst: 'AYA', estado: 'en-transito', motivo: 'Pedido BH-2026-000123', guia: 'CA-55102', llegada: '30/11/2026', pedido: 'BH-2026-000123' },
  { id: 'TR-0147', fecha: '28/11/2026', libro: 'los-rios-profundos', cant: 3, org: 'AYA', dst: 'TRU', estado: 'solicitado', motivo: 'Reposición de stock', llegada: 'por confirmar' },
  { id: 'TR-0145', fecha: '27/11/2026', libro: 'tradiciones-peruanas', cant: 2, org: 'LIM', dst: 'AYA', estado: 'solicitado', motivo: 'Reposición de stock', llegada: 'por confirmar' },
  { id: 'TR-0144', fecha: '27/11/2026', libro: 'aprende-csharp', cant: 2, org: 'AYA', dst: 'CUS', estado: 'aprobado', motivo: 'Reposición de stock', llegada: '01/12/2026' },
  { id: 'TR-0141', fecha: '25/11/2026', libro: 'conversacion-en-la-catedral', cant: 5, org: 'LIM', dst: 'AYA', estado: 'recibido', motivo: 'Reposición de stock', guia: 'CA-54980', llegada: '27/11/2026' },
  { id: 'TR-0139', fecha: '24/11/2026', libro: 'trilce', cant: 2, org: 'CUS', dst: 'AYA', estado: 'rechazado', motivo: 'Reposición de stock', cierre: 'Stock comprometido con pedidos de recojo' },
  { id: 'TR-0136', fecha: '22/11/2026', libro: 'matalache', cant: 1, org: 'AYA', dst: 'PIU', estado: 'cancelado', motivo: 'Reposición de stock', cierre: 'Se repuso desde Trujillo' },
  { id: 'TR-0133', fecha: '21/11/2026', libro: 'pantaleon-y-las-visitadoras', cant: 3, org: 'LIM', dst: 'AQP', estado: 'en-transito', motivo: 'Reposición de stock', guia: 'CA-54871', llegada: '29/11/2026' },
  { id: 'TR-0130', fecha: '20/11/2026', libro: 'la-ciudad-y-los-perros', cant: 2, org: 'TRU', dst: 'PIU', estado: 'aprobado', motivo: 'Reposición de stock', llegada: '30/11/2026' },
  { id: 'TR-0127', fecha: '18/11/2026', libro: 'los-heraldos-negros', cant: 4, org: 'AQP', dst: 'CUS', estado: 'recibido', motivo: 'Reposición de stock', guia: 'TP-0091', llegada: '21/11/2026' }
];
const titulo = (id) => libros.find((l) => l.id === id).titulo;
const filaLibro = (t) => `<td class="min-w-[12rem]"><span class="font-semibold">${esc(titulo(t.libro))}</span><span class="block text-sm">${t.motivo}${t.cierre ? ` · ${t.cierre}` : ''}</span></td>`;
const ruta = (t, vista) => `<td class="whitespace-nowrap"><span class="font-mono">${t.org} → ${t.dst}</span><span class="block text-sm">${vista === 'red' ? `Llegada: ${t.llegada ?? '—'}` : t.dst === MI ? 'Entrante' : t.org === MI ? 'Saliente' : 'Otras sucursales'}</span></td>`;

function accionesEncargado(t) {
  const b = (txt, clase = '', extra = '') => `<form method="get" action=""><input type="hidden" name="trasladoId" value="${t.id}"><button class="btn btn-sm ${clase} whitespace-nowrap" aria-label="${txt} el traslado ${t.id}">${txt}</button>${extra}</form>`;
  if (t.org === MI && t.estado === 'solicitado') return `<div class="flex flex-wrap gap-1.5">${b('Aprobar', 'btn-primary')}<details class="bh-motivo"><summary class="btn btn-sm btn-outline">Rechazar</summary><form method="get" action="" class="bh-caja mt-1 space-y-2 w-64"><input type="hidden" name="trasladoId" value="${t.id}"><label class="flex flex-col gap-1 text-sm"><span class="font-medium">Motivo del rechazo</span><input name="motivo" class="input input-sm w-full" required maxlength="200"></label><button class="btn btn-sm btn-error">Rechazar ${t.id}</button></form></details>${b('Cancelar', 'btn-ghost')}</div>`;
  if (t.org === MI && t.estado === 'aprobado') return `<div class="flex flex-wrap gap-1.5">${b('Despachar', 'btn-primary')}${b('Cancelar', 'btn-ghost')}</div>`;
  if (t.dst === MI && t.estado === 'en-transito') return b('Recibir', 'btn-primary');
  return '<span class="text-sm bh-suave">Sin acciones</span>';
}

const filtroTraslados = (conDireccion) => [
  { campo: 'estado', titulo: 'Estado', opciones: Object.entries(ESTADO_TRASLADO).map(([k, v]) => [k, v[2], ` ${v[2]} `]) },
  ...(conDireccion ? [{ campo: 'direccion', titulo: 'Dirección', opciones: [['entrante', 'Entrantes (hacia Ayacucho)', 'Entrante'], ['saliente', 'Salientes (desde Ayacucho)', 'Saliente']] }] : [
    { campo: 'origen', titulo: 'Origen', tipo: 'lista', opciones: sucursales.map((s) => [s.codigo, s.nombre, `${s.codigo} →`]) },
    { campo: 'destino', titulo: 'Destino', tipo: 'lista', opciones: sucursales.map((s) => [s.codigo, s.nombre, `→ ${s.codigo}`]) }])
];

// ---------- sucursal-resumen ----------
export function sucursalResumen() {
  const porPreparar = 4, porAtender = TRASLADOS.filter((t) => (t.org === MI && ['solicitado', 'aprobado'].includes(t.estado)) || (t.dst === MI && t.estado === 'en-transito')).length;
  const alertas = [
    ['aviso', 'reloj', 'El pedido BH-2026-000123 espera el traslado TR-0148 para poder prepararse.', 'Ver traslado', 'sucursal-traslados.html?q=TR-0148'],
    ['info', 'camion', 'Llegó (en tránsito) 4 × Aves sin nido desde Lima Centro: recíbelo al llegar.', 'Recibir', 'sucursal-traslados.html?q=TR-0148'],
    ['info', 'traslado', 'Trujillo solicita 3 × Los ríos profundos: pendiente de tu aprobación.', 'Revisar', 'sucursal-traslados.html?q=TR-0147'],
    ...existencias.filter((e) => e.vendible === 0 && e.fisico > 0).map((e) => ['error', 'agotado', `${esc(e.l.titulo)}: todo el stock está reservado (vendible 0).`, 'Ver inventario', 'sucursal-inventario.html']),
    ...existencias.filter((e) => e.vendible > 0 && e.vendible <= 2).map((e) => ['aviso', 'aviso', `${esc(e.l.titulo)}: quedan ${e.vendible} vendibles.`, 'Ver inventario', 'sucursal-inventario.html'])
  ];
  const cuerpo = `
${cabeza('Sucursal Ayacucho', 'Lo que necesita tu atención hoy. Solo ves y modificas el stock de tu sucursal.')}
<section aria-label="Cifras de hoy" class="bh-kpis">
  ${kpi('Stock físico', num(tot('fisico')), 'Ejemplares en la sucursal', ic('cajas'))}
  ${kpi('Reservado', num(tot('reservado')), 'Para pedidos en curso', ic('candado'))}
  ${kpi('Vendible', num(tot('vendible')), 'Físico menos reservado', ic('exito'))}
  ${kpi('Pedidos por preparar', num(porPreparar), 'Confirmados o en preparación', ic('bandeja'))}
  ${kpi('Traslados por atender', num(porAtender), 'Con una acción tuya pendiente', ic('traslado'))}
</section>
<div class="grid xl:grid-cols-[minmax(0,1fr)_20rem] gap-6 mt-8">
  <section aria-labelledby="h-alertas"><h2 id="h-alertas" class="bh-subtitulo mb-3">Alertas</h2>
    <ul class="space-y-2">${alertas.map(([tipo, i, txt, acc, h]) => `<li class="bh-caja flex flex-wrap items-center gap-3">${chip(tipo, i, tipo === 'error' ? 'Urgente' : tipo === 'aviso' ? 'Atención' : 'Aviso')}<span class="flex-1 min-w-[12rem]">${txt}</span><a class="btn btn-sm btn-outline" href="${h}">${acc}</a></li>`).join('')}</ul>
  </section>
  <section aria-labelledby="h-rapidos"><h2 id="h-rapidos" class="bh-subtitulo mb-3">Accesos rápidos</h2>
    <ul class="grid gap-2">${[['ajustes', 'Ajustar inventario', 'Merma, daño o corrección de conteo.', 'sucursal-ajustes.html'], ['bandeja', 'Preparar pedidos', `${porPreparar} por preparar.`, 'sucursal-pedidos-de-recojo.html'], ['traslado', 'Pedir mercadería', 'Solicita un traslado a otra sucursal.', 'sucursal-traslado-nuevo.html']].map(([i, t, d, h]) => `<li><a class="bh-acceso" href="${h}">${ic(i, 'size-6')}<span><span class="font-semibold block">${t}</span><span class="text-sm bh-suave">${d}</span></span></a></li>`).join('')}</ul>
  </section>
</div>`;
  return g('sucursal-resumen', 'Sucursal Ayacucho', 'encargado', 'sucursal-resumen', cuerpo, [
    ['Sin alertas', estado({ icono: 'exito', titulo: 'Todo en orden', mensaje: 'No hay alertas de stock ni traslados pendientes.' })],
    ['Error', alerta('error', '', 'No pudimos cargar el resumen de Ayacucho.', { extra: `<a class="btn btn-sm mt-2" href="">${ic('reintentar', 'size-4')}Reintentar</a>` })]
  ]);
}

// ---------- sucursal-inventario ----------
export function sucursalInventario() {
  const filas = existencias.map((e) => `<tr><td class="min-w-[13rem]"><span class="font-semibold">${esc(e.l.titulo)}</span><span class="block text-sm">${esc(e.l.autor)} · ISBN ${e.l.impreso.isbn}</span></td><td class="tabular-nums text-right">${e.fisico}</td><td class="tabular-nums text-right">${e.reservado}</td><td class="tabular-nums text-right font-semibold">${e.vendible}</td><td class="tabular-nums text-right">${e.vendidos}</td><td>${chip(...ESTADO_STOCK[e.estadoStock])}</td><td><a class="btn btn-sm btn-outline whitespace-nowrap" href="sucursal-ajustes.html?edicion=${e.l.impreso.isbn}" aria-label="Ajustar ${esc(e.l.titulo)}">Ajustar</a></td></tr>`);
  const cuerpo = `
${cabeza('Inventario · Ayacucho', 'Solo libros impresos. Los digitales no tienen stock físico: se gestionan en el catálogo.')}
<section aria-label="Totales de la sucursal" class="bh-kpis mb-6">
  ${kpi('Stock físico', num(tot('fisico')))}${kpi('Reservado', num(tot('reservado')))}${kpi('Vendible', num(tot('vendible')))}${kpi('Vendidos (30 días)', num(tot('vendidos')), 'Impresos de pedidos pagados, sin anulados')}
</section>
${tablaBuscable({ buscar: { id: 'buscar-existencias', etiqueta: 'Buscar en el inventario', placeholder: 'Buscar título, autor o ISBN', items: 'títulos', item: 'título', porPagina: 8, filtros: [{ campo: 'estado', titulo: 'Estado del stock', opciones: [['sin-stock', 'Sin vendible'], ['bajo', 'Stock bajo'], ['normal', 'Normal']] }] }, sugerir: [0], aria: 'Inventario de Ayacucho (se desplaza en horizontal)', caption: 'Inventario de Ayacucho', cols: ['Título', { t: 'Físico', clase: 'text-right' }, { t: 'Reservado', clase: 'text-right' }, { t: 'Vendible', clase: 'text-right' }, { t: 'Vendidos (30 d)', clase: 'text-right' }, 'Estado', { t: '<span class="sr-only">Ajustar</span>' }], filas })}
<p class="text-sm bh-suave mt-4">Stock bajo: 1 o 2 vendibles. Sin vendible: 0 (puede haber unidades reservadas).</p>`;
  return g('sucursal-inventario', 'Inventario · Ayacucho', 'encargado', 'sucursal-inventario', cuerpo, [
    ['Otra sucursal (403)', estado({ icono: 'candado', titulo: '403 · Fuera de tu alcance', mensaje: 'Tu cuenta solo accede a Ayacucho. El intento de ver otra sucursal se rechazó y quedó registrado en la auditoría.', acciones: '<a class="btn btn-sm" href="sucursal-inventario.html">Volver a mi inventario</a>' })],
    ['Administración central', `<label class="flex flex-col gap-1 max-w-xs"><span class="font-medium">Sucursal</span><select class="select w-full">${sucursales.map((s) => `<option${s.codigo === MI ? ' selected' : ''}>${s.nombre}</option>`).join('')}</select></label><p class="text-sm mt-2">Como administración central puedes ajustar el stock de cualquier sucursal; la auditoría registra cuál.</p>`],
    ['Sin títulos', estado({ icono: 'cajas', titulo: 'Sin títulos', mensaje: 'Esta sucursal todavía no tiene títulos registrados.' })],
    ['Error', alerta('error', '', 'No pudimos leer el inventario de Ayacucho.')]
  ]);
}

// ---------- sucursal-ajustes (ajustar e historial) ----------
const MOTIVOS = [['merma', 'Merma', 'Se perdieron unidades (robo, extravío, desgaste). Solo descuenta.'], ['danio', 'Producto dañado', 'Unidades que ya no se pueden vender. Solo descuenta.'], ['correccion-de-conteo', 'Corrección de conteo', 'Contaste los ejemplares y el sistema no coincide. Indica cuántos hay realmente.']];
const AJUSTES = [
  ['28/11/2026 10:14', 'aves-sin-nido', 'Producto dañado', 'Encargado de Ayacucho (EncargadoDeSucursal)', 19, 18, 'Tapa mojada'],
  ['27/11/2026 18:02', 'los-rios-profundos', 'Corrección de conteo', 'Encargado de Ayacucho (EncargadoDeSucursal)', 8, 9, 'Conteo de cierre'],
  ['26/11/2026 09:40', 'conversacion-en-la-catedral', 'Devolución', 'Sistema (devolución de cliente)', 9, 10, '—'],
  ['24/11/2026 16:25', 'trilce', 'Merma', 'Encargado de Ayacucho (EncargadoDeSucursal)', 7, 6, 'Extravío en exhibición'],
  ['20/11/2026 11:00', 'aprende-csharp', 'Corrección de conteo', 'Administración Central (AdministradorCentral)', 10, 9, '—']
];
export function sucursalAjustes() {
  const e = existencias.find((x) => x.l.id === 'aves-sin-nido');
  const cuerpo = `
${cabeza('Ajustes · Ayacucho', 'Historial de ajustes con motivo y responsable. Cada movimiento queda en la auditoría y no se puede modificar.')}
<div class="grid xl:grid-cols-[24rem_minmax(0,1fr)] gap-6">
  <form method="get" action="" class="bh-caja space-y-4 h-fit bh-ajuste" aria-labelledby="h-ajustar"><h2 id="h-ajustar" class="bh-subtitulo">Ajustar inventario</h2>
    <label class="flex flex-col gap-1"><span class="font-medium">Libro (impreso)</span><select name="edicionId" class="select w-full">${existencias.map((x) => `<option value="${x.l.impreso.isbn}"${x === e ? ' selected' : ''}>${esc(x.l.titulo)} · físico ${x.fisico}, vendible ${x.vendible}</option>`).join('')}</select></label>
    <fieldset class="space-y-2"><legend class="font-medium mb-1">¿Qué pasó?</legend>${MOTIVOS.map(([v, t, d], i) => `<label class="bh-caja-suave flex items-start gap-3 cursor-pointer has-[:checked]:border-[var(--color-base-content)] has-[:checked]:border-2"><input type="radio" name="motivo" value="${v}" class="radio radio-sm mt-0.5"${i === 1 ? ' checked' : ''}><span><span class="font-semibold block">${t}</span><span class="text-sm">${d}</span></span></label>`).join('')}</fieldset>
    <label class="flex flex-col gap-1" data-bh-solo-descuento><span class="font-medium">Unidades a descontar (máximo ${e.vendible})</span><input type="number" name="cantidad" min="1" max="${e.vendible}" value="1" class="input w-32" inputmode="numeric"></label>
    <label class="flex flex-col gap-1" data-bh-solo-conteo><span class="font-medium">Conteo físico real (ejemplares que hay)</span><input type="number" name="conteoReal" min="${e.reservado}" class="input w-32" inputmode="numeric"></label>
    <label class="flex flex-col gap-1"><span class="font-medium">Nota (opcional)</span><input name="nota" maxlength="120" class="input w-full" aria-describedby="ayuda-nota-ajuste"><span id="ayuda-nota-ajuste" class="text-sm">Hasta 120 caracteres. No escribas datos personales.</span></label>
    <p class="text-sm bh-caja-suave" aria-live="polite">Físico ${e.fisico} → ${e.fisico - 1} · vendible ${e.vendible} → ${e.vendible - 1} (−1).</p>
    <button class="btn btn-primary">Descontar 1 unidad</button>
    <p class="text-sm bh-suave">Para recibir mercadería usa Traslados; las devoluciones de clientes reingresan solas, y la importación nueva la registra la administración central desde el Catálogo (solo entra a Lima). No hay ajustes que sumen por merma o daño.</p>
  </form>
  <section aria-labelledby="h-historial" class="min-w-0"><h2 id="h-historial" class="bh-subtitulo mb-3">Historial</h2>
    ${tablaBuscable({ buscar: { id: 'buscar-ajustes', etiqueta: 'Buscar en el historial de ajustes', placeholder: 'Título o nota', items: 'ajustes', item: 'ajuste', filtros: [{ campo: 'motivo', titulo: 'Motivo', opciones: [['merma', 'Merma'], ['danio', 'Producto dañado'], ['correccion', 'Corrección de conteo'], ['devolucion', 'Devolución']] }] }, sugerir: [1], aria: 'Historial de ajustes (se desplaza en horizontal)', caption: 'Historial de ajustes', cols: ['Fecha', 'Libro', 'Motivo', 'Responsable', { t: 'Físico', clase: 'text-right' }, 'Nota'],
      filas: AJUSTES.map(([f, l, m, r, a, p, n]) => `<tr><td class="whitespace-nowrap">${f}</td><td>${esc(titulo(l))}</td><td>${m}</td><td class="text-sm">${r}</td><td class="tabular-nums text-right whitespace-nowrap">${a} → ${p}</td><td class="text-sm">${n}</td></tr>`) })}
  </section>
</div>`;
  return g('sucursal-ajustes', 'Ajustes · Ayacucho', 'encargado', 'sucursal-ajustes', cuerpo, [
    ['Registrado', alerta('success', '', 'Ajuste registrado y auditado.')],
    ['Conteo menor que lo reservado', alerta('error', 'El conteo no puede ser menor que las 3 unidades reservadas.', 'Las reservan los pedidos BH-2026-000123 y BH-2026-000118. Resuelve esos pedidos antes de ajustar.')],
    ['Sin vendible', alerta('warning', '', 'No hay unidades vendibles para descontar: las 2 que quedan están reservadas para pedidos en curso. Si el libro realmente falta, primero resuelve esos pedidos.', { rol: 'status' })],
    ['Validación', `<ul class="list-disc pl-5 text-sm text-error space-y-1">${['Nada que descontar.', 'Escribe el conteo real.', 'Escribe cuántas unidades descontar.', 'Usa un número entero.', 'El conteo coincide con el sistema: no hay nada que ajustar.', 'Descuenta al menos 1 unidad.', 'Solo puedes descontar hasta 15 (las demás están reservadas).'].map((m) => `<li>${m}</li>`).join('')}</ul>`],
    ['Sin ajustes', estado({ icono: 'ajustes', titulo: 'Sin ajustes', mensaje: 'Aún no hay ajustes registrados con este filtro.' })]
  ]);
}

// ---------- sucursal-traslados ----------
export function sucursalTraslados() {
  const mios = TRASLADOS.filter((t) => t.org === MI || t.dst === MI);
  const cuerpo = `
${cabeza('Traslados · Ayacucho', 'Entrantes (hacia Ayacucho) y salientes (desde Ayacucho). Cada paso queda en la auditoría y avisa a origen y destino.', `<a class="btn btn-primary" href="sucursal-traslado-nuevo.html">${ic('mas', 'size-4')}Nueva solicitud</a>`)}
${alerta('success', '', 'TR-0141: recibido. Se notificó a origen y destino por WhatsApp.', { foco: true })}
<div class="mt-4">${tablaBuscable({ buscar: { id: 'buscar-traslados', etiqueta: 'Buscar traslados', placeholder: 'N.° de traslado, libro o pedido', items: 'traslados', item: 'traslado', filtros: filtroTraslados(true) }, sugerir: [0, 1], aria: 'Traslados de Ayacucho (se desplaza en horizontal)', caption: 'Traslados de Ayacucho', cols: ['N.°', 'Libro', { t: 'Cant.', clase: 'text-right' }, 'Ruta', 'Estado', 'Acciones'],
  filas: mios.map((t) => `<tr><td class="whitespace-nowrap"><span class="font-mono font-semibold">${t.id}</span><span class="block text-sm">${t.fecha}</span></td>${filaLibro(t)}<td class="tabular-nums text-right">${t.cant}</td>${ruta(t, 'mia')}<td> ${chip(...ESTADO_TRASLADO[t.estado])} <span class="block text-sm mt-1">Llegada: ${t.llegada ?? '—'}</span></td><td>${accionesEncargado(t)}</td></tr>`) })}</div>
<p class="text-sm bh-suave mt-4">Aprueba, rechaza o despacha el origen; recibe el destino. Un traslado vinculado a un pedido no se puede rechazar ni cancelar.</p>`;
  return g('sucursal-traslados', 'Traslados · Ayacucho', 'encargado', 'sucursal-traslados', cuerpo, [
    ['Sin stock para despachar', alerta('error', '', 'El origen (Ayacucho) no tiene stock vendible suficiente: 1 de 2.')],
    ['Reserva no confirmada (vinculado)', alerta('error', '', 'El origen (Lima Centro) no tiene la reserva confirmada del pedido por 4 unidad(es).')],
    ['Vinculado sin aprobar (48 h)', alerta('warning', '', 'TR-0148 está vinculado al pedido BH-2026-000123 y lleva 48 horas sin aprobarse.', { rol: 'status' })],
    ['Sin traslados', estado({ icono: 'traslado', titulo: 'Sin traslados', mensaje: 'Aún no hay traslados con este filtro.' })]
  ]);
}

export function sucursalTrasladoNuevo() {
  const cuerpo = `<nav aria-label="Migas de pan" class="text-sm mb-3"><a class="link" href="sucursal-traslados.html">← Volver a los traslados</a></nav>
${cabeza('Pedir mercadería a otra sucursal', 'La sucursal de origen aprueba y despacha; tú recibes cuando llegue. Destino: Ayacucho.')}
<form method="get" action="sucursal-traslados.html" class="bh-caja space-y-4 max-w-xl">
  <label class="flex flex-col gap-1"><span class="font-medium">Libro (impreso)</span><select name="edicionId" class="select w-full">${libros.filter((l) => l.impreso).map((l) => { const agotado = Object.values(l.impreso.stock).every((x) => x === 0); return `<option value="${l.impreso.isbn}"${agotado ? ' disabled' : ''}${l.id === 'tradiciones-peruanas' ? ' selected' : ''}>${esc(l.titulo)}${agotado ? ' (agotado en la red)' : ''}</option>`; }).join('')}</select></label>
  <label class="flex flex-col gap-1"><span class="font-medium">Sucursal de origen</span><select name="codigoDeOrigen" class="select w-full" aria-describedby="ayuda-origen">${sucursales.filter((s) => s.codigo !== MI).map((s) => `<option value="${s.codigo}">${s.nombre}</option>`).join('')}</select><span id="ayuda-origen" class="text-sm">Solo aparecen las sucursales que pueden enviarlo. No se muestra cuánto tiene cada una.</span></label>
  <label class="flex flex-col gap-1"><span class="font-medium">Cantidad</span><input type="number" name="cantidad" min="1" value="2" class="input w-32" inputmode="numeric" required></label>
  <label class="flex flex-col gap-1"><span class="font-medium">Motivo</span><input name="motivo" value="Reposición de stock" maxlength="200" class="input w-full"></label>
  <input type="hidden" name="codigoDeDestino" value="${MI}">
  <p class="text-sm">Fecha estimada de llegada: según la ruta (Lima Centro → Ayacucho, 2 días), o «por confirmar».</p>
  <div class="flex gap-2"><button class="btn btn-primary">Solicitar traslado</button><a class="btn btn-ghost" href="sucursal-traslados.html">Cancelar</a></div>
</form>`;
  return g('sucursal-traslado-nuevo', 'Pedir mercadería', 'encargado', 'sucursal-traslados', cuerpo, [
    ['Solicitado', alerta('success', '', 'TR-0149 solicitado. Se avisó a Lima Centro por WhatsApp.')],
    ['Cantidad mayor que lo vendible', alerta('error', '', 'La cantidad supera lo que el origen tiene vendible. Pide menos unidades o elige otra sucursal.')],
    ['Sin origen posible', estado({ icono: 'agotado', titulo: 'Este libro está agotado en toda la red.', mensaje: 'Ninguna sucursal tiene stock vendible.' })],
    ['Validación', alerta('error', '', 'Escribe cuántas unidades pides.')]
  ]);
}

// ---------- logistica-traslados (toda la red) ----------
export function logisticaTraslados() {
  const cuenta = (e) => TRASLADOS.filter((t) => t.estado === e).length;
  const accion = (t) => ['aprobado', 'en-transito'].includes(t.estado)
    ? (t.guia ? `<span class="text-sm">Guía ${t.guia}</span>` : `<details class="bh-motivo"><summary class="btn btn-sm btn-primary whitespace-nowrap">Registrar guía</summary><form method="get" action="" class="bh-caja mt-1 space-y-2 w-64"><input type="hidden" name="trasladoId" value="${t.id}"><label class="flex flex-col gap-1 text-sm"><span class="font-medium">N.° de guía</span><input name="guia" class="input input-sm w-full" required maxlength="40"></label><button class="btn btn-sm btn-primary">Guardar la guía de ${t.id}</button></form></details>`)
    : '<span class="text-sm bh-suave">—</span>';
  const cuerpo = `
${cabeza('Traslados nacionales', 'Seguimiento de todos los traslados entre sucursales. Logística registra la guía de cada despacho; aprobar y recibir lo hacen las sucursales.')}
<section aria-label="Traslados por estado" class="bh-kpis mb-6">${['solicitado', 'aprobado', 'en-transito', 'recibido', 'rechazado', 'cancelado'].map((e) => kpi(ESTADO_TRASLADO[e][2], num(cuenta(e)))).join('')}</section>
${tablaBuscable({ buscar: { id: 'buscar-traslados-red', etiqueta: 'Buscar traslados de la red', placeholder: 'N.° de traslado, libro o guía', items: 'traslados', item: 'traslado', filtros: filtroTraslados(false) }, sugerir: [0, 1], aria: 'Traslados de la red (se desplaza en horizontal)', caption: 'Traslados de la red', cols: ['N.°', 'Libro', { t: 'Cant.', clase: 'text-right' }, 'Ruta', 'Estado', 'Guía'],
  filas: TRASLADOS.map((t) => `<tr><td class="whitespace-nowrap"><span class="font-mono font-semibold">${t.id}</span><span class="block text-sm">${t.fecha}</span></td>${filaLibro(t)}<td class="tabular-nums text-right">${t.cant}</td>${ruta(t, 'red')}<td> ${chip(...ESTADO_TRASLADO[t.estado])} </td><td>${accion(t)}</td></tr>`) })}
<p class="text-sm bh-suave mt-4">Registrar la guía no cambia el estado del traslado. La guía se puede registrar mientras está aprobado o en tránsito.</p>`;
  return g('logistica-traslados', 'Traslados nacionales', 'logistica', 'logistica-traslados', cuerpo, [
    ['Guía registrada', alerta('success', '', 'Guía CA-55130 registrada.')],
    ['Validación', alerta('error', '', 'Escribe el número de guía.')],
    ['Sin traslados', estado({ icono: 'traslado', titulo: 'Sin traslados', mensaje: 'No hay traslados con este filtro.' })]
  ]);
}

// ---------- admin-sucursales (Sucursales y rutas) ----------
const ENCARGADOS = { LIM: 'Encargada de Lima Centro', AQP: 'Encargado de Arequipa', CUS: 'Sin encargado', AYA: 'Encargado de Ayacucho', TRU: 'Encargada de Trujillo', PIU: 'Encargada de Piura' };
const VENDIDOS_RED = { LIM: 412, AQP: 198, CUS: 176, AYA: tot('vendidos'), TRU: 141, PIU: 92 };
const RESERVADO_RED = { LIM: 14, AQP: 6, CUS: 9, AYA: tot('reservado'), TRU: 3, PIU: 2 };
const RUTAS = { 'LIM>AQP': 2, 'LIM>CUS': 3, 'LIM>AYA': 2, 'LIM>TRU': 1, 'LIM>PIU': 2, 'AQP>CUS': 2, 'CUS>AYA': 2, 'AYA>CUS': 2, 'TRU>PIU': 1, 'AYA>LIM': 2 };
export function adminSucursales() {
  const vendible = (c) => libros.reduce((a, l) => a + (l.impreso ? l.impreso.stock[c] : 0), 0);
  const datos = sucursales.map((s) => ({ s, vend: vendible(s.codigo), res: RESERVADO_RED[s.codigo], vendidos: VENDIDOS_RED[s.codigo] }));
  const suma = (k) => datos.reduce((a, d) => a + d[k], 0);
  const cuerpo = `
${cabeza('Sucursales y rutas', 'Cada sucursal es una fuente de stock. Sumar una nueva es registrar un dato: no requiere cambios de código ni de esquema.', `<a class="btn btn-primary" href="#nueva-sucursal">${ic('mas', 'size-4')}Nueva sucursal</a>`)}
${tablaBuscable({ buscar: { id: 'buscar-sucursales', etiqueta: 'Buscar sucursales', placeholder: 'Sucursal, código o región', items: 'sucursales', item: 'sucursal', filtros: [{ campo: 'encargado', titulo: 'Encargado', opciones: [['con', 'Con encargado', /Encargad[oa] de/], ['sin', 'Sin encargado']] }, { campo: 'recepcion', titulo: 'Fuente de recepción', opciones: [['si', 'Es la fuente de recepción', 'Fuente de recepción']] }] }, sugerir: [0, 1], aria: 'Sucursales (se desplaza en horizontal)', caption: 'Sucursales', cols: ['Sucursal', 'Región', 'Encargado', { t: 'Físico', clase: 'text-right' }, { t: 'Reservado', clase: 'text-right' }, { t: 'Vendible', clase: 'text-right' }, { t: 'Vendidos (30 d)', clase: 'text-right' }, { t: '<span class="sr-only">Inventario</span>' }],
  filas: datos.map(({ s, vend, res, vendidos }) => `<tr><th scope="row" class="font-normal min-w-[11rem]"><span class="font-semibold">${s.nombre}</span> <span class="font-mono text-sm">${s.codigo}</span><span class="block text-sm">WhatsApp ${s.contacto}</span>${s.codigo === 'LIM' ? `<span class="block mt-1">${chip('info', 'bandeja', 'Fuente de recepción')}</span>` : ''}</th><td>${s.region}</td><td class="text-sm">${ENCARGADOS[s.codigo]}</td><td class="tabular-nums text-right">${vend + res}</td><td class="tabular-nums text-right">${res}</td><td class="tabular-nums text-right">${vend}</td><td class="tabular-nums text-right">${vendidos}</td><td><a class="btn btn-sm btn-outline whitespace-nowrap" href="sucursal-inventario.html" aria-label="Ver inventario de ${s.nombre}">Ver inventario</a></td></tr>`) })}
<dl class="bh-caja-suave mt-4 grid grid-cols-2 sm:grid-cols-4 gap-3 text-sm"><div><dt class="font-semibold">Red nacional · físico</dt><dd class="font-display text-2xl">${num(suma('vend') + suma('res'))}</dd></div><div><dt class="font-semibold">Reservado</dt><dd class="font-display text-2xl">${num(suma('res'))}</dd></div><div><dt class="font-semibold">Vendible</dt><dd class="font-display text-2xl">${num(suma('vend'))}</dd></div><div><dt class="font-semibold">Vendidos (30 d)</dt><dd class="font-display text-2xl">${num(suma('vendidos'))}</dd></div></dl>
<p class="text-sm bh-suave mt-3 max-w-3xl">Vendidos: unidades de impresos de pedidos pagados en los últimos 30 días, sin anulados. Un pedido a domicilio cuenta para la sucursal que despacha; uno de recojo, para la que lo entrega. Los traslados de reposición entre sucursales no son ventas.</p>

<div class="grid xl:grid-cols-2 gap-6 mt-10">
  <section aria-labelledby="h-recepcion" class="bh-caja space-y-3"><h2 id="h-recepcion" class="bh-subtitulo">Fuente de recepción</h2>
    <p>Los ingresos de mercadería entran solo a la fuente de recepción y desde ahí se reparten por traslados. Hoy es <strong>Lima Centro</strong>.</p>
    <form method="get" action="" class="flex flex-wrap items-end gap-2"><label class="flex flex-col gap-1"><span class="font-medium text-sm">Designar otra fuente</span><select name="codigo" class="select select-sm">${sucursales.map((s) => `<option value="${s.codigo}"${s.codigo === 'LIM' ? ' selected' : ''}>${s.nombre}</option>`).join('')}</select></label><button class="btn btn-sm">Designar</button></form>
    <p class="text-sm bh-suave">Solo puede haber una. El cambio queda en la auditoría.</p>
  </section>
  <section aria-labelledby="h-nueva" id="nueva-sucursal" class="bh-caja space-y-3"><h2 id="h-nueva" class="bh-subtitulo">Nueva sucursal</h2>
    <form method="get" action="" class="grid sm:grid-cols-2 gap-3">
      <label class="flex flex-col gap-1 text-sm"><span class="font-medium">Código *</span><input name="codigo" class="input input-sm w-full font-mono" maxlength="5" required></label>
      <label class="flex flex-col gap-1 text-sm"><span class="font-medium">Nombre *</span><input name="nombre" class="input input-sm w-full" required></label>
      <label class="flex flex-col gap-1 text-sm"><span class="font-medium">Región *</span><input name="region" class="input input-sm w-full" required></label>
      <label class="flex flex-col gap-1 text-sm"><span class="font-medium">WhatsApp de notificación *</span><input name="contactoDeNotificacion" class="input input-sm w-full" inputmode="numeric" required></label>
      <p class="text-sm sm:col-span-2">La sucursal nace sin stock. Después se le asigna un encargado en «Usuarios y roles».</p>
      <div class="sm:col-span-2"><button class="btn btn-primary btn-sm">Registrar sucursal</button></div>
    </form>
  </section>
</div>

<section aria-labelledby="h-rutas" class="mt-10"><h2 id="h-rutas" class="bh-subtitulo mb-1">Rutas</h2>
  <p class="text-sm bh-suave mb-3">Plazo en días de cada ruta, en un sentido (origen → destino). Sin ruta, la llegada de un traslado queda «por confirmar».</p>
  ${tabla({ aria: 'Rutas entre sucursales en días (se desplaza en horizontal)', caption: 'Rutas: filas = origen, columnas = destino, en días', cols: ['Origen \\ destino', ...sucursales.map((s) => ({ t: s.codigo, clase: 'text-center' }))], filas: sucursales.map((o) => `<tr><th scope="row" class="font-normal whitespace-nowrap">${o.nombre}</th>${sucursales.map((d) => `<td class="text-center tabular-nums">${o.codigo === d.codigo ? '<span aria-label="No aplica">—</span>' : RUTAS[`${o.codigo}>${d.codigo}`] ? `${RUTAS[`${o.codigo}>${d.codigo}`]} d` : '<span class="bh-suave text-sm">sin ruta</span>'}</td>`).join('')}</tr>`) })}
  <form method="get" action="" class="bh-caja-suave flex flex-wrap items-end gap-3 mt-4" aria-label="Definir una ruta"><label class="flex flex-col gap-1 text-sm"><span class="font-medium">Origen</span><select name="origen" class="select select-sm">${sucursales.map((s) => `<option value="${s.codigo}">${s.nombre}</option>`).join('')}</select></label><label class="flex flex-col gap-1 text-sm"><span class="font-medium">Destino</span><select name="destino" class="select select-sm">${sucursales.map((s, i) => `<option value="${s.codigo}"${i === 3 ? ' selected' : ''}>${s.nombre}</option>`).join('')}</select></label><label class="flex flex-col gap-1 text-sm"><span class="font-medium">Días (más de 0)</span><input type="number" name="dias" min="1" class="input input-sm w-24"></label><button class="btn btn-sm">Guardar la ruta</button></form>
</section>`;
  return g('admin-sucursales', 'Sucursales y rutas', 'admin', 'admin-sucursales', cuerpo, [
    ['Registrada', alerta('success', '', 'Sucursal registrada como fuente de stock.')],
    ['Validación', alerta('error', '', 'Completa nombre, región y un WhatsApp válido.')],
    ['Nombre repetido', alerta('error', '', 'Ya existe una sucursal con ese nombre.')],
    ['Ruta inválida', alerta('error', '', 'Una ruta no puede ir de una sucursal hacia sí misma y sus días deben ser más de 0.')]
  ]);
}
