import { test, expect, type Page } from '@playwright/test';
import { conOrigenPropio, sinViolacionesDeAccesibilidad } from '../pedidos/ayudas';
import {
  abrirElEmbudo,
  buscador,
  buscar,
  campoDeBusqueda,
  elFocoSeVe,
  quitarObrasParaPaginar,
  recorrerLaLista,
  resumenDelEmbudo,
  revisarAccesibilidadDeLaLista,
  sembrarObrasParaPaginar,
  sinControlesDeSugerencias,
  sinDesplazamientoHorizontal,
} from '../base/ayudas-de-busqueda';

// El buscador del catálogo de la tienda (web-busqueda-en-listas T21; AC-BUS-04 a AC-BUS-07, AC-BUS-09, AC-BUS-10, AC-BUS-18), contra el entorno local de `entorno/` con obras ficticias que este archivo siembra y quita.

const opciones = (page: Page) => page.getByRole('listbox', { name: 'Sugerencias' }).getByRole('option');

test.describe.configure({ mode: 'serial' });
test.skip(!process.env.POSTGRES_ADMIN_USER, 'Faltan las variables del archivo de entorno E2E (siembra de obras para paginar y sugerir)');

test.beforeAll(() => sembrarObrasParaPaginar());
test.afterAll(() => quitarObrasParaPaginar());

// Cada recorrido llega desde su propio origen (límite de un visitante, SEG-18); las portadas ficticias no tienen archivo y no se piden.
test.beforeEach(async ({ page }) => {
  await conOrigenPropio(page);
  await page.route('**/portadas/**', (ruta) => ruta.abort());
});

// Siembra, varias páginas y sugerencias: con el equipo cargado algunos recorridos pasan de los 30 s por omisión.
test.setTimeout(90_000);

const resultados = (page: Page) => page.locator('#resultados');
const conteo = (page: Page) => page.locator('#resumen');

for (const conGuiones of [false, true]) {
  const como = conGuiones ? 'con guiones' : 'sin guiones';

  test.describe(`Catálogo ${como}`, () => {
    test.use({ javaScriptEnabled: conGuiones });

    test(`AC-BUS-05: ${como}, lo buscado y filtrado se conserva al paginar, recargar y volver atrás, y al cambiarlo se empieza en la primera página`, async ({ page }) => {
      await page.goto('/catalogo');
      await buscar(page, 'paginado de prueba');
      await expect(conteo(page)).toContainText('28 títulos');
      await abrirElEmbudo(page);
      await buscador(page).locator('[name="formato"]').selectOption({ index: 1 });
      await buscador(page).getByRole('button', { name: 'Aplicar filtros' }).click();
      await expect(resumenDelEmbudo(page)).toContainText('1 aplicado');
      const formato = new URL(page.url()).searchParams.get('formato')!;

      const enLaPagina = async (pagina: number) => {
        await expect(page).toHaveURL(
          (url) => url.searchParams.get('q') === 'paginado de prueba' && url.searchParams.get('formato') === formato && (url.searchParams.get('pagina') ?? '1') === String(pagina),
        );
        await expect(resultados(page).getByText(`Página ${pagina}`, { exact: false })).toBeVisible();
        await expect(campoDeBusqueda(page)).toHaveValue('paginado de prueba');
        await expect(buscador(page).locator('[name="formato"]')).toHaveValue(formato);
      };

      await resultados(page).getByRole('link', { name: 'Siguiente' }).click();
      await enLaPagina(2);
      await resultados(page).getByRole('link', { name: 'Siguiente' }).click();
      await enLaPagina(3);
      await page.reload();
      await enLaPagina(3);
      await page.goBack();
      await enLaPagina(2);
      await page.goForward();
      await enLaPagina(3);

      // Otro texto: primera página, con el filtro.
      await buscar(page, 'paginado');
      await expect(page).toHaveURL((url) => url.searchParams.get('q') === 'paginado' && url.searchParams.get('formato') === formato && !url.searchParams.get('pagina'));
      await resultados(page).getByRole('link', { name: 'Siguiente' }).click();
      await expect(page).toHaveURL((url) => url.searchParams.get('pagina') === '2');
      // Otro filtro: primera página, con el texto.
      await abrirElEmbudo(page);
      await buscador(page).getByRole('link', { name: 'Quitar todos los filtros' }).click();
      await expect(page).toHaveURL((url) => url.searchParams.get('q') === 'paginado' && !url.searchParams.get('formato') && !url.searchParams.get('pagina'));
    });

    test(`AC-BUS-04: ${como}, dos filtros aplicados se cuentan en el embudo y al quitarlos todos vuelve la lista completa`, async ({ page }) => {
      await page.goto('/catalogo');
      const total = await conteo(page).innerText();
      await abrirElEmbudo(page);
      await buscador(page).locator('[name="formato"]').selectOption({ index: 1 });
      await buscador(page).getByLabel('Autor', { exact: true }).fill('Autora Ficticia');
      await buscador(page).getByRole('button', { name: 'Aplicar filtros' }).click();
      await expect(resumenDelEmbudo(page)).toContainText('2 aplicados');
      await expect(conteo(page)).not.toHaveText(total);
      await abrirElEmbudo(page);
      await expect(buscador(page).locator('[name="formato"]')).toBeVisible();
      await buscador(page).getByRole('link', { name: 'Quitar todos los filtros' }).click();
      await expect(resumenDelEmbudo(page)).toContainText('ninguno aplicado');
      await expect(conteo(page)).toHaveText(total);
    });
  });
}

test.describe('Catálogo sin guiones', () => {
  test.use({ javaScriptEnabled: false });

  test('AC-BUS-06, AC-BUS-09: se busca, se filtra y se quita enviando el formulario, sin controles de sugerencias', async ({ page }) => {
    await recorrerLaLista(page, { ruta: '/catalogo', conTexto: true, positivo: { texto: 'zorro', ve: 'El zorro y el cóndor del Ande' }, filtro: { nombre: 'formato' } }, (ruta) => page.goto(ruta));
    await sinControlesDeSugerencias(page);
  });
});

test.describe('Catálogo con guiones: sugerencias', () => {

  function contarPeticiones(page: Page) {
    const pedidas: string[] = [];
    page.on('request', (r) => {
      const url = new URL(r.url());
      if (url.pathname === '/sugerencias') pedidas.push(url.searchParams.get('q') ?? '');
    });
    return pedidas;
  }

  test('AC-BUS-07: desde 3 caracteres y tras la pausa, hasta 8, primero las que empiezan por lo escrito, y una sola petición al escribir seguido', async ({ page }) => {
    const pedidas = contarPeticiones(page);
    await page.goto('/catalogo');
    const campo = page.getByRole('combobox', { name: /^Buscar/ });
    await expect(campo).toHaveAttribute('aria-expanded', 'false');

    await campo.pressSequentially('pa');
    await page.waitForTimeout(900);
    expect(pedidas, 'con 2 caracteres no se piden').toEqual([]);
    await expect(opciones(page)).toHaveCount(0);

    await campo.pressSequentially('g');
    await expect(opciones(page)).toHaveCount(8);
    expect(pedidas).toEqual(['pag']);
    await expect(campo).toHaveAttribute('aria-expanded', 'true');
    await expect(page.getByText(/^8 sugerencias\./)).toBeAttached();

    await campo.fill('');
    await expect(opciones(page)).toHaveCount(0);
    pedidas.length = 0;
    await campo.pressSequentially('paginado', { delay: 60 });
    await expect(opciones(page)).toHaveCount(8);
    await page.waitForTimeout(700);
    expect(pedidas, 'escribir seguido no pide una por cada letra').toEqual(['paginado']);

    await campo.fill('zampo');
    await expect(opciones(page)).toHaveCount(4);
    const textos = await opciones(page).allInnerTexts();
    expect(textos.slice(0, 3).every((t) => t.startsWith('Zampoña ficticia')), textos.join(' | ')).toBe(true);
    expect(textos[3]).toBe('Cantos con zampoña');
  });

  test('AC-BUS-07, AC-BUS-18: flechas, Intro y Escape con el teclado, y elegir con el puntero', async ({ page }) => {
    await page.goto('/catalogo');
    const campo = page.getByRole('combobox', { name: /^Buscar/ });
    await campo.focus();
    await page.keyboard.type('zampo');
    await expect(opciones(page)).toHaveCount(4);

    const activa = async (indice: number) => {
      await expect(opciones(page).nth(indice)).toHaveAttribute('aria-selected', 'true');
      await expect(page.getByRole('listbox', { name: 'Sugerencias' }).getByRole('option', { selected: true })).toHaveCount(1);
      await expect(campo).toHaveAttribute('aria-activedescendant', (await opciones(page).nth(indice).getAttribute('id'))!);
      await expect(campo).toBeFocused();
    };
    await page.keyboard.press('ArrowDown');
    await activa(0);
    await page.keyboard.press('ArrowDown');
    await activa(1);
    await page.keyboard.press('ArrowUp');
    await activa(0);
    await page.keyboard.press('ArrowUp');
    await activa(3);

    await page.keyboard.press('Escape');
    await expect(page.getByRole('listbox')).toBeHidden();
    await expect(campo).toHaveAttribute('aria-expanded', 'false');
    await expect(campo).toHaveValue('zampo');
    await expect(campo).toBeFocused();

    await page.keyboard.type('ñ');
    await expect(opciones(page)).toHaveCount(4);
    await page.keyboard.press('ArrowDown');
    const elegida = await opciones(page).first().innerText();
    await page.keyboard.press('Enter');
    await expect(page).toHaveURL((url) => url.searchParams.get('q') === elegida);
    await expect(campo).toHaveValue(elegida);
    await expect(conteo(page)).toContainText(`1 título para «${elegida}»`);
    await expect(page.getByRole('listbox')).toBeHidden();

    // Con el puntero, tras la búsqueda anterior (htmx deja el buscador en su sitio y las sugerencias siguen funcionando).
    await campo.fill('cantos');
    await opciones(page).filter({ hasText: 'Cantos con zampoña' }).click();
    await expect(page).toHaveURL((url) => url.searchParams.get('q') === 'Cantos con zampoña');

    // Al volver atrás el buscador repuesto sigue sugiriendo.
    await page.goBack();
    await expect(page).toHaveURL((url) => url.searchParams.get('q') === elegida);
    // htmx pide de nuevo la página y repone el buscador: se escribe cuando ya llegó.
    await expect(conteo(page)).toContainText(`1 título para «${elegida}»`);
    await expect(campo).toHaveValue(elegida);
    await campo.fill('zampo');
    await expect(opciones(page)).toHaveCount(4);
  });

  test('AC-BUS-10: un rechazo por límite no muestra error, no se vuelve a pedir y la búsqueda sigue (límite real de un visitante)', async ({ page }) => {
    const errores: string[] = [];
    page.on('pageerror', (e) => errores.push(e.message));
    const pedidas = contarPeticiones(page);
    await page.goto('/catalogo');
    const campo = page.getByRole('combobox', { name: /^Buscar/ });
    const direccion = (await campo.getAttribute('data-bh-sugerencias'))!;
    // Las 20 del cupo, desde el mismo origen que la página (BUS-22).
    for (let i = 0; i < 20; i++) {
      expect((await page.request.get(`${direccion}&q=zorro`)).status(), `petición ${i + 1}`).toBe(200);
    }

    const rechazo = page.waitForResponse((r) => new URL(r.url()).pathname === '/sugerencias');
    await campo.pressSequentially('zorro');
    expect((await rechazo).status()).toBe(429);
    await campo.pressSequentially(' y el');
    await page.waitForTimeout(900);
    expect(pedidas, 'no se vuelve a pedir durante la espera').toHaveLength(1);
    await expect(opciones(page)).toHaveCount(0);
    await expect(page.getByRole('alert')).toHaveCount(0);
    await expect(campo).toHaveValue('zorro y el');
    await campo.press('Enter');
    await expect(page).toHaveURL((url) => url.searchParams.get('q') === 'zorro y el');
    await expect(resultados(page).getByText('El zorro y el cóndor del Ande').first()).toBeVisible();
    expect(errores).toEqual([]);
  });

  test('AC-BUS-10: pasada la espera que indica el rechazo se vuelve a pedir', async ({ page }) => {
    const pedidas = contarPeticiones(page);
    let rechazar = true;
    await page.route('**/sugerencias?**', (ruta) =>
      rechazar ? ruta.fulfill({ status: 429, headers: { 'Retry-After': '3', 'Content-Type': 'application/problem+json' }, body: '{}' }) : ruta.continue(),
    );
    await page.goto('/catalogo');
    const campo = page.getByRole('combobox', { name: /^Buscar/ });
    await campo.fill('zam');
    await expect.poll(() => pedidas.length).toBe(1);
    rechazar = false;
    await campo.fill('zamp');
    await page.waitForTimeout(900);
    expect(pedidas).toHaveLength(1);
    await expect(opciones(page)).toHaveCount(0);
    await page.waitForTimeout(2600);
    await campo.fill('zampo');
    await expect(opciones(page)).toHaveCount(4);
    expect(pedidas).toHaveLength(2);
  });

  for (const [caso, falla] of [
    ['sin respuesta', null],
    ['con un error del servidor', 500],
  ] as const) {
    test(`AC-BUS-10: unas sugerencias ${caso} no muestran error, dejan de pedirse y la búsqueda funciona`, async ({ page }) => {
      const errores: string[] = [];
      page.on('pageerror', (e) => errores.push(e.message));
      const pedidas = contarPeticiones(page);
      await page.route('**/sugerencias?**', (ruta) => (falla === null ? ruta.abort() : ruta.fulfill({ status: falla, body: 'fallo' })));
      await page.goto('/catalogo');
      const campo = page.getByRole('combobox', { name: /^Buscar/ });
      await campo.fill('zorro');
      await expect.poll(() => pedidas.length).toBe(1);
      await campo.pressSequentially(' y');
      await page.waitForTimeout(900);
      expect(pedidas).toHaveLength(1);
      await expect(page.getByRole('alert')).toHaveCount(0);
      await expect(page.getByRole('listbox')).toBeHidden();
      await expect(campo).toHaveValue('zorro y');
      await buscador(page).getByRole('button', { name: 'Buscar', exact: true }).click();
      await expect(page).toHaveURL((url) => url.searchParams.get('q') === 'zorro y');
      await expect(resultados(page).getByText('El zorro y el cóndor del Ande').first()).toBeVisible();
      expect(errores).toEqual([]);
    });
  }
});

test.describe('Catálogo: teclado, accesibilidad y ancho', () => {
  test.skip(({ isMobile }) => !!isMobile, 'Los anchos se fijan aquí.');

  test('AC-BUS-18: con el teclado se busca y se filtra, el foco se ve y el número de resultados se anuncia', async ({ page, browserName }) => {
    await page.goto('/catalogo');
    const campo = page.getByRole('combobox', { name: /^Buscar/ });
    // Se llega al campo recorriendo la página con el tabulador.
    for (let i = 0; i < 40 && !(await campo.evaluate((e) => e === document.activeElement)); i++) {
      await page.keyboard.press('Tab');
    }
    await expect(campo).toBeFocused();
    await elFocoSeVe(page, 'el campo');
    await page.keyboard.type('paginado de prueba');
    // Escape cierra la lista abierta; sin lista, el navegador vaciaría el campo de búsqueda.
    await expect(opciones(page).first()).toBeVisible();
    await page.keyboard.press('Escape');
    await page.keyboard.press('Tab');
    await expect(buscador(page).getByRole('button', { name: 'Buscar', exact: true })).toBeFocused();
    await elFocoSeVe(page, 'Buscar');
    await page.keyboard.press('Enter');
    await expect(conteo(page)).toHaveAttribute('role', 'status');
    await expect(conteo(page)).toContainText('28 títulos');

    await page.keyboard.press('Tab');
    await expect(resumenDelEmbudo(page)).toBeFocused();
    await elFocoSeVe(page, 'Filtros');
    await page.keyboard.press('Enter');
    await page.keyboard.press('Tab');
    await expect(buscador(page).locator('[name="formato"]')).toBeFocused();
    await elFocoSeVe(page, 'el primer filtro');
    // En una lista cerrada se elige escribiendo el comienzo de la opción: las flechas dependen del sistema.
    await page.keyboard.type('Impreso');
    await expect(buscador(page).locator('[name="formato"]')).toHaveValue(/.+/);
    const aplicar = buscador(page).getByRole('button', { name: 'Aplicar filtros' });
    for (let i = 0; i < 12 && !(await aplicar.evaluate((e) => e === document.activeElement)); i++) {
      await page.keyboard.press('Tab');
    }
    await expect(aplicar).toBeFocused();
    await elFocoSeVe(page, 'Aplicar filtros');
    await page.keyboard.press('Enter');
    await expect(resumenDelEmbudo(page)).toContainText('1 aplicado');
    // Con htmx el embudo se cierra y el foco vuelve a su botón.
    await expect(resumenDelEmbudo(page)).toBeFocused();
    const ficha = page.getByRole('link', { name: /\(quitar\)$/ });
    await ficha.focus();
    // Safari no lleva el foco a los enlaces con Tab salvo que se active la opción del sistema (I03 de decisiones-de-implementacion.md): en WebKit se comprueba el foco visible sin recorrer con Tab.
    if (browserName !== 'webkit') {
      await page.keyboard.press('Shift+Tab');
      await page.keyboard.press('Tab');
    }
    await expect(ficha).toBeFocused();
    await elFocoSeVe(page, 'la ficha del filtro');
  });

  for (const tema of ['babelhub', 'babelhub-dark']) {
    for (const ancho of [1280, 375]) {
      test(`AC-BUS-18: catálogo con búsqueda, filtros, sugerencias y sin coincidencias, tema ${tema}, ${ancho} px`, async ({ page, baseURL }, info) => {
        await page.setViewportSize({ width: ancho, height: 900 });
        await page.context().addCookies([{ name: 'bh-tema', value: tema, url: baseURL! }]);
        await page.goto('/catalogo?q=paginado&formato=impreso');
        await expect(page.locator('html')).toHaveAttribute('data-theme', tema);
        await revisarAccesibilidadDeLaLista(page, 'catálogo');
        await page.screenshot({ path: info.outputPath(`catalogo-embudo-${tema}-${ancho}.png`) });
        await page.goto('/catalogo');
        const campo = page.getByRole('combobox', { name: /^Buscar/ });
        await campo.fill('zampo');
        await expect(opciones(page)).toHaveCount(4);
        await campo.press('ArrowDown');
        await sinDesplazamientoHorizontal(page);
        await sinViolacionesDeAccesibilidad(page);
        const caja = (await page.getByRole('listbox').boundingBox())!;
        expect(caja.x).toBeGreaterThanOrEqual(0);
        expect(caja.x + caja.width).toBeLessThanOrEqual(ancho + 0.5);
        await page.screenshot({ path: info.outputPath(`catalogo-sugerencias-${tema}-${ancho}.png`) });
        await page.goto('/catalogo?q=zzqx');
        await revisarAccesibilidadDeLaLista(page, 'catálogo sin coincidencias');
      });
    }
  }
});
