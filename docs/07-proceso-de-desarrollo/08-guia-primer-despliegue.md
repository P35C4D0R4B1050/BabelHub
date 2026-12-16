# Guía del primer despliegue en Oracle Cloud

Para una persona que **nunca** usó Docker, Oracle Cloud, máquinas virtuales ni Ubuntu sin pantalla. Cada paso trae el comando exacto, **qué debes ver** si salió bien, **qué hacer si falla** y **cómo deshacerlo**. No saltes pasos ni cambies el orden: cada etapa prepara la siguiente.

> **Léela entera una vez antes de empezar.** Dedícale varios días: la mayor parte del tiempo es esperar (la cuenta de Oracle, el DNS, la capacidad ARM). Nada de lo que hagas aquí te cuesta dinero si respetas el cupo gratuito (ver el paso 3), pero un error con secretos sí puede costarte caro. Ante la duda, **para y pregunta**.

## 0. Antes de empezar: el estado real de BabelHub (léelo primero)

Esta guía deja listo **todo lo que es infraestructura** con **dos máquinas virtuales** (topología vigente desde el 2026-11-25: no hubo capacidad para las AMD micro). Pero hay cosas que debes saber antes de gastar tiempo:

| # | Qué pasa | Por qué | Qué decidir |
| :--- | :--- | :--- | :--- |
| **1** | **RESUELTO con el entorno `Staging` (2026-11-23).** El E-commerce no arrancaba en `Production` sin el adaptador de la pasarela real (el de Mercado Pago, B05, todavía se está construyendo: T60 de `ecommerce-pagos`): el simulador solo valía en `Development` y `Test`. | Ahora el simulador también vale en **`Staging`**, un entorno que se endurece **igual que `Production`** (HTTPS entre servicios, Redis con TLS, correo y almacén reales, hosts permitidos…) y que solo afloja el cobro: a nadie se le cobra, porque no hay pasarela (`ninguna`, el valor por defecto desde el 2026-11-26: el pago en línea se anuncia como «disponible pronto», DD-110) o porque es la simulada, que lo dice en pantalla. `Production` **sigue fallando cerrado** sin la pasarela real y sus credenciales de producción. | Nada que decidir: despliega en **`Staging`** (el generador de secretos lo hace por defecto, con `ninguna`) para tener la tienda pública, con SSL, contacto, términos y catálogo, antes de cobrar (§15.1, fase 1) y pasa a `Production` cuando el adaptador de Mercado Pago pase sus pruebas y tengas sus credenciales de producción (§15.1, fase 2). |
| **1 bis** | **RESUELTO: el primer administrador se crea con un comando** (`crear-administrador`, §15.1). | Sin una primera cuenta de administración nadie entra a `gestion.babel-hub.shop`, ni carga el catálogo (el catálogo con productos reales es lo que se ve al cobrar; Culqi exigía **al menos 5**, y si Mercado Pago pide algo parecido está **a confirmar**) ni administra pedidos. | Ejecutar `crear-administrador --correo <tu correo>` (§15.1); en el primer ingreso cambias la contraseña y configuras el segundo factor (TOTP). |
| **1 ter** | **RESUELTO: los envíos se operan con el simulador, también en `Production`** (DD-22, DD-88). | No existe un operador logístico real ni lo habrá. Los archivos de secretos llevan `BABELHUB__Envios__Operador="simulador"` (el generador lo escribe y `desplegar.sh` lo exige) y, desde el 2026-12-04, la tienda **ya no muestra ningún aviso** de que los envíos son simulados (decisión de la persona responsable, D36 de `ecommerce-pagos`: proyecto académico; riesgo para el consumidor registrado en `progress/hallazgos.md`). | Nada que decidir. Las guías de envío a domicilio las genera el simulador y ningún paquete sale. |
| **2** | **RESUELTO (2026-11-25): PostgreSQL habla solo TLS verificado** entre VM-VENTAS, los servicios de VM-INVENTARIO y Evolution API (AM24, DD-90 a DD-94). | El servidor usa un certificado de la CA privada (`tls-postgres-*.pem`, que `generar-secretos.sh` crea con los demás), `pg_hba.conf` rechaza toda conexión de red sin TLS y las cadenas de conexión llevan `SSL Mode=VerifyFull`; `desplegar.sh` se niega a desplegar si alguna no lo pide. | Nada que decidir. **Si ya generaste tu carpeta de secretos con una versión anterior del generador, regenérala** (la CA anterior no permite el nombre `postgres`): usa una carpeta nueva y vuelve a copiar los valores «CAMBIAR» que completaste; no se puede parchear a mano. |
| **3** | Los clientes de seguridad exigen **HTTPS entre servicios** en producción. | Es una regla de la aplicación (SEG-15). | Ya está resuelto aquí: `scripts/generar-secretos.sh` crea una **CA privada** y los certificados de cada VM, y los Compose abren el puerto 8443. No hay que hacer nada, solo entenderlo (reglas de red en el paso 3). |
| **4** | **Solo dos VMs** (DD-100). `cloudflared` y Nginx corren dentro de VM-VENTAS; **no hay VM-BORDE** y **VM-AUX queda aplazada**. | Sin capacidad para las AMD micro en `sa-santiago-1`. | Nada que decidir. Lee en §14 lo que **no** tienes mientras no haya VM-AUX (entre otras cosas, nadie te avisa si fallan los respaldos). |
| **5** | **Los respaldos van comprimidos y cifrados a Cloudflare R2** (2026-11-25, **provisional**); los libros, las portadas y el registro de supresiones siguen en Oracle. | R2 no ofrece una credencial de «solo crear» ni un bloqueo irreversible: la VM de datos no puede borrar un respaldo dentro de su plazo, pero **quien entre a tu cuenta de Cloudflare sí podría** quitar el bloqueo y borrarlo todo (riesgo aceptado, spec `transversal-plataforma` §5). El archivo de cambios se guarda solo **7 días**. | Activa el segundo factor en Cloudflare, sigue §9b y **no pongas datos reales** hasta que la prueba de tu cuenta (§9b.5) salga bien. Antes de operar con clientes reales se vuelve a decidir (B09, B13). |

Lo que sí **funciona hoy y se probó de verdad** (en tu equipo, con las imágenes reales y los mismos scripts): construir las tres imágenes, PostgreSQL con sus migraciones, el **Inventario en `Production`** respondiendo `/health/ready` por HTTPS con el certificado validado, la réplica de gestión y el E-commerce (estos dos en `Development`), Redis con TLS, n8n y los scripts de despliegue. Lo que **no** se pudo probar sin Oracle y sin dominio: Cloudflare, el túnel, el almacén de objetos de Oracle, tu cuenta de R2 (los respaldos se probaron contra un almacén compatible local), el cobro con Mercado Pago (solo se probó en la spike de la persona responsable, con credenciales de prueba y fuera de las VMs), WhatsApp y la capacidad ARM real.

## 1. Qué necesito tener a mano

Marca cada uno antes de empezar:

**Cuentas y dinero**
- [ ] Una tarjeta de crédito o débito **internacional** (Oracle la pide para verificar la cuenta; no te cobra mientras te quedes en el cupo gratuito). Anota que Oracle hace un cargo temporal de verificación (~1 USD) y lo devuelve.
- [ ] Un correo que revises a diario y un teléfono para el SMS de verificación.
- [ ] La cuenta de **GitHub** dueña del repositorio.
- [ ] Una cuenta de **Cloudflare** (gratuita) y el **dominio comprado en Spaceship** con acceso a su panel. Para los respaldos se activa **R2** en esa cuenta: tiene 10 GB al mes gratis y puede pedirte un medio de pago (lo que pase del cupo se cobra).
- [ ] Una cuenta de **Gmail sencilla** (no institucional) con verificación en dos pasos y una **contraseña de aplicación** (Cuenta de Google → Seguridad → Contraseñas de aplicaciones). Es para los correos del sistema. Otra contraseña de aplicación (o la misma cuenta con otra contraseña) para los avisos del espacio reservado.
- [ ] Más adelante: credenciales de Mercado Pago (B05: Public Key, Access Token y, si se activan los avisos, su clave secreta), tu API key de Anthropic (B06), un número de WhatsApp dedicado (B07). **No las necesitas para empezar.**

**En tu equipo**
- [ ] Windows 11 con **WSL** (Ubuntu) o una Linux/macOS. En Windows, abre la app «Ubuntu» (si no la tienes: PowerShell como administrador → `wsl --install -d Ubuntu`, reinicia). Todos los comandos marcados **[Tu equipo]** se ejecutan ahí.
- [ ] **Docker Desktop** (con la integración WSL activada) o Docker Engine en tu Linux.
- [ ] `git`, `openssl`, `curl`, `ssh`, y para los respaldos `age`, `zstd` y `rclone`. En Ubuntu: `sudo apt update && sudo apt install -y git openssl curl openssh-client age zstd rclone`.
- [ ] El **repositorio clonado**: `git clone https://github.com/<propietario>/BabelHub.git ~/BabelHub && cd ~/BabelHub`.
- [ ] La **CLI de Oracle** (`oci`) para el almacén de objetos (§9): <https://docs.oracle.com/en-us/iaas/Content/API/SDKDocs/cliinstall.htm>.
- [ ] Un **gestor de contraseñas** o un cuaderno **fuera de línea** y **dos lugares distintos** para guardar la clave de respaldos (§10.1).

**Convenciones.** `[Tu equipo]` = tu WSL/Linux. `[VM-X]` = dentro de esa VM por SSH. Lo que va entre `<ángulos>` lo reemplazas tú. **Nunca pegues un secreto en un chat, un correo ni el repositorio.** Si un comando imprime algo que parece secreto, no lo copies a ningún lado.

## 2. El mapa

```
Internet ──► Cloudflare (DNS, TLS, WAF, Access) ──túnel saliente──► VM-VENTAS [cloudflared → Nginx → E-commerce] ──► VM-INVENTARIO (Inventario + PostgreSQL)
                                                                                        └── gestión ──────────────► VM-INVENTARIO (réplica de gestión)
                                  tu equipo ──SSH (solo desde tu IP)──► las dos VMs
```

| VM | Tipo en Oracle | IP privada (la que usaremos) | Qué corre |
| :--- | :--- | :--- | :--- |
| **VM-INVENTARIO** | ARM `VM.Standard.A1.Flex`, 1 OCPU, 6 GB | `10.0.0.20` | PostgreSQL, Inventario, réplica de gestión del E-commerce |
| **VM-VENTAS** | ARM `VM.Standard.A1.Flex`, 1 OCPU, 6 GB | `10.0.0.10` | `cloudflared`, Nginx, E-commerce, Redis (caché y contadores), n8n, Evolution API |

### 2.1 Tu dominio: `babel-hub.shop`

El dominio ya está en Cloudflare, con SSL. En esta guía el dominio es **`babel-hub.shop`** y sus nombres son estos:

| Nombre | Para qué | Dónde llega |
| :--- | :--- | :--- |
| `babel-hub.shop` (el «apex») | **La tienda**, el nombre canónico que ve el público (y la pasarela) | Túnel → Nginx (VM-VENTAS) → E-commerce (rol `tienda`) |
| `www.babel-hub.shop` | Redirige al apex con una regla de Cloudflare (§12.2); la aplicación también lo acepta | ídem |
| `gestion.babel-hub.shop` | **La gestión** (sucursales y administración), protegida por Cloudflare Access (§12.4) | Túnel → Nginx (VM-VENTAS) → réplica de gestión en VM-INVENTARIO (rol `gestion`) |

Nginx (`infra/nginx/nginx.conf`) ya enruta así: el servidor por defecto atiende la tienda y `server_name gestion.*` la gestión; el generador de secretos escribe los hosts permitidos de cada servicio (`babel-hub.shop,www.babel-hub.shop` y `gestion.babel-hub.shop`) y los de Turnstile. No hay nada que cambiar en los archivos del repositorio por el dominio.

**El orden de la guía** (cada etapa termina con una comprobación; no pases a la siguiente si falla):

1. Ensayo en tu equipo (paso 4) → 2. Publicar las imágenes (paso 5) → 3. Cuenta, red y las 2 VMs de Oracle (pasos 6–8) → 4. Almacenes (Oracle y Cloudflare R2) y secretos (pasos 9–10) → 5. **VM-INVENTARIO** (§11) → 6. **Cloudflare** (§12) → 7. **VM-VENTAS** con la entrada (§13) → 8. Lo que falta sin VM-AUX (§14) → 9. Después del despliegue (§15).

*Por qué ese orden:* los secretos llevan las llaves de los dos almacenes y las claves de Turnstile (que se crean al completar los secretos, §10.2), y los de VM-VENTAS además el token del túnel (§12.3); sin ellas el despliegue se niega a continuar a propósito.

*Contacto del comercio y versión de los textos legales (mínimo, `web-informacion-del-comercio`):* el `ecommerce.env` de VM-VENTAS y el `ecommerce-gestion.env` de VM-INVENTARIO llevan además `BABELHUB__Contacto__Telefono`, `…Correo` y `…Direccion` como `CAMBIAR` (no son secretos): escribe los reales entre comillas dobles antes de desplegar, y tras `desplegar inventario` fija la versión de los textos legales como indica `infra/README.md` (sección «Contacto del comercio y versión de los textos legales»).

## 3. Reglas de oro (para no perder dinero ni datos)

- **El cupo gratuito** (verifícalo en la consola al crear la cuenta; las cifras de esta guía vienen de fuentes secundarias del 2026-11-06): **2 VMs ARM con 2 OCPU y 12 GB en total, 2 VMs AMD micro, 200 GB de disco en total**. Crear una tercera VM ARM, una VM más grande, un balanceador o un volumen extra **sí cobra**. Crea exactamente lo de esta guía.
- **Presupuesto con alerta de 1 USD** desde el primer día (paso 6.3).
- **La región no se puede cambiar** después de crear la cuenta: elige **Chile (Santiago) `sa-santiago-1`** (la más cercana a Perú).
- **Nunca** ejecutes `docker compose down -v` en VM-INVENTARIO: **borra la base de datos**. `down` sin `-v` no.
- **Nunca** copies la carpeta `custodia/` a una VM. Contiene la clave que descifra todos los respaldos.
- **Nunca** hagas `git push --force`, ni subas un `.env`, una `.pem` ni una clave al repositorio (es **público**).

## 4. Paso 0 — Ensayo en tu equipo (30–60 minutos, gratis, sin riesgo)

Reproduce el despliegue con los mismos scripts y los mismos Compose, sin Oracle, sin dominio y con secretos de mentira. **Hazlo siempre antes de tocar Oracle.**

**[Tu equipo]**

```bash
cd ~/BabelHub
bash scripts/ensayo-local.sh
```

> **En Windows (PowerShell):** no escribas `bash scripts/ensayo-local.sh` a secas. En PowerShell, `bash` abre el *bash de WSL*, que falla con «execvpe(/bin/bash) failed» si no tienes una distribución de Linux instalada. Usa **Git Bash**, que ya trae Git para Windows, y **abre antes Docker Desktop** (espera a que diga «Engine running»):
>
> ```powershell
> cd D:\Trabajo\BabelHub
> & "C:\Program Files\Git\bin\bash.exe" scripts/ensayo-local.sh
> ```
>
> O abre la aplicación **Git Bash** desde el menú de inicio y ejecuta allí `cd /d/Trabajo/BabelHub && bash scripts/ensayo-local.sh`. Para limpiar el ensayo, lo mismo con `--limpiar`.

**Qué debes ver** (la primera vez tarda 10–20 minutos construyendo las imágenes; las siguientes, 2–3):

```
==> 1/6 Registro local y construcción de las tres imágenes ...
==> 3/6 VM-INVENTARIO: PostgreSQL, migraciones, Inventario y réplica de gestión
migracion: inventario al día (...)
migracion: ecommerce al día (15 pasos, 3 cuentas)
ok postgres
ok ecommerce-gestion
ok inventario
VM inventario desplegada y sana.
==> 4/6 VM-VENTAS: ...
ok redis-contadores   ok redis   ok ecommerce   ok n8n
VM ventas desplegada y sana.
==> 5/6 Humo: ...
    Inventario (https://inventario:8443): {"estado":"listo",...}  [HTTP 200]
    E-commerce (https://ecommerce:8443):  {"estado":"listo",...}  [HTTP 200]
```

Antes de 2026-11-25 se veía una línea `Cannot load library libgssapi_krb5.so.2` al migrar (un aviso inofensivo del controlador de PostgreSQL, que sondea Kerberos); las cadenas de conexión ya llevan `GSS Encryption Mode=Disable` y no debe aparecer. En el ensayo, el paso 6b comprueba además que PostgreSQL rechaza lo que no usa TLS verificado.

**Si falla:** el mensaje nombra qué falta. Los fallos típicos: *Docker no está corriendo* (ábrelo), *puerto ocupado* (cierra lo que use 5055, 35432, 38080…; en Windows, si dice «address already in use» en un puerto 5xxxx de una versión anterior, es que ese puerto cayó en el rango dinámico del sistema: usa la versión actual del script, que usa puertos 3xxxx), *poca memoria* (cierra programas; necesita ~6 GB libres).

**Cómo deshacer** (siempre que quieras repetirlo desde cero):

```bash
bash scripts/ensayo-local.sh --limpiar
```

Esto borra solo los contenedores, volúmenes y archivos del ensayo.

## 5. Paso 1 — Publicar las imágenes (GitHub Actions → GHCR)

Las VMs no construyen nada: **bajan imágenes ya construidas** del registro de contenedores de GitHub (GHCR). Un flujo (`.github/workflows/lanzamiento.yml`) las construye para ARM y x86, las revisa (secretos en las capas, usuario sin privilegios), las sube y te muestra el **digest** de cada una: una huella (`sha256:…`) que identifica *exactamente* ese contenido. Esa huella es lo que pegas en las VMs.

### 5.1 Preparación única en GitHub (10 minutos)

1. **Protege las etiquetas de versión.** GitHub → tu repositorio → *Settings → Rules → Rulesets → New ruleset → New tag ruleset*. *Target:* etiquetas `v*`. Reglas: *Restrict creations*, *Restrict updates*, *Restrict deletions*. *Bypass list:* solo tú. Así nadie más puede crear la versión que se publica.
2. **Crea el entorno `lanzamiento`.** *Settings → Environments → New environment* → nombre `lanzamiento` → *Required reviewers*: tú. Así cada publicación te pide aprobación (un botón verde) dos veces: antes de construir y antes de publicar. Como la revisora eres tú, **desmarca *Prevent self-review*** (si no, no podrías aprobar tus propias publicaciones) y desmarca *Allow administrators to bypass*; **pulsa *Save protection rules*** (sin ese botón no se guarda nada). En el paso 1, *Enforcement status* nace en *Disabled*: ponlo en **Active**.
3. Confirma que el flujo `ci` y el de `secretos` están **en verde** en `main` (pestaña *Actions*). El flujo de lanzamiento se niega a publicar si el commit no pasó ambos.

### 5.2 Lanzar

La persona responsable (tú, no un agente) etiqueta un commit de `main` **que ya esté subido a GitHub** y sube la etiqueta:

**[Tu equipo]**

```bash
cd ~/BabelHub
git checkout main && git pull
git tag -a v0.1.0 -m "primer despliegue"
git push origin v0.1.0
```

GitHub → pestaña *Actions* → abre la ejecución de «lanzamiento». **Se aprueba dos veces**, con los mismos pasos: botón **Review deployments** → marca la casilla `lanzamiento` → **Approve and deploy**.

1. **Primera aprobación**, al empezar: autoriza los seis trabajos «Construir …» (3 imágenes × 2 arquitecturas). Tardan 15–30 minutos.
2. **Segunda aprobación**, cuando los seis estén en verde: el flujo vuelve a quedar en *Waiting* con la franja amarilla (si no la ves, recarga la página). Autoriza los tres trabajos «Publicar …», que tardan pocos minutos. **No es un fallo:** sin esta aprobación no se publica ninguna imagen.

**Qué debes ver:** los trabajos «Construir …» y «Publicar …» en verde y, al final, el resumen **«Digests para los Compose»** con tres líneas:

```
IMAGEN_ECOMMERCE=ghcr.io/<propietario>/babelhub-ecommerce@sha256:<64 caracteres>
IMAGEN_INVENTARIO=ghcr.io/<propietario>/babelhub-inventario@sha256:<64 caracteres>
IMAGEN_POSTGRES=ghcr.io/<propietario>/babelhub-postgres@sha256:<64 caracteres>
```

**Cópialas** a un archivo de texto tuyo (también quedan como artefacto «imagenes-publicadas» 90 días). Las usarás tal cual en los pasos 11–13.

**Si falla:** «El flujo ci.yml no terminó en verde» → espera o corrige; «El commit no está en la rama principal» → etiqueta un commit de `main`; «La etiqueta ya existe» → una versión publicada nunca se sobrescribe: crea `v0.1.1`; «Se encontraron secretos en la imagen» → **no publiques**, avisa (es un hallazgo de seguridad real).

### 5.3 Que las VMs puedan bajar las imágenes

Los paquetes de GHCR nacen **privados**. Haz públicas las tres imágenes (el código ya es público y las imágenes no llevan secretos: el flujo lo comprueba): GitHub → tu perfil u organización → *Packages* → cada paquete (`babelhub-ecommerce`, `babelhub-inventario`, `babelhub-postgres`) → *Package settings → Change visibility → Public*. **Es irreversible** para ese paquete: hazlo solo después de ver el flujo en verde.

Alternativa (si prefieres paquetes privados): crea un *Personal Access Token (classic)* con **solo** `read:packages`, y en cada VM `echo <TOKEN> | sudo docker login ghcr.io -u <usuario> --password-stdin`. Es un secreto más de la VM: guárdalo con permisos 600 y caduca el token a los 90 días.

### 5.4 Verificar de dónde vienen (recomendado)

La procedencia firmada demuestra qué commit y qué flujo construyó cada imagen:

**[Tu equipo]** (necesita la CLI `gh`; en `--source-ref` pon la etiqueta que publicaste, aquí `v0.1.0`)

```bash
gh attestation verify oci://ghcr.io/<propietario>/babelhub-inventario@sha256:<64> --repo <propietario>/BabelHub --source-ref refs/tags/v0.1.0
```

**Debes ver** `✓ Verification succeeded!`. Si dice que no encuentra atestación o que el origen no coincide, **no despliegues esa imagen**.

**Cómo deshacer:** una versión mala no se borra ni se sobrescribe; publicas `v0.1.1` y despliegas esa. Los paquetes se pueden borrar desde *Package settings → Delete this package*.

## 6. Paso 2 — La cuenta de Oracle Cloud

### 6.1 Crear la cuenta

1. Entra a <https://www.oracle.com/cloud/free/> → *Start for free*.
2. **Región de inicio (Home Region): Chile (Santiago) — `sa-santiago-1`.** No se puede cambiar. Si no aparece como opción, la más cercana disponible; anótala, porque cambia los nombres de la consola.
3. Verifica correo, teléfono y tarjeta. La cuenta tarda de minutos a horas en quedar activa.

### 6.2 Subir a «Pay As You Go» (PAYG)

Oracle recupera las VMs gratuitas con uso muy bajo y las cuentas gratuitas fallan más al pedir capacidad ARM. *Menú → Billing & Cost Management → Upgrade and Manage Payment → Upgrade to Pay As You Go.* **Subir a PAYG no amplía el cupo**: lo gratuito sigue gratis; solo lo que *superes* se cobra. Anota la fecha en que confirmaste las cifras del cupo en la consola (*Governance → Limits, Quotas and Usage*).

### 6.3 Presupuesto y alerta de 1 USD (hazlo ya)

*Billing & Cost Management → Budgets → Create Budget*: monto mensual **1 USD**, alerta al **100 %** del gasto *real* a tu correo. Si te llega un correo, **entra y busca qué recurso se pasó del cupo**. La consola puede mostrar los montos en tu moneda (por ejemplo soles): entonces el «1» es 1 sol, un aviso más estricto, que sirve igual. **Revisa dos veces la dirección de correo.** Al crear una VM, el estimador puede mostrar un costo mensual por el volumen de inicio: es el precio de lista, sin descontar el cupo gratuito; compruébalo después en *Cost Analysis*.

**Cómo deshacer todo lo de Oracle:** *Compute → Instances → cada una → Terminate (marca «delete boot volume»)*, y luego la red (§7). Con eso no queda nada que cobre.

## 7. Paso 3 — Red privada y las dos VMs

### 7.1 La red (VCN)

**Crea la red antes de abrir el formulario de una VM** (sin ella no puedes elegir subred). *Menú → Networking → Virtual Cloud Networks → Start VCN Wizard → Create VCN with Internet Connectivity* → nombre `babelhub`, CIDR `10.0.0.0/16`, subred pública `10.0.0.0/24`. El asistente crea además una subred privada (`10.0.1.0/24`): déjala vacía.

La pantalla de resumen del asistente es **de solo lectura**. Las reglas se editan en la VCN `babelhub` → pestaña **Seguridad** → **Default Security List for babelhub** (la de la subred pública) → *Reglas de seguridad*.

Las VMs necesitan **salida** a Internet (bajar imágenes de Docker y conectarse a Cloudflare), pero **ningún puerto de entrada abierto a Internet** salvo SSH **desde tu IP**. Edita la **Security List** de la subred pública así:

*Ingress rules* (borra todas las que traiga el asistente y deja **solo** estas; «Source CIDR» = quién puede entrar):

| Origen | Protocolo / puerto destino | Para qué |
| :--- | :--- | :--- |
| `<tu IP pública>/32` (búscala en <https://ifconfig.me>) | TCP 22 | Tú → las dos VMs (la regla vale para toda la subred) |
| `10.0.0.10/32` (VM-VENTAS) | TCP 8081 | Nginx → réplica de gestión (VM-INVENTARIO) |
| `10.0.0.10/32` | TCP 8082 | E-commerce → Inventario (VM-INVENTARIO, por HTTPS) |
| `10.0.0.10/32` | TCP 5432 | E-commerce y Evolution API → PostgreSQL (VM-INVENTARIO, con TLS) |
| `10.0.0.20/32` (VM-INVENTARIO) | TCP 8443 | Inventario → E-commerce (VM-VENTAS, por HTTPS) |
| `10.0.0.20/32` | TCP 6380 | Réplica de gestión → Redis de contadores (VM-VENTAS, TLS) |
| `0.0.0.0/0` | ICMP tipo 3 código 4 | Avisos de tamaño de paquete: sin ellos se cortan conexiones grandes (es una regla que Oracle trae por defecto) |

**Si ya habías creado las reglas de la versión anterior:** borra **solo** las que tengan origen `10.0.0.30/32` o `10.0.0.40/32` y añade la de `10.0.0.10/32` al puerto 8081. No borres la de tu IP (TCP 22).

*Egress:* deja la regla `0.0.0.0/0` todos los protocolos (salida libre). **No la borres** al limpiar las de entrada: sin ella las VMs no salen a Internet.

⚠️ **Esta lista de seguridad es la única barrera desde Internet.** El cortafuegos de la imagen de Oracle (paso 8.1) protege el SSH del propio sistema, pero **los puertos que publica Docker no pasan por él**, y publicar solo en la IP privada tampoco basta: Oracle entrega a esa IP lo que llega a la pública. **No abras nunca 80, 443, 5432, 5678, 6380, 8081, 8082 ni 8443 a `0.0.0.0/0`**, ni «un momento» para probar.

> **Nota:** la entrada pública no necesita ninguna regla: `cloudflared` abre el túnel **hacia fuera**, y de él a Nginx y al E-commerce se va por redes internas de Docker, sin publicar puertos en la VM.

### 7.2 Las llaves SSH (en tu equipo)

**[Tu equipo]**

```bash
ssh-keygen -t ed25519 -f ~/.ssh/babelhub_oracle -C "babelhub-oracle"
```

Te pide una **frase de paso**: ponla (protege la llave si te roban el equipo). **Qué debes ver:** dos archivos, `~/.ssh/babelhub_oracle` (**privada: jamás la copies, envíes ni subas**) y `~/.ssh/babelhub_oracle.pub` (pública: esta sí se pega en Oracle). `cat ~/.ssh/babelhub_oracle.pub` imprime una línea `ssh-ed25519 AAAA… babelhub-oracle`.

En Windows basta PowerShell (no hace falta WSL):

```powershell
New-Item -ItemType Directory -Force "$env:USERPROFILE\.ssh" | Out-Null
ssh-keygen -t ed25519 -f "$env:USERPROFILE\.ssh\babelhub_oracle" -C "babelhub-oracle"
Get-Content "$env:USERPROFILE\.ssh\babelhub_oracle.pub"
```

### 7.3 Crear las dos VMs

*Menú → Compute → Instances → Create instance* (repite dos veces):

| Campo | VM-INVENTARIO | VM-VENTAS |
| :--- | :--- | :--- |
| Name | `vm-inventario` | `vm-ventas` |
| Image | Canonical **Ubuntu 24.04** (aarch64) | Ubuntu 24.04 (aarch64) |
| Shape | *Ampere* → `VM.Standard.A1.Flex`, **1 OCPU, 6 GB** | ídem |
| Subred | `babelhub` pública | ídem |
| IP pública | *Assign a public IPv4* | ídem |
| IP privada | *Show advanced options → Networking → Private IPv4 address*: `10.0.0.20` | `10.0.0.10` |
| SSH keys | *Paste public keys* → pega `babelhub_oracle.pub` | ídem |
| Boot volume | **47 GB** (el mínimo; no marques volumen extra) | ídem |

(La IP pública sirve para tu SSH y para que las VMs *salgan* a Internet; la lista de seguridad impide que entre nadie más.)

**Detalles del formulario** (vistos en la consola el 2026-11-25):

- Elige **Ubuntu 24.04**, no 26.04. En ARM debe ser la versión `aarch64` (compruébalo luego con `uname -m`); en ARM la «instancia blindada» no existe y su interruptor se deja apagado.
- En *Claves SSH* la opción marcada por defecto genera una llave nueva: cámbiala a **«Pegar clave pública»**.
- El *nombre de VNIC* queda como nombre del equipo (`vnic-ventas` aparece en el prompt). Pon el que quieras ver ahí.
- Para los 47 GB deja **apagado** el tamaño personalizado del volumen de inicio: usa 46,6 GB.

**«Out of host capacity» / «Out of capacity for shape»** es muy común en ARM. No es un error tuyo. Pruebas: otro *Availability Domain* (AD-1, AD-2, AD-3) en el mismo formulario; reintentar cada pocos minutos, de madrugada o en fines de semana; subir a PAYG (§6.2). Puede tardar horas o días. Las **AMD micro** tampoco tenían capacidad en Santiago el 2026-11-25: por eso la guía usa solo las dos ARM. Santiago tiene un solo *Availability Domain*, así que prueba los *dominios de errores* (FD-1 a FD-3). No cambies a una forma de pago sin decidirlo.

Para automatizar los reintentos usa **Cloud Shell** (icono `>_` de la consola, con la CLI ya autenticada) y repite `oci --no-retry compute instance launch …` con una pausa de 30 s hasta que termine bien. `--no-retry` hace que cada intento muestre enseguida su error. **No pases `--boot-volume-size-in-gbs`**: por la CLI el mínimo es 50 GB y, sin la opción, se usa el tamaño de la imagen. Si el error no es de capacidad, detén el bucle (`Ctrl+C`).

**Qué debes ver:** las dos instancias en estado **Running** con su IP privada y su IP pública. Anota las **IP públicas** (solo para entrar por SSH).

**Cómo deshacer:** *Instance → More actions → Terminate* y marca «Permanently delete the attached boot volume».

### 7.4 Entrar por SSH

Edita `~/.ssh/config` en **[Tu equipo]** (créalo si no existe: `nano ~/.ssh/config`):

```
Host babelhub-inventario
    HostName <IP pública de vm-inventario>
    User ubuntu
    IdentityFile ~/.ssh/babelhub_oracle
    ForwardAgent no

Host babelhub-ventas
    HostName <IP pública de vm-ventas>
    User ubuntu
    IdentityFile ~/.ssh/babelhub_oracle
    ForwardAgent no
```

```bash
chmod 600 ~/.ssh/config
ssh babelhub-ventas      # primera vez: escribe «yes» a la huella; después pide tu frase de paso
```

**Qué debes ver:** `ubuntu@vm-ventas:~$`. Sal con `exit`. Repite con `ssh babelhub-inventario`. **Si no entra:** revisa que la IP pública sea la de la VM (no la de tu casa), la regla de entrada TCP 22 con *tu* IP actual (cambia si tu proveedor cambia tu IP; en PowerShell, tu IPv4 es `(Invoke-RestMethod https://api.ipify.org).Trim()`) y que la llave pública sea la correcta. Cambiar la regla no afecta a la llave.

## 8. Paso 4 — Preparar cada VM (Ubuntu, cortafuegos, Docker)

Hazlo **en las dos VMs** (`ssh babelhub-<nombre>`). Cada bloque se pega completo.

### 8.1 Actualizar, tiempo y cortafuegos

**[VM-X]**

```bash
sudo apt-get update && sudo apt-get -y full-upgrade
sudo apt-get install -y unattended-upgrades chrony ca-certificates curl git
sudo dpkg-reconfigure -plow unattended-upgrades     # responde «Yes»: parches de seguridad automáticos
sudo systemctl enable --now chrony                  # reloj sincronizado: las credenciales duran 15 minutos
chronyc tracking                                    # «Leap status: Normal»
sudo reboot                                         # espera 2 o 3 minutos y vuelve a entrar
```

Si la actualización pregunta por un archivo de configuración modificado, **conserva la versión local**. Aunque se anuncie una versión nueva de Ubuntu, **no ejecutes `do-release-upgrade`**.

**Cortafuegos del sistema: deja el de Oracle. No instales `ufw` ni borres `iptables-persistent`.** [Oracle indica gestionar estas imágenes con `iptables`](https://blogs.oracle.com/developers/post/enabling-network-traffic-to-ubuntu-images-in-oracle-cloud-infrastructure) y hay un [fallo registrado de `ufw` que impide arrancar](https://bugs.launchpad.net/ufw/+bug/1946804) con el disco de arranque en red. Comprueba (solo lee):

```bash
sudo iptables -S INPUT
sudo systemctl is-enabled netfilter-persistent
```

**Qué debes ver:** aceptar conexiones ya establecidas, ICMP, `lo` y TCP 22, terminar en `-j REJECT` y `enabled`. **No ejecutes `netfilter-persistent save`** (guardaría las reglas temporales de Docker). Los puertos que publica Docker **no pasan por `INPUT`**: desde Internet solo los protege la Security List de Oracle (§7.1), que también es la que limita desde dónde se entra por SSH (los Compose publican solo en la IP privada o en `127.0.0.1`, lo que evita otras interfaces pero no sustituye a la lista).

### 8.2 Endurecer SSH y comprobar el disco

```bash
sudo tee /etc/ssh/sshd_config.d/60-babelhub.conf >/dev/null <<'EOF'
PermitRootLogin no
PasswordAuthentication no
KbdInteractiveAuthentication no
X11Forwarding no
AllowAgentForwarding no
EOF
sudo sshd -t && sudo systemctl reload ssh
swapon --show          # debe salir VACÍO (sin swap: los secretos en memoria no se escriben a disco). Si sale algo: sudo swapoff -a  y borra la línea «swap» de /etc/fstab
lsblk -f
```

**Qué debes ver:** `sshd -t` sin mensajes; `swapon --show` vacío. (El swap desactivado es obligatorio en el **entorno de restauración de ensayo**, PLA-39 y T05; en las VMs de producción es una buena práctica.) **No cierres tu sesión SSH actual hasta probar que puedes abrir otra** en una terminal nueva.

El cifrado en reposo de los discos de Oracle está siempre activo y no se ve desde dentro; en el paso 14 lo verificas con la CLI.

### 8.3 Instalar Docker

En **las dos VMs**:

```bash
sudo install -m 0755 -d /etc/apt/keyrings
sudo curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu $(. /etc/os-release && echo $VERSION_CODENAME) stable" | sudo tee /etc/apt/sources.list.d/docker.list >/dev/null
sudo apt-get update
sudo apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
sudo docker version --format '{{.Server.Version}} {{.Server.Arch}}'
sudo docker compose version
sudo docker run --rm hello-world | head -3
```

**Qué debes ver:** una versión de Docker 28 o más y `arm64` (en las ARM) o `amd64`; `Docker Compose version v2…` o posterior (el 2026-11-25 se instaló la v5.8.0); y `Hello from Docker!`. **No** te agregues al grupo `docker` (equivale a ser administrador): usa `sudo`.

### 8.4 Traer el código de los scripts

Los scripts y los Compose viven en el repositorio. Se clonan como **root** (los scripts de VM-INVENTARIO deben ser de root, lo comprueba `desplegar.sh`) y se fija la versión:

```bash
sudo git clone https://github.com/<propietario>/BabelHub.git /opt/babelhub
cd /opt/babelhub && sudo git checkout v0.1.1        # la MISMA etiqueta de las imágenes que vas a desplegar
sudo git log -1 --format='%H %s'        # debe ser el commit de tu etiqueta
```

(Repo público: no pide contraseña. Para actualizar a una versión posterior: `cd /opt/babelhub && sudo git fetch --tags && sudo git checkout <etiqueta>`.)

## 9. Paso 5 — El almacén de objetos de Oracle

Guarda los **libros digitales**, las **portadas** y el **registro de supresiones**. Los **respaldos cifrados** van a Cloudflare R2 (§9b). Cada tarea tiene su propia credencial con permisos mínimos (`infra/almacen/politicas.md`).

**[Tu equipo]** — configura la CLI una vez: `oci setup config` (te pide el OCID de tu usuario y tenancy, que están en *Perfil → Tenancy/User settings*, y crea una llave de API que subes en *User settings → API keys*). Comprueba con `oci iam region list`. **Alternativa sin instalar nada ni guardar una llave de administración:** haz esta sección en **Cloud Shell** (icono `>_` de la consola), clonando allí el repositorio en la misma etiqueta.

1. Datos que necesitas: el **espacio de nombres** (`oci os ns get`) y el **OCID del compartimento** (crea uno llamado `babelhub`: *Identity → Compartments*).
2. Mira lo que se va a hacer, **sin ejecutar nada**:

   ```bash
   cd ~/BabelHub
   bash scripts/almacen.sh plan --compartimento-id <ocid> --compartimento-nombre babelhub --espacio <espacio-de-nombres>
   ```

3. **Antes de aplicar, autoriza al servicio de almacenamiento** a ejecutar las [reglas de ciclo de vida](https://docs.oracle.com/en-us/iaas/Content/Object/Tasks/usinglifecyclepolicies.htm): *Identity → Policies → Create*, compartimento **raíz**, y la sentencia `Allow service objectstorage-sa-santiago-1 to manage object-family in compartment babelhub`. Espera unos 5 minutos.

   Después aplícala (la retención de los tres contenedores `supresiones-*` lleva bloqueo de 100 días, **irreversible** a los 15 días: revisa antes el plan):

   ```bash
   bash scripts/almacen.sh aplicar --compartimento-id <ocid> --compartimento-nombre babelhub --espacio <espacio-de-nombres>
   ```

   **Debes ver** los cinco contenedores creados: `libros`, `portadas` y `supresiones-entradas`, `-sellos` y `-copia`. No crees ningún `respaldos-*` en Oracle. Si habías creado a mano alguno de los cinco, el script lo respeta y solo le añade lo que falta.
4. Las políticas de acceso: `bash scripts/almacen.sh politicas-iam --compartimento-nombre babelhub` imprime las sentencias; créalas en *Identity → Policies*. Cada credencial de `infra/almacen/credenciales.txt` es un **usuario de IAM** propio (por ejemplo `bh-biblioteca-lector`) dentro de un grupo con esa política; para cada usuario crea una **Customer Secret Key** (*Usuario → Customer secret keys → Generate*): te da una **clave de acceso** y una **clave secreta** (la secreta se muestra **una sola vez**: cópiala a tu gestor de contraseñas en el acto).
5. Comprueba: `bash scripts/almacen.sh comprobar --espacio <espacio-de-nombres>`. Durante los primeros 15 días termina con **código 3** («bloqueo pendiente»): es lo esperado; repítelo pasada la fecha que mostró `aplicar`. (La etiqueta `v0.1.1` lee mal la retención y dice «no tiene regla de retención» aunque exista: usa el `scripts/almacen.sh` corregido en `main`, y **no repitas `aplicar`** con la versión antigua.) El endpoint S3 de las credenciales es `https://<espacio-de-nombres>.compat.objectstorage.sa-santiago-1.oraclecloud.com`.

Qué credencial va a qué archivo (§10): `catalogo-archivos`, `biblioteca-lector` y `supresiones-registro` → `ecommerce.env` y `ecommerce-gestion.env`; `registro-lector` → solo tu equipo (verificar la copia del registro al restaurar). Las credenciales de vigilancia (`registro-vigilante`, `supresiones-sello`, `respaldos-copia-registro` y `cuota-lectura`) son de VM-AUX: **no las crees mientras esté aplazada**.

**Cómo deshacer:** los contenedores con bloqueo ya aplicado no se pueden vaciar antes de su fecha; por eso la regla de oro de no «probar» con esta etapa fuera de la guía.

## 9b. Paso 5 bis — Los respaldos en Cloudflare R2

Cuatro contenedores en R2 reciben la copia diaria del clúster y el archivo de cambios, **comprimidos y cifrados** en VM-INVENTARIO antes de salir: `respaldos-diarios` (7 días), `-semanales` (28), `-mensuales` (92) y `respaldos-wal` (7). Cada uno impide borrar o sobrescribir durante su plazo y retira solo lo vencido (puede tardar hasta un día más). Medición local: unos 1,9 de los 10 GB gratuitos con venta ligera (`progress/ensayos/medicion-respaldos-comprimidos-2026-11-25.md`).

**Qué pierdes frente a Oracle** (riesgo aceptado y provisional): no hay credencial de «solo crear» (la de la VM puede leer, listar y subir objetos nuevos en esos cuatro contenedores) y el bloqueo lo puede **quitar quien administre tu cuenta de Cloudflare**. Esa misma cuenta lleva el dominio y el túnel: protégela como la clave de respaldos.

### 9b.1 Protege la cuenta antes de nada

1. **Segundo factor:** Cloudflare → *My Profile → Authentication → Two-Factor Authentication* → actívalo y guarda los códigos de recuperación fuera de línea. Usa para la cuenta un correo **distinto** del que recibe los avisos del sistema.
2. Activa **R2** (*R2 Object Storage* en el panel). Si pide un medio de pago, léelo: el cupo gratuito es de 10 GB al mes y lo que pase **se cobra**.
3. **Aviso de facturación:** *Notifications → Add* → elige una alerta de facturación o de uso (por ejemplo, de facturación por uso) con **tu correo** como destinatario y un umbral bajo. **Si tu cuenta no ofrece ninguna, para y avisa**: la spec la exige (PLA-06) y habría que decidir otra cosa.
4. Anota el **Account ID** (aparece en la portada de R2; 32 caracteres). No es un secreto.

### 9b.2 Crea los contenedores y sus reglas

1. Crea un **token temporal de administración**: *My Profile → API Tokens → Create Token → Custom token*: permiso **Account → Workers R2 Storage → Edit**, solo tu cuenta, con fecha de fin **hoy o mañana**. Se muestra una vez; no lo guardes.
2. **[Tu equipo, en tu propia terminal]** (el script se niega si detecta un agente o una integración continua):

   ```bash
   cd ~/BabelHub
   bash scripts/almacen.sh r2-plan                                                  # lo que se va a enviar; no llama a nadie
   CLOUDFLARE_ACCOUNT_ID=<account-id> bash scripts/almacen.sh r2-aplicar --ubicacion enam
   ```

   Pega el token cuando lo pida (no se muestra). `--ubicacion` es opcional (`enam` es el este de Norteamérica; R2 no ofrece Sudamérica) y solo cuenta al crear.
3. **Debes ver** `ok respaldos-diarios`, `ok respaldos-semanales`, `ok respaldos-mensuales`, `ok respaldos-wal` y «R2 coincide con la definición».
4. **Revoca el token** (*API Tokens → … → Delete*). Para comprobar más adelante crea otro de **solo lectura** (*Workers R2 Storage → Read*), ejecuta `r2-comprobar` y revócalo.

**Si falla:** «estado 403» = el token no tiene el permiso o no es de esa cuenta; «ya tiene un bloqueo distinto» = alguien lo cambió: revísalo en el panel (el script no lo toca). **Cómo deshacer:** un contenedor con objetos bloqueados no se puede vaciar hasta que venzan (o hasta que quites la regla en el panel).

### 9b.3 Las credenciales de objetos

*R2 → Manage R2 API Tokens → Create API token*. En cada una, **«Apply to specific buckets only»** con **los cuatro contenedores `respaldos-*`**, y nunca un permiso «Admin»:

| Token | Permiso | Dónde va |
| :--- | :--- | :--- |
| `respaldos-escritor` | *Object Read & Write* | `postgres.env` de VM-INVENTARIO (§10.2) |
| `respaldos-lector` | *Object Read only* | Solo tu equipo: la comprobación diaria (§14) y restaurar. Rótalo después de cada ensayo con datos reales. |

(`respaldos-vigilante` es de VM-AUX: no lo crees mientras esté aplazada.) De cada uno copia **Access Key ID** y **Secret Access Key** a tu gestor de contraseñas, y del escritor también el **Token value** (solo lo usa la prueba de §9b.5); el endpoint es `https://<account-id>.r2.cloudflarestorage.com`.

### 9b.4 Revisa quién puede tocar R2

En *My Profile → API Tokens* (y *Manage Account → Account API Tokens*) no debe quedar **ningún** token con permiso de edición de R2, ni haber uno en las VMs, el repositorio o GitHub. Anótalo con la fecha en `progress/ensayos/AAAA-MM-DD-cuenta-r2.md` junto con el segundo factor y el aviso de facturación (sin valores secretos).

### 9b.5 Prueba tu cuenta antes de poner datos que importen (obligatorio, T47)

**[Tu equipo]**, con las claves de `respaldos-escritor` (usa `respaldos-wal`: lo que dejes allí se retira solo a los 7 días). Ejecútala **dentro de la imagen de PostgreSQL publicada**, que trae el mismo `rclone` que hará el respaldo (el 1.60 de Ubuntu 24.04 respondió `501 NotImplemented` al subir): `docker run --rm -it --entrypoint sh <IMAGEN_POSTGRES>` y pega allí el bloque, **con cada línea `read` por separado**. Si sale `Using anonymous credentials`, `secret_access_key not found` o `didn't find section`, faltan variables o su `export`: ese «rechazado» no prueba nada.

```bash
export RCLONE_CONFIG_PRUEBA_TYPE=s3 RCLONE_CONFIG_PRUEBA_PROVIDER=Cloudflare RCLONE_CONFIG_PRUEBA_REGION=auto
export RCLONE_CONFIG_PRUEBA_ENDPOINT=https://<account-id>.r2.cloudflarestorage.com
read -r -p "Access Key ID: " RCLONE_CONFIG_PRUEBA_ACCESS_KEY_ID; read -r -s -p "Secret Access Key: " RCLONE_CONFIG_PRUEBA_SECRET_ACCESS_KEY; echo
export RCLONE_CONFIG_PRUEBA_ACCESS_KEY_ID RCLONE_CONFIG_PRUEBA_SECRET_ACCESS_KEY
echo uno > /tmp/uno.txt && echo "este es el segundo contenido" > /tmp/dos.txt
o="--s3-no-check-bucket --ignore-times --retries 1 -v"     # --ignore-times: sin él rclone puede no intentar la subida
a=prueba:respaldos-wal/prueba-t47-a; b=prueba:respaldos-wal/prueba-t47-b
rclone copyto $o /tmp/uno.txt $a && echo "bien: subió" || echo "MAL"
rclone copyto $o /tmp/dos.txt $b && echo "bien: subió" || echo "MAL"
rclone deletefile --retries 1 -v $a && echo "MAL: se pudo borrar" || echo "rechazado"
rclone copyto $o /tmp/dos.txt $a && echo "MAL: se sobrescribió" || echo "rechazado"
rclone copyto $o --s3-upload-cutoff 0 /tmp/dos.txt $a && echo "MAL: se sobrescribió en varias partes" || echo "rechazado"
rclone copyto $o $b $a && echo "MAL: se sobrescribió copiando" || echo "rechazado"
rclone cat $a                                              # DEBE decir «uno»
rclone lsd prueba:                                         # no debe mostrar contenedores ajenos a respaldos-*
```

**En cada «rechazado» debe verse encima el motivo `ObjectLockedByBucketPolicy` o un error 409**; un rechazo por otra causa (clave mal pegada, 403, red) no prueba el bloqueo.

**Ese token no lee ni cambia las reglas.** Con el *Token value* de `respaldos-escritor`, sin que quede en el historial (lo que se envía en los `PUT` es la regla que ya hay: si se aceptara, no cambiaría nada):

```bash
read -r -s -p "Token value del escritor: " v; echo
api=https://api.cloudflare.com/client/v4; cuenta=<account-id>
printf 'header = "Authorization: Bearer %s"\n' "$v" | curl --disable -s --config - $api/user/tokens/verify; echo
pedir() { printf 'header = "Authorization: Bearer %s"\n' "$v" | curl --disable -s -o /dev/null -w "$1 $2 -> %{http_code}\n" --config - -X "$1" ${3:+-H "Content-Type: application/json" --data "$3"} "$api/accounts/$cuenta/r2/buckets/respaldos-wal$2"; }
pedir GET /lock
pedir GET /lifecycle
pedir PUT /lock '{"rules":[{"id":"retencion-7-dias","enabled":true,"condition":{"type":"Age","maxAgeSeconds":604800}}]}'
pedir PUT /lifecycle '{"rules":[{"id":"retiro-a-los-7-dias","enabled":true,"conditions":{"prefix":""},"deleteObjectsTransition":{"condition":{"type":"Age","maxAge":604800}},"abortMultipartUploadsTransition":{"condition":{"type":"Age","maxAge":86400}}}]}'
unset v pedir
```

La primera respuesta debe decir `"status":"active"` (si el panel lo creó como token de cuenta, usa `…/accounts/<account-id>/tokens/verify`) y las cuatro líneas siguientes deben terminar en **403**: un 200 es un fallo grave; un 400 o un 401 no prueban nada.

**No alcanza otro contenedor.** Crea en el panel un contenedor vacío `t47-ajeno` y comprueba que `rclone lsf prueba:t47-ajeno` y `rclone copyto $o /tmp/uno.txt prueba:t47-ajeno/x` **fallan** (403 / `AccessDenied`); vacíalo y bórralo al terminar. El contenedor debe existir (un `NoSuchBucket` no prueba nada). Si **funcionan**, el token quedó para todos los contenedores o como administrador: edítalo a «Lectura y escritura de objetos», solo los cuatro `respaldos-*`, repite y revisa también `respaldos-lector`. Y que las claves de `catalogo-archivos` (Oracle) no abren R2 ni las de R2 abren Oracle: define otro remoto con las claves de unas y el endpoint del otro y `rclone lsd` debe fallar.

Anota cada resultado en `progress/ensayos/AAAA-MM-DD-T47-r2.md` (sin pegar claves). **Si algo que debía fallar funcionó, no actives los respaldos y avisa.** Cierra la terminal al terminar.

## 10. Paso 6 — Los secretos (en tu equipo, nunca en el repositorio)

`scripts/generar-secretos.sh` crea **un archivo por servicio y por VM** con valores aleatorios (contraseñas, claves de firma, credenciales entre servicios, certificados de la red privada, el par de claves de cifrado de respaldos). Lo que solo puede dar un tercero (Gmail, Turnstile, almacén, túnel) queda como `CAMBIAR`.

**[Tu equipo]**

```bash
cd ~/BabelHub
bash scripts/generar-secretos.sh --destino ~/babelhub-secretos \
  --dominio babel-hub.shop --entorno staging \
  --ip-ventas 10.0.0.10 --ip-inventario 10.0.0.20
```

**TLS de PostgreSQL (AM24):** el generador también emite `tls-postgres-cert.pem` y `tls-postgres-key.pem` (solo en la carpeta de VM-INVENTARIO) y deja todas las cadenas de conexión con `SSL Mode=VerifyFull` y la de Evolution con `sslmode=require&sslaccept=strict&sslcert=/run/secrets/tls-ca.pem` (Prisma, el cliente de Evolution, ignora `verify-full`). No tienes que editar nada; `desplegar.sh` se niega a desplegar si alguna cadena no pide TLS verificado.

`--entorno staging` (el valor por defecto) deja el E-commerce en **`Staging` sin pasarela (`ninguna`)**, la tienda pública que todavía no cobra (fase 1, §15.1); añade `--pasarela simulador` solo si quieres la pasarela simulada (§15.1, «Alternar la pasarela en Staging»); `--entorno production` (solo cuando el adaptador de Mercado Pago pase sus pruebas y tengas sus credenciales de producción) lo deja en `Production` con `mercadopago` y te pide la Public Key y el Access Token. **A confirmar:** hasta que `generar-secretos.sh` y `desplegar.sh` se adapten (T60 de `ecommerce-pagos`), siguen escritos para `culqi` y `sk_live_…` y no sirven para pasar a `Production` con Mercado Pago. El dominio es `babel-hub.shop`: la tienda atiende `babel-hub.shop` y `www.babel-hub.shop`, y la gestión `gestion.babel-hub.shop` (§2.1).

**Qué debes ver:** «Listo. Se generaron los secretos de las dos VMs» y «Falta completar N valores «CAMBIAR»». Se crean `inventario/`, `ventas/`, `custodia/` y `PENDIENTES.txt`. Si la carpeta ya existe con archivos, el script **se niega** (no pisa secretos). **Si generaste tus secretos con una versión anterior** (la que creaba una carpeta `borde/` y pedía `--ip-borde`), vuelve a generarlos en una carpeta nueva: cambió en quién confía cada servicio.

### 10.1 Custodia: lo más importante de toda la guía

`~/babelhub-secretos/custodia/` tiene **la clave privada de `age`** (descifra TODOS los respaldos, que contienen datos personales) y **la llave de la CA privada**. **Nunca van a una VM.**

1. Copia `custodia/age-clave-privada.txt` a **dos lugares distintos fuera de línea** (por ejemplo dos memorias USB guardadas en sitios diferentes). Sin esta clave, los respaldos son **irrecuperables**.
2. Llena `infra/respaldos/custodia.md` (titular, destinatario público `age1…`, dónde están las dos copias) y comprueba: `bash scripts/comprobar-custodia.sh --entorno ~/babelhub-secretos/inventario/postgres.env`.
3. En Windows/WSL los permisos `600` pueden **no aplicarse** si la carpeta está bajo `/mnt/c`: genera los secretos dentro del sistema de archivos de WSL (`~/…`), no en `C:\`. `desplegar.sh` los vuelve a comprobar en la VM.

### 10.2 Completar los `CAMBIAR`

```bash
cat ~/babelhub-secretos/PENDIENTES.txt          # la lista, por archivo
nano ~/babelhub-secretos/inventario/ecommerce-gestion.env
```

| Qué | De dónde sale |
| :--- | :--- |
| `…Smtp__Servidor`, `…Smtp__Cuenta`, `…Smtp__Remitente`, `…Smtp__Credencial` | Gmail: servidor `smtp.gmail.com`; cuenta y remitente tu Gmail; credencial = la **contraseña de aplicación** (16 letras; escríbela sin espacios). |
| `…Turnstile__ClaveDeSitio` y `…Secreto` | **Créalo ahora, antes de copiar las carpetas** (VM-INVENTARIO ya lo exige y no necesita el túnel): Cloudflare → *Turnstile → Add site* (está en el menú de la cuenta, no dentro del dominio; modo **Managed** y *pre-clearance* apagado), hostnames `babel-hub.shop`, `www.babel-hub.shop` y `gestion.babel-hub.shop`; clave de sitio (`0x4…`, pública) y clave secreta, en `ecommerce.env` y `ecommerce-gestion.env`. |
| `…Almacen__Catalogo__*`, `…Biblioteca__*`, `…Supresiones__*` | §9: las claves de cada credencial; `Endpoint` = `https://<espacio>.compat.objectstorage.sa-santiago-1.oraclecloud.com`. |
| `…Web__OrigenDelAlmacen` (ventas) | El origen `https://<espacio>.compat.objectstorage.sa-santiago-1.oraclecloud.com` (igual al host del endpoint de `biblioteca-lector`). |
| `postgres.env`: `RCLONE_CONFIG_ALMACEN_ENDPOINT`, `…ACCESS_KEY_ID`, `…SECRET_ACCESS_KEY` | §9b.3: el endpoint de R2 y las claves de **`respaldos-escritor`** (el proveedor `Cloudflare` y la región `auto` ya vienen escritos). Nunca el token de administración. |
| `aviso.env` (inventario) | Un correo propio de esa VM para el aviso del espacio reservado: `AUX_SMTP_URL=smtps://smtp.gmail.com:465` (**`smtps://`**, con TLS), usuario, contraseña de aplicación, remitente y destinatario (tú). |
| `…Contacto__Telefono`, `…Contacto__Correo`, `…Contacto__Direccion` (`ecommerce.env` y `ecommerce-gestion.env`) | **El teléfono, el correo y la dirección de contacto que mostrará la tienda** (se muestra en la tienda; Culqi lo exigía, y si Mercado Pago lo exige está **a confirmar**). Son **datos personales tuyos: nunca los escribas en el repositorio**; solo van aquí. `desplegar.sh` no continúa mientras digan `CAMBIAR`. |
| `…Pagos__LlavePrivada`, `…Pagos__LlavePublica` y `…Pagos__Ambiente` | **Solo con `--entorno production`** (y `Production` solo con `produccion`): el **Access Token** de producción de Mercado Pago (secreto), su **Public Key** y el ambiente declarado (`produccion`; `pruebas` solo vale en `Development` y `Test`). El prefijo `sk_live_…` de Culqi ya no aplica y las credenciales de prueba de Perú también empiezan con `APP_USR-`, así que el prefijo no distingue el ambiente. En `Staging` **no** llevan nada (el script se niega si hay una llave). El generador y `desplegar.sh` todavía no escriben ni validan estas tres variables (**a confirmar**, T60). |
| `…Integraciones__mercadopago__Secreto` | **Opcional por ahora:** la clave secreta de los avisos del panel de Mercado Pago. Sin ella la entrada de avisos queda deshabilitada y el estado de un pago lo confirma la consulta de cada minuto (PAG-60); no registres webhooks todavía. |
| `cloudflared.env` (ventas) | El token del túnel (§12.3). |

**El entorno y la pasarela (`ASPNETCORE_ENVIRONMENT` y `BABELHUB__Pagos__Pasarela`) ya vienen escritos** por el generador en `ecommerce.env` y `ecommerce-gestion.env` y son lo único que cambia al pasar de `Staging` a `Production` (§15.1, fase 2). `desplegar.sh` se niega si faltan, si no son coherentes (`Staging` con `ninguna` o `simulador`; `Production` con `mercadopago`, su ambiente `produccion`, la Public Key y el Access Token; **a confirmar** hasta que el script se adapte: hoy exige `culqi` y `sk_live_…`) o si el entorno no es ninguno de los dos. **Si generaste tu carpeta antes del 2026-11-26, dice `simulador`:** para la tienda pública sin cobro cámbiala a `ninguna` en los dos archivos (§15.1, «Alternar la pasarela en Staging»).

Edita con `nano`, guarda con `Ctrl+O`, `Enter`, y sal con `Ctrl+X`. No dejes comillas ni espacios alrededor del `=`.

### 10.3 Copiar cada carpeta **solo** a su VM

```bash
cd ~/babelhub-secretos
scp -r inventario babelhub-inventario:/tmp/secretos-inventario
scp -r ventas     babelhub-ventas:/tmp/secretos-ventas
```

**Nunca** copies la carpeta `~/babelhub-secretos` entera ni `custodia/`: `desplegar.sh` se niega a desplegar si ve una clave privada ajena en la carpeta de la VM. En cada VM, deja los secretos fuera del repositorio y solo legibles por root:

**[VM-X]** Cambia la **primera línea** según la VM (VM-INVENTARIO: `VM=inventario`; VM-VENTAS: `VM=ventas`) y pega el bloque entero. **Antes de reemplazar nada comprueba en qué máquina estás**: copiar la carpeta de una VM en la otra es fácil (los dos accesos SSH se parecen) y borraría los secretos buenos.

```bash
VM=inventario
case "$VM" in inventario) IP=10.0.0.20; PROPIO=postgres.env ;; ventas) IP=10.0.0.10; PROPIO=ecommerce.env ;; *) IP=ninguna; PROPIO=ninguno ;; esac
hostname; hostname -I
if hostname -I | grep -qw "$IP" && test -f "/tmp/secretos-$VM/$PROPIO"; then
  sudo mkdir -p /etc/babelhub && sudo rm -rf /etc/babelhub/secretos \
    && sudo mv "/tmp/secretos-$VM" /etc/babelhub/secretos \
    && sudo sh -c 'chown -R root:root /etc/babelhub/secretos && chmod 700 /etc/babelhub/secretos && chmod 600 /etc/babelhub/secretos/*' \
    && sudo ls -l /etc/babelhub/secretos
else
  echo "PARA: esta máquina no es la de «$VM» o /tmp/secretos-$VM no trae $PROPIO. No se ha tocado nada."
fi
```

**Debes ver** el nombre de la máquina (el que le diste en §7.3), su dirección privada y todos los archivos `-rw-------  root root`. Si dice «PARA», estás en la VM equivocada, falta copiar la carpeta o quedó anidada por copiarla dos veces: no sigas. **Si en esta máquina quedó la carpeta de la otra VM, bórrala** (trae secretos que no le corresponden): en VM-INVENTARIO, `rm -rf /tmp/secretos-ventas`; en VM-VENTAS, `rm -rf /tmp/secretos-inventario`. (Los permisos se cambian con `sudo sh -c` porque, con la carpeta en `700`, tu usuario no puede expandir el comodín `*`.)

**Cómo deshacer / rotar:** vuelve a generar en una carpeta **nueva** (el script nunca pisa) y repite; para rotar credenciales de una VM en marcha: `scripts/rotar-credenciales.sh` (ver su cabecera).

## 11. Paso 7 — Etapa 1: VM-INVENTARIO

Corre PostgreSQL, el Inventario y la réplica de gestión. Es la VM más crítica (guarda la base de datos).

**[VM-INVENTARIO]** — pega tus tres líneas de digest del paso 5 (con los valores reales):

```bash
cd /opt/babelhub
sudo env \
  BABELHUB_SECRETOS=/etc/babelhub/secretos \
  IP_PRIVADA=10.0.0.20 \
  IP_VENTAS=10.0.0.10 \
  IMAGEN_POSTGRES=ghcr.io/<propietario>/babelhub-postgres@sha256:<64> \
  IMAGEN_INVENTARIO=ghcr.io/<propietario>/babelhub-inventario@sha256:<64> \
  IMAGEN_ECOMMERCE=ghcr.io/<propietario>/babelhub-ecommerce@sha256:<64> \
  scripts/desplegar.sh inventario
```

(`IP_VENTAS` es la dirección de VM-VENTAS: la réplica de gestión solo cree la IP del cliente que le llega desde ella.)

(La réplica de gestión del E-commerce corre en **`Staging`**, igual que la tienda: ya arranca sin el adaptador de la pasarela real, §0. Si prefieres desplegar primero solo PostgreSQL y el Inventario, agrega `--sin ecommerce-gestion`; la migración de la base del E-commerce corre igual, porque la hace el script.)

**Qué debes ver, en este orden:**

1. Descarga de las imágenes (`Pulling…`).
2. `Migrando las bases (esquemas y roles)...` y líneas `paso: roles`, `paso: plataforma`… hasta `migracion: inventario al día (… pasos, … cuentas)` y `migracion: ecommerce al día (15 pasos, 3 cuentas)` (el paso 15 es `textos-vigentes`: siembra, **una sola vez y sin pisar nada**, la versión de los textos legales de `migrador.env`; sin esa fila nadie podría aceptar los textos ni comprar).

   **Textos legales definitivos (desde el 2026-11-26):** `migrador.env` siembra la versión `1.0`. Si ya habías migrado con `0.1-provisional` (carpeta de secretos o base anteriores), la siembra **no la pisa**: tras desplegar la imagen nueva, fija la versión con la sentencia de [`infra/README.md`](../../infra/README.md) («Versión de los textos legales») usando las de `versiones-de-referencia-de-textos.json`, **antes** de crear la cuenta de prueba. Si tu carpeta de secretos dice `0.1-provisional` y aún no desplegaste, cambia ese valor a `1.0` en `inventario/migrador.env`.
3. `ok postgres`, `ok inventario`, `ok ecommerce-gestion`, `ok tarea diaria de respaldo (/etc/cron.d/babelhub-respaldo)` y `VM inventario desplegada y sana.`

**Si falla:** el script **nombra** cada cosa que falta («falta la clave X en postgres.env», «aviso.env es de … debe ser de root», «CAMBIAR sin completar»). Corrige y vuelve a ejecutar: **es idempotente** (repetirlo no rompe nada). Si dice «no es una imagen publicada con su digest», copiaste mal una línea del paso 5.

### 11.1 Comprobaciones

```bash
sudo docker ps --format 'table {{.Names}}\t{{.Status}}'                                  # todos «(healthy)»
sudo docker logs --tail 20 babelhub-inventario-postgres-1                                # sin FATAL
sudo docker exec babelhub-inventario-postgres-1 pg_isready -d postgres                   # «accepting connections»
# El Inventario por HTTPS, validando el certificado con tu CA privada:
sudo docker run --rm --user 0 --read-only --cap-drop ALL --security-opt no-new-privileges --network babelhub-inventario_default -v /etc/babelhub/secretos/tls-ca.pem:/ca.pem:ro \
  curlimages/curl@sha256:3fb7e13e5d179a845c97d78204f3f1064d1907037f26a3ebf91710571151fd93 \
  -sS --cacert /ca.pem https://inventario:8443/health/ready
```

(`--user 0`: el certificado de la CA quedó `600` y de `root`; sin esa opción `curl` no puede leerlo. El contenedor se borra al terminar.)

**Debes ver** `{"estado":"listo","componentes":[{"nombre":"base-de-datos","estado":"ok"}]}`. En los registros de PostgreSQL **no** debe haber errores de `respaldos:`; si los hay, revisa las claves de R2 en `postgres.env` (mientras falle, los cambios se acumulan en la VM hasta unos 4 GB y recibirás avisos del espacio reservado).

**Primer respaldo y su comprobación:**

```bash
sudo docker exec babelhub-inventario-postgres-1 /opt/babelhub/respaldar.sh --bajo-demanda
```

Debe terminar sin error y decir `respaldos: subido respaldos-diarios/AAAA-MM-DD/…tar.zst.age` (dos veces: el clúster y la configuración). En el panel de R2, `respaldos-wal` recibe un objeto `…zst.age` cada pocos minutos. **Un respaldo que nunca se restauró no es un respaldo**: el spike T01 (§15.4) lo comprueba.

**Cómo deshacer** (sin perder datos): `cd /opt/babelhub/infra && sudo env BABELHUB_SECRETOS=… IP_PRIVADA=… IP_VENTAS=… IMAGEN_…=… docker compose -f docker-compose.inventario.yml down` (**sin `-v`**).

## 12. Paso 8 — Etapa 2: Cloudflare, el dominio, el túnel y Access (antes de VM-VENTAS)

### 12.1 Pasar el dominio de Spaceship a Cloudflare

> **Tu dominio ya está en Cloudflare, con SSL** (2026-11-23): si ves «Great news! Cloudflare is now protecting your site» en el *Overview* de `babel-hub.shop`, **salta este apartado** y sigue en §12.2.

1. Cloudflare → *Add a domain* → tu dominio → plan **Free** → *Continue*. Importará los registros DNS que ya tengas; revísalos.
2. Cloudflare te muestra **dos nameservers** (por ejemplo `xxx.ns.cloudflare.com` y `yyy.ns.cloudflare.com`).
3. **Spaceship** → *Domains* → tu dominio → *Nameservers* → *Custom nameservers* → pega los dos de Cloudflare → guardar. Si tienes **DNSSEC** activo en Spaceship, desactívalo primero (si no, el dominio deja de resolver).
4. Espera. Cloudflare te envía un correo cuando el dominio queda **Active** (de minutos a 24 horas). **No sigas hasta verlo activo.**

**Qué debes ver:** en Cloudflare, *Overview* del dominio con «Great news! Cloudflare is now protecting your site».

### 12.2 TLS y seguridad básica (certificado válido: requisito de la pasarela)

En *SSL/TLS → Overview*: modo **Full (strict)**; *SSL/TLS → Edge Certificates*: **Always Use HTTPS = On**, **Minimum TLS Version = 1.2**, **Automatic HTTPS Rewrites = On**. El certificado del borde es **Universal SSL** (gratuito y válido) y se emite solo cuando el dominio está activo. *Security → Settings*: **Bot Fight Mode = On**. *Security → WAF → Managed rules*: activa el conjunto gratuito de Cloudflare. Mercado Pago exige **SSL** en producción (requisito de producción, `docs/02-arquitectura-de-software/08-investigacion-pasarela-mercado-pago.md`, F15) y, si se activan los avisos, una URL de avisos con certificado válido (**a confirmar** en el panel): lo da este paso.

**Qué hace cada ajuste y qué hace la aplicación por su cuenta** (revisado en el código el 2026-11-23, con pruebas):

| Pieza | Qué ocurre |
| :--- | :--- |
| **Always Use HTTPS** | Cloudflare responde `301` a todo `http://` **antes** de que llegue al túnel: es la regla que ve el público. |
| **Full (strict)** | Cloudflare exige un certificado válido en el origen. Con un **túnel** la conexión Cloudflare ↔ origen ya va cifrada por el propio túnel, así que este modo no cambia nada en esta arquitectura; se deja en *strict* por si algún día se publica un origen sin túnel. |
| **El túnel y Nginx** | Reciben HTTPS en Cloudflare y entregan HTTP **dentro** de VM-VENTAS (y, para la gestión, hacia VM-INVENTARIO por la red privada); Nginx pasa tal cual la cabecera `X-Forwarded-Proto` que fija Cloudflare (la aplicación nunca ve la conexión del usuario). |
| **La aplicación** | Toma **solo** `X-Forwarded-Proto` para ver `https` (así las cookies `__Host-…` y el antiforgery funcionan); **redirige con `308` a `https://` lo que el borde declare `http`** aunque Always Use HTTPS no estuviera activo (defensa en profundidad; la salud no se redirige); envía **HSTS** (`max-age=31536000`) en toda respuesta; marca las cookies de sesión `Secure` y `HttpOnly`; y ninguna vista ni recurso propio pide nada por `http://` (no hay contenido mixto; lo verifica una prueba que barre las vistas y los recursos). |
| **HSTS de Cloudflare** | **No lo actives:** lo envía la aplicación (con dos hosts distintos, un `includeSubDomains` desde Cloudflare afectaría también a la gestión sin que lo decidas). |

**Apaga *Email Address Obfuscation*** (*Scrape Shield*): reescribe el correo de contacto visible de la tienda. El *Bot Fight Mode* gratuito **no admite excepciones**: si fallaran los avisos de Mercado Pago (hoy deshabilitados), revísalo.

**Limpia el DNS antes del túnel:** borra los registros `A` aparcados del apex que importó Cloudflare (chocan con los `CNAME` del túnel). Si el dominio no envía correo, añade los `TXT` SPF `v=spf1 -all` en el apex y DMARC `v=DMARC1; p=reject` en `_dmarc`, para que nadie suplante tu dominio.

En la regla siguiente, usa la condición **equals**; si Cloudflare avisa de que falta un registro DNS para `www`, elige *Ignore and deploy rule anyway* (el registro lo crea el túnel).

**Redirigir `www` al apex** (para que la tienda tenga un solo nombre): *Rules → Redirect Rules → Create rule* → nombre `www-al-apex`; *When incoming requests match*: **Hostname equals `www.babel-hub.shop`**; *Then*: **Dynamic**, expresión `concat("https://babel-hub.shop", http.request.uri.path)`, código **301**, **Preserve query string**. (Se hace en Cloudflare y no en Nginx para que todo el que llegue vea una sola redirección en el borde.)

(Las comprobaciones con `curl` se hacen cuando la tienda ya responde: §13.3.)

### 12.3 El túnel

*Zero Trust* (primera vez: elige el plan gratis) → *Networks → Tunnels → Create a tunnel → Cloudflared* → nombre `babelhub` → en «Install and run connectors» **no ejecutes lo que te muestra**: solo copia el **token** (la cadena larga después de `--token`). Ese token es un secreto: ponlo en `ventas/cloudflared.env` (`TUNNEL_TOKEN=…`) y copia ese archivo a VM-VENTAS (§10.3).

*Public Hostnames* (agrega tres):

| Hostname | Servicio |
| :--- | :--- |
| `babel-hub.shop` | `HTTP` → `nginx:8080` |
| `www.babel-hub.shop` | `HTTP` → `nginx:8080` |
| `gestion.babel-hub.shop` | `HTTP` → `nginx:8080` |

Los tres apuntan a `nginx:8080`: el Nginx de VM-VENTAS enruta por el nombre de host (la tienda al E-commerce de la misma VM; `gestion.` a la réplica de VM-INVENTARIO). Usa **un solo conector** (el que despliega la guía): no arranques `cloudflared` en ningún otro sitio con este token. Cloudflare crea solo los registros DNS (`CNAME`) de cada hostname.

### 12.4 Cloudflare Access para la gestión (obligatorio)

En la consola actual, **primero crea la política**: *Zero Trust → Access → Policies → Add a policy*, nombre `personal`, acción **Allow**, regla *Emails* = los correos del personal autorizado. **Después la aplicación**: *Access → Applications → Add an application → Self-hosted*, dominio `gestion.babel-hub.shop`, *Add existing policy* → `personal`; el nombre (`gestion`) y la duración de la sesión se piden al final. Comprueba que la política diga *Used by applications: 1* y que en *Identity providers* esté *One-time PIN*. En el plan gratuito el método es el **código de un solo uso por correo**. Para exigir un segundo factor real, añade en *Settings → Authentication* un proveedor de identidad (Google o GitHub) con verificación en dos pasos y haz que la política lo **requiera**. Sin esto, **cualquiera podría llegar a la pantalla de ingreso del personal**.

### 12.5 Copiar el token a VM-VENTAS

Con `TUNNEL_TOKEN` ya en `ventas/cloudflared.env`, copia la carpeta `ventas` actualizada a VM-VENTAS como en §10.3 (Turnstile ya lo completaste en §10.2).

## 13. Paso 9 — Etapa 3: VM-VENTAS (tienda y entrada pública)

Aquí corren `cloudflared` y Nginx junto al E-commerce, en dos redes de Docker propias: `cloudflared` solo habla con Nginx, y el E-commerce solo cree la IP del cliente que le entrega Nginx. Ninguno de los dos publica puertos.

### 13.1 Desplegar

**[VM-VENTAS]**

```bash
cd /opt/babelhub
sudo env \
  BABELHUB_SECRETOS=/etc/babelhub/secretos \
  IP_PRIVADA=10.0.0.10 \
  IP_INVENTARIO=10.0.0.20 \
  IMAGEN_ECOMMERCE=ghcr.io/<propietario>/babelhub-ecommerce@sha256:<64> \
  scripts/desplegar.sh ventas --sin evolution-api
```

(`evolution-api` espera el número de WhatsApp, §15.3. `IP_INVENTARIO` es la dirección a la que Nginx envía la gestión.)

**Qué debes ver:** `ok nginx`, `ok ecommerce`, `ok redis`, `ok redis-contadores`, `ok n8n`, `ok cloudflared` y `VM ventas desplegada y sana.` Si el E-commerce no arranca, `sudo docker logs --tail 50 babelhub-ventas-ecommerce-1` nombra la variable que falla (nunca su valor): lo típico es un `CAMBIAR` sin completar, `BABELHUB__Pagos__Pasarela` incoherente con el entorno, o `ninguna` o el simulador en `Production`.

**Si falla con «Pool overlaps with other one on this address space»:** alguna red de Docker de la VM ya usa `10.213.10.0/28` o `10.213.11.0/28`. `sudo docker network ls` y borra la que no sea de BabelHub.

### 13.2 Comprobaciones dentro de la VM (obligatorias la primera vez)

En tu equipo se probó el camino de la entrada con las imágenes reales, pero **no** con el cortafuegos (`iptables`) de la imagen de Oracle. Compruébalo en la VM; no cambia nada:

```bash
# 1. Nginx llega al E-commerce por la red interna de Docker:
sudo docker exec babelhub-ventas-nginx-1 wget -qO- -T 5 --header='Host: babel-hub.shop' http://ecommerce:8080/health/live
# 2. Nginx llega a la réplica de gestión en VM-INVENTARIO (lista de seguridad y cortafuegos de la otra VM):
sudo docker exec babelhub-ventas-nginx-1 wget -qO- -T 5 --header='Host: gestion.babel-hub.shop' http://ecommerce-gestion:8081/health/live
# 3. El túnel salió a Internet (deben salir líneas):
sudo docker logs babelhub-ventas-cloudflared-1 2>&1 | grep -i "registered tunnel connection"
# 4. Nada de la entrada quedó publicado en la VM (no debe salir ninguna línea con nginx ni cloudflared):
sudo docker ps --format '{{.Names}} {{.Ports}}' | grep -E 'nginx|cloudflared' | grep -- '->' || echo "sin puertos publicados: correcto"
```

Y comprueba que **solo Nginx** llega a la réplica de gestión (la regla la instala `desplegar.sh ventas` y se repone cada minuto):

```bash
# 5. Desde cualquier otro contenedor no se puede llegar:
sudo docker run --rm --network babelhub-ventas_default redis:7-alpine@sha256:7f7d30b7fdd09467bac58198a1f166dd69789d348d4fe859cccb20e0cf287fbe \
  sh -c 'nc -z -w 5 10.0.0.20 8082 && echo "control: llega al 8082" || echo "ATENCION: la prueba no sirve, no llega ni al 8082";
         nc -z -w 5 10.0.0.20 8081 && echo "MAL: llega al 8081" || echo "correcto: 8081 bloqueado"'
sudo iptables -S DOCKER-USER      # debe aparecer la regla que descarta 10.0.0.20:8081 salvo desde 10.213.10.3
```

**Debes ver** en 5 las dos líneas «control: llega al 8082» y «correcto: 8081 bloqueado» (sin la primera la prueba no demuestra nada). Si dice «MAL: llega», no sigas: repite `desplegar.sh ventas`, comprueba `systemctl is-active cron` y revisa `/etc/cron.d/babelhub-gestion`. **La primera vez, reinicia VM-VENTAS (`sudo reboot`), espera dos minutos y repite la comprobación 5**: confirma que la regla vuelve sola.

**Debes ver** una respuesta de salud en 1 y 2, al menos una línea en 3 y «sin puertos publicados» en 4. Si 1 falla con las dos VMs sanas, el cortafuegos de Oracle está cortando el tráfico entre contenedores: guarda la salida de `sudo iptables -S FORWARD` y avisa (no borres reglas). Si falla solo 2, revisa la regla TCP 8081 desde `10.0.0.10/32` (§7.1).

*(Comprobación opcional: un contenedor hacia un puerto publicado en la dirección privada de **su propia** VM. El diseño no lo necesita; solo importaría si algún día se separa Nginx en otro Compose. `sudo docker run --rm redis:7-alpine@sha256:7f7d30b7fdd09467bac58198a1f166dd69789d348d4fe859cccb20e0cf287fbe sh -c 'nc -z -w 5 10.0.0.10 6380 && echo llega || echo "no llega"'`.)*

**Paneles de n8n y Evolution:** no están en Internet. Se alcanzan con un túnel SSH desde tu equipo: `ssh -L 5678:127.0.0.1:5678 babelhub-ventas` y abres <http://localhost:5678>.

### 13.3 Humo de punta a punta

**[Tu equipo]**

```bash
curl -s  https://babel-hub.shop/health              # «ok» (lo responde Nginx)
curl -s  https://babel-hub.shop/health/live          # respuesta del E-commerce
curl -s -o /dev/null -w '%{http_code}\n' https://babel-hub.shop/   # «200» (E-commerce en Staging); sin errores de certificado. Con GET: la portada responde 405 a «curl -I» (HEAD)
curl -s -o /dev/null -D - https://gestion.babel-hub.shop/ | head -3  # redirige a la pantalla de Cloudflare Access (no a la app)
curl -s  https://babel-hub.shop/ | grep -c "data-bh-pagos-simulados"   # 0 con la pasarela «ninguna» (no debe haber avisos); 1 con «simulador»
```

Entra además a `https://gestion.babel-hub.shop` en el navegador, pasa Access y comprueba que aparece el ingreso del personal. La raíz de la gestión lleva al ingreso (`/ingreso`) y, si ya habías ingresado, a la pantalla de tu rol (catálogo nacional para la administración, envíos para la sucursal y logística). Esto rige **desde `v0.1.3`**: en `v0.1.2` la raíz respondía `ECO-NO-ENCONTRADO` y había que abrir `https://gestion.babel-hub.shop/ingreso`.

Y la redirección a HTTPS (sin `-k`: no debe haber errores de certificado):

```bash
curl -sI http://babel-hub.shop/       | head -3     # 301 → https://babel-hub.shop/
curl -s -o /dev/null -D - https://babel-hub.shop/ | grep -i strict-transport-security   # GET (no HEAD)
curl -sI https://www.babel-hub.shop/  | head -3     # 301 → https://babel-hub.shop/
```

**Desde tu equipo, comprueba que Internet no llega a ningún puerto interno** (pon las IP **públicas** de las dos VMs; el puerto 22 debe salir **ABIERTO**, que demuestra que la prueba llega a la VM, y todos los demás «cerrado»):

```bash
for ip in <IP pública de vm-ventas> <IP pública de vm-inventario>; do for p in 22 80 443 5432 5678 6380 8080 8081 8082 8443; do
  timeout 5 bash -c "</dev/tcp/$ip/$p" 2>/dev/null && echo "ABIERTO $ip:$p" || echo "cerrado $ip:$p"; done; done
```

Si algún puerto distinto del 22 dice «ABIERTO», quita de la Security List la regla que lo permite **antes de seguir**; si el 22 sale «cerrado», revisa la IP o prueba desde otra red: la prueba no vale.

**Si falla:** `502` = Nginx no alcanza al E-commerce (tienda: `sudo docker logs --tail 50 babelhub-ventas-nginx-1`; gestión: regla 8081, §7.1); error de certificado = el dominio aún no está activo en Cloudflare; `1033`/`530` = el túnel no está conectado (token mal copiado); `400` en la gestión = falta `gestion.babel-hub.shop` en los hosts permitidos de `ecommerce-gestion.env`.

**Cómo deshacer:** `down` del Compose de VM-VENTAS; en Cloudflare, borra el túnel y sus hostnames; para devolver el dominio a Spaceship, cambia los nameservers de vuelta.

## 14. Paso 10 — Etapa 4: sin VM-AUX (lo que haces tú mientras tanto)

VM-AUX (la vigilancia **desde fuera** de la VM de datos) está **aplazada**. No instales sus scripts (`scripts/vm-aux/`) en ninguna de las dos VMs: sus credenciales quedarían junto a lo que vigilan. Mientras tanto **no tienes** (detalle en `docs/02-arquitectura-de-software/05-despliegue.md` §6.2): aviso externo si fallan los respaldos o cae VM-INVENTARIO, sellos horarios y copia diaria del registro de supresiones, vigilancia de la retención, latido externo, alertas de ingreso SSH ni un punto único de salto. Y si cae VM-VENTAS tampoco puedes entrar a la gestión.

Haz esto:

1. **Monitor externo** gratuito (por ejemplo en healthchecks.io o UptimeRobot) que pida `https://babel-hub.shop/health/live` cada pocos minutos y te avise por correo.
2. **[Tu equipo]** Disco cifrado de las dos VMs (T38): `bash scripts/verificar-cifrado-de-disco.sh --instancia <ocid de la VM> --compartimento <ocid> --dominio <AD>` para `vm-inventario` y `vm-ventas`. Debe decir que el volumen está `AVAILABLE` con clave de Oracle. Guarda la salida.
3. Una vez por semana, en cada VM: `last -20` y `sudo journalctl -u ssh --since "7 days ago" | grep -i accepted` (solo tus ingresos).
4. **Cada día, comprueba el respaldo** (nadie te avisará si falla, y el archivo de cambios solo dura 7 días). **[Tu equipo]**, con las claves de `respaldos-lector` guardadas fuera del repositorio en un archivo tuyo con permisos 600 (`~/.config/babelhub/r2-lector.env`, con las líneas `export RCLONE_CONFIG_LECTOR_TYPE=s3`, `…_PROVIDER=Cloudflare`, `…_REGION=auto`, `…_ENDPOINT=…`, `…_ACCESS_KEY_ID=…` y `…_SECRET_ACCESS_KEY=…`):

   ```bash
   . ~/.config/babelhub/r2-lector.env && echo "== copias de las ultimas 24 horas" && TZ=UTC rclone lsf -R --files-only --use-server-modtime --max-age 24h --format tp --separator ' ' lector:respaldos-diarios | sort && echo "== ultimo cambio archivado" && TZ=UTC rclone lsf -R --files-only --use-server-modtime --max-age 24h --format tp --separator ' ' lector:respaldos-wal | sort | tail -n 1
   ```

   **Debes ver exactamente dos objetos** `…tar.zst.age` (el clúster y `-config-`), subidos **a la hora programada (02:30 UTC)**, más una pareja por cada respaldo bajo demanda que tú hayas lanzado, y un segmento de **los últimos 15 minutos**. **Cualquier otro objeto es una alerta**: quien tenga la VM puede subir copias falsas (no anotes ninguna hasta aclararlo). **Anota en tu hoja el nombre completo de la copia del clúster** de cada día: al restaurar se elige **por ese nombre**, nunca «la más reciente». Si falta: en la VM, `sudo tail -20 /var/log/babelhub-respaldo.log` y `sudo docker logs --tail 50 babelhub-inventario-postgres-1`; respaldo bajo demanda: `ssh babelhub-inventario sudo docker exec babelhub-inventario-postgres-1 /opt/babelhub/respaldar.sh --bajo-demanda`.
5. **Cada semana, revisa el uso de R2** (panel de R2, o `rclone size lector:respaldos-diarios` y lo mismo con los otros tres) y anótalo. La primera semana compáralo con la medición local; **si la suma pasa de unos 7 GB, avisa** antes de que se acabe el cupo.

**Antes de operar con clientes o datos reales** hace falta VM-AUX o un vigilante equivalente fuera de las dos VMs.

## 14b. Carga inicial del catálogo y del inventario (antes de cobrar)

La tienda necesita su catálogo cargado antes de cobrar (Culqi exigía **al menos cinco productos con foto, descripción y precio visibles**; si Mercado Pago revisa el sitio antes de activar las credenciales de producción, está **a confirmar**). El repositorio trae las obras listas (`tools/carga-inicial/catalogo.csv`, selección en `docs/07-proceso-de-desarrollo/09-seleccion-del-catalogo-inicial.md`, spec `transversal-carga-inicial`). La carga son **dos órdenes del propio servicio** (como `migrar`): no abren puertos ni son una pantalla, usan las mismas reglas y la misma auditoría que la administración y son **repetibles** (repetirlas no duplica nada).

**Antes de empezar.**
- Las dos VMs ya están desplegadas (§11 y §13) y **migradas**, y su `/health/ready` responde.
- Las órdenes componen el servicio completo y **leen la misma configuración** que él (`ecommerce.env`, `inventario.env`): el almacén de objetos, la base, las claves. No necesitan variables nuevas, pero sí todas las que el servicio ya exige (incluida `BABELHUB__Pagos__Pasarela`: en la orden la pasarela es siempre la nula y no llama a nadie). Si el servicio no arranca por falta de una variable, la orden termina **nombrándola** (nunca su valor) antes de escribir nada.
- **Aviso sobre el ISBN.** El catálogo exige un ISBN con dígito de control y **no se puede cambiar después**. Para no inventar el de una edición real, cada edición lleva un identificador provisional del rango `979-0` (que no se asigna a libros). La tienda lo muestra como ISBN. Si conoces el ISBN real de una edición, escríbelo en la columna `isbn_impreso` de `catalogo.csv` **antes** de cargar.
- **Ediciones digitales.** El catálogo versionado no trae ninguna (DD-208): la tienda queda por ahora sin digitales.

**1. Las portadas (solo viajan a VM-VENTAS y de ahí al almacén de objetos; nunca al repositorio).** Las imágenes están en tu equipo (`D:TrabajoBHPortadas`). Cada una pesa menos de 2 MB (el tope del catálogo, CAT-16) y se verifica por su contenido al subirla. Cópialas a una carpeta **temporal** de VM-VENTAS (con la configuración SSH de §7.4):

```bash
# [Tu equipo, en WSL] (D:\ se ve como /mnt/d)
scp -r /mnt/d/Trabajo/BHPortadas babelhub-ventas:/tmp/portadas
```

**2. El catálogo en VM-VENTAS.**

```bash
# [VM-VENTAS] carpeta de salida del plan de inventario (fuera del repositorio), legible por el usuario del contenedor
sudo install -d -o 1654 -g 1654 /var/lib/babelhub/carga
sudo chmod -R a+rX /tmp/portadas
cd /opt/babelhub
sudo env BABELHUB_SECRETOS=/etc/babelhub/secretos IP_PRIVADA=10.0.0.10 IP_INVENTARIO=10.0.0.20 IMAGEN_ECOMMERCE=<digest-de-la-imagen> \
  docker compose --project-directory infra -f infra/docker-compose.ventas.yml run --rm --no-deps \
    -v /opt/babelhub/tools/carga-inicial:/carga:ro -v /tmp/portadas:/portadas:ro -v /var/lib/babelhub/carga:/salida \
    ecommerce cargar-catalogo --archivo /carga/catalogo.csv --portadas /portadas --plan /salida/plan-de-inventario.json
```

**Qué debes ver:** una línea por obra no cargada con su número de fila y el campo, y los totales (`cargadas`, `ya cargadas`, `rechazadas`); el código de salida (`echo $?`) es `0` (todo cargado o ya cargado), `2` (alguna fila rechazada o sin cargar: léela, corrige el archivo o el almacén y **repite la orden**) o `1` (error: configuración o archivo inválido). Se crea `/var/lib/babelhub/carga/plan-de-inventario.json` (sin datos personales). **Repetirla** debe dar «40 ya cargadas». Las portadas y los archivos de muestra quedan **solo en el almacén de objetos**; borra la copia temporal: `rm -rf /tmp/portadas`.

**3. El plan viaja a VM-INVENTARIO** (es un archivo pequeño de identificadores y cantidades):

```bash
# [Tu equipo]
scp babelhub-ventas:/var/lib/babelhub/carga/plan-de-inventario.json /tmp/plan-de-inventario.json
scp /tmp/plan-de-inventario.json babelhub-inventario:/tmp/plan-de-inventario.json
```

**4. Las sucursales, las rutas y el stock en VM-INVENTARIO.**

Los tres `<digest>` son los mismos con los que desplegaste (Compose los exige aunque la orden use solo uno).

```bash
# [VM-INVENTARIO]
sudo install -d -o 1654 -g 1654 /var/lib/babelhub/carga && sudo mv /tmp/plan-de-inventario.json /var/lib/babelhub/carga/
cd /opt/babelhub
sudo env BABELHUB_SECRETOS=/etc/babelhub/secretos IP_PRIVADA=10.0.0.20 IP_VENTAS=10.0.0.10 IMAGEN_INVENTARIO=<digest> IMAGEN_ECOMMERCE=<digest> IMAGEN_POSTGRES=<digest> \
  docker compose --project-directory infra -f infra/docker-compose.inventario.yml run --rm --no-deps \
    -v /opt/babelhub/tools/carga-inicial:/carga:ro -v /var/lib/babelhub/carga:/salida:ro \
    inventario cargar-stock --plan /salida/plan-de-inventario.json --sucursales /carga/sucursales.csv --rutas /carga/rutas.csv --esperar
```

**Qué debes ver:** las 6 sucursales (la primera, Lima Centro, es la fuente de **recepción**), las 10 rutas, la edición de cada impresa registrada y el stock (en las 35 primeras obras, Lima y dos sucursales más; en las añadidas en `v0.1.5`, Lima y una: unas 400 operaciones en una carga desde cero). El Inventario limita los ajustes del personal a **60 por hora** (SEG-30) y la orden **no lo rodea**: con `--esperar` espera la siguiente ventana (hasta 2 horas) y continúa, así que **la orden puede tardar más de una hora**; sin `--esperar` se detiene al llegar a 60, escribe a partir de cuándo puede continuar y sale con código `2`: repítela pasado ese plazo. Repetir la orden nunca duplica ni toca una sucursal que ya tiene movimientos de esa edición (código `0` y «ya cargada»). Si se corta una conexión, **vuelve a ejecutarla**.

**Aviso sobre las ráfagas.** Los límites de uso por origen del servicio responden **429** (demasiadas solicitudes) o **503** (el almacén o la base no dan abasto) si lanzas muchas solicitudes seguidas, por ejemplo al comprobar la tienda con un script o al recargar el catálogo sin parar justo después de la carga. No es un fallo de la carga: espera uno o dos minutos y repite. Las órdenes de carga trabajan en serie para no provocarlo.

**5. Comprobar.** En la tienda, `/catalogo` debe mostrar las 184 obras con portada y precio, y la ficha de cualquiera, su descripción y su disponibilidad por sucursal (Lima, Arequipa, Trujillo, Cusco, Piura y Ayacucho según el stock cargado).

**Cómo deshacerlo.** La carga solo agrega. Para quitar una obra usa la baja de la administración del catálogo (la obra deja de mostrarse y conserva sus datos); el ISBN dado de baja sigue reservado. Una carga que no te convence se corrige editando `catalogo.csv` **antes** de repetirla: una fila ya cargada no se modifica.

## 15. Después del despliegue

### 15.1 Mercado Pago (B05)

Mercado Pago reemplaza a Culqi desde el 2026-12-01. La integración va en **dos fases**: primero la tienda pública **sin cobrar** (`Staging`, sin pasarela) y, cuando el adaptador de Mercado Pago pase sus pruebas y tengas sus credenciales de producción, **se activa el cobro real**. Si Mercado Pago revisa el sitio antes de activar las credenciales de producción, o qué exige esa revisión, está **a confirmar** (la documentación leída solo menciona SSL, webhooks, reportes de conciliación y una medición de calidad).

#### Fase 1: la tienda pública sin cobrar (entorno `Staging`, sin pasarela)

> ⚠️ **La tienda en `Staging` es pública**: el registro de cuentas y el Libro de Reclamaciones aceptan datos reales de cualquiera. Los respaldos (§9b, §11.1) deben estar activos y comprobados, y **todavía no hay una restauración probada en la VM**. Usa solo datos de prueba y decide si mientras tanto limitas quién puede entrar (por ejemplo, con una regla de Cloudflare que solo deje pasar a quien revise la tienda y a ti).

Es lo que despliega esta guía por defecto (`BABELHUB__Pagos__Pasarela="ninguna"`, DD-110: una pasarela suele rechazar una web con una pasarela falsa; con Mercado Pago, a confirmar). En `Staging` la tienda está en Internet con SSL y **no cobra nada porque no hay pasarela**: el catálogo, el carrito y el checkout (revisión de libros, entrega, contacto y totales) funcionan, y el paso de pago solo dice «El pago en línea estará disponible pronto», con la vuelta al carrito y al catálogo. No hay formulario, campo de identificador ni botón de pagar, el servidor rechaza cualquier cobro (también hecho a mano) y no aparece ningún aviso de pagos ni de envíos simulados. Los requisitos que revisaba Culqi (con Mercado Pago, a confirmar) y dónde se cumple cada uno:

| Requisito (lo revisaba Culqi; con Mercado Pago, a confirmar) | Dónde está en BabelHub | Qué debes hacer tú |
| :--- | :--- | :--- |
| **Contacto visible** (teléfono, correo, dirección) | Los muestra la tienda desde `BABELHUB__Contacto__Telefono`, `…__Correo` y `…__Direccion` (otro carril de trabajo implementa su lectura y su lugar en el pie y en la página de contacto) | Completar esas tres variables en `ecommerce.env` y `ecommerce-gestion.env` (§10.2). **Son datos personales: no van al repositorio.** |
| **Términos y condiciones** | `/legal/terminos` (enlace en el pie) | Revisar el texto con la persona responsable (hoy es de trabajo). |
| **Política de cambios y devoluciones** | `/legal/cambios-y-devoluciones` («Cambios y devoluciones», enlace en el pie; `/legal/reembolso` redirige) y el flujo de devoluciones | Nada más: el texto definitivo se publicó el 2026-11-26 (versión de los textos en `identidad.versiones_de_textos`). |
| **Libro de Reclamaciones** | `/reclamaciones` (enlace en el pie) | Nada: ya funciona. |
| **Al menos 5 productos con foto, descripción y precio** | El catálogo público | Cargarlos desde la administración del catálogo. **En `Staging` solo van obras y archivos digitales de MUESTRA, sin valor comercial** (así, si después activas el simulador para las pruebas con personas, nada de valor se entrega), **y los pedidos de `Staging` no se atienden**. Los carga el administrador que creas con `crear-administrador` (§0, fila 1 bis). |
| **Carrito o botón «Comprar»** | Ficha de cada obra («Agregar impreso al carrito» y «Comprar digital») → `/carrito` → `/checkout` | **Desplegar una versión posterior a `v0.1.1`**: en `v0.1.1` la ficha no tiene ningún botón y el carrito no se puede llenar desde la web. Con las imágenes nuevas, comprueba la ficha de una obra con stock (`curl -s https://babel-hub.shop/catalogo/obras/<id> \| grep -c 'action="/carrito/lineas"'` da `1`) y recorre con la cuenta de prueba: ficha → carrito → checkout → paso de pago (que dice que el pago en línea estará disponible pronto). Una obra sin stock ni edición digital a la venta no ofrece comprar. |
| **Usuario y contraseña de prueba** para el revisor | El comando `cuenta-de-prueba` (abajo) | Ejecutarlo y pasarlos (si quien revisa la tienda los pide) por un canal seguro (no por el chat público ni el repositorio). |
| **SSL en todas las URLs** | Cloudflare: Universal SSL + Always Use HTTPS (§12.2); la aplicación redirige y envía HSTS | Verificar con los `curl` de §13.3 y recorrer la tienda en el navegador buscando avisos de «contenido no seguro» (no debe haber). |

**Crear el usuario y la contraseña de prueba** (crear y cambiar la contraseña solo existe en `Staging`; en `Production` el comando se niega, salvo `--retirar` y `--purgar`). **[VM-VENTAS]**, con el entorno del propio servicio y **una sola vez** (la contraseña se muestra una vez, por la consola, y no queda en ningún archivo ni registro; si la pierdes, vuelves a ejecutar el comando y se **cambia** la contraseña de esa misma cuenta):

```bash
cd /opt/babelhub
sudo env BABELHUB_SECRETOS=/etc/babelhub/secretos IP_PRIVADA=10.0.0.10 IP_INVENTARIO=10.0.0.20 \
  IMAGEN_ECOMMERCE=ghcr.io/<propietario>/babelhub-ecommerce@sha256:<64> \
  docker compose --project-directory infra -f infra/docker-compose.ventas.yml \
  run --rm --no-deps --no-TTY ecommerce cuenta-de-prueba
```

**Qué debes ver:** `cuenta-de-prueba: cuenta creada (correo verificado, textos vigentes aceptados).`, el correo (por defecto `revision@example.test`; con `--correo <dirección>` solo puedes elegir `persona-01@example.test` a `persona-20@example.test`; cualquier otro correo se niega sin tocar nada) y la **contraseña**. **Anótala ahora** en tu gestor de contraseñas. La cuenta nace con el correo **verificado** y con los textos legales aceptados, de modo que puede ingresar y comprar sin recibir ningún correo. El comando también crea, si faltaba, la **primera clave de firma** de las credenciales (sin ella nadie podría ingresar) y deja todo registrado en la auditoría. **Si era la primera vez**, espera **un minuto** antes de ingresar: el servicio ya encendido tarda eso en ver la clave nueva y, mientras tanto, responde «no podemos mostrar esto ahora».

**Si falla**, el mensaje dice qué falta: «solo existe en Staging» (el archivo de secretos dice `Production`), «Faltan los textos legales vigentes» (la migración de VM-INVENTARIO no sembró los textos: revisa `BABELHUB__Migrador__Ecommerce__VersionDeTextos` en `migrador.env` y vuelve a ejecutar `desplegar.sh inventario`) o una variable del servicio sin completar.

**Qué ve el revisor en el paso de pago (`ninguna`):** «El pago en línea estará disponible pronto», que no se le cobró nada ni se creó ningún pedido, «Volver al carrito» y «Seguir mirando el catálogo». Los libros impresos que el checkout separó al pasar al pago se liberan al volver al carrito (o solos, a los 15 minutos). Si alguien revisa la tienda, dile que todavía no cobra y que la pasarela se activa más adelante.

##### Alternar la pasarela en `Staging` (`ninguna` ↔ `simulador`)

El simulador **se conserva** para las pruebas con personas: recorren la compra completa sin que se cobre nada. Cambiar de modo es **una línea en dos archivos** (el entorno sigue siendo `Staging` y no lleva llave), y **los dos deben decir lo mismo**: la tienda y la gestión corren en VMs distintas y cada `desplegar.sh` solo ve su archivo.

| Archivo | VM | Línea |
| :--- | :--- | :--- |
| `ecommerce.env` | VM-VENTAS | `BABELHUB__Pagos__Pasarela="ninguna"` o `"simulador"` |
| `ecommerce-gestion.env` | VM-INVENTARIO | la misma |

1. **[Tu equipo]** Cambia la línea en `~/babelhub-secretos/ventas/ecommerce.env` y en `~/babelhub-secretos/inventario/ecommerce-gestion.env` (no vuelvas a generar los secretos: rotarías todos) y copia cada archivo a su VM como en §10.3. Si prefieres editarlo en la VM, el archivo está en `/etc/babelhub/secretos/`.
2. Vuelve a ejecutar `desplegar.sh ventas` (VM-VENTAS) y `desplegar.sh inventario` (VM-INVENTARIO) con las mismas variables y opciones de §11 y §13.1: Compose recrea el servicio que cambió.
3. Comprueba desde tu equipo: `curl -s https://babel-hub.shop/ | grep -c "data-bh-pagos-simulados"` da `0` con `ninguna` y `1` con `simulador`.

**Con `simulador`** la tienda dice «Pagos simulados: no se realiza ningún cobro» en el pie de toda página, en el checkout y en el pago. La pantalla de pago pide un «identificador del medio de pago»: `tok_aprobado` aprueba; `tok_tarjeta_rechazada`, `tok_yape_rechazado` y `tok_fondos_insuficientes` rechazan con su motivo. Úsalo solo con las personas de la prueba y **vuelve a `ninguna`** antes de que alguien externo revise la tienda.

**Antes de pasar de `simulador` a `ninguna`** resuelve lo que quede a medias y purga lo de prueba (`cuenta-de-prueba --purgar`): con `ninguna` nadie consulta a ninguna pasarela, así que un pago pendiente de confirmación vence solo; una compra ya aprobada sin completar se sigue completando (puede nacer un pedido y su envío); un reembolso pendiente no puede concluir, queda pendiente en la administración y **difiere la cancelación de esa cuenta**; y los pedidos creados con el simulador siguen en la base y en las pantallas. Cada `desplegar.sh` solo ve su archivo: comprueba que **las dos VMs** digan `ninguna` antes de cobrar con Mercado Pago. Mientras el simulador esté activo en una tienda publicada, cualquier cuenta registrada puede «comprar» con el identificador público: limita quién entra (por ejemplo, con una regla de Cloudflare).

**El correo de verificación** (para quien se registre solo, como cualquier cliente): el E-commerce ya trae un **transporte SMTP real** (`TransporteDeCorreoSmtp`, con STARTTLS obligatorio). Funciona cuando completas `BABELHUB__Correo__Smtp__Servidor`, `…__Puerto` (587 por defecto), `…__Cuenta`, `…__Credencial` y `…__Remitente` (§10.2: Gmail con contraseña de aplicación). Sin esos datos el servicio **no arranca** en `Staging` ni en `Production` (SMTP es obligatorio), así que el envío real queda configurado de todos modos; lo que no se ha probado de verdad es el envío contra Gmail (queda como pendiente de tu cuenta). Cuotas: Gmail limita unos 500 correos al día, y la cola de BabelHub aplica su propio tope por cuenta y hora. La cuenta de revisión **no depende de ese correo**; las demás personas sí.

#### El primer administrador, varias cuentas de prueba y la purga

Todos son comandos de consola de la imagen del E-commerce, con el mismo `docker compose … run --rm --no-deps --no-TTY ecommerce <comando>` de arriba (en **[VM-VENTAS]**). Cada contraseña se muestra **una sola vez** y no queda en ningún archivo ni registro (cópiala al momento a tu gestor de contraseñas; el comando no lleva la contraseña, así que el historial del shell no la guarda, pero sí el correo, y `sudo` anota además la línea completa en el registro de autenticación de la VM). Si cortas el comando a medias y queda un contenedor, quítalo con `docker rm -f <nombre>` y repite.

| Qué | Comando | Dónde vale |
| :--- | :--- | :--- |
| **El primer administrador central** (sin él nadie entra a `gestion.babel-hub.shop` ni carga el catálogo) | `crear-administrador --correo <tu correo> [--nombre "Tu nombre"]` | `Staging` y `Production` |
| Varias cuentas de cliente **para las pruebas con personas** (de 1 a 20) | `cuenta-de-prueba --cantidad 5` → `persona-01@example.test` … `persona-05@example.test`, cada una con su contraseña | solo `Staging` |
| Retirar una cuenta, o **todas** las de prueba | `cuenta-de-prueba --retirar --correo <dirección>` o `cuenta-de-prueba --retirar --todas` | `Staging` y `Production` |
| **Purgar lo de prueba** al pasar a `Production` con la misma base | `cuenta-de-prueba --purgar` | `Staging` y `Production` |
| **Recuperar el segundo factor de la única administración** (perdió el teléfono y los códigos de respaldo; desde `v0.1.3`, ver abajo) | `restablecer-segundo-factor --correo <tu correo>` | `Staging` y `Production` |

**Primer administrador.** Muestra una **contraseña temporal de 24 horas**. En el primer ingreso (`https://gestion.babel-hub.shop`, detrás de Cloudflare Access) **cambias la contraseña y configuras el segundo factor (TOTP)** con tu app de autenticación: sin eso no recibes credencial. Solo crea **el primero**: si ya hay un administrador central, se niega (los demás los da de alta la administración); repetirlo con el mismo correo no duplica nada y, solo si aún no ingresaste, genera otra contraseña temporal (siempre que sea el único administrador). Si algún día no queda **ningún** administrador activo, el mismo comando, con un correo que **no** tenga ya una cuenta, crea uno nuevo; si queda uno y solo perdió su segundo factor, no uses este comando: está «Si la única administración perdió su segundo factor», abajo. Tu correo va solo en el comando: no está en el repositorio. **Revísalo dos veces antes de ejecutar:** la cuenta nace con el correo verificado sin enviarle nada y ahí llegarán los avisos de seguridad de la administración. Con la gestión puedes cargar el catálogo (**en `Staging`, solo obras y archivos de muestra**).

**Si la única administración perdió su segundo factor** (el teléfono y los códigos de respaldo), desde `v0.1.3` **no se tocan los datos a mano**. Ten a la persona titular **lista para ingresar** en ese momento, con su contraseña y su aplicación de autenticación: hasta que configure el factor nuevo, quien conozca la contraseña podría configurarlo en su lugar. En **[VM-VENTAS]**, con el mismo `docker compose … run --rm --no-deps --no-TTY ecommerce` de arriba y las imágenes de `v0.1.3`:

```bash
cd /opt/babelhub
sudo env BABELHUB_SECRETOS=/etc/babelhub/secretos IP_PRIVADA=10.0.0.10 IP_INVENTARIO=10.0.0.20 \
  IMAGEN_ECOMMERCE=ghcr.io/<propietario>/babelhub-ecommerce@sha256:<64> \
  docker compose --project-directory infra -f infra/docker-compose.ventas.yml \
  run --rm --no-deps --no-TTY ecommerce restablecer-segundo-factor --correo <tu correo>
```

**Qué debes ver:** «se restableció el segundo factor y se cerraron las sesiones de la cuenta. La contraseña no cambió», si el aviso por correo salió, y que ingreses ahora. Ingresa en `https://gestion.babel-hub.shop`: te pedirá configurar el segundo factor (código QR); **guarda los 8 códigos de respaldo** en tu gestor de contraseñas. Si crees que alguien conoce tu contraseña, cámbiala después. La orden deja una entrada en la auditoría (actor «sistema») y avisa al correo de la cuenta. **Si se niega**, no cambió nada y dice por qué: hay **otra administración que puede ingresar** (ella lo restablece desde la gestión, *Usuarios y roles*; una dada de alta hace menos de 24 horas cuenta aunque nadie tenga su contraseña temporal), la cuenta **no tiene un segundo factor activado** (ingresa con tu contraseña y configúralo), el correo no es el de una administración activa, o el entorno no es `Staging` ni `Production` en modo normal. «No se completó o no se pudo confirmar»: revisa que la base responda y repítela. **La orden no recupera la contraseña.** Si además la tuya es **temporal y ya venció** y eres la única administración activa, después de restablecer el factor ejecuta `crear-administrador --correo <tu correo>`, que genera otra temporal; en cualquier otro caso (olvidaste la contraseña, o hay varias administraciones y ninguna tiene acceso) queda el procedimiento con acceso a la infraestructura de `identidad-seguridad` §6: pide ayuda antes de tocar la base.

**Cuentas para las pruebas con personas.** Reparte cada correo con **su** contraseña a una persona distinta **por un canal seguro** (mensajería cifrada o en persona; nunca por un chat público ni el repositorio) y anota quién tiene cuál en una hoja tuya fuera del repositorio. Repetir `--cantidad` **cambia** las contraseñas (y cierra las sesiones abiertas): sirve para reponer una perdida. Las cuentas entran verificadas y con los textos aceptados: no necesitan correo. Al terminar la ronda: `--retirar --todas`.

**Purga al pasar a `Production`** (la base es la misma): `cuenta-de-prueba --purgar` **cancela** cada cuenta de prueba con la **cancelación de cuenta** de Identidad, de modo que cada módulo desvincula o anonimiza lo suyo **por su contrato** (pedidos, pagos, devoluciones, carritos, biblioteca y reclamaciones), los avisos pendientes se cancelan y la baja de las reservas del Inventario la entrega el trabajo de bajas por su contrato REST. **No toca el catálogo ni a ningún usuario real** y no hace SQL sobre el esquema de otro módulo ni del otro servicio. **Límite honesto:** la cancelación **anonimiza, no borra**: los pedidos y pagos de prueba quedan como registros anónimos (la retención legal lo exige); si necesitas borrarlos de verdad, hace falta un contrato de purga en cada módulo (spec nueva). Cada cancelación queda en la auditoría (`CuentaCancelada`). Necesita el almacén de supresiones configurado (el que ya usa la cancelación de cuentas). **Pendiente tuyo:** la purga solo se probó con PostgreSQL real y un registro en memoria; el ensayo local no levanta el almacén de objetos, así que allí se niega con `RegistroDeSupresionesNoDisponibleException` sin tocar nada. Pruébala una vez en el despliegue, con el almacén de Oracle ya configurado, y antes de abrir al público. **Lo que la purga no hace** (decisión DD-89, ratificada el 2026-11-23): no distingue ni borra lo que **un usuario real** haya hecho en `Staging` con la pasarela simulada, y los pedidos no terminales de una cuenta de prueba quedan anonimizados y siguen su curso (sus reservas vencen por su plazo). Por eso **no abras `Staging` al público**: solo tú y las cuentas de prueba. **Hazla después de la revisión de Culqi y antes de abrir al público**, y repítela (no hace nada si ya no quedan cuentas de prueba).

#### Fase 2: integrar el cobro real (entorno `Production`)

> ⛔ **Antes de cobrar dinero real** debe cumplirse, como mínimo: respaldos activos y **una restauración probada** (T01, §15.4), un vigilante fuera de las dos VMs (§14), la revisión del almacén de respaldos provisional (§0 fila 5, B13) y la revisión legal pendiente (B09). Pasar a `Production` sin eso arriesga perder pedidos y pagos ya cobrados.

Cuando el adaptador de Mercado Pago pase sus pruebas y tengas las credenciales de producción de la aplicación:

1. **El adaptador de Mercado Pago está hecho y probado con dobles y, desde el 2026-12-03 y 2026-12-04, también contra la sandbox real y con el Brick real bajo la CSP obligatoria (hecho en el equipo de la persona, con credenciales de prueba); sigue sin comprobarse el aviso real (S8) ni Safari real.** La actualización a `v0.1.6` está en §15.8 y esta fase 2 (con `v0.1.7`), en §15.9. Culqi ya se retiró del código. La pantalla de pago monta el Card Payment Brick y el formulario propio de Yape, y los cobros con importe o moneda distintos pasan a «por conciliar». La spike del 2026-12-02 (`specs/ecommerce-pagos/guia-del-spike-mercadopago.md`, resultados en `docs/02-arquitectura-de-software/08-investigacion-pasarela-mercado-pago.md`, §9) probó tarjeta y Yape contra la sandbox desde un arnés desechable. **No pases a `Production` sin correr, sobre el código que vas a desplegar, las pruebas de integración contra la sandbox** (`MercadoPagoRealTests`, con `BABELHUB_MP_PUBLIC_KEY_TEST` y `BABELHUB_MP_ACCESS_TOKEN_TEST`, T65): comprueban la idempotencia, el reembolso y que la cuenta de prueba tenga el `nickname` esperado (la firma de avisos no, S8 sigue pendiente). La entrada de avisos solo existe si configuras el secreto de webhooks (`BABELHUB__Integraciones__mercadopago__Secreto`); sin él rige solo la consulta de cada minuto.
1 bis. **Purga lo de prueba antes de abrir al público (`cuenta-de-prueba --purgar`, y retira las cuentas con `--retirar --todas`)** (es una credencial que conoce un tercero y las dos fases comparten base): en **[VM-VENTAS]**, el mismo comando de la fase 1 con `--purgar` (`… ecommerce cuenta-de-prueba --purgar`, con el servicio levantado para que la baja llegue al Inventario) y, si prefieres solo desactivar, con `--retirar --todas`. Se permiten en `Staging` y en `Production`, solo actúan sobre las cuentas de prueba (21 correos reservados y su nombre fijo) y lo dejan en la auditoría; repetirlos no cambia nada. Si alguien externo sigue revisando la tienda, **no la retires**. Además, antes de operar con clientes decide qué hacer con lo que se «compró» en `Staging` (pedidos, reservas y accesos digitales simulados: el simulador entrega lo que «cobra»).
1 ter. **Lista de verificación de la puesta en producción (PAG-63, AC-PAG-55).** Antes de cobrar con la pasarela real comprueba que los textos legales vigentes **nombran a Mercado Pago** y los datos que se le envían (documento, celular de Yape, lo que recoge su SDK en el navegador y la transferencia internacional; `docs/05-seguridad/04-privacidad-y-datos-personales.md`), en una **versión nueva** que publicas tú y que las cuentas aceptan de nuevo (el texto de `prototype/ui-v2/tienda/legal.html` ya la nombra; el cuerpo real está en `Web/Textos/`, con la revisión legal pendiente: §15.8, etapa B, «Publicar los textos legales con Mercado Pago»). Del lado de Mercado Pago, lo que su documentación pide para producción (**a confirmar en el panel**, no verificado aquí): activar las credenciales de producción de la aplicación, SSL, reportes de conciliación y la medición de calidad de la integración; si la cuenta personal sin RUC puede vender de forma habitual y las obligaciones tributarias también están **a confirmar** (consulta los términos vigentes y a un contador).
1 quater. **Riesgo aceptado del envío simulado (D36 de `ecommerce-pagos`, 2026-12-04).** La tienda ya no avisa que los envíos son simulados y el operador sigue siendo el simulador: con la pasarela real, el **primer cobro en `Production`** puede ser por un envío a domicilio que no se despacha (Ley N.° 29571). Antes de ese primer cobro, restaura el aviso (PAG-42), da de alta un operador real o deja constancia firmada de que el riesgo sigue aceptado (`progress/hallazgos.md`).
2. **Pasar de `Staging` a `Production`** son **cinco líneas** en `ecommerce.env` (VM-VENTAS) y las mismas en `ecommerce-gestion.env` (VM-INVENTARIO), en **tu equipo** (carpeta `~/babelhub-secretos`) y copiadas a cada VM como en §10.3:

   ```
   ASPNETCORE_ENVIRONMENT="Production"
   BABELHUB__Pagos__Pasarela="mercadopago"
   BABELHUB__Pagos__Ambiente="produccion"
   BABELHUB__Pagos__LlavePublica="…"                # la Public Key de producción
   BABELHUB__Pagos__LlavePrivada="…"                # el Access Token de producción: solo en estos dos archivos
   ```

   (Con `scripts/generar-secretos.sh --entorno production` en una carpeta nueva obtendrás los mismos archivos con esas claves ya puestas, pero **no** vuelvas a generar todo: rotarías todos los secretos. Con `--entorno production` el generador deja `CAMBIAR` en `LlavePublica` y `LlavePrivada` (y el ambiente `produccion`) para que los completes tú; `desplegar.sh` con `Production` exige `Pasarela=mercadopago`, `LlavePublica`, `LlavePrivada` y `Ambiente=produccion`, y con `Staging` solo admite `ninguna` o `simulador`, sin credenciales ni `Ambiente`.)
3. Vuelve a ejecutar `scripts/desplegar.sh ventas` y `scripts/desplegar.sh inventario` (con las mismas variables y opciones de §13.1, incluido `--sin evolution-api` mientras no haya WhatsApp, y de §11). `desplegar.sh` **se niega** si el entorno, la pasarela y el ambiente no son coherentes; y la aplicación se niega a arrancar si, aun así, algo no cuadra (falta una variable o el ambiente declarado no corresponde al entorno), y antes de cobrar comprueba la cuenta de las credenciales: si no es del ambiente declarado, cierra el cobro sin llamar a Orders; si no puede leerla, con `pruebas` no cobra y con `produccion` cobra y lo anota en el registro técnico (decisión de la persona, 2026-12-03). Con `Production` no aparece el aviso «Pagos simulados».
4. **No registres todavía webhooks en el panel de Mercado Pago** (se activan después, en un despliegue aparte: §15.9, «Activar avisos»; exigen una URL pública HTTPS y la clave secreta del panel). Sin `BABELHUB__Integraciones__mercadopago__Secreto` la entrada `…/integraciones/pasarela/avisos` queda deshabilitada y el estado de un pago pendiente lo confirma la consulta de cada minuto por `external_reference` (PAG-60). Contrasta a mano los reembolsos y cobros dudosos, y los cobros «por conciliar» (PAG-67), con el panel (`docs/05-seguridad/07-operacion-segura.md` §3.2.1).
5. Las credenciales **de prueba** de Mercado Pago no valen en la VM: el ambiente `pruebas` solo se admite en `Development` y `Test` (se usan en la spike y en las pruebas de integración, en tu equipo). **No se distinguen por prefijo** (las de prueba de Perú también empiezan con `APP_USR-`): por eso el ambiente se declara. **Nunca** pegues una credencial en el chat ni en el repositorio; si se expone, renuévala en el panel.

**Para volver atrás** (por ejemplo, si algo falla en `Production`): vuelve a poner las líneas de `Staging` (`ASPNETCORE_ENVIRONMENT="Staging"`, `BABELHUB__Pagos__Pasarela="ninguna"` y **borra** las líneas del ambiente y de las dos credenciales) y repite `desplegar.sh`. **Antes**, concilia en el panel de Mercado Pago los pagos pendientes, los cobros por conciliar y los reembolsos: sin pasarela nadie vuelve a consultarlos.

### 15.2 LLM del asistente (B06)

Tienes una API key de Anthropic. El asistente (ECO-12) llega en la v0.1.8 y arranca **sin proveedor**: con el adaptador nulo (el de defecto) el panel dice «no disponible» y la tienda vende igual. Las variables (D11 de `specs/asistente-compra-ia/decisions.md`; detalle en `docs/05-seguridad/07-operacion-segura.md` §3.2) van **solo** en `ventas/ecommerce.env` de VM-VENTAS, nunca en `ecommerce-gestion.env` ni en otra VM (la réplica de gestión queda siempre con el nulo):

```
BABELHUB__Asistente__Adaptador="Claude"                   # por defecto Nulo; Simulado solo en Development y Test
BABELHUB__Asistente__TransferenciaAutorizada="true"       # la compuerta de D12: sin ella Claude no arranca
BABELHUB__Asistente__Credencial__Llave="…"                # la API key: solo en este archivo, con permisos 600
```

**No escribas ninguna de las tres hasta pasar la compuerta de D12** (B06): la base legal de la transferencia fuera del país firmada, la nueva política de privacidad publicada (con el proveedor, su país, la finalidad, los datos, la retención y si entrena o no, verificados con fecha), los precios de D08 contrastados con la página oficial de Anthropic y la llave creada en un **espacio de trabajo propio con su límite de gasto mensual** (Anthropic Console). Si falta algo con `Claude`, el E-commerce no arranca y `sudo docker logs --tail 50 babelhub-ventas-ecommerce-1` nombra la variable (nunca su valor). Para aplicarlas, vuelve a ejecutar `scripts/desplegar.sh ventas` como en §13.1. La llave se rota si hay sospecha (Anthropic Console → API keys → revocar y crear). El tope de US$ 2 al día lo lleva la tienda; el límite mensual de la consola es el respaldo.

**Apagado de emergencia** (abuso, gasto inesperado o sospecha sobre la llave): pon `BABELHUB__Asistente__Activo="false"` en `ventas/ecommerce.env`, cópialo a VM-VENTAS como en §10.3 y vuelve a ejecutar `scripts/desplegar.sh ventas` con las mismas variables y opciones de §13.1 (Compose recrea solo el E-commerce de la tienda; VM-INVENTARIO no se toca). Si sospechas de la llave, además revócala en la consola y borra su línea. Comprueba con una cuenta de cliente que el panel dice «no disponible». Para volver a encenderlo, quita la línea (o pon `"true"`) y repite. Procedimiento completo en `docs/05-seguridad/07-operacion-segura.md` §6.2.

### 15.3 WhatsApp (B07)

Necesitas un **número dedicado y descartable** (no el personal): Evolution API no es un canal oficial y WhatsApp puede bloquearlo. El código ya está desplegado; falta encender Evolution, vincular el número e importar el flujo.

**Antes de enviar un aviso real:**

- [ ] **Política de privacidad.** La publicada no nombra a WhatsApp (Meta) entre los proveedores ni en la transferencia internacional (Ley N.° 29733), y su apartado 5 dice que los avisos por WhatsApp llevan «importe y un enlace», que las plantillas no llevan. **No se activan avisos reales en `Production` hasta que la nueva versión (una sola para la `v0.1.8`, decidida por la persona responsable) esté publicada y aceptada.**
- [ ] **Contactos de sucursal** (Administración → Sucursales, campo opcional): deja vacío o pon solo números de personas que aceptaron recibir avisos; un número de relleno escribiría a un desconocido.
- [ ] **Consentimiento de clientes:** ya existe (Mi cuenta → «Avisos por WhatsApp», y la casilla del checkout). Sin él no se envía nada.

**Secretos** (solo nombres; `generar-secretos.sh` ya los genera y `desplegar.sh` los exige, no hay nada que escribir a mano):

| Archivo | Claves |
| :--- | :--- |
| `ecommerce.env`, `ecommerce-gestion.env` | `BABELHUB__Notificaciones__Envio` (`n8n`), `BABELHUB__Notificaciones__N8n__Webhook`, `BABELHUB__Notificaciones__N8n__ClaveSaliente`, `BABELHUB__Notificaciones__ClaveDeHuellaDeNumero`, `BABELHUB__Integraciones__n8n__Secreto` |
| `n8n.env` | `N8N_ENCRYPTION_KEY`, `BABELHUB_FIRMA_DE_AVISOS`, `BABELHUB_FIRMA_DE_ESTADOS`, `ECOMMERCE_URL`, `EVOLUTION_URL`, `EVOLUTION_INSTANCIA` |
| `evolution.env` | `AUTHENTICATION_API_KEY`, `DATABASE_CONNECTION_URI`, `SERVER_URL`, `DATABASE_PROVIDER`, `CACHE_REDIS_ENABLED`, `CACHE_REDIS_URI`, `CACHE_LOCAL_ENABLED` |

**Recursos de VM-VENTAS** (1 OCPU, 6 GB): Evolution suma un tope de 600 MB; los topes de todos los contenedores quedan en unos 2,2 GB. Medido en un equipo amd64 con los mismos topes, en reposo y sin número vinculado: Evolution 295 MB de 600 y n8n 441 MB de 600 (n8n tiene poco margen: mira `sudo docker stats --no-stream` tras activarlo). Las dos imágenes tienen variante ARM64; **no se han medido en ARM ni con un número vinculado**.

**Pasos** (detalle en `infra/n8n/README.md`):

1. Crea la base técnica de Evolution **una vez** en VM-INVENTARIO, **sin escribir la contraseña en la línea de órdenes** (quedaría en el historial y en el registro de `sudo`): abre `sudo docker exec -it babelhub-inventario-postgres-1 psql -U postgres` y escribe, una por una: `CREATE ROLE evolution LOGIN;`, `\password evolution` (pega la contraseña de `DATABASE_CONNECTION_URI` de `ventas/evolution.env` cuando la pida), `CREATE DATABASE evolution OWNER evolution;`, `REVOKE CONNECT ON DATABASE evolution FROM PUBLIC;`, `GRANT CONNECT ON DATABASE evolution TO evolution;` y `\q`. Entra por el socket local del contenedor, que no usa la red; Evolution, desde VM-VENTAS, llega por TLS verificado con la CA de `tls-ca.pem`.
2. Despliega VM-VENTAS **sin** `--sin evolution-api`, y **no vuelvas a usar esa opción** en las actualizaciones siguientes (las secciones de versiones anteriores la nombran).
3. Por túnel SSH (`ssh -L 8081:127.0.0.1:8081 babelhub-ventas`) abre <http://localhost:8081/manager>, entra con la llave global de `evolution.env`, **crea la instancia `babelhub`** (el nombre de `EVOLUTION_INSTANCIA`; sin instancia todo envío falla) y escanea el QR con el número dedicado. Antes de escanear, en ese WhatsApp pon los **mensajes temporales en 7 días** (Ajustes → Privacidad → duración predeterminada de los mensajes): el teléfono del número conserva los chats enviados, con los números de los clientes. Evolution envía desde un dispositivo vinculado y **no está comprobado** que sus mensajes hereden ese plazo: mira en la prueba de humo si el mensaje llega como temporal y, si no, borra esos chats cada 7 días.
4. Importa y activa `infra/n8n/flujo-de-avisos.json` y crea la credencial `Evolution API (apikey)` (`infra/n8n/README.md`, paso 2).
5. **Obligatorio antes de activar avisos en producción:** la prueba de humo de `infra/n8n/README.md` («Importar y probar», pasos 3 a 5; el paso 3 es `infra/n8n/probar-aviso.sh` con tu número de prueba).

Mientras el flujo no esté activo, los avisos reintentan y terminan `fallido` sin afectar compras; al activarlo solo salen los que aún sigan pendientes.

### 15.4 Spikes opcionales T01–T05 (`specs/transversal-plataforma/tasks.md`)

Son mediciones que cierran decisiones de la spec. Ninguna bloquea el despliegue, pero **T01 es la única prueba de que tus respaldos sirven** (y la prueba de la cuenta de R2, §9b.5, va antes de poner datos que importen). Registra cada resultado en `progress/ensayos/AAAA-MM-DD-<spike>.md` (fecha, qué hiciste, el número medido, la decisión) y avisa para actualizar `specs/transversal-plataforma/decisions.md`.

| Spike | Qué hacer (ejecutable) | Qué registrar |
| :--- | :--- | :--- |
| **T01** Restaurar una copia hecha en ARM | **Un solo comando**: `scripts/ensayo-de-restauracion.sh` baja con `respaldos-lector` la copia del clúster **cuyo nombre anotaste** (§14) y su archivo de cambios, comprueba la suma, descifra con tu clave (por la entrada estándar), restaura en un contenedor PostgreSQL desechable **sin red** (imagen publicada, `linux/arm64` en emulación, D12), comprueba la integridad, mide el RPO y el RTO, escribe la constancia y lo destruye todo. Paso a paso, en §15.4.1. | Duración total (RTO medido), RPO medido, contadores de las tablas clave, si arrancó sin errores en ARM emulado, y la decisión D12. |
| **T02** Almacén de Oracle | `bash scripts/almacen.sh comprobar --espacio <ns>`; sube dos veces la misma clave con la credencial `supresiones-registro` y comprueba que la segunda **falla** (no sobrescribe); confirma si la retención es por contenedor y **cuándo** ejecuta el ciclo de vida (los objetos de prueba vencen a los días que dice `contenedores.txt`). | Error exacto al repetir, si la retención es por contenedor o por prefijo (decide D23), fecha en que corrió el ciclo de vida. |
| **T03** Tamaño y cuota | En VM-INVENTARIO: `sudo docker exec babelhub-inventario-postgres-1 psql -U postgres -c "select pg_size_pretty(sum(pg_database_size(datname))) from pg_database"`; en R2, el tamaño de los cuatro contenedores (§14, paso 5), y en Oracle, *Object Storage → cuota* con libros y registro. Compara con `progress/ensayos/medicion-respaldos-comprimidos-2026-11-25.md`. | Tamaño de la base, tamaño por contenedor, cuotas gratuitas vigentes y la proyección contra ellas. |
| **T04** Memoria y CPU de VM-INVENTARIO | Con la VM bajo uso normal **y** un respaldo en curso (`respaldar.sh --bajo-demanda`): `free -m` (usa «available», sin caché), `sudo docker stats --no-stream`, `uptime`. Durante 15 minutos, cada minuto. | Memoria usada (sin caché recuperable), CPU, pico durante el respaldo; compara con el 70 % de RNF12 (~4,2 GB). |
| **T05** Volumen cifrado efímero | Una VM o distro de ensayo **aparte** con `swapon --show` vacío; crea un volumen LUKS (`cryptsetup`), restaura ahí, destrúyelo (`cryptsetup luksClose` y borra la llave) y comprueba que no quedan datos en `/tmp`, el historial de la shell ni los registros de Docker (`docker system prune -af --volumes`). | Qué quedó fuera del volumen (residual) y la constancia de destrucción. |

(T29 y T31, la restauración sobre una VM y el ensayo aislado completo, **aún no están hechos**: T01 se hace con `scripts/ensayo-de-restauracion.sh` (§15.4.1) y los demás spikes, a mano como arriba.)

#### 15.4.1 Ensayo de restauración (T01), paso a paso

**Para qué.** Hoy solo hay respaldos diarios cifrados con `age` en R2 y archivado de cambios (WAL); **nunca se restauró uno**. Hasta que este ensayo converja no hay respaldos probados (RNF24, PLA-10) y **no se debe aceptar dinero real** (guía §15.9, etapa B). El script solo **lee** de R2 y restaura en un contenedor desechable **sin red** en tu equipo: **no toca la base viva ni las VMs**. Lo que mide: que la copia y el archivo se descifran y restauran, que las bases quedan íntegras (`pg_amcheck`, conteo de filas de cada tabla, último pedido y último pago, huella del esquema), el **RPO** (objetivo ≤ 15 min con el archivo de cambios; ≤ 24 h solo con la copia) y el **RTO** (≤ 4 h).

**Lo que no cubre** (T29 y T31): volver a abrir los dos servicios sobre la base restaurada y su comprobación de salud, volver a correr el migrador, la copia de configuración (`-config-`) ni el tiempo de crear una VM nueva. El RTO real de un desastre es el medido **más** conseguir la clave, crear la VM y desplegar; anótalo como estimación aparte.

**Antes de empezar (una vez; lo único que te toca con claves)**

1. **Herramientas, en WSL** (donde ya tienes `~/babelhub-secretos`): `age --version`, `zstd --version`, `rclone version` y `tar --version` (debe decir GNU tar); si falta alguna, `sudo apt install age zstd rclone tar`. **Docker Desktop con la integración de WSL activada para tu distro** (*Settings → Resources → WSL integration*): sin ella, `docker` no existe dentro de WSL y el script se niega. La emulación ARM la trae Docker Desktop (si falla, ver «Si algo sale mal» más abajo).
2. **Credencial de lectura**: el archivo `~/.config/babelhub/r2-lector.env` de §14, con permisos 600 y solo las líneas `export RCLONE_CONFIG_LECTOR_…`. Es **el único** lugar donde el ensayo lee las credenciales de R2; si no lo tienes, créalo con la clave de `respaldos-lector` de §9b.3, sin pegarla en el chat.
3. **La clave privada de `age`**: es la copia fuera de línea (la memoria USB). **Entra por la entrada estándar** desde el dispositivo (`< /mnt/<unidad>/age-clave-privada.txt`; si WSL no ve la unidad, `sudo mount -t drvfs <letra>: /mnt/<unidad>`): no la copies al equipo, ni al repositorio, ni al chat. El script comprueba antes de tocar nada que corresponde al destinatario de la custodia.
4. **La custodia**: el script se niega (código 3) mientras `infra/respaldos/custodia.md` diga `pendiente` en «Destinatario público (age)». Si aún no la llenaste (§10.1, paso 2), no hace falta tocar el repositorio: `cp infra/respaldos/custodia.md ~/custodia-ensayo.md`, escribe en esa copia el destinatario (`age-keygen -y < /mnt/<unidad>/age-clave-privada.txt` lo imprime) y pásala con `--custodia`. Comprueba además que es el destinatario con que cifra la VM: `bash scripts/comprobar-custodia.sh --entorno ~/babelhub-secretos/inventario/postgres.env --destinatario <age1…>` (o con tu copia de custodia).
5. **Dónde trabaja** (`--trabajo`): lleva **datos personales en claro** (Ley N.° 29733) mientras dura el ensayo y se destruye al terminar. Ha de ser un volumen cifrado o memoria: o bien el disco con **BitLocker** (Windows → *Cifrado de dispositivo*; el disco virtual de WSL queda dentro) con una carpeta de WSL como `~/ensayo-t01`, o bien, **solo con `--motor local`**, `tmpfs` (RAM). Con el motor `docker` (el de esta guía) lo restaurado vive en el **almacenamiento de Docker** (el disco virtual de Docker Desktop), no en `--trabajo`: el cifrado (BitLocker) debe cubrir el disco que lo aloja, `tmpfs` no sirve y el script se niega si Docker apunta a un servidor remoto (`DOCKER_HOST` o un `docker context` que no sea el local). Se necesitan libres unos **10 GB** (el archivo de cambios descomprimido pesa hasta unos 4,6 GB por cada día de antigüedad de la copia). Declararlo con `--volumen-cifrado` es tu confirmación; **el volumen cifrado efímero propiamente dicho (T05) sigue pendiente**: acéptalo como riesgo del ensayo o ejecútalo en una distro dedicada.
6. **La imagen**: la misma publicada de PostgreSQL, **por digest** (el que imprimió el último lanzamiento: `postgres@sha256:…`); `export IMAGEN_POSTGRES=<ref>` y `docker pull <ref>` (si el paquete es privado, `docker login ghcr.io` como en §5.3).
7. **La copia**: el nombre completo que **anotaste** en la comprobación diaria (§14), `AAAA-MM-DD/HHMMSS-<suma>.tar.zst.age`, de un día **reciente** (el archivo de cambios solo dura 7 días; elige una de las últimas 24 h para medir el caso normal).
8. (Opcional, **antes de usar claves reales**) prueba el propio script contra un almacén simulado, sin claves ni R2: `dotnet test tests/integration/BabelHub.IntegrationTests --filter "FullyQualifiedName~EnsayoDeRestauracionTests"`.

**Ejecutar (tu propia terminal, dentro de `tmux`; en ARM emulado puede tardar)**

```bash
cd ~/BabelHub
tmux new -A -s ensayo
IMAGEN_POSTGRES=<postgres@sha256:…> bash scripts/ensayo-de-restauracion.sh \
  --trabajo ~/ensayo-t01 --volumen-cifrado --copia <AAAA-MM-DD/nombre anotado> \
  [--custodia ~/custodia-ensayo.md] < /mnt/<unidad>/age-clave-privada.txt
```

El script **se niega a correr** si detecta un agente o una integración continua (`CLAUDECODE`, `CI`…), si la clave no corresponde a la custodia, si la suma de la copia no es la de su nombre, o si la carpeta de trabajo ya existe con algo dentro. Corre seis fases y muestra cuánto tarda cada una: elegir la copia, descargar y comprobar la suma, descifrar y extraer, bajar y preparar el archivo de cambios, arrancar la recuperación y comprobar.

**Tres corridas** (la 1 es obligatoria; la 2 y la 3, recomendadas):

| # | Opciones | Qué prueba |
| :--- | :--- | :--- |
| 1 | las de arriba (`linux/arm64` por defecto, D12) | **T01 y PLA-10 con el archivo de cambios**: restaura la copia hecha en ARM en emulación y llega hasta el último segmento archivado (RPO ≤ 15 min). |
| 2 | `--sin-wal` | El **peor caso**: solo la copia diaria (RPO = su antigüedad, ≤ 24 h). |
| 3 | `--plataforma nativa` | La restauración en tu equipo x86 sin emulación: cuánto tarda de verdad y si la copia de ARM se lee en x86 (lo que decide D12). |

**Resultado esperado** (cada corrida debe decir `CONVERGE`, sin avisos):

- Descifra con la copia de la clave y la suma coincide; `PostgreSQL 17.x`; la copia pide el archivo desde un segmento y se preparan **todos los siguientes sin huecos** (código de `descifrar-wal.sh` 0); línea de tiempo nueva (2 si nunca se había restaurado).
- El clúster **arranca, recupera y sale de la recuperación**; el último segmento que PostgreSQL restauró es el último que preparó el script; `pg_amcheck` en `ok`.
- **RPO medido**: con el archivo, entre unos 5 y 10 minutos (el latido de `plataforma.latido` se archiva con un segmento cada 5 minutos como máximo, `archive_timeout=300`); **si pasa de 15 minutos, NO CONVERGE** (el archivo está atrasado o incompleto). Sin él, la antigüedad de la copia (hasta ~24 h).
- **RTO medido** ≤ 4 h (en x86 nativo, de minutos a una hora según el tamaño; en ARM emulado, bastante más: ese número es justamente lo que T01 debe registrar).
- Tablas clave (`ecommerce.pedidos.pedidos`, `…lineas_de_pedido`, `…anulaciones`, `…pagos.intenciones`, `…pagos.intentos`; `inventario.reservas.reservas`, `…fuentes.stock`, `…ajustes.ajustes`, `…traslados.traslados`) presentes, con el **último pedido y el último pago** de hace pocos minutos (con archivo) o del día de la copia (sin él), y pagos sin resolver coherentes con la tienda. Las migraciones de este proyecto son pasos repetibles que no dejan una tabla de historial: lo que sustituye a «migraciones aplicadas» es la **huella del esquema** (columnas y tipos de todas las tablas) y los esquemas presentes.

**Comparar con la base viva (opcional, solo lectura, en tus manos)**. Con la misma versión desplegada, la huella del esquema debe ser igual y los conteos casi iguales (difieren por lo escrito tras el último segmento archivado y por lo que la tienda borra sola). Desde tu equipo, sin copiar nada a la VM:

```bash
mkdir -p ~/vivas
for b in ecommerce inventario; do
  ssh babelhub-inventario "sudo docker exec -i -e PGOPTIONS='-c default_transaction_read_only=on' babelhub-inventario-postgres-1 psql -U postgres -X -q -At -F'|' -v ON_ERROR_STOP=1 -d $b -f -" \
    < infra/respaldos/ensayo-comprobaciones.sql > ~/vivas/$b.txt
done
```

y añade `--comparar ~/vivas` al comando del ensayo (o compara a ojo con la constancia). Esa consulta **solo lee** (el archivo no tiene escrituras y la sesión es de solo lectura); aun así es la base viva: hazla tú, a una hora tranquila.

**Qué se registra**

1. El script escribe en `progress/ensayos/local/` (excluida del repositorio) dos archivos: `…-T01-informe.md`, con el nombre de la copia y el conteo de **todas** las tablas (**no se versiona**), y `…-T01-constancia.md`, **solo contadores, instantes y estados** (sin sumas, identificadores ni correos: la prueba de constancia lo vigila).
2. Pega la constancia de cada corrida en `progress/ensayos/AAAA-MM-DD-T01-restauracion.md` (hay una plantilla con el resultado esperado, `progress/ensayos/2026-12-04-T01-restauracion.md`) y añade a mano: la estimación del RTO real (lo medido + conseguir la clave + crear la VM + desplegar) y la **decisión D12**: ¿el ARM emulado es viable? Si **no** lo es, la alternativa de la spec es una VM ARM efímera dentro del cupo gratuito o una copia lógica complementaria (`pg_dump`) además de la física.
3. Avisa para actualizar `specs/transversal-plataforma/decisions.md` (D12) y `progress/relevos/guia-despliegue.md` (pendiente 4).
4. **Nunca** pegues claves, tokens, el nombre completo de la copia (lleva su suma) ni el informe local en el repositorio ni en el chat.

**Al terminar**

- El script destruye el contenedor, su volumen y la carpeta de trabajo (también si lo interrumpes con `Ctrl+C`; `--conservar` lo evita y solo es para investigar). **Compruébalo**: `docker ps -a`, `docker volume ls` y `ls ~/ensayo-t01` no deben mostrar nada del ensayo.
- **Rota `respaldos-lector`** (Cloudflare → R2 → *Manage R2 API Tokens* → regenerar) y actualiza `~/.config/babelhub/r2-lector.env`, como pide §9b.3 tras un ensayo con datos reales. Desmonta la memoria USB y, si usaste `tmpfs`, `sudo umount /mnt/ensayo`.
- Si tenía que fallar algo y no falló (por ejemplo, la copia alterada), o algo que debía funcionar falló, **no des los respaldos por probados**: anótalo y avisa.

**Si algo sale mal**

| Síntoma | Qué hacer |
| :--- | :--- |
| `la custodia no registra todavía el destinatario` / código 3 | Paso 4 de «Antes de empezar»: custodia sin llenar, o la clave presentada **no** es la de los respaldos (¿otra copia, clave rotada?). No sigas. |
| `NO coincide con la suma de su nombre` | La copia se dañó al bajar (repite una vez) o **alguien subió una copia falsa**: no la restaures; avisa. |
| `el archivo de cambios está incompleto o alterado desde un segmento` (aviso) | Hay un hueco o un candidato distinto en R2 desde ese segmento: se recuperó hasta el anterior. Es un **hallazgo**: anota el segmento y revisa los registros del archivado en la VM (`/var/log/babelhub-respaldo.log`, `docker logs`). |
| `la recuperación no terminó` | El servidor se detuvo o pasó el límite (`--limite`, 4 h por defecto): el script imprime las últimas líneas del registro de PostgreSQL. En ARM emulado, prueba `--plataforma nativa` para separar «la copia no sirve» de «la emulación es muy lenta». |
| `exec format error` / `Illegal instruction` al arrancar con `linux/arm64` | Falta la emulación: Docker Desktop → *Settings → General →* «Use Rosetta/QEMU», o `docker run --privileged --rm tonistiigi/binfmt --install arm64`. Si aun así es inviable, la corrida 3 (nativa) dice si la copia se lee en x86; registra la inviabilidad: **D12** pasa a su alternativa. |
| `NO CONVERGE` por `RPO` | Más de 15 min de atraso entre la base viva y el archivo: mira `§14` (último segmento archivado) y el archivado en la VM antes de aceptar dinero real. |
| `pg_amcheck encontró problemas` | **Grave**: la copia leída en esta arquitectura está dañada. No des por buena ninguna restauración; guarda la salida local y avisa. |

### 15.5 Actualizar una tienda desplegada de `v0.1.2` a `v0.1.3`

Qué trae:

- **Venta por sucursal:** cada libro impreso se pide a la sucursal que elige el cliente, el máximo es su stock, cada sucursal cobra su envío (S/ 30,00, configurable por la administración central en la gestión, «Costos de envío») y se devuelve el envío de la sucursal que no llegó a enviar.
- **Acceso:** ayudas al escribir contraseñas, las diez letras de la política en las pantallas, el código QR del segundo factor, el enlace «Acceso del personal», la raíz de la gestión que lleva al ingreso, el regreso a la compra después de ingresar, los enlaces a «Mis devoluciones», «Mis hojas de reclamación» y los reportes de devoluciones, y la orden `restablecer-segundo-factor` (§15.1).

**Cambia las bases de datos** (el despliegue las migra solo) y una línea de los secretos. Tras la primera compra por sucursal **no se vuelve a `v0.1.2`**: un problema se corrige hacia adelante. Los libros impresos que ya estén en un carrito deben quitarse y volver a agregarse eligiendo sucursal.

Antes necesitas la etiqueta `v0.1.3` publicada y sus tres digests (§5). Desde esta versión el lanzamiento corre además las pruebas de operación (unos 10 minutos) antes de pedirte la primera aprobación.

**1. [Cada VM] Traer el código.** Mira primero que la VM no tenga cambios hechos a mano:

```bash
cd /opt/babelhub && sudo git status --short
```

No debe salir ningún archivo. Si en VM-VENTAS aparece `infra/docker-compose.ventas.yml`, la VM sigue con el arreglo de n8n aplicado a mano sobre `v0.1.1` (ya viene en las versiones siguientes): mira qué cambió con `sudo git diff infra/docker-compose.ventas.yml` y, solo si la única diferencia es el `tmpfs` de `/home/node/.cache`, descártala con `sudo git checkout -- infra/docker-compose.ventas.yml`. Si aparece otra cosa, para y revisa antes de seguir.

```bash
sudo git fetch --tags && sudo git checkout v0.1.3 && sudo git log -1 --format='%h %s'
```

**2. Respaldo bajo demanda** antes de tocar la base, y comprobar que subió (§14).

**3. [VM-INVENTARIO] Comprobar que no haya compras en curso.** La orden solo lee:

```bash
sudo docker exec babelhub-inventario-postgres-1 psql -U postgres -d ecommerce -Atc "select 'pedidos=' || (select count(*) from pedidos.pedidos) || ' pagos_sin_confirmar=' || (select count(*) from pagos.intentos where estado = 'pendiente_de_confirmacion') || ' anulaciones=' || (select count(*) from pedidos.anulaciones)"
```

Debe mostrar tres ceros. Si alguno no es cero, **para y consulta** antes de desplegar.

**4. Detener la tienda y la gestión** para que nada se escriba durante la migración. En **VM-VENTAS**:

```bash
sudo docker ps -q --filter label=com.docker.compose.service=ecommerce | xargs -r sudo docker stop
```

En **VM-INVENTARIO**:

```bash
sudo docker ps -q --filter label=com.docker.compose.service=ecommerce-gestion | xargs -r sudo docker stop
```

Repite la orden del paso 3: deben seguir los tres ceros.

**5. Costo de envío por sucursal y dirección del personal.** Los secretos ya generados conservan el costo anterior. En **VM-VENTAS**:

```bash
sudo sh -c 'f=/etc/babelhub/secretos/ecommerce.env; test -f "$f" || { echo "PARA: esta no es VM-VENTAS"; exit 1; }; sed -i "s/^BABELHUB__Carrito__CostoDeEnvio=.*/BABELHUB__Carrito__CostoDeEnvio=\"30.00\"/" "$f"; grep -q "^BABELHUB__Web__DireccionDeGestion=" "$f" || printf "\nBABELHUB__Web__DireccionDeGestion=\"https://gestion.babel-hub.shop\"\n" >> "$f"; grep -E "^BABELHUB__(Carrito__CostoDeEnvio|Web__DireccionDeGestion)=" "$f"'
```

En **VM-INVENTARIO**:

```bash
sudo sh -c 'f=/etc/babelhub/secretos/ecommerce-gestion.env; test -f "$f" || { echo "PARA: esta no es VM-INVENTARIO"; exit 1; }; sed -i "s/^BABELHUB__Carrito__CostoDeEnvio=.*/BABELHUB__Carrito__CostoDeEnvio=\"30.00\"/" "$f"; grep "^BABELHUB__Carrito__CostoDeEnvio=" "$f"'
```

Deben mostrar el costo `"30.00"` (y, en VM-VENTAS, la dirección del personal). La dirección va solo en `ecommerce.env`; si la escribes mal (sin `https://`, con una ruta o con espacios), la tienda **no arranca** y el registro nombra esa variable. Opcional en el Inventario: `BABELHUB__Inventario__MaximoApartadoParaAlertar` (100 si falta), las unidades de un libro apartadas en una sucursal a partir de las cuales se avisa.

**6. Desplegar con los digests de `v0.1.3`**, uno enseguida del otro: primero VM-INVENTARIO con el comando de §11 (migra las bases del Inventario y del E-commerce y levanta el Inventario y la gestión) y después VM-VENTAS con el de §13.1 (con `--sin evolution-api` mientras no tengas el número de WhatsApp).

**7. Comprobar** desde tu equipo:

```bash
curl -s -o /dev/null -w '%{http_code}\n' https://babel-hub.shop/
```

```bash
curl -s https://babel-hub.shop/ingreso | grep -c "data-bh-acceso-del-personal"
```

La primera debe dar `200` y la segunda un número mayor que `0`. En el navegador: la ficha de un libro impreso deja elegir la sucursal y muestra su stock; una compra a domicilio de dos sucursales cobra S/ 60,00 de envío; `https://gestion.babel-hub.shop/` (tras Access) muestra el ingreso del personal y la administración ve «Costos de envío»; en **Crear cuenta** la barra de seguridad responde al escribir y «Mostrar» enseña la contraseña; quien aún no configuró su segundo factor ve el código QR, que debe leer la cámara de su teléfono. Los avisos de apartado alto quedan en el registro del Inventario: define quién los revisa.

**Para volver atrás** solo antes de la primera compra por sucursal, restaurando el respaldo del paso 2 (se pierde lo escrito después). Con compras ya hechas, se corrige hacia adelante.

### 15.6 Actualizar a `v0.1.4` (desde `v0.1.2` o desde `v0.1.3`)

Qué trae, además de lo de `v0.1.3` (§15.5):

- **Identidad visual nueva** y portada con muestrario automático.
- **Paneles de gestión:** resumen, inventario, ajustes y traslados de la sucursal, traslados de la red, sucursales y rutas, e indicadores con descarga en CSV.
- **Búsqueda** con sugerencias y filtros en las listas.
- **Boletas y facturas de demostración** (sin valor tributario), con DNI o carné obligatorio al comprar y un código QR por comprobante.
- Compresión de los archivos fijos, pantalla en español al superar el límite de solicitudes y menos conexiones a la base por proceso.

**Cambia las bases de datos** (el despliegue las migra solo), **los secretos**, la **política de privacidad** y la **configuración de Nginx**. Tras la primera compra con `v0.1.4` **no se vuelve atrás**: un problema se corrige hacia adelante. Los libros impresos que ya estén en un carrito (desde `v0.1.2`) deben quitarse y volver a agregarse eligiendo sucursal.

Antes necesitas la etiqueta `v0.1.4` publicada y sus tres digests (§5).

**1 a 4. Como en §15.5, pasos 1 a 4**, cambiando `v0.1.3` por `v0.1.4`: traer el código en cada VM (`sudo git fetch --tags && sudo git checkout v0.1.4`), respaldo bajo demanda, comprobar los tres ceros y detener la tienda y la gestión.

**5. Secretos.** Si vienes de `v0.1.2`, haz primero el paso 5 de §15.5 (costo de envío y dirección del personal). Después, la dirección de la tienda para los comprobantes, obligatoria en las dos VMs: sin ella el E-commerce no arranca. En **VM-VENTAS**:

```bash
sudo sh -c 'f=/etc/babelhub/secretos/ecommerce.env; test -f "$f" || { echo "PARA: esta no es VM-VENTAS"; exit 1; }; grep -q "^BABELHUB__Comercio__UrlDeLaTienda=" "$f" || printf "\nBABELHUB__Comercio__UrlDeLaTienda=\"https://babel-hub.shop\"\n" >> "$f"; grep "^BABELHUB__Comercio__UrlDeLaTienda=" "$f"'
```

En **VM-INVENTARIO**:

```bash
sudo sh -c 'f=/etc/babelhub/secretos/ecommerce-gestion.env; test -f "$f" || { echo "PARA: esta no es VM-INVENTARIO"; exit 1; }; grep -q "^BABELHUB__Comercio__UrlDeLaTienda=" "$f" || printf "\nBABELHUB__Comercio__UrlDeLaTienda=\"https://babel-hub.shop\"\n" >> "$f"; grep "^BABELHUB__Comercio__UrlDeLaTienda=" "$f"'
```

Opcionales, en los dos archivos: `BABELHUB__Comercio__RazonSocial` y `BABELHUB__Comercio__Ruc` (los del comercio emisor). Si faltan, el comprobante sale con un texto de reemplazo. **No inventes un RUC.**

Ninguna cadena de conexión debe fijar su propio tope: desde `v0.1.4` la tienda abre como máximo 12 conexiones y la gestión 6, y la cuenta `ecommerce_acceso` admite 20. En **VM-VENTAS**:

```bash
sudo grep -ciE "Maximum Pool Size|MaxPoolSize" /etc/babelhub/secretos/ecommerce.env
```

En **VM-INVENTARIO**:

```bash
sudo grep -ciE "Maximum Pool Size|MaxPoolSize" /etc/babelhub/secretos/ecommerce-gestion.env
```

Las dos deben decir `0`.

**6. [VM-INVENTARIO] Desplegar con los digests de `v0.1.4`** (comando de §11): migra las bases y levanta el Inventario y la gestión.

**7. [VM-INVENTARIO] Publicar la versión nueva de la política de privacidad**, antes de desplegar la tienda. La versión sale de `tests/integration/BabelHub.IntegrationTests/Web/versiones-de-referencia-de-textos.json`; en `v0.1.4` es `2026-11-28-e353ce29` y los otros dos textos no cambian. Todas las personas deberán aceptarla de nuevo. Anota quién y cuándo en la bitácora de despliegue.

```bash
sudo docker exec babelhub-inventario-postgres-1 psql -v ON_ERROR_STOP=1 -U postgres -d ecommerce -c "update identidad.versiones_de_textos set privacidad = '2026-11-28-e353ce29', vigente_desde = current_date where id = 1" -c "select terminos, privacidad, reembolso, vigente_desde from identidad.versiones_de_textos"
```

Debe decir `UPDATE 1` y mostrar una fila con esa versión de privacidad.

**8. [VM-VENTAS] Desplegar la tienda** con el comando de §13.1 (con `--sin evolution-api` mientras no tengas el número de WhatsApp).

**9. [Cada VM] Reiniciar Nginx** para que lea su configuración nueva (el despliegue no lo recrea si solo cambió ese archivo). Si la VM no tiene Nginx, la orden no hace nada.

```bash
sudo docker ps -q --filter label=com.docker.compose.service=nginx | xargs -r sudo docker restart
```

**9 bis. [Cloudflare] Purgar la caché**, cuando las dos VMs ya sirvan la versión nueva: dominio → **Almacenamiento en caché** → **Configuración** → **Purgar todo**. Cloudflare y los navegadores guardan durante horas la hoja de estilos y los guiones; en `v0.1.4` sus direcciones no llevan la huella del contenido y, sin purgar, la tienda se ve rota con la hoja anterior (pasó en el despliegue del 2026-11-29). Después recarga con `Ctrl+F5`.

**10. Comprobar** desde tu equipo:

```bash
curl -s -o /dev/null -w '%{http_code}\n' https://babel-hub.shop/
```

```bash
curl -s https://babel-hub.shop/legal/privacidad | grep -c "Tu boleta o factura de demostración"
```

La primera debe dar `200` y la segunda un número mayor que `0`. En el navegador: la portada muestra el diseño nuevo y sus secciones; el catálogo busca con sugerencias; una ficha deja elegir sucursal; el encargado entra a la gestión y ve su resumen; la administración ve «Indicadores»; y, con la pasarela simulada o en una prueba, una compra pide boleta o factura y el detalle del pedido enlaza el comprobante con su QR.

**[VM-INVENTARIO]** Las conexiones de la cuenta (la orden solo lee) deben ser 18 o menos:

```bash
sudo docker exec babelhub-inventario-postgres-1 psql -U postgres -d postgres -Atc "select count(*) from pg_stat_activity where usename = 'ecommerce_acceso'"
```

**Limitación conocida de la restauración.** Tras restaurar un respaldo, las anonimizaciones pedidas (incluidas las de comprobantes) no se vuelven a aplicar solas (`progress/hallazgos.md`); además, una vez anonimizado un comprobante a pedido, la imagen anterior no puede abrir esa base restaurada (`infra/README.md`).

**Para volver atrás** solo antes de la primera compra con `v0.1.4`: restaura el respaldo del paso 2 y devuelve la versión anterior de la política (`infra/README.md`, «Comprobantes de demostración»).

### 15.7 Actualizar a `v0.1.5` (desde `v0.1.4`)

Qué trae: el texto nuevo de la portada; «Nuevos y destacados» y «Disponibles al instante» como filas que se desplazan; **«Detalles del libro»** en la ficha y en la administración (**cambia la base de datos**: columnas nuevas que el despliegue migra solo); el catálogo sin los cinco libros de ejemplo y con **149 obras nuevas** (184 en total), sin ediciones digitales por ahora. **No cambia** secretos, Nginx ni la política de privacidad.

Antes necesitas la etiqueta `v0.1.5` publicada y sus tres digests (§5).

**1 a 4. Como en §15.5, pasos 1 a 4**, cambiando la etiqueta por `v0.1.5`: traer el código en **cada VM** (`sudo git fetch --tags && sudo git checkout v0.1.5`) y respaldar antes de tocar nada.

**5. [VM-INVENTARIO] Desplegar con los digests de `v0.1.5`** (comando de §11): migra las dos bases. **6. [VM-VENTAS]** Desplegar la tienda (§13.1).

**7. [Administración] Dar de baja las cinco obras de ejemplo** (llevan «BabelHub · portada de ejemplo»): en `https://gestion.babel-hub.shop`, **Catálogo** → busca cada una → **Dar de baja la obra**. Son «Aprende C# con .NET», «Cuentos andinos para niños», «Aves sin nido», «Paco Yunque» y «Tradiciones peruanas». La baja las quita de la tienda y de los carritos; sus pedidos de prueba y su stock se conservan, y sus ISBN quedan reservados.

**8. [Tu equipo, en WSL] Copiar las portadas** (todas las de `D:\Trabajo\BHPortadas`, ninguna va al repositorio) y darles lectura como en §14b, paso 1:

```bash
scp -r /mnt/d/Trabajo/BHPortadas babelhub-ventas:/tmp/portadas
```

**9. [VM-VENTAS] `cargar-catalogo`** con la orden de §14b, paso 2 y los digests de `v0.1.5`. Tarda unos minutos. **Qué debes ver:** `cargadas: 149; ya cargadas: 0; rechazadas: 0; completadas: 35` (las 35 que ya estaban reciben sus detalles, sin duplicarse). Repetirla da `ya cargadas: 184`. Si una fila sale rechazada, repite la orden.

**10. [Tu equipo y VM-INVENTARIO] Llevar el plan y `cargar-stock`** (§14b, pasos 3 y 4). Son **unos 298 ajustes nuevos** y el límite es de 60 por hora (SEG-30): **cuenta con 4 a 5 horas**. Con `--esperar`, cada ejecución avanza unas tres tandas (hasta 2 horas de espera) y termina «parcial por límite» (código 2): vuelve a lanzar la misma orden, normalmente una vez más, hasta que no quede nada. No duplica nada. Déjala en una sesión que no se corte (`tmux`).

**11. [Cada VM]** Borra las portadas temporales (§14b) y **[Cloudflare] purga la caché**: dominio → **Almacenamiento en caché** → **Configuración** → **Purgar todo**.

**12. Comprobar:** la portada muestra el texto nuevo y las dos filas con sus flechas (en el teléfono se deslizan); la ficha de un libro muestra «Detalles del libro»; `/catalogo` no muestra los libros de ejemplo.

**Para volver atrás:** la versión anterior funciona con las columnas nuevas (las ignora); las obras cargadas y las bajas se quedan.


### 15.8 Actualizar a `v0.1.6` (desde `v0.1.5`)

Qué trae:

- **Ficha con pestañas** por formato (libro físico y digital), con el estado en un punto de color y el nombre accesible, y la **portada real** del libro en cada línea del carrito.
- **Dirección de entrega en cascada** (región → provincia → distrito, con **código postal**) en el checkout. El catálogo geográfico del Perú va **dentro de la imagen del E-commerce**: no consulta nada externo y no hay nada que cargar. La dirección completa llega al pedido, a la gestión y al envío.
- **Mercado Pago en lugar de Culqi:** la pantalla de pago monta el Card Payment Brick y el formulario propio de Yape, y un cobro cuyo importe o moneda no coinciden pasa a **«por conciliar»** (pantalla de la administración central). **Solo cobra en `Production`**; mientras la tienda siga en `Staging` el pago continúa cerrado, como hoy.

Qué cambia en el despliegue:

| Qué | ¿Cambia? | Qué hacer |
| :--- | :--- | :--- |
| Bases de datos | **Sí, solo la del E-commerce** (la migra `desplegar.sh inventario`): columnas de provincia, distrito y código postal en `carrito.checkouts`, `pagos.intenciones` y `pedidos.pedidos`; en `pagos.intentos`, los estados `por_conciliar` y `cerrado_manualmente` y sus columnas. Todas las migraciones se pueden repetir (`IF NOT EXISTS` o restricción reconstruida). La base del Inventario no cambia. | Respaldo antes y **ninguna intención de pago pendiente** (paso 3). |
| Secretos | **Ninguno es obligatorio** si sigues en `Staging` con `ninguna`. Con Mercado Pago real (etapa B, §15.9) se añaden las variables de ese apartado. | Paso 5: solo comprobar. |
| Nginx | No (`infra/nginx` no cambió) | **No** reiniciarlo. |
| Textos legales | Si la imagen **ya trae** los cuerpos redactados con Mercado Pago, los tres textos cambian de versión (las del archivo de referencia, **no** `2026-11-28-e353ce29`) y se publican con la orden de la etapa B, «Publicar los textos legales con Mercado Pago». Si la imagen conserva los textos anteriores, la versión vigente sigue siendo `2026-11-28-e353ce29`. | En la etapa A solo cambia algo si la imagen trae los cuerpos nuevos: entonces publica sus versiones **antes** de desplegar la tienda, como en la etapa B. |
| Imágenes | Las tres (el Inventario cambió en dos archivos del catálogo de auditoría y de datos prohibidos) | Usa los tres digests de `v0.1.6` (§5). |

Antes necesitas la etiqueta `v0.1.6` (la crea la persona responsable, §5.2) y sus tres digests. **No hay sandbox de Mercado Pago en la VM**: sus credenciales de prueba no valen en ella (el ambiente `pruebas` solo existe en `Development` y `Test`) y `Staging` nunca admite la pasarela real. Por eso la actualización va en **dos etapas**, y entre ellas decides tú (la etapa A es esta sección; la B, §15.9, con `v0.1.7`):

- **Etapa A: `v0.1.6` en `Staging`, sin cobrar** (recomendada primero). Estrena la ficha, la portada del carrito y la cascada con el pago aún cerrado: es la misma configuración que hoy.
- **Etapa B: cobrar con Mercado Pago en `Production`.** Pasó a `v0.1.7` (§15.9). El primer cobro con tarjeta o Yape es **dinero real**.

#### Etapa A: `v0.1.6` en `Staging`, sin cobrar

**1 a 3. Como en §15.5, pasos 1 a 3**, cambiando la etiqueta por `v0.1.6`: traer el código en **cada VM** (`sudo git fetch --tags && sudo git checkout v0.1.6`), respaldo bajo demanda y los tres ceros. Además, **[VM-INVENTARIO]** comprueba que no queden intenciones de pago sin resolver: la dirección de una intención ya abierta no se completaría con los campos nuevos (plan de Carrito, §12.6). La orden solo lee:

```bash
sudo docker exec babelhub-inventario-postgres-1 psql -U postgres -d ecommerce -Atc "select 'intenciones_pendientes=' || count(*) from pagos.intenciones where estado in ('abierta', 'con_cobro', 'aprobada')"
```

Debe decir `intenciones_pendientes=0`. Si no, las abiertas sin cobro vencen solas (unos 15 minutos): espera y repite; si sigue sin ser cero, **para y consulta**.

**4. Detener la tienda y la gestión**, como en §15.5, paso 4.

**5. Secretos: solo comprobar** que ninguna VM lleva todavía lo de Mercado Pago (la orden muestra el entorno, la pasarela y cuántas de las tres claves de Mercado Pago hay; no imprime ningún secreto). En **VM-VENTAS**:

```bash
sudo sh -c 'f=/etc/babelhub/secretos/ecommerce.env; test -f "$f" || { echo "PARA: esta no es VM-VENTAS"; exit 1; }; grep -E "^(ASPNETCORE_ENVIRONMENT|BABELHUB__Pagos__Pasarela)=" "$f"; grep -cE "^BABELHUB__Pagos__(LlavePublica|LlavePrivada|Ambiente)=" "$f" || true'
```

En **VM-INVENTARIO**:

```bash
sudo sh -c 'f=/etc/babelhub/secretos/ecommerce-gestion.env; test -f "$f" || { echo "PARA: esta no es VM-INVENTARIO"; exit 1; }; grep -E "^(ASPNETCORE_ENVIRONMENT|BABELHUB__Pagos__Pasarela)=" "$f"; grep -cE "^BABELHUB__Pagos__(LlavePublica|LlavePrivada|Ambiente)=" "$f" || true'
```

En las dos debe verse `Staging`, `ninguna` (o `simulador`) y `0`. Si no, para: `desplegar.sh` se negaría.

**6. Desplegar con los digests de `v0.1.6`**, uno enseguida del otro: primero **VM-INVENTARIO** (comando de §11: migra las dos bases y levanta el Inventario y la gestión) y después **VM-VENTAS** (§13.1, con `--sin evolution-api` mientras no tengas el número de WhatsApp). No hace falta reiniciar Nginx.

**7. [Cloudflare] Purgar la caché** (dominio → **Almacenamiento en caché** → **Configuración** → **Purgar todo**) cuando las dos VMs ya sirvan la versión nueva: cambian la hoja de estilos y los guiones y se añade el del pago. Después recarga con `Ctrl+F5`.

**8. Comprobar** desde tu equipo:

```bash
curl -s -o /dev/null -w '%{http_code}\n' https://babel-hub.shop/
```

```bash
curl -s https://babel-hub.shop/catalogo/obras/<id de una obra> | grep -c 'data-bh-pestana='
```

La primera debe dar `200` y la segunda un número mayor que `0` (las pestañas de la ficha). Con la cuenta de prueba (§15.1) y en el navegador: la ficha muestra las pestañas y «Detalles del libro»; el carrito muestra la **portada real** del libro (no el marcador); en `/checkout`, al elegir la región se cargan las provincias, luego los distritos y el **código postal** aparece al elegir el distrito, y el pedido conserva la dirección completa; el paso de pago sigue diciendo «El pago en línea estará disponible pronto», sin formulario. Confirma además `https://babel-hub.shop/` sin «Pagos simulados» (`curl -s https://babel-hub.shop/ | grep -c "data-bh-pagos-simulados"` da `0` con `ninguna`).

**Para volver atrás:** la versión anterior debería ignorar las columnas nuevas (todas admiten vacío), pero **el regreso no se ha probado**; como no se puede comprar con `ninguna`, el respaldo del paso 2 sigue siendo la salida segura.

#### Etapa B: cobrar con Mercado Pago (`Production`)

**Ya no se hace con `v0.1.6`** (decisión del 2026-12-04): la pasarela real se activa con `v0.1.7`, que trae la corrección de los avisos y los textos legales que nombran a Mercado Pago. El paso a `Production`, las variables, el primer cobro real y la activación opcional de avisos están en §15.9. No fijes el secreto de avisos ni registres el webhook de producción con `v0.1.6`: el aviso respondería siempre `401` (sin romper nada) y el cobro se concilia solo con la consulta de cada minuto.

### 15.9 Actualizar a `v0.1.7` (desde `v0.1.6`) y cobrar con Mercado Pago en `Production`

**Decisión del 2026-12-04:** la pasarela real **no** se activa con `v0.1.6` sino con `v0.1.7` (las etiquetas solo avanzan, no hay `v0.1.6-1`). `v0.1.6` ya está desplegada en `Staging`, con el pago cerrado (§15.8, etapa A). Esta sección lleva la tienda de ahí a `Production` en **dos despliegues**: primero `v0.1.7` en `Staging` (con los textos legales nuevos y sin cobrar) y después el paso a `Production` con Mercado Pago. Dos, y no uno, porque en el primero compruebas la imagen nueva, la nueva aceptación de los textos y el correo de verificación **sin que nada pueda cobrar**; el segundo cambia solo secretos.

Qué trae `v0.1.7` (confírmalo con el `CHANGELOG` de la etiqueta cuando exista; la crea la persona responsable cuando los textos legales estén en `main`):

- **Corrección de la marca de tiempo de los avisos** de Mercado Pago (`ts` llega en segundos y se leía como milisegundos). Con ella ya se pueden activar los avisos (al final de esta sección).
- **Textos legales finales que nombran a Mercado Pago** y los datos que se le envían (PAG-63), con **versión nueva**: todas las cuentas tendrán que aceptarlos de nuevo.
- La guía y el **ensayo de restauración T01** (`scripts/ensayo-de-restauracion.sh`, §15.4): es una herramienta de tu equipo, **no se despliega** en las VMs.

#### Quién hace qué (y qué pasa con las claves)

| Qué | Quién |
| :--- | :--- |
| Crear la etiqueta `v0.1.7` y publicar las imágenes (§5.2), con las dos aprobaciones | **Tú** |
| Dar los tres digests en el chat (no son secretos) | **Tú** |
| Ejecutar cada orden en las VMs y pegar la salida | **Tú**; la guía te da la orden exacta y revisa la salida |
| **Escribir las credenciales de producción de Mercado Pago** (Public Key y Access Token) en `~/babelhub-secretos` y copiarlas a las VMs | **Solo tú.** Nunca van al chat, al repositorio, a una captura ni a un comando. La guía solo cuenta cuántas hay y compara una huella corta del archivo; **no** imprime sus valores |
| Pagar el primer cobro real y devolverlo | **Tú**, con tu tarjeta |
| Decidir la redacción final de los textos legales y la revisión legal | **Tú** |
| Registrar el webhook en el panel de Mercado Pago y copiar su firma secreta | **Tú** |

#### Antes de empezar (marca cada punto)

1. Etiqueta `v0.1.7` creada, imágenes publicadas y sus **tres digests** a mano (§5). Comprueba que `main` ya incluye los textos legales finales.
2. **Ensayo de restauración T01 hecho** con `Resultado: Converge` (§15.4; el script se corre en tu equipo, no en las VMs), **vigilante externo** de `/health/live` y la **revisión de R2** (los controles del 2026-12-05 y del 2026-12-12). Sin esto no pases a `Production` (recuadro ⛔ de §15.1, fase 2). La **etapa A** sí puede hacerse antes.
3. **Revisión legal** y la decisión sobre lo que ya figura en `progress/hallazgos.md` y toca producción (por ejemplo, la atribución del catálogo geográfico derivado). Los textos del repositorio (`terminos.txt`, `privacidad.txt` y `reembolso.txt`, en `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Infrastructure/Web/Textos/`) llevan la redacción final neutra del 2026-12-04 (`progress/relevos/textos-legales-mercado-pago.md`); lo que solo un abogado puede decidir queda pendiente en `progress/hallazgos.md`. Antes de publicar, esta orden debe imprimir `0` por cada archivo (si no, alguien dejó una marca de borrador y **no se publica**): `grep -c -E '\[(DECISIÓN DE LA PERSONA|REVISIÓN LEGAL)' src/BabelHub.Ecommerce/BabelHub.Ecommerce.Infrastructure/Web/Textos/*.txt`.
4. **Credenciales de producción** de la aplicación de Mercado Pago, en tu equipo. Para la etapa B.
5. Decidir si cobras sin **Safari real** (Mac o iPhone) probado. El aviso real ya se probó con un túnel y es opcional.

#### Etapa A: `v0.1.7` en `Staging`, sin cobrar

**Antes de cada orden que escribe en una VM, mira el nombre:** `hostname` dice `vnic-inventario` o `vnic-ventas`.

**1. [Cada VM] Traer el código.** No debe haber cambios a mano (`cd /opt/babelhub && sudo git status --short` sin salida):

```bash
sudo git fetch --tags && sudo git checkout v0.1.7 && sudo git log -1 --format='%h %s'
```

**2. [VM-INVENTARIO] Respaldo bajo demanda** (`sudo docker exec babelhub-inventario-postgres-1 /opt/babelhub/respaldar.sh --bajo-demanda`); debe decir `respaldos: subido …` dos veces.

**3. [VM-INVENTARIO] Comprobar que no haya cobros en curso.** La orden solo lee:

```bash
sudo docker exec babelhub-inventario-postgres-1 psql -U postgres -d ecommerce -Atc "select 'intenciones_pendientes=' || (select count(*) from pagos.intenciones where estado in ('abierta', 'con_cobro', 'aprobada')) || ' pedidos=' || (select count(*) from pedidos.pedidos)"
```

`intenciones_pendientes` debe ser `0`. Los pedidos deberían ser `0` (con `ninguna` no se compra); si no, **para y consulta**.

**4. Detener la tienda y la gestión**, como en §15.8, etapa A, paso 4 (la gestión en VM-INVENTARIO y la tienda en VM-VENTAS).

**5. Comprobar los secretos**, como en §15.8, etapa A, paso 5: las dos VMs deben mostrar `Staging`, `ninguna` y `0`.

**6. Desplegar y publicar los textos**, en este orden:

a. **[VM-INVENTARIO]** `scripts/desplegar.sh inventario` con los **tres** digests de `v0.1.7` (comando de §11). Termina con `VM inventario desplegada y sana.`

b. **[VM-INVENTARIO] Publicar la versión nueva de los textos legales.** La orden lee las tres versiones del archivo de referencia del código que acabas de traer (`versiones-de-referencia-de-textos.json`), valida que tengan la forma `AAAA-MM-DD-<8 hex>`, las muestra y las publica: no hay nada que copiar a mano. Se niega si no estás en VM-INVENTARIO. Obliga a todas las cuentas a aceptar de nuevo, así que anota quién y cuándo en la bitácora de despliegue:

```bash
sudo bash <<'EOS'
set -eu
[ "$(hostname)" = vnic-inventario ] || { echo "PARA: esta no es VM-INVENTARIO"; exit 1; }
j=/opt/babelhub/tests/integration/BabelHub.IntegrationTests/Web/versiones-de-referencia-de-textos.json
v() { sed -n "s/.*\"$1\": *\"\([^\"]*\)\".*/\1/p" "$j"; }
t=$(v terminos); p=$(v privacidad); r=$(v reembolso)
for x in "$t" "$p" "$r"; do echo "$x" | grep -Eq '^[0-9]{4}-[0-9]{2}-[0-9]{2}-[0-9a-f]{8}$' || { echo "PARA: versión inválida: $x"; exit 1; }; done
echo "terminos=$t privacidad=$p reembolso=$r"
docker exec babelhub-inventario-postgres-1 psql -v ON_ERROR_STOP=1 -U postgres -d ecommerce -c "update identidad.versiones_de_textos set terminos = '$t', privacidad = '$p', reembolso = '$r', vigente_desde = current_date where id = 1" -c "select terminos, privacidad, reembolso, vigente_desde from identidad.versiones_de_textos"
EOS
```

Debe decir `UPDATE 1` y mostrar una fila con esas tres versiones y la fecha de hoy. Se publican **antes** de levantar la tienda: así no hay una ventana con el cuerpo nuevo y la versión vieja (COM-15).

c. **[VM-VENTAS]** `scripts/desplegar.sh ventas --sin evolution-api` con el digest del E-commerce de `v0.1.7` (comando de §13.1).

**7. [Cloudflare] Purgar la caché** (**Purgar todo**) y recargar con `Ctrl+F5`.

**8. Comprobar** desde tu equipo: la portada da `200`, no aparece «Pagos simulados» (`grep -c "data-bh-pagos-simulados"` da `0`) y la política de privacidad nombra a Mercado Pago:

```bash
curl -s https://babel-hub.shop/legal/privacidad | grep -ci "mercado pago"
```

Debe dar un número mayor que `0`. En el navegador: al ingresar con la cuenta de prueba (§15.1), **pide aceptar los textos nuevos**; el pago sigue cerrado («El pago en línea estará disponible pronto»). Además, **crea tu cuenta de cliente real con tu correo** y comprueba que **llega el correo de verificación**: en `Production` no existe `cuenta-de-prueba` y con esa cuenta harás el primer cobro; el envío contra Gmail es lo que más falta por comprobar de verdad (§15.1).

**9. Purgar lo de prueba**, en **[VM-VENTAS]** y con la tienda levantada (§15.1, «1 bis»):

```bash
cd /opt/babelhub
sudo env BABELHUB_SECRETOS=/etc/babelhub/secretos IP_PRIVADA=10.0.0.10 IP_INVENTARIO=10.0.0.20 \
  IMAGEN_ECOMMERCE=<digest del E-commerce de v0.1.7> \
  docker compose --project-directory infra -f infra/docker-compose.ventas.yml \
  run --rm --no-deps --no-TTY ecommerce cuenta-de-prueba --purgar
```

Hazlo **después** de las comprobaciones de arriba (usan la cuenta de prueba) y con tu cuenta real ya creada. La purga **anonimiza, no borra**, y se probó con una base real pero sin el almacén de objetos: esta es la primera vez en la VM, y por eso se hace en `Staging`, donde aún no hay nada de valor. Repetirla no cambia nada.

**Para volver atrás:** como en §15.8, no se ha probado el regreso y el respaldo del paso 2 es la salida segura. Los textos legales nuevos y las aceptaciones ya hechas **no se deshacen** (la versión solo avanza); no hace falta, no afectan nada hasta que cobres.

#### Etapa B: pasar a `Production` con Mercado Pago

Solo con los cinco puntos de «Antes de empezar» marcados y la etapa A cerrada.

**1. [Tu equipo] Escribir las credenciales.** En `~/babelhub-secretos` (nunca en el chat, nunca en el repositorio), cambia estas **cinco líneas** en `ventas/ecommerce.env` y en `inventario/ecommerce-gestion.env`, con **el mismo valor** en los dos archivos:

| Variable | Valor |
| :--- | :--- |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `BABELHUB__Pagos__Pasarela` | `mercadopago` |
| `BABELHUB__Pagos__Ambiente` | `produccion` (en la VM `pruebas` no vale) |
| `BABELHUB__Pagos__LlavePublica` | la Public Key de **producción** (es lo único que llega al navegador) |
| `BABELHUB__Pagos__LlavePrivada` | el Access Token de **producción** |

`BABELHUB__Pagos__ClaveDeIntentos` ya existe y no cambia. **No** fijes todavía `BABELHUB__Integraciones__mercadopago__Secreto` (los avisos van después, al final). Las credenciales **de prueba** no valen en la VM y no se distinguen a simple vista (también empiezan con `APP_USR-`): copia las de **producción** de la aplicación de producción del panel. `desplegar.sh` se niega si falta algo, si las credenciales aparecen en `Staging` o si el ambiente no es `produccion` en `Production`.

**2. Copiar cada archivo a su VM** como en §10.3 (`ecommerce.env` solo a VM-VENTAS y `ecommerce-gestion.env` solo a VM-INVENTARIO).

**3. Comprobar sin mostrar secretos.** Cada orden dice qué entorno y pasarela hay, cuántas credenciales hay, si queda algún `CAMBIAR`, y una huella corta de las líneas de pago. **Las dos huellas deben ser iguales** (los dos archivos dicen lo mismo). En **VM-VENTAS**:

```bash
sudo sh -c 'f=/etc/babelhub/secretos/ecommerce.env; [ "$(hostname)" = vnic-ventas ] && test -f "$f" || { echo "PARA: esta no es VM-VENTAS"; exit 1; }; grep -E "^(ASPNETCORE_ENVIRONMENT|BABELHUB__Pagos__Pasarela|BABELHUB__Pagos__Ambiente)=" "$f"; echo "credenciales=$(grep -cE "^BABELHUB__Pagos__(LlavePublica|LlavePrivada)=\"[^\"]+\"" "$f") cambiar=$(grep -c CAMBIAR "$f")"; grep -E "^(ASPNETCORE_ENVIRONMENT|BABELHUB__Pagos__(Pasarela|Ambiente|LlavePublica|LlavePrivada))=" "$f" | sha256sum | cut -c1-12'
```

En **VM-INVENTARIO** (misma orden con `/etc/babelhub/secretos/ecommerce-gestion.env` y `vnic-inventario`). Debe verse `Production`, `mercadopago`, `produccion`, `credenciales=2 cambiar=0` y la misma huella en las dos VMs. Si no, **para**.

**4. [VM-INVENTARIO] Comprobar que no haya cobros en curso** (la orden del paso 3 de la etapa A: `intenciones_pendientes=0`).

**5. Detener la tienda y la gestión** (paso 4 de la etapa A) y **desplegar** con los **mismos digests de `v0.1.7`**: primero `desplegar.sh inventario` y después `desplegar.sh ventas --sin evolution-api`. No cambian las imágenes ni los textos: solo los secretos. `desplegar.sh` se niega a desplegar si el entorno, la pasarela y el ambiente no cuadran. **No hay sandbox en la VM:** desde aquí, un cobro es **dinero real**.

**6. Comprobar:** `https://babel-hub.shop/` da `200` y sin «Pagos simulados». Con tu cuenta real, agrega un libro y llega a `/checkout/pago`: deben montarse el formulario de tarjeta y el de Yape. En la consola del navegador queda **un** aviso de la CSP por carga del SDK (un script en línea de Mercado Pago que la política bloquea; el pago funciona igual, D32). Los orígenes de la CSP son fijos en el código y Nginx no cambia.

**7. Primer cobro real y reembolso** (decisión tuya, recomendado): una compra mínima, con **tu** tarjeta. Comprueba el pedido, el comprobante, la entrega del correo y el panel de Mercado Pago; después devuélvela desde la gestión («Reembolsos») y comprueba en el panel que el reembolso aparece. **Tiene un costo real** (la comisión de Mercado Pago, AD17 y RC04). Los cobros «por conciliar» aparecen en la gestión (administración central); contrástalos con el panel (`docs/05-seguridad/07-operacion-segura.md` §3.2.1). Si cobras con Yape, usa también su formulario una vez.

**Para volver atrás:** pon otra vez las líneas de `Staging` (`ASPNETCORE_ENVIRONMENT="Staging"`, `BABELHUB__Pagos__Pasarela="ninguna"`, **sin** las líneas del ambiente y de las dos credenciales) en los dos archivos, cópialos y repite `desplegar.sh`. **Antes**, concilia en el panel los cobros pendientes, los «por conciliar» y los reembolsos: sin pasarela nadie vuelve a consultarlos. Si una credencial se expuso, **renuévala en el panel**.

#### Activar avisos (después del primer cobro, con `v0.1.7` o posterior)

Es **opcional**: el cobro funciona sin aviso porque la tienda consulta cada minuto los pagos pendientes. El aviso solo lo adelanta (en la prueba llegó entre 1,6 y 2,8 segundos después de aprobarse el cobro). Actívalo **después** del primer cobro real y **solo con una imagen que traiga la corrección de la marca de tiempo** (`v0.1.7` o posterior; con `v0.1.6` el aviso responde siempre `401`, sin romper nada).

1. **Panel de Mercado Pago**, aplicación de **producción** → **Webhooks** → pestaña **Producción** (la ruta exacta del panel puede variar):
   - **URL:** `https://babel-hub.shop/api/ecommerce/v1/integraciones/pasarela/avisos` (el borde solo corta `n8n` e `inventario`; rechaza cuerpos de más de 16 KiB y más de 120 por minuto).
   - **Evento:** **Order (Mercado Pago)** únicamente. **No** marques «Pagos (legacy)»: manda otro cuerpo y se rechazaría.
   - Guarda y copia la **Firma secreta** de esa pestaña (la de «Prueba» es otra y no vale).
2. **Guardar el secreto** (**tú**, nunca en el chat ni en el repositorio): en tu equipo, en `~/babelhub-secretos`, añade a los dos archivos del E-commerce la línea `BABELHUB__Integraciones__mercadopago__Secreto` con la firma secreta, con el **mismo valor** en `ecommerce.env` (VM-VENTAS) y en `ecommerce-gestion.env` (VM-INVENTARIO). Para rotarla, la anterior pasa a `BABELHUB__Integraciones__mercadopago__SecretoAnterior`.
3. **Copiar y reiniciar:** copia cada archivo a su VM como en §10.3 y ejecuta `scripts/desplegar.sh inventario` y `scripts/desplegar.sh ventas` (el despliegue reinicia los contenedores).
4. **Comprobar:** haz una compra mínima. En el panel (Webhooks, entregas o notificaciones) la entrega del evento `order.processed` debe aparecer con **200**, y en el registro de la tienda no deben salir errores de firma. Si aparece **401**: el secreto no es el de la pestaña «Producción» o la imagen no trae la corrección.
5. **Si Cloudflare detiene a Mercado Pago** (Bot Fight Mode u otra regla): hace falta una regla de omisión **solo** para `POST` a esa dirección. Es una decisión de seguridad tuya; antes de crearla, confirma que la entrega realmente no llega.
6. **Para volver atrás:** borra la línea del secreto de los dos archivos y repite `desplegar.sh`: la ruta deja de existir (`404`) y rige la consulta de cada minuto.

Lo observado en la prueba con la sandbox (2026-12-04): el aviso trae `ts` en segundos, `data.id` como texto igual al de la URL y `data.external_reference`; repetirlo da `200` sin efectos; con la firma, el `data.id` o el cuerpo alterados, sin firma o con una marca vieja da `401`.

### 15.10 Actualizar a `v0.1.8` (desde `v0.1.7` en `Production`)

> **Estado de esta sección.** Revisada el 2026-12-16 contra `main` (`4bbdeae6`), **sin etiqueta `v0.1.8` todavía**. El asistente está **integrado y verificado** (spec en `Done`); los textos legales, aprobados y en `main`, con la **revisión legal pendiente** antes de publicarlos.

> **⛔ Urgente: `v0.1.7`, lo que hoy está desplegado, tiene un defecto grave.** La reserva no reenvía al Inventario la dirección del cliente, así que **toda la tienda comparte el tope de 10 reservas por hora** y, al agotarse, todos ven «Demasiados intentos» al pasar al pago. Corregido en `main` (`c360f0c7`); llega con `v0.1.8`. Si vas a mostrar la tienda antes de actualizar, ten en cuenta ese tope.

Qué trae:

- **Arreglo de las reservas** (arriba): cada cliente cuenta con su propio origen.
- **El stock se libera al instante** cuando quitas un libro (o vacías el carrito) con el pago iniciado; si falla, un trabajo lo reintenta cada minuto y nunca se libera con un cobro vivo ni un pedido confirmado (CAR-62 a CAR-66). Bajar solo la cantidad **sigue sin** liberar el exceso.
- **Ajustes de pago y portada:** el código de aprobación de Yape se oculta como una contraseña (con botón para verlo); la portada de la obra se ve también en la gestión, con vista previa al reemplazarla; se corrige el «El total cambió» que se repetía sin salida tras un cambio de precio; y **se retira el aviso «Los envíos son simulados»** (PAG-42, D36: decisión de la persona con riesgo aceptado, Ley N.° 29571).
- **WhatsApp:** flujo de n8n importable, `infra/n8n/probar-aviso.sh` y Evolution deja de guardar los números consultados (cambio en `docker-compose.ventas.yml`).
- **Asistente de compra con IA** (spec `asistente-compra-ia`, en `/asistente`): solo lee, no compra ni modifica nada; **nace sin proveedor** (dice «no disponible») y no se activa por el solo hecho de desplegar.
- **Textos legales nuevos** (aprobados el 2026-12-16; revisión legal pendiente). La **política de privacidad** agrega el asistente (Anthropic) y los avisos por WhatsApp (Meta, mediante Evolution API) como transferencias fuera del Perú y corrige el apartado 5 (los avisos de pago no llevan importe ni enlace). Los **términos** y «Cambios y devoluciones» solo cambian de formato, pero los **tres estrenan versión**: todas las cuentas aceptan de nuevo, una sola vez, y hasta hacerlo no pagan, no usan el asistente ni hacen cambios sensibles.

| Qué | ¿Cambia? | Qué hacer |
| :--- | :--- | :--- |
| Base del E-commerce | Un índice nuevo en `carrito.checkouts` (se puede repetir); el asistente no tiene tablas | La migra `desplegar.sh inventario` |
| Base del Inventario | No | Nada |
| Base `evolution` | Solo si activas WhatsApp | Fase 2 |
| Secretos | WhatsApp: ya los genera `generar-secretos.sh` (comprobar que están). Asistente: **la llave es nueva**, opcional y solo en `ecommerce.env` de VM-VENTAS | Fases 2 y 3 |
| Nginx | No | **No** reiniciarlo |
| Imágenes | Las tres, **desde otro repositorio y otro propietario** | Ver «De dónde salen las imágenes y el código» |

#### De dónde salen las imágenes y el código

Las imágenes de `v0.1.8` las publica el repositorio público **`PescadoRenegado/BabelTemp`** (la cuenta original no tiene minutos de Actions), no el repositorio del que las VMs clonan el código.

| Qué | De dónde |
| :--- | :--- |
| Imágenes | `ghcr.io/pescadorenegado/babelhub-ecommerce`, `…/babelhub-inventario` y `…/babelhub-postgres`, con los **digests del resumen del lanzamiento de BabelTemp** (§5.2). Los de `ghcr.io/p35c4d0r4b1050/…` son de versiones anteriores |
| Código de las VMs | El repositorio original, el que ya clonan: allí deben estar `main` y la etiqueta `v0.1.8`, **apuntando al mismo commit** que la de BabelTemp. Si publicar la etiqueta en el original arranca su flujo de lanzamiento, ignóralo: no apruebes nada ni uses sus imágenes |

**Antes del paso 1:**

1. **Los paquetes nacen privados.** Elige una opción:
   - **Hacerlos públicos** (§5.3): en la cuenta que publica → *Packages* → cada paquete → *Package settings → Change visibility → Public*. Es **irreversible**.
   - **O dar acceso de solo lectura a las VMs:** crea un token (classic) con **solo** `read:packages` y caducidad corta, y en **cada VM** escríbelo sin que se vea (nunca en el chat ni en el repositorio):

     ```bash
     read -rsp "Token de solo lectura de GHCR (no se muestra): " TOKEN; echo; printf '%s' "$TOKEN" | sudo docker login ghcr.io -u <usuario del token> --password-stdin; unset TOKEN
     ```

     Debe decir `Login Succeeded`. Queda guardado para `root` en la VM: es un secreto más; revócalo cuando ya no haga falta (`sudo docker logout ghcr.io`).
2. **Comprueba la procedencia** (§5.4) contra el repositorio nuevo, para las tres imágenes; debe decir `Verification succeeded`:

   ```bash
   gh attestation verify oci://ghcr.io/pescadorenegado/babelhub-ecommerce@sha256:<64> --repo PescadoRenegado/BabelTemp --source-ref refs/tags/v0.1.8
   ```

   Si los paquetes son privados, tu equipo también necesita haber iniciado sesión en `ghcr.io`. Si falla, **no despliegues** esa imagen.

#### Por qué tres fases

Cada fase se puede detener sin romper la anterior. **Fase 1:** desplegar `v0.1.8` con WhatsApp y el asistente apagados y publicar la privacidad. **Fase 2:** WhatsApp, **solo** con la privacidad nueva ya publicada y aceptada. **Fase 3:** el asistente, tras su compuerta. La tienda cobra dinero real: elige un momento sin compras en curso y avisa a quien la use.

#### Fase 1: desplegar `v0.1.8`

**Antes de empezar:** etiqueta `v0.1.8` creada (la crea la persona responsable) y sus tres digests (de BabelTemp); `CHANGELOG` de la etiqueta leído; y los textos legales nuevos dentro de la etiqueta. **Pendiente antes de publicar:** la **revisión legal** y las decisiones abiertas de `progress/hallazgos.md` (filas del 2026-12-16 de `asistente-compra-ia`). Si decides publicar sin ella, es un riesgo que asumes tú; anótalo en la bitácora. Sin los textos publicados **no** hagas las fases 2 ni 3. Publicar los textos **no** activa el asistente ni los avisos: cada uno tiene su compuerta.

**1. [Cada VM]** Mira `hostname`, comprueba que no haya cambios a mano y trae la etiqueta:

```bash
cd /opt/babelhub && sudo git status --short
sudo git fetch --tags && sudo git checkout v0.1.8 && sudo git log -1 --format='%h %s'
sudo git merge-base --is-ancestor c360f0c7 HEAD && echo "incluye el arreglo de reservas"
```

El commit debe ser el **mismo** que publicó BabelTemp, y la segunda orden debe imprimir `incluye el arreglo de reservas`.

**2. [VM-INVENTARIO] Respaldo bajo demanda** (debe decir `respaldos: subido …` dos veces):

```bash
sudo docker exec babelhub-inventario-postgres-1 /opt/babelhub/respaldar.sh --bajo-demanda
```

**3. [VM-INVENTARIO] Que no haya cobros en curso** (solo lee). Con la pasarela real puede haber pagos de verdad: `intenciones_pendientes` debe ser `0`; los `por_conciliar` se resuelven en la gestión y contra el panel de Mercado Pago **antes** de actualizar.

```bash
sudo docker exec babelhub-inventario-postgres-1 psql -U postgres -d ecommerce -Atc "select 'intenciones_pendientes=' || (select count(*) from pagos.intenciones where estado in ('abierta', 'con_cobro', 'aprobada')) || ' por_conciliar=' || (select count(*) from pagos.intentos where estado = 'por_conciliar')"
```

**4. Detener la tienda y la gestión** (§15.8, etapa A, paso 4).

**5. [VM-INVENTARIO]** `scripts/desplegar.sh inventario` con los **tres** digests de `v0.1.8` (comando de §11).

**6. [VM-INVENTARIO] Publicar los textos nuevos, antes de levantar la tienda** (con la revisión legal resuelta o el riesgo asumido y anotado). Primero, ningún texto del repositorio puede llevar una marca de borrador; debe imprimir `0` en los tres archivos (solo lee):

```bash
cd /opt/babelhub && grep -c -E '\[(DECISIÓN DE LA PERSONA|REVISIÓN LEGAL)' src/BabelHub.Ecommerce/BabelHub.Ecommerce.Infrastructure/Web/Textos/*.txt
```

Después publica con la orden de §15.9, etapa A, paso 6b, que lee las tres versiones del archivo de la etiqueta. Debe decir `UPDATE 1` y mostrar `terminos` `2026-12-16-d8526627`, `privacidad` `2026-12-16-3c72e111` y `reembolso` `2026-12-16-07e34888`. Son las versiones de `versiones-de-referencia-de-textos.json` en `main`; si un texto cambia antes de etiquetar (por ejemplo por la revisión legal), valen las del archivo de la etiqueta. Si muestra las versiones `2026-12-04-…`, la etiqueta no trae los textos nuevos: **no sigas con las fases 2 y 3**. Anota quién y cuándo en la bitácora de despliegue.

**7. [VM-VENTAS]** `scripts/desplegar.sh ventas --sin evolution-api` (comando de §13.1) con el digest del E-commerce. **Se mantiene `--sin evolution-api` en esta fase.** Después comprueba que la tienda sigue en su entorno:

```bash
sudo docker exec babelhub-ventas-ecommerce-1 printenv ASPNETCORE_ENVIRONMENT BABELHUB__Pagos__Pasarela BABELHUB__Pagos__Ambiente
```

**8. [Cloudflare] Purgar todo** y recargar con `Ctrl+F5`.

**9. Comprobar.** La portada da `200`; la privacidad trae el apartado del asistente y no queda el aviso de envíos:

```bash
curl -s -o /dev/null -w '%{http_code}\n' https://babel-hub.shop/
curl -s https://babel-hub.shop/legal/privacidad | grep -c "El asistente de compra"
curl -s https://babel-hub.shop/ | grep -ciE "env(í|&#xED;)os son simulados"
```

Deben dar `200`, un número mayor que `0` (si el texto cambia antes de etiquetar, ajusta la frase) y `0`. En el navegador, con tu cuenta: te **pide aceptar** los textos; `/checkout/pago` monta tarjeta y Yape (el código de Yape sale oculto); en `/checkout`, al quitar un libro impreso del carrito con el pago iniciado, su stock vuelve a la ficha; en la gestión se ve la portada de una obra. **No hace falta cobrar**; si cobras, es dinero real.

**10. Comprobar el defecto de las reservas.** Con **dos cuentas de cliente en dos redes distintas** (por ejemplo tu computadora y tu teléfono con datos móviles), lleva cada una un libro impreso hasta el paso de pago: las dos deben llegar, sin «Demasiados intentos». No pagues. No lo confundas con los topes propios, que siguen: cada **cuenta** puede reservar 5 veces por hora y cada **red** 10. La prueba concluyente es la automatizada del cambio; en la VM se confirma que la imagen lo incluye (paso 1 y digests de BabelTemp).

#### Fase 2: WhatsApp (solo con la privacidad nueva publicada y aceptada)

Sigue §15.3 (número **dedicado y descartable**, consentimiento, contactos de sucursal) y `infra/n8n/README.md`. Orden:

1. **Comprobar que los secretos existen**, sin mostrar valores. En **VM-VENTAS** (imprime `archivo:NOMBRE`; deben salir 13 líneas):

   ```bash
   sudo sh -c '[ "$(hostname)" = vnic-ventas ] || { echo "PARA: esta no es VM-VENTAS"; exit 1; }; cd /etc/babelhub/secretos && grep -oE "^(BABELHUB__Notificaciones__(Envio|N8n__Webhook|N8n__ClaveSaliente|ClaveDeHuellaDeNumero)|BABELHUB__Integraciones__n8n__Secreto|N8N_ENCRYPTION_KEY|BABELHUB_FIRMA_DE_AVISOS|BABELHUB_FIRMA_DE_ESTADOS|ECOMMERCE_URL|EVOLUTION_URL|EVOLUTION_INSTANCIA|AUTHENTICATION_API_KEY|DATABASE_CONNECTION_URI)=" ecommerce.env n8n.env evolution.env | sed "s/=\$//"'
   ```

   Si falta alguno (una carpeta de secretos anterior a WhatsApp), **para**: no vuelvas a generar todos los secretos (rotarías las claves); se completan solo los que faltan.
2. **Base técnica de Evolution**, una vez, en VM-INVENTARIO (§15.3, paso 1: con `\password`, sin escribir la contraseña en la línea de órdenes).
3. **Desplegar VM-VENTAS sin `--sin evolution-api`** (§13.1) y **no vuelvas a usar esa opción** en adelante.
4. **Vincular el número, importar y activar el flujo** (§15.3, pasos 3 y 4).
5. **Prueba de humo obligatoria** (`infra/n8n/probar-aviso.sh` con tu número, y los pasos 4 y 5 de `infra/n8n/README.md`). Mira `sudo docker stats --no-stream`: n8n y Evolution tienen 600 MB cada uno y no se han medido en ARM con un número vinculado.

**Para apagarlo:** `sudo docker stop babelhub-ventas-evolution-api-1` (volver a desplegar con `--sin evolution-api` no detiene un contenedor que ya corre) y desvincula el dispositivo desde el teléfono. Los avisos reintentan y terminan `fallido` sin afectar las compras.

#### Fase 3: el asistente

Ya está integrado: tras la fase 1 la tienda tiene el panel del asistente, que dice «no disponible» hasta completar esta fase.

**Compuerta (D12), antes de poner la llave.** Marca cada punto; no es código, es decisión tuya:

1. Base legal de la transferencia fuera del país firmada por ti.
2. Privacidad publicada (fase 1) con el proveedor, su país, la finalidad, los datos, la retención y si entrena o no, verificados con fecha; y RC17 completado en `docs/05-seguridad/04`.
3. Precios contrastados con la página oficial (el tope es de US$ 2 al día).
4. Llave creada en un espacio de trabajo propio de la consola de Anthropic, **con su límite de gasto mensual**.
5. El nombre de la variable anotado en el inventario de secretos (`docs/05-seguridad/07`).

**Variables** (solo nombres; D11 y `docs/05-seguridad/07-operacion-segura.md` §3.2). Van **solo** en `ecommerce.env` (VM-VENTAS), **nunca** en `ecommerce-gestion.env`: la réplica de gestión queda siempre con el adaptador nulo. `desplegar.sh` **no** las valida.

| Variable | Valor |
| :--- | :--- |
| `BABELHUB__Asistente__Credencial__Llave` | la llave del proveedor. La escribes **tú**, nunca en el chat ni en el repositorio |
| `BABELHUB__Asistente__Adaptador` | `Claude` (por defecto `Nulo`: el asistente dice que no está disponible) |
| `BABELHUB__Asistente__TransferenciaAutorizada` | `true`, **solo** con la compuerta cumplida |
| `BABELHUB__Asistente__Activo` (opcional) | `false` lo apaga sin quitar la llave; rige al reiniciar |

Si falta algo, el arranque se rechaza nombrando la variable (nunca su valor). **Escribir la llave** sin que se vea ni quede en el historial (**VM-VENTAS**):

```bash
sudo bash <<'EOS'
set -eu
F=/etc/babelhub/secretos/ecommerce.env
[ "$(hostname)" = vnic-ventas ] && [ -f "$F" ] || { echo "PARA: esta no es VM-VENTAS"; exit 1; }
read -rsp "Llave del asistente (no se muestra): " LL </dev/tty; echo
[[ "$LL" =~ ^[A-Za-z0-9_-]{20,}$ ]] || { echo "PARA: vacía, corta o con caracteres raros. No se tocó nada."; exit 1; }
cp -p "$F" /root/ecommerce.env.antes-del-asistente
T=$(mktemp)
grep -vE '^BABELHUB__Asistente__(Credencial__Llave|Adaptador|TransferenciaAutorizada)=' "$F" > "$T"
{
  echo "BABELHUB__Asistente__Credencial__Llave=\"$LL\""
  echo 'BABELHUB__Asistente__Adaptador="Claude"'
  echo 'BABELHUB__Asistente__TransferenciaAutorizada="true"'
} >> "$T"
install -m 600 -o root -g root "$T" "$F"; rm -f "$T"
echo "Listo: $F actualizado (la copia anterior quedó en /root)."
EOS
```

Después repite `desplegar.sh ventas` (**sin** `--sin evolution-api` si hiciste la fase 2; con él si no) y comprueba, con tu cuenta, que el asistente responde a una consulta de catálogo, que **no** devuelve datos personales ni de otras cuentas, y que la tienda sigue comprando con el asistente apagado. El asistente está en `/asistente`; un visitante o el personal ven una invitación a ingresar como cliente.

**Para apagarlo:** borra la llave y las líneas del asistente del archivo (o pon `BABELHUB__Asistente__Activo="false"`), repite `desplegar.sh ventas` y, si la llave se expuso, **revócala** en la consola del proveedor.

#### Vuelta atrás de `v0.1.8`

Apaga primero el asistente y WhatsApp. Después `sudo git checkout v0.1.7` en las dos VMs y repite `desplegar.sh` con los digests de `v0.1.7` (§15.9, imágenes del propietario original). **Vuelve con ellas el defecto de las reservas.** El índice nuevo no estorba. **Los textos vuelven con el código:** con `v0.1.7` ya traído, repite la orden de §15.9, paso 6b, para que la base publique las versiones que corresponden a ese cuerpo (quien ya aceptó la nueva puede tener que aceptar otra vez). El regreso **no se ha probado**: el respaldo del paso 2 es la salida segura, y restaurarlo perdería los cobros hechos después.

> Las copias `/root/*.antes-de-*` contienen secretos (solo las lee `root`). Cuando todo funcione, bórralas.

## 16. Si algo sale mal: tabla de rescate

| Síntoma | Causa probable | Qué hacer |
| :--- | :--- | :--- |
| No entras por SSH | Tu IP cambió o la regla de la Security List | Actualiza la regla TCP 22; o usa *Instance → Console connection* de Oracle. |
| La única administración perdió el teléfono y los códigos de respaldo | El personal no tiene recuperación por correo (IDE-17) | `restablecer-segundo-factor --correo <tu correo>` (§15.1, desde `v0.1.3`). |
| `desplegar.sh` dice «CAMBIAR sin completar» | Falta un dato externo | `cat PENDIENTES.txt`, complétalo, vuelve a copiar el archivo y repite. |
| `desplegar.sh` dice «clave privada que no usa esta VM» | Copiaste una carpeta de más | Borra ese archivo de `/etc/babelhub/secretos` y copia solo la carpeta de la VM. |
| Un contenedor sale «unhealthy» | Configuración o dependencia caída | `sudo docker logs --tail 50 <contenedor>`: el mensaje nombra la variable que falla (nunca su valor). |
| El Inventario responde 403 a las llamadas del E-commerce | Falta HTTPS o la credencial | Ambos lados usan `https://<IP>:8443` o `:8082` y el certificado de la CA privada; revisa `ca-bundle.pem` en la carpeta de secretos. |
| La IP pública de una VM cambió | Reinicio sin IP reservada | Solo afecta tu SSH (las VMs hablan por IP privada). |
| Te llega la alerta de 1 USD | Algo fuera del cupo | *Cost Analysis* → qué recurso; termínalo. |
| Quieres empezar de cero una VM | — | `down` (sin `-v` en VM-INVENTARIO si hay datos), borra `/opt/babelhub` y `/etc/babelhub`, vuelve al paso correspondiente. |
| Sospechas que se filtró un secreto | — | Rota ya: genera nuevos, copia, `desplegar.sh`; revoca en Oracle/Cloudflare/Gmail lo que corresponda; sigue `docs/05-seguridad/07-operacion-segura.md` §6. |

## 17. Dónde está cada pieza (para quien mantenga esto)

| Pieza | Archivo |
| :--- | :--- |
| Flujo de publicación | `.github/workflows/lanzamiento.yml` |
| Ensayo local | `scripts/ensayo-local.sh` |
| Generador de secretos | `scripts/generar-secretos.sh` y `infra/secretos-requeridos.txt` |
| Despliegue de una VM | `scripts/desplegar.sh <ventas\|inventario>` e `infra/docker-compose.<vm>.yml` |
| Almacenes (Oracle y R2) | `scripts/almacen.sh` (`r2-…`: `scripts/almacen-r2.sh`), `infra/almacen/` e `infra/almacen/r2/` |
| Restauración manual | `scripts/descifrar-respaldo.sh`, `extraer-respaldo.sh` y `descifrar-wal.sh` (`infra/respaldos/README.md`) |
| VM-AUX (aplazada) | `scripts/vm-aux/` e `infra/vm-aux/` |
| Respaldos y custodia | `infra/respaldos/`, `scripts/comprobar-custodia.sh` |
| Decisiones de esta guía | `progress/decisiones-delegadas.md` (DD-55 a DD-59; para `Staging`, la cuenta de prueba, el dominio y HTTPS, DD-65 a DD-69; para las dos VMs, DD-100 a DD-104; respaldos en R2, DD-105 a DD-109; la tienda sin pasarela, DD-110 a DD-114) |
| Entorno `Staging`, sin pasarela o con la simulada y su aviso, y cuenta de prueba | `specs/ecommerce-pagos/` (PAG-33 a PAG-52, D25 y D26), `EntornoDelServicio`, `ModoCuentaDeRevision` y `CuentaDeRevisionDeLaPasarela` |
