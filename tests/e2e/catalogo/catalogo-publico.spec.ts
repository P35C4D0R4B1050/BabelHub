import { test, expect } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { conOrigenPropio } from '../pedidos/ayudas';

// Recorrido del catálogo público (ecommerce-catalogo): búsqueda -> ficha con las dos ediciones -> agotado.
// Los datos salen del entorno local sembrado; si no se indican las obras de prueba, los recorridos que las
// necesitan se omiten en lugar de inventar datos (AGENTS.md §6: no se simula stock).
//   E2E_OBRA_DOS_EDICIONES   título de una obra con edición impresa (con stock en alguna sucursal) y digital
//   E2E_OBRA_IMPRESA_AGOTADA título de una obra con impresa agotada en toda la red y digital disponible
const obraDosEdiciones = process.env.E2E_OBRA_DOS_EDICIONES;
const obraAgotada = process.env.E2E_OBRA_IMPRESA_AGOTADA;

async function abrirFicha(page: import('@playwright/test').Page, titulo: string) {
  await page.goto('/catalogo');
  await page.getByLabel('Buscar por título').fill(titulo);
  await page.getByRole('button', { name: 'Buscar' }).click();
  await page.getByRole('link', { name: 'Ver ' + titulo, exact: true }).first().click();
  await expect(page.getByRole('heading', { level: 1, name: titulo })).toBeVisible();
}

test.describe('Catálogo público', () => {
  // Un origen por prueba: con uno solo, los tres navegadores de una corrida agotan el límite general.
  test.beforeEach(async ({ page }) => conOrigenPropio(page));

  test('AC-CAT-07: la ficha muestra las dos ediciones en pestañas, la disponibilidad por sucursal en el selector y «disponible al instante»', async ({ page }) => {
    test.skip(!obraDosEdiciones, 'Falta E2E_OBRA_DOS_EDICIONES');
    await abrirFicha(page, obraDosEdiciones!);

    // Pestañas de formato (FIC-10, FIC-15): el nombre accesible dice el formato y el estado; el punto no lleva texto a la vista.
    const formatos = page.getByRole('navigation', { name: 'Formato' });
    await expect(formatos.getByRole('link', { name: /^Libro físico, / })).toBeVisible();
    await expect(formatos.getByRole('link', { name: /^Libro digital, / })).toBeVisible();

    // Impresa: la disponibilidad por sucursal está en el selector (FIC-17); la tabla ya no existe.
    await expect(page.getByLabel('Sucursal que atenderá tu pedido')).toBeVisible();
    await expect(page.getByRole('table')).toHaveCount(0);

    // Digital: disponible al instante, sin consultar sucursales.
    await formatos.getByRole('link', { name: /^Libro digital, / }).click();
    await expect(page.getByText('Disponible al instante en tu biblioteca')).toBeVisible();
    await expect(page.getByLabel('Sucursal que atenderá tu pedido')).toHaveCount(0);
  });

  test('AC-CAT-17: una impresa agotada en la red se ve como agotada y ofrece la digital', async ({ page }) => {
    test.skip(!obraAgotada, 'Falta E2E_OBRA_IMPRESA_AGOTADA');
    await abrirFicha(page, obraAgotada!);

    await expect(page.getByText('Impreso agotado en todas las sucursales.')).toBeVisible();
    await expect(page.getByText('Puedes verlo en digital.')).toBeVisible();
    // La obra sigue a la venta: la ficha no se oculta ni se da por retirada.
    await expect(page.getByRole('navigation', { name: 'Formato' }).getByRole('link', { name: /^Libro digital, / })).toBeVisible();
  });

  test('filtro inválido: el filtro con un valor inválido avisa y no rompe la pantalla', async ({ page }) => {
    const respuesta = await page.goto('/catalogo?precioMin=abc');
    expect(respuesta?.status()).toBe(400);
    await expect(page.getByRole('heading', { level: 1, name: 'Catálogo' })).toBeVisible();
  });

  test('teclado: se puede buscar y llegar a un resultado sin ratón, con el foco visible', async ({ page }) => {
    await page.goto('/catalogo');
    await page.getByLabel('Buscar por título').focus();
    await page.keyboard.type('a');
    await page.keyboard.press('Enter');
    await page.waitForLoadState('networkidle');
    await page.keyboard.press('Tab');
    const enfocado = page.locator(':focus');
    await expect(enfocado).toBeVisible();
    const contorno = await enfocado.evaluate((el) => getComputedStyle(el).outlineStyle);
    expect(contorno).not.toBe('none');
  });

  for (const tema of ['babelhub', 'babelhub-dark'] as const) {
    test(`accesibilidad (${tema}): el catálogo no tiene violaciones de contraste ni de etiquetas`, async ({ page, baseURL }) => {
      // El tema va en su cookie antes de cargar: cambiándolo en la página ya cargada, axe medía los colores a mitad de la transición (contraste falso, a veces).
      await page.context().addCookies([{ name: 'bh-tema', value: tema, url: baseURL! }]);
      await page.goto('/catalogo');
      await expect(page.locator('html')).toHaveAttribute('data-theme', tema);
      const resultado = await new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21aa'])
        .analyze();
      expect(resultado.violations.map((v) => `${v.id}: ${v.nodes.length}`)).toEqual([]);
    });
  }

  test('teléfono: la página no tiene desplazamiento horizontal', async ({ page }) => {
    await page.setViewportSize({ width: 375, height: 812 });
    await page.goto('/catalogo');
    const ancho = await page.evaluate(() => ({ doc: document.documentElement.scrollWidth, vista: window.innerWidth }));
    expect(ancho.doc).toBeLessThanOrEqual(ancho.vista);
  });
});
