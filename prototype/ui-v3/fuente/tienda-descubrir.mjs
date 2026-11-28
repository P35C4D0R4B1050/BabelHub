// Tienda: descubrir (inicio, catálogo, ficha, índice infinito).
import { libros, libro, sucursales, vendibleTotal, sucursalesConStock, desde } from './datos.mjs';
import { ic, chip, esc, soles, portada, greca, pagina, estado, errorEstado, noDisponible, cargando, alerta, tabla, migas, paginacion } from './base.mjs';

const disponibilidadImpreso = (l) => {
  if (!l.impreso) return '';
  const n = sucursalesConStock(l).length;
  return n === 0 ? chip('error', 'agotado', 'Agotado') : chip('info', 'sucursal', n === 1 ? 'En 1 sucursal' : `En ${n} sucursales`);
};
const disponibilidadDigital = (l) => (l.digital ? chip('exito', 'rayo', 'Disponible al instante') : '');

// Tarjeta del catálogo: celda de la cuadrícula (como v2), con los textos de la aplicación
export const tarjeta = (l, h = 'h2') => `<article class="bh-celda">
  ${portada(l)}
  <${h} class="font-display text-lg leading-tight"><a class="bh-celda-enlace" href="tienda-ficha.html" aria-label="Ver ${esc(l.titulo)}">${esc(l.titulo)}</a></${h}>
  <p class="text-sm opacity-85 -mt-1">${esc(l.autor)}</p>
  <ul class="flex flex-col gap-1 text-sm">
    ${l.impreso ? `<li class="flex flex-wrap items-center gap-1.5"><span class="font-medium">Impreso</span>${disponibilidadImpreso(l)}</li>` : ''}
    ${l.digital ? `<li class="flex flex-wrap items-center gap-1.5"><span class="font-medium">Digital</span>${disponibilidadDigital(l)}</li>` : ''}
  </ul>
  <p class="mt-auto pt-1 flex items-baseline justify-between gap-2"><span class="text-sm">Desde</span><span class="font-display text-xl">${soles(desde(l))}</span></p>
</article>`;

// ---------- tienda-inicio ----------
export function inicio() {
  const estante = ['trilce', 'aves-sin-nido', 'la-ciudad-y-los-perros', 'tradiciones-peruanas'].map(libro);
  const destacado = libro('los-rios-profundos');
  const nuevos = ['conversacion-en-la-catedral', 'el-zorro-de-arriba', 'pantaleon-y-las-visitadoras', 'los-heraldos-negros'].map(libro);
  const digitales = ['aprende-csharp', 'el-mundo-es-ancho-y-ajeno', 'aves-sin-nido', 'trilce'].map(libro).filter((l) => l.digital);
  const cuerpo = `
<section class="bh-portada-inicio" aria-labelledby="titulo-inicio">
  <div class="max-w-7xl mx-auto px-4">
    <div class="bh-con-greca pt-8 sm:pt-12 pb-12">
      ${greca()}
      <div class="grid grid-cols-[minmax(0,1fr)_38%] lg:grid-cols-[minmax(0,1.2fr)_minmax(0,0.8fr)] gap-x-5 lg:gap-x-12 gap-y-10 items-start">
        <div class="min-w-0 self-center">
          <h1 id="titulo-inicio" class="bh-display">Cada libro abre <em>otra puerta</em></h1>
          <p class="hidden sm:block mt-6 max-w-xl text-lg bh-suave">Vendemos libros impresos y libros digitales, con la disponibilidad real de cada sucursal. Sin stock inventado.</p>
          <div class="hidden sm:flex mt-7 flex-wrap items-center gap-3">
            <a href="tienda-catalogo.html" class="btn btn-primary btn-lg">Explorar el catálogo</a>
            <a href="tienda-ficha.html" class="btn btn-outline btn-lg" data-bh-sorpresa>${ic('sorpresa')}Sorpréndeme</a>
            <a href="tienda-indice-infinito.html" class="link font-medium" rel="nofollow">El índice infinito</a>
          </div>
        </div>
        <a href="tienda-ficha.html" class="bh-libro bh-libro-grande lg:row-span-2 lg:max-w-[23rem] lg:justify-self-center lg:mt-4" aria-label="Destacado: ${esc(destacado.titulo)}, de ${esc(destacado.autor)}">${portada(destacado).replace(' loading="lazy"', ' fetchpriority="high"')}</a>
        <div class="col-span-2 lg:col-span-1 sm:hidden -mt-4">
          <p class="bh-suave">Vendemos libros impresos y libros digitales, con la disponibilidad real de cada sucursal. Sin stock inventado.</p>
          <div class="mt-5 flex flex-wrap items-center gap-3">
            <a href="tienda-catalogo.html" class="btn btn-primary">Explorar el catálogo</a>
            <a href="tienda-ficha.html" class="btn btn-outline" data-bh-sorpresa>${ic('sorpresa')}Sorpréndeme</a>
            <a href="tienda-indice-infinito.html" class="link font-medium" rel="nofollow">El índice infinito</a>
          </div>
        </div>
        <section class="col-span-2 lg:col-span-1" aria-labelledby="titulo-ultimos">
          <h2 id="titulo-ultimos" class="bh-subtitulo bh-regla mb-6">Últimos libros</h2>
          <div class="bh-estante">${estante.map((l) => `<a href="tienda-ficha.html">${portada(l)}</a>`).join('')}</div>
        </section>
      </div>
    </div>
  </div>
</section>

<div class="max-w-7xl mx-auto px-4">
  <section class="pt-6" aria-labelledby="h-destacados">
    <div class="flex items-end justify-between gap-4 mb-4"><h2 id="h-destacados" class="bh-subtitulo">Nuevos y destacados</h2><a class="link text-sm" href="tienda-catalogo.html">Ver todo el catálogo</a></div>
    <div class="bh-grid grid-cols-2 lg:grid-cols-4">${nuevos.map((l) => tarjeta(l, 'h3')).join('')}</div>
  </section>

  <section class="pt-14" aria-labelledby="h-digital">
    <div class="flex items-end justify-between gap-4 mb-1"><h2 id="h-digital" class="bh-subtitulo">Disponibles al instante</h2><a class="link text-sm" href="tienda-catalogo.html?formato=digital">Todos los digitales</a></div>
    <p class="bh-suave mb-4 text-sm">Sin esperar despacho: compra y descarga desde tu biblioteca.</p>
    <div class="bh-grid grid-cols-2 lg:grid-cols-4">${digitales.map((l) => tarjeta(l, 'h3')).join('')}</div>
  </section>

  <section class="pt-14" aria-labelledby="h-col">
    <h2 id="h-col" class="bh-subtitulo mb-4">Colecciones</h2>
    <div class="grid md:grid-cols-3 gap-4">
      <a href="tienda-catalogo.html?categoria=Narrativa" class="bh-sube bh-laberinto card bg-secondary text-secondary-content"><div class="card-body"><h3 class="font-display text-2xl">Literatura peruana</h3><p>Arguedas, Vallejo, Matto de Turner, Palma y más.</p><span class="inline-flex items-center gap-1 text-sm font-semibold">Explorar ${ic('flecha', 'size-4')}</span></div></a>
      <a href="tienda-catalogo.html?categoria=Poes%C3%ADa" class="bh-sube card bg-accent text-accent-content"><div class="card-body"><h3 class="font-display text-2xl">Poesía</h3><p>Voces que cambiaron la forma de escribir en castellano.</p><span class="inline-flex items-center gap-1 text-sm font-semibold">Explorar ${ic('flecha', 'size-4')}</span></div></a>
      <a href="tienda-catalogo.html?categoria=T%C3%A9cnico" class="bh-sube card bg-primary text-primary-content"><div class="card-body"><h3 class="font-display text-2xl">Para estudiar</h3><p>Lecturas escolares y libros técnicos para la universidad.</p><span class="inline-flex items-center gap-1 text-sm font-semibold">Explorar ${ic('flecha', 'size-4')}</span></div></a>
    </div>
  </section>

  <section class="pt-14 grid lg:grid-cols-2 gap-4" aria-label="Para cuando no sabes qué leer">
    <div class="bh-laberinto rounded-[var(--radius-box)] border border-[var(--bh-linea)] bg-base-200 p-6 sm:p-8 flex flex-col justify-between gap-5">
      <div><h2 class="bh-subtitulo">¿No sabes qué leer?</h2><p class="bh-suave mt-2">Te llevamos a un libro disponible al azar, impreso en alguna sucursal o en digital.</p></div>
      <div><a href="tienda-ficha.html" class="btn btn-primary" data-bh-sorpresa>${ic('sorpresa')}Sorpréndeme</a></div>
    </div>
    <div class="bh-tarjeta-indice bh-con-greca p-6 sm:p-8 pl-16 sm:pl-20">
      ${greca()}
      <p class="font-display italic text-4xl sm:text-5xl leading-none">El índice infinito</p>
      <p class="font-mono mt-3 text-sm opacity-90">s12-p3-e4-v5-pg100</p>
      <p class="bh-pagina-generada mt-4 text-sm opacity-90">«vuelta ñaqe lumo, tirsa ve onqui; dal arpe mion huaraca, el que rodaba sin fin por la letra …»</p>
      <a href="tienda-indice-infinito.html" rel="nofollow" class="btn btn-primary mt-5">Otra página al azar</a>
    </div>
  </section>
</div>`;
  return pagina({ id: 'tienda-inicio', titulo: 'Inicio', activo: 'inicio', sesion: 'visitante', cuerpo, sinMain: true, variantes: [
    ['«Sorpréndeme» sin libros', estado({ icono: 'sorpresa', titulo: 'Por ahora no hay libros para sorprenderte', mensaje: 'No encontramos ningún libro disponible en este momento. Explora el catálogo y vuelve a intentarlo luego.', acciones: '<a class="btn btn-primary btn-sm" href="tienda-catalogo.html">Ir al catálogo</a>' })],
    ['«Sorpréndeme» no disponible', noDisponible('No podemos elegir un libro ahora.')]
  ] });
}

// ---------- tienda-catalogo (como v2: filtros a la izquierda y cuadrícula de celdas) ----------
export function catalogo() {
  const filtros = `<form method="get" action="tienda-catalogo.html" class="space-y-5" hx-get="/catalogo" hx-target="#resultados" hx-push-url="true" hx-indicator="#cargando">
    <label class="input w-full">${ic('buscar', 'size-4 opacity-70')}<input type="search" name="q" placeholder="Buscar por título" aria-label="Buscar por título"></label>
    <fieldset><legend class="font-semibold mb-2">Formato</legend>
      <div class="join w-full">
        <input class="join-item btn btn-sm flex-1" type="radio" name="formato" value="" aria-label="Todos" checked>
        <input class="join-item btn btn-sm flex-1" type="radio" name="formato" value="impreso" aria-label="Impreso">
        <input class="join-item btn btn-sm flex-1" type="radio" name="formato" value="digital" aria-label="Digital">
      </div></fieldset>
    <label class="flex flex-col gap-1"><span class="font-semibold">Categoría</span><select name="categoria" class="select w-full"><option value="">Todas</option><option>Narrativa</option><option>Poesía</option><option>Crónica</option><option>Escolar</option><option>Técnico</option></select></label>
    <label class="flex flex-col gap-1"><span class="font-semibold">Autor</span><input name="autor" class="input w-full"></label>
    <label class="flex flex-col gap-1"><span class="font-semibold">Editorial</span><input name="editorial" class="input w-full"></label>
    <fieldset><legend class="font-semibold mb-1">Precio (S/)</legend><div class="grid grid-cols-2 gap-2">
      <label class="flex flex-col gap-1 text-sm">Desde<input name="precioMin" inputmode="decimal" class="input w-full"></label>
      <label class="flex flex-col gap-1 text-sm">Hasta<input name="precioMax" inputmode="decimal" class="input w-full"></label></div></fieldset>
    <label class="flex items-start gap-2 text-sm"><input type="checkbox" name="disponible" value="1" class="checkbox checkbox-sm mt-0.5">Solo con stock en la red o digitales vigentes</label>
    <div class="flex gap-2"><button class="btn btn-primary flex-1" type="submit">${ic('buscar', 'size-4')}Buscar</button><a class="btn btn-ghost" href="tienda-catalogo.html">Limpiar filtros</a></div>
  </form>`;
  const cuerpo = `
<h1 class="bh-titulo">Catálogo</h1>
<p class="bh-suave mt-2 max-w-2xl">Solo mostramos lo que realmente hay: stock por sucursal en los impresos y disponibilidad inmediata en los digitales.</p>
<div class="grid lg:grid-cols-[16.5rem_minmax(0,1fr)] gap-8 mt-8">
  <aside aria-label="Filtros del catálogo">
    <details class="lg:hidden bh-caja"><summary class="font-semibold cursor-pointer">Filtros</summary><div class="mt-4">${filtros.replace(/name="/g, 'name="').replace('aria-label="Buscar por título"', 'aria-label="Buscar por título (filtros)"')}</div></details>
    <div class="hidden lg:block bh-caja lg:sticky lg:top-4">${filtros}</div>
  </aside>
  <section>
    <div id="cargando" class="htmx-indicator" hidden>${cargando(4)}</div>
    <div id="resultados" aria-live="polite">
      <p class="text-sm mb-3">${libros.length} títulos</p>
      <div class="bh-grid grid-cols-2 md:grid-cols-3 xl:grid-cols-4">${libros.map((l) => tarjeta(l)).join('')}</div>
      ${paginacion(1, 2)}
    </div>
  </section>
</div>`;
  return pagina({ id: 'tienda-catalogo', titulo: 'Catálogo', activo: 'catalogo', cuerpo, variantes: [
    ['Cargando', cargando(4)],
    ['Sin resultados', estado({ icono: 'buscar', titulo: 'No encontramos libros', mensaje: 'Prueba con otra búsqueda o quita algunos filtros.', acciones: '<a class="btn btn-sm" href="tienda-catalogo.html">Limpiar filtros</a>' })],
    ['Filtro inválido', alerta('error', 'Revisa los filtros', 'El precio mínimo no puede ser mayor que el máximo.')],
    ['Búsqueda muy amplia', estado({ icono: 'buscar', titulo: 'Tu búsqueda es muy amplia', mensaje: 'Agrega un filtro (formato, categoría o precio) o escribe parte del título para acotarla.' })],
    ['Disponibilidad dudosa', alerta('warning', '', 'No podemos confirmar el stock de algunos títulos en este momento: la disponibilidad que ves puede estar desactualizada.', { rol: 'status' })],
    ['No disponible', noDisponible('No podemos mostrar el catálogo ahora.')]
  ] });
}

// ---------- tienda-ficha ----------
export function ficha() {
  const l = libro('los-rios-profundos');
  const opciones = sucursales.map((s) => {
    const n = l.impreso.stock[s.codigo];
    return n === 0
      ? `<option value="${s.codigo.toLowerCase()}" disabled data-bh-maximo="0">${s.nombre} — sin stock</option>`
      : `<option value="${s.codigo.toLowerCase()}" data-bh-maximo="${Math.min(n, 20)}"${s.codigo === 'AYA' ? ' selected' : ''}>${s.nombre} — ${n === 1 ? '1 disponible' : `${n} disponibles`}</option>`;
  }).join('');
  const filas = sucursales.map((s) => {
    const n = l.impreso.stock[s.codigo];
    const est = n === 0 ? chip('error', 'agotado', 'Sin stock') : n <= 2 ? chip('aviso', 'aviso', 'Pocas unidades') : chip('exito', 'exito', 'Disponible');
    return `<tr><th scope="row" class="font-normal">${s.nombre}</th><td class="text-right tabular-nums">${n}</td><td>${est}</td></tr>`;
  });
  const impresa = `<section aria-labelledby="h-impresa" class="space-y-5">
    <h2 id="h-impresa" class="sr-only">Edición impresa</h2>
    <div class="flex flex-wrap items-center gap-3"><span class="font-display text-4xl">${soles(l.impreso.precio)}</span>${disponibilidadImpreso(l)}</div>
    <dl class="bh-datos text-sm"><dt>ISBN</dt><dd>${l.impreso.isbn}</dd><dt>Editorial</dt><dd>${l.editorial}</dd></dl>
    <form method="get" action="tienda-carrito.html" class="bh-caja-suave space-y-4">
      <input type="hidden" name="edicionId" value="b0000000-0000-0000-0000-000000000011">
      <label class="flex flex-col gap-1.5"><span class="font-semibold">Sucursal que atenderá tu pedido</span>
        <select name="sucursal" class="select w-full" required data-bh-sucursal-de-ficha><option value="" data-bh-maximo="20">Elige una sucursal</option>${opciones}</select></label>
      <div class="flex flex-wrap items-end gap-3">
        <label class="flex flex-col gap-1.5"><span class="font-semibold">Cantidad</span><input class="input w-28" type="number" name="cantidad" value="1" min="1" max="7" inputmode="numeric" required></label>
        <button type="submit" class="btn btn-primary flex-1 min-w-[14rem]">${ic('carrito')}Agregar impreso al carrito</button>
      </div>
      <p class="text-sm" data-bh-maximo-texto aria-live="polite"></p>
      <p class="text-sm bh-suave">Cada sucursal atiende lo que pides de ella: hasta 20 unidades por línea del carrito.</p>
    </form>
    <details class="bh-caja" open>
      <summary class="cursor-pointer font-semibold inline-flex items-center gap-2">${ic('sucursal')}Disponibilidad por sucursal</summary>
      <div class="mt-3">${tabla({ aria: 'Stock por sucursal (se desplaza en horizontal)', caption: 'Stock vendible por sucursal', cols: ['Sucursal', { t: 'Vendible', clase: 'text-right' }, 'Estado'], filas })}
      <p class="text-sm bh-suave mt-2">Vendible = stock físico − unidades reservadas por pedidos en curso.</p></div>
    </details>
  </section>`;
  const digital = `<section aria-labelledby="h-digital" class="space-y-4">
    <h2 id="h-digital" class="sr-only">Edición digital</h2>
    <div class="flex flex-wrap items-center gap-3"><span class="font-display text-4xl">${soles(l.digital.precio)}</span>${disponibilidadDigital(l)}</div>
    <p class="text-sm">Sin IGV: los libros digitales descargables están exonerados (precio referencial).</p>
    <dl class="bh-datos text-sm"><dt>ISBN</dt><dd>${l.digital.isbn}</dd><dt>Idioma</dt><dd>Español</dd></dl>
    <ul class="space-y-1 text-sm"><li class="flex gap-2">${ic('rayo', 'size-4 mt-0.5')}Disponible al instante en tu biblioteca</li><li class="flex gap-2">${ic('candado', 'size-4 mt-0.5')}Para uso personal: no se puede copiar ni redistribuir</li></ul>
    <form method="get" action="tienda-carrito.html"><input type="hidden" name="edicionId" value="b0000000-0000-0000-0000-000000000012"><button class="btn btn-primary">${ic('carrito')}Comprar digital</button></form>
    <a class="link text-sm" href="comun-texto-legal.html">Política de reembolso de libros digitales</a>
  </section>`;
  const cuerpo = `
${migas([['Catálogo', 'tienda-catalogo.html'], [l.titulo]])}
<div class="grid md:grid-cols-[minmax(0,20rem)_minmax(0,1fr)] lg:grid-cols-[minmax(0,24rem)_minmax(0,1fr)] gap-8 lg:gap-14">
  <div class="max-w-[17rem] md:max-w-none w-full mx-auto"><div class="bh-libro bh-libro-grande">${portada(l)}</div></div>
  <div class="space-y-6 min-w-0">
    <div>
      <p class="text-sm font-semibold uppercase tracking-wider bh-texto-coral">${l.categoria}</p>
      <h1 class="bh-titulo mt-1">${l.titulo}</h1>
      <p class="text-lg mt-1 bh-suave">${l.autor} · ${l.editorial}</p>
    </div>
    <h2 class="sr-only">Descripción</h2><p class="bh-descripcion">${l.desc}</p>
    <nav aria-label="Edición" class="join w-full max-w-sm">
      <a class="join-item btn flex-1 btn-primary" href="tienda-ficha.html?edicion=impresa" aria-current="page">Impreso</a>
      <a class="join-item btn flex-1 btn-outline" href="#h-digital">Digital</a>
    </nav>
    ${impresa}
    <div class="border-t border-[var(--bh-linea)] pt-6"><p class="text-xs font-bold uppercase tracking-wider bh-suave mb-3">Con «Digital» elegido (otra visita de la misma página)</p>${digital}</div>
  </div>
</div>`;
  return pagina({ id: 'tienda-ficha', titulo: l.titulo, activo: 'catalogo', cuerpo, variantes: [
    ['Agotado', `${alerta('warning', '', 'Impreso agotado en todas las sucursales. Puedes verlo en digital.', { rol: 'status' })}<button class="btn btn-primary mt-3" disabled>${ic('carrito')}Agregar impreso al carrito</button>`],
    ['Sin sucursales', alerta('warning', '', 'No pudimos cargar las sucursales ahora, así que todavía no se puede agregar el impreso.', { extra: `<a class="btn btn-sm mt-2" href="">${ic('reintentar', 'size-4')}Reintentar</a>` })],
    ['Disponibilidad dudosa', alerta('warning', '', 'La disponibilidad puede estar desactualizada porque no pudimos consultar el inventario en este momento.', { rol: 'status' })],
    ['Digital no ofrecida', alerta('info', '', 'La licencia de esta edición digital venció y ya no se vende. Puedes verlo en impreso.')],
    ['No existe', estado({ icono: 'libro', titulo: 'No encontramos este libro', mensaje: 'Puede que ya no esté en el catálogo.', acciones: '<a class="btn btn-primary btn-sm" href="tienda-catalogo.html">Ver el catálogo</a>' })],
    ['Portada sin imagen (reemplazo)', `<div class="w-40">${portada(l, { reemplazo: true })}</div>`]
  ] });
}

// ---------- tienda-indice-infinito ----------
export function indice() {
  const texto = `vuelta ñaqe lumo, tirsa ve onqui; dal arpe mion huaraca
el que rodaba sin fin por la letra, qemi sadu, ortil
yanu pirca. avo, lens tima runa pe ñusta ved.

mayu ondi qasa tuerl, pre sia, valun huañu ce poll
arpis nacha so, quilla edro mun tiyasca;
vela, vela, ruri tum aspe dolien.`;
  const cuerpo = `
<div class="bh-tarjeta-indice bh-con-greca p-6 sm:p-10 pl-14 sm:pl-24">
  ${greca()}
  <p class="text-sm font-semibold uppercase tracking-wider opacity-90">Experimento literario</p>
  <h1 class="font-display italic text-5xl sm:text-6xl leading-none mt-2">El índice infinito</h1>
  <p class="mt-4 max-w-2xl opacity-95">Inspirado en La biblioteca de Babel, de Borges. Cada dirección genera siempre la misma página de texto al azar. El texto se calcula con un algoritmo y no se guarda en ninguna parte.</p>
  <p class="mt-2 text-sm opacity-90">Texto generado. Puede carecer de sentido y no son libros reales ni están a la venta.</p>
  <div class="mt-6 flex flex-wrap items-end gap-3">
    <label class="flex flex-col gap-1 text-sm">Dirección<input id="direccion-de-la-pagina" class="input font-mono text-base-content" readonly value="s12-p3-e4-v5-pg100"></label>
    <a href="tienda-indice-infinito.html" class="btn btn-primary">Otra página al azar</a>
    <button type="button" id="copiar-enlace" class="btn btn-outline border-current text-neutral-content" hidden data-ruta="/indice-infinito/s12-p3-e4-v5-pg100">${ic('enlace', 'size-4')}Copiar enlace</button>
    <p id="aviso-de-copia" role="status" class="text-sm"></p>
  </div>
</div>
<section class="mt-8 grid lg:grid-cols-[minmax(0,1fr)_18rem] gap-8">
  <pre tabindex="0" role="region" aria-label="Página generada" class="bh-pagina-generada bh-caja-suave text-base sm:text-lg">${texto}</pre>
  <div class="space-y-5">
    <form method="get" action="tienda-indice-infinito.html" class="bh-caja space-y-2"><label class="flex flex-col gap-1"><span class="font-semibold">Ir a una dirección</span><input name="direccion" class="input w-full font-mono" placeholder="s12-p3-e4-v5-pg100"></label><button class="btn btn-sm">Ir</button></form>
    <p class="text-sm">¿Prefieres libros que sí existen? <a class="link" href="tienda-catalogo.html">Vuelve al catálogo de BabelHub.</a></p>
  </div>
</section>`;
  return pagina({ id: 'tienda-indice-infinito', titulo: 'El índice infinito', cuerpo, variantes: [
    ['Dirección inválida', alerta('warning', 'Esa dirección no existe en este laberinto', 'Usa de 1 a 64 letras minúsculas sin tilde, números o guiones. Mientras tanto, te mostramos una página al azar.', { rol: 'status' })]
  ] });
}
