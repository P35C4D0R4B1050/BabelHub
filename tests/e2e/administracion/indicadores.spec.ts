import { readFileSync } from 'node:fs';
import { test, expect, type Page } from '@playwright/test';
import { clave, comprarUnLibroConRecojo, esperarElPedido, ingresarComoClienteNuevo, ingresarComoPersonal, sinViolacionesDeAccesibilidad, urlDeLaGestion } from '../pedidos/ayudas';

// Los indicadores de punta a punta (ecommerce-indicadores T14) contra los dos servicios reales del entorno local (el mismo de `sucursal/paneles-de-gestion.spec.ts`). Antes de los recorridos se compra un libro con recojo en Ayacucho, para que
// haya al menos una venta; las cifras se comparan por forma y no por valor, porque el entorno puede traer ventas de otras pruebas. Los recorridos de gestión van SIN guiones; la accesibilidad se revisa aparte, en 1280 y 375 px y en los dos temas.

test.describe.configure({ mode: 'serial' });

const GRUPOS = [
  { codigo: 'ventas', titulo: 'Ventas' },
  { codigo: 'pedidos', titulo: 'Pedidos por estado' },
  { codigo: 'titulos', titulo: 'Títulos más vendidos' },
  { codigo: 'stock', titulo: 'Stock' },
  { codigo: 'traslados', titulo: 'Traslados' },
  { codigo: 'reembolsos', titulo: 'Reembolsos' },
];

const ir = (page: Page, ruta: string) => page.goto(`${urlDeLaGestion}${ruta}`);

async function como(page: Page, rol: 'encargado' | 'administrador', sucursal?: string) {
  await page.context().clearCookies();
  await ingresarComoPersonal(page, rol, sucursal);
}

async function sinDesplazamientoHorizontal(page: Page) {
  const sobra = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(sobra, `desplazamiento horizontal en ${page.url()}`).toBeLessThanOrEqual(0);
}

// Descarga con el teclado desde el enlace del grupo y devuelve el archivo abierto como texto.
async function descargar(page: Page, grupo: { codigo: string; titulo: string }) {
  const enlace = page.getByRole('link', { name: `Descargar CSV de ${grupo.titulo}`, exact: true });
  await enlace.focus();
  await expect(enlace).toBeFocused();
  const [descarga] = await Promise.all([page.waitForEvent('download'), page.keyboard.press('Enter')]);
  return { nombre: descarga.suggestedFilename(), texto: readFileSync(await descarga.path(), 'utf8') };
}

function esUnArchivoDeCifras(archivo: { nombre: string; texto: string }, grupo: string, alcance: string) {
  expect(archivo.nombre).toMatch(new RegExp(`^indicadores-${grupo}-${alcance}-\\d{8}-\\d{8}\\.csv$`));
  expect(archivo.texto.charCodeAt(0), 'marca de orden de bytes').toBe(0xfeff);
  const lineas = archivo.texto.slice(1).split('\r\n');
  expect(lineas[0]).toMatch(/^"Periodo","\d{2}\/\d{2}\/\d{4} al \d{2}\/\d{2}\/\d{4}"$/);
  expect(lineas[1]).toMatch(/^"Alcance",".+"$/);
  expect(lineas[2]).toMatch(/^"Calculado",".+ \(hora de Lima\)"$/);
  // Cada celda es texto entre comillas o una cifra con punto decimal: nada que una hoja de cálculo lea como fórmula.
  for (const linea of lineas.slice(4).filter(Boolean)) {
    expect(linea).toMatch(/^("(?:[^"]|"")*"|-?\d+(\.\d+)?)?(,("(?:[^"]|"")*"|-?\d+(\.\d+)?)?)*$/);
    expect(linea).not.toMatch(/(^|,)"[=+\-@]/);
  }
}

test.describe('Indicadores sin guiones', () => {
  test.skip(!clave, 'Falta BABELHUB__Sembrador__Clave (entorno E2E local con el sembrador de sesiones)');
  test.skip(({ isMobile }) => !!isMobile, 'El ancho de teléfono se revisa en el bloque de accesibilidad.');

  test('prepara una venta con recojo en Ayacucho', async ({ page }) => {
    await ingresarComoClienteNuevo(page);
    await comprarUnLibroConRecojo(page);
    await esperarElPedido(page);
  });

  test.describe('gestión', () => {
    test.use({ javaScriptEnabled: false });

    test('AC-KPI-01, AC-KPI-14, AC-KPI-19: la administración filtra con teclado la red y una sucursal y descarga cada grupo', async ({ page }) => {
      await como(page, 'administrador');
      await ir(page, '/administracion');
      await ir(page, '/administracion/indicadores');
      await expect(page.getByRole('heading', { level: 1, name: 'Indicadores', exact: true })).toBeVisible();
      for (const grupo of GRUPOS) {
        await expect(page.getByRole('heading', { level: 2, name: grupo.titulo, exact: true })).toBeVisible();
      }
      await expect(page.getByText('no disponible')).toHaveCount(0);
      const ventas = page.getByRole('region', { name: 'Ventas' }).first();
      await expect(ventas.getByRole('row').filter({ hasText: 'Ayacucho' }).first()).toContainText(/S\/\s[\d\s]+,\d{2}/);

      for (const grupo of GRUPOS) {
        esUnArchivoDeCifras(await descargar(page, grupo), grupo.codigo, 'red');
        await expect(page).toHaveURL(`${urlDeLaGestion}/administracion/indicadores`);
      }

      await page.getByLabel('Periodo', { exact: true }).focus();
      await expect(page.getByLabel('Periodo', { exact: true })).toBeFocused();
      await page.getByLabel('Periodo', { exact: true }).selectOption('7');
      await page.keyboard.press('Tab');
      await expect(page.getByLabel('Alcance', { exact: true })).toBeFocused();
      await page.getByLabel('Alcance', { exact: true }).selectOption('ayacucho');
      await page.getByRole('button', { name: 'Ver', exact: true }).focus();
      await page.keyboard.press('Enter');
      await expect(page).toHaveURL(/periodo=7&sucursal=ayacucho$/);
      await expect(page.getByRole('heading', { level: 1, name: 'Indicadores · Sucursal Ayacucho (prueba)' })).toBeVisible();
      await expect(page.getByLabel('Periodo', { exact: true })).toHaveValue('7');

      const stock = await descargar(page, GRUPOS[3]);
      esUnArchivoDeCifras(stock, 'stock', 'ayacucho');
      expect(stock.texto).toContain('Ayacucho');
      expect(stock.texto).not.toContain('Sucursal Lima');
    });

    test('AC-KPI-01, AC-KPI-14: el encargado ve y descarga solo su sucursal, y la ajena no se muestra', async ({ page }) => {
      await como(page, 'encargado', 'ayacucho');
      await ir(page, '/sucursal/ayacucho');
      await page.getByRole('link', { name: 'Indicadores', exact: true }).first().click();
      await expect(page).toHaveURL(`${urlDeLaGestion}/sucursal/ayacucho/indicadores`);
      await expect(page.getByRole('heading', { level: 1, name: 'Indicadores · Sucursal Ayacucho (prueba)' })).toBeVisible();
      await expect(page.getByLabel('Alcance', { exact: true })).toHaveCount(0);
      await expect(page.getByText('Costo de envío')).toHaveCount(0);
      await expect(page.getByRole('main')).not.toContainText('Sucursal Lima');

      for (const grupo of GRUPOS) {
        const archivo = await descargar(page, grupo);
        esUnArchivoDeCifras(archivo, grupo.codigo, 'ayacucho');
        if (grupo.codigo === 'ventas' || grupo.codigo === 'stock') {
          expect(archivo.texto).not.toContain('Sucursal Lima');
        }
      }

      // La ruta ajena la niega el filtro de la web (403); otra sucursal en la consulta de la propia, la Aplicación (404).
      const ajenas: [string, number][] = [
        ['/sucursal/lima/indicadores', 403],
        ['/sucursal/lima/indicadores/descarga?grupo=ventas', 403],
        ['/administracion/indicadores', 403],
        ['/sucursal/ayacucho/indicadores?sucursal=lima', 404],
        ['/sucursal/ayacucho/indicadores/descarga?grupo=ventas&sucursal=lima', 404],
      ];
      for (const [ruta, estado] of ajenas) {
        const respuesta = await ir(page, ruta);
        expect(respuesta?.status(), ruta).toBe(estado);
        await expect(page.getByText('No tienes acceso').first(), ruta).toBeVisible();
        await expect(page.getByRole('heading', { level: 2, name: 'Ventas', exact: true }), ruta).toHaveCount(0);
      }
    });
  });
});

test.describe('Indicadores: accesibilidad y ancho', () => {
  test.skip(!clave, 'Falta BABELHUB__Sembrador__Clave (entorno E2E local con el sembrador de sesiones)');
  test.skip(({ isMobile }) => !!isMobile, 'Los anchos se fijan aquí.');

  const pantallas: { rol: 'encargado' | 'administrador'; sucursal?: string; rutas: string[] }[] = [
    { rol: 'encargado', sucursal: 'ayacucho', rutas: ['/sucursal/ayacucho/indicadores'] },
    { rol: 'administrador', rutas: ['/administracion/indicadores', '/administracion/indicadores?periodo=90&sucursal=lima'] },
  ];

  for (const tema of ['babelhub', 'babelhub-dark']) {
    for (const ancho of [1280, 375]) {
      for (const grupo of pantallas) {
        test(`AC-KPI-19: ${grupo.rol}, tema ${tema}, ${ancho} px`, async ({ page }, info) => {
          await page.setViewportSize({ width: ancho, height: 900 });
          await como(page, grupo.rol, grupo.sucursal);
          await page.context().addCookies([{ name: 'bh-tema', value: tema, url: urlDeLaGestion }]);
          for (const [i, ruta] of grupo.rutas.entries()) {
            const respuesta = await ir(page, ruta);
            expect(respuesta?.status(), ruta).toBe(200);
            await expect(page.locator('html')).toHaveAttribute('data-theme', tema);
            await expect(page.getByRole('heading', { level: 1 })).toHaveCount(1);
            await sinDesplazamientoHorizontal(page);
            await sinViolacionesDeAccesibilidad(page);
            await page.screenshot({ path: info.outputPath(`${grupo.rol}-${i}-${tema}-${ancho}.png`), fullPage: true });
          }
        });
      }
    }
  }
});
