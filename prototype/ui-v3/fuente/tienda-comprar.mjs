// Tienda: comprar (carrito, checkout, pago y estado del pago). Venta por sucursal de v0.1.3.
import { libro } from './datos.mjs';
import { ic, chip, esc, soles, portada, pagina, estado, noDisponible, alerta, nombreSucursal } from './base.mjs';

// Compra de ejemplo: dos sucursales que atienden, dos líneas del mismo libro en la misma sucursal (lotes) y un digital
export const COMPRA = [
  { id: 'l1', libro: 'los-rios-profundos', formato: 'impreso', suc: 'AYA', cant: 2 },
  { id: 'l2', libro: 'aves-sin-nido', formato: 'impreso', suc: 'AYA', cant: 20 },
  { id: 'l3', libro: 'aves-sin-nido', formato: 'impreso', suc: 'AYA', cant: 4 },
  { id: 'l4', libro: 'los-rios-profundos', formato: 'impreso', suc: 'CUS', cant: 1 },
  { id: 'l5', libro: 'trilce', formato: 'digital', suc: null, cant: 1 }
];
const precio = (x) => libro(x.libro)[x.formato].precio;
export const SUBTOTAL = COMPRA.reduce((a, x) => a + precio(x) * x.cant, 0);
export const ENVIO = 30;
const SUCURSALES_COMPRA = [...new Set(COMPRA.filter((x) => x.suc).map((x) => x.suc))];
export const TOTAL = SUBTOTAL + ENVIO * SUCURSALES_COMPRA.length;

const simulados = (envios = true) => `<div class="space-y-2">
  <aside class="alert alert-warning alert-soft items-start" aria-label="Aviso: pagos simulados" data-bh-pagos-simulados>${ic('aviso', 'size-5 mt-0.5')}<div><p class="font-semibold">Pagos simulados: no se realiza ningún cobro</p><p class="text-sm">Esta tienda está en revisión: puedes recorrer la compra completa, pero ningún medio de pago es real y a nadie se le cobra.</p></div></aside>
  ${envios ? `<aside class="alert alert-info alert-soft items-start" aria-label="Aviso: envíos simulados" data-bh-envios-simulados>${ic('camion', 'size-5 mt-0.5')}<div><p class="font-semibold">Los envíos son simulados: proyecto académico</p><p class="text-sm">Esta tienda es un proyecto académico: las guías de envío a domicilio las genera un operador simulado y ningún paquete sale realmente.</p></div></aside>` : ''}
</div>`;

// ---------- tienda-carrito ----------
function lineaCarrito(x, { aviso = '' } = {}) {
  const l = libro(x.libro), p = precio(x), imp = x.formato === 'impreso';
  const suc = imp ? nombreSucursal(x.suc) : '';
  return `<article class="bh-caja grid grid-cols-[4.5rem_minmax(0,1fr)] sm:grid-cols-[5.5rem_minmax(0,1fr)_auto] gap-x-4 gap-y-3" id="linea-${x.id}">
  <div class="row-span-2 sm:row-span-1">${portada(l)}</div>
  <div class="min-w-0 space-y-1">
    <h3 class="font-display text-xl leading-tight">${esc(l.titulo)}</h3>
    <p class="text-sm">${imp ? 'Libro impreso' : 'Libro digital'} · ISBN ${l[x.formato].isbn}</p>
    ${imp ? `<p class="text-sm font-semibold inline-flex items-center gap-1.5">${ic('sucursal', 'size-4')}Lo atiende ${suc}</p>` : `<p class="text-sm">Una licencia por cuenta.</p>`}
    <div>${imp ? chip('exito', 'exito', `${l.impreso.stock[x.suc]} disponibles en su sucursal`) : chip('exito', 'rayo', 'Disponible al instante')}</div>
    ${aviso}
  </div>
  <div class="col-start-2 sm:col-start-3 sm:row-start-1 flex sm:flex-col items-end justify-between gap-3">
    <p class="text-right"><span class="font-display text-2xl block" data-bh-importe>${soles(p * x.cant)}</span><span class="text-sm">${x.cant} × ${soles(p)}</span></p>
    <div class="flex items-end gap-2">
      ${imp ? `<form method="get" action="tienda-carrito.html" data-bh-cantidad data-precio="${p}" class="flex items-end gap-2">
        <label class="flex flex-col gap-1 text-sm"><span class="sr-only">Cantidad de «${esc(l.titulo)}» en ${suc}</span><span aria-hidden="true">Cantidad</span>
          <input type="number" name="cantidad" value="${x.cant}" min="1" max="20" inputmode="numeric" class="input input-sm w-20" aria-describedby="ayuda-cantidad"></label>
        <noscript><button class="btn btn-sm" type="submit">Actualizar</button></noscript></form>` : ''}
      <form method="get" action="tienda-carrito.html"><button type="submit" class="btn btn-ghost btn-sm" aria-label="Quitar «${esc(l.titulo)}»${imp ? ` de ${suc}` : ''} del carrito">${ic('cerrar', 'size-4')}Quitar</button></form>
    </div>
  </div>
</article>`;
}

const resumenCarrito = (accion) => `<aside aria-label="Resumen de tu compra" class="bh-caja-suave space-y-4 lg:sticky lg:top-4">
  <h2 class="bh-subtitulo">Resumen</h2>
  <dl class="space-y-2">
    <div class="flex justify-between gap-3"><dt>Subtotal</dt><dd class="tabular-nums">${soles(SUBTOTAL)}</dd></div>
    <div class="flex justify-between gap-3"><dt>Envío</dt><dd class="text-right text-sm">Se elige en el siguiente paso</dd></div>
    <div class="flex justify-between gap-3 border-t border-[var(--bh-linea)] pt-2 font-semibold"><dt>Total</dt><dd class="font-display text-2xl">${soles(SUBTOTAL)}</dd></div>
  </dl>
  <ul class="text-sm space-y-1.5">
    <li class="flex gap-2">${ic('sucursal', 'size-4 mt-0.5 flex-none')}Recojo gratis en la sucursal de cada libro; a domicilio, cada sucursal cobra su envío.</li>
    <li class="flex gap-2">${ic('reloj', 'size-4 mt-0.5 flex-none')}Reservamos tus libros impresos durante 15 minutos cuando inicias el pago.</li>
    <li class="flex gap-2">${ic('rayo', 'size-4 mt-0.5 flex-none')}Los libros digitales aparecen en tu biblioteca cuando se aprueba el pago.</li>
  </ul>
  ${accion}
  <a class="btn btn-ghost w-full" href="tienda-catalogo.html">Seguir comprando</a>
</aside>`;

export function carrito() {
  const cuerpo = `
<h1 class="bh-titulo">Tu carrito</h1>
<p class="bh-suave mt-2 max-w-2xl">Se conserva mientras no lo cambies: puedes mezclar libros impresos y digitales. Lo ves igual desde tu celular o tu computadora.</p>
<section aria-label="Avisos sobre tu carrito" class="mt-5 space-y-2">
  <div role="status" class="alert alert-info alert-soft items-start">${ic('info', 'size-5 mt-0.5')}<p class="flex-1">Ajustamos «Los ríos profundos» a 2 unidades, el máximo disponible en su sucursal.</p><form method="get" action="tienda-carrito.html"><button class="btn btn-sm">Entendido</button></form></div>
</section>
<p class="sr-only" data-bh-anuncio aria-live="polite"></p>
<div class="grid lg:grid-cols-[minmax(0,1fr)_22rem] gap-8 mt-6">
  <section aria-label="Libros en tu carrito" class="space-y-3">
    <p id="ayuda-cantidad" class="text-sm bh-suave">Se actualiza al cambiar la cantidad.</p>
    ${COMPRA.map((x) => lineaCarrito(x)).join('')}
  </section>
  ${resumenCarrito(`<form method="get" action="tienda-checkout.html"><button class="btn btn-primary btn-lg w-full" type="submit">Continuar con la compra ${ic('flecha', 'size-5')}</button></form>`)}
</div>`;
  const l = libro('tradiciones-peruanas');
  return pagina({ id: 'tienda-carrito', titulo: 'Tu carrito', activo: 'carrito', cuerpo, variantes: [
    ['Vacío', estado({ icono: 'carrito', titulo: 'Tu carrito está vacío', mensaje: 'Agrega libros desde el catálogo para comenzar tu compra.', acciones: '<a class="btn btn-primary btn-sm" href="tienda-catalogo.html">Explorar el catálogo</a>' })],
    ['Visitante', `<p class="text-sm mb-1">Inicia sesión para verlo desde cualquier dispositivo.</p><p class="mb-3">Para pagar necesitas una cuenta. Tu carrito se conserva al ingresar.</p><a class="btn btn-primary" href="comun-ingreso.html?continuar=compra">Ingresar para continuar</a>`],
    ['Línea agotada', lineaCarrito({ id: 'v1', libro: l.id, formato: 'impreso', suc: 'LIM', cant: 1 }, { aviso: alerta('error', '', 'Ya no hay unidades en Lima Centro: quita este libro para continuar con la compra.') }).replace(/\d+ disponibles en su sucursal/, 'Agotado').replace('bh-chip-exito', 'bh-chip-error')],
    ['Línea sin sucursal', alerta('warning', '', 'Agregaste este libro antes de la venta por sucursal: quítalo y vuelve a agregarlo desde su ficha eligiendo la sucursal.', { rol: 'status' })],
    ['Compra bloqueada', `<button class="btn btn-primary w-full" disabled>Continuar con la compra</button><p class="text-sm mt-2">Resuelve los avisos de arriba para continuar con la compra.</p>`],
    ['No hay stock suficiente', alerta('error', 'No hay stock suficiente', 'El máximo disponible en Ayacucho es de 7 unidades, contando las que ya estén en tu carrito. Elige una cantidad menor u otra sucursal. No se hizo ningún cobro.')],
    ['Tu carrito está lleno', alerta('warning', 'Tu carrito está lleno', 'Un carrito admite hasta 30 líneas. Quita alguna para agregar otra.')],
    ['Llegaste al máximo de unidades', alerta('warning', 'Llegaste al máximo de unidades', 'Cada línea admite hasta 20 unidades. Para más, agrega el libro otra vez desde su ficha: se abrirá otra línea.')],
    ['Precios sin confirmar', `${alerta('warning', '', 'No pudimos confirmar los precios ahora. Tu carrito sigue igual; inténtalo de nuevo en unos minutos.', { extra: `<a class="btn btn-sm mt-2" href="">${ic('reintentar', 'size-4')}Reintentar</a>` })}<p class="mt-3 text-sm">Precio no disponible · Cantidad: 2</p>`]
  ] });
}

// ---------- tienda-checkout ----------
const resumenPedido = (envio = 'domicilio') => `<aside aria-label="Resumen de tu pedido" class="bh-caja-suave space-y-4 lg:sticky lg:top-4">
  <h2 class="bh-subtitulo">Tu pedido</h2>
  <dl class="space-y-2">
    <div class="flex justify-between gap-3"><dt>Subtotal</dt><dd class="tabular-nums">${soles(SUBTOTAL)}</dd></div>
    ${envio === 'domicilio' ? `<div class="flex justify-between gap-3"><dt>Envío</dt><dd class="tabular-nums">${soles(ENVIO * SUCURSALES_COMPRA.length)}</dd></div>
    ${SUCURSALES_COMPRA.map((s) => `<div class="flex justify-between gap-3 pl-4 text-sm"><dt>Envío de ${nombreSucursal(s)}</dt><dd class="tabular-nums">${soles(ENVIO)}</dd></div>`).join('')}`
    : `<div class="flex justify-between gap-3"><dt>Envío</dt><dd>Gratis (recojo)</dd></div>`}
    <div class="flex justify-between gap-3 border-t border-[var(--bh-linea)] pt-2 font-semibold"><dt>Total</dt><dd class="font-display text-2xl">${soles(envio === 'domicilio' ? TOTAL : SUBTOTAL)}</dd></div>
  </dl>
  <p class="text-sm">Un solo cobro por impresos y digitales.</p>
  <form method="get" action="tienda-carrito.html"><button class="btn btn-ghost w-full">${ic('volver', 'size-4')}Volver al carrito</button></form>
</aside>`;

export const pasos = (actual) => `<ol class="bh-pasos mt-4" aria-label="Progreso de la compra">${['Revisar', 'Entrega', 'Tus datos', 'Pago', 'Listo'].map((p, i) => i < actual ? `<li data-hecho>${p} (listo)</li>` : i === actual ? `<li aria-current="step">${p}</li>` : `<li>${p}</li>`).join('')}</ol>`;

export function checkout() {
  const porSucursal = SUCURSALES_COMPRA.map((s) => `<li class="bh-caja"><p class="font-semibold inline-flex items-center gap-1.5">${ic('sucursal', 'size-4')}${nombreSucursal(s)}</p><ul class="mt-2 space-y-1.5 text-sm">${COMPRA.filter((x) => x.suc === s).map((x) => `<li class="flex flex-wrap justify-between gap-x-4"><span>${esc(libro(x.libro).titulo)} · Libro impreso · ${x.cant} × ${soles(precio(x))}</span><span class="inline-flex flex-wrap gap-2">${chip('exito', 'exito', 'Disponible en su sucursal')}<span>Plazo estimado: ${s === 'AYA' ? 1 : 3} día${s === 'AYA' ? '' : 's'}</span></span></li>`).join('')}</ul></li>`).join('')
    + `<li class="bh-caja"><p class="font-semibold inline-flex items-center gap-1.5">${ic('rayo', 'size-4')}Digital</p><p class="text-sm mt-2">Trilce · Libro digital · 1 × ${soles(14.9)}</p></li>`;
  const cuerpo = `
<h1 class="bh-titulo">Finalizar compra</h1>
${pasos(1)}
<div class="mt-5">${simulados()}</div>
<div class="grid lg:grid-cols-[minmax(0,1fr)_22rem] gap-8 mt-6">
  <div class="space-y-10 min-w-0" role="region" aria-label="Estado de tu compra">
    <section aria-labelledby="h-revisa"><h2 id="h-revisa" class="bh-subtitulo mb-3">Revisa tus libros</h2><ul class="space-y-3">${porSucursal}</ul></section>

    <section aria-labelledby="h-entrega">
      <h2 id="h-entrega" class="bh-subtitulo">¿Cómo quieres recibir tus impresos?</h2>
      <p class="text-sm mt-1 mb-4">Tus libros digitales no necesitan entrega: estarán en tu biblioteca.</p>
      <div class="grid md:grid-cols-2 gap-4">
        <form method="get" action="tienda-checkout.html" class="bh-caja flex flex-col gap-3"><input type="hidden" name="tipoDeEntrega" value="recojo">
          <h3 class="font-display text-xl inline-flex items-center gap-2">${ic('sucursal')}Recojo en sucursal</h3>
          <p class="text-sm flex-1">Gratis: cada libro se recoge en la sucursal que lo atiende. Te avisamos cuando esté listo.</p>
          <button class="btn btn-outline">Elegir recojo</button></form>
        <form method="get" action="tienda-checkout.html" novalidate class="bh-caja border-2 border-[var(--color-base-content)] flex flex-col gap-3"><input type="hidden" name="tipoDeEntrega" value="domicilio">
          <div class="flex justify-between items-start gap-2"><h3 class="font-display text-xl inline-flex items-center gap-2">${ic('camion')}Despacho a domicilio</h3>${chip('exito', 'exito', 'Elegido')}</div>
          <p class="text-sm">Con guía de envío. Cada sucursal que atiende tu pedido cobra su envío.</p>
          <label class="flex flex-col gap-1 text-sm"><span class="font-medium">Nombre completo</span><input id="entrega-nombre" name="nombre" class="input w-full" value="Lectora de Ejemplo" autocomplete="name"></label>
          <label class="flex flex-col gap-1 text-sm"><span class="font-medium">Celular de contacto</span><input id="entrega-celular" name="celular" class="input input-error w-full" value="98765" inputmode="numeric" autocomplete="tel-national" aria-invalid="true" aria-describedby="ayuda-celular error-celular"><span id="ayuda-celular">9 dígitos, por ejemplo 987654321</span><span id="error-celular" class="text-error font-medium">Escribe un celular de 9 dígitos que empiece con 9.</span></label>
          <label class="flex flex-col gap-1 text-sm"><span class="font-medium">Dirección de entrega</span><input id="entrega-direccion" name="direccion" class="input w-full" value="Jr. Ejemplo 456" autocomplete="street-address"></label>
          <label class="flex flex-col gap-1 text-sm"><span class="font-medium">Región</span><input id="entrega-region" name="region" class="input w-full" value="ayacucho" aria-describedby="ayuda-region"><span id="ayuda-region">Por ejemplo: ayacucho</span></label>
          <button class="btn btn-primary">Elegir domicilio</button></form>
      </div>
    </section>

    <section aria-labelledby="h-datos">
      <h2 id="h-datos" class="bh-subtitulo">Tus datos y aceptaciones</h2>
      <p class="mt-1">Despacharemos tus impresos a la dirección que indicaste.</p>
      <form method="get" action="tienda-pago.html" novalidate class="bh-caja mt-4 space-y-4">
        <input type="hidden" name="pedidoId" value="p-000123"><input type="hidden" name="totalVisto" value="${TOTAL.toFixed(2)}">
        <fieldset class="space-y-2"><legend class="font-semibold mb-1">Para continuar, acepta:</legend>
          ${[['terminosVersion', 'los términos y condiciones'], ['privacidadVersion', 'la política de privacidad y datos personales'], ['reembolsoDigitalVersion', 'la política de cambios y devoluciones de libros digitales']].map(([n, t]) => `<label class="flex items-start gap-3"><input type="checkbox" name="${n}" value="2026-11" class="checkbox checkbox-sm mt-0.5" required><span>Acepto ${t}. <a class="link text-sm" href="comun-texto-legal.html" target="_blank" rel="noopener">Leer (se abre en otra pestaña)</a></span></label>`).join('')}
        </fieldset>
        <label class="flex items-start gap-3"><input type="checkbox" name="consentimientoDeWhatsApp" value="si" class="checkbox checkbox-sm mt-0.5"><span class="text-sm">Quiero recibir avisos de mi pedido por WhatsApp al número 9•• ••• •21 (opcional; puedes cambiarlo en tu cuenta).</span></label>
        <div class="cf-turnstile min-h-[65px] bh-caja-suave text-sm grid place-items-center" aria-hidden="true">Verificación de persona (widget externo)</div>
        <button class="btn btn-primary btn-lg w-full sm:w-auto">Ir al pago · ${soles(TOTAL)}</button>
        <p class="text-sm">Reservamos tus impresos durante 15 minutos cuando pasas al pago. No se cobra nada hasta que confirmes el pago.</p>
      </form>
    </section>
  </div>
  ${resumenPedido()}
</div>`;
  return pagina({ id: 'tienda-checkout', titulo: 'Finalizar compra', activo: 'carrito', cuerpo, variantes: [
    ['Recojo elegido', `<p>Recogerás cada impreso en la sucursal que lo atiende. Te avisamos cuando estén listos.</p><dl class="mt-3 space-y-1"><div class="flex justify-between"><dt>Envío</dt><dd>Gratis (recojo)</dd></div></dl>`],
    ['El total cambió', alerta('warning', 'El total cambió', 'Revisa tu compra: el total que viste ya no es el vigente. No se hizo ningún cobro.')],
    ['Stock sin validar', `<h3 class="font-display text-xl">No podemos validar el stock de los impresos ahora</h3><a class="btn btn-sm mt-2" href="">${ic('reintentar', 'size-4')}Reintentar</a>`],
    ['Libros de antes de la venta por sucursal', alerta('warning', '', 'Tienes libros agregados antes de la venta por sucursal…', { extra: '<a class="btn btn-sm mt-2" href="tienda-carrito.html">Ir al carrito</a>' })],
    ['Solo digital', `${pasos(1).replace('<li>Tus datos</li>', '').replace('Entrega', 'Tus datos')}<p class="mt-3">Compra 100 % digital: sin entrega. Tus libros aparecen en tu biblioteca cuando se aprueba el pago.</p>`],
    ['Bloqueado', `<button class="btn btn-primary" disabled>Ir al pago · ${soles(TOTAL)}</button><p class="text-sm mt-2">Resuelve los avisos de arriba para pasar al pago.</p>`],
    ['Demasiados intentos', alerta('error', 'Demasiados intentos', 'Podrás intentarlo de nuevo a las 18:45 (hora de Lima).')]
  ] });
}

// ---------- tienda-pago ----------
export function pago() {
  const cuerpo = `
<h1 class="bh-titulo">Pagar tu compra</h1>
${pasos(3)}
<div class="grid lg:grid-cols-[minmax(0,1fr)_22rem] gap-8 mt-6">
  <div class="space-y-5 min-w-0">
    ${simulados(false)}
    <div class="bh-caja-suave flex flex-wrap items-center justify-between gap-4">
      <p class="text-lg">Total a pagar: <span class="font-display text-3xl">${soles(TOTAL)}</span></p>
      <p role="timer" data-bh-cuenta-regresiva data-bh-restante="872" class="inline-flex items-center gap-2 font-medium">${ic('reloj')}Tienes hasta las 18:52 para pagar (te quedan 14:32).</p>
    </div>
    <p>Reservamos tus libros impresos hasta las 18:52.</p>
    <form id="formulario-de-pago" method="get" action="tienda-pago-estado.html" class="bh-caja space-y-5">
      <input type="hidden" name="pedidoId" value="p-000123"><input type="hidden" name="claveDeIntento" value="k-01">
      <fieldset><legend class="font-semibold mb-2">Medio de pago</legend>
        <div role="radiogroup" aria-label="Medio de pago" class="grid grid-cols-2 gap-3 max-w-md">
          <label class="bh-caja-suave flex items-center gap-3 cursor-pointer has-[:checked]:border-[var(--color-base-content)] has-[:checked]:border-2"><input type="radio" name="medio" value="yape" class="radio" checked>Yape</label>
          <label class="bh-caja-suave flex items-center gap-3 cursor-pointer has-[:checked]:border-[var(--color-base-content)] has-[:checked]:border-2"><input type="radio" name="medio" value="tarjeta" class="radio">Tarjeta</label>
        </div></fieldset>
      <label class="flex flex-col gap-1 max-w-md"><span class="font-medium">Identificador del medio de pago</span><input name="tokenDelMedio" class="input w-full font-mono" value="tkn_ejemplo_000" aria-describedby="ayuda-token"><span id="ayuda-token" class="text-sm">Es el código que genera la pasarela; BabelHub nunca ve ni guarda el número de tu tarjeta.</span></label>
      <p class="hidden" data-bh-vencido>Se acabó el tiempo para pagar.</p>
      <button class="btn btn-primary btn-lg" data-bh-deshabilitar-al-vencer>${ic('candado')}Pagar ${soles(TOTAL)}</button>
    </form>
  </div>
  ${resumenPedido()}
</div>`;
  return pagina({ id: 'tienda-pago', titulo: 'Pagar tu compra', activo: 'carrito', cuerpo, variantes: [
    ['Sin pasarela', `<div data-bh-pago-no-disponible><p class="text-sm font-semibold">El pago de tu compra</p><h3 class="bh-subtitulo mt-1">El pago en línea estará disponible pronto</h3><p class="mt-2">Todavía no recibimos pagos en la tienda. No se te cobró nada y no se creó ningún pedido; tus libros siguen en tu carrito.</p><p class="mt-2 text-sm">Tus libros impresos quedan separados hasta las 18:52; al volver al carrito se liberan antes.</p><div class="flex flex-wrap gap-2 mt-4"><a class="btn btn-primary btn-sm" href="tienda-carrito.html">Volver al carrito</a><a class="btn btn-ghost btn-sm" href="tienda-catalogo.html">Seguir mirando el catálogo</a></div></div>`],
    ['Rechazo', alerta('error', 'No se pudo completar el pago', 'Tu tarjeta fue rechazada. Prueba con otra tarjeta o con Yape.', { extra: '<p class="text-sm mt-1">No se te cobró nada. Puedes intentarlo de nuevo con el mismo medio u otro.</p>' })],
    ['Vencido', `<p class="font-semibold">Se acabó el tiempo para pagar.</p><div class="flex flex-wrap gap-2 mt-3"><a class="btn btn-sm" href="tienda-checkout.html">Volver a mi compra</a><button class="btn btn-primary btn-sm" disabled>Pagar ${soles(TOTAL)}</button></div>`]
  ] });
}

// ---------- tienda-pago-estado ----------
export function pagoEstado() {
  const cuerpo = `
<h1 class="bh-titulo">Estado de tu pago</h1>
${pasos(4)}
<div id="estado-del-pago" aria-live="polite" class="mt-8 max-w-2xl">
  <div class="bh-caja bh-laberinto p-8 text-center space-y-3">
    <span class="inline-grid place-items-center size-16 rounded-full bg-success text-success-content mx-auto">${ic('exito', 'size-9')}</span>
    <h2 class="bh-subtitulo">Compra confirmada</h2>
    <p>Tus libros digitales ya están en tu biblioteca. Te avisaremos cuando tus impresos salgan a reparto.</p>
    <div class="flex flex-wrap justify-center gap-2 pt-2"><a class="btn btn-primary" href="tienda-mis-pedidos.html">Mis pedidos</a><a class="btn btn-ghost" href="tienda-catalogo.html">Seguir comprando</a></div>
  </div>
</div>`;
  return pagina({ id: 'tienda-pago-estado', titulo: 'Estado de tu pago', activo: 'carrito', cuerpo, variantes: [
    ['Confirmando', `<div class="flex items-center gap-3"><span class="loading loading-spinner" aria-hidden="true"></span><div><p class="font-semibold">Estamos confirmando tu pago</p><p class="text-sm">Lo confirmaremos antes de las 18:58. Te quedan 6 min.</p></div></div>`],
    ['Aprobado', `<p class="font-semibold">Pago aprobado: estamos terminando tu compra</p>`],
    ['Listo para pagar', `<p class="font-semibold">Listo para pagar</p><a class="btn btn-primary btn-sm mt-2" href="tienda-pago.html">Pagar</a>`],
    ['Sin pasarela', `<p>No se te cobró nada y no se creó ningún pedido.</p><div class="flex gap-2 mt-3"><a class="btn btn-sm" href="tienda-carrito.html">Volver al carrito</a><a class="btn btn-ghost btn-sm" href="tienda-catalogo.html">Seguir mirando el catálogo</a></div>`],
    ['Ya no admite pagos', `<p class="font-semibold">Esta compra ya no admite pagos</p>`]
  ] });
}
