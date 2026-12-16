# n8n

Aquí se versionan los flujos de n8n exportados (JSON) que reciben los avisos del E-commerce y los envían por Evolution API (AD16, `transversal-notificaciones`). **No se guardan credenciales ni números reales.**

## `flujo-de-avisos.json`

El flujo `BabelHub - Avisos por WhatsApp`:

1. **Webhook** `POST /webhook/babelhub-avisos` (solo la red interna: el puerto 5678 se publica en `127.0.0.1` y no sale por el túnel).
2. **Verificar** (NOT-12): comprueba la firma HMAC-SHA256 de `{marca}.POST./webhook/babelhub-avisos.{cuerpo}` con la clave del **sentido saliente** (`BABELHUB_FIRMA_DE_AVISOS`, la misma que el servicio tiene en `BABELHUB__Notificaciones__N8n__ClaveSaliente`), la marca de tiempo (5 minutos), la forma del cuerpo, que la plantilla exista y que cada campo esté en la lista de esa plantilla. Lo no verificable responde 401 o 400 y no envía nada: sin esta verificación el webhook sería un relé abierto de WhatsApp.
3. **Duplicados**: un `avisoId` ya entregado responde `200 {"estado":"aceptado","duplicado":true}` y vuelve a emitir el estado `entregado`; un `avisoId` cuyo envío falló **sí** se envía de nuevo. Se guarda solo el identificador (nunca el número) por 48 horas, en los datos estáticos del flujo.
4. **Armar mensaje**: las **plantillas versionadas** viven en el nodo `Verificar` (constante `PLANTILLAS`). Para cambiar un texto se edita ahí, se exporta de nuevo este archivo y **no se toca el servicio** (NOT-10); un campo nuevo exige antes agregarlo al catálogo del Dominio (`CatalogoDePlantillas`).
5. **Enviar por Evolution** con la credencial `Evolution API (apikey)` de n8n (tipo *Header Auth*, cabecera `apikey`): la llave se crea en n8n y **nunca** va en este archivo.
6. **Estado de entrega firmado**: `POST {ECOMMERCE_URL}/api/ecommerce/v1/integraciones/n8n/estados` con `X-Marca-De-Tiempo` y `X-Firma` (`sha256=` + HMAC sobre `{marca}.{cuerpo}`) con la clave del **sentido entrante** (`BABELHUB_FIRMA_DE_ESTADOS`, igual a `BABELHUB__Integraciones__n8n__Secreto` del servicio). Solo ese estado marca un aviso como enviado; el `200` de la llamada del servicio significa «aceptado».

Una verificación de CI (`FlujoDeN8nTests`) lee este archivo y falla si una plantilla usa un campo que no está en su lista ni en el catálogo del Dominio, si falta una plantilla del catálogo, si un texto lleva un enlace o un dato que no debe salir, o si hay un secreto incrustado.

## Variables de `n8n.env`

| Variable | Qué es |
| :--- | :--- |
| `BABELHUB_FIRMA_DE_AVISOS` | La clave que **verifica** la llamada del servicio. Igual a `BABELHUB__Notificaciones__N8n__ClaveSaliente`. |
| `BABELHUB_FIRMA_DE_ESTADOS` | La clave con la que n8n **firma** los estados. Igual a `BABELHUB__Integraciones__n8n__Secreto`. Distinta de la anterior (una clave por sentido). |
| `ECOMMERCE_URL` | La dirección interna del E-commerce (por ejemplo `http://ecommerce:8080`). |
| `EVOLUTION_URL` y `EVOLUTION_INSTANCIA` | La dirección interna de Evolution API y el nombre de la instancia de WhatsApp. |
| `N8N_ENCRYPTION_KEY` | La clave de cifrado de las credenciales de n8n. |

El Compose de VM-VENTAS añade `N8N_BLOCK_ENV_ACCESS_IN_NODE=false` y `NODE_FUNCTION_ALLOW_BUILTIN=crypto` (el flujo lee esas variables y usa `crypto`), purga las ejecuciones a las 168 horas (`EXECUTIONS_DATA_MAX_AGE`) y no guarda las ejecuciones correctas. Evolution API corre con `DATABASE_SAVE_*` en falso: no guarda mensajes, contactos ni chats.

## Importar y probar

Evolution API (v2) no atiende a nadie hasta que exista **una instancia** vinculada a un número; sin ella cada envío falla y el aviso se reintenta y termina `fallido`. Todo se hace por túnel SSH (los paneles no están en Internet) y la llave de Evolution (`AUTHENTICATION_API_KEY` de `evolution.env`) no se escribe en la línea de órdenes ni en el chat.

1. **Vincular el número (una vez).** Con el túnel `-L 8081:127.0.0.1:8081` abre <http://localhost:8081/manager>, entra con la llave global, crea la instancia con el nombre **`babelhub`** (debe ser igual a `EVOLUTION_INSTANCIA` de `n8n.env`; integración *Baileys*) y escanea el QR desde WhatsApp del número **dedicado y descartable** (*Dispositivos vinculados → Vincular un dispositivo*). El estado de la instancia debe pasar a *open*. Antes de escanear, en ese WhatsApp pon los **mensajes temporales en 7 días** (Ajustes → Privacidad → duración predeterminada de los mensajes): el teléfono del número conserva los chats enviados, con los números de los clientes. Evolution envía desde un dispositivo vinculado y **no está comprobado** que sus mensajes hereden ese plazo: mira en la prueba de humo si el mensaje llega como temporal y, si no, borra esos chats cada 7 días.
2. **Importar y activar el flujo.** n8n pide crear su cuenta de propietario la primera vez que se abre (la creas tú). El contenedor es de **solo lectura**, así que `docker cp` falla: el archivo se pasa por la entrada estándar (probado contra la imagen fijada con las mismas restricciones del Compose). En la VM, desde la raíz del repositorio:

   ```bash
   sudo docker exec -i babelhub-ventas-n8n-1 sh -c 'cat > /tmp/flujo.json && n8n import:workflow --input=/tmp/flujo.json' < infra/n8n/flujo-de-avisos.json
   sudo docker exec babelhub-ventas-n8n-1 n8n update:workflow --id=babelhub-avisos --active=true
   sudo docker restart babelhub-ventas-n8n-1
   ```

   Sale un aviso «Could not remove webhooks» al importar por primera vez: no es un error. La credencial se crea en la interfaz (túnel `-L 5678:127.0.0.1:5678`): tipo *Header Auth*, nombre `Evolution API (apikey)`, cabecera `apikey`, valor la llave de `evolution.env`; después abre el nodo «Enviar por Evolution», **selecciona esa credencial** y guarda (la creada en la interfaz tiene otro identificador interno que la que nombra el archivo).
3. **Prueba de humo de n8n con tu número de prueba.** En la VM: `BABELHUB_SECRETOS=<carpeta de ventas> infra/n8n/probar-aviso.sh` pide tu número, firma un aviso de ejemplo igual que el servicio y debe responder `200 {"estado":"aceptado","duplicado":false}`; el WhatsApp llega en segundos. Si responde 401, la clave de `n8n.env` no es la del servicio; si 400, el cuerpo no cumple el catálogo. (n8n avisará después al E-commerce de un aviso que este no conoce: ese rechazo es esperado.)
4. **Prueba de extremo a extremo.** El servicio con `BABELHUB__Notificaciones__Envio=n8n` y una cuenta de prueba con consentimiento y ese número: al cambiar un pedido de estado el aviso queda `enviado` solo cuando llega el estado `entregado` firmado (consulta administrativa de avisos).
5. **Evolution caído.** Apaga Evolution un momento: el aviso queda en `pendiente` con reintentos de 1, 5, 15, 30 y 60 minutos y pasa a `fallido` al agotarlos; al volver Evolution, un reintento con el mismo `avisoId` se envía y entrega.

> **Qué se comprobó y qué no.** La **lógica de los nodos de código** se ejecuta en CI con Node.js (`FlujoDeN8nEjecutadoTests`). El **runtime real de n8n 1.121.3** se probó el 2026-12-03 en un Docker propio (webhook con cuerpo crudo, rechazos 401 y 400, envío aceptado con respuesta 200, duplicado, estado `entregado` firmado recibido y verificado, y Evolution real sin número vinculado: el estado `fallido` firmado). Lo que **sigue sin probarse** es el envío real a WhatsApp con un número vinculado (pasos 1, 3 y 5): lo hace la persona con su número dedicado antes de activar avisos en producción.
