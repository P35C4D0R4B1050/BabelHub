import { deflateSync } from 'node:zlib';
import { test, expect } from '@playwright/test';
import { clave, ingresarComoPersonal, sinViolacionesDeAccesibilidad, urlDeLaGestion } from '../pedidos/ayudas';

// La portada en el formulario de la obra de la administración (ecommerce-catalogo CAT-01 y CAT-16; AC-CAT-12): la imagen actual se ve en el host de gestión (la ruta `/portadas/{huella}` existe allí, no solo en la tienda) y «Reemplazar la
// portada» muestra la vista previa antes de guardar. Necesita el host de la gestión (`E2E_TLS=1 E2E_HOST=gestion entorno/arrancar-host.sh ecommerce`) y un almacén de objetos S3 local para el Catálogo (rustfs con los contenedores `libros` y
// `portadas`; `BABELHUB__Almacen__Catalogo__Endpoint` del archivo de entorno apuntando a él). Se omite sin `E2E_ALMACEN_LOCAL=1`: con el almacén inválido del entorno por defecto la subida de una portada no puede completarse.
//   E2E_BASE_URL=https://localhost:8443  E2E_GESTION_URL=https://localhost:8444  E2E_ALMACEN_LOCAL=1
test.describe.configure({ mode: 'serial' });
test.setTimeout(120_000);
test.skip(!clave || process.env.E2E_ALMACEN_LOCAL !== '1', 'Falta el sembrador de sesiones (BABELHUB__Sembrador__Clave) o E2E_ALMACEN_LOCAL=1 (almacén S3 local del Catálogo)');

const OBRA = 'a0000000-0000-0000-0000-000000000001';

// Un PNG válido de 60 x 90 píxeles de un solo color, armado a mano (sin archivos en el repositorio): firma, IHDR, IDAT con la imagen comprimida e IEND.
function png(rojo: number, verde: number, azul: number): Buffer {
  const ancho = 60;
  const alto = 90;
  const crc = (datos: Buffer): number => {
    let c = ~0;
    for (const b of datos) {
      c ^= b;
      for (let k = 0; k < 8; k++) c = (c >>> 1) ^ (0xedb88320 & -(c & 1));
    }
    return ~c >>> 0;
  };
  const trozo = (tipo: string, datos: Buffer): Buffer => {
    const cuerpo = Buffer.concat([Buffer.from(tipo, 'ascii'), datos]);
    const cabecera = Buffer.alloc(4);
    cabecera.writeUInt32BE(datos.length);
    const suma = Buffer.alloc(4);
    suma.writeUInt32BE(crc(cuerpo));
    return Buffer.concat([cabecera, cuerpo, suma]);
  };
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(ancho, 0);
  ihdr.writeUInt32BE(alto, 4);
  ihdr[8] = 8; // profundidad
  ihdr[9] = 2; // RGB
  const fila = Buffer.concat([Buffer.from([0]), Buffer.from(Array.from({ length: ancho }, () => [rojo, verde, azul]).flat())]);
  const imagen = deflateSync(Buffer.concat(Array.from({ length: alto }, () => fila)));
  return Buffer.concat([Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]), trozo('IHDR', ihdr), trozo('IDAT', imagen), trozo('IEND', Buffer.alloc(0))]);
}

test('la portada de la obra se ve en el formulario de la gestión y «Reemplazar la portada» muestra la vista previa (AC-CAT-12)', async ({ page }) => {
  await ingresarComoPersonal(page, 'administrador');
  await page.goto(`${urlDeLaGestion}/administracion/obras/${OBRA}`);
  const actual = page.locator('.bh-portada img').first();
  const entrada = page.getByLabel('Reemplazar la portada (opcional)');
  await expect(entrada).toBeVisible();
  // Sin ninguna elegida no hay vista previa.
  await expect(page.locator('[data-bh-vista-previa-caja]')).toBeHidden();

  // Elegir una imagen muestra la vista previa en el momento, sin salir de la página ni enviar nada; la imagen de datos cumple la política de contenido (img-src 'self' data:).
  const violaciones: string[] = [];
  page.on('console', (m) => m.text().includes('Content Security Policy') && violaciones.push(m.text()));
  const envios: string[] = [];
  page.on('request', (r) => r.method() === 'POST' && envios.push(r.url()));
  await entrada.setInputFiles({ name: 'portada-nueva.png', mimeType: 'image/png', buffer: png(200, 60, 40) });
  const previa = page.getByAltText('Vista previa de la portada nueva');
  await expect(previa).toBeVisible();
  await expect.poll(() => previa.evaluate((i: HTMLImageElement) => i.naturalWidth)).toBe(60);
  await expect(page.getByText('Así se verá la portada nueva. Todavía no se guardó.')).toBeVisible();
  expect(envios, 'elegir el archivo no envía nada').toEqual([]);
  expect(violaciones, 'sin violaciones de la política de contenido').toEqual([]);
  await sinViolacionesDeAccesibilidad(page);

  // Un archivo que no es una de las tres imágenes no muestra vista previa (el servidor lo rechazaría al guardar).
  await entrada.setInputFiles({ name: 'notas.txt', mimeType: 'text/plain', buffer: Buffer.from('no es una imagen') });
  await expect(page.locator('[data-bh-vista-previa-caja]')).toBeHidden();

  // Guardar con la imagen nueva: al recargar, la portada actual del formulario ya no está rota (la ruta de las portadas existe en el host de la gestión) y es la nueva.
  await entrada.setInputFiles({ name: 'portada-nueva.png', mimeType: 'image/png', buffer: png(200, 60, 40) });
  const guardado = page.waitForResponse((r) => r.request().method() !== 'GET' && r.url().includes(`/administracion/obras/${OBRA}`) && r.ok(), { timeout: 30_000 });
  await page.locator('form').filter({ has: entrada }).getByRole('button', { name: 'Guardar cambios' }).click();
  await guardado;
  await page.waitForLoadState('load');
  await page.goto(`${urlDeLaGestion}/administracion/obras/${OBRA}`);
  await expect(actual).toBeVisible();
  await expect.poll(() => actual.evaluate((i: HTMLImageElement) => i.naturalWidth), { message: 'la portada actual del formulario no está rota' }).toBe(60);
  const origen = await actual.evaluate((i: HTMLImageElement) => i.currentSrc);
  expect(origen).toMatch(/\/portadas\/[0-9a-f]{64}$/);
  const respuesta = await page.request.get(origen);
  expect(respuesta.status()).toBe(200);
  expect(respuesta.headers()['content-type']).toBe('image/png');
  expect(respuesta.headers()['x-content-type-options']).toBe('nosniff');
});
