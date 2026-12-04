import { mkdirSync } from 'node:fs';
import { test, expect, type Page, type Request } from '@playwright/test';
import { clave, ingresarComoClienteNuevo, llegarAlPago, sinViolacionesDeAccesibilidad } from '../pedidos/ayudas';

// El pago con Mercado Pago (ecommerce-pagos T66; AC-PAG-47, AC-PAG-48, AC-PAG-01, PAG-55, PAG-56): la pantalla `/checkout/pago` con el Card Payment Brick, el formulario propio de Yape y la política de contenido (CSP) obligatoria.
// SIN credenciales reales y sin tocar la pasarela: el host de la tienda arranca con `BABELHUB__Pagos__Pasarela=mercadopago`, `BABELHUB__Pagos__Ambiente=pruebas` y credenciales INVENTADAS con la forma correcta (llave pública `APP_USR-` más un UUID y un
// Access Token `APP_USR-<dígitos>-<mmddhh>-<32 hex>-<dígitos>`, ver `entorno/mercadopago-falso.sh`); aquí se intercepta `https://sdk.mercadopago.com/js/v2` y se sirve un SDK falso mínimo: define `window.MercadoPago` con `bricks().create(...)`
// (llama `onReady` y, al pulsar su botón, `onSubmit` con un token inventado) y `yape({ otp, phoneNumber }).create()` (resuelve un token inventado). El cobro real no se completa (la pasarela falsa no existe): se verifica lo que el navegador
// envía y cómo responde la tienda. Se omite sin `E2E_PASARELA=mercadopago` (el entorno normal usa el simulador). Mismo entorno que `pagos/pago.spec.ts` (host por HTTPS, datos sembrados con `sembrar-datos.sh --limpiar` antes de cada corrida).

test.describe.configure({ mode: 'serial' });
test.setTimeout(150_000);

const conMercadoPago = process.env.E2E_PASARELA === 'mercadopago';

const URL_DEL_SDK = 'https://sdk.mercadopago.com/js/v2';
const TOKEN_DE_TARJETA = 'tkn_falso_' + '0123456789abcdef';
const TOKEN_DE_YAPE = 'yape_falso_' + '0123456789abcdef';
const OTP_DE_YAPE = '274915';
const CELULAR_DE_YAPE = '987654321';

// El SDK falso. Las variables `__mpFalla*` las pone cada prueba con `addInitScript` para simular un Brick que falla, un constructor que lanza o un código de Yape rechazado.
const SDK_FALSO = `
(function () {
  var estado = { creados: [], llave: null };
  window.__mpFalso = estado;
  window.MercadoPago = function (llave) {
    if (window.__mpFallaElConstructor) { throw new Error('sdk falso: constructor'); }
    estado.llave = llave;
    this.bricks = function () {
      return {
        create: function (tipo, id, configuracion) {
          estado.creados.push({ tipo: tipo, id: id, importe: configuracion.initialization && configuracion.initialization.amount });
          var contenedor = document.getElementById(id);
          var boton = document.createElement('button');
          boton.type = 'button';
          boton.id = 'mp-falso-pagar';
          boton.className = 'btn';
          boton.textContent = 'Pagar con la tarjeta (SDK falso)';
          boton.addEventListener('click', function () {
            configuracion.callbacks.onSubmit({ token: '${TOKEN_DE_TARJETA}', payment_method_id: 'visa', payer: { identification: { number: '12345678' } } });
          });
          contenedor.appendChild(boton);
          setTimeout(function () {
            if (window.__mpFallaElBrick) { configuracion.callbacks.onError({ type: 'critical', cause: 'sdk falso' }); } else { configuracion.callbacks.onReady(); }
          }, 0);
          return Promise.resolve({ unmount: function () {} });
        }
      };
    };
    this.yape = function (datos) {
      return {
        create: function () {
          if (window.registrarYapeFalso) { window.registrarYapeFalso(JSON.stringify(datos)); }
          return window.__mpFallaYape ? Promise.reject(new Error('sdk falso: código rechazado')) : Promise.resolve({ id: '${TOKEN_DE_YAPE}' });
        }
      };
    };
  };
})();
`;

type Violacion = { directiva: string; bloqueado: string; origen: string };

// Prepara el contexto de la página: el SDK falso en lugar del real (o su caída), el registro de violaciones de CSP del navegador y el de lo que recibe el SDK de Yape.
async function prepararElSdk(page: Page, modo: 'falso' | 'no-carga' = 'falso', banderas: string[] = []) {
  await page.route(URL_DEL_SDK, (ruta) =>
    modo === 'falso' ? ruta.fulfill({ status: 200, contentType: 'application/javascript; charset=utf-8', body: SDK_FALSO, headers: { 'Cache-Control': 'no-store' } }) : ruta.abort('failed'),
  );
  const recibidoPorYape: string[] = [];
  await page.exposeFunction('registrarYapeFalso', (datos: string) => recibidoPorYape.push(datos));
  await page.addInitScript((marcas: string[]) => {
    const violaciones: Array<{ directiva: string; bloqueado: string; origen: string }> = [];
    (window as unknown as { __violaciones: typeof violaciones }).__violaciones = violaciones;
    document.addEventListener('securitypolicyviolation', (e) => violaciones.push({ directiva: e.violatedDirective, bloqueado: e.blockedURI, origen: e.sourceFile }));
    for (const marca of marcas) {
      (window as unknown as Record<string, boolean>)[marca] = true;
    }
  }, banderas);
  return recibidoPorYape;
}

async function violacionesDeCsp(page: Page): Promise<Violacion[]> {
  return page.evaluate(() => (window as unknown as { __violaciones?: Violacion[] }).__violaciones ?? []);
}

function directivasDe(csp: string): Map<string, string[]> {
  const mapa = new Map<string, string[]>();
  for (const parte of csp.split(';').map((p) => p.trim()).filter(Boolean)) {
    const [nombre, ...fuentes] = parte.split(/\s+/);
    mapa.set(nombre, fuentes);
  }
  return mapa;
}

// Abre `/checkout/pago` con el checkout vivo y devuelve la respuesta del documento (sus cabeceras).
async function abrirElPago(page: Page) {
  const respuesta = await page.goto('/checkout/pago');
  expect(respuesta?.status(), 'la pantalla de pago responde').toBe(200);
  await expect(page.getByRole('heading', { level: 1, name: 'Pagar tu compra' })).toBeVisible();
  return respuesta!;
}

async function montarElPago(page: Page) {
  await ingresarComoClienteNuevo(page);
  await llegarAlPago(page);
  return abrirElPago(page);
}

// Envía el formulario por el camino real y devuelve la solicitud POST que llegó a la tienda y su respuesta.
async function enviarYCapturar(page: Page, accion: () => Promise<void>) {
  let solicitud: Request | undefined;
  page.on('request', (r) => {
    if (r.method() === 'POST' && new URL(r.url()).pathname === '/checkout/pago') {
      solicitud = r;
    }
  });
  const respuestaDelPost = page.waitForResponse((r) => r.request().method() === 'POST' && new URL(r.url()).pathname === '/checkout/pago', { timeout: 60_000 });
  await accion();
  const respuesta = await respuestaDelPost;
  expect(solicitud, 'se envió un POST a /checkout/pago').toBeDefined();
  return { solicitud: solicitud!, respuesta };
}

const CAMPOS_DEL_FORMULARIO = ['__RequestVerificationToken', 'claveDeIntento', 'celular', 'documento', 'medio', 'metodoDePago', 'pedidoId', 'tokenDelMedio'].sort();

function camposDelCuerpo(solicitud: Request) {
  const cuerpo = solicitud.postData() ?? '';
  return { cuerpo, campos: Object.fromEntries(new URLSearchParams(cuerpo)) as Record<string, string> };
}

// Lo que la tienda hace tras un cobro que no se completa. Con credenciales inventadas la pasarela no puede comprobar la cuenta (responde 401): el adaptador cierra el cobro con el ambiente «pruebas» y la tienda lleva a «Estado de tu pago» con
// «No se pudo completar el pago… No se te cobró nada» y la salida de volver a pagar. NUNCA muestra un error de servidor, una traza, el token ni las credenciales.
async function laTiendaRespondeSinFiltrarNada(page: Page, respuesta: { status(): number; headers(): Record<string, string> }, ...secretos: string[]) {
  expect(respuesta.status(), 'el POST al cobro termina en una redirección 303, no en un error de servidor').toBe(303);
  expect(respuesta.headers()['location']).toMatch(/^\/checkout\/pago\/estado\?pedidoId=[0-9a-f-]{36}$/);
  await expect(page).toHaveURL(/\/checkout\/pago\/estado\?pedidoId=/);
  await expect(page.getByRole('heading', { level: 1, name: 'Estado de tu pago' })).toBeVisible();
  const aviso = page.getByRole('alert').filter({ hasText: 'No se pudo completar el pago' });
  await expect(aviso).toBeVisible();
  await expect(aviso).toContainText('No se te cobró nada');
  await expect(page.getByRole('link', { name: 'Pagar', exact: true })).toBeVisible();
  const texto = await page.content();
  for (const secreto of [...secretos, 'APP_USR-', 'Exception', 'StackTrace', 'at BabelHub.']) {
    expect(texto, `la página no contiene «${secreto}»`).not.toContain(secreto);
  }
  await sinViolacionesDeAccesibilidad(page);
}

test.describe('Pago con Mercado Pago (SDK falso, sin credenciales reales)', () => {
  test.skip(!clave, 'Falta BABELHUB__Sembrador__Clave (entorno E2E local con el sembrador de sesiones)');
  test.skip(!conMercadoPago, 'Falta E2E_PASARELA=mercadopago: el host debe arrancar con Pagos:Pasarela=mercadopago y credenciales falsas (entorno/mercadopago-falso.sh)');

  test('la pantalla carga con la CSP obligatoria sin violaciones, sin unsafe-inline ni unsafe-eval en scripts, monta el Brick y no abre nada fuera de /checkout/pago (AC-PAG-47)', async ({ page }) => {
    await prepararElSdk(page);
    const respuesta = await montarElPago(page);

    // ---- Cabeceras de la ruta ----
    const csp = respuesta.headers()['content-security-policy'];
    expect(csp, 'la respuesta lleva Content-Security-Policy (no «Report-Only»)').toBeTruthy();
    const directivas = directivasDe(csp);
    const scripts = directivas.get('script-src') ?? [];
    expect(scripts).toContain("'self'");
    expect(scripts.some((f) => f.startsWith("'nonce-"))).toBe(true);
    expect(scripts).toContain('https://sdk.mercadopago.com');
    expect(scripts, 'script-src sin unsafe-inline').not.toContain("'unsafe-inline'");
    expect(scripts, 'script-src sin unsafe-eval').not.toContain("'unsafe-eval'");
    expect(scripts, 'script-src sin unsafe-hashes ni strict-dynamic abierto').not.toContain("'unsafe-hashes'");
    // Estilos en línea solo aquí (el Brick los emite y no admiten nonce, decisión del 2026-12-02).
    expect(directivas.get('style-src')).toContain("'unsafe-inline'");
    // Orígenes exactos: ningún comodín ni esquema suelto en ninguna directiva.
    for (const [nombre, fuentes] of directivas) {
      for (const fuente of fuentes) {
        expect(fuente.includes('*'), `${nombre}: «${fuente}» sin comodines`).toBe(false);
        expect(['https:', 'http:', 'ws:', 'wss:'], `${nombre}: «${fuente}» no es un esquema suelto`).not.toContain(fuente);
      }
    }
    // Las directivas restringidas (PAG-55): existen y no se abren más allá de lo necesario.
    expect(directivas.get('form-action'), 'form-action solo al propio origen (el formulario oculto se envía a la tienda)').toEqual(["'self'"]);
    expect(directivas.get('frame-ancestors')).toEqual(["'none'"]);
    expect(directivas.get('object-src')).toEqual(["'none'"]);
    expect(directivas.get('base-uri'), 'base-uri restringido').toEqual(["'none'"]);
    const conexiones = directivas.get('connect-src') ?? [];
    expect(conexiones).toContain("'self'");
    expect(conexiones.every((f) => f === "'self'" || /^https:\/\/[a-z0-9.-]+$/.test(f))).toBe(true);
    expect(directivas.get('frame-src')).toEqual(['https://secure-fields.mercadopago.com']);
    expect(respuesta.headers()['referrer-policy'], 'Referrer-Policy restrictiva').toMatch(/^(no-referrer|same-origin|strict-origin|strict-origin-when-cross-origin|origin|origin-when-cross-origin)$/);
    expect(respuesta.headers()['cache-control']).toContain('no-store');

    // ---- El Brick se monta y el navegador no objeta nada propio ----
    const estado = await page.evaluate(() => (window as unknown as { __mpFalso: { llave: string; creados: Array<{ tipo: string; id: string; importe: number }> } }).__mpFalso);
    const sdk = page.locator(`script[src="${URL_DEL_SDK}"]`);
    await expect(sdk).toHaveCount(1);
    await expect(page.locator('#bh-brick-tarjeta button#mp-falso-pagar'), 'el Brick (falso) se montó en su contenedor').toBeVisible();
    expect(estado.creados).toHaveLength(1);
    expect(estado.creados[0]).toMatchObject({ tipo: 'cardPayment', id: 'bh-brick-tarjeta' });
    expect(estado.llave, 'la llave pública llega al SDK por data-*').toBe(await page.locator('#bh-pago-mp').getAttribute('data-llave-publica'));
    expect(estado.llave).toMatch(/^APP_USR-[0-9a-f-]{36}$/);
    const total = Number(await page.locator('#bh-pago-mp').getAttribute('data-total'));
    expect(estado.creados[0].importe, 'el importe del Brick es el total de la pantalla').toBe(total);
    await expect(page.getByText(/^Total a pagar:/)).toContainText(total.toFixed(2).replace('.', ','));
    await expect(page.locator('#bh-mp-error')).toBeHidden();
    await expect(page.locator('[data-bh-sdk-no-disponible]')).toBeHidden();
    await expect(page.locator('[data-bh-mp-cargando]'), 'el aviso de carga se oculta cuando el Brick está listo').toBeHidden();
    await expect(page.locator('[data-bh-mp-procesando]')).toBeHidden();
    await expect(page.getByText('Los datos de tu tarjeta los recibe directamente Mercado Pago. BabelHub nunca los ve ni los guarda.')).toBeVisible();
    expect(await violacionesDeCsp(page), 'ninguna violación de CSP propia').toEqual([]);

    // Ningún script en línea sin nonce: todos los <script> son externos o llevan el nonce de la respuesta.
    const enLineaSinNonce = await page.evaluate(() => [...document.scripts].filter((s) => !s.src && !s.nonce && !s.getAttribute('nonce')).map((s) => s.textContent?.slice(0, 60)));
    expect(enLineaSinNonce).toEqual([]);

    // ---- Accesibilidad AA en los dos temas con el Brick montado ----
    await sinViolacionesDeAccesibilidad(page);
    await page.context().addCookies([{ name: 'bh-tema', value: 'babelhub-dark', url: new URL('/', page.url()).toString() }]);
    await page.reload();
    await expect(page.locator('html')).toHaveAttribute('data-theme', 'babelhub-dark');
    await expect(page.locator('#bh-brick-tarjeta button#mp-falso-pagar')).toBeVisible();
    await sinViolacionesDeAccesibilidad(page);
    expect(await violacionesDeCsp(page)).toEqual([]);
    await page.context().clearCookies({ name: 'bh-tema' });

    // ---- El script de la pasarela no se carga en ninguna otra ruta, ni la CSP lo abre ----
    for (const ruta of ['/', '/catalogo', '/carrito', '/checkout']) {
      const otra = await page.goto(ruta);
      const cspDeOtra = otra?.headers()['content-security-policy'] ?? '';
      expect(cspDeOtra, `${ruta}: la CSP no abre orígenes de Mercado Pago`).not.toMatch(/mercadopago|mercadolibre|mlstatic/);
      expect(cspDeOtra, `${ruta}: sin unsafe-inline en estilos`).not.toContain("'unsafe-inline'");
      await expect(page.locator('script[src*="mercadopago"]'), `${ruta}: sin el script de la pasarela`).toHaveCount(0);
    }
  });

  test('el formulario de Yape no lleva «name» en el celular ni en el código, usa autocomplete=off y el cuerpo del POST no contiene el OTP (AC-PAG-48, PAG-56)', async ({ page }) => {
    const recibidoPorYape = await prepararElSdk(page);
    await montarElPago(page);

    // La entrada del medio es visualmente oculta: se elige con un clic en su etiqueta, como lo haría una persona.
    await page.getByRole('radiogroup', { name: 'Medio de pago' }).locator('label', { hasText: /Yape/i }).click();
    await expect(page.locator('#bh-panel-yape')).toBeVisible();
    await expect(page.locator('#bh-panel-tarjeta')).toBeHidden();
    const celular = page.getByLabel('Celular con el que usas Yape');
    const otp = page.getByLabel('Código de aprobación de Yape');
    for (const campo of [celular, otp]) {
      await expect(campo).not.toHaveAttribute('name', /.*/);
      await expect(campo).toHaveAttribute('autocomplete', 'off');
      await expect(campo).toHaveAttribute('inputmode', 'numeric');
    }
    // Ningún campo del documento fuera del formulario oculto lleva «name», salvo los radios de la interfaz (que no se envían).
    const conNombre = await page.evaluate(() => [...document.querySelectorAll('input[name], textarea[name], select[name]')].filter((e) => !e.closest('#formulario-de-pago')).map((e) => (e as HTMLInputElement).name));
    expect(conNombre.filter((n) => n !== 'bh-medio-ui' && n !== '__RequestVerificationToken')).toEqual([]);

    // Validación por forma, sin salir del navegador: un celular o un código mal formados no llaman al SDK ni al servidor.
    await page.getByRole('button', { name: /^Pagar con Yape/ }).click();
    await expect(page.locator('#bh-mp-error')).toHaveText('Escribe tu celular de Yape con nueve dígitos.');
    await expect(celular).toBeFocused();
    await celular.fill(CELULAR_DE_YAPE);
    await page.getByRole('button', { name: /^Pagar con Yape/ }).click();
    await expect(page.locator('#bh-mp-error')).toHaveText('Escribe el código de seis dígitos de tu app de Yape.');
    await expect(otp).toBeFocused();
    expect(recibidoPorYape).toEqual([]);

    // El código se escribe y NO queda en ningún almacenamiento, en la dirección ni en las cookies.
    await otp.fill(OTP_DE_YAPE);
    const rastros = await page.evaluate(() => JSON.stringify({ local: { ...localStorage }, sesion: { ...sessionStorage }, cookies: document.cookie, direccion: location.href, titulo: document.title }));
    expect(rastros).not.toContain(OTP_DE_YAPE);

    const { solicitud, respuesta } = await enviarYCapturar(page, () => page.getByRole('button', { name: /^Pagar con Yape/ }).click());

    // Al SDK sí llegan el celular y el código (así obtiene el token de un solo uso)...
    expect(recibidoPorYape.map((d) => JSON.parse(d))).toEqual([{ otp: OTP_DE_YAPE, phoneNumber: CELULAR_DE_YAPE }]);
    // ... y a BabelHub solo el token y el celular, con la protección contra falsificación.
    const { cuerpo, campos } = camposDelCuerpo(solicitud);
    expect(Object.keys(campos).sort()).toEqual(CAMPOS_DEL_FORMULARIO);
    expect(campos.medio).toBe('yape');
    expect(campos.tokenDelMedio).toBe(TOKEN_DE_YAPE);
    expect(campos.celular).toBe(CELULAR_DE_YAPE);
    expect(campos.documento).toBe('');
    expect(campos.metodoDePago).toBe('yape');
    expect(campos.__RequestVerificationToken.length, 'viaja la protección contra falsificación').toBeGreaterThan(20);
    expect(campos.pedidoId).toMatch(/^[0-9a-f-]{36}$/);
    expect(campos.claveDeIntento.length).toBeGreaterThan(0);
    const sinElToken = Object.entries(campos).filter(([nombre]) => nombre !== '__RequestVerificationToken').map(([, valor]) => valor).join('|');
    expect(sinElToken, 'el cuerpo no contiene el OTP').not.toContain(OTP_DE_YAPE);
    expect(cuerpo).not.toContain('otp');
    expect(solicitud.url(), 'ni la dirección').not.toContain(OTP_DE_YAPE);
    expect(JSON.stringify(await solicitud.allHeaders()), 'ni las cabeceras').not.toContain(OTP_DE_YAPE);

    await laTiendaRespondeSinFiltrarNada(page, respuesta, TOKEN_DE_YAPE, OTP_DE_YAPE);
    expect(page.url(), 'la dirección final no repite el token ni el código').not.toMatch(new RegExp(`${TOKEN_DE_YAPE}|${OTP_DE_YAPE}`));
  });

  test('un código de Yape rechazado muestra un mensaje con el foco, vacía el campo y deja reintentar sin enviar nada a la tienda (PAG-56)', async ({ page }) => {
    const recibidoPorYape = await prepararElSdk(page, 'falso', ['__mpFallaYape']);
    await montarElPago(page);
    const envios: string[] = [];
    page.on('request', (r) => r.method() === 'POST' && envios.push(r.url()));

    await page.getByRole('radiogroup', { name: 'Medio de pago' }).locator('label', { hasText: /Yape/i }).click();
    await page.getByLabel('Celular con el que usas Yape').fill(CELULAR_DE_YAPE);
    const otp = page.getByLabel('Código de aprobación de Yape');
    await otp.fill(OTP_DE_YAPE);
    await page.getByRole('button', { name: /^Pagar con Yape/ }).click();

    const mensaje = page.locator('#bh-mp-error');
    await expect(mensaje).toContainText('No pudimos validar tu código de Yape. No se te cobró nada');
    await expect(mensaje).toBeFocused();
    await expect(mensaje).toHaveAttribute('role', 'alert');
    await expect(otp, 'el código se borra del campo').toHaveValue('');
    await expect(page.getByRole('button', { name: /^Pagar con Yape/ }), 'se puede reintentar').toBeEnabled();
    expect(recibidoPorYape).toHaveLength(1);
    expect(envios, 'no se envió nada a la tienda').toEqual([]);
    expect(await page.evaluate(() => JSON.stringify({ ...localStorage, ...sessionStorage }))).not.toContain(OTP_DE_YAPE);
    await sinViolacionesDeAccesibilidad(page);
  });

  test('el código de Yape nace oculto, se muestra y se oculta con un botón accesible por teclado, en claro y oscuro, y vuelve a ocultarse al pagar (AC-PAG-48, PAG-56)', async ({ page }) => {
    // El SDK falso rechaza el código: la pantalla no navega y se puede comprobar el campo después de pulsar «Pagar con Yape».
    await prepararElSdk(page, 'falso', ['__mpFallaYape']);
    await montarElPago(page);
    await page.getByRole('radiogroup', { name: 'Medio de pago' }).locator('label', { hasText: /Yape/i }).click();

    const celular = page.getByLabel('Celular con el que usas Yape');
    const otp = page.getByLabel('Código de aprobación de Yape');
    const ver = page.getByRole('button', { name: /^(Mostrar|Ocultar) el código de aprobación de Yape$/ });
    // Oculto como una contraseña; el celular sigue a la vista; el control existe y dice, con texto, qué hará.
    await expect(otp).toHaveAttribute('type', 'password');
    await expect(otp).toHaveAttribute('autocomplete', 'off');
    await expect(celular).toHaveAttribute('type', 'text');
    await expect(ver).toBeVisible();
    await expect(ver).toContainText('Mostrar');
    await expect(ver).toHaveAttribute('aria-controls', 'bh-yape-otp');

    for (const tema of ['babelhub', 'babelhub-dark']) {
      await page.context().addCookies([{ name: 'bh-tema', value: tema, url: page.url() }]);
      await page.reload();
      await page.getByRole('radiogroup', { name: 'Medio de pago' }).locator('label', { hasText: /Yape/i }).click();
      await expect(page.locator('html')).toHaveAttribute('data-theme', tema);
      await otp.fill(OTP_DE_YAPE);

      // Con el teclado: se llega al botón con Tab desde el campo, tiene foco visible y Enter o Espacio alternan el estado.
      await otp.focus();
      await page.keyboard.press('Tab');
      await expect(ver).toBeFocused();
      expect(await ver.evaluate((e) => getComputedStyle(e).outlineStyle), `${tema}: foco visible`).not.toBe('none');
      await page.keyboard.press('Enter');
      await expect(otp, `${tema}: se muestra`).toHaveAttribute('type', 'text');
      await expect(otp).toHaveValue(OTP_DE_YAPE);
      await expect(ver).toContainText('Ocultar');
      await expect(page.getByRole('button', { name: 'Ocultar el código de aprobación de Yape' })).toBeVisible();
      await sinViolacionesDeAccesibilidad(page);
      await page.keyboard.press('Space');
      await expect(otp, `${tema}: se oculta`).toHaveAttribute('type', 'password');
      await expect(ver).toContainText('Mostrar');
      await expect(otp, 'el valor no cambia al alternar').toHaveValue(OTP_DE_YAPE);
      await sinViolacionesDeAccesibilidad(page);
    }

    // Mostrado, un clic en «Pagar con Yape» lo vuelve a ocultar antes de que el guion del pago lo lea, y cambiar de medio también.
    await celular.fill(CELULAR_DE_YAPE);
    await otp.fill(OTP_DE_YAPE);
    await ver.click();
    await expect(otp).toHaveAttribute('type', 'text');
    await page.getByRole('radiogroup', { name: 'Medio de pago' }).locator('label', { hasText: /Tarjeta/i }).click();
    await expect(otp, 'al cambiar de medio').toHaveAttribute('type', 'password');
    await expect(otp, 'al cambiar de medio el código se borra').toHaveValue('');
    await page.getByRole('radiogroup', { name: 'Medio de pago' }).locator('label', { hasText: /Yape/i }).click();
    await otp.fill(OTP_DE_YAPE);
    await ver.click();
    await expect(otp).toHaveAttribute('type', 'text');
    await page.getByRole('button', { name: /^Pagar con Yape/ }).click();
    await expect(otp, 'al pagar').toHaveAttribute('type', 'password');
    await expect(page.locator('#bh-mp-error')).toContainText('No pudimos validar tu código de Yape');
    await expect(otp, 'el código se borra y el campo queda oculto').toHaveValue('');

    // Nada queda en ningún almacenamiento.
    expect(await page.evaluate(() => JSON.stringify({ local: { ...localStorage }, sesion: { ...sessionStorage }, cookies: document.cookie, direccion: location.href }))).not.toContain(OTP_DE_YAPE);
  });

  test('el pago con tarjeta envía solo el token, el documento y la marca por el formulario oculto con su protección antifalsificación (AC-PAG-01, AC-PAG-47)', async ({ page }) => {
    await prepararElSdk(page);
    await montarElPago(page);
    await expect(page.getByRole('radio', { name: 'Tarjeta' })).toBeChecked();

    // El servidor tarda unos segundos en cobrar: mientras tanto la pantalla dice que procesa y no admite otro envío (estado «cargando» del pago).
    await page.route((url) => url.pathname === '/checkout/pago', async (ruta) => {
      if (ruta.request().method() === 'POST') {
        await new Promise((r) => setTimeout(r, 2_000));
      }
      await ruta.fallback();
    });
    const { solicitud, respuesta } = await enviarYCapturar(page, async () => {
      // El clic dispara la navegación del formulario y Playwright pausa sus lecturas mientras dura: el estado se lee en la misma llamada, antes de que la página cambie.
      const durante = await page.evaluate(() => {
        document.getElementById('mp-falso-pagar')!.click();
        const procesando = document.querySelector('[data-bh-mp-procesando]')!;
        return { visible: !procesando.classList.contains('hidden'), texto: procesando.textContent ?? '', ocupado: document.getElementById('bh-pago-mp')!.getAttribute('aria-busy') };
      });
      expect(durante.visible, 'se avisa que el pago se está procesando').toBe(true);
      expect(durante.texto).toContain('Procesando tu pago');
      expect(durante.ocupado).toBe('true');
    });
    const { cuerpo, campos } = camposDelCuerpo(solicitud);
    expect(Object.keys(campos).sort()).toEqual(CAMPOS_DEL_FORMULARIO);
    expect(campos.medio).toBe('tarjeta');
    expect(campos.tokenDelMedio).toBe(TOKEN_DE_TARJETA);
    expect(campos.documento).toBe('12345678');
    expect(campos.metodoDePago).toBe('visa');
    expect(campos.celular).toBe('');
    expect(campos.__RequestVerificationToken.length).toBeGreaterThan(20);
    // Nada de tarjeta, importe, cuotas ni correo del navegador: lo que el SDK trae de más no se reenvía.
    expect(cuerpo).not.toMatch(/amount|installments|payer|email|card/i);
    expect(solicitud.headers()['content-type']).toContain('application/x-www-form-urlencoded');

    await laTiendaRespondeSinFiltrarNada(page, respuesta, TOKEN_DE_TARJETA);
  });

  test('si el SDK no carga aparece «El pago no está disponible por ahora» con la salida de volver a la compra y sin enviar nada (PAG-55)', async ({ page }) => {
    await prepararElSdk(page, 'no-carga');
    await montarElPago(page);
    const envios: string[] = [];
    page.on('request', (r) => r.method() === 'POST' && envios.push(r.url()));

    const aviso = page.getByRole('alert').filter({ hasText: 'El pago no está disponible por ahora' });
    await expect(aviso).toBeVisible();
    await expect(aviso).toContainText('No se te cobró nada');
    await expect(page.locator('[data-bh-mp-contenido]'), 'el formulario de pago se oculta').toBeHidden();
    await expect(page.getByRole('radiogroup', { name: 'Medio de pago' })).toBeHidden();
    await sinViolacionesDeAccesibilidad(page);
    expect(envios).toEqual([]);

    await aviso.getByRole('link', { name: 'Volver a mi compra' }).click();
    await expect(page).toHaveURL(/\/checkout$/);
  });

  test('si el constructor del SDK lanza o el Brick falla se avisa sin cobrar: «no disponible» o el mensaje del formulario de la tarjeta (PAG-55)', async ({ page }) => {
    await prepararElSdk(page, 'falso', ['__mpFallaElConstructor']);
    await montarElPago(page);
    await expect(page.getByRole('alert').filter({ hasText: 'El pago no está disponible por ahora' })).toBeVisible();

    const otra = await page.context().newPage();
    await prepararElSdk(otra, 'falso', ['__mpFallaElBrick']);
    await abrirElPago(otra);
    const mensaje = otra.locator('#bh-mp-error');
    await expect(mensaje).toContainText('No pudimos mostrar el formulario de la tarjeta. No se te cobró nada');
    await expect(mensaje).toBeFocused();
    await sinViolacionesDeAccesibilidad(otra);
  });

  test('sin sesión no hay pantalla de pago ni script de la pasarela, y la CSP no abre sus orígenes (sin permiso)', async ({ page }) => {
    await prepararElSdk(page);
    const respuesta = await page.goto('/checkout/pago');
    // Sin sesión se envía al ingreso (o se rechaza): nunca se muestra el formulario ni se pide el SDK.
    expect(respuesta?.status()).toBeLessThan(500);
    await expect(page.locator('#bh-pago-mp')).toHaveCount(0);
    await expect(page.locator('script[src*="mercadopago"]')).toHaveCount(0);
    expect(respuesta?.headers()['content-security-policy'] ?? '').not.toMatch(/mercadopago|mlstatic/);
  });

  // Evidencia visual de la revisión (ui-review): solo con `E2E_CAPTURAS=<carpeta>` (p. ej. progress/evidencias/pago-mercadopago). Recorta `main` en claro y oscuro, a 1280 y a 375 px; el Brick es el falso (un botón), así que NO documenta cómo se ve el Brick real.
  test('captura de evidencias de la pantalla de pago en claro, oscuro y móvil', async ({ page }) => {
    const carpeta = process.env.E2E_CAPTURAS;
    test.skip(!carpeta, 'Falta E2E_CAPTURAS=<carpeta> para guardar las capturas');
    mkdirSync(carpeta!, { recursive: true });
    await prepararElSdk(page);
    await ingresarComoClienteNuevo(page);
    await llegarAlPago(page);
    const anchos = [{ nombre: 'escritorio', ancho: 1280, alto: 800 }, { nombre: 'movil', ancho: 375, alto: 812 }];
    const temas = [{ nombre: 'claro', valor: 'babelhub' }, { nombre: 'oscuro', valor: 'babelhub-dark' }];
    // La pantalla se prepara una vez por estado (cada carga de /checkout/pago emite una clave de intento y tiene límite de uso) y el tema se cambia con el atributo del que cuelgan los tokens.
    async function capturar(estado: string, preparar: () => Promise<void>) {
      await preparar();
      for (const tema of temas) {
        for (const tamano of anchos) {
          await page.setViewportSize({ width: tamano.ancho, height: tamano.alto });
          await page.evaluate((valor) => document.documentElement.setAttribute('data-theme', valor), tema.valor);
          await page.locator('main').screenshot({ path: `${carpeta}/mp-${estado}-${tema.nombre}-${tamano.nombre}.png` });
        }
      }
    }
    await capturar('tarjeta', async () => {
      await abrirElPago(page);
      await expect(page.locator('#bh-brick-tarjeta button#mp-falso-pagar')).toBeVisible();
    });
    await capturar('yape-validacion', async () => {
      await abrirElPago(page);
      await page.getByRole('radiogroup', { name: 'Medio de pago' }).locator('label', { hasText: /Yape/i }).click();
      await page.getByRole('button', { name: /^Pagar con Yape/ }).click();
      await expect(page.locator('#bh-mp-error')).toBeVisible();
    });
    const sinSdk = (ruta: { abort(motivo?: string): Promise<void> }) => ruta.abort('failed');
    await page.route(URL_DEL_SDK, sinSdk);
    await capturar('sdk-no-disponible', async () => {
      await abrirElPago(page);
      await expect(page.locator('[data-bh-sdk-no-disponible]')).toBeVisible();
    });
    await page.unroute(URL_DEL_SDK, sinSdk);
    await abrirElPago(page);
    await page.setViewportSize({ width: anchos[0].ancho, height: anchos[0].alto });
    await page.locator('#mp-falso-pagar').click();
    await expect(page.getByRole('heading', { level: 1, name: 'Estado de tu pago' })).toBeVisible();
    await capturar('estado-confirmando', async () => {});
  });
});
