# 2026-12-04 — Liberar lo que sale del carrito (rama `claude/nervous-khayyam-e28e03`, sin commit)

## Qué se pidió

Producción mostraba stock reservado (panel de indicadores y ficha) con el carrito ya vacío: una reserva de 9 unidades seguía hasta que otra compra la reemplazaba. Investigar si era un defecto o el diseño y, de serlo, corregirlo respetando las capas y la concurrencia.

## Qué se hizo

- Diagnóstico con servicios reales (entorno propio `bhstock`, puertos 8490 a 8492 y 8495): es el diseño de D20 y D21 más un hueco de la spec. No hay caché; la reserva dura 15 minutos y el barrido del Inventario corre cada 30 s.
- La persona respondió «sí, procede» a: liberar de inmediato lo que sale del carrito, conservar lo demás y arreglar el aviso «No pudimos reservar tus libros» del primer intento tras vencer la reserva. Bajar una cantidad quedó fuera.
- Specs: `ecommerce-carrito-checkout` (CAR-62 a CAR-66, AC-CAR-53 a AC-CAR-63, D24, plan §13, T78 a T83) e `inventario-seleccion-fuente` (SEL-48 a SEL-50, AC-SEL-54 a AC-SEL-58, T46), cuatro rondas de los tres revisores.
- Código: `Checkout` (`LineasQueSalieronDelCarrito`, `QuitarLineasLiberadas`, `AbortarPasoAlPago` desde `en_edicion`), `LiberadorDeLineasQuitadas` y `LiberarLineasQuitadas` (Pagos responde antes de toda liberación), gancho posterior a la transacción en `EliminarLinea`, `IniciarCheckout` que intenta lo pendiente, reintento único de `PasarAlPago` con la reserva ya no vigente, `LiberarLineas` en el puerto del Inventario y su adaptador REST, consulta del trabajo con índice parcial y el trabajo cada minuto. Sin columnas ni cambios de contrato.

## Pruebas

Ver `specs/ecommerce-carrito-checkout/verificacion.md`. Unitarias, de integración con PostgreSQL y de concurrencia en el Inventario; verificación real con los servicios locales.

## Pendiente

- **Las specs siguen en Draft.** Ronda 4 (2026-12-08, autorizada por la persona): el Inventario queda sin Bloqueantes ni Importantes en los tres revisores; Carrito tenía un Importante (CAR-65 no se cumplía tras volver al checkout con otro libro añadido), ya corregido con prueba primero y sin revisar de nuevo. Falta una ronda 5, que necesita autorización; el Inventario no se aprueba solo porque `SpecCheck` exige cero avisos y Carrito sigue en Draft.
- La confirmación de la persona para el commit (sin push).
- Desplegar en la v0.1.8 (sin prisa).

## Batería completa (2026-12-08, tras el arreglo de la ronda 4)

`dotnet test BabelHub.sln` terminó con todos los proyectos en verde salvo integración: 6480 correctas, 8 omitidas y 5 fallos en 1 h 52 min (alertas y reclamaciones concurrentes, resumen de traslados, carga del acumulado por `lock timeout` y el escáner de secretos por plazo). Ninguno toca Carrito ni Reservas; los cinco, y el de almacenamiento de objetos de una corrida anterior, pasan al repetirlos solos (7 de 7). La puerta pide una corrida completa en verde: falta repetirla con la máquina libre.

## Cierre (2026-12-09)

- Ronda 5 acotada (autorizada por la persona el 2026-12-08): los tres revisores sin Bloqueantes ni Importantes en ambas specs; Menores nuevos en `progress/hallazgos.md`.
- Antes de la ronda, al avanzar la rama a `main` se encontró un hueco (la liberación pendiente se perdía si «Ir al pago» llegaba con el total anterior); `PrepararPasoAlPago` ahora llama a `ProcesarSinFallar` antes de su transacción, con prueba.
- Batería completa: todos los proyectos en verde; integración 6489 superadas y 8 omitidas en la segunda pasada (la primera dio un solo fallo de carga, `UnOrigenQueRotaTresMilHuellas…`, que pasa sola).
- Aprobadas por delegación `inventario-seleccion-fuente` y `ecommerce-carrito-checkout` (spec y plan; cuatro filas en `progress/aprobaciones.md`). La huella del plan incluye la línea `estado:` de `plan.md`, así que se registró con el estado ya en Planned.
