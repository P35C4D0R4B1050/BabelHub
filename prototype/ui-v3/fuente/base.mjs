// Piezas comunes del prototipo v3: iconos, marca, plantillas de página y componentes.
// Todo se escribe como HTML estático: cada pantalla funciona sin JavaScript.

import { sucursales } from './datos.mjs';
import { LOGO } from './logo-trazos.mjs';

// ---------- Iconos: Heroicons v2, contorno (MIT, Tailwind Labs), los mismos trazos que la aplicación y v2 ----------
export const ICONOS = {
  libro: 'M12 6.042A8.967 8.967 0 0 0 6 3.75c-1.052 0-2.062.18-3 .512v14.25A8.987 8.987 0 0 1 6 18c2.305 0 4.408.867 6 2.292m0-14.25a8.966 8.966 0 0 1 6-2.292c1.052 0 2.062.18 3 .512v14.25A8.987 8.987 0 0 0 18 18a8.967 8.967 0 0 0-6 2.292m0-14.25v14.25',
  carrito: 'M2.25 3h1.386c.51 0 .955.343 1.087.835l.383 1.437M7.5 14.25a3 3 0 0 0-3 3h15.75m-12.75-3h11.218c1.121-2.3 2.1-4.684 2.924-7.138a60.114 60.114 0 0 0-16.536-1.84M7.5 14.25 5.106 5.272M6 20.25a.75.75 0 1 1-1.5 0 .75.75 0 0 1 1.5 0Zm12.75 0a.75.75 0 1 1-1.5 0 .75.75 0 0 1 1.5 0Z',
  usuario: 'M17.982 18.725A7.488 7.488 0 0 0 12 15.75a7.488 7.488 0 0 0-5.982 2.975m11.963 0a9 9 0 1 0-11.963 0m11.963 0A8.966 8.966 0 0 1 12 21a8.966 8.966 0 0 1-5.982-2.275M15 9.75a3 3 0 1 1-6 0 3 3 0 0 1 6 0Z',
  menu: 'M3.75 6.75h16.5M3.75 12h16.5m-16.5 5.25h16.5',
  reintentar: 'M16.023 9.348h4.992v-.001M2.985 19.644v-4.992m0 0h4.992m-4.993 0 3.181 3.183a8.25 8.25 0 0 0 13.803-3.7M4.031 9.865a8.25 8.25 0 0 1 13.803-3.7l3.181 3.182m0-4.991v4.99',
  exito: 'M9 12.75 11.25 15 15 9.75M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z',
  aviso: 'M12 9v3.75m-9.303 3.376c-.866 1.5.217 3.374 1.948 3.374h14.71c1.73 0 2.813-1.874 1.948-3.374L13.949 3.378c-.866-1.5-3.032-1.5-3.898 0L2.697 16.126ZM12 15.75h.007v.008H12v-.008Z',
  error: 'm9.75 9.75 4.5 4.5m0-4.5-4.5 4.5M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z',
  info: 'm11.25 11.25.041-.02a.75.75 0 0 1 1.063.852l-.708 2.836a.75.75 0 0 0 1.063.853l.041-.021M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Zm-9-3.75h.008v.008H12V8.25Z',
  candado: 'M16.5 10.5V6.75a4.5 4.5 0 1 0-9 0v3.75m-.75 11.25h10.5a2.25 2.25 0 0 0 2.25-2.25v-6.75a2.25 2.25 0 0 0-2.25-2.25H6.75a2.25 2.25 0 0 0-2.25 2.25v6.75a2.25 2.25 0 0 0 2.25 2.25Z',
  agotado: 'M18.364 18.364A9 9 0 0 0 5.636 5.636m12.728 12.728A9 9 0 0 1 5.636 5.636m12.728 12.728L5.636 5.636',
  sucursal: 'M15 10.5a3 3 0 1 1-6 0 3 3 0 0 1 6 0Z M19.5 10.5c0 7.142-7.5 11.25-7.5 11.25S4.5 17.642 4.5 10.5a7.5 7.5 0 1 1 15 0Z',
  sorpresa: 'M9.813 15.904 9 18.75l-.813-2.846a4.5 4.5 0 0 0-3.09-3.09L2.25 12l2.846-.813a4.5 4.5 0 0 0 3.09-3.09L9 5.25l.813 2.846a4.5 4.5 0 0 0 3.09 3.09L15.75 12l-2.846.813a4.5 4.5 0 0 0-3.09 3.09ZM18.259 8.715 18 9.75l-.259-1.035a3.375 3.375 0 0 0-2.455-2.456L14.25 6l1.036-.259a3.375 3.375 0 0 0 2.455-2.456L18 2.25l.259 1.035a3.375 3.375 0 0 0 2.456 2.456L21.75 6l-1.035.259a3.375 3.375 0 0 0-2.456 2.456Z',
  bandeja: 'M2.25 13.5h3.86a2.25 2.25 0 0 1 2.012 1.244l.256.512a2.25 2.25 0 0 0 2.013 1.244h3.218a2.25 2.25 0 0 0 2.013-1.244l.256-.512a2.25 2.25 0 0 1 2.013-1.244h3.859m-19.5.338V18a2.25 2.25 0 0 0 2.25 2.25h15A2.25 2.25 0 0 0 21.75 18v-4.162c0-.224-.034-.447-.1-.661L19.24 5.338a2.25 2.25 0 0 0-2.15-1.588H6.911a2.25 2.25 0 0 0-2.15 1.588L2.35 13.177a2.25 2.25 0 0 0-.1.661Z',
  reloj: 'M12 6v6h4.5m4.5 0a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z',
  camion: 'M8.25 18.75a1.5 1.5 0 0 1-3 0m3 0a1.5 1.5 0 0 0-3 0m3 0h6m-9 0H3.375a1.125 1.125 0 0 1-1.125-1.125V14.25m17.25 4.5a1.5 1.5 0 0 1-3 0m3 0a1.5 1.5 0 0 0-3 0m3 0h1.125c.621 0 1.129-.504 1.09-1.124a17.902 17.902 0 0 0-3.213-9.193 2.056 2.056 0 0 0-1.58-.86H14.25M16.5 18.75h-2.25m0-11.177v-.958c0-.568-.422-1.048-.987-1.106a48.554 48.554 0 0 0-10.026 0 1.106 1.106 0 0 0-.987 1.106v7.635m12-6.677v6.677m0 4.5v-4.5m0 0h-12',
  // Propios de v3 (también Heroicons)
  embudo: 'M12 3c2.755 0 5.455.232 8.083.678.533.09.917.556.917 1.096v1.044a2.25 2.25 0 0 1-.659 1.591l-5.432 5.432a2.25 2.25 0 0 0-.659 1.591v2.927a2.25 2.25 0 0 1-1.244 2.013L9.75 21v-6.568a2.25 2.25 0 0 0-.659-1.591L3.659 7.409A2.25 2.25 0 0 1 3 5.818V4.774c0-.54.384-1.006.917-1.096A48.32 48.32 0 0 1 12 3Z',
  grafico: 'M3 13.125C3 12.504 3.504 12 4.125 12h2.25c.621 0 1.125.504 1.125 1.125v6.75C7.5 20.496 6.996 21 6.375 21h-2.25A1.125 1.125 0 0 1 3 19.875v-6.75ZM9.75 8.625c0-.621.504-1.125 1.125-1.125h2.25c.621 0 1.125.504 1.125 1.125v11.25c0 .621-.504 1.125-1.125 1.125h-2.25a1.125 1.125 0 0 1-1.125-1.125V8.625ZM16.5 4.125c0-.621.504-1.125 1.125-1.125h2.25C20.496 3 21 3.504 21 4.125v15.75c0 .621-.504 1.125-1.125 1.125h-2.25a1.125 1.125 0 0 1-1.125-1.125V4.125Z',
  inicio: 'm2.25 12 8.954-8.955c.44-.439 1.152-.439 1.591 0L21.75 12M4.5 9.75v10.125c0 .621.504 1.125 1.125 1.125H9.75v-4.875c0-.621.504-1.125 1.125-1.125h2.25c.621 0 1.125.504 1.125 1.125V21h4.125c.621 0 1.125-.504 1.125-1.125V9.75M8.25 21h8.25',
  cajas: 'm20.25 7.5-.625 10.632a2.25 2.25 0 0 1-2.247 2.118H6.622a2.25 2.25 0 0 1-2.247-2.118L3.75 7.5M10 11.25h4M3.375 7.5h17.25c.621 0 1.125-.504 1.125-1.125v-1.5c0-.621-.504-1.125-1.125-1.125H3.375c-.621 0-1.125.504-1.125 1.125v1.5c0 .621.504 1.125 1.125 1.125Z',
  ajustes: 'M10.5 6h9.75M10.5 6a1.5 1.5 0 1 1-3 0m3 0a1.5 1.5 0 1 0-3 0M3.75 6H7.5m3 12h9.75m-9.75 0a1.5 1.5 0 0 1-3 0m3 0a1.5 1.5 0 0 0-3 0m-3.75 0H7.5m9-6h3.75m-3.75 0a1.5 1.5 0 0 1-3 0m3 0a1.5 1.5 0 0 0-3 0m-9.75 0h9.75',
  traslado: 'M7.5 21 3 16.5m0 0L7.5 12M3 16.5h13.5m0-13.5L21 7.5m0 0L16.5 12M21 7.5H7.5',
  mas: 'M12 4.5v15m7.5-7.5h-15',
  buscar: 'm21 21-5.197-5.197m0 0A7.5 7.5 0 1 0 5.196 5.196a7.5 7.5 0 0 0 10.607 10.607Z',
  sol: 'M12 3v2.25m6.364.386-1.591 1.591M21 12h-2.25m-.386 6.364-1.591-1.591M12 18.75V21m-4.773-4.227-1.591 1.591M5.25 12H3m4.227-4.773L5.636 5.636M15.75 12a3.75 3.75 0 1 1-7.5 0 3.75 3.75 0 0 1 7.5 0Z',
  luna: 'M21.752 15.002A9.72 9.72 0 0 1 18 15.75c-5.385 0-9.75-4.365-9.75-9.75 0-1.33.266-2.597.748-3.752A9.753 9.753 0 0 0 3 11.25C3 16.635 7.365 21 12.75 21a9.753 9.753 0 0 0 9.002-5.998Z',
  dispositivo: 'M9 17.25v1.007a3 3 0 0 1-.879 2.122L7.5 21h9l-.621-.621A3 3 0 0 1 15 18.257V17.25m6-12V15a2.25 2.25 0 0 1-2.25 2.25H5.25A2.25 2.25 0 0 1 3 15V5.25m18 0A2.25 2.25 0 0 0 18.75 3H5.25A2.25 2.25 0 0 0 3 5.25m18 0V12a2.25 2.25 0 0 1-2.25 2.25H5.25A2.25 2.25 0 0 1 3 12V5.25',
  flecha: 'M13.5 4.5 21 12m0 0-7.5 7.5M21 12H3',
  volver: 'M10.5 19.5 3 12m0 0 7.5-7.5M3 12h18',
  rayo: 'm3.75 13.5 10.5-11.25L12 10.5h8.25L9.75 21.75 12 13.5H3.75Z',
  descargar: 'M3 16.5v2.25A2.25 2.25 0 0 0 5.25 21h13.5A2.25 2.25 0 0 0 21 18.75V16.5M16.5 12 12 16.5m0 0L7.5 12m4.5 4.5V3',
  imprimir: 'M6.72 13.829c-.24.03-.48.062-.72.096m.72-.096a42.415 42.415 0 0 1 10.56 0m-10.56 0L6.34 18m10.94-4.171c.24.03.48.062.72.096m-.72-.096L17.66 18m0 0 .229 2.523a1.125 1.125 0 0 1-1.12 1.227H7.231c-.662 0-1.18-.568-1.12-1.227L6.34 18m11.318 0h1.091A2.25 2.25 0 0 0 21 15.75V9.456c0-1.081-.768-2.015-1.837-2.175a48.055 48.055 0 0 0-1.913-.247M6.34 18H5.25A2.25 2.25 0 0 1 3 15.75V9.456c0-1.081.768-2.015 1.837-2.175a48.041 48.041 0 0 1 1.913-.247m10.5 0a48.536 48.536 0 0 0-10.5 0m10.5 0V3.375c0-.621-.504-1.125-1.125-1.125h-8.25c-.621 0-1.125.504-1.125 1.125v3.659M18 10.5h.008v.008H18V10.5Zm-3 0h.008v.008H15V10.5Z',
  cerrar: 'M6 18 18 6M6 6l12 12',
  documento: 'M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25m0 12.75h7.5m-7.5 3H12M10.5 2.25H5.625c-.621 0-1.125.504-1.125 1.125v17.25c0 .621.504 1.125 1.125 1.125h12.75c.621 0 1.125-.504 1.125-1.125V11.25a9 9 0 0 0-9-9Z',
  escudo: 'M9 12.75 11.25 15 15 9.75m-3-7.036A11.959 11.959 0 0 1 3.598 6 11.99 11.99 0 0 0 3 9.749c0 5.592 3.824 10.29 9 11.623 5.176-1.332 9-6.03 9-11.622 0-1.31-.21-2.571-.598-3.751h-.152c-3.196 0-6.1-1.248-8.25-3.285Z',
  salir: 'M15.75 9V5.25A2.25 2.25 0 0 0 13.5 3h-6a2.25 2.25 0 0 0-2.25 2.25v13.5A2.25 2.25 0 0 0 7.5 21h6a2.25 2.25 0 0 0 2.25-2.25V15m3 0 3-3m0 0-3-3m3 3H9',
  enlace: 'M13.19 8.688a4.5 4.5 0 0 1 1.242 7.244l-4.5 4.5a4.5 4.5 0 0 1-6.364-6.364l1.757-1.757m13.35-.622 1.757-1.757a4.5 4.5 0 0 0-6.364-6.364l-4.5 4.5a4.5 4.5 0 0 0 1.242 7.244',
  telefono: 'M2.25 6.75c0 8.284 6.716 15 15 15h2.25a2.25 2.25 0 0 0 2.25-2.25v-1.372c0-.516-.351-.966-.852-1.091l-4.423-1.106c-.44-.11-.902.055-1.173.417l-.97 1.293c-.282.376-.769.542-1.21.38a12.035 12.035 0 0 1-7.143-7.143c-.162-.441.004-.928.38-1.21l1.293-.97c.363-.271.527-.734.417-1.173L6.963 3.102a1.125 1.125 0 0 0-1.091-.852H4.5A2.25 2.25 0 0 0 2.25 4.5v2.25Z',
  correo: 'M21.75 6.75v10.5a2.25 2.25 0 0 1-2.25 2.25h-15a2.25 2.25 0 0 1-2.25-2.25V6.75m19.5 0A2.25 2.25 0 0 0 19.5 4.5h-15a2.25 2.25 0 0 0-2.25 2.25m19.5 0v.243a2.25 2.25 0 0 1-1.07 1.916l-7.5 4.615a2.25 2.25 0 0 1-2.36 0L3.32 8.91a2.25 2.25 0 0 1-1.07-1.916V6.75',
  campana: 'M14.857 17.082a23.848 23.848 0 0 0 5.454-1.31A8.967 8.967 0 0 1 18 9.75V9A6 6 0 0 0 6 9v.75a8.967 8.967 0 0 1-2.312 6.022c1.733.64 3.56 1.085 5.455 1.31m5.714 0a24.255 24.255 0 0 1-5.714 0m5.714 0a3 3 0 1 1-5.714 0',
  devolver: 'M9 15 3 9m0 0 6-6M3 9h12a6 6 0 0 1 0 12h-3',
  usuarios: 'M15 19.128a9.38 9.38 0 0 0 2.625.372 9.337 9.337 0 0 0 4.121-.952 4.125 4.125 0 0 0-7.533-2.493M15 19.128v-.003c0-1.113-.285-2.16-.786-3.07M15 19.128v.106A12.318 12.318 0 0 1 8.624 21c-2.331 0-4.512-.645-6.374-1.766l-.001-.109a6.375 6.375 0 0 1 11.964-3.07M12 6.375a3.375 3.375 0 1 1-6.75 0 3.375 3.375 0 0 1 6.75 0Zm8.25 2.25a2.625 2.625 0 1 1-5.25 0 2.625 2.625 0 0 1 5.25 0Z'
};

export const ic = (nombre, clase = 'size-5') =>
  `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false" class="${clase}"><path d="${ICONOS[nombre]}"/></svg>`;

// ---------- Marca: vectorizada de la imagen autorizada (referencias/25-logotipo.webp) con fuente/vectorizar-logo.mjs ----------
// Cada página trae una vez los trazos como <symbol> y los usa con <use>: el color es el del texto (currentColor).
export const LOGO_CAJA = `0 0 ${LOGO.logo.ancho} ${LOGO.logo.alto}`;
export const SIMBOLO_CAJA = `0 0 ${LOGO.simbolo.lado} ${LOGO.simbolo.lado}`;
export const spriteMarca = () => `<svg xmlns="http://www.w3.org/2000/svg" class="bh-sprite" aria-hidden="true" focusable="false"><symbol id="bh-logo" viewBox="${LOGO_CAJA}"><path fill-rule="evenodd" d="${LOGO.logo.d}"/></symbol><symbol id="bh-simbolo" viewBox="${SIMBOLO_CAJA}"><path fill-rule="evenodd" d="${LOGO.simbolo.d}"/></symbol></svg>`;
export const marcaSvg = (clase = 'size-9') =>
  `<svg xmlns="http://www.w3.org/2000/svg" viewBox="${SIMBOLO_CAJA}" fill="currentColor" aria-hidden="true" focusable="false" class="bh-simbolo ${clase}"><use href="#bh-simbolo"/></svg>`;
export const logoSvg = (extra = 'aria-hidden="true"') =>
  `<svg xmlns="http://www.w3.org/2000/svg" viewBox="${LOGO_CAJA}" fill="currentColor" class="bh-logo" ${extra} focusable="false"><use href="#bh-logo"/></svg>`;

export const marca = (href = '../pantallas/tienda-inicio.html') =>
  `<a href="${href}" class="bh-marca" aria-label="BabelHub, inicio">${logoSvg()}</a>`;
// Greca escalonada: línea vertical que baja, se escalona y se enrolla en un gancho cuadrado (motivo andino)
export const greca = (clase = 'bh-greca') =>
  `<svg class="${clase}" xmlns="http://www.w3.org/2000/svg" viewBox="0 0 60 2000" preserveAspectRatio="xMinYMin slice" fill="none" stroke="currentColor" stroke-width="8" stroke-linecap="square" aria-hidden="true" focusable="false"><path pathLength="1" d="M22 0V150H46V196H8V300H54V378H24V330H38V356"/><path pathLength="1" d="M8 300V2000"/></svg>`;

// ---------- Formato ----------
const NBSP = ' ';
export const soles = (n) => 'S/' + NBSP + Number(n).toLocaleString('es-PE', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).replace(/,/g, NBSP).replace('.', ',');
export const esc = (t) => String(t).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
export const nombreSucursal = (c) => sucursales.find((s) => s.codigo === c)?.nombre ?? c;

// ---------- Componentes ----------
export const chip = (tipo, icono, texto) => `<span class="bh-chip bh-chip-${tipo}">${ic(icono)}${texto}</span>`;

export const alerta = (tipo, titulo, mensaje = '', { rol, extra = '', foco = false } = {}) => {
  const icono = { info: 'info', success: 'exito', warning: 'aviso', error: 'error' }[tipo];
  const r = rol ?? (tipo === 'error' || tipo === 'warning' ? 'alert' : 'status');
  return `<div role="${r}" class="alert alert-${tipo} alert-soft items-start"${foco ? ' data-bh-foco-inicial tabindex="-1"' : ''}>${ic(icono, 'size-5 mt-0.5')}<div>${titulo ? `<p class="font-semibold">${titulo}</p>` : ''}${mensaje ? `<p>${mensaje}</p>` : ''}${extra}</div></div>`;
};

// Estado estándar (bh-estado): vacío, sin permiso, no encontrado
export const estado = ({ icono = 'bandeja', titulo, mensaje = '', acciones = '', h = 'h2' }) =>
  `<div class="bh-estado bh-laberinto">${ic(icono)}<${h} class="bh-subtitulo">${titulo}</${h}>${mensaje ? `<p class="max-w-md bh-suave">${mensaje}</p>` : ''}${acciones ? `<div class="flex flex-wrap justify-center gap-2">${acciones}</div>` : ''}</div>`;

export const errorEstado = (titulo = 'Algo salió mal', mensaje = 'No pudimos completar la acción. Intenta de nuevo.', reintentar = true, tipo = 'error') =>
  `<div role="alert" class="alert alert-${tipo} alert-soft items-start my-4" data-bh-foco-inicial tabindex="-1">${ic(tipo === 'error' ? 'error' : 'aviso', 'size-5 mt-0.5')}<div class="space-y-2"><p class="font-semibold">${titulo}</p><p>${mensaje}</p>${reintentar ? `<a class="btn btn-sm" href="">${ic('reintentar', 'size-4')}Reintentar</a>` : ''}<details class="text-sm"><summary class="cursor-pointer">Soporte</summary><p>Código: <code>servicio-no-disponible</code></p><p>Seguimiento: <code>0HN8F2A1B3C4D</code></p></details></div></div>`;

export const noDisponible = (mensaje) => errorEstado('No podemos mostrar esto ahora', mensaje, true, 'warning');

export const cargando = (n = 4) => `<div role="status" aria-live="polite" aria-busy="true" class="bh-grid grid-cols-2 lg:grid-cols-4"><span class="sr-only">Cargando…</span>${Array.from({ length: n }, () => '<div class="bh-celda"><div class="bh-esqueleto aspect-[2/3] w-full"></div><div class="bh-esqueleto h-4 w-3/4"></div><div class="bh-esqueleto h-3 w-1/2"></div></div>').join('')}</div>`;

// Tabla que se desplaza: conserva tabindex, role y aria-label de la aplicación
export const tabla = ({ aria, caption, cols, filas, clase = '' }) =>
  `<div class="bh-tabla ${clase}" tabindex="0" role="region" aria-label="${aria}"><table class="table table-sm sm:table-md"><caption class="sr-only">${caption}</caption><thead><tr>${cols.map((c) => (typeof c === 'string' ? `<th scope="col">${c}</th>` : `<th scope="col" class="${c.clase ?? ''}">${c.t}</th>`)).join('')}</tr></thead><tbody>${filas.join('')}</tbody></table></div>`;

export const migas = (pares, aria = 'Ruta de navegación') =>
  `<nav aria-label="${aria}" class="text-sm mb-4 flex flex-wrap gap-1.5">${pares.map(([t, h], i) => (h ? `<a class="link" href="${h}">${t}</a>` : `<span aria-current="page">${t}</span>`) + (i < pares.length - 1 ? '<span aria-hidden="true">/</span>' : '')).join('')}</nav>`;

export const paginacion = (n = 1, m = 3, aria = 'Paginación', numero = true) =>
  `<nav aria-label="${aria}" class="join mt-6"><a class="join-item btn btn-sm${n === 1 ? ' btn-disabled' : ''}" href=""${n === 1 ? ' aria-disabled="true"' : ' rel="prev"'}>Anterior</a>${numero ? `<span class="join-item btn btn-sm btn-ghost pointer-events-none">Página ${n} de ${m}</span>` : ''}<a class="join-item btn btn-sm" href="" rel="next">Siguiente</a></nav>`;

// Portada con imagen o reemplazo
export const portada = (l, { clase = '', reemplazo = false, raiz = '..' } = {}) => reemplazo
  ? `<div class="bh-portada bh-portada-reemplazo ${clase}" role="img" aria-label="Portada de ${esc(l.titulo)}"><span class="bh-portada-titulo">${esc(l.titulo)}</span>${marcaSvg('')}</div>`
  : `<div class="bh-portada ${clase}"><img src="${raiz}/img/portadas/${l.id}.svg" alt="Portada de ${esc(l.titulo)}" width="300" height="450" loading="lazy" decoding="async"></div>`;

// Campo de contraseña: el mismo marcado que _CampoDeContrasena.cshtml; js/contrasenas.js (el de la aplicación) agrega el resto
export const campoContrasena = ({ etiqueta, nombre, nueva = false, repite = '', autocompletar = 'current-password', nombreAccesible = 'la contraseña', ayuda = true, id = 'ayuda-de-contrasena' }) => `
<div class="flex flex-col gap-1" data-bh-campo-de-contrasena>
  <label class="flex flex-col gap-1"><span class="font-medium">${etiqueta}</span>
    <input type="password" name="${nombre}" class="input w-full" required maxlength="1024" autocomplete="${autocompletar}" spellcheck="false" autocapitalize="none" autocorrect="off" data-bh-nombre="${nombreAccesible}"${nueva ? ' data-bh-nueva="10"' : ''}${repite ? ` data-bh-repite="${repite}"` : ''}${nueva && ayuda ? ` aria-describedby="${id}"` : ''}></label>
  ${repite ? `<template data-bh-icono="exito">${ic('exito', 'size-4 text-success')}</template><template data-bh-icono="error">${ic('error', 'size-4 text-error')}</template>` : ''}
  ${nueva && ayuda ? `<div class="text-sm space-y-0.5 bh-suave" id="${id}" data-bh-ayuda><p><strong>Obligatorio:</strong> de 10 a 128 caracteres.</p><p><strong>Recomendado:</strong> usar mayúsculas, minúsculas, números y símbolos, y preferir una frase larga.</p><p>Al guardar comprobamos que no sea una contraseña común o filtrada.</p></div>` : ''}
</div>`;

// QR del segundo factor: dibujado como lo dibuja el servidor (rectángulos), con datos de ejemplo
export function qrSvg({ etiqueta = 'Código QR para agregar esta cuenta a tu aplicación de autenticación', semilla = 5381, clase = '' } = {}) {
  let r = semilla;
  const azar = () => ((r = (r * 1103515245 + 12345) & 0x7fffffff) / 0x7fffffff);
  const n = 29, celdas = [];
  const enMarca = (x, y) => [[0, 0], [n - 7, 0], [0, n - 7]].some(([a, b]) => x >= a && x < a + 7 && y >= b && y < b + 7);
  for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) if (!enMarca(x, y) && azar() > 0.52) celdas.push(`<rect class="bh-qr-tinta" x="${x + 4}" y="${y + 4}" width="1" height="1"/>`);
  const marcaQr = (a, b) => `<rect class="bh-qr-tinta" x="${a + 4}" y="${b + 4}" width="7" height="7"/><rect class="bh-qr-fondo" x="${a + 5}" y="${b + 5}" width="5" height="5"/><rect class="bh-qr-tinta" x="${a + 6}" y="${b + 6}" width="3" height="3"/>`;
  return `<svg class="bh-qr ${clase}" data-bh-qr role="img" aria-label="${etiqueta}" xmlns="http://www.w3.org/2000/svg" viewBox="0 0 37 37" shape-rendering="crispEdges"><rect class="bh-qr-fondo" width="37" height="37"/>${marcaQr(0, 0)}${marcaQr(n - 7, 0)}${marcaQr(0, n - 7)}${celdas.join('')}</svg>`;
}

// ---------- Buscador de tablas y listas (js/buscador.js lo hace funcionar; sin JavaScript es un formulario GET) ----------
// Atributos de una fila filtrable: f = { campo: valor | [valores] }, sugerir = textos para el autocompletado
export const fila = (f = {}, sugerir = []) =>
  ` data-bh-fila${Object.entries(f).map(([k, v]) => ` data-bh-f-${k}="${esc([].concat(v).join(' '))}"`).join('')}${sugerir.length ? ` data-bh-sugerir="${esc(sugerir.join('|'))}"` : ''}`;

/**
 * filtros: [{ campo, titulo, opciones: [[valor, texto]], tipo: 'casillas' | 'lista' }]
 * contenido: la tabla o la lista con filas marcadas con fila(); total: cuántas filas trae.
 */
export function buscador({ id, etiqueta, placeholder = '', filtros = [], porPagina = 8, total, items = 'resultados', item = 'resultado', contenido, vacio = '', accion = '' }) {
  const paginas = Math.max(1, Math.ceil(total / porPagina));
  let n = 0;
  const filasPrimeraPagina = contenido.replace(/ data-bh-fila/g, (m) => (++n > porPagina ? ' hidden data-bh-fila' : m));
  const grupo = (x) => x.tipo === 'lista'
    ? `<label class="flex flex-col gap-1" data-bh-grupo="${x.titulo}"><span class="font-semibold text-sm">${x.titulo}</span><select name="${x.campo}" class="select select-sm w-full"><option value="">Todas</option>${x.opciones.map(([v, t]) => `<option value="${v}">${t}</option>`).join('')}</select></label>`
    : `<fieldset data-bh-grupo="${x.titulo}"><legend class="font-semibold text-sm mb-1.5">${x.titulo}</legend><div class="grid grid-cols-1 gap-1">${x.opciones.map(([v, t]) => `<label class="flex items-center gap-2 text-sm"><input type="checkbox" name="${x.campo}" value="${v}" class="checkbox checkbox-sm">${t}</label>`).join('')}</div></fieldset>`;
  const conteo = total > porPagina ? `Mostrando 1–${porPagina} de ${total} ${items}` : `${total} ${total === 1 ? item : items}`;
  return `<div class="bh-buscador-zona">
<form id="${id}" method="get" action="" role="search" aria-label="${etiqueta}" class="bh-buscador" data-bh-buscador data-bh-objetivo="${id}-lista" data-bh-por-pagina="${porPagina}" data-bh-items="${items}" data-bh-item="${item}">
  <div class="bh-buscador-barra">
    <div class="bh-combo">
      <label for="${id}-q" class="sr-only">${etiqueta}</label>${ic('buscar', 'size-5 bh-combo-icono')}
      <input id="${id}-q" name="q" type="search" class="input w-full" placeholder="${placeholder}" autocomplete="off" spellcheck="false" role="combobox" aria-autocomplete="list" aria-expanded="false" aria-controls="${id}-sugerencias">
      <ul id="${id}-sugerencias" role="listbox" aria-label="Sugerencias" class="bh-sugerencias" hidden></ul>
      <p class="sr-only" aria-live="polite" data-bh-anuncio-sugerencias></p>
    </div>
    <button class="btn btn-primary" type="submit">Buscar</button>
    ${filtros.length ? `<details class="bh-embudo">
      <summary class="btn btn-outline">${ic('embudo', 'size-5')}Filtros<span class="badge badge-sm badge-secondary" aria-hidden="true" data-bh-num-filtros hidden>0</span><span class="sr-only">, <span data-bh-embudo-resumen>sin filtros</span></span></summary>
      <div class="bh-embudo-panel">
        ${filtros.map(grupo).join('')}
        <div class="flex gap-2 pt-1"><button type="submit" class="btn btn-primary btn-sm">Aplicar</button><a class="btn btn-ghost btn-sm" href="?" data-bh-limpiar="${id}">Limpiar</a></div>
      </div>
    </details>` : ''}
    ${accion}
  </div>
  <div class="bh-activos" data-bh-activos hidden><span class="text-sm font-medium">Filtros activos:</span><ul class="contents" data-bh-activos-lista></ul><a class="link text-sm" href="?" data-bh-limpiar="${id}">Limpiar</a></div>
</form>
<p class="text-sm mt-4 mb-2" role="status" data-bh-conteo="${id}">${conteo}</p>
<div id="${id}-lista"><div data-bh-contenedor>${filasPrimeraPagina}</div></div>
<div data-bh-vacio="${id}" hidden>${vacio || estado({ icono: 'buscar', titulo: `No encontramos ${items}`, mensaje: 'Prueba con otra búsqueda o quita algunos filtros.', acciones: `<a class="btn btn-sm" href="?" data-bh-limpiar="${id}">Limpiar la búsqueda y los filtros</a>` })}</div>
<nav aria-label="Paginación de ${items}" class="join mt-6" data-bh-paginacion="${id}"${paginas < 2 ? ' hidden' : ''}><a class="join-item btn btn-sm btn-disabled" aria-disabled="true" data-bh-anterior data-bh-ir="0">Anterior</a><span class="join-item btn btn-sm btn-ghost pointer-events-none" data-bh-pagina-texto>Página 1 de ${paginas}</span><a class="join-item btn btn-sm" href="?pagina=2" data-bh-siguiente data-bh-ir="2">Siguiente</a></nav>
</div>`;
}

// Tabla con buscador. Cada opción de filtro es [valor, texto, coincide?]: una fila lleva el valor si su texto contiene
// «coincide» (o el texto de la opción); sugerir = índices de las celdas que alimentan el autocompletado.
const textoPlano = (h) => h.replace(/<[^>]+>/g, ' ').replace(/&nbsp;|\s+/g, ' ');
const celdas = (h) => [...h.matchAll(/<t[dh][^>]*>([^]*?)<\/t[dh]>/g)].map((m) => textoPlano(m[1]).trim());
export function tablaBuscable({ buscar, sugerir = [0], ...cfg }) {
  const filas = cfg.filas.map((h) => {
    const txt = textoPlano(h);
    const f = {};
    for (const x of buscar.filtros ?? []) f[x.campo] = x.opciones.filter(([, t, c]) => (c instanceof RegExp ? c.test(txt) : txt.includes(c ?? t))).map(([v]) => v);
    const s = celdas(h).filter((_, i) => sugerir.includes(i)).map((t) => t.split(' · ')[0]).filter(Boolean);
    return h.replace(/^\s*<tr/, '<tr' + fila(f, s));
  });
  return buscador({ ...buscar, filtros: (buscar.filtros ?? []).map((x) => ({ ...x, opciones: x.opciones.map(([v, t]) => [v, t]) })), total: filas.length, contenido: tabla({ ...cfg, filas }) });
}

// ---------- Plantillas ----------
const formTema = () => `<form class="bh-tema" method="get" action="" data-bh-tema aria-label="Tema"><span class="sr-only">Tema</span>
  <button type="submit" name="tema" value="dispositivo" aria-label="Dispositivo" aria-pressed="true" title="Dispositivo">${ic('dispositivo')}</button>
  <button type="submit" name="tema" value="claro" aria-label="Claro" aria-pressed="false" title="Claro">${ic('sol')}</button>
  <button type="submit" name="tema" value="oscuro" aria-label="Oscuro" aria-pressed="false" title="Oscuro">${ic('luna')}</button>
</form>`;

const MENU_TIENDA = (sesion) => [
  ['catalogo', 'Catálogo', 'tienda-catalogo.html', 'libro'],
  ['carrito', 'Carrito', 'tienda-carrito.html', 'carrito'],
  ...(sesion === 'cliente' ? [['pedidos', 'Mis pedidos', 'tienda-mis-pedidos.html', 'bandeja'], ['biblioteca', 'Mi biblioteca', 'tienda-biblioteca.html', 'libro']] : [])
];

const MENU_GESTION = {
  admin: [
    ['admin-indicadores', 'Indicadores', 'admin-indicadores.html', 'grafico'],
    ['admin-catalogo', 'Catálogo nacional', 'admin-catalogo.html', 'libro'],
    ['admin-sucursales', 'Sucursales y rutas', 'admin-sucursales.html', 'sucursal'],
    ['admin-pedidos', 'Pedidos', 'admin-pedidos.html', 'bandeja'],
    ['admin-comprobantes', 'Comprobantes', 'admin-comprobantes.html', 'documento'],
    ['admin-devoluciones', 'Devoluciones', 'admin-devoluciones.html', 'devolver'],
    ['admin-reembolsos', 'Reembolsos', 'admin-reembolsos.html', 'bandeja'],
    ['admin-costos-de-envio', 'Costos de envío', 'admin-costos-de-envio.html', 'camion'],
    ['admin-ayudas-de-biblioteca', 'Ayudas de la biblioteca', 'admin-ayudas-de-biblioteca.html', 'bandeja'],
    ['admin-reclamaciones', 'Hojas de reclamación', 'admin-reclamaciones.html', 'documento'],
    ['admin-usuarios', 'Usuarios y roles', 'admin-usuarios.html', 'usuario'],
    ['admin-solicitudes-de-datos', 'Solicitudes de datos', 'admin-solicitudes-de-datos.html', 'usuario'],
    ['admin-auditoria', 'Auditoría', 'admin-auditoria.html', 'escudo'],
    ['admin-alertas', 'Alertas de seguridad', 'admin-alertas.html', 'aviso']
  ],
  encargado: [
    ['sucursal-resumen', 'Resumen', 'sucursal-resumen.html', 'inicio'],
    ['sucursal-inventario', 'Inventario', 'sucursal-inventario.html', 'cajas'],
    ['sucursal-ajustes', 'Ajustes', 'sucursal-ajustes.html', 'ajustes'],
    ['sucursal-pedidos-de-recojo', 'Pedidos de recojo', 'sucursal-pedidos-de-recojo.html', 'bandeja'],
    ['sucursal-traslados', 'Traslados', 'sucursal-traslados.html', 'traslado'],
    ['sucursal-devoluciones', 'Devoluciones', 'sucursal-devoluciones.html', 'devolver'],
    ['sucursal-indicadores', 'Indicadores', 'sucursal-indicadores.html', 'grafico']
  ],
  logistica: [
    ['logistica-traslados', 'Traslados', 'logistica-traslados.html', 'traslado'],
    ['logistica-envios', 'Envíos', 'logistica-envios.html', 'camion'],
    ['logistica-pedidos', 'Pedidos a domicilio', 'logistica-pedidos.html', 'bandeja']
  ]
};
const ROLES = { admin: ['Administración', 'Administración central'], encargado: ['Sucursal', 'Encargado · Ayacucho'], logistica: ['Sucursal', 'Logística'] };

function cabeceraTienda(sesion, activo) {
  const items = MENU_TIENDA(sesion);
  const enlace = ([id, t, h, i], movil) => `<a href="${h}"${id === activo ? ' aria-current="page"' : ''}${movil ? ' class="flex items-center gap-2 p-2.5 rounded-[var(--radius-field)]"' : ''}>${ic(i, 'size-5')}${t}</a>`;
  const cuenta = sesion === 'cliente'
    ? `<a href="comun-cuenta-resumen.html" class="btn btn-ghost btn-sm">${ic('usuario', 'size-5')}Mi cuenta</a><form method="get" action="tienda-inicio.html"><button class="btn btn-outline btn-sm" type="submit">${ic('salir', 'size-4')}Cerrar sesión</button></form>`
    : `<a href="comun-ingreso.html" class="btn btn-primary btn-sm">${ic('usuario', 'size-5')}Ingresar</a>`;
  return `<header class="bh-cabecera relative">
  <div class="max-w-7xl mx-auto px-4 py-3 flex items-center gap-3 lg:gap-5">
    ${marca()}
    <span class="hidden lg:block h-8 w-px bg-base-content/40" aria-hidden="true"></span>
    <nav aria-label="Principal" class="bh-nav hidden lg:flex items-center gap-1">${items.map((x) => enlace(x)).join('')}</nav>
    <div class="ml-auto flex items-center gap-2">
      ${formTema()}
      <div class="hidden lg:flex items-center gap-2">${cuenta}</div>
      <details class="bh-menu-movil lg:hidden">
        <summary class="btn btn-ghost btn-square" aria-label="Abrir el menú">${ic('menu', 'size-6')}</summary>
        <div><nav aria-label="Principal (menú)" class="bh-nav flex flex-col gap-0.5">${items.map((x) => enlace(x, true)).join('')}</nav><div class="flex flex-wrap gap-2 border-t border-[var(--bh-linea)] mt-2 pt-3">${cuenta}</div></div>
      </details>
    </div>
  </div>
</header>`;
}

function cabeceraGestion(rol) {
  const [insignia, quien] = ROLES[rol];
  const items = MENU_GESTION[rol];
  return `<header class="bh-cabecera relative">
  <div class="max-w-[90rem] mx-auto px-4 py-3 flex items-center gap-3">
    ${marca(rol === 'admin' ? 'admin-indicadores.html' : rol === 'logistica' ? 'logistica-traslados.html' : 'sucursal-resumen.html')}
    <span class="bh-insignia">${insignia}</span>
    <span class="hidden xl:inline text-sm bh-suave">${quien}</span>
    <div class="ml-auto flex items-center gap-2">
      <div class="hidden sm:block">${formTema()}</div>
      <div class="hidden lg:flex items-center gap-2"><a href="comun-cuenta-resumen.html?area=gestion" class="btn btn-ghost btn-sm">${ic('usuario', 'size-5')}Mi cuenta</a><form method="get" action="comun-ingreso.html"><button class="btn btn-outline btn-sm" type="submit">${ic('salir', 'size-4')}Cerrar sesión</button></form></div>
      <details class="bh-menu-movil lg:hidden">
        <summary class="btn btn-ghost btn-square" aria-label="Abrir el menú">${ic('menu', 'size-6')}</summary>
        <div><nav aria-label="Principal (menú)" class="bh-lateral flex flex-col gap-0.5">${items.map(([, t, h, i]) => `<a href="${h}">${ic(i)}${t}</a>`).join('')}</nav><div class="flex flex-wrap items-center gap-2 border-t border-[var(--bh-linea)] mt-2 pt-3"><span class="sm:hidden">${formTema()}</span><a href="comun-cuenta-resumen.html" class="btn btn-ghost btn-sm">${ic('usuario', 'size-5')}Mi cuenta</a><form method="get" action="comun-ingreso.html"><button class="btn btn-outline btn-sm" type="submit">Cerrar sesión</button></form></div></div>
      </details>
    </div>
  </div>
</header>`;
}

const pie = (tienda) => `<footer class="bh-pie bh-laberinto bg-neutral text-neutral-content">
  <div class="max-w-7xl mx-auto px-4 py-10 grid gap-8 sm:grid-cols-2 lg:grid-cols-[1.4fr_1fr_1fr]">
    <div class="space-y-3">
      <p class="bh-marca">${logoSvg('role="img" aria-label="BabelHub"')}</p>
      <p class="max-w-sm opacity-90">Vendemos libros impresos y libros digitales, con el stock real de cada sucursal.</p>
    </div>
    <div class="space-y-1.5 text-sm">
      <h2 class="font-semibold text-base mb-2">Contacto</h2>
      <p>Teléfono: <a class="link" href="tel:+51999000000" aria-label="Llamar al 999 000 000">999 000 000</a></p>
      <p>Correo: <a class="link" href="mailto:contacto@ejemplo.test" aria-label="Escribir a contacto@ejemplo.test">contacto@ejemplo.test</a></p>
      <p>Dirección: Jr. Ejemplo 123, Ayacucho (dato de ejemplo)</p>
    </div>
    <nav aria-label="Información legal y de contacto" class="text-sm">
      <ul class="space-y-1.5">
        <li><a class="link link-hover" href="comun-contacto.html">Contacto</a></li>
        <li><a class="link link-hover inline-flex items-center gap-1.5" href="tienda-libro-reclamaciones.html">${ic('libro', 'size-4')}Libro de Reclamaciones</a></li>
        <li><a class="link link-hover" href="comun-texto-legal.html">Términos y condiciones</a></li>
        <li><a class="link link-hover" href="comun-texto-legal.html">Política de privacidad</a></li>
        <li><a class="link link-hover" href="comun-texto-legal.html">Cambios y devoluciones</a></li>
        ${tienda ? `<li><a class="link link-hover" href="comun-ingreso.html?area=gestion" data-bh-acceso-del-personal>Acceso del personal</a></li>` : ''}
      </ul>
    </nav>
  </div>
</footer>`;

const ACTORES = [['visitante', 'Visitante', 'tienda-inicio.html'], ['cliente', 'Cliente', 'tienda-mis-pedidos.html'], ['encargado', 'Encargado de sucursal', 'sucursal-resumen.html'], ['logistica', 'Logística', 'logistica-traslados.html'], ['admin', 'Administración central', 'admin-indicadores.html']];
const barraPrototipo = (id, actor) => `<div class="bh-proto bh-no-imprimir"><div class="max-w-7xl mx-auto px-4 py-2 flex flex-wrap gap-x-6 gap-y-1.5 justify-between items-center"><span>Prototipo v3 · datos ficticios · <code>${id}</code></span><nav aria-label="Cambiar de actor (prototipo)" class="bh-actores"><span>Ver como:</span>${ACTORES.map(([k, t, h]) => `<a class="link" href="${h}"${k === actor ? ' aria-current="page"' : ''}>${t}</a>`).join('')}</nav><span><a class="link" href="../index.html">Índice de pantallas</a> · <a class="link" href="../componentes.html">Componentes</a></span></div></div>`;
const variantesHtml = (variantes) => !variantes?.length ? '' : `
<section class="bh-variantes mt-14 pt-8" aria-labelledby="titulo-variantes">
  <h2 id="titulo-variantes" class="bh-subtitulo">Otros estados de esta pantalla</h2>
  <p class="text-sm bh-suave mt-1 mb-5">Prototipo: aquí se ven juntos; en la aplicación aparece uno a la vez, en el lugar del contenido.</p>
  <div class="grid gap-5 lg:grid-cols-2">${variantes.map(([t, h]) => `<div class="bh-variante"><p class="text-xs font-bold uppercase tracking-wider bh-texto-coral mb-3">${t}</p>${h}</div>`).join('')}</div>
</section>`;

/**
 * Página completa.
 * area: 'tienda' (cabecera de la tienda) | 'gestion' (cabecera de gestión con barra lateral) | 'sola' (cabecera de gestión sin menú)
 */
export function pagina({ id, titulo, area = 'tienda', sesion = 'cliente', rol = 'admin', activo = '', cuerpo, variantes = [], ancho = 'max-w-7xl', avisoTextos = false, sinMain = false }) {
  const tienda = area === 'tienda';
  let contenido;
  if (area === 'gestion') {
    const items = MENU_GESTION[rol];
    contenido = `<div class="max-w-[90rem] mx-auto w-full px-4 bh-gestion gap-8 flex-1">
  <nav aria-label="Principal" class="bh-lateral hidden lg:flex flex-col gap-0.5 py-8 sticky top-0 self-start">${items.map(([i2, t, h, i]) => `<a href="${h}"${i2 === activo ? ' aria-current="page"' : ''}>${ic(i)}${t}</a>`).join('')}</nav>
  <main id="contenido" tabindex="-1" class="py-8 min-w-0">${cuerpo}${variantesHtml(variantes)}</main>
</div>`;
  } else {
    contenido = sinMain ? cuerpo + `<div class="max-w-7xl mx-auto px-4">${variantesHtml(variantes)}</div>` : `<main id="contenido" tabindex="-1" class="${ancho} mx-auto w-full px-4 py-8 flex-1">${avisoTextos ? alerta('info', '', 'Actualizamos nuestros términos. Acéptalos para pagar; puedes seguir viendo tu cuenta y tus pedidos.', { extra: '<a class="btn btn-sm mt-2" href="comun-aceptar-textos.html">Revisar y aceptar</a>' }) : ''}${cuerpo}${variantesHtml(variantes)}</main>`;
  }
  const cab = area === 'gestion' ? cabeceraGestion(rol) : area === 'sola' ? cabeceraSola() : cabeceraTienda(sesion, activo);
  return `<!doctype html>
<html lang="es-PE">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>${titulo} · BabelHub</title>
<meta name="color-scheme" content="light dark">
<link rel="icon" href="../img/favicon.svg" type="image/svg+xml">
<link rel="stylesheet" href="../css/estilos.css">
<script src="../js/prototipo.js"></script>
<script src="../js/contrasenas.js" defer></script>
<script src="../js/buscador.js" defer></script>
</head>
<body class="min-h-screen flex flex-col" data-pantalla="${id}">
<a class="bh-saltar" href="#contenido">Saltar al contenido</a>
${spriteMarca()}
${cab}
${sinMain ? `<main id="contenido" tabindex="-1" class="flex-1">${contenido}</main>` : contenido}
${pie(tienda)}
${barraPrototipo(id, area === 'gestion' ? rol : area === 'tienda' ? sesion : '')}
</body>
</html>
`;
}

function cabeceraSola() {
  return `<header class="bh-cabecera relative"><div class="max-w-7xl mx-auto px-4 py-3 flex items-center gap-3">${marca()}<div class="ml-auto">${formTema()}</div></div></header>`;
}
