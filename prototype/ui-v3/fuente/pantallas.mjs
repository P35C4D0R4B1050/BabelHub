// Registro de pantallas, índice y página de componentes.
import * as descubrir from './tienda-descubrir.mjs';
import * as comprar from './tienda-comprar.mjs';
import * as despues from './tienda-despues.mjs';
import * as comunes from './comunes.mjs';
import * as gestion from './gestion.mjs';
import * as comprobantes from './comprobantes.mjs';
import * as sucursal from './sucursal.mjs';
import * as indicadores from './indicadores.mjs';
import { ic, chip, alerta, estado, errorEstado, noDisponible, cargando, tabla, marca, marcaSvg, spriteMarca, greca, portada, campoContrasena, qrSvg, paginacion, soles } from './base.mjs';
import { libro } from './datos.mjs';

const modulos = [];
export const registrar = (m) => modulos.push(m);

// [grupo, identificador, título, descripción, función]
export const ENTRADAS = [
  ['Tienda: descubrir', 'tienda-inicio', 'Inicio', 'Portada con libro destacado, estante «Últimos libros», greca y muestrario de secciones.', descubrir.inicio],
  ['Tienda: descubrir', 'tienda-catalogo', 'Catálogo', 'Cuadrícula de celdas como v2, con búsqueda, embudo de filtros y paginación que funcionan.', descubrir.catalogo],
  ['Tienda: descubrir', 'tienda-ficha', 'Ficha del libro', 'Sucursal que atenderá tu pedido, cantidad con máximo y disponibilidad por sucursal.', descubrir.ficha],
  ['Tienda: descubrir', 'tienda-indice-infinito', 'El índice infinito', 'Experimento literario con la greca.', descubrir.indice],
  ['Tienda: comprar', 'tienda-carrito', 'Carrito', '«Lo atiende …», cantidad que se actualiza sola y líneas de lotes.', comprar.carrito],
  ['Tienda: comprar', 'tienda-checkout', 'Finalizar compra', 'Envío por sucursal (S/ 30,00 cada una), recojo gratis y desglose.', comprar.checkout],
  ['Tienda: comprar', 'tienda-pago', 'El pago de tu compra', 'Como en la tienda desplegada sin pasarela: pago no disponible; el formulario de pago queda como otro estado.', comprar.pago],
  ['Tienda: comprar', 'tienda-pago-estado', 'Estado de tu pago', 'Confirmación y estados intermedios.', comprar.pagoEstado],
  ['Tienda: después de comprar', 'tienda-mis-pedidos', 'Mis pedidos', 'Filtros por estado y sucursales que atienden.', despues.misPedidos],
  ['Tienda: después de comprar', 'tienda-pedido-detalle', 'Detalle del pedido', 'Sucursal por línea, línea anulada y seguimiento.', despues.pedidoDetalle],
  ['Tienda: después de comprar', 'tienda-pedido-envios', 'Seguimiento del envío', 'Un envío por sucursal.', despues.pedidoEnvios],
  ['Tienda: después de comprar', 'tienda-comprobante', 'Comprobante', 'Boleta o factura de demostración, imprimible, con QR de verificación.', comprobantes.tiendaComprobante],
  ['Tienda: después de comprar', 'tienda-devolver', 'Devolver un pedido', 'Impresos y digitales por separado.', despues.devolver],
  ['Tienda: después de comprar', 'tienda-devoluciones', 'Mis devoluciones', 'Estado por línea.', despues.devoluciones],
  ['Tienda: después de comprar', 'tienda-devolucion-detalle', 'Detalle de devolución', 'Motivo y libros.', despues.devolucionDetalle],
  ['Tienda: después de comprar', 'tienda-biblioteca', 'Mi biblioteca', 'Descargas con tope, revisión y revocado.', despues.biblioteca],
  ['Tienda: Libro de Reclamaciones', 'tienda-libro-reclamaciones', 'Libro de Reclamaciones', 'Formulario y aviso de datos.', despues.reclamaciones],
  ['Tienda: Libro de Reclamaciones', 'tienda-reclamacion-constancia', 'Constancia', 'Hoja imprimible.', despues.constancia],
  ['Tienda: Libro de Reclamaciones', 'tienda-mis-hojas', 'Mis hojas', 'Lista de hojas del cliente.', despues.misHojas],
  ['Tienda: Libro de Reclamaciones', 'tienda-mi-hoja', 'Una hoja', 'Hoja respondida.', despues.miHoja],
  ['Tienda: cuenta nueva', 'tienda-registro', 'Crear mi cuenta', 'Contraseña con mostrar, barra orientativa y ayuda.', despues.registro],
  ['Tienda: cuenta nueva', 'tienda-verificacion', 'Verifica tu correo', 'Código de 6 dígitos.', despues.verificacion],
  ['Tienda: cuenta nueva', 'tienda-recuperacion', 'Recupera tu acceso', 'Pedir el código.', despues.recuperacion],
  ['Tienda: cuenta nueva', 'tienda-recuperacion-confirmar', 'Contraseña nueva', 'Con aviso de coincidencia.', despues.recuperacionConfirmar],
  ['Tienda: cuenta nueva', 'tienda-registro-listo', 'Listo', 'Correo verificado o contraseña cambiada.', despues.registroListo],
  ['Comunes: ingreso', 'comun-ingreso', 'Ingresar', 'Con «Acceso del personal».', comunes.ingreso],
  ['Comunes: ingreso', 'comun-ingreso-segundo-factor', 'Segundo factor', 'Código de la aplicación.', comunes.segundoFactor],
  ['Comunes: ingreso', 'comun-ingreso-configurar-segundo-factor', 'Configurar segundo factor', 'Código QR y clave partida.', comunes.configurarSegundoFactor],
  ['Comunes: ingreso', 'comun-ingreso-contrasena-temporal', 'Contraseña temporal', 'Cambio obligatorio.', comunes.contrasenaTemporal],
  ['Comunes: ingreso', 'comun-ingreso-codigos-de-respaldo', 'Códigos de respaldo', 'Imprimibles.', comunes.codigosDeRespaldo],
  ['Comunes: Mi cuenta', 'comun-cuenta-resumen', 'Resumen', 'Datos, trámites y sesiones.', comunes.cuentaResumen],
  ['Comunes: Mi cuenta', 'comun-cuenta-datos', 'Mis datos', 'Nombre, WhatsApp y contraseña.', comunes.cuentaDatos],
  ['Comunes: Mi cuenta', 'comun-cuenta-segundo-factor', 'Segundo factor', 'Activo, inactivo y configurando con QR.', comunes.cuentaSegundoFactor],
  ['Comunes: Mi cuenta', 'comun-cuenta-codigos', 'Códigos nuevos', 'Se muestran una vez.', comunes.cuentaCodigos],
  ['Comunes: Mi cuenta', 'comun-cuenta-correo', 'Correo', 'Cambio en dos pasos.', comunes.cuentaCorreo],
  ['Comunes: Mi cuenta', 'comun-cuenta-avisos', 'Avisos', 'Avisos de seguridad.', comunes.cuentaAvisos],
  ['Comunes: Mi cuenta', 'comun-cuenta-solicitudes', 'Mis datos personales', 'Derechos ARCO.', comunes.cuentaSolicitudes],
  ['Comunes: Mi cuenta', 'comun-cuenta-cancelacion', 'Cancelar mi cuenta', 'Con pendientes.', comunes.cuentaCancelacion],
  ['Comunes: información y estados', 'comun-aceptar-textos', 'Aceptar textos', 'Versiones vigentes.', comunes.aceptarTextos],
  ['Comunes: información y estados', 'comun-texto-legal', 'Texto legal', 'Ancho de lectura.', comunes.textoLegal],
  ['Comunes: información y estados', 'comun-contacto', 'Contacto', 'Teléfono, correo y dirección.', comunes.contacto],
  ['Comunes: información y estados', 'comun-comprobante-verificacion', 'Verificación de comprobante', 'La abre el QR: tipo, serie, fecha, total y estado, sin datos personales.', comprobantes.verificacionComprobante],
  ['Comunes: información y estados', 'comun-estado-error', 'Error', 'Algo salió mal.', comunes.estadoError],
  ['Comunes: información y estados', 'comun-estado-sin-permiso', 'Sin permiso', 'No tienes acceso.', comunes.estadoSinPermiso],
  ['Comunes: información y estados', 'comun-estado-no-disponible', 'No disponible', 'Y no encontrado, límite y validación.', comunes.estadoNoDisponible],
  ['Gestión: administración', 'admin-indicadores', 'Indicadores', 'Red, región o sucursal: ventas, unidades, pedidos, formato, títulos, stock, traslados y reembolsos.', indicadores.adminIndicadores],
  ['Gestión: administración', 'admin-catalogo', 'Catálogo nacional', 'Obras, ediciones y licencias.', gestion.adminCatalogo],
  ['Gestión: administración', 'admin-obra-nueva', 'Nueva obra', 'Alta con portada y ediciones.', gestion.adminObraNueva],
  ['Gestión: administración', 'admin-obra', 'Obra', 'Editar, retirar y dar de baja.', gestion.adminObra],
  ['Gestión: administración', 'admin-ingresos-de-edicion', 'Ingresos de mercadería', 'Registrar y conciliar.', gestion.adminIngresos],
  ['Gestión: administración', 'admin-sucursales', 'Sucursales y rutas', 'Fuentes, vendidos por sucursal y total, fuente de recepción y rutas.', sucursal.adminSucursales],
  ['Gestión: administración', 'admin-pedidos', 'Pedidos', 'Toda la red, con códigos de sucursal.', gestion.adminPedidos],
  ['Gestión: administración', 'admin-pedido-detalle', 'Detalle del pedido', 'Anulación parcial avisada.', gestion.adminPedidoDetalle],
  ['Gestión: administración', 'admin-operaciones-fallidas', 'Operaciones fallidas', 'Pasos hechos.', gestion.adminOperacionesFallidas],
  ['Gestión: administración', 'admin-comprobantes', 'Comprobantes', 'Lista con buscador; sin buscar por nombre, DNI ni correo.', comprobantes.adminComprobantes],
  ['Gestión: administración', 'admin-comprobante', 'Comprobante (gestión)', 'La misma vista imprimible desde el pedido.', comprobantes.adminComprobante],
  ['Gestión: administración', 'admin-devoluciones', 'Devoluciones', 'Todas.', gestion.adminDevoluciones],
  ['Gestión: administración', 'admin-devoluciones-reportes', 'Reportes de archivos', 'Defectuosos.', gestion.adminDevolucionesReportes],
  ['Gestión: administración', 'admin-devolucion-detalle', 'Detalle de devolución', 'Aprobar, rechazar, recibir.', gestion.adminDevolucionDetalle],
  ['Gestión: administración', 'admin-reembolsos', 'Reembolsos pendientes', 'Reintentar.', gestion.adminReembolsos],
  ['Gestión: administración', 'admin-costos-de-envio', 'Costos de envío', 'Nueva en v0.1.3: costo propio o predeterminado.', gestion.adminCostos],
  ['Gestión: administración', 'admin-ayudas-de-biblioteca', 'Ayudas de la biblioteca', 'Restituir descargas.', gestion.adminAyudas],
  ['Gestión: administración', 'admin-biblioteca-de-cliente', 'Biblioteca del cliente', 'Consulta auditada.', gestion.adminBibliotecaCliente],
  ['Gestión: administración', 'admin-reclamaciones', 'Hojas de reclamación', 'Pendientes y respondidas.', gestion.adminReclamaciones],
  ['Gestión: administración', 'admin-reclamacion-detalle', 'Detalle de hoja', 'Responder o descartar.', gestion.adminReclamacionDetalle],
  ['Gestión: administración', 'admin-usuarios', 'Usuarios y roles', 'Crear, cambiar rol y más.', gestion.adminUsuarios],
  ['Gestión: administración', 'admin-solicitudes-de-datos', 'Solicitudes de datos', 'Por fecha límite.', gestion.adminSolicitudes],
  ['Gestión: administración', 'admin-solicitud-detalle', 'Detalle de solicitud', 'Responder.', gestion.adminSolicitudDetalle],
  ['Gestión: administración', 'admin-auditoria', 'Auditoría', 'Filtros y registros.', gestion.adminAuditoria],
  ['Gestión: administración', 'admin-alertas', 'Alertas de seguridad', 'Marcar como revisada.', gestion.adminAlertas],
  ['Gestión: encargado de sucursal', 'sucursal-resumen', 'Resumen', 'Cifras, alertas y accesos rápidos de Ayacucho.', sucursal.sucursalResumen],
  ['Gestión: encargado de sucursal', 'sucursal-inventario', 'Inventario', 'Físico, reservado, vendible, vendidos 30 días y estado.', sucursal.sucursalInventario],
  ['Gestión: encargado de sucursal', 'sucursal-ajustes', 'Ajustes', 'Ajustar (merma, daño, conteo) e historial.', sucursal.sucursalAjustes],
  ['Gestión: encargado de sucursal', 'sucursal-pedidos-de-recojo', 'Pedidos de recojo', 'Encargado de Ayacucho.', gestion.sucursalPedidos],
  ['Gestión: encargado de sucursal', 'sucursal-pedido-detalle', 'Detalle (sucursal)', 'Preparar, marcar listas y entregar.', gestion.sucursalPedidoDetalle],
  ['Gestión: encargado de sucursal', 'sucursal-devoluciones', 'Devoluciones de impresos', 'De esta sucursal.', gestion.sucursalDevoluciones],
  ['Gestión: encargado de sucursal', 'sucursal-devolucion-detalle', 'Detalle (sucursal)', 'Aprobar y recibir.', gestion.sucursalDevolucionDetalle],
  ['Gestión: encargado de sucursal', 'sucursal-traslados', 'Traslados', 'Entrantes y salientes: aprobar, rechazar, despachar, recibir y cancelar.', sucursal.sucursalTraslados],
  ['Gestión: encargado de sucursal', 'sucursal-traslado-nuevo', 'Pedir mercadería', 'Nueva solicitud de traslado.', sucursal.sucursalTrasladoNuevo],
  ['Gestión: encargado de sucursal', 'sucursal-indicadores', 'Indicadores', 'Solo su sucursal.', indicadores.sucursalIndicadores],
  ['Gestión: logística', 'logistica-traslados', 'Traslados nacionales', 'Toda la red, con registro de guía.', sucursal.logisticaTraslados],
  ['Gestión: logística', 'logistica-envios', 'Envíos', 'Guía, reparto y entrega.', gestion.logisticaEnvios],
  ['Gestión: logística', 'logistica-pedidos', 'Pedidos a domicilio', 'Toda la red.', gestion.logisticaPedidos],
  ['Gestión: logística', 'logistica-pedido-detalle', 'Detalle (logística)', 'Preparar y marcar listas.', gestion.logisticaPedidoDetalle]
];

export const agregar = (entradas) => ENTRADAS.push(...entradas);

export const PANTALLAS = new Proxy({}, {
  ownKeys: () => ENTRADAS.map((e) => e[1]),
  getOwnPropertyDescriptor: (t, k) => ({ enumerable: true, configurable: true, value: ENTRADAS.find((e) => e[1] === k)[4] }),
  get: (t, k) => ENTRADAS.find((e) => e[1] === k)?.[4]
});

const doc = (titulo, cuerpo, raiz = '.') => `<!doctype html>
<html lang="es-PE">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${titulo} · BabelHub</title>
<meta name="color-scheme" content="light dark">
<link rel="icon" href="${raiz}/img/favicon.svg" type="image/svg+xml">
<link rel="stylesheet" href="${raiz}/css/estilos.css">
<script src="${raiz}/js/prototipo.js"></script>
<script src="${raiz}/js/contrasenas.js" defer></script>
<script src="${raiz}/js/buscador.js" defer></script>
</head>
<body class="min-h-screen">
<a class="bh-saltar" href="#contenido">Saltar al contenido</a>
${spriteMarca()}
${cuerpo}
</body>
</html>
`;

const temaForm = `<form class="bh-tema" method="get" action="" data-bh-tema aria-label="Tema"><span class="sr-only">Tema</span><button type="submit" name="tema" value="dispositivo" aria-label="Dispositivo" aria-pressed="true">${ic('dispositivo')}</button><button type="submit" name="tema" value="claro" aria-label="Claro" aria-pressed="false">${ic('sol')}</button><button type="submit" name="tema" value="oscuro" aria-label="Oscuro" aria-pressed="false">${ic('luna')}</button></form>`;

export function indice() {
  const grupos = [...new Set(ENTRADAS.map((e) => e[0]))];
  const cuerpo = `<header class="bh-cabecera"><div class="max-w-6xl mx-auto px-4 py-3 flex items-center gap-3">${marca('pantallas/tienda-inicio.html').replace('../', '')}<div class="ml-auto">${temaForm}</div></div></header>
<main id="contenido" tabindex="-1" class="max-w-6xl mx-auto px-4 py-10">
  <div class="bh-con-greca">${greca()}
    <p class="text-sm font-semibold uppercase tracking-wider bh-texto-coral">Prototipo v3 · datos ficticios</p>
    <h1 class="bh-display mt-2">Índice de <em>pantallas</em></h1>
    <p class="mt-4 max-w-2xl bh-suave">Una página por pantalla de los inventarios de la tienda, comunes y gestión, con los textos de <code>v0.1.3</code>. Cada pantalla muestra al pie sus otros estados. Usa el selector de tema (dispositivo, claro u oscuro) de la cabecera. Ver también <a class="link" href="componentes.html">componentes</a> y <a class="link" href="README.md">el README</a>.</p>
  </div>
  ${grupos.map((g) => `<section class="mt-10" aria-labelledby="g-${g.replace(/\W+/g, '-')}"><h2 id="g-${g.replace(/\W+/g, '-')}" class="bh-subtitulo mb-3">${g}</h2>
    <ul class="bh-grid sm:grid-cols-2 lg:grid-cols-3">${ENTRADAS.filter((e) => e[0] === g).map(([, id, t, d]) => `<li class="bh-celda"><a class="bh-celda-enlace font-display text-xl" href="pantallas/${id}.html">${t}</a><code class="text-xs opacity-80">${id}</code><span class="text-sm opacity-90">${d}</span></li>`).join('')}</ul></section>`).join('')}
</main>`;
  return doc('Índice del prototipo v3', cuerpo);
}

export function componentes() {
  const l = libro('aves-sin-nido');
  const sec = (t, h) => `<section class="mt-10" aria-labelledby="c-${t.replace(/\W+/g, '-')}"><h2 id="c-${t.replace(/\W+/g, '-')}" class="bh-subtitulo bh-regla mb-4">${t}</h2>${h}</section>`;
  const cuerpo = `<header class="bh-cabecera"><div class="max-w-6xl mx-auto px-4 py-3 flex items-center gap-3">${marca('index.html').replace('../', '')}<div class="ml-auto flex items-center gap-3"><a class="link text-sm" href="index.html">Índice</a>${temaForm}</div></div></header>
<main id="contenido" tabindex="-1" class="max-w-6xl mx-auto px-4 py-10">
  <h1 class="bh-titulo">Componentes</h1>
  <p class="bh-suave mt-2 max-w-2xl">Cada componente en sus estados. Cambia el tema con el selector de la cabecera para verlos en claro y en oscuro. Nombres de clase iguales a los de la aplicación; los nuevos llevan el prefijo <code>bh-</code>.</p>
  ${sec('Marca', `<div class="flex flex-wrap items-center gap-8">${marca('index.html').replace('../', '')}<span class="bh-texto-coral">${marcaSvg('size-16')}</span><img src="img/favicon.svg" alt="Icono del sitio" class="size-10"><span class="text-sm bh-suave">Vectorizado de la imagen autorizada. Archivos sueltos: <a class="link" href="img/logo-claro.svg">logo-claro.svg</a>, <a class="link" href="img/logo-oscuro.svg">logo-oscuro.svg</a>, <a class="link" href="img/logo.svg">logo.svg</a> y <a class="link" href="img/simbolo.svg">simbolo.svg</a> (color del texto).</span></div>`)}
  ${sec('Tipografía', `<p class="bh-display">Cada libro abre <em>otra puerta</em></p><p class="bh-titulo mt-4">Título de pantalla (bh-titulo)</p><p class="bh-subtitulo mt-2">Subtítulo de sección (bh-subtitulo)</p><p class="mt-2">Texto de interfaz en Inter. <span class="bh-texto-coral font-semibold">Acento coral (bh-texto-coral)</span>.</p>`)}
  ${sec('Botones', `<div class="flex flex-wrap gap-3 items-center"><button class="btn btn-primary">Primario</button><button class="btn btn-outline">Contorno</button><button class="btn btn-ghost">Fantasma</button><button class="btn btn-error">Error</button><button class="btn btn-primary btn-sm">Pequeño</button><button class="btn btn-primary" disabled>Deshabilitado</button><button class="btn btn-outline" data-muestra-foco>Con foco (Tab)</button></div>`)}
  ${sec('Campos', `<div class="grid sm:grid-cols-2 gap-5 max-w-3xl"><label class="flex flex-col gap-1"><span class="font-medium">Correo electrónico</span><input class="input w-full" type="email" value="lectora@ejemplo.test"></label><label class="flex flex-col gap-1"><span class="font-medium">Sucursal</span><select class="select w-full"><option>Ayacucho — 7 disponibles</option><option disabled>Piura — sin stock</option></select></label><label class="flex flex-col gap-1"><span class="font-medium">Con error</span><input class="input input-error w-full" aria-invalid="true" aria-describedby="err-demo" value="98765"><span id="err-demo" class="text-sm text-error">Escribe un celular de 9 dígitos que empiece con 9.</span></label><label class="flex flex-col gap-1"><span class="font-medium">Deshabilitado</span><input class="input w-full" disabled value="No editable"></label><label class="flex items-center gap-2"><input type="checkbox" class="checkbox" checked>Casilla</label><label class="flex items-center gap-2"><input type="radio" name="r" class="radio" checked>Opción</label></div>
    <form class="max-w-md mt-6 space-y-2">${campoContrasena({ etiqueta: 'Contraseña nueva (mínimo 10 caracteres)', nombre: 'nueva', nueva: true, autocompletar: 'new-password', nombreAccesible: 'la contraseña nueva' })}${campoContrasena({ etiqueta: 'Repite la contraseña nueva', nombre: 'confirmacion', repite: 'nueva', autocompletar: 'new-password', nombreAccesible: 'la repetición' })}</form>`)}
  ${sec('Disponibilidad y etiquetas (bh-chip)', `<div class="flex flex-wrap gap-2">${chip('info', 'sucursal', 'En 3 sucursales')}${chip('exito', 'exito', '7 disponibles en su sucursal')}${chip('error', 'agotado', 'Agotado')}${chip('exito', 'rayo', 'Disponible al instante')}${chip('aviso', 'aviso', 'No se puede confirmar ahora')}${chip('neutro', 'candado', 'No se ofrece')}${chip('info', 'reloj', 'Confirmado')}${chip('info', 'camion', 'En tránsito')}${chip('exito', 'exito', 'Entregado')}${chip('error', 'candado', 'Anulado')}</div>`)}
  ${sec('Avisos', `<div class="space-y-3">${alerta('info', 'Información', 'Reservamos tus libros impresos durante 15 minutos cuando inicias el pago.')}${alerta('success', 'Listo', 'Guardamos tu nombre.')}${alerta('warning', 'El total cambió', 'Revisa tu compra: el total que viste ya no es el vigente. No se hizo ningún cobro.')}${alerta('error', 'No se pudo completar el pago', 'No se te cobró nada. Puedes intentarlo de nuevo con el mismo medio u otro.')}</div>`)}
  ${sec('Estados estándar (bh-estado)', `<div class="grid md:grid-cols-2 gap-4"><div class="bh-variante">${cargando(2).replace('lg:grid-cols-4', '')}</div><div class="bh-variante">${estado({ titulo: 'Aún no hay pedidos', mensaje: 'Cuando compres, tus pedidos aparecerán aquí.' })}</div><div class="bh-variante">${estado({ icono: 'candado', titulo: 'No tienes acceso', mensaje: 'Tu cuenta no tiene acceso a esta sección.', acciones: '<a class="btn btn-sm" href="">Ir al inicio</a>' })}</div><div class="bh-variante">${errorEstado()}${noDisponible('Una parte del sistema no responde en este momento. Intenta de nuevo en unos minutos.')}</div></div>`)}
  ${sec('Libros como objeto (bh-portada, bh-libro-grande, bh-estante)', `<div class="grid md:grid-cols-[14rem_1fr] gap-10 items-end"><div class="bh-libro bh-libro-grande">${portada(libro('los-rios-profundos'), { raiz: '.' })}</div><div class="bh-estante">${['trilce', 'aves-sin-nido', 'la-ciudad-y-los-perros', 'matalache'].map((i) => `<a href="pantallas/tienda-ficha.html">${portada(libro(i), { raiz: '.' })}</a>`).join('')}</div></div><div class="w-32 mt-6">${portada(l, { reemplazo: true, raiz: '.' })}</div><p class="text-sm bh-suave mt-2">Reemplazo cuando falta la imagen.</p>`)}
  ${sec('Tabla desplazable', tabla({ aria: 'Ejemplo de tabla (se desplaza en horizontal)', caption: 'Ejemplo', cols: ['Sucursal', 'Costo vigente', 'Estado', 'Última actualización'], filas: [`<tr><th scope="row" class="font-normal">Lima Centro</th><td>${soles(30)}</td><td>${chip('exito', 'exito', 'Propio')}</td><td>27/11/2026 18:40</td></tr>`, `<tr><th scope="row" class="font-normal">Ayacucho</th><td>${soles(30)}</td><td>${chip('info', 'info', 'Predeterminado')}</td><td>—</td></tr>`] }) + paginacion(2, 5))}
  ${sec('Código QR del segundo factor (bh-qr)', qrSvg())}
  ${sec('Pasos del checkout (bh-pasos)', `<ol class="bh-pasos" aria-label="Progreso de la compra"><li data-hecho>Revisar (listo)</li><li aria-current="step">Entrega</li><li>Tus datos</li><li>Pago</li><li>Listo</li></ol>`)}
</main>`;
  return doc('Componentes del prototipo v3', cuerpo);
}
