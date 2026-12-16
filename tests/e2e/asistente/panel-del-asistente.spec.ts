import { expect, test, type Page } from '@playwright/test';
import { agregarAlCarrito, clave, EDICION_IMPRESA_DEL_ZORRO, ingresarComoClienteNuevo, sinViolacionesDeAccesibilidad } from '../pedidos/ayudas';

// El botón y el panel del asistente de compra (asistente-compra-ia T16; AC-ASI-26, AC-ASI-27, AC-ASI-28, AC-ASI-30, AC-ASI-34) contra el entorno local con el proveedor
// simulado (BABELHUB__Asistente__Adaptador=Simulado). Las capturas van a E2E_CAPTURAS si se define (fuera del repositorio).
const capturas = process.env.E2E_CAPTURAS;

async function capturar(page: Page, nombre: string) {
  if (capturas) {
    await page.screenshot({ path: `${capturas}/${nombre}-${test.info().project.name}.png` });
  }
}

// La obra sembrada «Cuentos del río Pampas» (`entorno/sembrar-datos.sh`).
const OBRA_DEL_RIO = 'a0000000-0000-0000-0000-000000000002';
const BOTON = 'Abrir el asistente de compra';
const PANEL = 'Asistente de compra';

// Lo que el botón flotante tapa sin remedio: enlaces, botones, campos y textos de precio (S/) de la página, sin contar el panel, que siguen debajo del botón aun
// después de llevarlos al centro de la pantalla. Un botón fijo siempre pasa por encima del contenido al desplazarse; lo que no se admite es que algo quede
// inalcanzable (al final de la página el pie deja libre esa franja).
async function tapadosPorElBoton(page: Page) {
  return page.evaluate(() => {
    const b = document.getElementById('asi-boton')!.getBoundingClientRect();
    const cruza = (r: DOMRect) => r.width > 0 && r.height > 0 && r.left < b.right && r.right > b.left && r.top < b.bottom && r.bottom > b.top;
    // Lo que no se ve (p. ej. el panel cerrado de los filtros) no cuenta.
    const fuera = (e: Element) => !e.closest('#asi-panel') && e.id !== 'asi-boton' && e.checkVisibility({ contentVisibilityAuto: true, opacityProperty: true, visibilityProperty: true });
    const sigueTapado = (e: Element, rects: () => DOMRect[]) => {
      e.scrollIntoView({ block: 'center', inline: 'center' });
      return rects().some((r) => cruza(r));
    };
    const controles = [...document.querySelectorAll('a, button, input, select, textarea, [role="button"]')]
      .filter((e) => fuera(e) && cruza(e.getBoundingClientRect()) && sigueTapado(e, () => [e.getBoundingClientRect()]))
      .map((e) => e.outerHTML.slice(0, 90));
    const precios: string[] = [];
    const recorrido = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    for (let n = recorrido.nextNode(); n; n = recorrido.nextNode()) {
      if (/S\/\s?\d/.test(n.textContent ?? '') && n.parentElement && fuera(n.parentElement)) {
        const rango = document.createRange();
        rango.selectNodeContents(n);
        if ([...rango.getClientRects()].some((r) => cruza(r)) && sigueTapado(n.parentElement, () => [...rango.getClientRects()])) {
          precios.push((n.textContent ?? '').trim());
        }
      }
    }
    return [...controles, ...precios];
  });
}

async function abrirElPanel(page: Page) {
  await page.getByRole('button', { name: BOTON }).click();
  const panel = page.getByRole('dialog', { name: PANEL });
  await expect(panel).toBeVisible();
  return panel;
}

async function preguntar(page: Page, panel: ReturnType<Page['getByRole']>, pregunta: string) {
  const respuestas = panel.locator('[data-asi-respuesta]');
  const antes = await respuestas.count();
  await panel.getByLabel('Tu pregunta').fill(pregunta);
  const solicitud = page.waitForRequest((r) => r.url().endsWith('/asistente/consultas') && r.method() === 'POST');
  await panel.getByRole('button', { name: 'Enviar' }).click();
  const enviada = await solicitud;
  await expect(respuestas).toHaveCount(antes + 1);
  return { respuesta: respuestas.nth(antes), cuerpo: new URLSearchParams(enviada.postData() ?? '') };
}

// Las violaciones de la política de contenido, por el evento `securitypolicyviolation` (directiva, elemento y muestra), en cada página que se abra.
// WebKit informa `style-src-attr` sin muestra sobre todo `<select>` nativo (los estilos internos del control; pasa igual en una página mínima con solo un
// `<select>` y la misma CSP): ese caso del motor queda fuera (progress/hallazgos.md). Cualquier otra violación, y cualquiera en Chromium, hace fallar la prueba.
async function sinViolacionesDeCsp(page: Page) {
  const violaciones: string[] = [];
  const esWebkit = test.info().project.name === 'webkit';
  await page.addInitScript(() => {
    document.addEventListener('securitypolicyviolation', (e) => {
      const elemento = e.target instanceof Element ? e.target.tagName : '';
      console.log(`bh-csp ${JSON.stringify({ directiva: e.violatedDirective, elemento, muestra: e.sample, origen: e.sourceFile, bloqueado: e.blockedURI })}`);
    });
  });
  page.on('console', (m) => {
    if (!m.text().startsWith('bh-csp ')) {
      return;
    }

    const v = JSON.parse(m.text().slice(7));
    const delMotor = esWebkit && v.directiva === 'style-src-attr' && v.elemento === 'SELECT' && !v.muestra;
    if (!delMotor) {
      violaciones.push(`${v.directiva} en <${v.elemento}> ${v.origen} ${v.bloqueado} ${v.muestra}`);
    }
  });
  return violaciones;
}

test.describe('el asistente de compra en la tienda', () => {
  test('un visitante ve el botón, el aviso y la invitación; Escape cierra y devuelve el foco (AC-ASI-26, AC-ASI-27, AC-ASI-28)', async ({ page }) => {
    const csp = await sinViolacionesDeCsp(page);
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

  test('la comprobación de la política de contenido detecta un estilo en línea (sensibilidad)', async ({ page }) => {
    const csp = await sinViolacionesDeCsp(page);
    await page.goto('/catalogo');
    await page.evaluate(() => {
      const caja = document.createElement('div');
      caja.innerHTML = '<p style="color: red">x</p>';
      document.body.appendChild(caja);
    });
    await expect.poll(() => csp.length).toBeGreaterThan(0);
  });

  for (const ruta of ['/checkout', '/checkout/pago', '/ingreso', '/contacto', '/registro']) {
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
      const csp = await sinViolacionesDeCsp(page);
      await ingresarComoClienteNuevo(page);
      await page.goto('/carrito');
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

      await page.goto('/cuenta');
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

    test('el botón está en el catálogo, la ficha, el carrito y la cuenta sin tapar un precio ni una acción (AC-ASI-26)', async ({ page }) => {
      await ingresarComoClienteNuevo(page);
      await agregarAlCarrito(page, EDICION_IMPRESA_DEL_ZORRO, 1);
      for (const ruta of ['/catalogo', `/catalogo/obras/${OBRA_DEL_RIO}`, '/carrito', '/cuenta']) {
        await page.goto(ruta);
        await expect(page.getByRole('button', { name: BOTON }), `el botón en ${ruta}`).toBeVisible();
        for (const abajo of [false, true]) {
          await page.evaluate((alFinal) => window.scrollTo(0, alFinal ? document.documentElement.scrollHeight : 0), abajo);
          expect(await tapadosPorElBoton(page), `nada queda debajo del botón en ${ruta} (${abajo ? 'al final' : 'al inicio'})`).toEqual([]);
        }
      }
    });

    test('la conversación sigue en la ficha y en /asistente, y la siguiente pregunta lleva la obra mostrada (AC-ASI-30, AC-ASI-27)', async ({ page }) => {
      await ingresarComoClienteNuevo(page);
      await page.goto('/catalogo');
      let panel = await abrirElPanel(page);
      await expect(panel.locator('#asi-log')).toHaveAttribute('aria-live', 'polite');
      const primera = await preguntar(page, panel, 'Quiero cuentos del río');
      await primera.respuesta.getByRole('link', { name: 'Cuentos del río Pampas' }).click();
      await expect(page).toHaveURL(new RegExp(`/catalogo/obras/${OBRA_DEL_RIO}`));

      panel = await abrirElPanel(page);
      await expect(panel.getByText('Quiero cuentos del río')).toBeVisible();
      const segunda = await preguntar(page, panel, '¿Algo parecido al primero?');
      expect(segunda.cuerpo.getAll('previas')).toEqual(['Quiero cuentos del río']);
      expect(segunda.cuerpo.getAll('obras')).toContain(OBRA_DEL_RIO);
      expect(segunda.cuerpo.get('marca')).toBeTruthy();

      await page.goto('/asistente');
      const pagina = page.getByRole('region', { name: PANEL });
      await expect(pagina.getByText('Quiero cuentos del río')).toBeVisible();
      await expect(pagina.getByText('¿Algo parecido al primero?')).toBeVisible();
      await capturar(page, 'pagina-con-conversacion');
    });

    test('cerrar la sesión borra la conversación de la pestaña (AC-ASI-30)', async ({ page }) => {
      await ingresarComoClienteNuevo(page);
      await page.goto('/catalogo');
      await preguntar(page, await abrirElPanel(page), 'Quiero cuentos del río');
      expect(await page.evaluate(() => sessionStorage.getItem('bh-asistente'))).not.toBeNull();

      await page.keyboard.press('Escape');
      // El mismo formulario de la cabecera (en el teléfono queda dentro del menú).
      const cierre = page.waitForResponse((r) => r.url().endsWith('/sesion/cerrar') && r.request().method() === 'POST');
      await page.locator('form[action="/sesion/cerrar"]').first().evaluate((f: HTMLFormElement) => f.requestSubmit());
      await cierre;
      await page.waitForURL(/\/ingreso/);
      await page.goto('/catalogo');
      expect(await page.evaluate(() => sessionStorage.getItem('bh-asistente'))).toBeNull();
      const panel = await abrirElPanel(page);
      await expect(panel.getByText('Quiero cuentos del río')).toHaveCount(0);
    });

    test('al cambiar de sesión en la misma pestaña la conversación anterior no se muestra (AC-ASI-30)', async ({ page }) => {
      await ingresarComoClienteNuevo(page);
      await page.goto('/catalogo');
      await preguntar(page, await abrirElPanel(page), 'Quiero cuentos del río');

      await ingresarComoClienteNuevo(page);
      await page.goto('/catalogo');
      const panel = await abrirElPanel(page);
      await expect(panel.getByText('Quiero cuentos del río')).toHaveCount(0);
      expect(await page.evaluate(() => sessionStorage.getItem('bh-asistente'))).toBeNull();
    });

    test('el marcado y el enlace del modelo se muestran como texto; los únicos enlaces son los de la tienda (AC-ASI-11)', async ({ page }) => {
      await ingresarComoClienteNuevo(page);
      await page.goto('/catalogo');
      const { respuesta } = await preguntar(page, await abrirElPanel(page), 'marcado de prueba');
      await expect(respuesta).toContainText('<b>Te sugiero</b>');
      await expect(respuesta.locator('b')).toHaveCount(0);
      const enlaces = await respuesta.locator('a').evaluateAll((as) => as.map((a) => a.getAttribute('href') ?? ''));
      expect(enlaces.length).toBeGreaterThan(0);
      for (const href of enlaces) {
        expect(href, 'solo pantallas de la tienda').toMatch(/^\/[a-z]/);
      }
      expect(enlaces, 'el enlace del modelo no se vuelve enlace').not.toContain('/promociones');
      await expect(respuesta).toContainText('<a href=/promociones>');
    });

    test('desde un origen que pide verificación, el panel enlaza a la página del asistente (AC-ASI-33)', async ({ page }) => {
      await ingresarComoClienteNuevo(page);
      await page.goto('/catalogo');
      // El servidor decide la exigencia por los rechazos del origen (cubierto en ConsultasAlAsistenteHttpTests); aquí se prueba cómo lo muestra el panel.
      await page.route('**/asistente/consultas', (ruta) =>
        ruta.fulfill({ status: 403, contentType: 'application/problem+json', body: JSON.stringify({ status: 403, code: 'ECO-VERIFICACION-REQUERIDA', traceId: 'e2e' }) }));
      const panel = await abrirElPanel(page);
      await panel.getByLabel('Tu pregunta').fill('Quiero cuentos del río');
      await panel.getByRole('button', { name: 'Enviar' }).click();

      await expect(panel.getByText('Confirma que eres una persona')).toBeVisible();
      await expect(panel.getByRole('link', { name: 'Ir a verificar' })).toHaveAttribute('href', '/asistente');
      await capturar(page, 'verificacion');
    });

    test('el panel abierto con una respuesta no tiene violaciones de accesibilidad en claro y en oscuro (AC-ASI-27)', async ({ page }) => {
      await ingresarComoClienteNuevo(page);
      for (const esquema of ['light', 'dark'] as const) {
        await page.emulateMedia({ colorScheme: esquema });
        await page.goto('/catalogo');
        await preguntar(page, await abrirElPanel(page), 'Quiero cuentos del río');
        await capturar(page, `respuesta-${esquema}`);
        await sinViolacionesDeAccesibilidad(page);
      }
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
