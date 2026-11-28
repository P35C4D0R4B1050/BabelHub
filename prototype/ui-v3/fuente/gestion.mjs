// Gestión: administración central, sucursal y logística. Barra lateral en escritorio y títulos proporcionados.
import { libros, libro, sucursales } from './datos.mjs';
import { ic, chip, esc, soles, portada, pagina, estado, noDisponible, alerta, tabla, migas, paginacion, buscador, fila, tablaBuscable } from './base.mjs';
import { listaPedidos, detallePedido, listaDevoluciones, detalleDevolucion, avisosDevolucion, PEDIDOS, DEVS } from './compartidas.mjs';

const g = (id, titulo, rol, activo, cuerpo, variantes = []) => pagina({ id, titulo, area: 'gestion', rol, activo, cuerpo, variantes });
const cabeza = (titulo, texto = '', accion = '') => `<div class="flex flex-wrap items-end justify-between gap-4 mb-6"><div class="max-w-3xl"><h1 class="bh-titulo">${titulo}</h1>${texto ? `<p class="mt-2 bh-suave">${texto}</p>` : ''}</div>${accion}</div>`;
const sinPermiso = ['Sin permiso', estado({ icono: 'candado', titulo: 'No tienes acceso', mensaje: 'Tu cuenta no tiene acceso a esta sección.', acciones: '<a class="btn btn-sm" href="">Ir al inicio</a>' })];
const campo = (t, n, extra = '', tipo = 'text') => `<label class="flex flex-col gap-1"><span class="font-medium">${t}</span><input name="${n}" type="${tipo}" class="input w-full" ${extra}></label>`;

// ---------- Catálogo ----------
export function adminCatalogo() {
  const filas = libros.map((l, i) => {
    const imp = l.impreso ? `<span class="tabular-nums">${soles(l.impreso.precio)}</span><span class="block text-sm font-mono">${l.impreso.isbn}</span><div class="flex flex-wrap gap-1 mt-1">${chip('exito', 'exito', 'A la venta')}${Object.values(l.impreso.stock).every((x) => x === 0) ? chip('error', 'agotado', 'Agotado en la red') : ''}${i === 3 ? chip('aviso', 'reloj', 'Registro pendiente en el Inventario') : ''}</div>` : '<span class="text-sm">Sin edición impresa</span>';
    const dig = l.digital ? `<span class="tabular-nums">${soles(l.digital.precio)}</span><span class="block text-sm font-mono">${l.digital.isbn}</span><div class="mt-1">${i === 4 ? chip('error', 'candado', 'Licencia vencida') : chip('exito', 'exito', 'A la venta')}</div><span class="block text-sm mt-1">Licencia comercial · ${l.editorial} (ejemplo) · hasta 30/06/2027</span>` : '<span class="text-sm">Sin edición digital</span>';
    const estados = [...(l.impreso || (l.digital && i !== 4) ? ['venta'] : []), ...(l.impreso && Object.values(l.impreso.stock).every((x) => x === 0) ? ['agotado'] : []), ...(i === 3 ? ['pendiente'] : []), ...(i === 4 && l.digital ? ['vencida'] : [])];
    return `<tr${fila({ formato: [l.impreso && 'impreso', l.digital && 'digital'].filter(Boolean), estado: estados, categoria: l.categoria.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase() }, [l.titulo, l.autor, l.editorial, l.impreso?.isbn, l.digital?.isbn].filter(Boolean))}><td class="min-w-[13rem]"><span class="font-semibold">${esc(l.titulo)}</span><span class="block text-sm">${esc(l.autor)} · ${l.categoria}</span></td><td class="min-w-[12rem]">${imp}</td><td class="min-w-[15rem]">${dig}</td><td><div class="flex flex-col gap-1.5">${l.impreso ? '<a class="btn btn-sm" href="admin-ingresos-de-edicion.html">Registrar ingreso</a>' : ''}<a class="btn btn-sm btn-outline" href="admin-obra.html">Editar</a></div></td></tr>`;
  });
  return g('admin-catalogo', 'Catálogo nacional', 'admin', 'admin-catalogo', `
${cabeza('Catálogo nacional', 'Cada edición, impresa o digital, tiene su propio ISBN, que es único. Un libro digital solo se vende con licencia vigente del titular.', `<a class="btn btn-primary" href="admin-obra-nueva.html">${ic('libro', 'size-4')}Nueva obra</a>`)}
${buscador({ id: 'buscar-obras', etiqueta: 'Buscar en el catálogo', placeholder: 'Título, autor, editorial o ISBN', total: filas.length, items: 'obras', item: 'obra', porPagina: 8,
  filtros: [
    { campo: 'formato', titulo: 'Edición', opciones: [['impreso', 'Con edición impresa'], ['digital', 'Con edición digital']] },
    { campo: 'estado', titulo: 'Estado', opciones: [['venta', 'A la venta'], ['agotado', 'Agotado en la red'], ['pendiente', 'Registro pendiente en el Inventario'], ['vencida', 'Licencia vencida']] },
    { campo: 'categoria', titulo: 'Categoría', tipo: 'lista', opciones: [...new Set(libros.map((l) => l.categoria))].sort().map((c) => [c.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase(), c]) }
  ],
  contenido: tabla({ aria: 'Obras del catálogo (se desplaza en horizontal)', caption: 'Obras del catálogo', cols: ['Obra', 'Impreso', 'Digital y licencia', { t: '<span class="sr-only">Acciones</span>' }], filas }) })}
<p class="text-sm mt-3"><a class="link" href="admin-catalogo.html?bajas=1">Ver también las obras dadas de baja</a></p>`, [
    ['Sin obras', estado({ icono: 'libro', titulo: 'Aún no hay obras', mensaje: 'Publica la primera obra del catálogo nacional.', acciones: '<a class="btn btn-primary btn-sm" href="admin-obra-nueva.html">Nueva obra</a>' })],
    ['Sin resultados', estado({ icono: 'buscar', titulo: 'Sin resultados', mensaje: 'Ninguna obra coincide con el filtro.', acciones: '<a class="btn btn-sm" href="">Limpiar filtros</a>' })],
    ['No disponible', noDisponible('No podemos mostrar el catálogo ahora.')], sinPermiso
  ]);
}

const camposLicencia = `<div class="grid sm:grid-cols-2 gap-3" data-bh-licencia-campos>
  <label class="flex flex-col gap-1"><span class="font-medium">Tipo de licencia</span><select name="tipoDeLicencia" class="select w-full"><option>Licencia comercial</option><option>Dominio público</option></select></label>
  <label class="flex flex-col gap-1"><span class="font-medium">Formato del libro</span><select name="formato" class="select w-full"><option>EPUB</option><option>PDF</option></select></label>
  ${campo('Titular de derechos *', 'titular', 'required')}
  <label class="flex flex-col gap-1"><span class="font-medium">Territorios (códigos de país) *</span><input name="territorios" class="input w-full" placeholder="PE, CO, CL" aria-describedby="ayuda-territorios" required><span id="ayuda-territorios" class="text-sm">La edición solo se vende si la licencia incluye Perú (PE).</span></label>
  <label class="flex flex-col gap-1" data-bh-vigencia><span class="font-medium">Vigencia hasta *</span><input type="date" name="vigencia" class="input w-full" aria-describedby="ayuda-vigencia"><span id="ayuda-vigencia" class="text-sm">Al vencer la licencia el libro deja de venderse; quienes ya lo compraron mantienen su acceso.</span></label>
</div>`;

export const adminObraNueva = () => g('admin-obra-nueva', 'Nueva obra', 'admin', 'admin-catalogo', `
${migas([['Catálogo nacional', 'admin-catalogo.html'], ['Nueva obra']])}
${cabeza('Nueva obra', 'Una obra lleva su portada y al menos una edición. Los archivos se suben primero y quedan ligados a ti por 24 horas.')}
<form method="get" action="admin-obra.html" data-bh-formulario="alta-obra" class="space-y-6 max-w-4xl">
  <div data-bh-errores role="alert" tabindex="-1" hidden></div>
  <fieldset class="bh-caja grid sm:grid-cols-2 gap-4"><legend class="font-display text-xl px-1">Obra</legend>
    ${campo('Título *', 'titulo', 'required')}${campo('Autor *', 'autor', 'required')}${campo('Editorial *', 'editorial', 'required')}${campo('Categoría *', 'categoria', 'required')}
    <label class="flex flex-col gap-1 sm:col-span-2"><span class="font-medium">Descripción (opcional, hasta 600 caracteres, texto plano)</span><textarea name="descripcion" maxlength="600" rows="3" class="textarea w-full" aria-describedby="ayuda-desc"></textarea><span id="ayuda-desc" class="text-sm">Una o dos frases que ayuden a elegir el libro. Se muestra en su ficha tal como se escribe: no admite formato.</span></label>
    <label class="flex flex-col gap-1 sm:col-span-2"><span class="font-medium">Portada (JPEG, PNG o WebP, hasta 2 MB) *</span><input type="file" name="portada" accept="image/jpeg,image/png,image/webp" class="file-input w-full" required></label>
  </fieldset>
  <fieldset class="bh-caja space-y-4" data-bh-seccion="impresa"><legend class="font-display text-xl px-1">Edición impresa</legend>
    <label class="flex items-center gap-2"><input type="checkbox" name="tieneImpresa" class="checkbox checkbox-sm" checked>Tiene edición impresa</label>
    <div class="grid sm:grid-cols-3 gap-4">${campo('ISBN *', 'isbnImpresa', 'required')}${campo('Precio (S/) *', 'precioImpresa', 'inputmode="decimal" required')}<label class="flex flex-col gap-1"><span class="font-medium">Stock inicial (opcional, de 1 a 5 000)</span><input name="stockInicial" type="number" min="1" max="5000" class="input w-full" aria-describedby="ayuda-stock"></label></div>
    <p id="ayuda-stock" class="text-sm">Entra a la fuente de recepción como un ingreso auditado. Los lotes siguientes se registran con «Registrar ingreso»; el stock no se edita aquí. Si el Inventario no responde, la edición se crea igual y verás el aviso de ingreso pendiente.</p>
  </fieldset>
  <fieldset class="bh-caja space-y-4" data-bh-seccion="digital"><legend class="font-display text-xl px-1">Edición digital y licencia</legend>
    <label class="flex items-center gap-2"><input type="checkbox" name="tieneDigital" class="checkbox checkbox-sm" checked>Tiene edición digital</label>
    <div class="grid sm:grid-cols-3 gap-4">${campo('ISBN *', 'isbnDigital', 'required')}${campo('Precio (S/, sin IGV) *', 'precioDigital', 'inputmode="decimal" required')}<label class="flex flex-col gap-1"><span class="font-medium">Libro (EPUB o PDF, hasta 50 MB) *</span><input type="file" name="libro" accept=".epub,.pdf" class="file-input w-full"></label></div>
    ${camposLicencia}
  </fieldset>
  <div class="flex gap-2"><button class="btn btn-primary">Guardar obra</button><a class="btn btn-ghost" href="admin-catalogo.html">Cancelar</a></div>
</form>`, [['Errores', alerta('error', '', '', { extra: '<ul class="list-disc pl-5"><li>El título es obligatorio.</li><li>Ese ISBN ya lo usa otra edición.</li><li>Revisa la licencia: titular, territorios y vigencia.</li></ul>' })], ['Requiere JavaScript', '<p class="text-sm">Como hoy en la aplicación, este formulario se envía con JavaScript (excepción del contrato).</p>']]);

export function adminObra() {
  const l = libro('los-rios-profundos');
  return g('admin-obra', l.titulo, 'admin', 'admin-catalogo', `
${migas([['Catálogo nacional', 'admin-catalogo.html'], [l.titulo]])}
<div class="flex flex-wrap gap-6 items-start mb-6"><div class="w-28">${portada(l)}</div><div><h1 class="bh-titulo">${l.titulo}</h1><p class="mt-1">${l.autor} · ${l.editorial} · ${l.categoria}</p></div></div>
${alerta('warning', '', 'El Inventario aún no confirmó el registro de la edición impresa. Se vuelve a intentar al registrar un ingreso.', { rol: 'status' })}
<div class="grid xl:grid-cols-2 gap-6 mt-6">
  <form method="get" data-bh-formulario="editar-obra" class="bh-caja space-y-3"><h2 class="bh-subtitulo">Datos de la obra</h2>
    ${campo('Título *', 'titulo', `value="${l.titulo}"`)}${campo('Autor *', 'autor', `value="${l.autor}"`)}
    <label class="flex flex-col gap-1"><span class="font-medium">Descripción (opcional, hasta 600 caracteres, texto plano)</span><textarea name="descripcion" rows="3" class="textarea w-full">${l.desc}</textarea><span class="text-sm">Se muestra en la ficha tal como se escribe. Vacía, la obra queda sin descripción.</span></label>
    <label class="flex flex-col gap-1"><span class="font-medium">Reemplazar la portada (opcional)</span><input type="file" class="file-input w-full" accept="image/*"></label>
    <div data-bh-errores role="alert" hidden></div><button class="btn btn-primary btn-sm">Guardar cambios</button></form>
  <div class="space-y-6">
    <section class="bh-caja space-y-3"><div class="flex flex-wrap items-center justify-between gap-2"><h2 class="bh-subtitulo">Edición impresa</h2>${chip('exito', 'exito', 'A la venta')}</div><p class="font-mono text-sm">ISBN ${l.impreso.isbn}</p>
      <form method="get" data-bh-formulario="editar-edicion" class="flex flex-wrap items-end gap-2"><label class="flex flex-col gap-1"><span class="font-medium">Precio (S/)</span><input name="precio" class="input w-32" value="42,00"></label><button class="btn btn-sm">Guardar precio</button></form>
      <div class="flex flex-wrap gap-2"><a class="btn btn-sm btn-outline" href="admin-ingresos-de-edicion.html">Registrar ingreso</a><form method="get" data-bh-formulario="accion-simple" data-confirmar="¿Dar de baja la edición impresa? Se quita de los carritos y deja de mostrarse."><button class="btn btn-sm btn-ghost">Dar de baja la edición</button></form></div></section>
    <section class="bh-caja space-y-3"><div class="flex flex-wrap items-center justify-between gap-2"><h2 class="bh-subtitulo">Edición digital y licencia</h2>${chip('exito', 'exito', 'A la venta')}</div>
      <p class="text-sm">Licencia comercial · PE, CO, CL · vigente hasta 31/01/2028</p><p class="text-sm bh-partir">Libro: EPUB · 1,1 MB · huella 3f9a…c21e</p>
      <form method="get" data-bh-formulario="editar-edicion" class="space-y-2"><label class="flex flex-col gap-1"><span class="font-medium">Precio (S/, sin IGV)</span><input class="input w-32" value="24,90"></label><label class="flex items-center gap-2"><input type="checkbox" class="checkbox checkbox-sm">Actualizar la licencia</label><button class="btn btn-sm">Guardar cambios</button></form>
      <form method="get" data-bh-formulario="accion-simple" data-confirmar="¿Retirar la edición digital de la venta? Es definitivo; quienes ya la compraron conservan su acceso." class="space-y-2 border-t border-[var(--bh-linea)] pt-3"><label class="flex flex-col gap-1"><span class="font-medium">Motivo del retiro (hasta 300 caracteres)</span><input class="input w-full" maxlength="300"></label><button class="btn btn-sm btn-outline">Retirar de la venta</button></form></section>
  </div>
</div>
<section class="bh-caja border-error mt-6 max-w-2xl"><h2 class="bh-subtitulo">Dar de baja la obra</h2><p class="mt-2 text-sm">Da de baja todas sus ediciones y las quita de los carritos. Los pedidos en curso la siguen mostrando y los accesos concedidos se conservan. No se puede deshacer.</p><form method="get" data-bh-formulario="accion-simple" data-confirmar="¿Dar de baja la obra completa? No se puede deshacer." class="mt-3"><button class="btn btn-error btn-sm">Dar de baja la obra</button></form></section>`, [
    ['Obra dada de baja', `${chip('error', 'candado', 'Dada de baja')}<p class="mt-2">Esta obra está dada de baja: ya no se muestra en el catálogo y no se puede editar. Los pedidos y accesos anteriores la conservan.</p>`],
    ['Conflicto', alerta('error', '', 'Otra persona cambió esta obra. Recarga la página para ver la versión actual.')],
    ['No disponible', noDisponible('No podemos mostrar esta obra ahora.')]
  ]);
}

export const adminIngresos = () => g('admin-ingresos-de-edicion', 'Ingresos de mercadería', 'admin', 'admin-catalogo', `
${migas([['Catálogo nacional', 'admin-catalogo.html'], ['Los ríos profundos', 'admin-obra.html'], ['Ingresos']])}
${cabeza('Ingresos de mercadería', 'Los ríos profundos · ISBN 9786123450021 · vendible en la red: 40<br>Cada lote suma al stock de la fuente de recepción; desde ahí se reparte por traslados. Queda en la auditoría del Inventario.')}
<div class="grid xl:grid-cols-[22rem_minmax(0,1fr)] gap-6">
  <form method="get" data-bh-formulario="registrar-ingreso" class="bh-caja space-y-3 h-fit"><h2 class="bh-subtitulo">Registrar ingreso</h2>
    ${campo('Cantidad recibida (de 1 a 5 000) *', 'cantidad', 'type="number" min="1" max="5000" required')}${campo('Referencia (guía o factura, hasta 80 caracteres)', 'referencia', 'maxlength="80"')}
    <label class="flex flex-col gap-1"><span class="font-medium">Nota (opcional, hasta 500 caracteres)</span><textarea name="nota" maxlength="500" class="textarea w-full" rows="2" aria-describedby="ayuda-nota"></textarea><span id="ayuda-nota" class="text-sm">No escribas datos personales: la nota se conserva por 2 años y luego se borra.</span></label>
    <p class="text-sm">Este formulario es válido hasta las 19:40 (hora de Lima) y sirve para un solo ingreso: si lo envías dos veces, el Inventario aplica uno solo.</p>
    <button class="btn btn-primary btn-sm">Registrar ingreso</button></form>
  <section class="min-w-0"><h2 class="bh-subtitulo mb-3">Últimos ingresos</h2>
    ${tablaBuscable({ buscar: { id: 'buscar-ingresos', etiqueta: 'Buscar ingresos', placeholder: 'Referencia o quién registró', items: 'ingresos', item: 'ingreso', filtros: [{ campo: 'estado', titulo: 'Estado', opciones: [['pendiente', 'Pendiente'], ['registrado', 'Registrado']] }] }, sugerir: [2, 3], aria: 'Ingresos de la edición (se desplaza en horizontal)', caption: 'Ingresos de la edición', cols: ['Fecha', 'Cantidad', 'Referencia', 'Registró', 'Estado', { t: '<span class="sr-only">Acciones</span>' }], filas: [
      `<tr><td>27/11/2026 17:02</td><td>30</td><td>GR-0012</td><td>Administración Central</td><td>${chip('aviso', 'reloj', 'Pendiente')}</td><td><details class="dropdown dropdown-end"><summary class="btn btn-sm">Resolver</summary><div class="dropdown-content z-10 bh-caja w-80 space-y-3 mt-1 shadow-lg"><form method="get" data-bh-formulario="reintentar-ingreso"><button class="btn btn-sm w-full">Reintentar ingreso pendiente</button><p class="text-xs mt-1">Reenvía el mismo ingreso con su misma clave: no duplica el stock. Solo lo puede reintentar quien lo pidió.</p></form><form method="get" data-bh-formulario="conciliar-ingreso" class="space-y-2 border-t border-[var(--bh-linea)] pt-2"><p class="font-medium text-sm">Conciliar ingreso pendiente</p><label class="flex gap-2 text-sm"><input type="radio" name="resultado" value="aplicado" class="radio radio-sm">Sí se aplicó (consta en el Inventario)</label><label class="flex gap-2 text-sm"><input type="radio" name="resultado" value="fallido" class="radio radio-sm">No se aplicó</label><p class="text-xs">Marcarlo como fallido habilita una clave nueva y puede duplicar el stock si el Inventario sí lo aplicó</p><label class="flex gap-2 text-sm"><input type="checkbox" name="confirma" class="checkbox checkbox-sm">Entiendo el riesgo y confirmo que no se aplicó.</label><button class="btn btn-sm">Conciliar</button></form></div></details></td></tr>`,
      `<tr><td>20/11/2026 09:15</td><td>50</td><td>FAC-0981</td><td>Usuario 3f2a9c01</td><td>${chip('exito', 'exito', 'Registrado')}</td><td></td></tr>`] })}
  </section>
</div>`, [
  ['Registrado', alerta('success', '', 'Ingreso registrado.')],
  ['Pendiente', alerta('warning', '', 'Hay un ingreso pendiente de esta edición. Resuélvelo antes de registrar otro: así evitas duplicar el stock.', { rol: 'status' })],
  ['Sin ingresos', '<p>Aún no hay ingresos de esta edición.</p>'],
  ['Edición digital', estado({ titulo: 'Esta edición no recibe ingresos', mensaje: 'Solo una edición impresa activa recibe mercadería; una digital nunca tiene stock.', acciones: '<a class="btn btn-sm" href="admin-obra.html">Volver a la obra</a>' })]
]);

// ---------- Pedidos ----------
export const adminPedidos = () => g('admin-pedidos', 'Pedidos', 'admin', 'admin-pedidos', `
<p class="mb-2"><a class="link text-sm" href="admin-operaciones-fallidas.html">Ver operaciones fallidas</a></p>
${cabeza('Pedidos', 'Todos los pedidos de la red. La lista no muestra datos de contacto: se ven en el detalle del pedido y cada lectura queda auditada.')}
${listaPedidos({ modo: 'personal', hrefDetalle: 'admin-pedido-detalle.html' })}`, [
  ['Sin pedidos', estado({ titulo: 'Aún no hay pedidos', mensaje: 'Los pedidos aparecerán aquí cuando los clientes compren.' })],
  ['No disponible', noDisponible('No podemos mostrar los pedidos ahora. Inténtalo de nuevo en unos minutos.')], sinPermiso]);

export const adminPedidoDetalle = () => g('admin-pedido-detalle', 'Pedido BH-2026-000123', 'admin', 'admin-pedidos', detallePedido({ modo: 'admin', volver: 'admin-pedidos.html', aviso: alerta('success', '', 'Se anularon las líneas que no habían salido y el reembolso quedó registrado.', { foco: true }) }), [
  ['Anulado', alerta('success', '', 'El pedido se anuló y el reembolso quedó registrado.')],
  ['Reembolso pendiente', `${alerta('warning', '', `Hay un reembolso de ${soles(42)} pendiente: la pasarela no lo confirmó todavía y se reintentará.`, { rol: 'status' })}<form method="get" class="mt-2"><button class="btn btn-sm">Reintentar el reembolso</button></form>`],
  ['No hay líneas que anular', estado({ titulo: 'No hay líneas que anular' })]
]);

export const adminOperacionesFallidas = () => g('admin-operaciones-fallidas', 'Operaciones fallidas', 'admin', 'admin-pedidos', `
<p class="mb-2"><a class="link text-sm" href="admin-pedidos.html">← Volver a los pedidos</a></p>
${cabeza('Operaciones fallidas', 'Anulaciones y entregas que quedaron a medias, con los pasos que alcanzaron a hacer. Para reintentar, repite la operación desde el pedido: no se repiten los pasos ya hechos.')}
${tablaBuscable({ buscar: { id: 'buscar-operaciones', etiqueta: 'Buscar operaciones fallidas', placeholder: 'Pedido o motivo', items: 'operaciones fallidas', item: 'operación fallida', filtros: [{ campo: 'operacion', titulo: 'Operación', opciones: [['anulacion', 'Anulación'], ['entrega', 'Entrega']] }] }, sugerir: [1], aria: 'Operaciones fallidas (se desplaza horizontalmente)', caption: 'Operaciones fallidas', cols: ['Operación', 'Pedido', 'Motivo', 'Pasos hechos', 'Cuándo'], filas: [
  `<tr><td>${chip('error', 'error', 'Anulación')}</td><td><a class="link font-mono" href="admin-pedido-detalle.html" aria-label="Ver el pedido 7c1e09ab">7c1e09ab</a></td><td>El servicio no respondió</td><td><ul class="list-disc pl-4 text-sm"><li>Reservas liberadas</li></ul></td><td>28/11/2026 09:12</td></tr>`,
  `<tr><td>${chip('error', 'error', 'Entrega')}</td><td><a class="link font-mono" href="admin-pedido-detalle.html" aria-label="Ver el pedido a40f7d22">a40f7d22</a></td><td>—</td><td>Ninguno</td><td>27/11/2026 16:40</td></tr>`] })}`, [
  ['Vacío', estado({ titulo: 'No hay operaciones fallidas', mensaje: 'Cuando una anulación o una entrega quede a medias, aparecerá aquí con los pasos que alcanzó a hacer.' })]]);

// ---------- Devoluciones y reembolsos ----------
const textoDev = 'Todas las devoluciones y reportes, con el estado de cada línea y su reembolso. Un reembolso pendiente se concilia con la pasarela; la vista de reembolsos de Pagos muestra su estado.';
export const adminDevoluciones = () => g('admin-devoluciones', 'Devoluciones', 'admin', 'admin-devoluciones', `${cabeza('Devoluciones', textoDev, '<a class="link" href="admin-devoluciones-reportes.html">Ver los reportes de archivos defectuosos</a>')}${listaDevoluciones({ href: 'admin-devolucion-detalle.html' })}`, [['Vacío', estado({ icono: 'devolver', titulo: 'Aún no hay devoluciones', mensaje: 'Las devoluciones y los reportes aparecerán aquí.' })]]);
export const adminDevolucionesReportes = () => g('admin-devoluciones-reportes', 'Reportes de archivos defectuosos', 'admin', 'admin-devoluciones', `${cabeza('Reportes de archivos defectuosos', textoDev, '<a class="link" href="admin-devoluciones.html">Ver todas las devoluciones</a>')}${listaDevoluciones({ href: 'admin-devolucion-detalle.html', filas: DEVS.filter((d) => d.reporte) })}`);
export const adminDevolucionDetalle = () => g('admin-devolucion-detalle', 'Devolución 7f3a91c2', 'admin', 'admin-devoluciones', detalleDevolucion({ modo: 'admin', volver: 'admin-devoluciones.html' }), [
  ['Reporte abierto', `<div class="flex gap-2"><button class="btn btn-primary btn-sm">Aprobar el reporte</button><button class="btn btn-outline btn-sm">Rechazar el reporte</button></div>`],
  ['Aprobada', alerta('success', '', 'La devolución quedó aprobada.')],
  ['Inventario rechazó', alerta('error', 'El Inventario rechazó el reingreso', 'La devolución sigue sin recibirse. Avisa a soporte con el código que ves abajo.')], ...avisosDevolucion().slice(1)]);

export const adminReembolsos = () => g('admin-reembolsos', 'Reembolsos pendientes', 'admin', 'admin-reembolsos', `
${cabeza('Reembolsos pendientes')}
${tablaBuscable({ buscar: { id: 'buscar-reembolsos', etiqueta: 'Buscar reembolsos', placeholder: 'Origen o motivo', items: 'reembolsos', item: 'reembolso', filtros: [{ campo: 'estado', titulo: 'Estado', opciones: [['pendiente', 'Pendiente', /Pendiente/], ['pedido', 'Pedido a la pasarela']] }, { campo: 'origen', titulo: 'Origen', opciones: [['anulacion', 'Anulación del pedido'], ['devolucion', 'Devolución'], ['compensacion', 'Compensación de un cobro']] }] }, sugerir: [0, 3], aria: 'Reembolsos pendientes (se desplaza en horizontal)', caption: 'Reembolsos pendientes', cols: ['Origen', { t: 'Monto', clase: 'text-right' }, 'Estado', 'Motivo', 'Intentos', 'Creado', { t: '<span class="sr-only">Acciones</span>' }], filas: [
  ['Anulación del pedido', 42, 'Pendiente', 'La pasarela no respondió', 2, '28/11/2026 09:12'], ['Devolución', 14.9, 'Pedido a la pasarela', 'Aún no se pide', 0, '22/11/2026 11:30'], ['Compensación de un cobro', 64.9, 'Pendiente', 'La pasarela lo rechazó', 3, '19/11/2026 08:05']].map(([o, m, e, mo, i, c], k) => `<tr><td>${o}</td><td class="text-right tabular-nums">${soles(m)}</td><td>${chip(e === 'Pendiente' ? 'aviso' : 'info', 'reloj', e)}</td><td>${mo}</td><td class="tabular-nums">${i}</td><td class="whitespace-nowrap">${c}</td><td><form method="get"><input type="hidden" name="reembolsoId" value="r${k}"><button class="btn btn-sm">${ic('reintentar', 'size-4')}Reintentar</button></form></td></tr>`) })}`, [['Vacío', '<p>No hay reembolsos pendientes.</p>'], ['Fallo (hoy sin menú)', noDisponible('No podemos continuar con tu compra ahora. No se hizo ningún cobro.')]]);

// ---------- Costos de envío (nueva en v0.1.3) ----------
export function adminCostos() {
  const propios = { LIM: 25, CUS: 35 };
  const filas = sucursales.map((s) => {
    const v = propios[s.codigo];
    return `<tr><th scope="row" class="font-normal"><span class="font-semibold">${s.nombre}</span><span class="block text-sm font-mono">${s.codigo}</span></th><td><span class="font-display text-xl tabular-nums">${soles(v ?? 30)}</span><span class="ml-2">${v ? chip('exito', 'exito', 'Propio') : chip('info', 'info', 'Predeterminado')}</span></td>
    <td><form method="get" action="" class="flex items-center gap-2"><input type="hidden" name="sucursal" value="${s.codigo}"><label class="input input-sm w-32"><span aria-hidden="true">S/</span><span class="sr-only">Costo de envío de ${s.nombre} en soles</span><input type="number" name="importe" min="0" max="500" step="0.01" required value="${(v ?? 30).toFixed(2)}"></label><button class="btn btn-sm" aria-label="Guardar el costo de ${s.nombre}">Guardar</button></form></td></tr>`;
  });
  return g('admin-costos-de-envio', 'Costo de envío por sucursal', 'admin', 'admin-costos-de-envio', `
${cabeza('Costo de envío por sucursal', `Una compra a domicilio suma el costo de cada sucursal que atiende sus libros. El recojo es gratis. Sin un costo propio rige el predeterminado, ${soles(30)}. Los pagos ya iniciados conservan su total.`)}
${alerta('success', '', `Guardamos el costo de Cusco: ${soles(35)}.`, { foco: true })}
<div class="mt-4">${tablaBuscable({ buscar: { id: 'buscar-costos', etiqueta: 'Buscar sucursales', placeholder: 'Sucursal o código', items: 'sucursales', item: 'sucursal', filtros: [{ campo: 'costo', titulo: 'Costo', opciones: [['propio', 'Propio'], ['predeterminado', 'Predeterminado']] }] }, sugerir: [0], aria: 'Costos de envío por sucursal (se desplaza en horizontal)', caption: 'Costos de envío por sucursal', cols: ['Sucursal', 'Costo vigente', 'Cambiar (S/, de 0,00 a 500,00)'], filas })}</div>`, [['Fallo (hoy sin menú)', noDisponible('No podemos continuar con tu compra ahora. No se hizo ningún cobro.')]]);
}

// ---------- Biblioteca ----------
export const adminAyudas = () => g('admin-ayudas-de-biblioteca', 'Ayudas de la biblioteca', 'admin', 'admin-ayudas-de-biblioteca', `
${cabeza('Ayudas de la biblioteca', 'Solicitudes de los clientes sobre sus libros digitales. No muestran datos de la cuenta: se atienden por el acceso. Restituir descargas queda en la auditoría con su motivo.')}
${tablaBuscable({ buscar: { id: 'buscar-ayudas', etiqueta: 'Buscar solicitudes de ayuda', placeholder: 'Acceso o motivo', items: 'solicitudes', item: 'solicitud', filtros: [{ campo: 'estado', titulo: 'Estado', opciones: [['abierta', 'Abierta'], ['cerrada', 'Cerrada']] }, { campo: 'motivo', titulo: 'Motivo', opciones: [['descargas', 'Se agotaron mis descargas'], ['archivo', 'El archivo no abre'], ['otro', 'Otro problema']] }] }, sugerir: [0, 1], aria: 'Solicitudes de ayuda de la biblioteca (se desplaza en horizontal)', caption: 'Solicitudes de ayuda', cols: ['Acceso', 'Motivo', 'Pedida', 'Estado', { t: '<span class="sr-only">Acciones</span>' }], filas: [
  ['5d2e81aa', 'Se agotaron mis descargas', '27/11/2026', true], ['9b0c3f14', 'El archivo no abre', '25/11/2026', true], ['e17a6c03', 'Otro problema', '20/11/2026', false]].map(([a, m, f, ab]) => `<tr><td class="font-mono">${a}</td><td>${m}</td><td>${f}</td><td>${ab ? chip('info', 'bandeja', 'Abierta') : `${chip('exito', 'exito', 'Cerrada')}<span class="block text-sm">Cerrada: 21/11/2026</span>`}</td><td>${ab ? `<form method="get" class="flex flex-wrap items-end gap-2"><input type="hidden" name="ayudaId" value="${a}"><label class="flex flex-col gap-1 text-sm">Cantidad<input type="number" name="cantidad" min="1" max="5" value="1" class="input input-sm w-16"></label><label class="flex flex-col gap-1 text-sm">Motivo<select name="motivo" class="select select-sm"><option>La descarga falló o se interrumpió</option><option>El archivo era defectuoso</option><option>Error del sistema</option><option>Otro motivo</option></select></label><button class="btn btn-sm btn-primary" aria-label="Restituir y cerrar la ayuda del acceso ${a}">Restituir y cerrar</button><button class="btn btn-sm btn-ghost" formaction="" aria-label="Cerrar sin restituir la ayuda del acceso ${a}">Cerrar sin restituir</button></form>` : ''}</td></tr>`) })}`, [['Vacío', estado({ titulo: 'No hay solicitudes de ayuda', mensaje: 'No hay solicitudes abiertas por atender.' })]]);

export const adminBibliotecaCliente = () => g('admin-biblioteca-de-cliente', 'Biblioteca del cliente', 'admin', '', `
${cabeza('Biblioteca del cliente')}
${alerta('info', '', 'Esta consulta queda registrada en la auditoría con tu usuario y la cuenta consultada. Si no se puede registrar, no se muestra.', { rol: 'note' })}
<h2 class="bh-subtitulo mt-6 mb-3">Libros digitales de la cuenta 4e7b21d0</h2>
${tablaBuscable({ buscar: { id: 'buscar-biblioteca', etiqueta: 'Buscar en la biblioteca del cliente', placeholder: 'Título del libro', items: 'libros', item: 'libro', filtros: [{ campo: 'estado', titulo: 'Estado', opciones: [['disponible', 'Disponible'], ['revision', 'En revisión'], ['ayuda', 'Ayuda abierta']] }] }, sugerir: [0], aria: 'Libros digitales de la cuenta consultada (se desplaza en horizontal)', caption: 'Libros digitales', cols: ['Libro', 'Formato', 'Comprado', 'Estado', 'Descargas', 'Restituir descargas'], filas: [
  `<tr><td>Trilce</td><td>EPUB</td><td>27/11/2026</td><td>${chip('exito', 'exito', 'Disponible')}</td><td>1 de 5 descargas usadas</td><td><form method="get" class="flex flex-wrap items-end gap-2"><input type="hidden" name="cuentaId" value="4e7b21d0"><label class="flex flex-col gap-1 text-sm">Cantidad<input type="number" min="1" max="5" value="1" class="input input-sm w-16"></label><label class="flex flex-col gap-1 text-sm">Motivo<select class="select select-sm"><option>La descarga falló o se interrumpió</option></select></label><button class="btn btn-sm" aria-label="Restituir descargas de Trilce">Restituir</button></form></td></tr>`,
  `<tr><td>Aves sin nido</td><td>PDF</td><td>20/10/2026</td><td>${chip('info', 'reloj', 'En revisión')} ${chip('aviso', 'bandeja', 'Ayuda abierta')}</td><td>2 de 5 descargas usadas</td><td></td></tr>`] })}`, [['Vacío', estado({ icono: 'libro', titulo: 'Este cliente no tiene libros digitales', mensaje: 'Todavía no compró ningún libro digital.' })]]);

// ---------- Reclamaciones ----------
export const adminReclamaciones = () => g('admin-reclamaciones', 'Hojas de reclamación', 'admin', 'admin-reclamaciones', `
${cabeza('Hojas de reclamación')}
${tablaBuscable({ buscar: { id: 'buscar-hojas', etiqueta: 'Buscar hojas de reclamación', placeholder: 'Número de hoja', items: 'hojas', item: 'hoja', filtros: [{ campo: 'estado', titulo: 'Estado', opciones: [['pendiente', 'Pendiente de respuesta'], ['respondida', 'Respondida'], ['descartada', 'Descartada']] }, { campo: 'tipo', titulo: 'Tipo', opciones: [['reclamo', 'Reclamo'], ['queja', 'Queja']] }, { campo: 'aviso', titulo: 'Aviso por correo', opciones: [['enviado', 'Aviso enviado'], ['pendiente', 'Aviso pendiente de enviar']] }] }, sugerir: [0], aria: 'Hojas de reclamación (se desplaza en horizontal)', caption: 'Hojas de reclamación', cols: ['Número', 'Fecha', 'Tipo', 'Estado', 'Aviso'], filas: [
  ['2026-000042', '28/11/2026', 'Reclamo', chip('info', 'reloj', 'Pendiente de respuesta'), '—'], ['2026-000031', '05/11/2026', 'Queja', chip('exito', 'exito', 'Respondida'), 'Aviso enviado'], ['2026-000029', '01/11/2026', 'Reclamo', chip('exito', 'exito', 'Respondida'), 'Aviso pendiente de enviar'], ['2026-000027', '28/10/2026', 'Queja', chip('neutro', 'candado', 'Descartada'), '—']].map(([n, f, t, e, a]) => `<tr><td><a class="link font-mono" href="admin-reclamacion-detalle.html">${n}</a></td><td>${f}</td><td>${t}</td><td>${e}</td><td>${a}</td></tr>`) })}`, [['Vacío', '<p>No hay hojas con este filtro.</p>']]);

export const adminReclamacionDetalle = () => g('admin-reclamacion-detalle', 'Hoja 2026-000042', 'admin', 'admin-reclamaciones', `
${cabeza('Hoja 2026-000042')}
${alerta('info', '', 'Esta consulta queda registrada en la auditoría. Los datos personales de la hoja no se copian a ningún otro lugar.', { rol: 'note' })}
<div class="grid xl:grid-cols-2 gap-6 mt-6">
  <dl class="bh-datos bh-caja">${[['Registrada', '28/11/2026 (plazo: 13/12/2026)'], ['Tipo', 'Reclamo'], ['Estado', 'Pendiente de respuesta'], ['Nombre', 'Lectora de Ejemplo'], ['Documento', '00000000'], ['Domicilio', 'Jr. Ejemplo 456, Ayacucho'], ['Correo', 'lectora@ejemplo.test'], ['Bien contratado', 'Los ríos profundos (impreso)'], ['Monto reclamado', soles(42)], ['Pedido', 'BH-2026-000123'], ['Detalle', 'El libro llegó con la tapa dañada.'], ['Respuesta', '—'], ['Aviso por correo', '—']].map(([a, b]) => `<dt>${a}</dt><dd>${b}</dd>`).join('')}</dl>
  <form method="get" class="bh-caja space-y-3 h-fit"><p class="text-sm">${ic('aviso', 'size-4 inline')} No escribas el documento ni el domicilio del consumidor en la respuesta: no hace falta y se conserva dos años.</p>
    <label class="flex flex-col gap-1"><span class="font-medium">Respuesta al consumidor (hasta 3000 caracteres)</span><textarea name="respuesta" rows="6" maxlength="3000" class="textarea w-full"></textarea></label>
    <div class="flex flex-wrap gap-2"><button class="btn btn-primary btn-sm">Responder</button><button class="btn btn-ghost btn-sm" formaction="">Descartar por spam</button></div></form>
</div>
<p class="mt-4"><a class="link" href="admin-reclamaciones.html">Volver al listado</a></p>`, [['Aviso pendiente', '<button class="btn btn-sm">Reintentar el aviso por correo</button>'], ['Ya no admite la acción', alerta('error', 'Esta hoja ya no admite esa acción', '')]]);

// ---------- Usuarios ----------
const ROLES_OPC = '<option value="EncargadoDeSucursal">Encargado de sucursal</option><option value="Logistica">Personal de logística</option><option value="AdministradorCentral">Administración central</option>';
export const adminUsuarios = () => g('admin-usuarios', 'Usuarios y roles', 'admin', 'admin-usuarios', `
${cabeza('Usuarios y roles', 'Crea usuarios del personal, cambia su rol y sucursal, desactívalos o restablece su contraseña o su segundo factor. Cada acción queda en la auditoría.')}
<section role="region" aria-label="Resultado" class="space-y-3 mb-6">
  ${alerta('success', '', 'Creamos el usuario. Entrégale la contraseña temporal: solo se muestra ahora.', { foco: true })}
  <dl class="bh-datos bh-caja">${[['Identificador', '8c2d4e10-0000-4000-8000-000000000001'], ['Nombre', 'Encargada de Piura (ejemplo)'], ['Correo', 'piura@ejemplo.test'], ['Rol', 'Encargado de sucursal'], ['Sucursal', 'PIU'], ['Estado', 'Activo']].map(([a, b]) => `<dt>${a}</dt><dd class="bh-partir">${b}</dd>`).join('')}</dl>
  ${alerta('warning', '', 'Contraseña temporal (solo se muestra ahora, vence el 05/12/2026): <code class="font-mono">Ejemplo-Temporal-4821</code>', { rol: 'status' })}
</section>
<section aria-labelledby="h-personal" class="mb-8"><h2 id="h-personal" class="bh-subtitulo mb-3">Personal registrado</h2>
${tablaBuscable({ buscar: { id: 'buscar-personal', etiqueta: 'Buscar en el personal', placeholder: 'Correo, nombre o identificador', items: 'personas', item: 'persona', filtros: [{ campo: 'rol', titulo: 'Rol', opciones: [['admin', 'Administración central'], ['encargado', 'Encargado de sucursal'], ['logistica', 'Personal de logística']] }, { campo: 'estado', titulo: 'Estado', opciones: [['activo', 'Activo'], ['desactivado', 'Desactivado']] }] }, sugerir: [0, 1], aria: 'Personal registrado (se desplaza en horizontal)', caption: 'Personal registrado', cols: ['Correo', 'Nombre', 'Rol', 'Estado', 'Identificador'], filas: [
  ['admin@ejemplo.test', 'Administración Central', 'Administración central', 'Activo', '1a2b3c4d…'], ['ayacucho@ejemplo.test', 'Encargado de Ayacucho', 'Encargado de sucursal · con sucursal', 'Activo', '5e6f7a8b…'], ['logistica@ejemplo.test', 'Logística Nacional', 'Personal de logística', 'Activo', '9c0d1e2f…'], ['cusco@ejemplo.test', 'Encargada de Cusco', 'Encargado de sucursal · con sucursal', 'Desactivado', '3a4b5c6d…']].map(([c, n, r, e, i]) => `<tr><td>${c}</td><td>${n}</td><td>${r}</td><td>${e === 'Activo' ? chip('exito', 'exito', e) : chip('error', 'candado', e)}</td><td class="font-mono text-sm">${i}</td></tr>`) })}
<p class="text-sm mt-2">Se muestran los primeros 50. Para otra persona usa su identificador en las acciones de abajo.</p></section>
<div class="grid xl:grid-cols-3 gap-4">
  <form method="get" class="bh-caja space-y-3"><h2 class="font-display text-xl">Crear un usuario del personal</h2>${campo('Nombre completo', 'nombre')}${campo('Correo electrónico', 'correo', '', 'email')}<label class="flex flex-col gap-1"><span class="font-medium">Rol</span><select name="rol" class="select w-full">${ROLES_OPC}</select></label>${campo('Sucursal (código, solo para encargados)', 'sucursal')}<button class="btn btn-primary btn-sm">Crear y mostrar la contraseña temporal</button></form>
  <form method="get" class="bh-caja space-y-3"><h2 class="font-display text-xl">Cambiar el rol de un usuario</h2>${campo('Identificador del usuario', 'usuarioId')}<label class="flex flex-col gap-1"><span class="font-medium">Rol nuevo</span><select name="rol" class="select w-full">${ROLES_OPC}<option value="Cliente">Cliente</option></select></label>${campo('Sucursal (código, solo para encargados)', 'sucursal')}<button class="btn btn-sm">Cambiar el rol</button></form>
  <form method="get" class="bh-caja space-y-3"><h2 class="font-display text-xl">Otras acciones sobre un usuario</h2>${campo('Identificador del usuario', 'usuarioId')}<div class="flex flex-wrap gap-2"><button class="btn btn-sm" formaction="">Desactivar</button><button class="btn btn-sm" formaction="">Reactivar</button><button class="btn btn-sm" formaction="">Restablecer la contraseña</button><button class="btn btn-sm" formaction="">Restablecer el segundo factor</button></div></form>
</div>`, [['Error', alerta('error', '', 'No pudimos hacerlo porque algo cambió o el correo ya está en uso. Revisa e inténtalo de nuevo.')], ['Lista no disponible', '<p>No pudimos leer la lista ahora. Puedes seguir usando las acciones con el identificador del usuario.</p>']]);

// ---------- Solicitudes de datos ----------
export const adminSolicitudes = () => g('admin-solicitudes-de-datos', 'Solicitudes sobre datos personales', 'admin', 'admin-solicitudes-de-datos', `
${cabeza('Solicitudes sobre datos personales', 'Acceso, rectificación, cancelación y oposición (Ley N.° 29733), ordenadas por fecha límite. Una solicitud en atención cuenta como sin atender.')}
${tablaBuscable({ buscar: { id: 'buscar-solicitudes', etiqueta: 'Buscar solicitudes de datos', placeholder: 'Tipo o fecha', items: 'solicitudes', item: 'solicitud', filtros: [{ campo: 'tipo', titulo: 'Tipo', opciones: [['acceso', 'Acceso'], ['rectificacion', 'Rectificación', 'Rectificacion'], ['cancelacion', 'Cancelación', 'Cancelacion'], ['oposicion', 'Oposición', 'Oposicion']] }, { campo: 'estado', titulo: 'Estado', opciones: [['vencida', 'Vencida sin atender', 'VENCIDA'], ['recibida', 'Recibida', 'recibida'], ['atencion', 'En atención', 'en-atencion'], ['atendida', 'Atendida', ' atendida']] }] }, sugerir: [0], aria: 'Solicitudes sobre datos personales (se desplaza en horizontal)', caption: 'Solicitudes sobre datos personales', cols: ['Tipo', 'Estado', 'Recibida', 'Fecha límite', { t: '<span class="sr-only">Abrir</span>' }], filas: [
  ['Cancelacion', 'recibida · VENCIDA sin atender', '01/10/2026', '21/10/2026'], ['Acceso', 'en-atencion', '20/11/2026', '10/12/2026'], ['Rectificacion', 'atendida', '02/11/2026', '22/11/2026']].map(([t, e, r, f]) => `<tr><td>${t}</td><td>${e.includes('VENCIDA') ? `<span class="inline-flex items-center gap-1.5 font-semibold">${ic('aviso', 'size-4 text-error')}${e}</span>` : e}</td><td>${r}</td><td>${f}</td><td><a class="btn btn-sm" href="admin-solicitud-detalle.html">Abrir</a></td></tr>`) })}`, [['Vacío', '<p>No hay solicitudes.</p>'], ['Respondida', alerta('success', '', 'Registramos la respuesta.')]]);

export const adminSolicitudDetalle = () => g('admin-solicitud-detalle', 'Solicitud de datos', 'admin', 'admin-solicitudes-de-datos', `
${cabeza('Solicitud sobre datos personales')}
<div class="grid xl:grid-cols-2 gap-6">
  <dl class="bh-datos bh-caja h-fit">${[['Tipo', 'Acceso'], ['Estado', 'en-atencion'], ['Recibida', '20/11/2026'], ['Fecha límite', '10/12/2026'], ['Titular', '4e7b21d0-0000-4000-8000-000000000002'], ['Respuesta', '—'], ['Motivo', '—']].map(([a, b]) => `<dt>${a}</dt><dd class="bh-partir">${b}</dd>`).join('')}</dl>
  <form method="get" action="admin-solicitudes-de-datos.html" class="bh-caja space-y-3"><h2 class="bh-subtitulo">Responder</h2>
    <label class="flex flex-col gap-1"><span class="font-medium">Resolución</span><select name="resolucion" class="select w-full"><option>En atención</option><option>Atendida</option><option>Rechazada (indica el motivo)</option></select></label>
    <label class="flex flex-col gap-1"><span class="font-medium">Respuesta al titular</span><textarea name="respuesta" maxlength="2000" rows="4" class="textarea w-full"></textarea></label>
    <label class="flex flex-col gap-1"><span class="font-medium">Motivo del rechazo</span><textarea name="motivo" maxlength="500" rows="2" class="textarea w-full"></textarea></label>
    <div class="flex gap-2"><button class="btn btn-primary btn-sm">Registrar la respuesta</button><a class="btn btn-ghost btn-sm" href="admin-solicitudes-de-datos.html">Volver a la lista</a></div></form>
</div>`, [['Error', alerta('error', '', 'Revisa la resolución, la respuesta y el motivo.')]]);

// ---------- Auditoría y alertas ----------
export const adminAuditoria = () => g('admin-auditoria', 'Auditoría', 'admin', 'admin-auditoria', `
${cabeza('Auditoría', 'Registros del E-commerce y del Inventario, de lo más reciente a lo más antiguo. Las horas son de Lima.')}
${tablaBuscable({ buscar: { id: 'buscar-auditoria', etiqueta: 'Buscar en la auditoría', placeholder: 'Acción, usuario, objeto o texto', items: 'registros', item: 'registro', filtros: [{ campo: 'origen', titulo: 'Origen', opciones: [['ecommerce', 'E-commerce'], ['inventario', 'Inventario']] }, { campo: 'resultado', titulo: 'Resultado', opciones: [['correcto', 'Correcto'], ['rechazado', 'Rechazado', 'Rechazado']] }, { campo: 'accion', titulo: 'Acción', tipo: 'lista', opciones: [['costo', 'costo-de-envio.cambiado'], ['reserva', 'reserva.creada'], ['ingreso', 'ingreso.fallido']] }] }, sugerir: [2, 3, 5], aria: 'Registros de auditoría (se desplaza en horizontal)', caption: 'Registros de auditoría', cols: ['Hora (Lima)', 'Servicio', 'Acción', 'Usuario', 'Resultado', 'Objeto', 'Detalle'], filas: [
  ['28/11/2026 19:02', 'E-commerce', 'costo-de-envio.cambiado', 'Usuario 1a2b3c4d (AdministradorCentral)', 'Correcto', 'sucursal/CUS', 'anterior: 30,00 · nuevo: 35,00'],
  ['28/11/2026 18:44', 'Inventario', 'reserva.creada', 'Integración', 'Correcto', 'pedido/7c1e09ab', 'lineas: 4 · sucursales: AYA, CUS'],
  ['28/11/2026 18:40', 'E-commerce', 'ingreso.fallido', 'Anónimo', 'Rechazado: credenciales', 'cuenta/—', 'ip: 203.0.113.0/24']].map((c) => `<tr>${c.map((x, i) => `<td class="${i === 0 ? 'whitespace-nowrap' : ''} ${i === 2 || i === 5 ? 'font-mono text-sm' : ''} ${i === 6 ? 'text-sm min-w-[14rem]' : ''}">${x}</td>`).join('')}</tr>`) })}
<p class="text-sm mt-3">El rango de fechas (desde y hasta) lo aplica el servidor; aquí se filtra lo ya cargado.</p><a class="btn btn-sm mt-3" href="">Ver más antiguos</a>`, [
  ['Inventario sin leer', alerta('warning', '', 'No pudimos leer los registros del Inventario. Se muestran los del E-commerce; intenta de nuevo en unos minutos.', { rol: 'status' })],
  ['Sin registros', estado({ icono: 'escudo', titulo: 'Sin registros', mensaje: 'No hay registros que coincidan con los filtros.' })], sinPermiso]);

export const adminAlertas = () => g('admin-alertas', 'Alertas de seguridad', 'admin', 'admin-alertas', `
${cabeza('Alertas de seguridad', 'Eventos de seguridad que pasaron el umbral. Marca una alerta como revisada cuando la hayas atendido: solo se dan por vistas las ocurrencias que ya aparecían.')}
${tablaBuscable({ buscar: { id: 'buscar-alertas', etiqueta: 'Buscar alertas', placeholder: 'Nombre de la alerta', items: 'alertas', item: 'alerta', filtros: [{ campo: 'estado', titulo: 'Estado', opciones: [['pendiente', 'Pendiente de revisar'], ['revisada', 'Revisada', 'Revisada el']] }, { campo: 'servicio', titulo: 'Servicio', opciones: [['ecommerce', 'E-commerce'], ['inventario', 'Inventario']] }] }, sugerir: [0], aria: 'Alertas de seguridad (se desplaza en horizontal)', caption: 'Alertas de seguridad', cols: ['Alerta', 'Servicio', 'Primera', 'Última', 'Ocurrencias', 'Estado', { t: '<span class="sr-only">Marcar como revisada</span>' }], filas: [
  ['Muchos ingresos fallidos desde un mismo origen', 'E-commerce', '28/11/2026 18:30', '28/11/2026 18:41', '14 (6 sin revisar)', false],
  ['Accesos fuera de alcance de sucursal', 'Inventario', '25/11/2026 10:02', '25/11/2026 10:05', '3 (0 sin revisar)', true]].map(([a, s, p, u, o, r]) => `<tr><td class="min-w-[14rem]">${a}</td><td>${s}</td><td class="whitespace-nowrap">${p}</td><td class="whitespace-nowrap">${u}</td><td>${o}</td><td>${r ? chip('exito', 'exito', 'Revisada el 25/11/2026') : chip('aviso', 'campana', 'Pendiente de revisar')}</td><td>${r ? '' : '<form method="get"><input type="hidden" name="alertaId" value="a1"><input type="hidden" name="contadorVisto" value="14"><button class="btn btn-sm">Marcar como revisada</button></form>'}</td></tr>`) })}
<a class="btn btn-sm mt-4" href="">Ver más antiguas</a>`, [['Revisada', alerta('success', '', 'Marcamos la alerta como revisada.')], ['Sin alertas', estado({ icono: 'escudo', titulo: 'Sin alertas', mensaje: 'No hay alertas de seguridad.' })]]);

// ---------- Sucursal ----------
export const sucursalPedidos = () => g('sucursal-pedidos-de-recojo', 'Pedidos de recojo', 'encargado', 'sucursal-pedidos-de-recojo', `
${cabeza('Pedidos de recojo', 'Los pedidos que los clientes recogen en esta sucursal. Aquí no se muestran datos de contacto del cliente.')}
${listaPedidos({ modo: 'personal', filas: PEDIDOS.filter((p) => p.sucs.includes('AYA') && p.entrega === 'Recojo en sucursal'), hrefDetalle: 'sucursal-pedido-detalle.html', conSucursal: false })}`, [['Vacío', estado({ titulo: 'Aún no hay pedidos', mensaje: 'Los pedidos de recojo de esta sucursal aparecerán aquí.' })], sinPermiso]);

export const sucursalPedidoDetalle = () => g('sucursal-pedido-detalle', 'Pedido BH-2026-000123', 'encargado', 'sucursal-pedidos-de-recojo', detallePedido({ modo: 'sucursal', volver: 'sucursal-pedidos-de-recojo.html', aviso: alerta('success', '', 'Las líneas pasaron a preparación. 1 línea no cambió: esperan su traslado o ya habían cambiado de estado.', { foco: true }) }), [
  ['Listas', alerta('success', '', 'Las líneas se marcaron como listas.')], ['Entregado', alerta('success', '', 'La entrega quedó registrada.')], ['Espera traslado', estado({ icono: 'camion', titulo: 'El libro aún espera su traslado' })]]);

export const sucursalDevoluciones = () => g('sucursal-devoluciones', 'Devoluciones de impresos', 'encargado', 'sucursal-devoluciones', `
${cabeza('Devoluciones de impresos', 'Los libros impresos que los clientes devuelven a esta sucursal. Aprueba o rechaza cada solicitud y confirma la recepción cuando el libro llegue.')}
${listaDevoluciones({ href: 'sucursal-devolucion-detalle.html' })}`, [['Vacío', estado({ icono: 'devolver', titulo: 'Aún no hay devoluciones', mensaje: 'Las devoluciones de impresos de esta sucursal aparecerán aquí.' })]]);

export const sucursalDevolucionDetalle = () => g('sucursal-devolucion-detalle', 'Devolución 7f3a91c2', 'encargado', 'sucursal-devoluciones', detalleDevolucion({ modo: 'sucursal', volver: 'sucursal-devoluciones.html' }), [
  ['Recibida', alerta('success', '', 'La recepción quedó confirmada y el reembolso está en curso.')], ['Rechazada', alerta('success', '', 'La devolución quedó rechazada.')]]);

// ---------- Logística ----------
const ESTADO_ENVIO = { singuia: ['info', 'reloj', 'Sin guía'], conguia: ['info', 'bandeja', 'Con guía'], reparto: ['info', 'camion', 'En reparto'], entregado: ['exito', 'exito', 'Entregado'], cancelado: ['error', 'candado', 'Cancelado'] };
export const logisticaEnvios = () => g('logistica-envios', 'Envíos', 'logistica', 'logistica-envios', `
${cabeza('Envíos', 'Pide la guía al operador, pasa el envío a reparto cuando el Inventario descuenta los libros y márcalo entregado. Aquí no se muestran los datos de contacto del cliente.')}
${alerta('success', '', 'Guía generada.', { foco: true })}
<div class="mt-4">${tablaBuscable({ buscar: { id: 'buscar-envios', etiqueta: 'Buscar envíos', placeholder: 'Envío, pedido o guía', items: 'envíos', item: 'envío', filtros: [{ campo: 'estado', titulo: 'Estado', opciones: [['singuia', 'Sin guía', /Sin guía.*Sin guía|Generar guía/], ['conguia', 'Con guía'], ['reparto', 'En reparto'], ['entregado', 'Entregado'], ['cancelado', 'Cancelado']] }, { campo: 'origen', titulo: 'Sucursal de origen', tipo: 'lista', opciones: [['aya', 'AYA · Ayacucho', ' AYA '], ['cus', 'CUS · Cusco', ' CUS '], ['tru', 'TRU · Trujillo', ' TRU '], ['piu', 'PIU · Piura', ' PIU ']] }] }, sugerir: [0, 3], aria: 'Envíos (se desplaza en horizontal)', caption: 'Envíos', cols: ['Envío', 'Origen', 'Estado', 'Guía', 'Fechas', { t: '<span class="sr-only">Acción</span>' }], filas: [
  ['3e9a0b51', 'BH-2026-000123', 2, 'AYA', 'singuia', '', 'Generar guía'], ['b71c2d08', 'BH-2026-000123', 1, 'CUS', 'conguia', 'SIM-0004522 · Operador simulado', 'Pasar a en reparto'], ['c0de4a19', 'BH-2026-000097', 2, 'TRU', 'reparto', 'SIM-0004480 · Operador simulado', 'Marcar entregado'], ['d2f81e66', 'BH-2026-000097', 1, 'PIU', 'entregado', 'SIM-0004481 · Operador simulado', '']].map(([e, p, n, o, s, gu, ac]) => `<tr id="envio-${e}"><td><span class="font-mono font-semibold">${e}</span><span class="block text-sm">Pedido ${p.slice(-8)} · ${n} ${n === 1 ? 'línea' : 'líneas'}</span></td><td class="font-mono">${o}</td><td>${chip(...ESTADO_ENVIO[s])}</td><td class="text-sm">${gu || 'Sin guía'}</td><td class="text-sm whitespace-nowrap">Creado: 27/11/2026 19:00<br>Última: 28/11/2026 09:30</td><td>${ac ? `<form method="get"><button class="btn btn-sm ${s === 'singuia' ? 'btn-primary' : ''} whitespace-nowrap" aria-label="${ac} del envío ${e}">${ac}</button></form>` : ''}</td></tr>`) })}</div>`, [
  ['Vacío', estado({ icono: 'camion', titulo: 'Aún no hay envíos', mensaje: 'Los pedidos a domicilio aparecerán aquí cuando sus libros estén listos para despachar.' })],
  ['Operador sin respuesta', alerta('error', 'El operador logístico no respondió', '')],
  ['Encargado (sin permiso)', estado({ icono: 'candado', titulo: 'No tienes acceso', mensaje: 'Tu cuenta no tiene acceso a esta sección.' })],
  ['No disponible', noDisponible('No podemos operar los envíos ahora. No se cambió nada.')]]);

export const logisticaPedidos = () => g('logistica-pedidos', 'Pedidos a domicilio', 'logistica', 'logistica-pedidos', `
${cabeza('Pedidos a domicilio', 'Los pedidos a domicilio de toda la red. La lista no muestra datos de contacto: se ven en el detalle del pedido y cada lectura queda auditada.')}
${listaPedidos({ modo: 'personal', filas: PEDIDOS.filter((p) => p.entrega === 'Entrega a domicilio'), hrefDetalle: 'logistica-pedido-detalle.html' })}`, [['Vacío', estado({ titulo: 'Aún no hay pedidos', mensaje: 'Los pedidos a domicilio aparecerán aquí cuando los clientes los compren.' })]]);

export const logisticaPedidoDetalle = () => g('logistica-pedido-detalle', 'Pedido BH-2026-000123', 'logistica', 'logistica-pedidos', detallePedido({ modo: 'logistica', volver: 'logistica-pedidos.html', aviso: alerta('warning', '', `Hay un reembolso de ${soles(42)} pendiente: la pasarela no lo confirmó todavía y se reintentará.`, { rol: 'status' }) }), [['Listas', alerta('success', '', 'Las líneas se marcaron como listas.')]]);
