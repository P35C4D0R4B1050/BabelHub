import { test, expect } from '@playwright/test';
import { conOrigenPropio } from '../pedidos/ayudas';
import { PRESUPUESTO, instrumentar, medir, simular4gYProcesadorLento } from './vitales';

// El presupuesto de rendimiento de `web-base` (T34; AC-WEB-16; WEB-21; docs/06-experiencia-de-usuario/07-rendimiento-y-movil.md): inicio, catálogo y detalle de una obra con una conexión 4G simulada (1,6 Mb/s de bajada, 750 kb/s de subida y
// 150 ms de latencia) y el procesador 4 veces más lento, midiendo LCP ≤ 2,5 s, CLS ≤ 0,1 e INP ≤ 200 ms (el peor evento de interacción de la visita). La medición es de laboratorio (Chromium, una máquina de desarrollo con el servidor local):
// el percentil 75 con usuarios reales y la prueba de carga en el servidor de 1 OCPU se miden aparte (K6). La meta no se relaja para que pase: un incumplimiento se corrige o se registra como riesgo.
// Solo Chromium (usa CDP). Se corre solo o con un trabajador (con otros recorridos en paralelo el equipo carga la medición y el LCP sube). Mismo entorno que los demás recorridos (host de la tienda con datos sembrados).

test.describe.configure({ mode: 'serial' });
// Cada prueba llega desde su propio origen: el tope previo por origen y hora (SEG) cuenta las solicitudes de toda la corrida desde esta máquina.
test.beforeEach(async ({ page }) => conOrigenPropio(page));
test.setTimeout(120_000);

test.describe('Presupuesto de rendimiento en 4G simulada', () => {
  test.skip(({ browserName }) => browserName !== 'chromium', 'La simulación de red y procesador usa el protocolo de Chromium.');

  for (const [nombre, ruta] of [['inicio', '/'], ['catálogo', '/catalogo']] as const) {
    test(`${nombre} cumple LCP, CLS e INP (AC-WEB-16)`, async ({ page }) => {
      await instrumentar(page);
      await simular4gYProcesadorLento(page);
      const v = await medir(page, ruta);
      test.info().annotations.push({ type: 'vitales', description: JSON.stringify(v) });
      expect(v.lcp, `LCP de ${nombre} (ms)`).toBeGreaterThan(0);
      expect(v.lcp, `LCP de ${nombre} (ms)`).toBeLessThanOrEqual(PRESUPUESTO.lcpMs);
      expect(v.cls, `CLS de ${nombre}`).toBeLessThanOrEqual(PRESUPUESTO.cls);
      expect(v.inp, `INP de ${nombre} (ms)`).toBeLessThanOrEqual(PRESUPUESTO.inpMs);
    });
  }

  test('el detalle de una obra cumple LCP, CLS e INP (AC-WEB-16)', async ({ page }) => {
    await page.goto('/catalogo');
    const ruta = await page.locator('a[href^="/catalogo/obras/"]').first().getAttribute('href');
    expect(ruta, 'el catálogo sembrado tiene al menos una obra').toBeTruthy();
    await instrumentar(page);
    await simular4gYProcesadorLento(page);
    const v = await medir(page, ruta!);
    test.info().annotations.push({ type: 'vitales', description: JSON.stringify(v) });
    expect(v.lcp, 'LCP del detalle (ms)').toBeGreaterThan(0);
    expect(v.lcp, 'LCP del detalle (ms)').toBeLessThanOrEqual(PRESUPUESTO.lcpMs);
    expect(v.cls, 'CLS del detalle').toBeLessThanOrEqual(PRESUPUESTO.cls);
    expect(v.inp, 'INP del detalle (ms)').toBeLessThanOrEqual(PRESUPUESTO.inpMs);
  });
});
