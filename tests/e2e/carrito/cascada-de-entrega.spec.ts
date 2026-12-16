import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test, expect, type Locator, type Page } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';
import { agregarAlCarrito, clave, conOrigenPropio, EDICION_IMPRESA_DEL_ZORRO, ingresarComoClienteNuevo } from '../pedidos/ayudas';

// La cascada región → provincia → distrito con código postal del checkout a domicilio (CAR-51 a CAR-53, AC-CAR-43, AC-CAR-45, AC-CAR-49, AC-CAR-51):
// cada lista se habilita al elegir la anterior, cambiar una vacía las siguientes, y el código postal se comporta según los códigos del distrito (uno, varios o ninguno).
// Necesita el entorno sembrado (`tests/e2e/entorno/`) y el sembrador de sesiones. Las capturas van a E2E_CAPTURAS si se define. Datos ficticios.
test.skip(!clave, 'Sin la clave del sembrador de sesiones no hay una cuenta con la que llegar al checkout.');

type Region = { codigo: string; nombre: string; provincias: { nombre: string; distritos: { nombre: string; codigos: string[] }[] }[] };
const catalogo = JSON.parse(readFileSync(join(process.cwd(), '..', '..', 'src', 'BabelHub.Ecommerce', 'BabelHub.Ecommerce.Infrastructure', 'Carrito', 'geografia-peru.json'), 'utf8')) as { regiones: Region[] };

function distritoCon(cuantos: (n: number) => boolean) {
  for (const r of catalogo.regiones) {
    for (const p of r.provincias) {
      for (const d of p.distritos) {
        if (cuantos(d.codigos.length)) {
          return { region: r.codigo, provincia: p.nombre, distrito: d.nombre, codigos: d.codigos };
        }
      }
    }
  }
  throw new Error('El catálogo no tiene un distrito así.');
}

async function llegarAlFormularioDeDomicilio(page: Page) {
  await conOrigenPropio(page);
  await ingresarComoClienteNuevo(page);
  await agregarAlCarrito(page, EDICION_IMPRESA_DEL_ZORRO, 1);
  await page.getByRole('button', { name: 'Continuar con la compra' }).click();
  await expect(page).toHaveURL(/\/checkout$/);
}

// htmx intercambia el fragmento de la lista siguiente al elegir: se espera a que termine (petición, intercambio y asentamiento) antes del siguiente paso, como haría una persona.
async function elegir(page: Page, lista: Locator, valor: string) {
  await lista.selectOption(valor);
  await expect(page.locator('.htmx-request, .htmx-swapping, .htmx-settling')).toHaveCount(0);
}

async function capturar(page: Page, nombre: string) {
  if (process.env.E2E_CAPTURAS) {
    await page.locator('form[action="/checkout/entrega"]').last().screenshot({ path: `${process.env.E2E_CAPTURAS}/${nombre}.png` });
  }
}

test.describe('Cascada de la dirección de entrega', () => {
  test('AC-CAR-43: cada lista se habilita al elegir la anterior y al cambiar una se vacían las siguientes', async ({ page }) => {
    await llegarAlFormularioDeDomicilio(page);
    const provincia = page.locator('#entrega-provincia');
    const distrito = page.locator('#entrega-distrito');

    await expect(provincia).toBeDisabled();
    await expect(distrito).toBeDisabled();

    await elegir(page, page.locator('#entrega-region'), 'ayacucho');
    await expect(provincia).toBeEnabled();
    await expect(distrito).toBeDisabled();
    await elegir(page, page.locator('#entrega-provincia'), 'Huamanga');
    await expect(distrito).toBeEnabled();
    await elegir(page, page.locator('#entrega-distrito'), 'Ayacucho');
    await expect(page.locator('#aviso-codigoPostal')).toBeVisible();

    // Cambiar la región vacía provincia, distrito y código postal.
    await elegir(page, page.locator('#entrega-region'), 'lima');
    await expect(provincia).toHaveValue('');
    await expect(distrito).toBeDisabled();
    await expect(distrito).toHaveValue('');
    await expect(page.locator('#entrega-codigoPostal')).toHaveCount(1);
    await expect(page.locator('#entrega-codigoPostal')).toHaveValue('');

    // Una región sin sucursal (Tumbes) también se puede elegir (CAR-55).
    await elegir(page, page.locator('#entrega-region'), 'tumbes');
    await expect(provincia).toBeEnabled();
    await capturar(page, 'cascada-region-sin-sucursal');
  });

  test('AC-CAR-45: con un código se rellena con aviso, con varios se ofrecen sin elegir ninguno y sin código queda vacío con aviso', async ({ page }) => {
    await llegarAlFormularioDeDomicilio(page);
    const casos = [
      { caso: 'uno', d: distritoCon((n) => n === 1), aviso: /puede estar desactualizado/ },
      { caso: 'varios', d: distritoCon((n) => n > 1), aviso: /Tu distrito tiene varios códigos postales: elige el de tu zona o escribe el correcto\./ },
      { caso: 'ninguno', d: distritoCon((n) => n === 0), aviso: /No tenemos un código postal para tu distrito/ },
    ];

    for (const { caso, d, aviso } of casos) {
      await elegir(page, page.locator('#entrega-region'), d.region);
      await elegir(page, page.locator('#entrega-provincia'), d.provincia);
      await elegir(page, page.locator('#entrega-distrito'), d.distrito);
      await expect(page.locator('#aviso-codigoPostal')).toHaveText(aviso);
      const codigo = page.locator('#entrega-codigoPostal');
      if (caso === 'uno') {
        await expect(codigo).toHaveValue(d.codigos[0]);
      } else {
        await expect(codigo).toHaveValue('');
      }
      if (caso === 'varios') {
        await expect(page.locator('#codigos-del-distrito option')).toHaveCount(d.codigos.length);
      }
      // Siempre editable.
      await codigo.fill('12345');
      await expect(codigo).toHaveValue('12345');
      await capturar(page, `cascada-codigo-${caso}`);
    }
  });

  test('AC-CAR-44, AC-CAR-52: sin completar la cascada o con un código inválido no se continúa y el error no repite el valor', async ({ page }) => {
    await llegarAlFormularioDeDomicilio(page);
    await page.getByLabel('Nombre completo').fill('Rosa Quispe Ficticia');
    await page.getByLabel('Celular de contacto').fill('987654321');
    await page.getByLabel('Dirección de entrega').fill('Jr. Ficticio 123');
    await elegir(page, page.locator('#entrega-region'), 'ayacucho');
    await elegir(page, page.locator('#entrega-provincia'), 'Huamanga');
    await elegir(page, page.locator('#entrega-distrito'), 'Ayacucho');
    await expect(page.locator('#aviso-codigoPostal')).toBeVisible();
    await page.locator('#entrega-codigoPostal').fill('0500A');
    await page.getByRole('button', { name: 'Elegir domicilio' }).click();

    await expect(page.locator('#error-codigoPostal')).toHaveText('Escribe un código postal de 5 dígitos.');
    await expect(page.locator('#entrega-codigoPostal')).toHaveValue('');
    // Lo ya elegido se conserva.
    await expect(page.locator('#entrega-region')).toHaveValue('ayacucho');
    await expect(page.locator('#entrega-provincia')).toHaveValue('Huamanga');
    await expect(page.locator('#entrega-distrito')).toHaveValue('Ayacucho');
    await capturar(page, 'cascada-error-codigo');
  });

  test('AC-CAR-50: la atribución se muestra y la cascada no tiene violaciones de accesibilidad AA en claro y oscuro', async ({ page }) => {
    await llegarAlFormularioDeDomicilio(page);
    await elegir(page, page.locator('#entrega-region'), 'ayacucho');
    await elegir(page, page.locator('#entrega-provincia'), 'Huamanga');
    await elegir(page, page.locator('#entrega-distrito'), 'Ayacucho');
    await expect(page.getByText('codigopostal.pe, MTC y GeoNames')).toBeVisible();

    for (const esquema of ['light', 'dark'] as const) {
      await page.emulateMedia({ colorScheme: esquema });
      const resultado = await new AxeBuilder({ page }).include('form[action="/checkout/entrega"]').withTags(['wcag2a', 'wcag2aa']).analyze();
      expect(resultado.violations.map((v) => `${v.id}: ${v.nodes.length}`), `axe en ${esquema}`).toEqual([]);
      await capturar(page, `cascada-${esquema}`);
    }
  });

  test('AC-CAR-43: la cascada se maneja con el teclado', async ({ page }) => {
    await llegarAlFormularioDeDomicilio(page);
    // Las listas se eligen escribiendo el nombre y confirmando con Tab (el cambio se envía al salir de la lista).
    await page.locator('#entrega-region').focus();
    await page.keyboard.type('Ayacucho');
    await page.keyboard.press('Tab');
    // La lista cambia desde la primera letra (con «A» llega la de Amazonas): se espera la de Ayacucho antes de teclear en ella.
    await expect(page.locator('#entrega-provincia option', { hasText: 'Huamanga' })).toHaveCount(1);
    await expect(page.locator('#entrega-provincia')).toBeEnabled();
    await expect(page.locator('.htmx-request, .htmx-swapping, .htmx-settling')).toHaveCount(0);
    await page.locator('#entrega-provincia').focus();
    await page.keyboard.type('Huamanga');
    await page.keyboard.press('Tab');
    await expect(page.locator('#entrega-distrito')).toBeEnabled();
    await expect(page.locator('#entrega-region')).toHaveValue('ayacucho');
    await expect(page.locator('#entrega-provincia')).toHaveValue('Huamanga');
  });
});
