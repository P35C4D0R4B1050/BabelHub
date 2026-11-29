---
spec: web-ficha-ampliada
estado: Draft
---

# Plan — Detalles del libro en la ficha

> Parte de la spec. No agrega comportamiento. Decisiones en [`decisions.md`](decisions.md). Antes de programar, lee también `progress/ajustes-al-implementar.md`.

## 1. Resumen técnico

Un objeto de valor `DatosDeEdicion` (datos opcionales; las dimensiones son un par) que valida los límites y pertenece a `Edicion`. Los casos de uso vigentes de alta y edición lo reciben; la ficha lo pinta. Sin casos de uso, rutas, módulos ni dependencias nuevas.

## 2. Capas afectadas

| Capa | Piezas nuevas o modificadas |
| :--- | :--- |
| **Dominio** (`Catalogo`) | `DatosDeEdicion` con su fábrica validadora (el año máximo llega como argumento, calculado con `IReloj` en hora de Lima); `Edicion` y `Obra` lo guardan, informan los campos cambiados y rechazan datos físicos en digitales. |
| **Aplicación** (`Catalogo`) | Entrada opcional en el alta y la edición (ausente: conservar; presente: reemplazar), validación, auditoría con nombres de campos y los datos en los modelos de lectura de la ficha y la administración. |
| **Infraestructura** | Columnas anulables en la tabla de ediciones, migración, lectura y escritura. |
| **Api** | Los campos en las entradas vigentes de la administración, opcionales y compatibles. |
| **Web** | Campos en el alta y la edición de `Areas/Admin`; bloque «Detalles del libro» en la ficha (`Areas/Tienda`), lista de definiciones sin guiones. |
| **Shared** | Nada. |

## 3. Modelo de datos

Una migración agrega a la tabla de ediciones del esquema del Catálogo las columnas anulables `paginas`, `encuadernacion`, `alto_cm numeric(4,1)`, `ancho_cm numeric(4,1)`, `peso_g`, `idioma`, `anio` y `coleccion`, con restricciones de rango, longitud, pareja de dimensiones y «sin datos físicos en digitales». No toca filas existentes ni necesita relleno; la versión anterior sigue funcionando con las columnas nuevas.

## 4. Contratos

Los contratos públicos del Catálogo de alta, edición y lectura ganan un registro opcional de datos adicionales. Ningún contrato entre servicios cambia y el Inventario no se toca.

## 5. Concurrencia, transacciones e idempotencia

La concurrencia optimista por versión de la obra y la auditoría en la misma transacción de los casos de uso vigentes.

## 6. Seguridad y alcance

Solo la administración central escribe (autorizador vigente; formularios con la protección antifalsificación vigente). Textos con límite, sin caracteres de control ni de dirección de texto, codificados al mostrarse. Sin datos personales.

## 7. Pantallas

Ficha: bloque «Detalles del libro» que reemplaza la lista actual de ISBN y editorial, una sublista por edición mostrada. Administración: un grupo «Detalles del libro (opcional)» en cada formulario de edición; los campos físicos solo en la impresa.

## 8. Estrategia de pruebas

| Criterio | Tipo de prueba | Dónde |
| :--- | :--- | :--- |
| AC-FIC-01, AC-FIC-02, AC-FIC-03, AC-FIC-04 | Unitaria de dominio y aplicación | `tests/unit/BabelHub.Ecommerce.UnitTests/Catalogo` |
| AC-FIC-01, AC-FIC-05, AC-FIC-06 | Integración con PostgreSQL y la web | `tests/integration` |
| AC-FIC-06 | Comprobación en el navegador a 375 y 1366 píxeles en ambos temas | sesión de implementación |

## 9. Riesgos

| Riesgo | Mitigación |
| :--- | :--- |
| R01. Un formulario que no envía el grupo borra datos. | La ausencia del grupo conserva; solo el grupo presente reemplaza (AC-FIC-04). |

## 10. Verificación contra AGENTS.md

- [x] Dominio sin dependencias externas.
- [x] Persistencia solo en Infraestructura; la web llama a los contratos del módulo.
- [x] Sin referencias entre servicios.
- [x] Auditoría en la misma transacción.
- [x] Sin secretos ni archivos en el repositorio.
