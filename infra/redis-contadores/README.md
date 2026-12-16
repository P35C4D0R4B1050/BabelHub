# Redis dedicado de contadores de límites

Instancia aparte del Redis de caché y de Evolution (`allkeys-lru`), para los contadores de `transversal-seguridad`: nunca expulsa una clave en silencio (`noeviction`), persiste con AOF cada segundo y solo permite al usuario `limites` ejecutar los scripts del motor sobre las claves `lim:*`, `blq:*`, `idem:*`, `rech:*` y `rsv:*` (el usuario por defecto está desactivado).

**Prefijo reservado `lim:asistente-gasto:`** (`asistente-compra-ia`, D08): el contador de gasto del día del asistente, `lim:asistente-gasto:{AAAAMMDD}` (fecha de Lima, en microdólares, vence a las 48 horas). Lo maneja un guion Lua que solo usa `GET`, `SET … PX` y `PEXPIRE`, dentro del permiso actual del usuario `limites`: **la ACL no se amplía** por él. Ninguna política del motor de límites puede llamarse `asistente-gasto` (el motor arma `lim:{politica}:…`). Si el almacén niega el permiso (`NOPERM`) o no responde, el asistente responde «no disponible» (motivo `gasto-no-medible`) y la compra sigue. Como el almacén es `noeviction` y con AOF, el gasto del día sobrevive al reinicio del E-commerce y al de este Redis.

| Archivo | Uso |
| :--- | :--- |
| `redis.conf` | Memoria de 100 MB, `noeviction`, AOF `everysec`, sin instantáneas. |
| `users.acl.plantilla` | Reglas ACL; las pruebas de integración arrancan Redis con esta misma plantilla. Un archivo ACL no admite comentarios. |
| `redis.tls.conf` | Despliegue: solo TLS en el puerto 6380 con certificados montados como secretos (`REDIS_TLS=1`). |
| `iniciar.sh` | Genera el ACL con `BABELHUB__Seguridad__ClaveDeRedisDeLimites` (32 caracteres o más) y arranca Redis. |
