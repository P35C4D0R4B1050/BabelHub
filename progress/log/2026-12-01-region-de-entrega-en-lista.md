# 2026-12-01 — La región de entrega se elige de una lista

**Carril de desarrollo** (por encargo de la coordinación). Rama `claude/region-lista-732946`, sobre `ae6f9fe7` (`v0.1.5`).

## Qué se hizo
- El campo «Región» del despacho a domicilio era texto libre y solo servía con el identificador exacto. Ahora es una lista con las regiones de las sucursales del Inventario (las mismas contra las que valida `ElegirEntrega`), con el nombre en español y el identificador como valor. Corrección sin cambio de spec (plan de `ecommerce-carrito-checkout`, ruta «Elegir entrega» y R05).
- Sin la lista, la tarjeta de domicilio dice que no está disponible, ofrece reintentar y no deja elegirlo.
- El error de campo vacío dice «Elige la región de entrega.».
- La pantalla en edición con impresos consulta una vez más `sucursales.listar`.
- Fuera de alcance, por decisión de la persona: cascada provincia/distrito y direcciones guardadas. El formulario de sucursales de Admin no cambió.

## Qué se probó de verdad y qué no
- **Probado:** `dotnet build BabelHub.sln -warnaserror` sin avisos; unitarias del E-commerce (6317), arquitectura (307), integración de las pantallas del carrito y del checkout (44) y del borrador de la entrega (2); `SpecCheck` sin errores ni avisos.
- **Navegador:** la pantalla generada por las pruebas, con la hoja de estilos real, en claro, oscuro y teléfono (lista, error y sin lista). No fue la aplicación en marcha.
- **Con Docker (después del commit `292e8a99`):** integración con filtro de carrito y checkout, 317 de 317. Playwright de `carrito/carrito-sembrado` y los cinco de `pedidos/`, en escritorio, teléfono y WebKit, con un entorno aislado (`bhregion`, ya apagado y borrado): 78 de 78 pasan, `carrito-sembrado` en escritorio y teléfono al repetirlo.
- **Fallo ajeno al cambio:** en un entorno recién creado, la primera compra (CAR-15, recojo) se rechaza con «Cambió la disponibilidad o el plazo»: la reserva recibe 401 del Inventario. Se repitió al recrear el entorno. Causa probable: el Inventario arranca antes de que el sembrador cree la primera clave de firma (lo advierte `tests/e2e/README.md`). No se cambió ninguna prueba.
- **No probado:** la batería completa de integración y de Playwright, y Firefox (no inicia en este equipo). Ningún flujo de `.github/workflows` ejecuta Playwright.

## Pendiente / siguiente
- Decidir si se anota como hallazgo el fallo de la primera corrida en un entorno nuevo.
