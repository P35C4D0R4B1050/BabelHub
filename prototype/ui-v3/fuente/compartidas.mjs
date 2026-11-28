// Vistas compartidas entre la tienda y la gestión (como en la aplicación):
// lista y detalle de pedidos (Views/Shared/Pedidos) y lista y detalle de devoluciones (Areas/Tienda/Views/Devoluciones).
import { libro } from './datos.mjs';
import { ic, chip, esc, soles, tabla, paginacion, alerta, nombreSucursal } from './base.mjs';

export const ESTADOS_PEDIDO = {
  confirmado: ['info', 'reloj', 'Confirmado'], transito: ['info', 'camion', 'En tránsito'], recibido: ['info', 'bandeja', 'Recibido en la sucursal'],
  preparacion: ['info', 'reloj', 'En preparación'], listo: ['exito', 'sucursal', 'Listo para recojo'], despachado: ['info', 'camion', 'Despachado'],
  entregado: ['exito', 'exito', 'Entregado'], norecogido: ['aviso', 'aviso', 'No recogido'], anulado: ['error', 'candado', 'Anulado']
};
export const chipPedido = (e) => chip(...ESTADOS_PEDIDO[e]);

const FILTROS = ['Todos', 'Confirmados', 'En tránsito', 'Recibidos', 'En preparación', 'Listos para recojo', 'Despachados', 'Entregados', 'No recogidos', 'Anulados'];

export const PEDIDOS = [
  { id: 'BH-2026-000123', fecha: '27/11/2026 18:40', lineas: 5, estado: 'preparacion', entrega: 'Entrega a domicilio', sucs: ['AYA', 'CUS'], total: 918.5 },
  { id: 'BH-2026-000118', fecha: '24/11/2026 10:12', lineas: 2, estado: 'listo', entrega: 'Recojo en sucursal', sucs: ['AYA'], total: 87.9 },
  { id: 'BH-2026-000101', fecha: '20/11/2026 16:05', lineas: 1, estado: 'transito', entrega: 'Recojo en sucursal', sucs: ['AQP'], total: 64.9 },
  { id: 'BH-2026-000097', fecha: '18/11/2026 09:30', lineas: 3, estado: 'entregado', entrega: 'Entrega a domicilio', sucs: ['TRU', 'PIU'], total: 212.0 },
  { id: 'BH-2026-000090', fecha: '15/11/2026 21:14', lineas: 1, estado: 'entregado', entrega: 'Digital', sucs: [], total: 14.9 },
  { id: 'BH-2026-000085', fecha: '12/11/2026 12:02', lineas: 2, estado: 'anulado', entrega: 'Recojo en sucursal', sucs: ['LIM'], total: 93.9 }
];

// modo: 'tienda' (nombres de sucursal) | 'personal' (códigos)
export function listaPedidos({ modo = 'tienda', filas = PEDIDOS, hrefDetalle = 'tienda-pedido-detalle.html' } = {}) {
  const atiende = (p) => p.sucs.length ? `<span class="block text-sm">Atiende: ${p.sucs.map((s) => (modo === 'tienda' ? nombreSucursal(s) : s)).join(', ')}</span>` : '';
  return `<nav aria-label="Filtrar por estado" class="flex flex-wrap gap-1.5 mb-4">${FILTROS.map((f, i) => `<a class="btn btn-sm ${i === 0 ? 'btn-primary' : 'btn-ghost border-[var(--bh-linea)]'}" href=""${i === 0 ? ' aria-current="page"' : ''}>${f}</a>`).join('')}</nav>
<p class="text-sm mb-2">${filas.length} pedidos</p>
${tabla({ aria: 'Pedidos (se desplaza horizontalmente)', caption: 'Pedidos', cols: ['Pedido', 'Estado', 'Entrega', { t: 'Total', clase: 'text-right' }, { t: '<span class="sr-only">Detalle</span>' }], filas: filas.map((p) => `<tr id="pedido-${p.id}"><td><span class="font-semibold">${p.id}</span><span class="block text-sm">${modo === 'tienda' ? p.fecha.slice(0, 10) : p.fecha} · ${p.lineas} ${p.lineas === 1 ? 'línea' : 'líneas'}</span></td><td>${chipPedido(p.estado)}</td><td>${p.entrega}${atiende(p)}</td><td class="text-right tabular-nums whitespace-nowrap">${soles(p.total)}</td><td><a class="btn btn-sm btn-outline whitespace-nowrap" href="${hrefDetalle}" aria-label="Ver el pedido ${p.id}">Ver el pedido</a></td></tr>`) })}
${paginacion(1, 1)}`;
}

// Líneas del pedido BH-2026-000123: dos sucursales, una línea anulada (anulación parcial) y un digital
const LINEAS = [
  { id: 'a1', libro: 'los-rios-profundos', formato: 'impreso', suc: 'AYA', cant: 2, estado: 'preparacion' },
  { id: 'a2', libro: 'aves-sin-nido', formato: 'impreso', suc: 'AYA', cant: 20, estado: 'preparacion' },
  { id: 'a3', libro: 'aves-sin-nido', formato: 'impreso', suc: 'AYA', cant: 4, estado: 'confirmado', nota: 'Traslado en preparación, llega el 30/11/2026' },
  { id: 'a4', libro: 'los-rios-profundos', formato: 'impreso', suc: 'CUS', cant: 1, estado: 'anulado', nota: 'Anulado el 28/11/2026' },
  { id: 'a5', libro: 'trilce', formato: 'digital', suc: null, cant: 1, estado: 'entregado', nota: 'Disponible en tu biblioteca' }
];

// modo: 'tienda' | 'admin' | 'sucursal' | 'logistica'
export function detallePedido({ modo = 'tienda', volver = 'tienda-mis-pedidos.html', aviso = '' } = {}) {
  const personal = modo !== 'tienda';
  const acciones = modo === 'sucursal' || modo === 'logistica';
  const lineas = modo === 'sucursal' ? LINEAS.filter((x) => x.suc === 'AYA') : LINEAS;
  const fila = (x) => {
    const l = libro(x.libro), p = l[x.formato].precio;
    const suc = x.suc ? (personal ? x.suc : nombreSucursal(x.suc)) : '';
    const operable = acciones && x.formato === 'impreso' && x.estado !== 'anulado';
    return `<tr id="linea-${x.id}">${acciones ? `<td>${operable ? `<input type="checkbox" name="lineaIds" value="${x.id}" form="operar-lineas" class="checkbox checkbox-sm" aria-label="Elegir ${esc(l.titulo)}">` : ''}</td>` : ''}
      <td class="min-w-[14rem]"><span class="font-semibold">${esc(l.titulo)}</span><span class="block text-sm">${x.formato === 'impreso' ? 'Libro impreso' : 'Libro digital'} · ISBN ${l[x.formato].isbn}${personal && x.suc ? ` · Sucursal de origen ${x.suc}` : ''}</span>${x.suc ? `<span class="block text-sm font-medium">Atiende: ${suc}</span>` : ''}</td>
      <td class="tabular-nums">${x.cant}</td>
      <td class="text-right whitespace-nowrap"><span class="tabular-nums">${soles(p * x.cant)}</span><span class="block text-sm">${soles(p)} c/u</span></td>
      <td>${chipPedido(x.estado)}${x.nota ? `<span class="block text-sm mt-1">${x.nota}</span>` : ''}</td></tr>`;
  };
  const contacto = modo === 'sucursal' ? '' : `<div class="bh-caja"><h3 class="font-semibold mb-2">Entrega a domicilio</h3><dl class="bh-datos text-sm"><dt>Nombre</dt><dd>Lectora de Ejemplo</dd><dt>Teléfono</dt><dd>987 654 321</dd><dt>Dirección</dt><dd>Jr. Ejemplo 456</dd><dt>Región</dt><dd>Ayacucho</dd></dl></div>`;
  const resumen = `<aside aria-label="Resumen del pedido" class="space-y-4">
    <div class="bh-caja-suave"><h2 class="bh-subtitulo mb-3">Resumen</h2><dl class="space-y-1.5">
      <div class="flex justify-between gap-3"><dt>Entrega</dt><dd>Entrega a domicilio</dd></div>
      ${modo === 'sucursal' ? '' : `<div class="flex justify-between gap-3"><dt>Envío</dt><dd class="tabular-nums">${soles(60)}</dd></div>`}
      <div class="flex justify-between gap-3 border-t border-[var(--bh-linea)] pt-2 font-semibold"><dt>Total</dt><dd class="font-display text-2xl">${soles(918.5)}</dd></div></dl></div>
    ${contacto}
  </aside>`;
  return `<nav aria-label="Migas de pan" class="text-sm mb-3"><a class="link" href="${volver}">← Volver a la lista</a></nav>
<p class="text-sm">Pedido del 27/11/2026</p>
<div class="flex flex-wrap items-center gap-3 mb-5"><h1 class="bh-titulo">BH-2026-000123</h1>${chipPedido('preparacion')}</div>
${aviso}
<div class="grid xl:grid-cols-[minmax(0,1fr)_20rem] gap-6 mt-4">
  <section aria-labelledby="h-libros" class="min-w-0 space-y-4">
    <h2 id="h-libros" class="bh-subtitulo">Libros del pedido</h2>
    ${tabla({ aria: 'Libros del pedido (se desplaza horizontalmente)', caption: 'Libros del pedido', cols: [...(acciones ? [{ t: '<span class="sr-only">Elegir</span>' }] : []), 'Libro', 'Cant.', { t: 'Importe', clase: 'text-right' }, 'Estado'], filas: lineas.map(fila) })}
    ${acciones ? `<form id="operar-lineas" method="get" action="" class="bh-caja-suave flex flex-wrap items-center gap-2"><span class="font-medium mr-1">Con las líneas elegidas:</span>
      <button class="btn btn-sm" formaction="">${ic('reloj', 'size-4')}Preparar</button>
      <button class="btn btn-sm" formaction="">${ic(modo === 'sucursal' ? 'sucursal' : 'bandeja', 'size-4')}Marcar listas</button>
      ${modo === 'sucursal' ? `<button class="btn btn-sm btn-primary" formaction="">${ic('exito', 'size-4')}Entregar</button>` : ''}</form>` : ''}
    ${modo === 'tienda' ? `<div id="envios-del-pedido">${seguimiento(false)}</div>
    <div class="flex flex-wrap gap-3 items-start"><details class="bh-caja max-w-xl"><summary class="cursor-pointer font-semibold">Cancelar el pedido</summary><p class="mt-2 text-sm">Se cancela todo el pedido y se te reembolsa el total. Esta acción no se puede deshacer.</p><form method="get" action="" class="mt-3"><button class="btn btn-error btn-sm">Sí, cancelar el pedido</button></form></details><a class="btn btn-outline" href="tienda-devolver.html">${ic('devolver', 'size-4')}Devolver libros</a></div>` : ''}
    ${modo === 'admin' ? `<details class="bh-caja max-w-xl"><summary class="cursor-pointer font-semibold">Anular el pedido</summary><form method="get" action="" class="mt-3 space-y-3"><label class="flex flex-col gap-1"><span class="font-medium">Motivo</span><select name="motivo" class="select w-full"><option>Pago duplicado</option><option>No recogido</option><option>Otro</option></select></label><p class="text-sm">Se liberan las reservas, se revoca el acceso a los libros digitales y se reembolsa lo que corresponda.</p><button class="btn btn-error btn-sm">Anular el pedido</button></form></details>
    <p><a class="link" href="admin-reembolsos.html">Ver los reembolsos pendientes de la plataforma</a></p>` : ''}
  </section>
  ${resumen}
</div>`;
}

// Seguimiento de envíos (fragmento del detalle o página propia)
export const seguimiento = (pagina = true) => `<section aria-labelledby="envio-titulo" aria-live="polite" class="space-y-3">
  ${pagina ? '' : ''}<h2 id="envio-titulo" class="bh-subtitulo">Envío</h2>
  <div class="grid sm:grid-cols-2 gap-3">
    <article class="bh-caja space-y-1.5">${chip('info', 'camion', 'En reparto')}<p class="text-sm">Tu paquete ya salió a reparto.</p><p class="text-sm">Despacha desde: AYA</p><p class="text-sm">Guía SIM-0004521 · Operador simulado</p></article>
    <article class="bh-caja space-y-1.5">${chip('error', 'candado', 'Cancelado')}<p class="text-sm">Este envío se canceló.</p><p class="text-sm">Despacha desde: CUS</p></article>
  </div>
</section>`;

// ---------- Devoluciones ----------
export const ESTADOS_DEV = { solicitada: ['info', 'reloj', 'Solicitada'], aprobada: ['exito', 'exito', 'Aprobada'], rechazada: ['error', 'candado', 'Rechazada'], recibida: ['info', 'sucursal', 'Recibida'], reembolsada: ['exito', 'exito', 'Reembolsada'] };
const DEVS = [
  { id: '7f3a91c2', pedido: 'BH-2026-000097', tipo: 'Libro impreso', suc: 'TRU', reporte: false, lineas: [['solicitada', '1 × S/ 54,00']], fecha: '26/11/2026' },
  { id: '2b88d0e4', pedido: 'BH-2026-000090', tipo: 'Libro digital', suc: null, reporte: true, lineas: [['aprobada', '1 × S/ 14,90 · reembolso pendiente']], fecha: '22/11/2026' },
  { id: 'c4019a7d', pedido: 'BH-2026-000071', tipo: 'Libro impreso', suc: 'AYA', reporte: false, lineas: [['reembolsada', '2 × S/ 29,90'], ['rechazada', '1 × S/ 45,00']], fecha: '10/11/2026' }
];

export function listaDevoluciones({ href = 'tienda-devolucion-detalle.html', filas = DEVS } = {}) {
  return `<p class="text-sm mb-2">${filas.length} devoluciones</p>
${tabla({ aria: 'Devoluciones (se desplaza en horizontal)', caption: 'Devoluciones', cols: ['Devolución', 'Tipo', 'Estado de los libros', 'Fecha'], filas: filas.map((d) => `<tr id="devolucion-${d.id}"><td><a class="link font-semibold font-mono" href="${href}">${d.id}</a><span class="block text-sm">Pedido ${d.pedido}</span></td><td>${d.tipo}${d.reporte ? ' · reporte de archivo' : ''}${d.suc ? ` · ${d.suc}` : ''}</td><td class="space-y-1">${d.lineas.map(([e, t]) => `<div class="flex flex-wrap items-center gap-2">${chip(...ESTADOS_DEV[e])}<span class="text-sm">${t}</span></div>`).join('')}</td><td class="whitespace-nowrap">${d.fecha}</td></tr>`) })}
${paginacion(1, 1)}`;
}

export function detalleDevolucion({ modo = 'tienda', volver = 'tienda-devoluciones.html' } = {}) {
  const acciones = modo === 'tienda' ? '' : `<div class="bh-caja-suave flex flex-wrap gap-2"><form method="get" action=""><button class="btn btn-primary btn-sm">${ic('exito', 'size-4')}Aprobar</button></form><form method="get" action=""><button class="btn btn-outline btn-sm">${ic('candado', 'size-4')}Rechazar</button></form><form method="get" action=""><button class="btn btn-sm" disabled title="Disponible cuando esté aprobada">${ic('sucursal', 'size-4')}Confirmar recepción</button></form></div>`;
  return `<h1 class="bh-titulo">Devolución 7f3a91c2</h1>
<p class="mt-1">Libro impreso · Pedido BH-2026-000097 · 26/11/2026 10:24 (hora de Lima) · Sucursal receptora: TRU</p>
<p class="mt-2"><a class="link" href="${volver}">Volver a la lista</a></p>
<div class="grid lg:grid-cols-2 gap-6 mt-6">
  <section aria-labelledby="h-motivo" class="bh-caja"><h2 id="h-motivo" class="bh-subtitulo mb-2">Motivo</h2><p class="bh-descripcion">El libro llegó con varias páginas dobladas y la tapa rayada.
Prefiero devolverlo.</p></section>
  <section aria-labelledby="h-libros-dev" class="space-y-3"><h2 id="h-libros-dev" class="bh-subtitulo">Libros</h2>
    <article class="bh-caja flex flex-wrap items-center justify-between gap-2">${chip(...ESTADOS_DEV.solicitada)}<span class="tabular-nums">1 × ${soles(54)}</span></article>
    ${acciones}
  </section>
</div>`;
}

export const avisosDevolucion = () => [
  ['Solicitud registrada', alerta('success', '', 'Tu solicitud quedó registrada. Te avisaremos cuando cambie de estado.')],
  ['Motivo eliminado', `<p class="text-sm">El motivo se eliminó por la política de privacidad (pasaron dos años o la cuenta se canceló).</p>`],
  ['Reembolso pendiente', alerta('warning', '', 'El reembolso está pendiente de la confirmación de la pasarela de pago. Se reintentará solo.', { rol: 'status' })]
];
