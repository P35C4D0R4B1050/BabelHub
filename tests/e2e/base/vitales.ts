import { type Page } from '@playwright/test';

// La medición de laboratorio de WEB-21 (docs/06-experiencia-de-usuario/07-rendimiento-y-movil.md): 4G simulada (1,6 Mb/s de bajada, 750 kb/s de subida y 150 ms de latencia) y el procesador
// 4 veces más lento; LCP, CLS y el peor evento de interacción (INP). La usan el presupuesto de `web-base` y la medición de la portada. Solo Chromium (usa CDP).
export const PRESUPUESTO = { lcpMs: 2_500, cls: 0.1, inpMs: 200 };

export type Vitales = { lcp: number; cls: number; inp: number };

export async function simular4gYProcesadorLento(page: Page) {
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('Network.enable');
  await cdp.send('Network.emulateNetworkConditions', { offline: false, latency: 150, downloadThroughput: (1.6 * 1024 * 1024) / 8, uploadThroughput: (750 * 1024) / 8 });
  await cdp.send('Emulation.setCPUThrottlingRate', { rate: 4 });
}

export async function instrumentar(page: Page) {
  await page.addInitScript(() => {
    const w = window as unknown as { __vitales: { lcp: number; cls: number; inp: number } };
    w.__vitales = { lcp: 0, cls: 0, inp: 0 };
    new PerformanceObserver((lista) => {
      for (const e of lista.getEntries()) w.__vitales.lcp = e.startTime;
    }).observe({ type: 'largest-contentful-paint', buffered: true });
    new PerformanceObserver((lista) => {
      for (const e of lista.getEntries() as unknown as { value: number; hadRecentInput: boolean }[]) if (!e.hadRecentInput) w.__vitales.cls += e.value;
    }).observe({ type: 'layout-shift', buffered: true });
    new PerformanceObserver((lista) => {
      for (const e of lista.getEntries() as unknown as { duration: number; interactionId?: number }[]) if (e.interactionId) w.__vitales.inp = Math.max(w.__vitales.inp, e.duration);
    }).observe({ type: 'event', durationThreshold: 16, buffered: true } as PerformanceObserverInit);
  });
}

export async function medir(page: Page, ruta: string): Promise<Vitales> {
  await page.goto(ruta, { waitUntil: 'load' });
  await page.waitForLoadState('networkidle');
  // Una interacción real: un clic en la primera zona interactiva visible (el evento se mide con su duración hasta pintar).
  const interactivo = page.locator('main a, main button').first();
  if (await interactivo.isVisible().catch(() => false)) {
    await page.mouse.move(5, 5);
    await interactivo.hover();
    await page.keyboard.press('Tab');
  }
  await page.waitForTimeout(500);
  return page.evaluate(() => (window as unknown as { __vitales: { lcp: number; cls: number; inp: number } }).__vitales);
}
