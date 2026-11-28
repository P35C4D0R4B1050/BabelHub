// Comunes: ingreso, Mi cuenta, textos legales, contacto y pantallas de estado (en la tienda y en la gestión).
import { ic, chip, pagina, estado, errorEstado, noDisponible, alerta, tabla, campoContrasena, qrSvg, marcaSvg, greca } from './base.mjs';

const tarjeta = (h1, intro, cuerpo, pie = '') => `<div class="max-w-md mx-auto"><div class="bh-caja p-6 sm:p-8 shadow-sm"><h1 class="bh-titulo">${h1}</h1>${intro ? `<p class="mt-2">${intro}</p>` : ''}<div class="mt-6">${cuerpo}</div></div>${pie ? `<div class="mt-4 text-center text-sm space-y-1">${pie}</div>` : ''}</div>`;
const cancelar = `<form method="get" action="comun-ingreso.html" class="mt-3"><button class="btn btn-ghost btn-sm w-full">Cancelar y volver a empezar</button></form>`;

// ---------- Ingreso ----------
export function ingreso() {
  const cuerpo = `<div class="grid lg:grid-cols-[minmax(0,1fr)_minmax(0,28rem)] gap-10 items-center max-w-5xl mx-auto">
  <div class="hidden lg:block bh-con-greca py-6">${greca()}<p class="bh-display">Cada libro abre <em>otra puerta</em></p><p class="mt-4 bh-suave max-w-sm">Tu carrito, tus pedidos y tu biblioteca te esperan.</p></div>
  ${tarjeta('Ingresar', '¿Primera vez? <a class="link" href="tienda-registro.html">Crea tu cuenta.</a>', `
<p class="text-sm mb-4 inline-flex gap-2">${ic('carrito', 'size-4 mt-0.5')}Al ingresar vuelves a tu carrito para continuar con la compra.</p>
<form id="formulario-de-ingreso" method="get" action="tienda-carrito.html" class="space-y-4">
  <input type="hidden" name="continuar" value="compra">
  <label class="flex flex-col gap-1"><span class="font-medium">Correo electrónico</span><input type="email" name="correo" class="input w-full" autocomplete="username" required></label>
  ${campoContrasena({ etiqueta: 'Contraseña', nombre: 'contrasena' })}
  <div class="cf-turnstile min-h-[65px] bh-caja-suave text-sm grid place-items-center" aria-hidden="true">Verificación de persona (widget externo)</div>
  <button class="btn btn-primary w-full">Ingresar</button>
</form>`, '<p><a class="link" href="tienda-recuperacion.html">Olvidé mi contraseña</a></p><p>¿Trabajas en la tienda o en una sucursal? <a class="link" href="comun-ingreso.html?area=gestion" data-bh-acceso-del-personal>Acceso del personal.</a></p>')}
</div>`;
  return pagina({ id: 'comun-ingreso', titulo: 'Ingresar', sesion: 'visitante', cuerpo, variantes: [
    ['Datos incorrectos', alerta('error', '', 'El correo o la contraseña no son correctos, o la cuenta no está disponible.', { foco: true })],
    ['Ingreso vencido', alerta('error', '', 'Tu ingreso venció. Escribe tus datos otra vez.')],
    ['Demasiados intentos', alerta('error', '', 'Hiciste demasiados intentos. Espera unos minutos y vuelve a probar.')],
    ['En la gestión (personal)', `<p class="text-sm">Misma tarjeta sin «¿Primera vez? Crea tu cuenta.», sin «Olvidé mi contraseña» ni el enlace al acceso del personal; cabecera sin menú.</p>`]
  ] });
}

export const segundoFactor = () => pagina({ id: 'comun-ingreso-segundo-factor', titulo: 'Tu código de verificación', area: 'sola', cuerpo: tarjeta('Tu código de verificación', 'Escribe el código de 6 dígitos de tu aplicación de autenticación o uno de tus códigos de respaldo.', `
<form method="get" action="tienda-inicio.html" class="space-y-4"><label class="flex flex-col gap-1"><span class="font-medium">Código</span><input name="codigo" class="input w-full font-mono tracking-[0.3em] text-lg" autocomplete="one-time-code" required></label><button class="btn btn-primary w-full">Verificar</button></form>${cancelar}`), variantes: [['Código inválido', alerta('error', '', 'El código no es válido o ya se usó.')]] });

export const configurarSegundoFactor = () => pagina({ id: 'comun-ingreso-configurar-segundo-factor', titulo: 'Configura tu segundo factor', area: 'sola', ancho: 'max-w-3xl', cuerpo: `
<div class="bh-caja p-6 sm:p-8">
  <h1 class="bh-titulo">Configura tu segundo factor</h1>
  <p class="mt-2">Para proteger tu cuenta necesitas una aplicación de autenticación (Google Authenticator, Microsoft Authenticator, Aegis u otra). Agrega esta cuenta escaneando el código QR o escribiendo la clave y escribe el código de 6 dígitos que te muestre.</p>
  <div class="bh-caja bh-qr-bloque mt-6">
    <figure>${qrSvg()}<figcaption class="text-sm bh-suave text-center">Escanéalo con tu aplicación</figcaption></figure>
    <div class="space-y-3 min-w-0">
      <p class="font-medium">Clave para tu aplicación (se muestra solo ahora)</p>
      <p class="font-mono bh-caja-suave tracking-wider" data-bh-secreto>JBSW Y3DP EHPK 3PXP JBSW Y3DP EHPK 3PXP</p>
      <a class="btn btn-outline btn-sm" href="otpauth://totp/BabelHub:lectora@ejemplo.test?secret=EJEMPLO">${ic('enlace', 'size-4')}Abrir en mi aplicación de autenticación</a>
      <form method="get" action="comun-ingreso-codigos-de-respaldo.html" class="space-y-3 pt-2"><label class="flex flex-col gap-1"><span class="font-medium">Código de 6 dígitos</span><input name="codigo" class="input w-full max-w-48 font-mono tracking-[0.3em] text-lg" inputmode="numeric" autocomplete="one-time-code" required></label><button class="btn btn-primary">Confirmar y entrar</button></form>
    </div>
  </div>
  ${cancelar}
</div>` });

export const contrasenaTemporal = () => pagina({ id: 'comun-ingreso-contrasena-temporal', titulo: 'Cambia tu contraseña temporal', area: 'sola', cuerpo: tarjeta('Cambia tu contraseña temporal', 'Ingresaste con una contraseña temporal. Elige una nueva de al menos 10 caracteres; puedes pegarla desde tu gestor de contraseñas.', `
<form method="get" action="tienda-inicio.html" class="space-y-4">
${campoContrasena({ etiqueta: 'Contraseña nueva', nombre: 'contrasenaNueva', nueva: true, autocompletar: 'new-password', nombreAccesible: 'la contraseña nueva' })}
${campoContrasena({ etiqueta: 'Repite la contraseña nueva', nombre: 'confirmacion', repite: 'contrasenaNueva', autocompletar: 'new-password', nombreAccesible: 'la repetición de la contraseña' })}
<button class="btn btn-primary w-full">Cambiar contraseña</button></form>${cancelar}`), variantes: [
  ['No coinciden', alerta('error', '', 'Las dos contraseñas no coinciden.')], ['Igual a la anterior', alerta('error', '', 'La contraseña nueva debe ser distinta de la anterior.')]] });

const codigos = ['4KQ7-9MXA', 'P2HD-7TRE', 'Z8WN-3BCY', 'L5FJ-QK92', 'R7XM-2PVD', 'B3NT-8GHW', 'Y9QE-5LKA', 'C6VR-1ZDN', 'H4MP-7XJT', 'T2KW-6NQB'];
const listaCodigos = `<ol class="grid grid-cols-2 gap-2 font-mono text-lg mt-5 list-decimal pl-6">${codigos.map((c) => `<li>${c}</li>`).join('')}</ol>`;
export const codigosDeRespaldo = () => pagina({ id: 'comun-ingreso-codigos-de-respaldo', titulo: 'Guarda tus códigos de respaldo', area: 'sola', ancho: 'max-w-2xl', cuerpo: `<div class="bh-caja p-6 sm:p-8"><h1 class="bh-titulo">Guarda tus códigos de respaldo</h1><p class="mt-2">Estos códigos se muestran solo esta vez. Cada uno sirve una sola vez si pierdes tu aplicación. Guárdalos en un lugar seguro.</p>${listaCodigos}<div class="flex flex-wrap gap-2 mt-6 print:hidden"><button type="button" class="btn btn-outline" data-bh-imprimir>${ic('imprimir', 'size-4')}Imprimir</button><a class="btn btn-primary" href="tienda-inicio.html">Ya los guardé, continuar</a></div></div>` });

// ---------- Mi cuenta ----------
const PESTANAS = [['comun-cuenta-resumen', 'Resumen'], ['comun-cuenta-datos', 'Mis datos'], ['comun-cuenta-segundo-factor', 'Segundo factor'], ['comun-cuenta-correo', 'Correo'], ['comun-cuenta-avisos', 'Avisos'], ['comun-cuenta-solicitudes', 'Mis datos personales'], ['comun-cuenta-cancelacion', 'Cancelar mi cuenta']];
const cuenta = (id, titulo, contenido, variantes = []) => pagina({ id, titulo, activo: '', variantes: [...variantes, ['En la gestión (personal)', `<p class="text-sm">El personal solo tiene las pestañas «Resumen», «Mis datos», «Correo» y «Avisos», con la cabecera de su área.</p>`]], cuerpo: `
<h1 class="bh-titulo">Mi cuenta</h1>
<div class="grid lg:grid-cols-[14rem_minmax(0,1fr)] gap-8 mt-6">
  <nav aria-label="Secciones de tu cuenta" class="bh-lateral flex lg:flex-col gap-1 overflow-x-auto pb-2 lg:pb-0 -mx-1 px-1">${PESTANAS.map(([p, t]) => `<a href="${p}.html" class="whitespace-nowrap"${p === id ? ' aria-current="page"' : ''}>${t}</a>`).join('')}</nav>
  <div class="min-w-0 space-y-6">${contenido}</div>
</div>` });

export const cuentaResumen = () => cuenta('comun-cuenta-resumen', 'Mi cuenta', `
<div class="bh-caja"><dl class="bh-datos">
  <dt>Nombre</dt><dd>Lectora de Ejemplo</dd>
  <dt>Correo</dt><dd>lectora@ejemplo.test (verificado)</dd>
  <dt>Segundo factor</dt><dd>${chip('exito', 'escudo', 'Activado')}</dd>
  <dt>WhatsApp</dt><dd>Recibes avisos de tus pedidos</dd></dl></div>
<section class="bh-caja-suave" aria-labelledby="h-tramites"><h2 id="h-tramites" class="font-semibold mb-2">Tus trámites</h2><ul class="space-y-1.5"><li><a class="link inline-flex items-center gap-2" href="tienda-devoluciones.html">${ic('devolver', 'size-4')}Mis devoluciones</a></li><li><a class="link inline-flex items-center gap-2" href="tienda-mis-hojas.html">${ic('libro', 'size-4')}Mis hojas de reclamación</a></li></ul></section>
<form method="get" action="comun-ingreso.html"><button class="btn btn-outline">${ic('salir', 'size-4')}Cerrar todas mis sesiones</button></form>`, [
  ['Cancelación en curso', alerta('warning', '', 'Tienes una cancelación de cuenta en curso. <a class="link" href="comun-cuenta-cancelacion.html">Ver qué falta.</a>', { rol: 'status' })],
  ['Avisos sin ver', alerta('info', '', 'Tienes 2 avisos de seguridad sin ver. <a class="link" href="comun-cuenta-avisos.html">Verlos.</a>')],
  ['Textos pendientes', alerta('info', '', 'Tienes textos legales por aceptar. Mientras tanto puedes ver tu cuenta, pero no cambiar nada. <a class="link" href="comun-aceptar-textos.html">Aceptar los textos.</a>')],
  ['No disponible', noDisponible('No podemos mostrar tu cuenta ahora. Inténtalo en unos minutos.')]
]);

export const cuentaDatos = () => cuenta('comun-cuenta-datos', 'Mis datos', `
<form method="get" action="" class="bh-caja space-y-3"><label class="flex flex-col gap-1 max-w-md"><span class="font-medium">Nombre completo</span><input name="nombre" class="input w-full" value="Lectora de Ejemplo" autocomplete="name"></label><button class="btn btn-primary btn-sm">Guardar mi nombre</button></form>
<section class="bh-caja space-y-3" aria-labelledby="h-wa"><h2 id="h-wa" class="bh-subtitulo">Avisos por WhatsApp</h2>
  <form method="get" action="" class="space-y-3"><label class="flex flex-col gap-1 max-w-md"><span class="font-medium">Número de WhatsApp (opcional)</span><input name="numero" class="input w-full" value="987654321" inputmode="tel" autocomplete="tel-national"></label>
  <label class="flex items-start gap-3"><input type="checkbox" name="consiente" value="si" class="checkbox checkbox-sm mt-0.5" checked><span class="text-sm">Acepto recibir avisos de mis pedidos por WhatsApp y el tratamiento de mis datos para ello (Ley N.° 29733). Puedo cambiarlo cuando quiera.</span></label><button class="btn btn-sm">Guardar</button></form></section>
<section class="bh-caja space-y-3" aria-labelledby="h-pw"><h2 id="h-pw" class="bh-subtitulo">Cambiar mi contraseña</h2>
  <form method="get" action="" class="space-y-4 max-w-md">
  ${campoContrasena({ etiqueta: 'Contraseña actual', nombre: 'actual', nombreAccesible: 'la contraseña actual' })}
  ${campoContrasena({ etiqueta: 'Contraseña nueva (mínimo 10 caracteres)', nombre: 'nueva', nueva: true, autocompletar: 'new-password', nombreAccesible: 'la contraseña nueva' })}
  ${campoContrasena({ etiqueta: 'Repite la contraseña nueva', nombre: 'confirmacion', repite: 'nueva', autocompletar: 'new-password', nombreAccesible: 'la repetición de la contraseña' })}
  <button class="btn btn-primary btn-sm">Cambiar contraseña</button></form></section>`, [
  ['Guardado', alerta('success', '', 'Guardamos tu nombre.', { foco: true })],
  ['Contraseña cambiada', alerta('success', '', 'Cambiamos tu contraseña. Te avisamos por correo.')],
  ['Contraseña actual incorrecta', alerta('error', '', 'La contraseña actual no es correcta.')],
  ['Sesión vencida', alerta('info', '', 'Recuperamos lo que estabas escribiendo cuando venció tu sesión (nunca contraseñas ni códigos).')]
]);

export const cuentaSegundoFactor = () => cuenta('comun-cuenta-segundo-factor', 'Segundo factor', `
<p>El segundo factor pide, además de tu contraseña, un código de tu aplicación de autenticación. Está activado y te quedan 8 códigos de respaldo.</p>
<div class="grid md:grid-cols-2 gap-4">
  <form method="get" action="comun-cuenta-codigos.html" class="bh-caja space-y-3"><label class="flex flex-col gap-1"><span class="font-medium">Código de tu aplicación</span><input name="codigo" class="input w-full font-mono" inputmode="numeric" autocomplete="one-time-code"></label><button class="btn btn-sm">Generar códigos de respaldo nuevos</button></form>
  <form method="get" action="" class="bh-caja space-y-3"><label class="flex flex-col gap-1"><span class="font-medium">Código de tu aplicación</span><input name="codigo" class="input w-full font-mono" inputmode="numeric" autocomplete="one-time-code"></label><button class="btn btn-error btn-sm">Desactivar el segundo factor</button></form>
</div>`, [
  ['Inactivo', `<form method="get" class="space-y-3">${campoContrasena({ etiqueta: 'Contraseña actual', nombre: 'actual', nombreAccesible: 'la contraseña actual' })}<button class="btn btn-primary btn-sm">Activar el segundo factor</button></form>`],
  ['Configurando (con QR)', `<p class="mb-3">Escanea el código QR con tu aplicación de autenticación o escribe la clave.</p><div class="bh-qr-bloque"><figure>${qrSvg()}<figcaption class="text-sm bh-suave text-center">Escanéalo con tu aplicación</figcaption></figure><div class="space-y-2 min-w-0"><p class="font-mono bh-partir" data-bh-secreto>JBSW Y3DP EHPK 3PXP JBSW Y3DP</p><a class="btn btn-outline btn-sm" href="otpauth://totp/BabelHub?secret=EJEMPLO">Abrir en mi aplicación de autenticación</a><label class="flex flex-col gap-1"><span class="font-medium">Código de 6 dígitos</span><input class="input w-40 font-mono" inputmode="numeric"></label><button class="btn btn-primary btn-sm">Activar</button></div></div>`],
  ['Desactivado', alerta('success', '', 'Desactivamos tu segundo factor.')]
]);

export const cuentaCodigos = () => cuenta('comun-cuenta-codigos', 'Códigos de respaldo', `<div class="bh-caja"><p>Estos códigos se muestran solo esta vez. Cada uno sirve una sola vez. Guárdalos en un lugar seguro.</p>${listaCodigos}<div class="flex flex-wrap gap-2 mt-6 print:hidden"><button type="button" class="btn btn-outline" data-bh-imprimir>${ic('imprimir', 'size-4')}Imprimir</button><a class="btn btn-primary" href="comun-cuenta-segundo-factor.html">Ya los guardé</a></div></div>`);

export const cuentaCorreo = () => cuenta('comun-cuenta-correo', 'Correo', `
<p>Tu correo actual es <strong>lectora@ejemplo.test</strong>. Para cambiarlo te pedimos tu contraseña y verificamos el correo nuevo…</p>
<form method="get" action="" class="bh-caja space-y-4 max-w-lg"><label class="flex flex-col gap-1"><span class="font-medium">Correo nuevo</span><input type="email" name="correoNuevo" class="input w-full" autocomplete="email"></label>${campoContrasena({ etiqueta: 'Contraseña actual', nombre: 'actual', nombreAccesible: 'la contraseña actual' })}<label class="flex flex-col gap-1"><span class="font-medium">Código de tu aplicación de autenticación o de respaldo</span><input name="codigo" class="input w-full font-mono" autocomplete="one-time-code"></label><button class="btn btn-primary btn-sm">Pedir el cambio</button></form>
<form method="get" action="" class="bh-caja space-y-3 max-w-lg"><label class="flex flex-col gap-1"><span class="font-medium">Código enviado al correo nuevo</span><input name="codigo" class="input w-full font-mono" autocomplete="one-time-code"></label><button class="btn btn-sm">Verificar el correo nuevo</button></form>
<section class="bh-caja-suave max-w-lg" aria-labelledby="h-pend"><h2 id="h-pend" class="font-semibold">Un cambio pendiente de confirmar</h2><p class="text-sm mt-1">lectora@ejemplo.test → nueva@ejemplo.test</p><form method="get" class="flex gap-2 mt-3"><button class="btn btn-primary btn-sm" formaction="">Confirmar el cambio</button><button class="btn btn-ghost btn-sm" formaction="">Rechazarlo</button></form></section>`, [
  ['Código enviado', alerta('success', '', 'Te enviamos un código al correo nuevo. Escríbelo para verificarlo.')]
]);

export const cuentaAvisos = () => cuenta('comun-cuenta-avisos', 'Avisos', `<ul class="space-y-3">${[['inicio de sesion nuevo', '27/11/2026 18:02', false], ['cambio de contrasena', '20/11/2026 09:15', true]].map(([t, f, v]) => `<li class="bh-caja flex flex-wrap items-center justify-between gap-3"><div><p class="font-semibold">${t}</p><p class="text-sm">${f}</p></div><div class="flex items-center gap-2">${v ? chip('exito', 'exito', 'Visto') : chip('aviso', 'campana', 'Sin ver')}${v ? '' : '<form method="get"><button class="btn btn-sm">Marcar como visto</button></form>'}</div></li>`).join('')}</ul>`, [['Sin avisos', '<p>No tienes avisos de seguridad.</p>']]);

export const cuentaSolicitudes = () => cuenta('comun-cuenta-solicitudes', 'Mis datos personales', `
<p>Puedes pedir acceso, rectificación, cancelación u oposición sobre tus datos personales (Ley N.° 29733)…</p>
<form method="get" action="" class="bh-caja space-y-3 max-w-lg"><label class="flex flex-col gap-1"><span class="font-medium">Tipo de solicitud</span><select name="tipo" class="select w-full"><option>Acceso a mis datos</option><option>Rectificación</option><option>Cancelación de mis datos</option><option>Oposición al tratamiento</option></select></label><button class="btn btn-primary btn-sm">Presentar la solicitud</button></form>
${tabla({ aria: 'Tus solicitudes sobre datos personales (se desplaza en horizontal)', caption: 'Tus solicitudes', cols: ['Tipo', 'Estado', 'Recibida', 'Fecha límite', 'Respuesta'], filas: ['<tr><td>Acceso a mis datos</td><td>Atendida</td><td>02/11/2026</td><td>22/11/2026</td><td>Te enviamos tus datos al correo verificado.</td></tr>'] })}`, [
  ['Presentada', alerta('success', '', 'Presentamos tu solicitud. Responderemos antes de la fecha límite.')], ['Sin solicitudes', '<p>No tienes solicitudes.</p>']]);

export const cuentaCancelacion = () => cuenta('comun-cuenta-cancelacion', 'Cancelar mi cuenta', `
<div class="bh-caja space-y-3"><p>Si cancelas tu cuenta, <strong>perderás el acceso a tu biblioteca digital</strong>. Primero cerramos lo pendiente: tienes 7 días para desistir y la solicitud se descarta si pasan 30 días sin confirmarla.</p>
<form method="get" action="" class="space-y-4 max-w-md">${campoContrasena({ etiqueta: 'Contraseña actual', nombre: 'actual', nombreAccesible: 'la contraseña actual' })}<label class="flex flex-col gap-1"><span class="font-medium">Código de tu aplicación</span><input name="codigo" class="input w-full font-mono" autocomplete="one-time-code"></label><button class="btn btn-error">Pedir la cancelación de mi cuenta</button></form></div>`, [
  ['Diferida', `<div data-pendientes-de-la-cancelacion><p class="font-semibold">Tu cancelación está diferida: faltan cerrar 2 pendiente(s).</p><ul class="list-disc pl-5 mt-2 text-sm"><li>Pedidos con libros impresos sin entregar</li><li>Reembolsos por confirmar</li></ul><form method="get" class="mt-3"><button class="btn btn-sm">Desistir de cancelar mi cuenta</button></form></div>`],
  ['Por reconfirmar', `<p>Ya se cerraron tus pendientes…</p><div class="flex gap-2 mt-3"><button class="btn btn-error btn-sm">Reconfirmar la cancelación</button><button class="btn btn-sm">Desistir</button></div>`],
  ['Descartada', '<p>Tu solicitud de cancelación se descartó porque pasaron 30 días…</p>']
]);

// ---------- Información y estados ----------
export const aceptarTextos = () => pagina({ id: 'comun-aceptar-textos', titulo: 'Actualizamos nuestros textos legales', ancho: 'max-w-3xl', cuerpo: `
<h1 class="bh-titulo">Actualizamos nuestros textos legales</h1>
<p class="mt-2">Para seguir usando BabelHub, lee y acepta la versión vigente de nuestros términos, la política de privacidad y la política de cambios y devoluciones.</p>
<form method="get" action="tienda-inicio.html" class="mt-6 space-y-3"><input type="hidden" name="version" value="2026-11">
${['Términos y condiciones', 'Política de privacidad', 'Cambios y devoluciones'].map((t) => `<article class="bh-caja"><a class="link font-semibold" href="comun-texto-legal.html">${t}</a><p class="text-sm mt-1">Versión 2026-11 · Vigente desde 01/11/2026</p><p class="text-sm mt-1 inline-flex gap-1.5">${ic('aviso', 'size-4')}Texto provisional. Pendiente de la revisión legal definitiva.</p></article>`).join('')}
<button class="btn btn-primary">Acepto los textos legales</button></form>`, variantes: [
  ['Cambiaron mientras leías', alerta('warning', '', 'Los textos cambiaron mientras los leías. Revisa las versiones de abajo y vuelve a aceptar.', { rol: 'status' })], ['No disponible', noDisponible('No podemos mostrar los textos ahora.')]] });

export const textoLegal = () => pagina({ id: 'comun-texto-legal', titulo: 'Términos y condiciones', ancho: 'max-w-3xl', cuerpo: `
<article aria-labelledby="titulo-legal" class="space-y-5 leading-relaxed">
  <h1 id="titulo-legal" class="bh-titulo">Términos y condiciones</h1>
  <p class="text-sm">Versión 2026-11 · Vigente desde 01/11/2026</p>
  ${alerta('warning', '', 'Texto provisional. Es un texto de trabajo, pendiente de la revisión legal definitiva; no es la versión final.', { rol: 'note' })}
  <p class="text-lg bh-suave">Resumen: estas son las reglas para comprar libros impresos y digitales en BabelHub (texto de ejemplo del prototipo; el contenido real no se edita).</p>
  <section><h2 class="bh-subtitulo mb-2">1. Quiénes somos</h2><p>Párrafo de ejemplo. En la aplicación el texto sale tal como está publicado y aquí solo se muestra su composición: un ancho de lectura cómodo, títulos de sección y listas.</p></section>
  <section><h2 class="bh-subtitulo mb-2">2. Compras</h2><ul class="list-disc pl-6 space-y-1"><li>Elemento de lista de ejemplo.</li><li>Otro elemento de lista de ejemplo.</li></ul></section>
</article>`, variantes: [
  ['No encontrado', estado({ icono: 'documento', titulo: 'No encontramos ese texto', mensaje: 'Revisa el enlace o vuelve al inicio.', acciones: '<a class="btn btn-sm" href="tienda-inicio.html">Ir al inicio</a>' })], ['No disponible', noDisponible('No podemos mostrar este texto ahora.')]] });

export const contacto = () => pagina({ id: 'comun-contacto', titulo: 'Contacto', ancho: 'max-w-4xl', cuerpo: `
<h1 class="bh-titulo">Contacto</h1>
<p class="mt-2 max-w-2xl">BabelHub vende libros impresos y libros digitales. Si tienes una consulta general sobre la tienda o sobre una compra, escríbenos o llámanos.</p>
<div class="grid sm:grid-cols-3 gap-4 mt-6">
  <div class="bh-caja"><p class="inline-flex items-center gap-2 font-semibold">${ic('telefono')}Teléfono</p><a class="link block mt-2 text-lg" href="tel:+51999000000" aria-label="Llamar al 999 000 000">999 000 000</a></div>
  <div class="bh-caja"><p class="inline-flex items-center gap-2 font-semibold">${ic('correo')}Correo</p><a class="link block mt-2 text-lg bh-partir" href="mailto:contacto@ejemplo.test" aria-label="Escribir a contacto@ejemplo.test">contacto@ejemplo.test</a></div>
  <div class="bh-caja"><p class="inline-flex items-center gap-2 font-semibold">${ic('sucursal')}Dirección</p><p class="mt-2">Jr. Ejemplo 123, Ayacucho (dato de ejemplo)</p></div>
</div>
<p class="mt-6 text-sm max-w-2xl">Las solicitudes sobre tus datos personales se presentan desde tu cuenta, en «Mi cuenta»; este correo es solo para consultas generales. Para un reclamo usa el Libro de Reclamaciones del pie de página.</p>`, variantes: [['Sin datos', noDisponible('No podemos mostrar los datos de contacto ahora.')]] });

export const estadoError = () => pagina({ id: 'comun-estado-error', titulo: 'Algo salió mal', ancho: 'max-w-3xl', cuerpo: `<h1 class="sr-only">Algo salió mal</h1>${errorEstado()}` });
export const estadoSinPermiso = () => pagina({ id: 'comun-estado-sin-permiso', titulo: 'No tienes acceso', ancho: 'max-w-3xl', cuerpo: `<h1 class="sr-only">No tienes acceso</h1>${estado({ icono: 'candado', titulo: 'No tienes acceso', mensaje: 'Tu cuenta no tiene acceso a esta sección.', acciones: '<a class="btn btn-primary btn-sm" href="tienda-inicio.html">Ir al inicio</a><a class="btn btn-sm" href="comun-cuenta-resumen.html">Ver mi cuenta</a>' })}` });
export const estadoNoDisponible = () => pagina({ id: 'comun-estado-no-disponible', titulo: 'No podemos mostrar esto ahora', ancho: 'max-w-3xl', cuerpo: `<h1 class="sr-only">No podemos mostrar esto ahora</h1>${noDisponible('Una parte del sistema no responde en este momento. Intenta de nuevo en unos minutos.')}`, variantes: [
  ['No encontrado', estado({ icono: 'buscar', titulo: 'No encontramos lo que buscas', mensaje: 'Revisa el enlace o vuelve al inicio.', acciones: '<a class="btn btn-sm" href="tienda-inicio.html">Ir al inicio</a>' })],
  ['Límite', estado({ icono: 'reloj', titulo: 'Espera un momento', mensaje: 'Estás yendo muy rápido. Vuelve a intentarlo en 30 segundos.' })],
  ['Validación', alerta('error', 'Revisa los datos', 'Corrige los campos marcados e inténtalo de nuevo.')]
] });
