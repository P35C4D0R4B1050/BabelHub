# 2026-11-25 — Acompañamiento del montaje en Oracle (sin cambios de código)

Sesión de guía en vivo: la persona responsable hace cada paso en su cuenta; el agente no tiene acceso a Oracle ni a Cloudflare.

## Hecho

- Cuenta en *Pay As You Go*, VCN `babelhub`, reglas de entrada de la guía §7.1, presupuesto y llave SSH.
- `vm-inventario` (10.0.0.20) y `vm-ventas` (10.0.0.10): ARM de 1 OCPU y 6 GB, Ubuntu 24.04, actualizadas, con `chrony`, sin swap, SSH endurecido, cortafuegos de Oracle comprobado y Docker 29.10.1 con Compose v5.8.0.

## Problemas y cómo se resolvieron

| Problema | Resolución |
| :--- | :--- |
| El formulario de la VM no ofrecía red ni subred | Faltaba la VCN: crearla antes (guía §7.1). |
| Las reglas parecían de solo lectura | Se estaba en el resumen del asistente; se editan desde la pestaña *Seguridad* de la VCN. |
| Al limpiar las reglas se borró la de salida | Se volvió a crear. |
| *Connection timed out* al probar la llave: se usó la IP pública de casa | Usar la IP pública de la VM. |
| Más tarde, *Connection timed out* | Cambió la IP de casa; se actualizó la regla del puerto 22. |
| Sin capacidad para `VM.Standard.E2.1.Micro` | Reintentos en Cloud Shell. Sin `vm-borde` ni `vm-aux`. |
| La CLI rechazó un volumen de 47 GB | Mínimo 50 GB por CLI: no indicar el tamaño. |
| El bucle parecía detenido | La CLI reintenta sola los errores 500: `--no-retry`. |
| La guía §8.1 sustituye `iptables` por `ufw` | No se aplicó: se conserva el cortafuegos de Oracle (enlaces en la guía). |

## Pendiente (decisiones de la persona responsable, sin implementar)

- Dos VMs: nginx y cloudflared dentro de VM-VENTAS (respaldo previsto en B11, aquí por falta de capacidad) y VM-AUX aplazada (sin salto, avisos de respaldo ni sellos mientras tanto).
- Respaldos, opción B **provisional**: Cloudflare R2, copias completas como hoy y WAL comprimidos, WAL retenido 7 días; medir antes de darlo por definitivo. Requiere cambios de código, scripts, `transversal-plataforma` (PLA-18, PLA-38, D23) y documentación, en una rama que se fusione a `main` antes de etiquetar.
- La guía 08 **no** describe todavía la topología de dos VMs ni R2.
- No ejecutar `scripts/almacen.sh aplicar` hasta corregir el tamaño del archivo de cambios.

## Segunda parte: GitHub, Cloudflare y correo

Hecho por la persona responsable, sin túnel ni despliegue:

- GitHub: regla de etiquetas `versiones` (activa, `v*`) y entorno `lanzamiento` con revisión obligatoria, comprobados por la API. Sin etiquetas.
- Cloudflare: SSL/TLS *Full (strict)*, TLS 1.2 mínimo, *Always Use HTTPS*, sin HSTS, *Bot Fight Mode*, redirección de `www` al apex, SPF `-all` y DMARC `p=reject`, widget de Turnstile y Access para la gestión con política por correo y *One-time PIN*.
- Cuenta de correo dedicada para la tienda, con verificación en dos pasos y contraseñas de aplicación (guardadas fuera del repositorio).

| Problema | Resolución |
| :--- | :--- |
| La regla de etiquetas se iba a crear en *Disabled* | Cambiar a *Active* antes de crearla. |
| El entorno quedaba con *Prevent self-review* y sin guardar | Desmarcarlo, desmarcar el salto por administrador y pulsar *Save protection rules*. |
| Dos registros `A` aparcados en el apex impedirían el túnel | Borrados. |
| La ofuscación de correos de Cloudflare reescribe el contacto visible | Recomendado apagarla (sin confirmación de que se hizo). |
| La consola de Access cambió de diseño y la primera política quedó sin aplicación | Se creó otra y se asignó; borrar la sobrante (sin confirmar). |

Estas observaciones de la guía (§5.1, §10.2 y §13) **no** se aplicaron en la guía 08: la rama `claude/dos-vms-y-r2-0105cd` la está reescribiendo. Se incorporan allí o después de fusionarla.

## Tercera parte (2026-11-26): almacén de Oracle

Hecho en Cloud Shell con `v0.1.1`: compartimento `babelhub`, política del servicio de almacenamiento y `almacen.sh aplicar` (cinco contenedores; bloqueo efectivo el 2026-12-12T04:39:19Z).

| Problema | Resolución |
| :--- | :--- |
| La guía no pedía la política del servicio para el ciclo de vida | Creada antes de aplicar; añadida a la guía §9. |
| `comprobar` decía «no tiene regla de retención» con las tres reglas creadas | El script leía `time-amount` fuera de `duration`, donde lo devuelve el CLI real; por lo mismo `aplicar` habría intentado crearlas otra vez. Corregido en `scripts/almacen.sh`; el doble de las pruebas imita ya la respuesta real (6 pruebas en rojo antes del arreglo, 40 de 40 después). |
| La guía §8.4 fijaba `v0.1.0` | Es `v0.1.1`. |

## Cuarta parte (2026-11-27): usuarios de Oracle y R2

- Oracle: cuatro grupos, cuatro usuarios, la política `babelhub-accesos` y sus claves secretas (guardadas fuera del repositorio); `comprobar` corregido terminó en código 3 (bloqueo pendiente).
- R2: activado, cuatro contenedores aplicados, dos credenciales de objetos y prueba T47 superada. Resultado y hallazgos en `progress/ensayos/2026-11-27-T47-r2.md` y `2026-11-27-cuenta-r2.md`.

## No comprobado

- El tamaño real de las copias y del WAL.
- Nginx dentro de VM-VENTAS (en especial el acceso de un contenedor a un puerto publicado en la IP privada de la propia VM).
- El despliegue de la aplicación: no se llegó a esa etapa.
