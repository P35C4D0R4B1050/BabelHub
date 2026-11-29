import { readFileSync } from 'node:fs';
import { test, expect, type Page } from '@playwright/test';
import { aceptarLosTextosYPagar, agregarAlCarrito, BOLETA, clave, comprarUnLibroConRecojo, EDICION_IMPRESA_DEL_ZORRO, esperarElPedido, ingresarComoClienteNuevo, sinViolacionesDeAccesibilidad } from './ayudas';

// ecommerce-comprobantes T22: compra con boleta y con factura, el documento imprimible, el teclado, 375 px (proyecto `telefono`), accesibilidad, la verificación pública y los centinelas.
// Datos ficticios del entorno local. E2E_REGISTROS (rutas separadas por «;») son los registros de los hosts: no pueden llevar los datos del adquirente ni el código de verificación.

const FACTURA = { ruc: '20123456786', razon: 'Libreria Centinela Ficticia SAC', direccion: 'Av. Centinela Ficticia 456, Ayacucho' };
const LEYENDA = 'Documento de demostración, sin valor tributario';
const codigosVistos: string[] = [];

// Cada recorrido compra de punta a punta y pasa axe en varias pantallas: pide más que el plazo por omisión.
test.describe.configure({ mode: 'serial', timeout: 150_000 });

async function abrirElDocumento(page: Page, titulo: RegExp) {
  await esperarElPedido(page);
  await page.getByRole('link', { name: /^Ver el pedido/ }).first().click();
  const enlace = page.getByRole('link', { name: titulo });
  await expect(enlace).toBeVisible();
  // El enlace se alcanza y se abre con el teclado.
  await enlace.focus();
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(/\/comprobantes\/[0-9a-f-]{36}$/);
}

async function sinDesplazamientoHorizontal(page: Page) {
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth), 'la página no se desplaza en horizontal').toBeLessThanOrEqual(0);
}

test.describe('Comprobantes de demostración', () => {
  test.skip(!clave, 'Falta BABELHUB__Sembrador__Clave (entorno E2E local con el sembrador de sesiones)');

  test('AC-CPB-01, AC-CPB-11, AC-CPB-22, AC-CPB-24: la compra con boleta deja su documento imprimible, con QR y leyenda', async ({ page }, info) => {
    await ingresarComoClienteNuevo(page);
    await comprarUnLibroConRecojo(page);
    await abrirElDocumento(page, /^Boleta de venta B001-\d+$/);

    const documento = page.getByRole('article');
    await expect(documento.getByText(LEYENDA)).toHaveCount(2);
    await expect(documento).toContainText(BOLETA.nombre);
    await expect(documento).toContainText(BOLETA.dni);
    await expect(documento.getByRole('img', { name: /Código QR/ })).toBeVisible();
    // Sin referente no hay formularios: la sesión se cierra desde «Mi cuenta» (CPB-17).
    await expect(page.locator('form[method="post"]')).toHaveCount(0);
    await sinDesplazamientoHorizontal(page);
    await sinViolacionesDeAccesibilidad(page);
    await page.screenshot({ path: info.outputPath('boleta.png'), fullPage: true });
    // El tema oscuro del dispositivo conserva el contraste AA.
    await page.emulateMedia({ colorScheme: 'dark' });
    await sinViolacionesDeAccesibilidad(page);
    await page.screenshot({ path: info.outputPath('boleta-oscura.png'), fullPage: true });
    await page.emulateMedia({ colorScheme: 'light' });

    const cabeceras = (await page.reload())!.headers();
    expect(cabeceras['cache-control']).toContain('no-store');
    expect(cabeceras['referrer-policy']).toBe('no-referrer');
    expect(cabeceras['x-robots-tag']).toBe('noindex');

    // Al imprimir quedan el documento, el QR y la leyenda; se ocultan la navegación y las acciones.
    await page.emulateMedia({ media: 'print' });
    await expect(page.getByRole('button', { name: 'Imprimir' })).toBeHidden();
    await expect(page.getByRole('navigation', { name: 'Migas de pan' })).toBeHidden();
    await expect(documento.getByRole('img', { name: /Código QR/ })).toBeVisible();
    await expect(documento.getByText(LEYENDA).first()).toBeVisible();
    await page.screenshot({ path: info.outputPath('boleta-impresa.png'), fullPage: true });
    await page.emulateMedia({ media: 'screen' });

    const direccion = (await page.locator('[data-bh-direccion-de-verificacion]').innerText()).trim();
    expect(direccion).toMatch(/\/comprobante\/[0-9a-f]{32}$/);
    const ruta = new URL(direccion).pathname;
    codigosVistos.push(ruta.split('/').pop()!);

    // El titular ve el enlace al documento completo; un visitante, solo los datos públicos.
    await page.goto(ruta);
    await expect(page.getByRole('link', { name: 'Ver el comprobante completo' })).toBeVisible();
    await page.context().clearCookies();
    const publica = await page.goto(ruta);
    expect(publica?.status()).toBe(200);
    expect(publica!.headers()['referrer-policy']).toBe('no-referrer');
    await expect(page.getByText('Verificación de comprobante').first()).toBeVisible();
    await expect(page.getByText(BOLETA.dni)).toHaveCount(0);
    await expect(page.getByRole('link', { name: 'Ver el comprobante completo' })).toHaveCount(0);
    await sinDesplazamientoHorizontal(page);
    await sinViolacionesDeAccesibilidad(page);
    await page.screenshot({ path: info.outputPath('verificacion.png'), fullPage: true });

    const desconocido = await page.goto(`/comprobante/${'0'.repeat(32)}`);
    expect(desconocido?.status()).toBe(404);
    await expect(page.getByText('No encontramos ese comprobante')).toBeVisible();
  });

  test('AC-CPB-01, AC-CPB-02, AC-CPB-24: la factura se elige con el teclado, un RUC mal escrito se explica sin perder lo escrito y la compra la emite', async ({ page }, info) => {
    await ingresarComoClienteNuevo(page);
    await agregarAlCarrito(page, EDICION_IMPRESA_DEL_ZORRO, 1);
    await page.getByRole('button', { name: 'Continuar con la compra' }).click();
    await page.getByRole('button', { name: 'Elegir recojo' }).click();
    await expect(page.getByRole('heading', { name: 'Tus datos y aceptaciones' })).toBeVisible();

    const elegirFactura = async (ruc: string) => {
      await page.getByRole('radio', { name: 'Boleta' }).focus();
      await page.keyboard.press('ArrowRight');
      await expect(page.getByRole('radio', { name: 'Factura' })).toBeChecked();
      await expect(page.getByLabel('Número de documento')).toBeHidden();
      await page.getByLabel('RUC (11 dígitos)').fill(ruc);
      await page.getByLabel('Razón social').fill(FACTURA.razon);
      await page.getByLabel('Dirección fiscal').fill(FACTURA.direccion);
    };
    await elegirFactura('20123456780');
    await sinDesplazamientoHorizontal(page);
    await sinViolacionesDeAccesibilidad(page);
    for (const casilla of await page.getByRole('group', { name: 'Para continuar, acepta:' }).getByRole('checkbox').all()) {
      await casilla.check();
    }
    await page.getByRole('button', { name: /^Ir al pago/ }).click();
    await expect(page).toHaveURL(/\/checkout(\/pago)?$/);
    await expect(page.getByLabel('RUC (11 dígitos)')).toHaveValue('20123456780');
    await expect(page.getByLabel('Razón social')).toHaveValue(FACTURA.razon);
    await page.screenshot({ path: info.outputPath('factura-con-error.png'), fullPage: true });

    await aceptarLosTextosYPagar(page, async () => {
      await page.getByLabel('RUC (11 dígitos)').fill(FACTURA.ruc);
    });
    await abrirElDocumento(page, /^Factura F001-\d+$/);
    const documento = page.getByRole('article');
    for (const dato of [FACTURA.ruc, FACTURA.razon, FACTURA.direccion, LEYENDA]) {
      await expect(documento).toContainText(dato);
    }
    await sinDesplazamientoHorizontal(page);
    await sinViolacionesDeAccesibilidad(page);
    await page.screenshot({ path: info.outputPath('factura.png'), fullPage: true });
    codigosVistos.push((await page.locator('[data-bh-direccion-de-verificacion]').innerText()).trim().split('/').pop()!);
  });

  test('AC-CPB-17, AC-CPB-22: los registros de los servicios no llevan los datos del adquirente ni el código de verificación', async () => {
    const rutas = (process.env.E2E_REGISTROS ?? '').split(';').filter(Boolean);
    test.skip(rutas.length === 0, 'Falta E2E_REGISTROS (los archivos con la salida de los hosts)');

    const registros = rutas.map((ruta) => readFileSync(ruta, 'utf8')).join('\n');
    expect(registros.length, 'los registros tienen contenido').toBeGreaterThan(0);
    expect(codigosVistos.length).toBeGreaterThan(0);
    for (const centinela of [BOLETA.nombre, BOLETA.dni, FACTURA.ruc, FACTURA.razon, FACTURA.direccion, ...codigosVistos]) {
      expect(registros.includes(centinela), `los registros no llevan un centinela (${centinela.slice(0, 4)}…)`).toBe(false);
    }
  });
});
