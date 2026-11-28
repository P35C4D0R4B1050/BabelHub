---
spec: web-paneles-de-gestion
---

# Decisiones locales — Pantallas de gestión

| ID | Decisión | Motivo | Alternativa descartada | Enlace |
| :--- | :--- | :--- | :--- | :--- |
| D01 | La composición de las pantallas (resumen, alertas, títulos junto a cifras, sucursales con encargado) son casos de uso del módulo `Web` de la Aplicación, que dependen de los contratos públicos de Pedidos, Catálogo e Identidad y del puerto de gestión del Inventario. | La Presentación no contiene reglas (regla 4) y las definiciones deben probarse sin interfaz. `Web` ya es el módulo de la interfaz. | Componer en los controladores; un módulo nuevo (obliga a ampliar la lista de módulos). | AD02, regla 13 |
| D02 | Puerto nuevo `IClienteDeGestionDelInventario` en la raíz de `Plataforma`, con su adaptador, en lugar de ampliar `IClienteDelInventario`. | Son operaciones de personal con un solo consumidor; separarlo permite trabajar en paralelo sin tocar el puerto de compra y sus dobles. | Un puerto único cada vez más grande. | D01 de `ecommerce-catalogo` |
| D03 | Las unidades vendidas por edición salen de la misma función que la cifra de la sucursal. | PNL-09 exige que sumen igual. | Una segunda consulta con su propia regla. | FUE-21, SEL-46 |
| D04 | Las unidades por edición viajan en `ExistenciaDto`, sin operación nueva. | La pantalla ya pide existencias de esas ediciones; una ida menos. | Operación `unidades-vendidas` por edición. | Contratos v1 |
| D05 | Entrantes y salientes se piden con `codigoDeDestino` y `codigoDeOrigen` de la propia sucursal. | Reutiliza el listado y su alcance. | Parámetro de dirección. | TRA-09 |
| D06 | La clave de idempotencia del ajuste es aleatoria, va en el campo oculto `envio` sin firma y se cambia solo ante la lista cerrada de rechazos definitivos de `plan.md` §5. | El Inventario la acota por usuario y operación (AJU-22): solo permite repetir lo propio. | Token firmado como el de ingresos. | AJU-22 |
| D07 | Las vistas de inventario y ajustes sirven a dos rutas (sucursal y administración). | La misma pantalla con distinto menú; las áreas por rol no cambian. | Dar a la administración acceso al área Sucursal. | WEB-02 |
| D08 | El número de pedido de PNL-28 se pide a Pedidos en lote y sin registrar denegaciones por los no visibles. | No es un intento de la persona: es la pantalla filtrando. | Pedirlos uno a uno. | PED-41, AUD-05 |
| D09 | El borrador se liga a su recurso con el campo `recurso` y no se restaura sobre otro. | La plantilla de ruta no distingue sucursal ni traslado. | Una plantilla por recurso (la lista es cerrada). | WEB-25 |
