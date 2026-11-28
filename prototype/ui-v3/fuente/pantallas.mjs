// Registro de pantallas, índice y página de componentes.
import * as descubrir from './tienda-descubrir.mjs';
import { ic, chip, alerta, estado, errorEstado, noDisponible, cargando, tabla, marca, marcaSvg, greca, portada, campoContrasena, qrSvg, paginacion, soles } from './base.mjs';
import { libro } from './datos.mjs';

const modulos = [];
export const registrar = (m) => modulos.push(m);

// [grupo, identificador, título, descripción, función]
export const ENTRADAS = [
  ['Tienda: descubrir', 'tienda-inicio', 'Inicio', 'Portada con libro destacado, estante «Últimos libros», greca y muestrario de secciones.', descubrir.inicio],
  ['Tienda: descubrir', 'tienda-catalogo', 'Catálogo', 'Filtros a la izquierda y cuadrícula de celdas, como v2.', descubrir.catalogo],
  ['Tienda: descubrir', 'tienda-ficha', 'Ficha del libro', 'Sucursal que atenderá tu pedido, cantidad con máximo y disponibilidad por sucursal.', descubrir.ficha],
  ['Tienda: descubrir', 'tienda-indice-infinito', 'El índice infinito', 'Experimento literario con la greca.', descubrir.indice]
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
</head>
<body class="min-h-screen">
<a class="bh-saltar" href="#contenido">Saltar al contenido</a>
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
  ${sec('Marca', `<div class="flex flex-wrap items-center gap-8">${marca('index.html').replace('../', '')}<span class="text-primary">${marcaSvg('size-16')}</span><img src="img/logo-claro.svg" alt="Logotipo de BabelHub, versión clara" class="h-12 w-auto bg-base-100 rounded p-1"><img src="img/logo-oscuro.svg" alt="Logotipo de BabelHub, versión oscura" class="h-12 w-auto bg-neutral rounded p-1"><img src="img/favicon.svg" alt="Icono del sitio" class="size-10"></div>`)}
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
