import { execFileSync } from 'node:child_process';
import os from 'node:os';
import path from 'node:path';
import { expect, type Page } from '@playwright/test';
import { clave, conOrigenPropio, sinViolacionesDeAccesibilidad } from '../pedidos/ayudas';

// Lo común de los recorridos del buscador de listas (web-busqueda-en-listas T21): el formulario con su embudo, tal como lo usa una persona, y la siembra de filas ficticias para paginar.
//   E2E_PROYECTO   el proyecto de compose del entorno (por omisión `bhe2e`, como `entorno/sembrar-datos.sh`)
//   E2E_ENV_FILE   su archivo de entorno (por omisión el de `entorno/preparar-entorno.sh`); sus variables deben estar cargadas

export const TEXTO_INEXISTENTE = 'zzqx inexistente 9';

export const buscador = (page: Page) => page.getByRole('search');
export const campoDeBusqueda = (page: Page) => buscador(page).getByRole('searchbox').or(buscador(page).getByRole('combobox', { name: /^Buscar/ }));
export const embudo = (page: Page) => buscador(page).locator('details.bh-embudo');
export const resumenDelEmbudo = (page: Page) => embudo(page).locator('summary');
export const fichas = (page: Page) => page.getByRole('link', { name: /\(quitar\)$/ }).or(page.getByRole('button', { name: /\(quitar\)$/ }));

export async function abrirElEmbudo(page: Page) {
  if ((await embudo(page).getAttribute('open')) === null) {
    await resumenDelEmbudo(page).click();
  }
  await expect(embudo(page)).toHaveAttribute('open', '');
}

export async function buscar(page: Page, texto: string) {
  await campoDeBusqueda(page).fill(texto);
  await buscador(page).getByRole('button', { name: 'Buscar', exact: true }).click();
}

export async function sinDesplazamientoHorizontal(page: Page) {
  const sobra = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(sobra, `desplazamiento horizontal en ${page.url()}`).toBeLessThanOrEqual(0);
}

// Sin guiones no hay controles de sugerencias (BUS-09).
export async function sinControlesDeSugerencias(page: Page) {
  await expect(page.locator('[role="combobox"], [role="listbox"], [aria-autocomplete], .bh-sugerencias')).toHaveCount(0);
}

// Un filtro del embudo: el primer valor de una lista (o de la nombrada), una casilla o un dato escrito. Devuelve el nombre del parámetro.
export async function elegirFiltro(page: Page, filtro: { nombre: string; escribir?: string }) {
  const control = embudo(page).locator(`[name="${filtro.nombre}"]`);
  if (filtro.escribir !== undefined) {
    await control.fill(filtro.escribir);
  } else if ((await control.getAttribute('type')) === 'checkbox') {
    await control.check();
  } else {
    await control.selectOption({ index: 1 });
  }
}

export type Lista = {
  ruta: string;
  // La lista busca por texto (spec §5).
  conTexto: boolean;
  // Un filtro de la fila de la lista; sin él, la lista no tiene filtros.
  filtro?: { nombre: string; escribir?: string };
  // Un texto que encuentra una fila sembrada y lo que debe verse.
  positivo?: { texto: string; ve: string | RegExp };
};

// Buscar, filtrar y quitar filtros en una lista, igual con y sin guiones (BUS-01, BUS-04, BUS-06, BUS-09). `ir` abre la dirección en su host.
export async function recorrerLaLista(page: Page, lista: Lista, ir: (ruta: string) => Promise<unknown>) {
  await ir(lista.ruta);
  const ruta = new URL(page.url()).pathname;
  await expect(buscador(page), `${lista.ruta}: el buscador`).toHaveCount(1);

  if (lista.conTexto) {
    if (lista.positivo) {
      await buscar(page, lista.positivo.texto);
      await expect(page.locator('main').getByText(lista.positivo.ve).filter({ visible: true }).first(), `${lista.ruta}: encuentra «${lista.positivo.texto}»`).toBeVisible();
      await expect(page.locator('main').getByText('Sin coincidencias'), lista.ruta).toHaveCount(0);
      await expect(campoDeBusqueda(page)).toHaveValue(lista.positivo.texto);
    }
    await buscar(page, TEXTO_INEXISTENTE);
    await expect(page, lista.ruta).toHaveURL((url) => url.pathname === ruta && url.searchParams.get('q') === TEXTO_INEXISTENTE);
    await expect(page.locator('main').getByText(/Sin coincidencias|No encontramos|Ning[úu]n[oa]? .*coincid/).first(), `${lista.ruta}: dice que no hay coincidencias`).toBeVisible();
    await page.locator('main').getByRole('link', { name: /^(Quitar|Limpiar|Ver todo)/ }).filter({ visible: true }).first().click();
    await expect(page, `${lista.ruta}: quitar la búsqueda`).toHaveURL((url) => url.pathname === ruta && !url.searchParams.get('q'));
    await expect(campoDeBusqueda(page)).toHaveValue('');
  } else {
    await expect(campoDeBusqueda(page), `${lista.ruta}: no busca por texto`).toHaveCount(0);
  }

  if (lista.filtro) {
    const { nombre } = lista.filtro;
    await abrirElEmbudo(page);
    await elegirFiltro(page, lista.filtro);
    await buscador(page).getByRole('button', { name: 'Aplicar filtros' }).click();
    await expect(page, `${lista.ruta}: el filtro viaja en la dirección`).toHaveURL((url) => url.pathname === ruta && !!url.searchParams.get(nombre));
    await expect(resumenDelEmbudo(page), lista.ruta).toContainText('1 aplicado');
    await expect(fichas(page), lista.ruta).toHaveCount(1);
    await abrirElEmbudo(page);
    await buscador(page).getByRole('link', { name: 'Quitar todos los filtros' }).click();
    await expect(page, `${lista.ruta}: quitar todos los filtros`).toHaveURL((url) => url.pathname === ruta && !url.searchParams.get(nombre));
    await expect(resumenDelEmbudo(page)).toContainText('ninguno aplicado');
    await expect(fichas(page)).toHaveCount(0);
  } else {
    await expect(embudo(page), `${lista.ruta}: no tiene filtros`).toHaveCount(0);
  }

  await sinControlesDeSugerencias(page);
}

// El foco del teclado se ve: contorno o sombra propios del elemento enfocado.
export async function elFocoSeVe(page: Page, que: string) {
  const visible = await page.evaluate(() => {
    const e = document.activeElement as HTMLElement | null;
    if (!e || e === document.body) return false;
    const conMarca = (x: Element) => {
      const s = getComputedStyle(x);
      return (s.outlineStyle !== 'none' && parseFloat(s.outlineWidth) > 0) || s.boxShadow !== 'none';
    };
    return conMarca(e) || (e.parentElement !== null && e.parentElement.matches(':focus-within') && conMarca(e.parentElement));
  });
  expect(visible, `foco visible en ${que}`).toBe(true);
}

// Una lista con la búsqueda aplicada y el embudo abierto: accesible (axe), sin desplazamiento horizontal y con el buscador nombrado y rotulado (BUS-18).
export async function revisarAccesibilidadDeLaLista(page: Page, donde: string) {
  await expect(buscador(page), donde).toHaveAccessibleName(/.+/);
  await sinDesplazamientoHorizontal(page);
  await sinViolacionesDeAccesibilidad(page);
  if ((await embudo(page).count()) === 1) {
    await abrirElEmbudo(page);
    for (const control of await embudo(page).locator('select, input').all()) {
      await expect(control, `${donde}: cada filtro tiene su nombre`).toHaveAccessibleName(/.+/);
    }
    await sinDesplazamientoHorizontal(page);
    // El panel abierto cabe entero en el ancho de la pantalla.
    const caja = (await embudo(page).locator('.bh-embudo-panel').boundingBox())!;
    expect(caja.x, `${donde}: el panel del embudo no se sale por la izquierda`).toBeGreaterThanOrEqual(0);
    expect(caja.x + caja.width, `${donde}: el panel del embudo no se sale por la derecha`).toBeLessThanOrEqual(page.viewportSize()!.width + 0.5);
    await sinViolacionesDeAccesibilidad(page);
  }
}

// Una cuenta de cliente nueva en la tienda; devuelve su identificador (para las pantallas de la administración sobre un cliente).
export async function ingresarComoClienteConIdentificador(page: Page) {
  await conOrigenPropio(page);
  const respuesta = await page.request.post('/desarrollo/sesion', { headers: { 'X-Sembrador-De-Desarrollo': clave! }, data: { rol: 'cliente' } });
  expect(respuesta.ok(), 'el sembrador de sesiones de la tienda responde').toBeTruthy();
  await page.context().addCookies((await respuesta.json()).cookies);
  return respuesta.headers()['x-usuario-id'];
}

// SQL contra la base del entorno E2E LOCAL, con la cuenta propietaria (solo filas ficticias para paginar y sugerir).
export function psql(base: 'ecommerce' | 'inventario', sql: string) {
  const proyecto = process.env.E2E_PROYECTO ?? 'bhe2e';
  const archivo = process.env.E2E_ENV_FILE ?? path.join(process.env.LOCALAPPDATA ?? os.homedir(), 'babelhub-e2e', 'env');
  const compose = path.resolve(__dirname, '../../../infra/docker-compose.local.yml');
  const usuario = process.env.POSTGRES_ADMIN_USER;
  expect(usuario, 'las variables del archivo de entorno están cargadas').toBeTruthy();
  execFileSync(
    'docker',
    ['compose', '-p', proyecto, '-f', compose, '--env-file', archivo, 'exec', '-T', 'postgres', 'psql', '-v', 'ON_ERROR_STOP=1', '-q', '-U', usuario!, '-d', base],
    { input: sql, encoding: 'utf8', stdio: ['pipe', 'pipe', 'pipe'] },
  );
}

// 28 obras «Paginado de prueba NN» (tres páginas del catálogo, de 12 en 12, y más de 8 sugerencias) y cuatro con «zampoña»: tres empiezan por ella y una solo la contiene.

export function sembrarObrasParaPaginar() {
  psql(
    'ecommerce',
    `BEGIN;
INSERT INTO catalogo.obras (id, titulo, autor, editorial, categoria, portada_clave, portada_huella, portada_tipo, estado, version, creada_en)
SELECT ('c0000000-0000-0000-0000-' || lpad(n::text, 12, '0'))::uuid, CASE WHEN n = 29 THEN 'Cantos con zampoña' WHEN n > 29 THEN 'Zampoña ficticia ' || (n - 29) ELSE 'Paginado de prueba ' || lpad(n::text, 2, '0') END,
  'Autora Ficticia de Búsqueda', 'Editorial de Búsqueda', 'Narrativa', 'b05' || lpad(n::text, 29, '0'), decode(repeat('07', 32), 'hex'), 'jpeg', 'activa', 1, now() - make_interval(mins => n)
FROM generate_series(1, 32) AS n ON CONFLICT DO NOTHING;
INSERT INTO catalogo.ediciones (id, obra_id, tipo, isbn13, isbn_ingresado, precio, estado)
SELECT ('c1000000-0000-0000-0000-' || lpad(n::text, 12, '0'))::uuid, ('c0000000-0000-0000-0000-' || lpad(n::text, 12, '0'))::uuid, 'impresa',
  isbn.valor, isbn.valor, 20.00, 'activa'
FROM generate_series(1, 32) AS n
-- ISBN-13 ficticios con su dígito de control: el catálogo rechaza uno inventado.
CROSS JOIN LATERAL (
  SELECT b || ((10 - (SELECT sum(substr(b, i, 1)::int * CASE WHEN i % 2 = 1 THEN 1 ELSE 3 END) FROM generate_series(1, 12) AS i) % 10) % 10)::text AS valor
  FROM (SELECT '9786129' || lpad(n::text, 5, '0') AS b) AS base
) AS isbn ON CONFLICT DO NOTHING;
COMMIT;`,
  );
}

export function quitarObrasParaPaginar() {
  psql('ecommerce', `DELETE FROM catalogo.ediciones WHERE obra_id::text LIKE 'c0000000-%'; DELETE FROM catalogo.obras WHERE id::text LIKE 'c0000000-%';`);
}
