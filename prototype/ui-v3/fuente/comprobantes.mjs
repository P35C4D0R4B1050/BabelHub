// Comprobantes de demostración (boleta y factura) con QR, decididos para v0.1.4.
// Todo es ficticio y lleva a la vista «Documento de demostración, sin valor tributario»: sin marcas ni leyendas de otras
// librerías y sin resoluciones ni sellos de SUNAT. El QR lleva la dirección de verificación de cada comprobante.
import { libro } from './datos.mjs';
import { ic, chip, esc, soles, pagina, estado, noDisponible, alerta, qrSvg, logoSvg, nombreSucursal, tablaBuscable } from './base.mjs';
import { COMPRA, SUBTOTAL, ENVIO, TOTAL } from './tienda-comprar.mjs';

export const DOMINIO = 'https://babelhub.ejemplo.test';
export const RUC_EMISOR = '00000000000';
const verificacion = (serie) => `${DOMINIO}/comprobantes/${serie}`;

// Importe en letras (hasta 999 999,99)
const U = ['', 'UNO', 'DOS', 'TRES', 'CUATRO', 'CINCO', 'SEIS', 'SIETE', 'OCHO', 'NUEVE', 'DIEZ', 'ONCE', 'DOCE', 'TRECE', 'CATORCE', 'QUINCE', 'DIECISÉIS', 'DIECISIETE', 'DIECIOCHO', 'DIECINUEVE', 'VEINTE', 'VEINTIUNO', 'VEINTIDÓS', 'VEINTITRÉS', 'VEINTICUATRO', 'VEINTICINCO', 'VEINTISÉIS', 'VEINTISIETE', 'VEINTIOCHO', 'VEINTINUEVE'];
const D = ['', '', '', 'TREINTA', 'CUARENTA', 'CINCUENTA', 'SESENTA', 'SETENTA', 'OCHENTA', 'NOVENTA'];
const C = ['', 'CIENTO', 'DOSCIENTOS', 'TRESCIENTOS', 'CUATROCIENTOS', 'QUINIENTOS', 'SEISCIENTOS', 'SETECIENTOS', 'OCHOCIENTOS', 'NOVECIENTOS'];
const menorDeMil = (n) => {
  if (n === 100) return 'CIEN';
  const c = Math.floor(n / 100), r = n % 100;
  const dec = r < 30 ? U[r] : D[Math.floor(r / 10)] + (r % 10 ? ' Y ' + U[r % 10] : '');
  return [C[c], dec].filter(Boolean).join(' ');
};
export const enLetras = (importe) => {
  const entero = Math.floor(importe), cent = Math.round((importe - entero) * 100);
  const miles = Math.floor(entero / 1000), resto = entero % 1000;
  const texto = [miles ? (miles === 1 ? 'MIL' : menorDeMil(miles) + ' MIL') : '', resto ? menorDeMil(resto) : ''].filter(Boolean).join(' ') || 'CERO';
  return `${texto} CON ${String(cent).padStart(2, '0')}/100 SOLES`;
};

// Comprobantes de la red (lista de la administración)
const listaComprobantes = () => [
  ['B001-00000123', 'boleta', 'BH-2026-000123', '27/11/2026', TOTAL, 'vigente'],
  ['B001-00000122', 'boleta', 'BH-2026-000121', '27/11/2026', 45, 'vigente'],
  ['F001-00000041', 'factura', 'BH-2026-000118', '24/11/2026', 87.9, 'vigente'],
  ['B001-00000119', 'boleta', 'BH-2026-000112', '23/11/2026', 129.7, 'vigente'],
  ['F001-00000040', 'factura', 'BH-2026-000109', '22/11/2026', 104.8, 'vigente'],
  ['B001-00000114', 'boleta', 'BH-2026-000101', '20/11/2026', 64.9, 'vigente'],
  ['B001-00000110', 'boleta', 'BH-2026-000097', '18/11/2026', 212, 'vigente'],
  ['B001-00000108', 'boleta', 'BH-2026-000094', '17/11/2026', 54, 'anulado'],
  ['B001-00000105', 'boleta', 'BH-2026-000090', '15/11/2026', 14.9, 'vigente'],
  ['F001-00000037', 'factura', 'BH-2026-000088', '14/11/2026', 176.6, 'vigente'],
  ['B001-00000101', 'boleta', 'BH-2026-000085', '12/11/2026', 93.9, 'anulado']
];
const chipEstado = (e) => (e === 'vigente' ? chip('exito', 'exito', 'Vigente') : chip('error', 'candado', 'Anulado'));
const nombreTipo = (t) => (t === 'boleta' ? 'Boleta de venta' : 'Factura');

// ---------- Datos del comprobante en el checkout ----------
export const datosDelComprobante = () => `<fieldset class="bh-comprobante-datos space-y-3" aria-describedby="ayuda-comprobante"><legend class="font-semibold mb-1">Datos del comprobante</legend>
  <p id="ayuda-comprobante" class="text-sm">Emitimos un comprobante de demostración, sin valor tributario.</p>
  <div class="grid grid-cols-2 gap-3 max-w-md">
    <label class="bh-caja-suave flex items-center gap-3 cursor-pointer has-[:checked]:border-[var(--color-base-content)] has-[:checked]:border-2"><input type="radio" name="tipoDeComprobante" value="boleta" class="radio radio-sm" checked>Boleta</label>
    <label class="bh-caja-suave flex items-center gap-3 cursor-pointer has-[:checked]:border-[var(--color-base-content)] has-[:checked]:border-2"><input type="radio" name="tipoDeComprobante" value="factura" class="radio radio-sm">Factura</label>
  </div>
  <div class="grid sm:grid-cols-[12rem_minmax(0,1fr)] gap-3" data-bh-solo-boleta>
    <label class="flex flex-col gap-1 text-sm"><span class="font-medium">Documento de identidad</span><select name="tipoDeDocumento" class="select w-full"><option value="dni">DNI</option><option value="ce">Carné de extranjería</option></select></label>
    <label class="flex flex-col gap-1 text-sm"><span class="font-medium">Número de documento (obligatorio)</span><input name="numeroDeDocumento" class="input w-full" inputmode="numeric" maxlength="12" autocomplete="off" required aria-describedby="ayuda-documento"><span id="ayuda-documento">DNI: 8 dígitos. Carné de extranjería: hasta 12 caracteres.</span></label>
  </div>
  <div class="grid gap-3" data-bh-solo-factura>
    <p class="text-sm">Para factura pedimos los datos de la empresa en lugar del DNI.</p>
    <label class="flex flex-col gap-1 text-sm max-w-xs"><span class="font-medium">RUC (11 dígitos)</span><input name="ruc" class="input w-full" inputmode="numeric" maxlength="11" pattern="[0-9]{11}" autocomplete="off"></label>
    <label class="flex flex-col gap-1 text-sm"><span class="font-medium">Razón social</span><input name="razonSocial" class="input w-full" maxlength="200" autocomplete="organization"></label>
    <label class="flex flex-col gap-1 text-sm"><span class="font-medium">Dirección fiscal</span><input name="direccionFiscal" class="input w-full" maxlength="200"></label>
  </div>
</fieldset>`;

// ---------- Vista del comprobante (imprimible) ----------
const precio = (x) => libro(x.libro)[x.formato].precio;
function documento({ tipo = 'boleta', anulado = false } = {}) {
  const serie = tipo === 'boleta' ? 'B001-00000123' : 'F001-00000041';
  const sucs = [...new Set(COMPRA.filter((x) => x.suc).map((x) => x.suc))];
  const filas = COMPRA.map((x, i) => {
    const l = libro(x.libro), p = precio(x);
    return `<tr><td class="tabular-nums">${i + 1}</td><td class="font-mono text-xs">${l[x.formato].isbn}</td><td>${esc(l.titulo)}<span class="block text-xs">${x.formato === 'impreso' ? `Libro impreso · ${nombreSucursal(x.suc)}` : 'Licencia de libro digital'}</span></td><td class="tabular-nums text-right">${x.cant}</td><td class="tabular-nums text-right whitespace-nowrap">${soles(p)}</td><td class="tabular-nums text-right whitespace-nowrap">${soles(0)}</td><td class="tabular-nums text-right whitespace-nowrap">${soles(p * x.cant)}</td></tr>`;
  });
  const adquirente = tipo === 'boleta'
    ? [['Adquirente', 'Lectora de Ejemplo'], ['DNI', '00000000 (ficticio)']]
    : [['Razón social', 'Empresa de Ejemplo S.A.C. (ficticia)'], ['RUC', '00000000001 (ficticio)'], ['Dirección fiscal', 'Av. Ejemplo 789, Ayacucho']];
  return `<article class="bh-comprobante${anulado ? ' bh-comprobante-anulado' : ''}" data-bh-marca="DEMOSTRACIÓN" aria-labelledby="titulo-comprobante-${tipo}">
  <p class="bh-demo-banda">${ic('aviso', 'size-4')}Documento de demostración, sin valor tributario</p>
  ${anulado ? `<p class="bh-demo-banda bh-demo-anulado">${ic('candado', 'size-4')}Comprobante anulado el 28/11/2026</p>` : ''}
  <header class="bh-comprobante-cabecera">
    <div class="space-y-1">
      <p class="text-base-content">${logoSvg('role="img" aria-label="BabelHub"')}</p>
      <p class="font-semibold">BabelHub · librería de demostración</p>
      <p class="text-sm">Jr. Ejemplo 123, Ayacucho (dato de ejemplo)</p>
      <p class="text-sm">contacto@ejemplo.test · 999 000 000</p>
    </div>
    <div class="bh-comprobante-recuadro">
      <p class="text-sm">RUC ${RUC_EMISOR} <span class="font-semibold">(ficticio)</span></p>
      <h2 id="titulo-comprobante-${tipo}" class="font-display text-2xl leading-tight">${nombreTipo(tipo)}</h2>
      <p class="font-mono text-lg font-semibold">${serie}</p>
    </div>
  </header>
  <dl class="bh-datos bh-comprobante-adquirente">${[...adquirente, ['Fecha de emisión', '27/11/2026'], ['Código de cliente', 'C-4E7B21D0'], ['Pedido', 'BH-2026-000123'], ['Moneda', 'Soles']].map(([a, b]) => `<dt>${a}</dt><dd>${b}</dd>`).join('')}</dl>
  <div class="bh-tabla" tabindex="0" role="region" aria-label="Detalle del comprobante (se desplaza en horizontal)"><table class="table table-sm"><caption class="sr-only">Detalle del comprobante</caption><thead><tr><th scope="col">Ítem</th><th scope="col">Código</th><th scope="col">Descripción</th><th scope="col" class="text-right">Cant.</th><th scope="col" class="text-right">P. unitario</th><th scope="col" class="text-right">Descuento</th><th scope="col" class="text-right">Valor de venta</th></tr></thead><tbody>${filas.join('')}</tbody></table></div>
  <div class="bh-comprobante-pie">
    <p class="text-sm"><span class="font-semibold">Son:</span> ${enLetras(TOTAL)}</p>
    <dl class="bh-comprobante-totales">
      <div><dt>Subtotal</dt><dd>${soles(SUBTOTAL)}</dd></div>
      ${sucs.map((s) => `<div><dt>Envío de ${nombreSucursal(s)}</dt><dd>${soles(ENVIO)}</dd></div>`).join('')}
      <div><dt>IGV</dt><dd>${soles(0)}</dd></div>
      <div class="bh-comprobante-total"><dt>Total</dt><dd>${soles(TOTAL)}</dd></div>
    </dl>
  </div>
  <footer class="bh-comprobante-qr">
    ${qrSvg({ etiqueta: `Código QR de verificación del comprobante ${serie}`, semilla: tipo === 'boleta' ? 911 : 4127, clase: 'bh-qr-chico' })}
    <div class="text-sm space-y-1 flex-1 min-w-[14rem]"><p class="font-semibold">Verifica este comprobante</p><p class="bh-partir font-mono text-xs">${verificacion(serie)}</p><p>La verificación muestra solo el tipo, la serie, la fecha, el total y el estado; sin datos personales.</p></div>
  </footer>
  <p class="bh-demo-banda">Documento de demostración, sin valor tributario</p>
</article>`;
}

const comprobantePagina = (id, area, rol, volver) => {
  const cuerpo = `<nav aria-label="Migas de pan" class="text-sm mb-3 bh-no-imprimir"><a class="link" href="${volver}">← Volver al pedido</a></nav>
<div class="flex flex-wrap items-center justify-between gap-3 mb-5 bh-no-imprimir"><h1 class="bh-titulo">Comprobante B001-00000123</h1><button type="button" class="btn btn-primary" data-bh-imprimir>${ic('imprimir', 'size-4')}Imprimir</button></div>
${documento()}`;
  return pagina({ id, titulo: 'Comprobante B001-00000123', area, rol, activo: area === 'tienda' ? 'pedidos' : 'admin-comprobantes', ancho: 'max-w-4xl', cuerpo, variantes: [
    ['Factura', documento({ tipo: 'factura' })],
    ['Anulado', `<p class="mb-3 text-sm">El pedido se anuló: el comprobante queda como anulado y la verificación lo indica.</p>${documento({ anulado: true }).replace(/titulo-comprobante-boleta/g, 'titulo-comprobante-anulado')}`],
    ['Aún sin comprobante', estado({ icono: 'documento', titulo: 'Tu comprobante aún no está listo', mensaje: 'Lo emitimos cuando se confirma el pago. Vuelve en unos minutos.' })],
    ['Sin permiso', estado({ icono: 'candado', titulo: 'No tienes acceso', mensaje: 'Solo el titular del pedido y el personal autorizado ven el comprobante completo.' })]
  ] });
};
export const tiendaComprobante = () => comprobantePagina('tienda-comprobante', 'tienda', 'admin', 'tienda-pedido-detalle.html');
export const adminComprobante = () => comprobantePagina('admin-comprobante', 'gestion', 'admin', 'admin-pedido-detalle.html');

// ---------- Verificación pública (la abre el QR) ----------
const verificacionCuerpo = (anulado = false, conSesion = false) => `<div class="bh-caja p-6 sm:p-8 space-y-4">
  <p class="text-sm font-semibold uppercase tracking-wider bh-texto-coral">Verificación de comprobante</p>
  <h1 class="bh-titulo">${anulado ? 'B001-00000108' : 'B001-00000123'}</h1>
  <dl class="bh-datos">${[['Tipo', 'Boleta de venta'], ['Serie y correlativo', anulado ? 'B001-00000108' : 'B001-00000123'], ['Fecha de emisión', anulado ? '17/11/2026' : '27/11/2026'], ['Total', soles(anulado ? 54 : TOTAL)], ['Estado', anulado ? chipEstado('anulado') : chipEstado('vigente')]].map(([a, b]) => `<dt>${a}</dt><dd>${b}</dd>`).join('')}</dl>
  <p class="text-sm">${ic('aviso', 'size-4 inline -mt-0.5')} Documento de demostración, sin valor tributario. Aquí no se muestran datos personales.</p>
  ${conSesion ? `<a class="btn btn-primary" href="tienda-comprobante.html">${ic('documento', 'size-4')}Ver el comprobante completo</a>` : ''}
</div>`;
export const verificacionComprobante = () => pagina({ id: 'comun-comprobante-verificacion', titulo: 'Verificación de comprobante', sesion: 'visitante', ancho: 'max-w-xl', cuerpo: verificacionCuerpo(), variantes: [
  ['Con sesión del titular o del personal autorizado', verificacionCuerpo(false, true).replace('<h1 class="bh-titulo">', '<h2 class="bh-titulo">').replace('</h1>', '</h2>')],
  ['Anulado', verificacionCuerpo(true).replace('<h1 class="bh-titulo">', '<h2 class="bh-titulo">').replace('</h1>', '</h2>')],
  ['No existe', estado({ icono: 'buscar', titulo: 'No encontramos ese comprobante', mensaje: 'Revisa que la dirección esté completa. Si escaneaste el código, vuelve a intentarlo.' })],
  ['No disponible', noDisponible('No podemos verificar comprobantes ahora. Intenta de nuevo en unos minutos.')]
] });

// ---------- Lista de la administración (buscador común; sin buscar por nombre, DNI ni correo) ----------
export const adminComprobantes = () => pagina({ id: 'admin-comprobantes', titulo: 'Comprobantes', area: 'gestion', rol: 'admin', activo: 'admin-comprobantes', cuerpo: `
<div class="flex flex-wrap items-end justify-between gap-4 mb-6"><div class="max-w-3xl"><h1 class="bh-titulo">Comprobantes</h1><p class="mt-2 bh-suave">Boletas y facturas de demostración, sin valor tributario. Se buscan por serie y correlativo o por pedido; no por nombre, documento ni correo.</p></div></div>
${tablaBuscable({ buscar: { id: 'buscar-comprobantes', etiqueta: 'Buscar comprobantes', placeholder: 'Serie y correlativo o número de pedido', items: 'comprobantes', item: 'comprobante', porPagina: 8, filtros: [
  { campo: 'tipo', titulo: 'Tipo', opciones: [['boleta', 'Boleta de venta'], ['factura', 'Factura']] },
  { campo: 'estado', titulo: 'Estado', opciones: [['vigente', 'Vigente'], ['anulado', 'Anulado']] },
  { campo: 'serie', titulo: 'Serie', tipo: 'lista', opciones: [['b001', 'B001', 'B001-'], ['f001', 'F001', 'F001-']] }
] }, sugerir: [0, 1], aria: 'Comprobantes (se desplaza en horizontal)', caption: 'Comprobantes', cols: ['Comprobante', 'Pedido', 'Emisión', { t: 'Total', clase: 'text-right' }, 'Estado', { t: '<span class="sr-only">Ver</span>' }],
  filas: listaComprobantes().map(([s, t, p, f, tot, e]) => `<tr><td><span class="font-mono font-semibold">${s}</span><span class="block text-sm">${nombreTipo(t)}</span></td><td class="font-mono">${p}</td><td>${f}</td><td class="text-right tabular-nums whitespace-nowrap">${soles(tot)}</td><td>${chipEstado(e)}</td><td><a class="btn btn-sm btn-outline whitespace-nowrap" href="admin-comprobante.html" aria-label="Ver el comprobante ${s}">Ver el comprobante</a></td></tr>`) })}`, variantes: [
  ['Sin comprobantes', estado({ icono: 'documento', titulo: 'Aún no hay comprobantes', mensaje: 'Se emiten cuando se confirma el pago de un pedido.' })],
  ['No disponible', noDisponible('No podemos mostrar los comprobantes ahora.')]
] });
