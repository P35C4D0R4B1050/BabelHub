---
spec: web-busqueda-en-listas
---

# Decisiones locales — Búsqueda en listas

| ID | Decisión | Motivo | Alternativa descartada | Enlace |
| :--- | :--- | :--- | :--- | :--- |
| D01 | Cada módulo busca y autoriza en sus propios datos; las reglas de texto son de `Plataforma`; `Web` compone sugerencias y las listas de gestión. | Respeta el alcance y los esquemas de cada módulo. | Un índice central de búsqueda. | Regla 13 |
| D02 | Sin motor externo: consultas de la base con comparación sin tildes. | El volumen es pequeño y el Catálogo ya lo hace así. | Un servicio de búsqueda. | RNF12 |
| D03 | Un componente común con formulario normal y un guion propio para las sugerencias. | Funciona sin guiones y respeta la política de contenido. | Una biblioteca de autocompletado externa. | BUS-09 |
| D04 | El título que una lista no guarda se resuelve por quien ya lo conoce: el Catálogo para el Inventario y la Biblioteca (sin truncar en esta), y las líneas de Pedidos para Devoluciones. | Ningún módulo copia títulos solo para buscar ni se truncan listas del E-commerce. | Copiar títulos en cada módulo. | Regla 13 |
| D05 | Las sugerencias tienen su propia política de límite, fuera de los límites generales en ambos servicios, con operación propia en el Inventario; el tope previo y el de Nginx las siguen contando. | DD-195; una marca en el listado permitiría eludir el límite general. | Contarlas en ambos; marcar la consulta del listado. | BUS-22, SEG-05, SEG-18 |
| D06 | Usuarios pagina por `POST` con cursor opaco. | El correo no puede ir en la dirección. | Cursor con el correo. | BUS-13 |
| D07 | La auditoría de la consulta de clientes va en el caso de uso de `Identidad`, con la cuenta como objeto afectado. | Cubre cualquier entrada a la lista, falla cerrado y la cancelación de la cuenta anonimiza el registro. | Auditar en la web; guardar el identificador en el detalle. | BUS-27, BUS-28, DD-198, AUD-19 |
