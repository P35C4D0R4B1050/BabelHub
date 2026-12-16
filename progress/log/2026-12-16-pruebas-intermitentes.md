# 2026-12-16 — Pruebas intermitentes (rama `claude/nervous-wiles-4f83c9`)

## Qué se hizo

| Prueba o guion | Causa demostrada | Corrección |
| :--- | :--- | :--- |
| `IndicadoresDeLaWebTests` (AC-KPI-23) | Medía tiempo real y repartía los grupos al grupo de hilos (4,5 s en el corredor de GitHub). | `TimeProvider` opcional en el caso de uso; las dos pruebas del plazo avanzan un reloj manual. Con un defecto introducido a propósito (lista sin límite propio, o plazo que empieza tras la lista) fallan. |
| `RepositoriosDeRegistrosTests.LosFiltros…` (dos servicios) | El instante «propio» de cada prueba llevaba un azar de hasta 347 días: los rangos se pisaban (~3 % por corrida). Forzando la coincidencia falla solo esa. | Franjas fijas de 30 días. |
| `ApiDeBusquedaDeTraslados` (400) | El `traceId` al azar contiene «abc» de vez en cuando. | Valor de prueba sin letras hexadecimales. |
| `ApiDeBusquedaDeTraslados` (429) | 101 solicitudes no caben en la ventana de un minuto en un equipo lento (reproducido con 0,65 s por solicitud). | Comprueba en la base que las sugerencias no anotan cupo general y siembra 99 eventos; la 100.ª pasa y la 101.ª no. |
| `CargaDelAcumuladoTests` | `55P03: lock timeout` (1 s de producción) con la CPU de PostgreSQL recortada. | Corre en la colección sin paralelismo. |
| `RegistroDeSupresionesEnObjetos…MasDeUnaPagina` | 1010 subidas a la vez: «The service is unavailable» (reproducido con la CPU del almacén recortada). | 16 en paralelo. |
| `InstanciaDeContadores…ExpiraAntesDeLas24Horas` | Una clave de pocos segundos de otra prueba vence entre listarla y medirla. | `PTTL`: -2 (ya no existe) no cuenta como «sin caducidad». |
| `MotorDeLimitesRedis…DiezFallos…` | 0,65 s de margen en tiempo real. | Ventana y bloqueo al doble, contando desde la décima reserva (2,8 s de margen). |
| Restauraciones (flujo `operacion`) | `apk add tar` en cada contenedor, con el error oculto. | Imagen derivada construida una vez por corrida. |
| `Un_identificador…_un_GUID…_no_se_redactan` | **Defecto del producto:** ~0,28 % de los GUID se redactaban como tarjeta en la auditoría. | El redactor no examina GUID canónicos con letras; una tarjeta junto a un GUID se sigue redactando. |
| `verificar-endurecimiento.sh` | `ps \| grep -q` con `pipefail`: **fallaba abierto** (50 de 50 con salida larga). | Captura sin tubería, con prueba. |
| `LiberarAlQuitar…_el_mismo_libro_a_la_vez` (nueva, hallada en la batería) | Cada intento buscaba la línea antes de eliminarla; el que llegaba tarde ya no la encontraba. | La línea se busca una vez: las ocho eliminaciones compiten de verdad. |
| `RestablecimientoDesdeLaConsolaTests` (nueva, hallada en la batería) | Confirmaba el segundo factor con el código del paso anterior; si el servidor cambiaba de paso, «codigo-invalido». | Código del paso actual. |
| E2E `pago`, `pago-mercadopago` | Tres navegadores comparten el stock de una siembra. | `tests/e2e/entorno/correr-por-navegador.sh` (no probado contra el entorno real). |

Ya estaban corregidas antes: `TrabajoDeUmbralesDeAlertaTests`, la carrera de entrega y expiración de reservas y `DependenciasExternasTests` del proveedor de lenguaje.

## Verificación

- Con la CPU ocupada en los 12 núcleos: unitarias tocadas 30 de 30 corridas y clases de integración estabilizadas 8 de 8 (91 pruebas).
- Primera batería como la de `ci`: 2 fallos, las dos carreras «nuevas» de la tabla. Segunda, ya corregidas: todo en verde (integración 5936 y 8 omitidas sin credenciales, unitarias 9083, arquitectura 307, herramientas 63). Compilación con `-warnaserror` sin advertencias; SpecCheck sin avisos.
- Restauraciones (30) y endurecimiento de VM-AUX (87), en verde. `HumoDeImagenes` y el resto del flujo `operacion` no se corrieron.

## Decisiones

- No se agregaron reintentos. El único tiempo que creció es el de la ventana de 10 fallos, porque el margen era menor que el de 1,5 s que ya se exigía a las demás.
- El cambio del redactor toca un control de privacidad (AC-AUD-05): se acotó a GUID sueltos 8-4-4-4-12 con alguna letra.

## Pendiente / siguiente

- E2E y WebKit sin ejecutar: `npm install` necesita permiso. Sigue sin explicar `gestion-de-pedidos` en WebKit (30 s) y la primera compra en un entorno recién creado (clave de verificación del Inventario).
- Sin causa demostrada: `ArranqueSeguroEcommerceTests` (una vez, con carga). Fuera de `ci`: `HumoDeImagenesTests` (contención de Docker) y el escáner de secretos por tiempo en Windows.
