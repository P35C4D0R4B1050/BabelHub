---
spec: ecommerce-indicadores
---

# Decisiones locales — Indicadores

| ID | Decisión | Motivo | Alternativa descartada | Enlace |
| :--- | :--- | :--- | :--- | :--- |
| D01 | Cada módulo entrega sus filas y `Web` las compone; no hay módulo nuevo. | Ningún módulo lee el esquema de otro y la lista de módulos no cambia. | Un módulo «Indicadores» (cambia `AGENTS.md`); consultas cruzadas en una sola base. | Reglas 9 y 13 |
| D02 | Las cifras se calculan al pedirlas. | El volumen es pequeño y evita datos desactualizados y tablas de resumen. | Tablas materializadas. | Sin sobreingeniería |
| D03 | El plazo de 10 segundos por grupo se aplica cancelando la consulta. | Es el que fija KPI-23 y libera la base al vencer. | Cortar solo la respuesta. | KPI-23, SEG-14 |
| D04 | El periodo de las ventas lo fija el instante de aprobación que conserva Pagos; Pedidos suma los pedidos de esos cobros. | El pedido puede crearse después de la aprobación y cruzar la medianoche. | Usar la fecha de creación del pedido; copiar el instante en una columna nueva. | KPI-04, PED-01 |
| D05 | El resumen de traslados es una operación del Inventario. | Contar con el listado paginado exigiría recorrer todo. | Recorrer páginas desde el E-commerce. | Contratos v1 |
| D06 | La agregación es de funciones puras de Dominio que reutilizan la atribución y la derivación de estado vigentes. | Una consulta que agrupe por su cuenta duplicaría PED-20 y fallaría en el recojo antiguo. | Agrupar en la base. | Regla 7, PED-20, PED-43 |
| D07 | Pagos comprueba solo el rol; el filtro por sucursal de los reembolsos lo pone Pedidos al clasificar las líneas. | Pagos no conoce sucursales. | Copiar la sucursal en Pagos. | Regla 13, KPI-02 |
