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
- **No probado:** E2E de Playwright (los tres recorridos que cambian a `selectOption`) y el resto de la integración: Docker estaba apagado.

## Pendiente / siguiente
- Correr la batería con Docker o en la integración continua del PR.
