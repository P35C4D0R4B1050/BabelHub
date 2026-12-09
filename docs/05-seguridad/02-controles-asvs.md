# Lista de verificación de controles (ASVS 5.0)

Traduce el **OWASP Application Security Verification Standard 5.0** a controles concretos de BabelHub. El objetivo es el **nivel 1 completo** y un **subconjunto selectivo del nivel 2** en las áreas de mayor riesgo (autenticación, sesión, control de acceso, datos personales y archivos digitales). No hay certificación: el estándar se usa como criterio objetivo (RC16).

> Los controles se identifican como `CTL-NN` (el prefijo `SEG` pertenece a la spec de seguridad transversal). Se agrupan por capítulo del ASVS; antes de planificar una spec, se enlazan los números exactos de requisito del ASVS que le aplican y se verifican contra el texto del estándar.

**Estado:** *Especificado* (hay requisito en una spec), *Decisión* (lo fija un AD), *Pendiente* (falta definir en un plan o en infraestructura). **Nivel:** L1 siempre; L2 cuando se indica.

## 1. Codificación, validación y lógica de negocio

| ID | Control | Nivel | Dónde se especifica | Verificación | Estado |
| :--- | :--- | :---: | :--- | :--- | :---: |
| **CTL-01** | Toda entrada se valida en el servidor (tipo, longitud, formato, rango). | L1 | SEG-01 | Pruebas unitarias y de integración | Especificado |
| **CTL-02** | Toda salida se codifica según su contexto; el contenido de usuario nunca se interpreta como código. | L1 | SEG-02, ASI-12 | Pruebas E2E y revisión estática | Especificado |
| **CTL-03** | Las consultas a la base de datos usan parámetros; no se arma SQL con texto del usuario. | L1 | Plan de cada servicio | Revisión estática y pruebas | Pendiente |
| **CTL-04** | Los flujos de negocio sensibles (reservas, descargas, pagos) tienen límites y son idempotentes. | L2 | RF28, SEL-09, SEL-48, PAG-04, BIB-15, CAR-49, CAR-62 a CAR-66, PED-45 | Pruebas de concurrencia y carga | Especificado |

## 2. Frontend web

| ID | Control | Nivel | Dónde se especifica | Verificación | Estado |
| :--- | :--- | :---: | :--- | :--- | :---: |
| **CTL-05** | Política de contenido restrictiva, transporte seguro obligatorio, no adivinar el tipo de contenido y política de referencia limitada. | L1 | WEB-18, AD26 | Prueba E2E de cabeceras y escáner | Especificado |
| **CTL-06** | Los formularios llevan protección contra falsificación entre sitios. | L1 | WEB-05 | Prueba E2E | Especificado |
| **CTL-07** | Los scripts de terceros se limitan; el de la pasarela se permite solo en la página de pago, con orígenes exactos por directiva y sin SRI (el script de Mercado Pago cambia sin aviso: riesgo residual AM54). | L2 | AD26 | Revisión de la política | Decisión |

## 3. API y servicios web

| ID | Control | Nivel | Dónde se especifica | Verificación | Estado |
| :--- | :--- | :---: | :--- | :--- | :---: |
| **CTL-08** | Cada servicio valida la firma, la vigencia y el rol de la credencial en cada solicitud. | L1 | IDE-10, AD22 | Pruebas de integración | Especificado |
| **CTL-09** | Los errores usan un formato uniforme sin trazas ni datos internos. | L1 | SEG-03 | Pruebas de contrato | Especificado |
| **CTL-10** | Las rutas incluyen la versión del contrato (`/api/<servicio>/v1/...`). | L1 | RNF28 | Prueba de arquitectura | Especificado |
| **CTL-11** | Los esquemas aceptan solo los campos esperados (sin asignación masiva). | L2 | Plan de cada servicio | Pruebas de contrato | Pendiente |

## 4. Manejo de archivos

| ID | Control | Nivel | Dónde se especifica | Verificación | Estado |
| :--- | :--- | :---: | :--- | :--- | :---: |
| **CTL-12** | Los archivos digitales viven en un almacén privado y se entregan con URL firmada de corta duración. | L1 | BIB-04, BIB-14, AD19, AD20 | Pruebas de integración | Especificado |
| **CTL-13** | Los archivos de los usuarios (si los hubiera) no se ejecutan ni se sirven desde un origen con permisos. | L1 | Fuera de alcance hoy | — | No aplica |
| **CTL-14** | Las portadas y los archivos digitales se validan por tipo (según su contenido) y tamaño, y se guarda su huella, antes de publicarse. | L1 | CAT-16 | Pruebas | Especificado |

## 5. Autenticación

| ID | Control | Nivel | Dónde se especifica | Verificación | Estado |
| :--- | :--- | :---: | :--- | :--- | :---: |
| **CTL-15** | Política de contraseñas: mínimo 10 caracteres, fuera de listas comunes o filtradas, sin reglas de composición. | L1 | IDE-15, RNF15 | Pruebas unitarias | Especificado |
| **CTL-16** | Las contraseñas se almacenan con función de resumen robusta y sal; nunca en claro. | L1 | IDE-09, RNF18 | Inspección y pruebas | Especificado |
| **CTL-17** | Bloqueo temporal tras 5 fallos en 15 minutos; respuestas que no revelan si la cuenta existe. | L1 | SEG-06, IDE-03 | Pruebas de integración | Especificado |
| **CTL-18** | Recuperación con código de un solo uso, vigencia corta y límite de intentos; al restablecer se cierran todas las sesiones. | L1 | IDE-17 a IDE-19 | Pruebas de integración | Especificado |
| **CTL-19** | Segundo factor (TOTP) obligatorio para el personal y opcional para el cliente. | L2 | IDE-20, IDE-37, AD22 | Pruebas de integración | Especificado |
| **CTL-20** | Las claves y los secretos de servicio salen del entorno, no del código. | L1 | SEG-11, PAG-12 | Detección de secretos en CI | Especificado |

## 6. Gestión de sesión y credenciales

| ID | Control | Nivel | Dónde se especifica | Verificación | Estado |
| :--- | :--- | :---: | :--- | :--- | :---: |
| **CTL-21** | La cookie de sesión es `HttpOnly`, `Secure` y `SameSite`; la credencial no llega al navegador. | L1 | WEB-04, WEB-19 | Prueba E2E | Especificado |
| **CTL-22** | La credencial de acceso dura 15 minutos y la renovación 7 días, revocable al cerrar sesión o desactivar al usuario; la sesión web vence a los 30 minutos sin uso y tiene un máximo absoluto (7 días clientes, 8 h personal). | L1 | IDE-02, IDE-08, IDE-14, WEB-27, AD22 | Pruebas de integración | Especificado |
| **CTL-23** | Cambiar el rol invalida las credenciales vigentes en la siguiente renovación. | L2 | `identidad-seguridad` §6 | Prueba de integración | Especificado |

## 7. Autorización

| ID | Control | Nivel | Dónde se especifica | Verificación | Estado |
| :--- | :--- | :---: | :--- | :--- | :---: |
| **CTL-24** | El alcance por sucursal se comprueba en la Aplicación de cada caso de uso, no solo en el controlador. | L1 | RNF05, AUD-05, CAR-48 | Pruebas unitarias y de integración | Especificado |
| **CTL-25** | Un recurso ajeno responde igual que uno inexistente cuando revelar su existencia sería una fuga. | L2 | Plan de cada servicio, CAR-44 | Pruebas de integración | Pendiente |
| **CTL-26** | Las funciones administrativas exigen rol y segundo factor. | L1 | IDE-20, WEB-02, CAR-48 | Pruebas de integración | Especificado. **Excepción acotada (DD-72, `transversal-carga-inicial`):** las órdenes de operación `cargar-catalogo` y `cargar-stock` actúan con la identidad de operación «carga inicial» (rol de administración central, sin sesión ni segundo factor); solo la construyen esas dos órdenes, que exigen el acceso a las cuentas de base del servicio, y las Api la rechazan si llega en una credencial. |
| **CTL-39** *(v0.1.6)* | La dirección de entrega con provincia, distrito y código postal se valida en el servidor contra un catálogo estático, se guarda por nombre canónico (sin ubigeo), se anonimiza con el contacto y no sale en registros, auditoría ni errores. | L1 | CAR-51 a CAR-54, CAR-57, CAR-60, CAR-61, PED-32 a PED-34, PAG-27, ENV-17 | Pruebas unitarias y de integración | Implementado en v0.1.6. La región se conserva tras anonimizar solo como dato grueso (finalidad: reservas y estadística de entrega por región, Ley 29733); el catálogo tiene fuente, fecha y huella (`07-operacion-segura` §3.3) y atribución CC BY 4.0 en `NOTICE`. |

## 8. Criptografía y comunicación segura

| ID | Control | Nivel | Dónde se especifica | Verificación | Estado |
| :--- | :--- | :---: | :--- | :--- | :---: |
| **CTL-27** | TLS 1.2 o superior hacia el exterior; HSTS. | L1 | RNF06, RNF18, AD13 | Escáner de configuración | Decisión |
| **CTL-28** | Respaldos y volúmenes cifrados, con la clave fuera de la VM, del repositorio y del almacén de respaldos. | L2 | RNF18, AD27, PLA-09, PLA-15, PLA-16, PLA-17 | Inspección y ensayo de restauración | Especificado |
| **CTL-29** | La firma de las credenciales usa una clave que solo posee Identidad, rota cada 90 días y se guarda fuera del repositorio. | L2 | IDE-35, IDE-36, AD22; custodia fijada en `03-autenticacion-y-autorizacion.md` §6 y `infra/respaldos/custodia.md` §3 | Pruebas de integración y revisión | Especificado |

## 9. Configuración y protección de datos

| ID | Control | Nivel | Dónde se especifica | Verificación | Estado |
| :--- | :--- | :---: | :--- | :--- | :---: |
| **CTL-30** | Las bases de datos no tienen puertos expuestos a Internet; los paneles de n8n y Evolution API tampoco. | L1 | RNF06, AM22 | Escaneo de puertos | Decisión |
| **CTL-31** | Contenedores sin privilegios, con límites de memoria y `healthcheck`. | L2 | RNF19, PLA-27 | Verificación automática del lanzamiento | Especificado |
| **CTL-32** | No se guardan datos de tarjeta ni se registran datos sensibles. | L1 | PAG-02, SEG-10, NOT-07, NOT-12, NOT-13, NOT-14, NOT-16 | Revisión y pruebas | Especificado |
| **CTL-33** | Los datos personales tienen inventario, base legal, retención y borrado o anonimización. | L2 | RNF23, AUD-11, IDE-28, IDE-47, IDE-69, IDE-89 y los receptores PED-33, PED-34, ENV-15, DEV-24, DEV-27, PAG-26, PAG-27, BIB-25, BIB-26, BIB-29, CAR-33, CAR-34, REC-17, REC-20, REC-21, REC-22, REC-25, REC-26, REC-30, SEL-34, SEL-35 | Inspección documental | Especificado (las ocho specs receptoras y su retención de 2 años están Approved desde el 2026-11-13; las decisiones están en progress/decisiones-previas-al-plan.md); **Libro de Reclamaciones implementado** con el vínculo por cuenta (REC-20 a REC-26 y REC-30: `cuenta_id` opaco, anonimización que lo desvincula, cursor de la vinculación inicial acotado a dos años; T24 a T36), con las pruebas de PostgreSQL real escritas y pendientes de su corrida |

## 10. Código seguro, registro y manejo de errores

| ID | Control | Nivel | Dónde se especifica | Verificación | Estado |
| :--- | :--- | :---: | :--- | :--- | :---: |
| **CTL-34** | Las dependencias tienen versión fija y se escanean; el repositorio genera un inventario de componentes (SBOM) y se detectan secretos en cada cambio. | L1 | RNF19, PLA-07, PLA-08, PLA-26, PLA-28 | CI | Especificado |
| **CTL-35** | Se registran ingresos fallidos, accesos denegados, límites excedidos y cambios de rol, sin datos sensibles. | L1 | AUD-05, AUD-10, AUD-28, AUD-33, AUD-37, SEG-08, SEG-10 | Pruebas | Especificado |
| **CTL-36** | Ante un error inesperado el sistema niega, no deja efectos parciales y no filtra detalles. | L1 | SEG-04, AD25 | Pruebas | Especificado |
| **CTL-37** | Hay alertas ante umbrales de accesos denegados o ingresos fallidos. | L2 | SEG-09 | Pruebas | Especificado |
| **CTL-38** | Las integraciones validan firma o secreto, formato de respuesta y tiempos de espera. | L1 | SEG-12 a SEG-14 | Pruebas de integración | Especificado |

## 11. Resumen

| Estado | Cantidad |
| :--- | :---: |
| Especificado | 28 |
| Decisión | 3 |
| Pendiente | 6 |
| No aplica | 1 |

Los controles *Pendiente* se resuelven en los planes de las specs afectadas o en las tareas de infraestructura y CI. Ninguno bloquea la aprobación de una spec; sí bloquea el paso de esa spec a **Done**.
