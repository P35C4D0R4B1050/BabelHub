---
spec: ecommerce-comprobantes
estado: Draft
---

# Plan — Boletas y facturas de demostración con código QR

> Parte de la spec Approved. No agrega comportamiento. Decisiones en [`decisions.md`](decisions.md). Antes de programar, lee también `progress/ajustes-al-implementar.md` (incluida la sección 22: `Carrito` no referencia a `Web`) y las filas de esta spec en `progress/hallazgos.md`, que este plan resuelve.

## 1. Resumen técnico

Los datos del comprobante siguen el mismo camino que la compra (checkout → intención de pago → creación del pedido), con reglas de borrado propias. `Pedidos` es el dueño de los documentos: emite el comprobante en la transacción que crea el pedido, numera con una fila contadora por serie, y un trabajo propio emite las notas de los reembolsos completados que aún no la tienen. La interfaz web los pinta con el generador de códigos QR vigente. Sin módulo nuevo y sin servicios externos.

## 2. Capas afectadas

| Capa | Piezas nuevas o modificadas |
| :--- | :--- |
| **Dominio** | `Pedidos`: `Comprobante` y `NotaDeAnulacion` (inmutables salvo anonimizar), `DatosDelAdquirente` y sus reglas (nombre, DNI, carné, RUC con dígito verificador, razón social, dirección fiscal), `Serie` y número, `ImporteEnLetras`, filas de una nota, estado vigente o anulado y tope de las notas, quién puede ver. `Carrito` y `Pagos`: los datos del checkout y su copia congelada en la intención, con sus reglas de eliminación. `Plataforma`: tipo de entrada «anonimización de comprobante» del registro de supresiones. |
| **Aplicación** | `Carrito`: pide, valida por un puerto propio (que implementa `Pedidos`), guarda y elimina. `Pagos`: congela, entrega en la confirmación, elimina y expone `IReembolsosCompletados`. `Pedidos`: emisión dentro de la confirmación, `IComprobantesDelPedido`, trabajo de notas, depuración, anonimización por cancelación y a pedido, paso de restauración y alertas. `Identidad`: contrato de lectura de una solicitud sobre datos (cuenta, tipo y estado). `Plataforma`: puerto para reaplicar la anonimización de un comprobante. `Auditoria`: acciones de emisión, lectura y anonimización y motivos de alerta nuevos. |
| **Infraestructura** | `Pedidos`: tablas, repositorios, contador por serie, emisor y dirección de la tienda desde el entorno. `Carrito` y `Pagos`: columnas y consultas de borrado propias. `Plataforma`: la entrada nueva en el adaptador del registro. Texto nuevo de privacidad con su versión. |
| **Api** | Sin endpoints de integración. |
| **Web** | Paso de datos, documento imprimible, enlaces en los detalles del pedido, aviso «sin comprobante», verificación pública, notas pendientes, acción de anonimizar en la solicitud sobre datos, cabeceras y exclusión del código en registros y en Nginx. |
| **Shared** | Nada: el Inventario no participa. |

## 3. Modelo de datos

- `pedidos.series_de_comprobantes` (serie PK, último número). La emisión hace `UPDATE … SET ultimo = ultimo + 1 … RETURNING` dentro de la transacción del pedido: el bloqueo de la fila serializa y una transacción revertida no consume número (CPB-05).
- `pedidos.documentos` (id, pedido, tipo, serie, número único por serie, instante, total, código de verificación único, comprobante citado, identificador del reembolso, copia del emisor, datos del adquirente y código de cliente anulables, anonimizado en, anonimizado a pedido en, cierre en el registro de supresiones en) y `pedidos.lineas_de_documento` (copia fija). Único por pedido para comprobantes y por reembolso para notas. El rol de la aplicación no puede borrar y solo actualiza las columnas de anonimización y de cierre.
- `pedidos.notas_pendientes` (reembolso PK, pedido, completado en): entra al detectarse sin nota y sale en la transacción que la emite.
- `checkout` e `intención`: columnas anulables de los datos del comprobante, con la misma protección en reposo que el contacto de entrega (volumen y respaldos cifrados, CTL-28), sin cifrado por columna. La intención suma la marca «compra anterior», falsa por omisión; la migración la pone en verdadero en las que ya existen una sola vez, en el mismo paso que crea la columna, de modo que repetir las definiciones del esquema no vuelve a marcar (CPB-23).
- El código de cliente es los 12 primeros hexadecimales del identificador opaco de la cuenta, copiado en el documento.
- Los pedidos anteriores no reciben documentos: la migración no rellena nada.

## 4. Contratos

| Contrato | Dueño | Implementa | Uso |
| :--- | :--- | :--- | :--- |
| `IReglasDelComprobante` (puerto) | `Carrito` | `Pedidos`, sin estado | `Carrito` valida lo que `Pedidos` aceptará. `Carrito` no depende de `Pedidos`. |
| Confirmación de compra vigente | `Pagos` | `Pedidos` | Suma los datos del comprobante (opcionales) y la marca de compra anterior. |
| `IReembolsosCompletados` | `Pagos` | `Pagos` | Páginas por identificador de todos los reembolsos completados que no son compensaciones ni cobros sobrantes: identificador, pedido, líneas con importe, envío, importe y fecha de término. Sin datos de pago. |
| `IComprobantesDelPedido` | `Pedidos` | `Pedidos` | Documentos de un pedido para quien puede verlos, verificación por código sin datos, notas pendientes (solo administración central) y anonimización a pedido. |
| Lectura de una solicitud sobre datos | `Identidad` | `Identidad` | Cuenta, tipo y estado de la solicitud para `Pedidos`. |
| `IAplicadorDeAnonimizacionDeComprobante` (puerto) | `Plataforma` | `Pedidos` | Reaplicar al restaurar las anonimizaciones a pedido, de forma idempotente. |

Ninguna flecha nueva cierra ciclos: `Pedidos` → `Carrito` (por el puerto) y `Pedidos` → `Pagos`, `Identidad` y `Plataforma`; ni `Carrito` ni `Pagos` dependen de `Pedidos`. Se declaran en `docs/03-diseno-de-software/04-modulos-y-contratos.md` §1.1.

## 5. Concurrencia, transacciones e idempotencia

- **Emisión** en la transacción y la auditoría del pedido (CPB-04, CPB-21). Toda falla de emisión o de auditoría **lanza una excepción** (nunca el resultado «fallo», que compensa de inmediato): la compra queda aprobada, la retoma vigente reintenta y, agotado su plazo, compensa (CPB-06). El único por pedido hace inofensivos los avisos repetidos. Una compra no marcada como anterior que llegue sin datos tampoco crea el pedido.
- **Notas:** el trabajo periódico recorre en páginas `IReembolsosCompletados`, sin marca de tiempo, descarta los que ya tienen nota y los de pedidos sin comprobante, y anota el resto como pendientes; así un reembolso confirmado tarde se ve en la pasada siguiente. Cada reembolso que registra `Pagos` es una nota (CPB-19). La emisión bloquea el comprobante, comprueba que la suma no supere su total (CPB-20), copia los datos que el comprobante conserve y usa el único por reembolso; una falla no toca el reembolso y se reintenta. Pasadas 24 horas desde que el reembolso se completó, alerta (CPB-26).
- **Filas de la nota:** una por línea reembolsada, con número, ISBN y descripción copiados del comprobante y el importe reembolsado; cantidad = importe entre precio unitario si es exacto y, si no, 1 con el importe como precio; y una fila «Envío» con el importe único que registra `Pagos`, si lo hay.
- Anonimizar y emitir una nota bloquean la misma fila del comprobante: gana la primera y la otra ve su estado.

## 6. Seguridad y privacidad

- **Verificación:** `GET /comprobante/{codigo}` en la tienda, código de 128 bits de un generador criptográfico; respuesta idéntica para inexistente y mal formado; límites generales; permitida con textos o pasos pendientes. La dirección se forma con `BABELHUB__Comercio__UrlDeLaTienda`, nunca con la solicitud; la usan los dos procesos del E-commerce y fuera de Development y Test es obligatoria y `https`, o no arrancan.
- **Cabeceras** en la verificación y en el documento completo: `Cache-Control: no-store`, `X-Robots-Tag: noindex`, `Referrer-Policy: no-referrer`.
- **El código no entra en registros:** una sola función da la ruta registrable (la plantilla para `/comprobante`) y la usan todos los registros y eventos que hoy escriben la ruta (manejo de errores, denegaciones HTTP, textos pendientes, sesión web y límites); sin parámetro de retorno al ingresar. En `infra/nginx`, `location ~* ^/comprobante(/|$)` en cada servidor, con los límites vigentes, `access_log off` y `error_log /dev/null crit`. Pruebas con centinela: mayúsculas, 429, aplicación caída y error.
- **Documento completo:** alcance en la Aplicación; el personal pasa por la auditoría con fallo cerrado y por el presupuesto de lectura del contacto (200 por persona y hora, configurable en `Pedidos`, compartido), que al agotarse rechaza (CPB-29). Rechazos sin revelar existencia.
- **Datos del adquirente:** nunca en registros, errores, auditoría, avisos, búsquedas ni asistente (CPB-22). El paso de datos entra con sus campos en la lista cerrada de borradores.
- **Eliminación (CPB-27), con reglas y consultas propias que no dependen de que haya contacto de entrega** (recojo y digital incluidos):
  - checkout: al cancelar o reiniciar sin pago pendiente, a los 30 días de su última modificación, al cancelar o reemplazar la cuenta y cuando `Pagos` informa que la intención se completó o se resolvió sin pedido (un rechazo que admite reintento no la resuelve);
  - intención: en la misma transacción que la completa al emitirse; al rechazarse sin reintento, vencer, compensarse, cerrarse sin cobro o desvincularse sin pedido; a los 30 días de su creación; y al cancelar o reemplazar la cuenta;
  - un rechazo que admite reintento deja la intención abierta y conserva los datos, de modo que el reintento aprobado emite el comprobante; cancelar o reiniciar no los borra mientras haya un pago pendiente, y el tope de 30 días rige siempre; si no pueden borrarse, la cancelación o el reemplazo no se ejecutan.
- **Anonimización y restauración:**
  - por cancelación de cuenta: la hace la parte de `Pedidos` del aplicador de cancelación vigente, en la misma transacción; la reaplicación de la cuenta al restaurar vuelve a llamarla (PLA-19), y se prueba;
  - por plazo (dos años): depuración diaria idempotente, auditada, con reintento y alerta a las 24 horas, y registrada como paso de restauración de `Pedidos` (después de Identidad) (CPB-30);
  - a pedido (CPB-31): solo la administración central, comprobado en la Aplicación de `Pedidos`, sobre una solicitud de rectificación o cancelación (la supresión de IDE-26) abierta, y sobre un comprobante de un pedido de la cuenta que la presentó; agrega antes la intención al registro de supresiones (si no puede, no anonimiza), anonimiza comprobante, notas y código de cliente con su auditoría en la misma operación (si no puede auditar, no anonimiza) y deja el cierre, que un trabajo reintenta con alerta a las 24 horas. La entrada es de un tipo propio, `anonimizacion-de-comprobante`, con el identificador opaco del comprobante: comparte el formato, la verificación, el sello y la retención del registro (PLA-38), y al restaurar el reaplicador la entrega al puerto de `Pedidos` y no a Identidad. Las supresiones de cuenta de PLA-19 y PLA-37 no cambian y la entrada nueva nunca llega a `Identidad`. Al restaurar, si el comprobante no está en el respaldo (se emitió después), el puerto responde éxito sin efecto; una falla real impide abrir el servicio, como en una cuenta, y el informe distingue las intenciones sin cierre de comprobante. En `docs/05-seguridad/07-operacion-segura.md` e `infra/almacen/politicas.md` se anota que `Pedidos` también escribe en el registro y que una imagen anterior trata estas entradas como alteradas y no abre tras restaurar (falla cerrado; se tiene en cuenta al volver atrás). El proceso de gestión ya tiene la credencial del registro.
- **Emisor:** `BABELHUB__Comercio__RazonSocial` y `BABELHUB__Comercio__Ruc` en `ecommerce.env` y `ecommerce-gestion.env`; ausentes o vacíos, los textos de CPB-09; inválidos, no arrancan. Los ejemplos del repositorio van vacíos. Se documentan con la dirección de la tienda en `docs/05-seguridad/07-operacion-segura.md`.
- **Privacidad:** versión nueva de la política (CPB-28), publicada también en `identidad.versiones_de_textos` según `infra/README.md` y en el archivo de versiones de referencia. En el inventario: dirección de entrega copiada en la boleta; un RUC que empieza con 10 contiene un DNI; anonimización a pedido; tabla ARCO; fila del borrador con el paso de datos; y la entrada nueva del registro de supresiones. Amenaza AM53.

## 7. Pantallas

Según `prototype/ui-v3/pantallas/tienda-comprobante.html` y el paso de datos del checkout: elección boleta o factura que funciona sin guiones (el servidor valida la elegida); documento imprimible con hoja de estilos de impresión; enlaces desde el detalle del pedido en la tienda, la administración y el encargado, con «sin comprobante» cuando no lo hay; verificación pública; en la administración, sección «Notas pendientes» y acción «Anonimizar datos del comprobante» en el detalle de la solicitud sobre datos.

## 8. Estrategia de pruebas

| Criterio | Tipo de prueba | Dónde |
| :--- | :--- | :--- |
| AC-CPB-02, AC-CPB-08, AC-CPB-12, AC-CPB-19, AC-CPB-25 | Unitaria de Dominio | `tests/unit/BabelHub.Ecommerce.UnitTests` |
| AC-CPB-03 a AC-CPB-07, AC-CPB-09, AC-CPB-18, AC-CPB-21, AC-CPB-23, AC-CPB-26, AC-CPB-27, AC-CPB-30, AC-CPB-31 | Unitaria de Aplicación e integración con PostgreSQL: 50 pagos simultáneos, auditoría y registro de supresiones caídos, compra digital y de recojo, y restauración (cuenta, plazo y a pedido) | `tests/unit`, `tests/integration` |
| AC-CPB-10, AC-CPB-13 a AC-CPB-17, AC-CPB-22, AC-CPB-25, AC-CPB-28, AC-CPB-29 | Integración de la Api web: arranque, centinelas en registros y configuración de Nginx | `tests/integration` |
| AC-CPB-01, AC-CPB-11, AC-CPB-24 | E2E Playwright | `tests/e2e/pagos` y `tests/e2e/pedidos` |

## 9. Riesgos

| Riesgo | Mitigación |
| :--- | :--- |
| R01. Toca la compra, el camino crítico. | Los datos son opcionales hasta la tarea de activación (T21), que va después de la pantalla; pruebas de compra completas antes de fundir. |
| R02. El contador serializa las emisiones. | Volumen bajo y transacción corta; prueba de 50 simultáneas. |
| R03. Se solapa con paneles, indicadores, búsqueda e identidad visual en `Pedidos`, `Pagos` y vistas. | Empieza cuando esos carriles estén fundidos. |
| R04. Restaurar un respaldo puede reutilizar correlativos. | Residual declarado en la spec. |
| R05. El recorrido de reembolsos completados crece con el tiempo. | Páginas por identificador; volumen bajo; se mide y, si hace falta, se acota por fecha con solape. |

## 10. Verificación contra AGENTS.md

- [x] Dominio sin dependencias externas.
- [x] Puertos en Aplicación; adaptadores solo en Infraestructura.
- [x] Sin referencias entre servicios; módulos solo por contrato público y sin ciclos.
- [x] Alcance por sucursal comprobado en la Aplicación.
- [x] Sin secretos ni archivos digitales en repositorio o base de datos.
