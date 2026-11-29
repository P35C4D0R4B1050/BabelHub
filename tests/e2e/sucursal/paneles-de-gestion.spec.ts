import { test, expect, type Page } from '@playwright/test';
import { clave, ingresarComoPersonal, sinViolacionesDeAccesibilidad, urlDeLaGestion, EDICION_IMPRESA_DEL_ZORRO } from '../pedidos/ayudas';

// Las pantallas de gestión de punta a punta (web-paneles-de-gestion T25) contra los dos servicios reales del entorno local: `entorno/preparar-entorno.sh`, `entorno/sembrar-datos.sh --limpiar`, el Inventario, la tienda y la gestión
// (`E2E_TLS=1 E2E_HOST=gestion entorno/arrancar-host.sh ecommerce`). Los recorridos van SIN guiones (AC-PNL-25); la accesibilidad automática y el ancho se revisan aparte, en 1280 y 375 px y en los dos temas. Datos ficticios.

test.describe.configure({ mode: 'serial' });

const ZORRO = 'El zorro y el cóndor del Ande';
const RIO = 'Cuentos del río Pampas';
const marca = Date.now().toString(36).slice(-6);
const NUEVA = { codigo: `piura-${marca}`, nombre: `Sucursal Piura ${marca} (prueba)` };

const ir = (page: Page, ruta: string) => page.goto(`${urlDeLaGestion}${ruta}`);

async function como(page: Page, rol: 'encargado' | 'logistica' | 'administrador', sucursal?: string) {
  await page.context().clearCookies();
  await ingresarComoPersonal(page, rol, sucursal);
}

async function sinDesplazamientoHorizontal(page: Page) {
  const sobra = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(sobra, `desplazamiento horizontal en ${page.url()}`).toBeLessThanOrEqual(0);
}

// Pide un traslado de un libro desde Lima a la sucursal del encargado, como lo hace una persona; devuelve su número (TR-0042).
async function pedirUnTraslado(page: Page, motivo: string) {
  await como(page, 'encargado', 'ayacucho');
  await ir(page, '/sucursal/ayacucho/traslados');
  await page.getByRole('link', { name: 'Nueva solicitud' }).click();
  await page.getByLabel('Buscar el libro por título o ISBN').fill('río Pampas');
  await page.getByRole('button', { name: 'Buscar' }).click();
  await page.getByRole('link', { name: `Elegir ${RIO}` }).click();
  await expect(page.getByLabel('Sucursal de origen').locator('option')).not.toContainText(['Ayacucho']);
  await page.getByLabel('Sucursal de origen').selectOption('lima');
  await page.getByLabel('Cantidad').fill('1');
  await page.getByLabel('Motivo').fill(motivo);
  await page.getByRole('button', { name: 'Enviar solicitud' }).click();
  const aviso = page.getByRole('status').filter({ hasText: 'Solicitud enviada' });
  await expect(aviso).toBeVisible();
  return (await aviso.innerText()).match(/TR-\d{4,}/)![0];
}

test.describe('Paneles de gestión sin guiones', () => {
  test.skip(!clave, 'Falta BABELHUB__Sembrador__Clave (entorno E2E local con el sembrador de sesiones)');
  test.use({ javaScriptEnabled: false });
  test.skip(({ isMobile }) => !!isMobile, 'El ancho de teléfono se revisa en el bloque de accesibilidad.');

  test('AC-PNL-01, AC-PNL-04, AC-PNL-08, AC-PNL-10, AC-PNL-11, AC-PNL-12: el encargado atiende su sucursal y ajusta con teclado', async ({ page }) => {
    await como(page, 'encargado', 'ayacucho');
    await ir(page, '/');
    await expect(page).toHaveURL(`${urlDeLaGestion}/sucursal/ayacucho`);
    await expect(page.getByRole('heading', { level: 1, name: /^Resumen · / })).toBeVisible();
    await expect(page.getByText('Stock físico')).toBeVisible();
    await expect(page.getByText('No disponible')).toHaveCount(0);

    await ir(page, '/sucursal/ayacucho/inventario');
    await page.getByLabel('Buscar por título, autor o ISBN').fill('zorro');
    await page.getByRole('button', { name: 'Buscar' }).click();
    await expect(page.getByRole('row').filter({ hasText: ZORRO })).toBeVisible();
    await expect(page.getByRole('row').filter({ hasText: RIO })).toHaveCount(0);
    await page.getByRole('link', { name: `Ajustar ${ZORRO}` }).click();

    // Solo con teclado: elegir el motivo, escribir la cantidad y la nota y enviar con Intro.
    await page.getByRole('radio', { name: 'Merma' }).focus();
    await page.keyboard.press('Space');
    await page.getByLabel(/Unidades a descontar/).focus();
    await page.keyboard.type('1');
    await page.keyboard.press('Tab');
    await page.keyboard.press('Tab');
    await expect(page.getByLabel('Nota (opcional)')).toBeFocused();
    await page.keyboard.type('Ejemplar mojado de prueba');
    await page.keyboard.press('Enter');
    const resultado = page.getByRole('status').filter({ hasText: 'Ajuste aplicado' });
    await expect(resultado).toBeVisible();
    const [, antes, despues] = (await resultado.innerText()).match(/(\d+) → (\d+)/)!;
    expect(Number(antes) - Number(despues)).toBe(1);

    await ir(page, `/sucursal/ayacucho/ajustes/nuevo?edicion=${EDICION_IMPRESA_DEL_ZORRO}`);
    await page.getByRole('radio', { name: 'Merma' }).check();
    await page.getByLabel(/Unidades a descontar/).fill('999');
    await page.getByRole('button', { name: 'Registrar ajuste' }).click();
    await expect(page.getByRole('alert')).toContainText('supera el stock vendible');
    await expect(page.getByLabel(/Unidades a descontar/)).toHaveValue('999');

    await page.getByRole('radio', { name: 'Corrección de conteo' }).check();
    await page.getByLabel(/Unidades a descontar/).fill('');
    await page.getByLabel(/Conteo físico real/).fill(despues);
    await page.getByRole('button', { name: 'Registrar ajuste' }).click();
    await expect(page.getByRole('alert')).toContainText('no hay nada que cambiar');
    await page.getByLabel(/Conteo físico real/).fill(antes);
    await page.getByRole('button', { name: 'Registrar ajuste' }).click();
    await expect(page.getByRole('status').filter({ hasText: `${despues} → ${antes}` })).toBeVisible();

    await page.getByRole('link', { name: 'Ver el historial' }).click();
    await page.getByRole('search').locator('summary', { hasText: 'Filtros' }).click();
    await page.getByLabel('Motivo').selectOption('merma');
    await page.getByRole('button', { name: 'Aplicar filtros' }).click();
    await expect(page.getByRole('link', { name: /^Motivo: .*\(quitar\)$/ })).toBeVisible();
    const fila = page.getByRole('row').filter({ hasText: ZORRO }).first();
    await expect(fila).toContainText('tú');
    await expect(fila).toContainText(`${antes} → ${despues}`);
    // La nota es solo de la administración central.
    await expect(page.getByText('Ejemplar mojado de prueba')).toHaveCount(0);

    await como(page, 'administrador');
    await ir(page, '/administracion/sucursales/ayacucho/inventario');
    await page.getByRole('link', { name: 'Ver ajustes' }).click();
    await expect(page.getByText('Ejemplar mojado de prueba').first()).toBeVisible();
  });

  test('AC-PNL-14 a AC-PNL-17, AC-PNL-19: un traslado se pide, se aprueba, lleva guía, se despacha y se recibe', async ({ page }) => {
    const numero = await pedirUnTraslado(page, 'Campaña escolar de prueba');
    const tarjeta = page.getByRole('article', { name: numero });
    await expect(tarjeta).toContainText('Solicitado');
    // El destino no puede aprobar su propia solicitud.
    await expect(tarjeta.getByRole('button', { name: /^Aprobar/ })).toHaveCount(0);

    await como(page, 'encargado', 'lima');
    await ir(page, '/sucursal/lima/traslados');
    await page.getByRole('button', { name: `Aprobar ${numero}` }).click();
    await expect(page.getByRole('status').filter({ hasText: `Traslado aprobado: ${numero}` })).toBeVisible();

    await como(page, 'logistica');
    await ir(page, '/logistica/traslados?estado=aprobado');
    const enLogistica = page.getByRole('article', { name: numero });
    await enLogistica.locator('summary', { hasText: 'Registrar guía' }).click();
    await enLogistica.getByLabel('Número de guía').fill(`OL-${marca}`);
    await enLogistica.getByRole('button', { name: /^Confirmar/ }).click();
    await expect(page.getByRole('status').filter({ hasText: 'Guía registrada' })).toBeVisible();
    await expect(page.getByRole('article', { name: numero })).toContainText(`OL-${marca}`);

    await como(page, 'encargado', 'lima');
    await ir(page, '/sucursal/lima/traslados');
    await page.getByRole('button', { name: `Despachar ${numero}` }).click();
    await expect(page.getByRole('status').filter({ hasText: 'Traslado despachado' })).toBeVisible();

    await como(page, 'encargado', 'ayacucho');
    await ir(page, '/sucursal/ayacucho/traslados');
    await page.getByRole('button', { name: `Recibir ${numero}` }).click();
    await expect(page.getByRole('status').filter({ hasText: 'Traslado recibido' })).toBeVisible();
    await expect(page.getByRole('article', { name: numero })).toContainText('Recibido');
  });

  test('AC-PNL-16: una acción sobre un traslado que otra persona canceló explica el estado actual', async ({ page, browser }) => {
    const numero = await pedirUnTraslado(page, 'Pedido que se cancela');
    await como(page, 'encargado', 'lima');
    await ir(page, '/sucursal/lima/traslados');
    await expect(page.getByRole('button', { name: `Aprobar ${numero}` })).toBeVisible();

    const otro = await browser.newContext({ javaScriptEnabled: false, ignoreHTTPSErrors: true, locale: 'es-PE' });
    const administracion = await otro.newPage();
    await ingresarComoPersonal(administracion, 'administrador');
    await ir(administracion, '/administracion/traslados?estado=solicitado');
    const tarjeta = administracion.getByRole('article', { name: numero });
    await tarjeta.locator('summary', { hasText: 'Cancelar traslado' }).click();
    const cancelacion = tarjeta.locator('details', { hasText: 'Cancelar traslado' });
    await cancelacion.getByLabel('Motivo').fill('Ya no hace falta');
    await cancelacion.getByRole('button', { name: /^Confirmar/ }).click();
    await expect(administracion.getByRole('status').filter({ hasText: 'Traslado cancelado' })).toBeVisible();
    await otro.close();

    await page.getByRole('button', { name: `Aprobar ${numero}` }).click();
    await expect(page.getByRole('alert')).toContainText('ya no está en el mismo estado');
    await expect(page.getByRole('article', { name: numero })).toContainText('Cancelado');
  });

  test('AC-PNL-20, AC-PNL-21, AC-PNL-22, AC-PNL-29: la administración gestiona sucursales, recepción y rutas', async ({ page }) => {
    await como(page, 'administrador');
    await ir(page, '/administracion/sucursales');
    await expect(page.getByRole('heading', { name: 'Total de la red' })).toBeVisible();
    await expect(page.getByRole('listitem').filter({ hasText: 'Sucursal Lima (prueba)' })).toContainText('Fuente de recepción');

    await page.getByRole('link', { name: 'Nueva sucursal' }).click();
    await page.getByLabel('Código').fill('lima');
    await page.getByLabel('Nombre').fill('Repetida');
    await page.getByLabel('Región', { exact: false }).fill('lima');
    await page.getByRole('button', { name: 'Registrar sucursal' }).click();
    await expect(page.getByRole('alert')).toContainText('Ya existe una sucursal');
    await expect(page.getByLabel('Nombre')).toHaveValue('Repetida');

    await page.getByLabel('Código').fill(NUEVA.codigo);
    await page.getByLabel('Nombre').fill(NUEVA.nombre);
    await page.getByLabel('Región', { exact: false }).fill('piura');
    await page.getByLabel(/Contacto de notificación/).fill('+51999000111');
    await page.getByRole('button', { name: 'Registrar sucursal' }).click();
    await expect(page.getByRole('status').filter({ hasText: 'Sucursal registrada' })).toBeVisible();
    // El contacto no sale en la lista ni en la dirección.
    await expect(page.getByText('+51999000111')).toHaveCount(0);
    expect(page.url()).not.toContain('999000111');

    await page.getByRole('link', { name: `Editar ${NUEVA.nombre}` }).click();
    await expect(page.getByLabel(/Contacto de notificación/)).toHaveValue('+51999000111');
    // La región es un departamento de la lista del Inventario: otra se rechaza sin perder lo escrito.
    await page.getByLabel('Región').fill('piura-norte');
    await page.getByRole('button', { name: 'Guardar cambios' }).click();
    await expect(page.getByRole('alert')).toContainText('Revisa los datos');
    await expect(page.getByLabel('Región')).toHaveValue('piura-norte');
    await page.getByLabel('Región').fill('cusco');
    await page.getByRole('button', { name: 'Guardar cambios' }).click();
    await expect(page.getByRole('status').filter({ hasText: 'Sucursal actualizada' })).toBeVisible();

    await page.getByRole('link', { name: 'Fuente de recepción' }).click();
    await page.getByRole('radio', { name: /^Sucursal Lima/ }).check();
    await page.getByRole('button', { name: 'Designar' }).click();
    await expect(page.getByRole('status').filter({ hasText: 'Fuente de recepción designada' })).toBeVisible();

    await ir(page, '/administracion/rutas');
    // El embudo de la lista tiene también «Origen» y «Destino»: los campos del plazo son los del formulario que lo guarda.
    const plazo = page.locator('form', { has: page.getByRole('button', { name: 'Guardar plazo' }) });
    for (const dias of ['2', '3']) {
      await plazo.getByLabel('Origen').selectOption('lima');
      await plazo.getByLabel('Destino').selectOption(NUEVA.codigo);
      await plazo.getByLabel('Plazo en días').fill(dias);
      await plazo.getByRole('button', { name: 'Guardar plazo' }).click();
      await expect(page.getByRole('status').filter({ hasText: 'Ruta guardada' })).toBeVisible();
      await expect(page.getByRole('row').filter({ hasText: NUEVA.nombre })).toContainText(`${dias} días`);
    }

    await plazo.getByLabel('Origen').selectOption('lima');
    await plazo.getByLabel('Destino').selectOption('lima');
    await plazo.getByLabel('Plazo en días').fill('1');
    await plazo.getByRole('button', { name: 'Guardar plazo' }).click();
    await expect(page.getByRole('alert')).toContainText('dos sucursales distintas');
  });

  test('AC-PNL-03: quien no puede ver una pantalla recibe «sin permiso» en la misma respuesta y sin datos', async ({ page }) => {
    const sinPermiso = async (ruta: string) => {
      const respuesta = await ir(page, ruta);
      expect([403, 404], ruta).toContain(respuesta?.status());
      await expect(page, ruta).toHaveURL(`${urlDeLaGestion}${ruta}`);
      await expect(page.getByText('No tienes acceso').first(), ruta).toBeVisible();
      await expect(page.getByText('Stock físico'), ruta).toHaveCount(0);
    };
    await como(page, 'encargado', 'cusco');
    for (const ruta of ['/sucursal/ayacucho', '/sucursal/ayacucho/inventario', '/sucursal/ayacucho/traslados', '/administracion/sucursales']) {
      await sinPermiso(ruta);
    }

    await como(page, 'logistica');
    for (const ruta of ['/sucursal/ayacucho/ajustes', '/administracion/rutas']) {
      await sinPermiso(ruta);
    }
  });
});

test.describe('Paneles de gestión: accesibilidad y ancho', () => {
  test.skip(!clave, 'Falta BABELHUB__Sembrador__Clave (entorno E2E local con el sembrador de sesiones)');
  test.skip(({ isMobile }) => !!isMobile, 'Los anchos se fijan aquí.');

  const pantallas: { rol: 'encargado' | 'logistica' | 'administrador'; sucursal?: string; rutas: string[] }[] = [
    {
      rol: 'encargado',
      sucursal: 'ayacucho',
      rutas: [
        '/sucursal/ayacucho',
        '/sucursal/ayacucho/inventario',
        '/sucursal/ayacucho/ajustes',
        `/sucursal/ayacucho/ajustes/nuevo?edicion=${EDICION_IMPRESA_DEL_ZORRO}`,
        '/sucursal/ayacucho/traslados',
        '/sucursal/ayacucho/traslados/nuevo?q=zorro',
        '/sucursal/ayacucho/traslados/nuevo?edicion=b0000000-0000-0000-0000-000000000021',
      ],
    },
    { rol: 'logistica', rutas: ['/logistica/traslados'] },
    {
      rol: 'administrador',
      rutas: [
        '/administracion/sucursales',
        '/administracion/sucursales/nueva',
        '/administracion/sucursales/editar?sucursal=lima',
        '/administracion/sucursales/recepcion',
        '/administracion/sucursales/ayacucho/inventario',
        '/administracion/sucursales/ayacucho/ajustes',
        '/administracion/traslados',
        '/administracion/traslados/nuevo?edicion=b0000000-0000-0000-0000-000000000021&destino=cusco',
        '/administracion/rutas',
      ],
    },
  ];

  for (const tema of ['babelhub', 'babelhub-dark']) {
    for (const ancho of [1280, 375]) {
      for (const grupo of pantallas) {
        test(`AC-PNL-25: ${grupo.rol}, tema ${tema}, ${ancho} px`, async ({ page }, info) => {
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
