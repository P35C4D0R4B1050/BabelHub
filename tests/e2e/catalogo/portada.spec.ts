import { test, expect, type Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { PRESUPUESTO, instrumentar, medir, simular4gYProcesadorLento, type Vitales } from '../base/vitales';

// La portada con el muestrario (`web-muestrario-de-portada` T05; AC-MUE-11 y AC-MUE-12). Necesita un entorno propio sembrado con `entorno/sembrar-portada.sh` (200 obras ficticias con su portada).
//   E2E_PORTADA=1                  el catálogo del entorno es el de `sembrar-portada.sh`
//   E2E_PORTADA_INVENTARIO_LENTO=1 el Inventario del entorno es `entorno/inventario-lento.mjs` (la medición de AC-MUE-12)
// La medición corre sola y con un trabajador, con el host por HTTP detrás del borde real (`entorno/arrancar-borde.sh`, infra/nginx/nginx.conf, que comprime los archivos fijos):
//   E2E_BASE_URL=http://localhost:8091 E2E_FORWARDED_PROTO=https npx playwright test catalogo/portada --project=escritorio --project=telefono --workers=1
// Con el Inventario lento cada pantalla del catálogo tarda varios segundos: se les da margen.
test.describe.configure({ timeout: 90_000 });
test.skip(process.env.E2E_PORTADA !== '1', 'Falta E2E_PORTADA=1 (entorno/sembrar-portada.sh)');

// Cada prueba llega desde su propio origen (el borde real pone X-Origen-Cliente): los límites de un visitante (SEG-18) cuentan por origen.
const origenNuevo = () => `203.0.113.${1 + Math.floor(Math.random() * 253)}`;
// El host local por HTTP necesita además la cabecera del borde (E2E_FORWARDED_PROTO=https) para sus cookies seguras.
const cabeceras = (origen = origenNuevo()): Record<string, string> => ({ 'X-Origen-Cliente': origen, 'CF-Connecting-IP': origen, ...(process.env.E2E_FORWARDED_PROTO ? { 'X-Forwarded-Proto': process.env.E2E_FORWARDED_PROTO } : {}) });
test.beforeEach(async ({ context }) => context.setExtraHTTPHeaders(cabeceras()));

async function sinDesplazamientoHorizontal(page: Page) {
  expect(await page.evaluate(() => document.documentElement.scrollWidth > document.documentElement.clientWidth), 'la portada no se desplaza en horizontal').toBe(false);
}

async function esperarElMuestrario(page: Page) {
  await expect(page.getByRole('link', { name: /^Destacado: .+, de .+/ })).toBeVisible();
  await expect(page.getByRole('region', { name: 'Últimos libros' }).getByRole('link')).toHaveCount(4);
  for (const seccion of ['Nuevos y destacados', 'Disponibles al instante']) {
    await expect(page.getByRole('region', { name: seccion }).getByRole('listitem').filter({ has: page.getByRole('heading', { level: 3 }) })).toHaveCount(4);
  }
  await expect(page.getByRole('region', { name: 'Colecciones' }).getByRole('link')).not.toHaveCount(0);
}

test.describe('Portada con el muestrario', () => {
  test('AC-MUE-11: sin guiones se ve y se usa: destacado, estante, secciones, colecciones y sus enlaces', async ({ browser, baseURL }) => {
    test.setTimeout(240_000);
    const contexto = await browser.newContext({ javaScriptEnabled: false, baseURL, ignoreHTTPSErrors: true, locale: 'es-PE', extraHTTPHeaders: cabeceras() });
    const page = await contexto.newPage();
    await page.goto('/');
    await esperarElMuestrario(page);
    expect(await page.getByRole('link', { name: /^Destacado/ }).locator('img').evaluate((i: HTMLImageElement) => i.naturalWidth), 'la portada destacada se carga').toBeGreaterThan(0);

    await page.getByRole('region', { name: 'Colecciones' }).getByRole('link').first().click();
    await expect(page).toHaveURL(/\/catalogo\?categoria=/);
    await expect(page.getByRole('heading', { level: 1, name: 'Catálogo' })).toBeVisible();

    await page.goto('/');
    await page.getByRole('link', { name: 'Todos los digitales' }).click();
    await expect(page).toHaveURL(/\/catalogo\?formato=digital$/);
    await expect(page.getByRole('heading', { level: 1, name: 'Catálogo' })).toBeVisible();

    await page.goto('/');
    await page.getByRole('link', { name: /^Destacado/ }).click();
    await expect(page).toHaveURL(/\/catalogo\/obras\//);
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    await contexto.close();
  });

  test('AC-MUE-11: con teclado se llega a cada enlace del muestrario con el foco visible', async ({ page, browserName }) => {
    test.skip(browserName === 'webkit', 'Tab en Safari depende de una preferencia del sistema; se cubre con Chromium (escritorio y teléfono).');
    await page.goto('/');
    await esperarElMuestrario(page);
    const esperados = await page.evaluate(() => [...document.querySelectorAll<HTMLAnchorElement>('main section[aria-labelledby^="portada-"] a, main a.bh-libro')].map((a) => a.getAttribute('href')!));
    const vistos: string[] = [];
    for (let i = 0; i < 80 && vistos.length < esperados.length; i++) {
      await page.keyboard.press('Tab');
      const foco = await page.evaluate(() => {
        const e = document.activeElement as HTMLElement;
        const muestrario = e.matches('main section[aria-labelledby^="portada-"] a, main a.bh-libro');
        const estilo = getComputedStyle(e);
        // El foco se ve en el propio enlace o, en las celdas, en la celda que cubre su enlace.
        const celda = e.closest('.bh-celda');
        const visible = estilo.outlineStyle !== 'none' || (celda !== null && (getComputedStyle(celda).outlineStyle !== 'none' || getComputedStyle(e, '::after').outlineStyle !== 'none'));
        return muestrario ? { href: e.getAttribute('href')!, visible } : null;
      });
      if (foco) {
        expect(foco.visible, `foco visible en ${foco.href}`).toBe(true);
        vistos.push(foco.href);
      }
    }
    expect(vistos).toEqual(esperados);
    await page.getByRole('link', { name: /^Destacado/ }).focus();
    await page.keyboard.press('Enter');
    // La ficha consulta al Inventario (lento aquí): se le da su tiempo.
    await expect(page).toHaveURL(/\/catalogo\/obras\//, { timeout: 30_000 });
  });

  for (const ancho of [1280, 375]) {
    for (const tema of ['babelhub', 'babelhub-dark']) {
      test(`AC-MUE-11: a ${ancho} px y en el tema ${tema} no hay desplazamiento horizontal ni incumplimientos críticos o serios`, async ({ page, context, baseURL }) => {
        await context.addCookies([{ name: 'bh-tema', value: tema, url: baseURL! }]);
        await page.setViewportSize({ width: ancho, height: 900 });
        await page.emulateMedia({ reducedMotion: 'reduce' });
        await page.goto('/');
        await esperarElMuestrario(page);
        await expect(page.locator('html')).toHaveAttribute('data-theme', tema);
        await sinDesplazamientoHorizontal(page);
        const resultado = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa', 'wcag22aa']).analyze();
        const graves = resultado.violations.filter((v) => v.impact === 'critical' || v.impact === 'serious');
        expect(graves.map((v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(' | ')}`)).toEqual([]);
        await test.info().attach(`portada-${ancho}-${tema}`, { body: await page.screenshot({ fullPage: true }), contentType: 'image/png' });
      });
    }
  }

  test('AC-MUE-11: con movimiento reducido no queda ninguna animación ni transición de más de 50 ms', async ({ page }) => {
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await page.goto('/');
    await esperarElMuestrario(page);
    const largas = await page.evaluate(() => {
      const aMs = (t: string) => Math.max(...t.split(',').map((x) => (x.trim().endsWith('ms') ? parseFloat(x) : parseFloat(x) * 1000)));
      return [...document.querySelectorAll<HTMLElement>('body, body *')]
        .map((e) => ({ e: e.tagName + '.' + String(e.className).slice(0, 40), animacion: aMs(getComputedStyle(e).animationDuration), transicion: aMs(getComputedStyle(e).transitionDuration) }))
        .filter((m) => m.animacion > 50 || m.transicion > 50);
    });
    expect(largas).toEqual([]);
  });

  test('AC-MUE-11: una portada cuya imagen no carga muestra su texto alternativo sin romper la composición', async ({ page }) => {
    await page.setViewportSize({ width: 375, height: 812 });
    await page.route('**/portadas/**', (ruta) => ruta.abort());
    await page.goto('/');
    await esperarElMuestrario(page);
    const imagen = page.getByRole('link', { name: /^Destacado/ }).getByRole('img', { name: /^Portada de / });
    await expect(imagen).toBeVisible();
    expect(await imagen.evaluate((i: HTMLImageElement) => i.complete && i.naturalWidth === 0), 'la imagen falló').toBe(true);
    const caja = (await imagen.boundingBox())!;
    expect(caja.height).toBeGreaterThan(caja.width);
    await sinDesplazamientoHorizontal(page);
    await test.info().attach('portada-sin-imagenes', { body: await page.screenshot(), contentType: 'image/png' });
  });

  test('AC-MUE-18: las filas muestran a lo más 4 obras y los controles avanzan', async ({ page }) => {
    await page.goto('/');
    const fila = page.locator('[data-bh-fila]').first();
    const ancho = (await fila.boundingBox())!.width;
    const celda = (await fila.locator('li.bh-celda').first().boundingBox())!.width;
    expect(Math.round(ancho / celda)).toBeLessThanOrEqual(4);
    const anterior = page.getByRole('button', { name: 'Anterior en Nuevos y destacados' });
    const siguiente = page.getByRole('button', { name: 'Siguiente en Nuevos y destacados' });
    await expect(anterior).toHaveAttribute('aria-disabled', 'true');
    await siguiente.press('Enter');
    await expect.poll(() => fila.evaluate((f) => f.scrollLeft)).toBeGreaterThan(0);
    await expect(anterior).toHaveAttribute('aria-disabled', 'false');
    await sinDesplazamientoHorizontal(page);
  });

  test('AC-MUE-12: la primera visita a la portada seguida del catálogo no recibe rechazo del límite de visitante', async ({ page }) => {
    const estados: { ruta: string; estado: number }[] = [];
    page.on('response', (r) => estados.push({ ruta: new URL(r.url()).pathname, estado: r.status() }));
    for (const ruta of ['/', '/catalogo']) {
      await page.goto(ruta);
      // Se recorre la página para que también se pidan las portadas de carga diferida.
      for (let i = 0; i < 12; i++) {
        await page.mouse.wheel(0, 700);
        await page.waitForTimeout(150);
      }
      // AC-MUE-18: también se recorren en horizontal las filas de la portada.
      for (const fila of await page.locator('[data-bh-fila]').all()) {
        await fila.evaluate((f) => f.scrollTo({ left: f.scrollWidth }));
        await page.waitForTimeout(300);
      }
      await page.waitForLoadState('networkidle');
    }
    const portadas = estados.filter((e) => e.ruta.startsWith('/portadas/')).length;
    test.info().annotations.push({ type: 'solicitudes', description: `${estados.length} solicitudes en total, ${portadas} de portadas` });
    console.log(`[portada] primera visita y catálogo: ${estados.length} solicitudes, ${portadas} de portadas`);
    expect(estados.filter((e) => e.estado === 429)).toEqual([]);
    expect(portadas).toBeGreaterThan(0);
  });

  test('SEG-18 y WEB-24: la portada cuenta para el límite de un visitante, rechaza con la espera sugerida y vuelve al pasar', async ({ page, request }) => {
    test.setTimeout(180_000);
    const origen = origenNuevo();
    await page.context().setExtraHTTPHeaders(cabeceras(origen));
    let rechazada = 0;
    let espera = 0;
    // Las 60 primeras en tandas simultáneas: una tras otra, con el Inventario lento, tardarían más que la ventana de un minuto.
    for (let tanda = 0; tanda < 6; tanda++) {
      const respuestas = await Promise.all(Array.from({ length: 10 }, () => request.get('/', { headers: cabeceras(origen) })));
      expect(respuestas.map((r) => r.status())).toEqual(Array(10).fill(200));
    }
    const siguiente = await request.get('/', { headers: cabeceras(origen) });
    rechazada = siguiente.status() === 429 ? 61 : 0;
    espera = Number(siguiente.headers()['retry-after']);
    expect(rechazada, 'la solicitud 61 del mismo origen se rechaza').toBe(61);
    expect(espera).toBeGreaterThan(0);
    expect(espera).toBeLessThanOrEqual(60);

    const pantalla = await page.goto('/');
    expect(pantalla?.status()).toBe(429);
    // La pantalla en español con el motivo, la espera y el reintento (WEB-24), no el problema en JSON.
    await expect(page.getByRole('heading', { level: 1, name: 'Espera un momento' })).toBeVisible();
    await expect(page.getByRole('alert')).toContainText(/Vuelve a intentarlo en \d+ segundos?/);
    await expect(page.getByRole('link', { name: 'Reintentar' })).toBeVisible();
    await test.info().attach('portada-limite', { body: await page.screenshot(), contentType: 'image/png' });
    if (process.env.E2E_CAPTURAS) {
      await page.screenshot({ path: `${process.env.E2E_CAPTURAS}/limite.png` });
    }
    console.log(`[portada] límite en la solicitud ${rechazada}, espera ${espera} s`);

    await page.waitForTimeout((espera + 1) * 1000);
    expect((await page.goto('/'))?.status()).toBe(200);
    await expect(page.getByRole('heading', { level: 1, name: 'Cada libro abre otra puerta' })).toBeVisible();
  });
});

test.describe('Rendimiento de la portada con 200 obras y el Inventario lento', () => {
  test.skip(process.env.E2E_PORTADA_INVENTARIO_LENTO !== '1', 'Falta E2E_PORTADA_INVENTARIO_LENTO=1 (entorno/inventario-lento.mjs)');
  test.skip(({ browserName }) => browserName !== 'chromium', 'La simulación de red y procesador usa el protocolo de Chromium.');
  test.setTimeout(120_000);

  // El servidor se calienta antes (compilación en caliente, conexiones y primeras portadas), sin tocar la caché del navegador que se mide.
  test.beforeAll(async ({ playwright, baseURL }) => {
    const calentamiento = await playwright.request.newContext({ baseURL, ignoreHTTPSErrors: true, extraHTTPHeaders: cabeceras() });
    const html = await (await calentamiento.get('/')).text();
    for (const portada of [...html.matchAll(/src="(\/portadas\/[0-9a-f]{64})"/g)].slice(0, 13)) {
      await calentamiento.get(portada[1]);
    }
    await calentamiento.dispose();
  });

  // WEB-21 se mide en el percentil 75: varias visitas nuevas, cada una con su navegador sin caché.
  test('AC-MUE-12: la portada cumple en el percentil 75 las metas de LCP, CLS e INP en 4G simulada', async ({ browser, baseURL }) => {
    const medidas: Vitales[] = [];
    for (let visita = 1; visita <= 8; visita++) {
      const contexto = await browser.newContext({ baseURL, ignoreHTTPSErrors: true, locale: 'es-PE', viewport: test.info().project.use.viewport, extraHTTPHeaders: cabeceras() });
      const page = await contexto.newPage();
      await instrumentar(page);
      await simular4gYProcesadorLento(page);
      const v = await medir(page, '/');
      const espera = await page.evaluate(() => {
        const n = performance.getEntriesByType('navigation')[0] as PerformanceNavigationTiming;
        return Math.round(n.responseStart - n.requestStart);
      });
      // El Inventario no respondió a tiempo: las impresas quedan sin confirmar y la página lo dice.
      await expect(page.getByText('No podemos confirmar el stock de algunos títulos')).toBeVisible();
      await expect(page.getByRole('region', { name: 'Disponibles al instante' })).toBeVisible();
      console.log(`[portada] visita ${visita}: LCP ${Math.round(v.lcp)} ms, CLS ${v.cls.toFixed(3)}, INP ${Math.round(v.inp)} ms, espera del documento ${espera} ms`);
      expect(v.lcp).toBeGreaterThan(0);
      medidas.push(v);
      await contexto.close();
    }
    const p75 = (clave: keyof Vitales) => medidas.map((m) => m[clave]).sort((a, b) => a - b)[Math.ceil(medidas.length * 0.75) - 1];
    const resumen = `percentil 75 de ${medidas.length} visitas: LCP ${Math.round(p75('lcp'))} ms, CLS ${p75('cls').toFixed(3)}, INP ${Math.round(p75('inp'))} ms`;
    test.info().annotations.push({ type: 'vitales', description: resumen });
    console.log(`[portada] ${resumen}`);
    expect(p75('lcp'), 'LCP (ms)').toBeLessThanOrEqual(PRESUPUESTO.lcpMs);
    expect(p75('cls'), 'CLS').toBeLessThanOrEqual(PRESUPUESTO.cls);
    expect(p75('inp'), 'INP (ms)').toBeLessThanOrEqual(PRESUPUESTO.inpMs);
  });
});
