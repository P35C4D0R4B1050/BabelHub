import { test, expect, type Page } from '@playwright/test';
import { agregarAlCarrito, darLosDatosDeLaBoleta, EDICION_IMPRESA_DEL_ZORRO, ingresarComoClienteNuevo, ingresarComoPersonal, rutaDelPrimerPedido, sinViolacionesDeAccesibilidad, urlDeLaGestion } from '../pedidos/ayudas';

// Un cambio de precio de la administración y lo que ya se vendió (ecommerce-carrito-checkout CAR-49 y AC-CAR-42; ecommerce-pedidos PED-01 y AC-PED-01): el carrito y el checkout en edición siguen el precio vigente y piden confirmar el total nuevo (sin bucle);
// la compra que ya pasó al pago conserva el precio con el que se abrió el cobro hasta pagarse; y el pedido confirmado no cambia nunca. Pasarela: el simulador. Necesita el host de la tienda por HTTPS y el de la gestión (`entorno/arrancar-host.sh`) con datos
// sembrados (`sembrar-datos.sh --limpiar` antes). Cambia el precio de la edición sembrada y lo devuelve al final.
test.setTimeout(240_000);

const OBRA = 'a0000000-0000-0000-0000-000000000001';
const soles = (n: number) => `S/ ${n.toFixed(2).replace('.', ',')}`;

async function cambiarPrecio(page: Page, precio: number) {
  await page.goto(`${urlDeLaGestion}/administracion/obras/${OBRA}`);
  await page.locator('#i-precio').fill(precio.toFixed(2));
  const guardado = page.waitForResponse((r) => r.request().method() !== 'GET' && r.url().includes('/administracion/') && r.ok());
  // Al guardar, la pantalla se vuelve a cargar: se espera esa carga (la de la página ya abierta estaba cumplida) o el siguiente «goto» la pisaba.
  const recargada = page.waitForEvent('load');
  await page.getByRole('button', { name: 'Guardar precio' }).click();
  await guardado;
  await recargada;
}

const textoDe = async (page: Page, ruta: string) => {
  await page.goto(ruta);
  return (await page.locator('main').innerText()).replace(/\s+/g, ' ');
};

test('un cambio de precio sigue al carrito, se confirma en el checkout sin bucle, no toca el cobro abierto ni el pedido confirmado (AC-CAR-42, AC-PED-01)', async ({ page }) => {
  await ingresarComoClienteNuevo(page);
  await ingresarComoPersonal(page, 'administrador');
  await page.goto(`${urlDeLaGestion}/administracion/obras/${OBRA}`);
  const original = Number(await page.locator('#i-precio').inputValue());

  try {
    // En edición: el carrito sigue el precio vigente al instante.
    await agregarAlCarrito(page, EDICION_IMPRESA_DEL_ZORRO, 1);
    await page.getByRole('button', { name: 'Continuar con la compra' }).click();
    await expect(page).toHaveURL(/\/checkout$/);
    await cambiarPrecio(page, original + 10);
    expect(await textoDe(page, '/carrito'), 'el carrito muestra el precio vigente').toContain(soles(original + 10));

    // Pasar al pago con el total que vio antes: «El total cambió», y la pantalla ya muestra el total nuevo para confirmarlo (antes repetía el total viejo y el aviso sin salida).
    await page.goto('/checkout');
    await page.getByRole('button', { name: 'Elegir recojo' }).click();
    // Se espera la página con el recojo elegido: sin esperar, las casillas se marcaban a veces en la página anterior y salía «Revisa los datos».
    await expect(page.getByRole('heading', { name: 'Tus datos y aceptaciones' })).toBeVisible();
    for (const casilla of await page.getByRole('group', { name: 'Para continuar, acepta:' }).getByRole('checkbox').all()) {
      await casilla.check();
    }
    await darLosDatosDeLaBoleta(page);
    await page.getByRole('button', { name: /^Ir al pago/ }).click();
    await expect(page.getByRole('heading', { name: 'El total cambió' })).toBeVisible();
    await expect(page.getByRole('button', { name: `Ir al pago · ${soles(original + 10)}` }), 'el botón ya lleva el total nuevo').toBeVisible();
    await sinViolacionesDeAccesibilidad(page);
    await page.getByRole('button', { name: /^Ir al pago/ }).click();
    await expect(page).toHaveURL(/\/checkout\/pago/);
    await expect(page.getByText(`Total a pagar: ${soles(original + 10)}`)).toBeVisible();

    // Con el cobro abierto: un nuevo cambio no mueve lo que se cobrará (la pantalla de pago y el checkout conservan el total), aunque el carrito ya muestre el vigente.
    await cambiarPrecio(page, original + 20);
    expect(await textoDe(page, '/carrito')).toContain(soles(original + 20));
    expect(await textoDe(page, '/checkout')).toContain(`Total ${soles(original + 10)}`);
    await page.goto('/checkout/pago');
    await expect(page.getByText(`Total a pagar: ${soles(original + 10)}`)).toBeVisible();
    await page.getByLabel(/Identificador del medio de pago/).fill('tok_aprobado');
    await page.getByRole('button', { name: new RegExp(`^Pagar S/ ${(original + 10).toFixed(2).replace('.', ',')}`) }).click();
    await expect(page).toHaveURL(/\/checkout\/pago\/estado/);

    // Pagado: el pedido guarda el precio cobrado y no cambia con los cambios siguientes.
    const pedido = await rutaDelPrimerPedido(page);
    expect(await textoDe(page, pedido)).toContain(soles(original + 10));
    await cambiarPrecio(page, original + 30);
    const despues = await textoDe(page, pedido);
    expect(despues).toContain(soles(original + 10));
    expect(despues).not.toContain(soles(original + 30));
    expect(await textoDe(page, `/catalogo/obras/${OBRA}?edicion=impresa`), 'la ficha ya muestra el precio vigente para las compras nuevas').toContain(soles(original + 30));
  } finally {
    await cambiarPrecio(page, original);
  }
});
