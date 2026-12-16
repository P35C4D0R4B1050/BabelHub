# checkout-con-asistente

Checkout de la tienda (carrito y pantalla del checkout, 5/s) sin y con 50 clientes consultando al asistente con el simulado lento; p95 con el asistente < 3 s y ≤ max(1 s, 5 × base) (AC-ASI-19, ASI-20).

Resultado: **CUMPLE todos los umbrales** — duración de la prueba: 162 s

| Métrica | Valores | Umbrales |
| :--- | :--- | :--- |
| `consultas_al_asistente{estado:403}` | cuenta 0 | OK `count>=0` |
| `consultas_al_asistente{estado:400}` | cuenta 0 | OK `count>=0` |
| `consultas_al_asistente{estado:200}` | cuenta 0 | OK `count>=0` |
| `consultas_al_asistente{estado:504}` | cuenta 0 | OK `count>=0` |
| `iterations` | cuenta 1142 |  |
| `consultas_al_asistente{estado:500}` | cuenta 0 | OK `count>=0` |
| `asistente_ocupado` | cuenta 506 | OK `count>0` |
| `consultas_al_asistente` | cuenta 540 | OK `count>0` |
| `consultas_al_asistente{estado:429}` | cuenta 18 | OK `count>=0` |
| `http_req_duration` | p95 184.0 ms, mediana 53.9 ms |  |
| `checks{grupo:checkout}` | tasa 100.00 % | OK `rate>0.99` |
| `asistente_duracion_con_plazo` | p95 30221.4 ms, mediana 30047.2 ms | OK `max<35000` |
| `consultas_al_asistente{estado:0}` | cuenta 0 | OK `count>=0` |
| `consultas_al_asistente{estado:422}` | cuenta 0 | OK `count>=0` |
| `http_req_failed{grupo:checkout}` | tasa 0.00 % | OK `rate<0.01` |
| `vus_max` |  |  |
| `consultas_al_asistente{estado:503}` | cuenta 522 | OK `count>=0` |
| `http_req_failed` | tasa 27.08 % |  |
| `http_reqs` | cuenta 1994 |  |
| `checkout_tienda{fase:base}` | p95 125.0 ms, mediana 96.0 ms | OK `p(95)>=0` |
| `asistente_plazo_vencido` | cuenta 15 | OK `count>0` |
| `checkout_tienda{fase:con-asistente}` | p95 168.0 ms, mediana 108.0 ms | OK `p(95)<3000` |

Aserción relativa: p95 con el asistente 168.0 ms frente a la base 125.0 ms; tope max(1 s, 5 × base) = 1000.0 ms → **CUMPLE**.
