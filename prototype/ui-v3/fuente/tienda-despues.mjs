// Tienda: después de comprar, Libro de Reclamaciones y cuenta nueva.
import { libro } from './datos.mjs';
import { ic, chip, esc, soles, portada, pagina, estado, noDisponible, alerta, tabla, paginacion, campoContrasena, buscador, fila, tablaBuscable } from './base.mjs';
import { listaPedidos, detallePedido, seguimiento, listaDevoluciones, detalleDevolucion, avisosDevolucion } from './compartidas.mjs';

export const misPedidos = () => pagina({ id: 'tienda-mis-pedidos', titulo: 'Mis pedidos', activo: 'pedidos', cuerpo: `
<h1 class="bh-titulo">Mis pedidos</h1>
<p class="bh-suave mt-2 mb-6 max-w-2xl">Aquí ves el estado de cada compra: cuándo llega tu traslado, cuándo puedes recogerla o cuándo sale a reparto.</p>
${listaPedidos()}`, variantes: [
  ['Sin pedidos', estado({ titulo: 'Aún no hay pedidos', mensaje: 'Cuando compres, tus pedidos aparecerán aquí.' })],
  ['Sin pedidos en el filtro', estado({ titulo: 'No hay pedidos en este estado', mensaje: 'Prueba con otro estado.', acciones: '<a class="btn btn-sm" href="">Ver todos</a>' })],
  ['No disponible', noDisponible('No podemos mostrar los pedidos ahora. Inténtalo de nuevo en unos minutos.')]
] });

export const pedidoDetalle = () => pagina({ id: 'tienda-pedido-detalle', titulo: 'Pedido BH-2026-000123', activo: 'pedidos', cuerpo: detallePedido({ modo: 'tienda' }), variantes: [
  ['Cancelado', alerta('success', '', 'El pedido se canceló y el reembolso quedó registrado.')],
  ['Reembolso pendiente', alerta('warning', '', `Hay un reembolso de ${soles(42)} pendiente: la pasarela no lo confirmó todavía y se reintentará.`, { rol: 'status' })],
  ['Ya no se puede cancelar', alerta('info', '', 'Este pedido ya no se puede cancelar. Si ya lo recibiste, puedes pedir una devolución.')],
  ['Digital', alerta('info', '', 'Un libro digital no se cancela una vez comprado. Revisa la política de cambios y devoluciones.')],
  ['Contacto anonimizado', `<p class="text-sm">Los datos de contacto de este pedido se anonimizaron y ya no están disponibles.</p>`],
  ['Contacto no disponible', `<p class="text-sm">No pudimos mostrar los datos de contacto ahora. El resto del pedido sí se muestra; vuelve a intentarlo en unos minutos.</p>`],
  ['No encontrado', estado({ titulo: 'No encontramos ese pedido', mensaje: 'Puede que ya no exista o que no esté a tu alcance. Vuelve a la lista de pedidos.' })]
] });

export const pedidoEnvios = () => pagina({ id: 'tienda-pedido-envios', titulo: 'Seguimiento de tu pedido', activo: 'pedidos', ancho: 'max-w-4xl', cuerpo: `
<nav aria-label="Migas de pan" class="text-sm mb-3"><a class="link" href="tienda-pedido-detalle.html">← Volver al pedido</a></nav>
<h1 class="bh-titulo mb-6">Seguimiento de tu pedido</h1>
${seguimiento()}
<p class="text-sm mt-4">Entregado el 26/11/2026 15:10 (hora de Lima).</p>`, variantes: [
  ['Pendiente de guía', `${chip('info', 'reloj', 'Pendiente de guía')}<p class="text-sm mt-2">Estamos preparando tu envío.</p>`],
  ['Guía generada', `${chip('info', 'bandeja', 'Guía generada')}<p class="text-sm mt-2">Tu paquete tiene guía y saldrá a reparto pronto.</p>`],
  ['Sin envíos', estado({ icono: 'camion', titulo: 'Pendiente de guía', mensaje: 'Todavía estamos preparando el envío de tu pedido. Cuando tenga guía la verás aquí y te avisaremos.' })],
  ['No encontrado', estado({ titulo: 'No encontramos este pedido', mensaje: 'Revisa el enlace o vuelve a tu cuenta.' })],
  ['No disponible', noDisponible('No podemos mostrar el seguimiento de tu envío ahora. Inténtalo de nuevo en unos minutos.')]
] });

export function devolver() {
  const cuerpo = `
<h1 class="bh-titulo">Devolver un pedido</h1>
<p class="mt-2 max-w-3xl">Elige qué libros devolver y cuéntanos el motivo. No escribas datos innecesarios (teléfonos, direcciones, documentos): el motivo solo se usa para atender tu devolución. No se pueden adjuntar archivos.</p>
<p class="mt-2"><a class="link" href="tienda-pedido-detalle.html">Volver al pedido</a></p>
<div class="grid lg:grid-cols-2 gap-6 mt-6">
  <section aria-labelledby="h-imp" class="bh-caja space-y-4"><h2 id="h-imp" class="bh-subtitulo">Libros impresos</h2>
    <p class="text-sm">Los llevas a la sucursal que elijas. El plazo es de 15 días desde la entrega.</p>
    <form method="get" action="tienda-devolucion-detalle.html" class="space-y-4">
      <fieldset class="space-y-3"><legend class="font-semibold mb-1">Cantidad a devolver de cada libro</legend>
        <label class="flex flex-wrap items-center justify-between gap-3"><span class="text-sm max-w-xs">Los ríos profundos · Atiende: Ayacucho (hasta 2; plazo hasta el 11/12/2026, hora de Lima)</span><input type="number" name="cantidad.a1" min="0" max="2" value="1" class="input input-sm w-20"></label>
        <label class="flex flex-wrap items-center justify-between gap-3"><span class="text-sm max-w-xs">Aves sin nido · Atiende: Ayacucho (hasta 20; plazo hasta el 11/12/2026, hora de Lima)</span><input type="number" name="cantidad.a2" min="0" max="20" value="0" class="input input-sm w-20"></label>
      </fieldset>
      <label class="flex flex-col gap-1"><span class="font-medium">Sucursal donde entregarás los libros</span><select name="sucursalReceptora" class="select w-full"><option value="">Elige una sucursal</option><option selected>Ayacucho</option><option>Lima Centro</option><option>Cusco</option></select></label>
      <label class="flex flex-col gap-1"><span class="font-medium">Motivo (hasta 300 caracteres)</span><textarea name="motivo" maxlength="300" class="textarea w-full" rows="3"></textarea></label>
      <button class="btn btn-primary">Solicitar la devolución</button>
    </form>
  </section>
  <section aria-labelledby="h-dig" class="bh-caja space-y-4"><h2 id="h-dig" class="bh-subtitulo">Libros digitales</h2>
    <p class="text-sm">Puedes pedir el reembolso de un libro digital dentro de los 14 días si no lo descargaste, o reportar un archivo defectuoso dentro de los 30 días.</p>
    <article class="bh-caja-suave space-y-3"><h3 class="font-display text-xl">Trilce</h3>
      <form method="get" action="" class="space-y-2"><input type="hidden" name="lineaId" value="a5"><p class="font-medium">Reembolso (hasta el 11/12/2026)</p><label class="flex flex-col gap-1 text-sm">Motivo<textarea name="motivo" class="textarea w-full" rows="2"></textarea></label><button class="btn btn-sm">Pedir el reembolso</button></form>
      <form method="get" action="" class="space-y-2 border-t border-[var(--bh-linea)] pt-3"><input type="hidden" name="lineaId" value="a5"><p class="font-medium">Archivo defectuoso (hasta el 27/12/2026)</p><label class="flex flex-col gap-1 text-sm">Motivo<input name="motivo" class="input w-full"></label><label class="flex flex-col gap-1 text-sm">Qué le pasa al archivo (hasta 2000 caracteres)<textarea name="texto" maxlength="2000" class="textarea w-full" rows="2"></textarea></label><button class="btn btn-sm">Reportar el archivo</button></form>
    </article>
  </section>
</div>`;
  return pagina({ id: 'tienda-devolver', titulo: 'Devolver un pedido', activo: 'pedidos', cuerpo, variantes: [
    ['Nada que devolver', estado({ icono: 'devolver', titulo: 'Nada que devolver por ahora', mensaje: 'Los libros impresos se pueden devolver una vez entregados y los digitales mientras tengas el acceso. Revisa el estado de tu pedido.', acciones: '<a class="btn btn-sm" href="tienda-pedido-detalle.html">Volver al pedido</a>' })],
    ['Error del envío', alerta('error', 'El plazo para devolver ya venció', '')],
    ['No mezclar', alerta('error', 'No mezcles libros impresos y digitales', '')]
  ] });
}

export const devoluciones = () => pagina({ id: 'tienda-devoluciones', titulo: 'Mis devoluciones', activo: 'pedidos', cuerpo: `
<h1 class="bh-titulo">Mis devoluciones</h1>
<p class="bh-suave mt-2 mb-6">El estado de cada libro que devolviste o reportaste y de su reembolso.</p>
${listaDevoluciones()}`, variantes: [
  ['Vacío', estado({ icono: 'devolver', titulo: 'Aún no hay devoluciones', mensaje: 'Cuando devuelvas un libro o reportes un archivo, lo verás aquí.' })],
  ['No disponible', noDisponible('No podemos operar las devoluciones ahora. No se cambió nada.')]
] });

export const devolucionDetalle = () => pagina({ id: 'tienda-devolucion-detalle', titulo: 'Devolución 7f3a91c2', activo: 'pedidos', cuerpo: detalleDevolucion(), variantes: [...avisosDevolucion(), ['No encontrada', estado({ titulo: 'No encontramos esa devolución' })]] });

export function biblioteca() {
  const items = [
    ['trilce', 'EPUB', '27/11/2026', 1, 'disponible'],
    ['aprende-csharp', 'PDF', '02/11/2026', 5, 'disponible'],
    ['aves-sin-nido', 'PDF', '20/10/2026', 2, 'revision'],
    ['los-heraldos-negros', 'EPUB', '12/09/2026', 0, 'revocado']
  ];
  const tarjeta = ([id, f, fecha, usadas, est]) => {
    const l = libro(id), quedan = 5 - usadas;
    const estadoHtml = est === 'disponible' ? chip('exito', 'exito', 'Disponible') : est === 'revision' ? chip('info', 'reloj', 'En revisión') : chip('error', 'candado', 'Revocado');
    const boton = est === 'disponible' && quedan > 0
      ? `<form method="get" action=""><input type="hidden" name="clave" value="k-${id}"><button class="btn btn-primary btn-sm">${ic('descargar', 'size-4')}Descargar</button></form>`
      : `<button class="btn btn-sm" disabled>Descarga no disponible</button>`;
    return `<article id="libro-${id}" class="bh-caja grid grid-cols-[5rem_minmax(0,1fr)] gap-4"${fila({ estado: est, formato: f.toLowerCase(), descargas: quedan > 0 ? "quedan" : "agotadas" }, [l.titulo, l.autor])}>
      ${portada(l)}
      <div class="space-y-2 min-w-0">
        <h3 class="font-display text-xl leading-tight">${esc(l.titulo)}</h3>
        <p class="text-sm">${f} · comprado el ${fecha} (hora de Lima)</p>
        ${estadoHtml}
        ${est === 'revision' ? '<p class="text-sm">La descarga está pausada mientras revisamos un reporte de este archivo.</p>' : ''}
        ${est === 'revocado' ? '<p class="text-sm">Ya no puedes descargarlo: el acceso se revocó por un reembolso o una anulación.</p>' : ''}
        <div><p class="text-sm font-medium">Descargas</p><progress class="progress w-full max-w-56" value="${usadas}" max="5" aria-label="Descargas usadas de ${esc(l.titulo)}"></progress><p class="text-sm">${usadas} de 5 descargas usadas</p>
        ${quedan === 0 ? '<p class="text-sm">Alcanzaste el límite de descargas. Si perdiste el archivo, pide ayuda.</p>' : `<p class="text-sm">${quedan === 1 ? 'Te queda 1 descarga.' : `Te quedan ${quedan} descargas.`}</p>`}</div>
        ${boton}
        ${est !== 'revocado' ? `<details class="text-sm"><summary class="cursor-pointer link">Pedir ayuda con este libro</summary><form method="get" action="" class="mt-2 space-y-2"><label class="flex flex-col gap-1">¿Qué pasó?<select name="motivo" class="select select-sm w-full"><option>El archivo no abre</option><option>El archivo no está disponible</option><option>Se agotaron mis descargas</option><option>Otro problema</option></select></label><button class="btn btn-sm">Enviar solicitud</button></form></details>` : ''}
      </div></article>`;
  };
  const cuerpo = `
<h1 class="bh-titulo">Mi biblioteca</h1>
<p class="mt-2 max-w-3xl">Tus libros digitales. Puedes descargar cada uno hasta 5 veces; cada descarga usa un enlace seguro que dura 5 minutos. Son para tu uso personal.</p>
<p class="text-sm bh-suave mt-1 max-w-3xl">Si el enlace vence antes de que termine la descarga, vuelve aquí y pide uno nuevo. Repetir la solicitud dentro de los 5 minutos no gasta otra descarga.</p>
<div class="mt-6">${buscador({ id: 'buscar-biblioteca', etiqueta: 'Buscar en mi biblioteca', placeholder: 'Título o autor', total: items.length, items: 'libros', item: 'libro', porPagina: 6, filtros: [{ campo: 'estado', titulo: 'Estado', opciones: [['disponible', 'Disponible'], ['revision', 'En revisión'], ['revocado', 'Revocado']] }, { campo: 'formato', titulo: 'Formato', opciones: [['epub', 'EPUB'], ['pdf', 'PDF']] }, { campo: 'descargas', titulo: 'Descargas', opciones: [['quedan', 'Me quedan descargas'], ['agotadas', 'Sin descargas']] }], contenido: `<div class="grid md:grid-cols-2 gap-4">${items.map(tarjeta).join('')}</div>` })}</div>`;
  return pagina({ id: 'tienda-biblioteca', titulo: 'Mi biblioteca', activo: 'biblioteca', cuerpo, variantes: [
    ['Vacía', estado({ icono: 'libro', titulo: 'Aún no tienes libros digitales', mensaje: 'Cuando compres uno, aparecerá aquí al instante.', acciones: '<a class="btn btn-primary btn-sm" href="tienda-catalogo.html?formato=digital">Ver libros digitales</a>' })],
    ['Ayuda ya pedida', `<p class="text-sm">Ya pediste ayuda sobre este libro. La administración la revisará.</p>`],
    ['Error de descarga', alerta('error', 'No pudimos preparar tu archivo', 'No podemos preparar tu descarga ahora.')]
  ] });
}

// ---------- Libro de Reclamaciones ----------
export function reclamaciones() {
  const campo = (n, t, tipo = 'text', extra = '') => `<label class="flex flex-col gap-1"><span class="font-medium">${t}</span><input name="${n}" type="${tipo}" class="input w-full" ${extra}></label>`;
  const cuerpo = `
<div class="grid lg:grid-cols-[minmax(0,1fr)_22rem] gap-8">
  <div class="min-w-0">
    <h1 class="bh-titulo inline-flex items-center gap-3">${ic('libro', 'size-9')}Libro de Reclamaciones</h1>
    <p class="mt-3 max-w-3xl">Registra aquí un reclamo (por el producto o el servicio) o una queja (por la atención). Te daremos un número y responderemos en un máximo de 15 días calendario. No escribas datos personales que no sean necesarios.</p>
    <form id="formulario-de-reclamacion" method="get" action="tienda-reclamacion-constancia.html" class="mt-6 space-y-6">
      <input type="hidden" name="claveDelFormulario" value="f-01">
      <fieldset class="bh-caja space-y-3"><legend class="font-display text-xl px-1">1. Identificación del consumidor</legend>
        ${campo('nombre', 'Nombre completo', 'text', 'autocomplete="name" required')}${campo('documento', 'Documento de identidad', 'text', 'required')}${campo('domicilio', 'Domicilio', 'text', 'autocomplete="street-address" required')}${campo('correo', 'Correo electrónico', 'email', 'autocomplete="email" required')}</fieldset>
      <fieldset class="bh-caja space-y-3"><legend class="font-display text-xl px-1">2. Identificación del bien contratado</legend>
        ${campo('bienContratado', 'Bien contratado', 'text', 'required')}${campo('montoReclamado', 'Monto reclamado (S/)', 'text', 'inputmode="decimal"')}${campo('pedidoReferencia', 'Referencia del pedido (opcional)')}</fieldset>
      <fieldset class="bh-caja space-y-3"><legend class="font-display text-xl px-1">3. Detalle de la reclamación</legend>
        <div role="radiogroup" aria-label="Tipo de reclamación" class="space-y-2">
          <label class="flex items-start gap-3"><input type="radio" name="tipo" value="reclamo" class="radio radio-sm mt-0.5" checked>Reclamo: disconformidad con un producto o servicio</label>
          <label class="flex items-start gap-3"><input type="radio" name="tipo" value="queja" class="radio radio-sm mt-0.5">Queja: malestar por la atención recibida</label></div>
        <label class="flex flex-col gap-1"><span class="font-medium">Detalle</span><textarea name="detalle" rows="5" class="textarea w-full" required></textarea></label></fieldset>
      <div class="cf-turnstile min-h-[65px] bh-caja-suave text-sm grid place-items-center" aria-hidden="true">Verificación de persona (widget externo)</div>
      <button class="btn btn-primary btn-lg">Registrar hoja</button>
    </form>
  </div>
  <aside aria-labelledby="aviso-de-datos-del-libro" class="bh-caja-suave h-fit space-y-2 text-sm lg:sticky lg:top-4">
    <h2 id="aviso-de-datos-del-libro" class="font-display text-xl">Cómo usamos tus datos (Ley N.° 29733)</h2>
    <p><strong>Finalidad:</strong> atender tu reclamo o queja y responderte por correo.</p>
    <p><strong>Base legal:</strong> la obligación de llevar un Libro de Reclamaciones y tu consentimiento al enviar este formulario.</p>
    <p><strong>Conservación:</strong> guardamos la hoja dos años y luego anonimizamos tus datos personales.</p>
    <p><strong>Destinatarios:</strong> la administración de la tienda y, para enviarte la respuesta, el proveedor de correo electrónico que usamos (tu correo y el texto de la respuesta pasan por él).</p>
    <p><strong>Tus derechos:</strong> puedes ejercer tus derechos de acceso, rectificación, cancelación y oposición escribiendo a la administración de la tienda desde la <a class="link" href="comun-texto-legal.html">política de privacidad</a>.</p>
    <p><strong>Quién puede ver tu hoja:</strong> si la registras con tu sesión, queda vinculada a tu cuenta. Si no, la hoja y su respuesta serán visibles para quien verifique el correo de contacto que escribas.</p>
  </aside>
</div>`;
  return pagina({ id: 'tienda-libro-reclamaciones', titulo: 'Libro de Reclamaciones', cuerpo, variantes: [
    ['Revisa estos datos', alerta('error', 'Revisa estos datos', '', { extra: '<ul class="list-disc pl-5 text-sm"><li>Documento de identidad: falta o no es válido.</li><li>Correo electrónico: falta o no es válido.</li></ul>' })],
    ['Sesión vencida', alerta('error', 'No pudimos registrar tu hoja con tu sesión', '')]
  ] });
}

export const constancia = () => pagina({ id: 'tienda-reclamacion-constancia', titulo: 'Hoja de reclamación 2026-000042', ancho: 'max-w-3xl', cuerpo: `
<article class="bh-caja p-6 sm:p-8">
  <p class="inline-flex items-center gap-2 text-sm font-semibold uppercase tracking-wider bh-texto-coral">${ic('libro', 'size-4')}Libro de Reclamaciones</p>
  <h1 class="bh-titulo mt-1">Hoja de reclamación 2026-000042</h1>
  <p class="mt-2">Registrada el 28/11/2026. Responderemos a más tardar el 13/12/2026 (15 días calendario).</p>
  <dl class="bh-datos mt-5">${[['Tipo', 'Reclamo'], ['Nombre', 'Lectora de Ejemplo'], ['Documento', '00000000'], ['Domicilio', 'Jr. Ejemplo 456, Ayacucho'], ['Correo', 'lectora@ejemplo.test'], ['Bien contratado', 'Los ríos profundos (impreso)'], ['Monto reclamado', soles(42)], ['Pedido', 'BH-2026-000123'], ['Detalle', 'El libro llegó con la tapa dañada.']].map(([a, b]) => `<dt>${a}</dt><dd>${b}</dd>`).join('')}</dl>
  <p class="mt-5 text-sm">Guarda este número: con él puedes consultar el estado de tu hoja iniciando sesión con el correo que registraste, una vez verificado.</p>
  <button type="button" class="btn btn-primary mt-4 bh-no-imprimir" data-bh-imprimir>${ic('imprimir', 'size-4')}Imprimir constancia</button>
</article>` });

export const misHojas = () => pagina({ id: 'tienda-mis-hojas', titulo: 'Mis hojas de reclamación', ancho: 'max-w-5xl', cuerpo: `
<h1 class="bh-titulo mb-6">Mis hojas de reclamación</h1>
${alerta('info', '', 'Verifica tu correo para ver también las hojas que registraste sin sesión…')}
<div class="mt-4">${tablaBuscable({ buscar: { id: 'buscar-mis-hojas', etiqueta: 'Buscar mis hojas', placeholder: 'Número de hoja', items: 'hojas', item: 'hoja', filtros: [{ campo: 'estado', titulo: 'Estado', opciones: [['pendiente', 'Pendiente de respuesta'], ['respondida', 'Respondida']] }, { campo: 'tipo', titulo: 'Tipo', opciones: [['reclamo', 'Reclamo'], ['queja', 'Queja']] }] }, aria: 'Tus hojas de reclamación (se desplaza en horizontal)', caption: 'Tus hojas de reclamación', cols: ['Número', 'Fecha', 'Tipo', 'Estado'], filas: [['2026-000042', '28/11/2026', 'Reclamo', chip('info', 'reloj', 'Pendiente de respuesta')], ['2026-000031', '05/11/2026', 'Queja', chip('exito', 'exito', 'Respondida')]].map(([n, f, t, e]) => `<tr><td><a class="link font-mono" href="tienda-mi-hoja.html">${n}</a></td><td>${f}</td><td>${t}</td><td>${e}</td></tr>`) })}</div>`, variantes: [['Vacío', '<p>No tienes hojas vinculadas a tu cuenta.</p>']] });

export const miHoja = () => pagina({ id: 'tienda-mi-hoja', titulo: 'Hoja 2026-000031', ancho: 'max-w-3xl', cuerpo: `
<h1 class="bh-titulo">Hoja 2026-000031</h1>
<dl class="bh-datos bh-caja mt-6">${[['Registrada', '05/11/2026'], ['Tipo', 'Queja'], ['Estado', chip('exito', 'exito', 'Respondida')], ['Respondida', '12/11/2026']].map(([a, b]) => `<dt>${a}</dt><dd>${b}</dd>`).join('')}</dl>
<section class="bh-caja-suave mt-4"><h2 class="font-semibold mb-2">Respuesta</h2><p class="bh-descripcion">Lamentamos la demora en la atención de la sucursal.
Reforzamos el turno de la tarde para que no vuelva a ocurrir.</p></section>
<p class="mt-4"><a class="link" href="tienda-mis-hojas.html">Volver a mis hojas</a></p>` });

// ---------- Cuenta nueva y recuperación ----------
const tarjetaAcceso = (h1, intro, cuerpo, pie = '') => `<div class="max-w-md mx-auto"><div class="bh-caja p-6 sm:p-8 shadow-sm"><h1 class="bh-titulo">${h1}</h1>${intro ? `<p class="mt-2">${intro}</p>` : ''}<div class="mt-6">${cuerpo}</div></div>${pie ? `<div class="mt-4 text-center text-sm">${pie}</div>` : ''}</div>`;
const correo = (v = '') => `<label class="flex flex-col gap-1"><span class="font-medium">Correo electrónico</span><input type="email" name="correo" class="input w-full" autocomplete="email" required value="${v}"></label>`;

export const registro = () => pagina({ id: 'tienda-registro', titulo: 'Crear mi cuenta', sesion: 'visitante', cuerpo: tarjetaAcceso('Crear mi cuenta', '¿Ya tienes cuenta? <a class="link" href="comun-ingreso.html">Ingresa.</a>', `
<form id="formulario-de-registro" method="get" action="tienda-verificacion.html" class="space-y-4">
  <label class="flex flex-col gap-1"><span class="font-medium">Nombre completo</span><input name="nombre" class="input w-full" autocomplete="name" required></label>
  ${correo()}
  ${campoContrasena({ etiqueta: 'Contraseña (mínimo 10 caracteres)', nombre: 'contrasena', nueva: true, autocompletar: 'new-password' })}
  <input type="hidden" name="versionDeTerminos" value="2026-11"><input type="hidden" name="versionDePrivacidad" value="2026-11">
  <label class="flex items-start gap-3"><input type="checkbox" name="acepto" value="si" class="checkbox checkbox-sm mt-0.5" required><span class="text-sm">He leído y acepto los <a class="link" href="comun-texto-legal.html">términos y condiciones</a> y la <a class="link" href="comun-texto-legal.html">política de privacidad</a> (Ley N.° 29733).</span></label>
  <label class="flex items-start gap-3"><input type="checkbox" name="mayorDeEdad" value="si" class="checkbox checkbox-sm mt-0.5" required><span class="text-sm">Declaro que soy mayor de edad.</span></label>
  <div class="cf-turnstile min-h-[65px] bh-caja-suave text-sm grid place-items-center" aria-hidden="true">Verificación de persona (widget externo)</div>
  <button class="btn btn-primary w-full">Crear mi cuenta</button>
</form>`), variantes: [
  ['Sin textos legales', `${alerta('warning', '', 'No podemos mostrar los textos legales ahora, así que no puedes crear la cuenta todavía. Inténtalo en unos minutos.')}<button class="btn btn-primary w-full mt-3" disabled>Crear mi cuenta</button>`],
  ['Contraseña común', alerta('error', '', 'Esa contraseña es muy común. Elige otra.')],
  ['Aceptaciones', alerta('error', '', 'Para crear tu cuenta debes aceptar los términos y la política de privacidad y declarar que eres mayor de edad.')],
  ['Datos no válidos', alerta('error', '', 'No pudimos crear la cuenta con esos datos. Si ya tienes una, ingresa o recupera tu acceso.')]
] });

export const verificacion = () => pagina({ id: 'tienda-verificacion', titulo: 'Verifica tu correo', sesion: 'visitante', cuerpo: tarjetaAcceso('Verifica tu correo', 'Escribe el código de 6 dígitos que enviamos a tu correo. Vence en pocos minutos.', `
<form method="get" action="tienda-registro-listo.html" class="space-y-4">${correo('lectora@ejemplo.test')}<label class="flex flex-col gap-1"><span class="font-medium">Código</span><input name="codigo" class="input w-full font-mono tracking-[0.4em] text-lg" inputmode="numeric" autocomplete="one-time-code" maxlength="6" required></label><button class="btn btn-primary w-full">Verificar</button></form>
<form method="get" action="" class="mt-3"><input type="hidden" name="correo" value="lectora@ejemplo.test"><button class="btn btn-ghost btn-sm w-full">Enviarme un código nuevo</button></form>`), variantes: [
  ['Código inválido', alerta('error', '', 'El código no es válido o venció. Pide uno nuevo.')],
  ['Código reenviado', alerta('info', '', 'Si el correo corresponde a una cuenta sin verificar, te enviamos un código nuevo.')]
] });

export const recuperacion = () => pagina({ id: 'tienda-recuperacion', titulo: 'Recupera tu acceso', sesion: 'visitante', cuerpo: tarjetaAcceso('Recupera tu acceso', 'Escribe tu correo y te enviaremos un código para elegir una contraseña nueva.', `
<form method="get" action="tienda-recuperacion-confirmar.html" class="space-y-4">${correo()}<button class="btn btn-primary w-full">Enviarme el código</button></form>`, '<a class="link" href="comun-ingreso.html">Volver a ingresar</a>'), variantes: [['Falta el correo', alerta('error', '', 'Escribe tu correo.')]] });

export const recuperacionConfirmar = () => pagina({ id: 'tienda-recuperacion-confirmar', titulo: 'Recupera tu acceso', sesion: 'visitante', cuerpo: tarjetaAcceso('Recupera tu acceso', 'Si el correo corresponde a una cuenta, te enviamos un código. Escríbelo con tu contraseña nueva.', `
<form method="get" action="tienda-registro-listo.html" class="space-y-4">${correo('lectora@ejemplo.test')}
<label class="flex flex-col gap-1"><span class="font-medium">Código</span><input name="codigo" class="input w-full font-mono" inputmode="numeric" autocomplete="one-time-code" required></label>
${campoContrasena({ etiqueta: 'Contraseña nueva (mínimo 10 caracteres)', nombre: 'contrasenaNueva', nueva: true, autocompletar: 'new-password', nombreAccesible: 'la contraseña nueva' })}
${campoContrasena({ etiqueta: 'Repite la contraseña nueva', nombre: 'confirmacion', repite: 'contrasenaNueva', autocompletar: 'new-password', nombreAccesible: 'la repetición de la contraseña' })}
<button class="btn btn-primary w-full">Cambiar mi contraseña</button></form>`), variantes: [['No coinciden', alerta('error', '', 'Las dos contraseñas no coinciden.')]] });

export const registroListo = () => pagina({ id: 'tienda-registro-listo', titulo: 'Tu correo está verificado', sesion: 'visitante', cuerpo: `<div class="max-w-md mx-auto text-center bh-caja p-8 bh-laberinto"><span class="inline-grid place-items-center size-16 rounded-full bg-success text-success-content">${ic('exito', 'size-9')}</span><h1 class="bh-titulo mt-4">Tu correo está verificado</h1><a class="btn btn-primary mt-6" href="comun-ingreso.html">Ingresar</a></div>`, variantes: [
  ['Contraseña cambiada', `<h3 class="bh-subtitulo">Contraseña cambiada</h3><p class="mt-2">Tu contraseña se cambió. Ya puedes ingresar con ella.</p><a class="btn btn-primary btn-sm mt-3" href="comun-ingreso.html">Ingresar</a>`]
] });
