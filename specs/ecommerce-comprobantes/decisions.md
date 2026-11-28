---
spec: ecommerce-comprobantes
---

# Decisiones locales — Comprobantes

| ID | Decisión | Motivo | Alternativa descartada | Enlace |
| :--- | :--- | :--- | :--- | :--- |
| D01 | Los documentos son del módulo `Pedidos`. | Se guardan junto al pedido y nacen en su transacción. | Módulo nuevo (cambia `AGENTS.md`); en `Pagos`. | DD-182, CPB-04 |
| D02 | Numeración con fila contadora por serie actualizada en la transacción. | Sin huecos ni repetidos; una secuencia de la base deja huecos al revertir. | Secuencia; calcular el máximo. | CPB-05, AC01 |
| D03 | Las notas las emite un trabajo de `Pedidos` que recorre los reembolsos completados sin nota, sin marca de tiempo. | No condiciona el reembolso, reintenta solo y no pierde confirmaciones tardías. | Que `Pagos` llame a `Pedidos` al completar; marcar «desde la última pasada». | CPB-19, CPB-26 |
| D04 | `Carrito` valida por un puerto propio que implementa `Pedidos`. | Una sola definición de las reglas sin ciclo. | Duplicar las reglas; que `Carrito` use un contrato de `Pedidos`. | Regla 13 |
| D05 | El código de verificación va en la ruta, que se excluye de registros por plantilla y en Nginx. | Un QR necesita una dirección completa. | Código en el fragmento (exige guiones). | CPB-13, CPB-17 |
| D06 | La anonimización a pedido tiene un tipo propio de entrada en el registro de supresiones; la de plazo se reaplica con la depuración y la de cuenta con la reaplicación vigente. | Cada una se reaplica tras restaurar sin anonimizar de más ni cambiar las supresiones de cuenta. | Anotar el comprobante como una cuenta; anonimizar la cuenta entera. | CPB-30, CPB-31, PLA-19 |
| D07 | Los datos del comprobante tienen la misma protección en reposo que el contacto, sin cifrado por columna. | Es la protección vigente de los datos personales de la compra (CTL-28). | Cifrador y rotación de claves solo para estos campos. | CTL-28 |
| D08 | Borrado propio de los datos en checkout e intención, independiente del contacto. | El contacto solo existe a domicilio. | Reutilizar la liberación del contacto. | CPB-27 |
| D09 | La exigencia de los datos se activa en la última tarea, tras la pantalla. | Cada commit compila y las compras siguen funcionando durante el desarrollo. | Exigirlos desde el primer contrato. | R01 |
