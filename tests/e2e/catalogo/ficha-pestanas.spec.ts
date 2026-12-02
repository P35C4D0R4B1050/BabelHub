import { test, expect, devices, type Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';


// La ficha del libro con pestañas de formato (web-ficha-ampliada T08; AC-FIC-06 a AC-FIC-12): nombre accesible y leyenda de cada pestaña, axe AA en ambos temas, teclado, la compra sobre el pliegue y los
// detalles plegados. Usa las obras del sembrador local (`entorno/sembrar-datos.sh`): el zorro y el cóndor (impresa con stock y digital) y el manual de quechua (solo impresa, agotada).
// Se omite sin el entorno sembrado (E2E_FICHA_SEMBRADA=1), como los recorridos del catálogo: nunca se inventan datos.
const sembrada = process.env.E2E_FICHA_SEMBRADA === '1';
const ZORRO = '/catalogo/obras/a0000000-0000-0000-0000-000000000001';
const MANUAL = '/catalogo/obras/a0000000-0000-0000-0000-000000000003';
const ETIQUETAS = ['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa'];

// Cada prueba llega desde su propio origen (el tope por origen y hora cuenta las solicitudes de toda la corrida desde esta máquina); si el host local escucha en HTTP, también el esquema del borde.
const cabeceras = () => ({
  'X-Origen-Cliente': `${Math.random() < 0.5 ? '203.0.113' : '198.51.100'}.${1 + Math.floor(Math.random() * 253)}`,
  ...(process.env.E2E_FORWARDED_PROTO ? { 'X-Forwarded-Proto': process.env.E2E_FORWARDED_PROTO } : {}),
});

test.skip(!sembrada, 'Falta E2E_FICHA_SEMBRADA=1 (entorno E2E sembrado)');

const pestana = (page: Page, formato: 'impresa' | 'digital') => page.locator(`[data-bh-pestana="${formato}"]`);

// Un toque real en el centro de la pestaña (Playwright no deja tocar un elemento con aria-disabled, pero una persona sí).
async function tocar(page: Page, formato: 'impresa' | 'digital') {
  const caja = (await pestana(page, formato).boundingBox())!;
  await page.touchscreen.tap(caja.x + caja.width / 2, caja.y + caja.height / 2);
}

async function conTema(page: Page, tema: string) {
  const base = new URL('/', test.info().project.use.baseURL ?? process.env.E2E_BASE_URL).toString();
  await page.context().addCookies([{ name: 'bh-tema', value: tema, url: base }]);
}

test.describe('Ficha con pestañas de formato', () => {
  test.beforeEach(async ({ page }) => page.context().setExtraHTTPHeaders(cabeceras()));

  test('AC-FIC-07 y AC-FIC-08: cada pestaña dice su formato y su estado en su nombre accesible y el punto no lleva texto a la vista', async ({ page }) => {
    await page.goto(ZORRO);
    const formatos = page.getByRole('navigation', { name: 'Formato' });
    await expect(formatos.getByRole('link', { name: 'Libro físico, con stock' })).toHaveAttribute('aria-current', 'page');
    await expect(formatos.getByRole('link', { name: 'Libro digital, se ofrece' })).toHaveAttribute('href', '?edicion=digital');
    await expect(page.getByRole('link', { name: 'Impreso', exact: true })).toHaveCount(0);
    // El texto del estado solo se ve en la leyenda, y solo con el cursor, el foco o el toque.
    await expect(page.locator('.bh-leyenda').first()).toBeHidden();

    await page.goto(MANUAL);
    await expect(pestana(page, 'impresa')).toHaveAccessibleName('Libro físico, sin stock');
    await expect(pestana(page, 'digital')).toHaveAccessibleName('Libro digital, sin edición');
    await expect(pestana(page, 'digital')).toHaveAttribute('aria-disabled', 'true');
    await expect(pestana(page, 'digital')).not.toHaveAttribute('href');
  });

  test('AC-FIC-11: la leyenda sale con el cursor y el foco, se mantiene sobre ella, Escape la oculta y no tapa la pestaña vecina', async ({ page, isMobile }) => {
    test.skip(isMobile, 'El cursor y el teclado son de escritorio; el toque se prueba en su propio recorrido');
    await page.goto(ZORRO);
    const digital = pestana(page, 'digital');
    const leyendaDigital = digital.locator('xpath=..').locator('.bh-leyenda');

    await digital.hover();
    await expect(leyendaDigital).toBeVisible();
    await expect(leyendaDigital).toHaveText('Se ofrece');
    await leyendaDigital.hover(); // WCAG 1.4.13: se puede llevar el cursor sobre la leyenda sin que desaparezca
    await expect(leyendaDigital).toBeVisible();
    await page.mouse.move(5, 400);
    await expect(leyendaDigital).toBeHidden();

    await digital.focus();
    await expect(leyendaDigital).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(leyendaDigital).toBeHidden();
    await page.keyboard.press('Tab'); // al salir de la pestaña y volver, la leyenda se repone
    await expect(leyendaDigital).toBeHidden(); // quitar el foco la descarta (FIC-21)
    await digital.focus();
    await expect(leyendaDigital).toBeVisible();

    // La leyenda de una pestaña no tapa a su vecina: la caja de la leyenda no cubre el rótulo de la otra pestaña.
    const caja = await leyendaDigital.boundingBox();
    const vecina = await pestana(page, 'impresa').boundingBox();
    expect(caja && vecina && (caja.y >= vecina.y + vecina.height - 1 || caja.x >= vecina.x + vecina.width - 1)).toBeTruthy();

    // La pestaña actual y la desactivada se enfocan con el teclado y muestran su leyenda.
    await pestana(page, 'impresa').focus();
    await expect(page.locator('.bh-leyenda', { hasText: 'Con stock' })).toBeVisible();
    await page.goto(MANUAL);
    await pestana(page, 'digital').focus();
    await expect(page.locator('.bh-leyenda', { hasText: 'Sin edición' })).toBeVisible();
  });

  for (const tema of ['babelhub', 'babelhub-dark']) {
    test(`AC-FIC-07: los tres tonos del punto tienen contraste de al menos 3:1 y el rótulo de la pestaña no actual de 4,5:1 (${tema})`, async ({ page }) => {
      await conTema(page, tema);
      await page.goto(ZORRO);
      const medidas = await page.evaluate(() => {
        // El navegador puede devolver el color en oklch o color-mix: un lienzo lo normaliza a RGB.
        const lienzo = document.createElement('canvas').getContext('2d', { willReadFrequently: true })!;
        const rgb = (c: string) => { lienzo.clearRect(0, 0, 1, 1); lienzo.fillStyle = '#000'; lienzo.fillStyle = c; lienzo.fillRect(0, 0, 1, 1); return [...lienzo.getImageData(0, 0, 1, 1).data].slice(0, 3); };
        const lum = (c: number[]) => { const [r, g, b] = c.map((v) => { v /= 255; return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); }); return 0.2126 * r + 0.7152 * g + 0.0722 * b; };
        const cr = (a: string, b: string) => { const x = lum(rgb(a)), y = lum(rgb(b)); return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05); };
        const fondo = getComputedStyle(document.body).backgroundColor;
        const tonos: Record<string, number> = {};
        for (const tono of ['exito', 'error', 'aviso']) {
          const punto = document.createElement('span');
          punto.className = 'bh-punto bh-punto-' + tono;
          document.querySelector('.bh-pestanas')!.append(punto);
          tonos[tono] = cr(getComputedStyle(punto).backgroundColor, fondo);
          punto.remove();
        }
        const otra = document.querySelector('a.bh-pestana') as HTMLElement;
        return { tonos, rotulo: cr(getComputedStyle(otra).color, getComputedStyle(otra).backgroundColor) };
      });
      for (const [tono, valor] of Object.entries(medidas.tonos)) expect(valor, `punto ${tono}`).toBeGreaterThanOrEqual(3);
      expect(medidas.rotulo).toBeGreaterThanOrEqual(4.5);
    });
  }

  test('AC-FIC-10 y AC-FIC-12: la compra y la sinopsis quedan a la vista sin desplazar y los detalles van plegados', async ({ page }) => {
    await page.goto(ZORRO);
    const alto = page.viewportSize()!.height;
    for (const nombre of ['Agregar impreso al carrito']) {
      const caja = await page.getByRole('button', { name: nombre }).boundingBox();
      expect(caja && caja.y + caja.height <= alto, `${nombre} dentro de la primera pantalla (${alto}px)`).toBeTruthy();
    }
    await expect(page.getByLabel('Sucursal que atenderá tu pedido')).toBeVisible();
    await expect(page.getByRole('table')).toHaveCount(0);
    await expect(page.getByText('Disponible en 2 sucursales')).toBeVisible();

    const detalles = page.locator('details', { hasText: 'Detalles de la edición física' });
    await expect(detalles).not.toHaveAttribute('open');
    await detalles.getByText('Detalles de la edición física').click();
    await expect(detalles.getByText('Formato')).toBeVisible();
    await expect(detalles.getByText('9786123450014')).toBeVisible();

    await page.goto(ZORRO + '?edicion=digital');
    await expect(page.getByRole('button', { name: 'Comprar digital' })).toBeVisible();
    await expect(page.getByText('Disponible al instante en tu biblioteca')).toBeVisible();
    await expect(page.locator('details', { hasText: 'Detalles de la edición digital' })).not.toHaveAttribute('open');
  });

  test('AC-FIC-10: una impresa agotada muestra su aviso y el botón desactivado sin selector', async ({ page }) => {
    await page.goto(MANUAL);
    await expect(page.getByText('Impreso agotado en todas las sucursales.')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Agregar impreso al carrito' })).toBeDisabled();
    await expect(page.getByLabel('Sucursal que atenderá tu pedido')).toHaveCount(0);
  });

  for (const tema of ['babelhub', 'babelhub-dark']) {
    test(`AC-FIC-06 y AC-FIC-07: la ficha cumple axe AA (${tema}), con los detalles abiertos y sin desplazamiento horizontal`, async ({ page }) => {
      await conTema(page, tema);
      for (const ruta of [ZORRO, ZORRO + '?edicion=digital', MANUAL]) {
        await page.goto(ruta);
        await expect(page.locator('html')).toHaveAttribute('data-theme', tema);
        await page.locator('main details summary').first().click();
        const resultado = await new AxeBuilder({ page }).withTags(ETIQUETAS).analyze();
        expect(resultado.violations.map((v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(' | ')}`), `axe en ${ruta} (${tema})`).toEqual([]);
        const desborda = await page.evaluate(() => document.documentElement.scrollWidth > document.documentElement.clientWidth);
        expect(desborda, 'desplazamiento horizontal').toBe(false);
      }
    });
  }

  test('AC-FIC-07: con el teclado se llega a las dos pestañas y cada una muestra un indicador de foco', async ({ page, isMobile }, info) => {
    test.skip(isMobile, 'El teclado es de escritorio');
    test.skip(info.project.name === 'webkit', 'Safari no lleva el foco a los enlaces con Tab salvo que se active la opción del sistema (I03 de decisiones-de-implementacion.md)');
    await page.goto(ZORRO);
    const vistas: string[] = [];
    for (let i = 0; i < 12 && vistas.length < 2; i++) {
      await page.keyboard.press('Tab');
      const medida = await page.evaluate(() => {
        const e = document.activeElement as HTMLElement | null;
        const formato = e?.getAttribute('data-bh-pestana');
        if (!e || !formato) return null;
        const estilo = getComputedStyle(e);
        return { formato, anillo: estilo.outlineStyle !== 'none' && estilo.outlineWidth !== '0px' };
      });
      if (medida) {
        expect(medida.anillo, `foco visible en la pestaña ${medida.formato}`).toBe(true);
        vistas.push(medida.formato);
      }
    }
    expect(vistas).toEqual(['impresa', 'digital']);
  });

  test('AC-FIC-11: al tocar la pestaña actual aparece su leyenda y la otra pestaña lleva a su edición (toque real)', async ({ browser, baseURL }, info) => {
    test.skip(info.project.name !== 'webkit' && info.project.name !== 'telefono', 'El toque se prueba en el teléfono (Chromium) y en WebKit con dispositivo táctil');
    const dispositivo = info.project.name === 'webkit' ? devices['iPhone 13'] : devices['Pixel 5'];
    const contexto = await browser.newContext({ ...dispositivo, baseURL, ignoreHTTPSErrors: true, locale: 'es-PE', extraHTTPHeaders: cabeceras() });
    const page = await contexto.newPage();
    await page.goto(ZORRO);
    await tocar(page, 'impresa');
    await expect(page.locator('.bh-leyenda', { hasText: 'Con stock' })).toBeVisible();
    await page.goto(MANUAL);
    await tocar(page, 'digital');
    await expect(page.locator('.bh-leyenda', { hasText: 'Sin edición' })).toBeVisible();
    await page.goto(ZORRO);
    await tocar(page, 'digital');
    await expect(page).toHaveURL(/edicion=digital/);
    await expect(pestana(page, 'digital')).toHaveAttribute('aria-current', 'page');
    await contexto.close();
  });
});
