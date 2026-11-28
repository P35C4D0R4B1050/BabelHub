// Gráficos propios para los indicadores: SVG y HTML, sin librerías, sin estilos en línea (las medidas son atributos SVG).
// Colores solo de los temas: serie 1 = --color-secondary, serie 2 = --bh-coral-texto (validados para daltonismo en
// claro y en oscuro). Cada gráfico trae etiquetas directas, <title> por marca (aviso al pasar el puntero) y «Ver tabla».
import { tabla, soles } from './base.mjs';

const num = (n) => Number(n).toLocaleString('es-PE').replace(/,/g, ' ');
const pct = (v, max) => (max ? Math.max(0.5, (v / max) * 100) : 0).toFixed(2);

const verTabla = (aria, cols, filas) => `<details class="bh-ver-tabla"><summary>Ver tabla</summary>${tabla({ aria, caption: aria, cols, filas: filas.map((f) => `<tr>${f.map((c, i) => (i === 0 ? `<th scope="row" class="font-normal">${c}</th>` : `<td class="tabular-nums text-right">${c}</td>`)).join('')}</tr>`) })}</details>`;

const marco = (titulo, desc, cuerpo, tablaHtml, extra = '') => `<figure class="bh-grafico">
  <figcaption><span class="bh-grafico-titulo">${titulo}</span>${desc ? `<span class="bh-grafico-desc">${desc}</span>` : ''}</figcaption>
  ${extra}${cuerpo}
  ${tablaHtml}
</figure>`;

// Tile de indicador: rótulo, cifra y comparación con texto (nunca solo color)
export const kpi = (rotulo, valor, nota = '', icono = '') => `<div class="bh-kpi">${icono}<p class="bh-kpi-rotulo">${rotulo}</p><p class="bh-kpi-valor">${valor}</p>${nota ? `<p class="bh-kpi-nota">${nota}</p>` : ''}</div>`;

// Barras horizontales: [[etiqueta, valor]] — magnitud de una sola serie
export function barras({ titulo, desc = '', datos, formato = num, columnaValor = 'Valor', columnaEtiqueta = 'Concepto' }) {
  const max = Math.max(...datos.map((d) => d[1]));
  const filas = datos.map(([e, v]) => `<li><span class="bh-barra-etiqueta">${e}</span><svg class="bh-barra" viewBox="0 0 100 10" preserveAspectRatio="none" aria-hidden="true" focusable="false"><rect class="bh-serie-1" x="0" y="0" width="${pct(v, max)}" height="10" rx="1"><title>${e}: ${formato(v)}</title></rect></svg><span class="bh-barra-valor">${formato(v)}</span></li>`).join('');
  return marco(titulo, desc, `<ul class="bh-barras" role="list">${filas}</ul>`, verTabla(titulo, [columnaEtiqueta, { t: columnaValor, clase: 'text-right' }], datos.map(([e, v]) => [e, formato(v)])));
}

// Barras apiladas de dos partes (p. ej. reservado + vendible = físico): [[etiqueta, a, b]]
export function apiladas({ titulo, desc = '', datos, nombres: [na, nb], total = 'Total' }) {
  const max = Math.max(...datos.map((d) => d[1] + d[2]));
  const filas = datos.map(([e, a, b]) => {
    const wa = (a / max) * 100, wb = (b / max) * 100;
    return `<li><span class="bh-barra-etiqueta">${e}</span><svg class="bh-barra" viewBox="0 0 100 10" preserveAspectRatio="none" aria-hidden="true" focusable="false"><rect class="bh-serie-1" x="0" y="0" width="${wb.toFixed(2)}" height="10"><title>${e} · ${nb}: ${num(b)}</title></rect><rect class="bh-serie-2" x="${(wb + (a && b ? 0.6 : 0)).toFixed(2)}" y="0" width="${Math.max(0, wa - (a && b ? 0.6 : 0)).toFixed(2)}" height="10"><title>${e} · ${na}: ${num(a)}</title></rect></svg><span class="bh-barra-valor">${num(a + b)}</span></li>`;
  }).join('');
  const leyenda = `<ul class="bh-leyenda"><li><span class="bh-muestra bh-muestra-1" aria-hidden="true"></span>${nb}</li><li><span class="bh-muestra bh-muestra-2" aria-hidden="true"></span>${na}</li><li class="bh-suave">Cifra: ${total.toLowerCase()}</li></ul>`;
  return marco(titulo, desc, `<ul class="bh-barras" role="list">${filas}</ul>`, verTabla(titulo, ['Sucursal', { t: nb, clase: 'text-right' }, { t: na, clase: 'text-right' }, { t: total, clase: 'text-right' }], datos.map(([e, a, b]) => [e, num(b), num(a), num(a + b)])), leyenda);
}

// Columnas en el tiempo (una serie): [[fecha, valor]]; ejes con texto HTML para que se lea en el teléfono
export function columnas({ titulo, desc = '', datos, formato = soles, columnaValor = 'Valor' }) {
  const max = Math.max(...datos.map((d) => d[1]));
  const n = datos.length, ancho = 100 / n;
  const rects = datos.map(([f, v], i) => { const h = (v / max) * 96; return `<rect class="bh-serie-1" x="${(i * ancho + ancho * 0.14).toFixed(2)}" y="${(100 - h).toFixed(2)}" width="${(ancho * 0.72).toFixed(2)}" height="${h.toFixed(2)}"><title>${f}: ${formato(v)}</title></rect>`; }).join('');
  const marcas = [datos[0][0], datos[Math.floor(n / 2)][0], datos[n - 1][0]];
  const cuerpo = `<div class="bh-columnas"><span class="bh-columnas-max">${formato(max)}</span><svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true" focusable="false"><line class="bh-eje" x1="0" y1="100" x2="100" y2="100"/><line class="bh-rejilla" x1="0" y1="4" x2="100" y2="4"/>${rects}</svg><div class="bh-columnas-eje" aria-hidden="true">${marcas.map((m) => `<span>${m}</span>`).join('')}</div></div>`;
  return marco(titulo, desc, cuerpo, verTabla(titulo, ['Día', { t: columnaValor, clase: 'text-right' }], datos.map(([f, v]) => [f, formato(v)])));
}

// Proporción de dos partes en una barra 100 % con etiquetas directas: [[nombre, valor], [nombre, valor]]
export function proporcion({ titulo, desc = '', datos: [[n1, v1], [n2, v2]], formato = soles }) {
  const t = v1 + v2, p1 = (v1 / t) * 100;
  const cuerpo = `<svg class="bh-proporcion" viewBox="0 0 100 10" preserveAspectRatio="none" aria-hidden="true" focusable="false"><rect class="bh-serie-1" x="0" y="0" width="${(p1 - 0.4).toFixed(2)}" height="10"><title>${n1}: ${formato(v1)}</title></rect><rect class="bh-serie-2" x="${(p1 + 0.4).toFixed(2)}" y="0" width="${(100 - p1 - 0.4).toFixed(2)}" height="10"><title>${n2}: ${formato(v2)}</title></rect></svg>
  <ul class="bh-leyenda bh-leyenda-proporcion"><li><span class="bh-muestra bh-muestra-1" aria-hidden="true"></span><span><strong>${n1}</strong> ${formato(v1)} · ${Math.round(p1)} %</span></li><li><span class="bh-muestra bh-muestra-2" aria-hidden="true"></span><span><strong>${n2}</strong> ${formato(v2)} · ${100 - Math.round(p1)} %</span></li></ul>`;
  return marco(titulo, desc, cuerpo, verTabla(titulo, ['Formato', { t: 'Ventas', clase: 'text-right' }, { t: 'Parte', clase: 'text-right' }], [[n1, formato(v1), Math.round(p1) + ' %'], [n2, formato(v2), 100 - Math.round(p1) + ' %']]));
}

export { num };
