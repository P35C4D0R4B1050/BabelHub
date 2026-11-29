import { expect, test, type Page } from '@playwright/test';
import { clave, ingresarComoClienteNuevo, ingresarComoPersonal, urlDeLaGestion } from '../pedidos/ayudas';
import {
  abrirElEmbudo,
  buscador,
  campoDeBusqueda,
  recorrerLaLista,
  resumenDelEmbudo,
  revisarAccesibilidadDeLaLista,
  type Lista,
} from '../base/ayudas-de-busqueda';

// web-busqueda-en-listas T21: las listas de la cuenta, la sucursal, logística y la administración, con y sin guiones, en ambos temas y a 375 px, y Usuarios sin datos en ninguna dirección.
// Mismo entorno que `catalogo/busqueda-del-catalogo.spec.ts`; no necesita filas propias: una búsqueda sin coincidencias y un filtro se comprueban también sobre una lista vacía.

const listasDeLaCuenta: Lista[] = [
  { ruta: '/cuenta/pedidos', conTexto: true, filtro: { nombre: 'estado' } },
  { ruta: '/biblioteca', conTexto: true, filtro: { nombre: 'formato' } },
  { ruta: '/cuenta/devoluciones', conTexto: true, filtro: { nombre: 'tipo' } },
  { ruta: '/reclamaciones/mis-hojas', conTexto: true, filtro: { nombre: 'tipo' } },
  { ruta: '/cuenta/solicitudes', conTexto: false, filtro: { nombre: 'tipo' } },
];

const listasDeLaSucursal: Lista[] = [
  { ruta: '/sucursal/ayacucho/pedidos', conTexto: true, filtro: { nombre: 'estado' } },
  { ruta: '/sucursal/ayacucho/devoluciones', conTexto: true, filtro: { nombre: 'tipo' } },
  { ruta: '/sucursal/ayacucho/inventario', conTexto: true, filtro: { nombre: 'estado' } },
  { ruta: '/sucursal/ayacucho/ajustes', conTexto: true, filtro: { nombre: 'motivo' } },
  { ruta: '/sucursal/ayacucho/traslados', conTexto: true, filtro: { nombre: 'estado' } },
];

const listasDeLogistica: Lista[] = [
  { ruta: '/logistica/envios', conTexto: true, filtro: { nombre: 'estado' } },
  { ruta: '/logistica/pedidos', conTexto: true, filtro: { nombre: 'estado' } },
  { ruta: '/logistica/traslados', conTexto: true, filtro: { nombre: 'origen' } },
];

const listasDeLaAdministracion: Lista[] = [
  { ruta: '/administracion/pedidos', conTexto: true, filtro: { nombre: 'estado' } },
  { ruta: '/administracion/pedidos/operaciones-fallidas', conTexto: true, filtro: { nombre: 'operacion' } },
  { ruta: '/administracion/devoluciones', conTexto: true, filtro: { nombre: 'tipo' } },
  { ruta: '/administracion/reembolsos', conTexto: true, filtro: { nombre: 'estado' } },
  { ruta: '/administracion/reclamaciones', conTexto: true, filtro: { nombre: 'tipo' } },
  { ruta: '/administracion/solicitudes', conTexto: false, filtro: { nombre: 'tipo' } },
  { ruta: '/administracion/biblioteca/ayudas', conTexto: true, filtro: { nombre: 'estado' } },
  { ruta: '/administracion/obras', conTexto: true, filtro: { nombre: 'formato' } },
  { ruta: '/administracion/costos-de-envio', conTexto: true },
  { ruta: '/administracion/sucursales', conTexto: true },
  { ruta: '/administracion/rutas', conTexto: true, filtro: { nombre: 'origen' } },
  { ruta: '/administracion/alertas', conTexto: false, filtro: { nombre: 'estado' } },
  { ruta: '/administracion/auditoria', conTexto: false, filtro: { nombre: 'accion', escribir: 'accion-inexistente' } },
];

type Grupo = { nombre: string; base: 'tienda' | 'gestion'; listas: Lista[]; ingresar: (page: Page) => Promise<void> };

const grupos: Grupo[] = [
  { nombre: 'la cuenta del cliente', base: 'tienda', listas: listasDeLaCuenta, ingresar: ingresarComoClienteNuevo },
  { nombre: 'la sucursal', base: 'gestion', listas: listasDeLaSucursal, ingresar: (page) => ingresarComoPersonal(page, 'encargado', 'ayacucho') },
  { nombre: 'logística', base: 'gestion', listas: listasDeLogistica, ingresar: (page) => ingresarComoPersonal(page, 'logistica') },
  { nombre: 'la administración', base: 'gestion', listas: listasDeLaAdministracion, ingresar: (page) => ingresarComoPersonal(page, 'administrador') },
];

const ir = (page: Page, grupo: Grupo) => (ruta: string) => page.goto(grupo.base === 'gestion' ? `${urlDeLaGestion}${ruta}` : ruta);

test.describe.configure({ mode: 'serial' });
test.skip(!clave, 'Falta BABELHUB__Sembrador__Clave (entorno E2E local con el sembrador de sesiones)');

for (const grupo of grupos) {
  for (const conGuiones of [false, true]) {
    const como = conGuiones ? 'con guiones' : 'sin guiones';
    test.describe(`Listas de ${grupo.nombre} ${como}`, () => {
      test.use({ javaScriptEnabled: conGuiones });

      test(`AC-BUS-01, AC-BUS-04, AC-BUS-06, AC-BUS-09: en las listas de ${grupo.nombre} se busca, se filtra y se quita ${como}`, async ({ page }) => {
        test.setTimeout(180_000);
        await grupo.ingresar(page);
        for (const lista of grupo.listas) {
          await test.step(lista.ruta, async () => {
            if (!conGuiones) {
              await recorrerLaLista(page, lista, ir(page, grupo));
              return;
            }

            // Con guiones el recorrido es el mismo; las sugerencias se prueban en el catálogo.
            await ir(page, grupo)(lista.ruta);
            await expect(buscador(page), lista.ruta).toHaveCount(1);
            if (lista.conTexto) await expect(campoDeBusqueda(page), lista.ruta).toBeVisible();
            if (lista.filtro) {
              await abrirElEmbudo(page);
              await expect(resumenDelEmbudo(page)).toContainText('ninguno aplicado');
              await expect(buscador(page).locator(`[name="${lista.filtro.nombre}"]`), lista.ruta).toBeVisible();
            }
          });
        }
      });
    });
  }

  test.describe(`Accesibilidad de las listas de ${grupo.nombre}`, () => {
    test.skip(({ isMobile }) => !!isMobile, 'Los anchos se fijan aquí.');

    for (const tema of ['babelhub', 'babelhub-dark']) {
      for (const ancho of [1280, 375]) {
        test(`AC-BUS-18: listas de ${grupo.nombre}, tema ${tema}, ${ancho} px`, async ({ page, baseURL }) => {
          test.setTimeout(240_000);
          await page.setViewportSize({ width: ancho, height: 900 });
          await grupo.ingresar(page);
          // La cookie del tema vale para los dos hosts: comparten el nombre `localhost`.
          await page.context().addCookies([{ name: 'bh-tema', value: tema, url: grupo.base === 'gestion' ? urlDeLaGestion : baseURL! }]);
          for (const lista of grupo.listas) {
            await test.step(lista.ruta, async () => {
              await ir(page, grupo)(lista.conTexto ? `${lista.ruta}?q=zzqx` : lista.ruta);
              await expect(page.locator('html')).toHaveAttribute('data-theme', tema);
              await revisarAccesibilidadDeLaLista(page, lista.ruta);
            });
          }
        });
      }
    }
  });
}

for (const conGuiones of [false, true]) {
  const como = conGuiones ? 'con guiones' : 'sin guiones';
  test.describe(`Usuarios ${como}`, () => {
    test.use({ javaScriptEnabled: conGuiones });

    test(`AC-BUS-13: ${como}, buscar y filtrar usuarios no deja el nombre ni el correo en ninguna dirección`, async ({ page }) => {
      const correo = 'persona.ficticia@example.com';
      const direcciones: string[] = [];
      page.on('request', (solicitud) => direcciones.push(solicitud.url()));
      await ingresarComoPersonal(page, 'administrador');
      const ruta = `${urlDeLaGestion}/administracion/usuarios`;
      await page.goto(ruta);
      await expect(campoDeBusqueda(page)).toHaveAttribute('autocomplete', 'off');

      await campoDeBusqueda(page).fill(correo);
      await buscador(page).getByRole('button', { name: 'Buscar', exact: true }).click();
      await expect(campoDeBusqueda(page)).toHaveValue(correo);
      await expect(page).toHaveURL(ruta);

      await abrirElEmbudo(page);
      await buscador(page).locator('[name="rol"]').selectOption({ index: 1 });
      await buscador(page).getByRole('button', { name: 'Aplicar filtros' }).click();
      await expect(resumenDelEmbudo(page)).toContainText('1 aplicado');
      await expect(campoDeBusqueda(page)).toHaveValue(correo);
      await expect(page).toHaveURL(ruta);
      const enlaces = await page.locator('a[href]').evaluateAll((a) => a.map((x) => x.getAttribute('href')!));
      expect(enlaces.filter((e) => /persona\.ficticia|%40|@/.test(e) && !e.startsWith('mailto:'))).toEqual([]);

      // Abrir de nuevo la pantalla por su dirección: sin texto ni filtro.
      await page.goto(ruta);
      await expect(campoDeBusqueda(page)).toHaveValue('');
      await expect(resumenDelEmbudo(page)).toContainText('ninguno aplicado');
      expect(direcciones.filter((u) => u.includes('persona.ficticia') || u.includes('%40'))).toEqual([]);
    });
  });
}
