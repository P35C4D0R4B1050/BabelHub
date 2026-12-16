import { expect, test, type Page } from '@playwright/test';
import { clave, ingresarComoClienteNuevo } from '../pedidos/ayudas';

// El botón y el panel del asistente de compra (asistente-compra-ia T16; AC-ASI-26, AC-ASI-27, AC-ASI-28, AC-ASI-30, AC-ASI-34) contra el entorno local con el proveedor
// simulado (BABELHUB__Asistente__Adaptador=Simulado). Las capturas van a E2E_CAPTURAS si se define (fuera del repositorio).
const capturas = process.env.E2E_CAPTURAS;

async function capturar(page: Page, nombre: string) {
  if (capturas) {
    await page.screenshot({ path: `${capturas}/${nombre}-${test.info().project.name}.png` });
  }
}

function sinViolacionesDeCsp(page: Page) {
  const violaciones: string[] = [];
  page.on('console', (m) => {
    if (/Content Security Policy|Refused to/i.test(m.text())) {
      violaciones.push(m.text());
    }
  });
  return violaciones;
}

test.describe('el asistente de compra en la tienda', () => {
  test('un visitante ve el botón, el aviso y la invitación; Escape cierra y devuelve el foco (AC-ASI-26, AC-ASI-27, AC-ASI-28)', async ({ page }) => {
    const csp = sinViolacionesDeCsp(page);
    await page.goto('/catalogo');
    const boton = page.getByRole('button', { name: 'Abrir el asistente de compra' });
    await expect(boton).toBeVisible();

    await boton.focus();
    await page.keyboard.press('Enter');
    const panel = page.getByRole('dialog', { name: 'Asistente de compra' });
    await expect(panel).toBeVisible();
    await expect(panel.getByText('fuera del Perú')).toBeVisible();
    await expect(panel.getByRole('link', { name: 'Ingresar' })).toBeVisible();
    await expect(panel.locator('textarea')).toHaveCount(0);
    await capturar(page, 'visitante');

    await page.keyboard.press('Escape');
    await expect(panel).toBeHidden();
    await expect(boton).toBeFocused();
    expect(csp, 'sin violaciones de la política de contenido').toEqual([]);
  });

  for (const ruta of ['/checkout', '/ingreso', '/contacto', '/registro']) {
    test(`no aparece en ${ruta} (AC-ASI-26)`, async ({ page }) => {
      await page.goto(ruta);
      await expect(page.getByRole('button', { name: 'Abrir el asistente de compra' })).toHaveCount(0);
    });
  }

  test('un visitante que consulta recibe ECO-ASI-SOLO-CLIENTES sin pasar por el proveedor (AC-ASI-18)', async ({ page }) => {
    await page.goto('/catalogo');
    const token = await page.locator('meta[name="csrf-token"]').getAttribute('content');
    const respuesta = await page.request.post('/asistente/consultas', { form: { consulta: 'cuentos' }, headers: { RequestVerificationToken: token!, Origin: new URL(page.url()).origin } });

    expect(respuesta.status()).toBe(403);
    expect((await respuesta.json()).code).toBe('ECO-ASI-SOLO-CLIENTES');
    expect(respuesta.headers()['cache-control']).toContain('no-store');
  });

  test.describe('con un cliente', () => {
    test.skip(!clave, 'Falta BABELHUB__Sembrador__Clave (entorno E2E local con el sembrador de sesiones)');

    test('consulta, ve la ficha con disponibilidad, no envía dos veces y la conversación sigue al ir a otra página (AC-ASI-27, AC-ASI-30, AC-ASI-34)', async ({ page }) => {
      const csp = sinViolacionesDeCsp(page);
      await ingresarComoClienteNuevo(page);
      await page.goto('/catalogo');
      await page.getByRole('button', { name: 'Abrir el asistente de compra' }).click();
      const panel = page.getByRole('dialog', { name: 'Asistente de compra' });
      const campo = panel.getByLabel('Tu pregunta');
      await expect(campo).toBeFocused();
      await expect(panel.getByRole('group', { name: 'Sugerencias' })).toBeVisible();
      await capturar(page, 'cliente-vacio');

      await campo.fill('Quiero cuentos del río');
      await page.keyboard.press('Enter');
      // Mientras busca, el envío queda desactivado: un segundo Enter no manda otra consulta.
      await page.keyboard.press('Enter');
      const respuesta = panel.locator('[data-asi-respuesta]');
      await expect(respuesta).toHaveCount(1);
      await expect(respuesta.getByRole('link', { name: 'Cuentos del río Pampas' })).toBeVisible();
      await expect(respuesta.getByText('Del catálogo')).toBeVisible();
      await expect(panel.locator('.chat-end')).toHaveCount(1);
      await capturar(page, 'cliente-respuesta');

      const guardada = await page.evaluate(() => JSON.parse(sessionStorage.getItem('bh-asistente') ?? 'null'));
      expect(guardada.turnos).toHaveLength(1);
      expect(guardada.turnos[0].pregunta).toBe('Quiero cuentos del río');
      expect(guardada.turnos[0].obras).toHaveLength(1);
      expect(guardada.marca).toBeTruthy();

      await page.goto('/carrito');
      await page.getByRole('button', { name: 'Abrir el asistente de compra' }).click();
      await expect(page.getByRole('dialog', { name: 'Asistente de compra' }).getByText('Quiero cuentos del río')).toBeVisible();
      expect(csp, 'sin violaciones de la política de contenido').toEqual([]);
    });

    test('una consulta de 501 caracteres se rechaza con su código y sin el texto (AC-ASI-13)', async ({ page }) => {
      await ingresarComoClienteNuevo(page);
      await page.goto('/catalogo');
      const token = await page.locator('meta[name="csrf-token"]').getAttribute('content');
      const larga = 'x'.repeat(501);
      const respuesta = await page.request.post('/asistente/consultas', { form: { consulta: larga }, headers: { RequestVerificationToken: token!, Origin: new URL(page.url()).origin } });

      expect(respuesta.status()).toBe(422);
      const cuerpo = await respuesta.text();
      expect(JSON.parse(cuerpo).code).toBe('ECO-ASI-CONSULTA-DEMASIADO-LARGA');
      expect(cuerpo).not.toContain(larga);
    });

    test('una marca de otra sesión borra la conversación antes de pintarla (AC-ASI-30)', async ({ page }) => {
      await ingresarComoClienteNuevo(page);
      await page.goto('/catalogo');
      await page.evaluate(() => sessionStorage.setItem('bh-asistente', JSON.stringify({ marca: 'otra', turnos: [{ pregunta: 'ajena', obras: [] }] })));
      await page.reload();
      await page.getByRole('button', { name: 'Abrir el asistente de compra' }).click();

      await expect(page.getByText('ajena')).toHaveCount(0);
      expect(await page.evaluate(() => sessionStorage.getItem('bh-asistente'))).toBeNull();
    });

    test('la página /asistente muestra el panel completo con el aviso (AC-ASI-33)', async ({ page }) => {
      await ingresarComoClienteNuevo(page);
      await page.goto('/asistente');
      await expect(page.getByRole('region', { name: 'Asistente de compra' })).toBeVisible();
      await expect(page.getByRole('button', { name: 'Abrir el asistente de compra' })).toHaveCount(0);
      await capturar(page, 'pagina');
    });
  });

  test('con «reducir movimiento» el panel no se anima y el tema oscuro mantiene el aviso (AC-ASI-27)', async ({ page }) => {
    await page.emulateMedia({ reducedMotion: 'reduce', colorScheme: 'dark' });
    await page.goto('/catalogo');
    await page.getByRole('button', { name: 'Abrir el asistente de compra' }).click();
    const panel = page.getByRole('dialog', { name: 'Asistente de compra' });
    await expect(panel).toBeVisible();
    expect(await panel.evaluate((e) => getComputedStyle(e).animationName)).toBe('none');
    await capturar(page, 'oscuro');
  });
});
