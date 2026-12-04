# Guía del spike de Mercado Pago (Perú): CSP, tarjeta, Yape y consulta por referencia

Para la **persona responsable**. Unos 20 minutos. Es una prueba **desechable** (no entra al repositorio) que resuelve lo que la investigación (`docs/02-arquitectura-de-software/08-investigacion-pasarela-mercado-pago.md`) dejó «sin confirmar» y que bloquea la spec: qué CSP exige el Brick, si el Card Payment Brick sirve con la API de Orders en Perú, qué campos entrega, cómo funciona Yape y si se puede consultar un pago por `external_reference`.

**Regla de oro:** la Public Key y el Access Token **nunca** se pegan en el chat, el repositorio ni capturas. Solo viven en las variables de tu sesión de PowerShell.

## 1. Preparar

El arnés está fuera del repositorio: `C:\Users\Darhain\AppData\Local\Claude-Data\claude_pzs8sxrjxfjjc\side-session-notes\local_ac94c0ed-d2c9-4dfa-99a7-4f4d81060a0e\mp-spike\spike.mjs` (Node, sin dependencias). Usa credenciales de **prueba** de Perú de la aplicación «BabelHub-Checkout-API».

```powershell
$env:MP_PUBLIC_KEY = Read-Host "Public Key de prueba"
$t = Read-Host "Access Token de prueba" -AsSecureString
$env:MP_ACCESS_TOKEN = [System.Net.NetworkCredential]::new("", $t).Password
```

```powershell
node "C:\Users\Darhain\AppData\Local\Claude-Data\claude_pzs8sxrjxfjjc\side-session-notes\local_ac94c0ed-d2c9-4dfa-99a7-4f4d81060a0e\mp-spike\spike.mjs"
```

Abre `http://localhost:8099/` en Chrome con la consola del navegador abierta. La página usa una CSP **solo informativa** (como la de `/checkout/pago`, más `https://sdk.mercadopago.com` en scripts): cada violación se imprime en la terminal como `CSP {...}`.

## 2. Qué probar y qué copiar al chat

Copia **solo** lo marcado (nunca tokens ni la clave):

1. **CSP:** todas las líneas `CSP {...}` de la terminal tras montar el Brick (directiva y host bloqueado).
2. **Tarjeta aprobada:** Visa de prueba `4009 1753 3280 6176`, vencimiento 11/30, CVV 123, titular `APRO`, documento `123456789`. Copia la línea `CAMPOS del Brick`, y el resultado (`http`, `status`, `status_detail`).
3. **Tarjeta rechazada:** repite con titular `OTHE` y copia el resultado.
4. **Si la API de Orders falla** (error de campos o 4xx): abre `http://localhost:8099/?api=payments` y repite el paso 2; copia ambos resultados.
5. **Yape:** celular `111111111`, OTP `123456`; copia el resultado. Luego `…112` y `…113` si quieres ver rechazos.
6. **Consulta por referencia:** con un `external_reference` impreso (`spike-xxxx`), abre `http://localhost:8099/consultar?ref=spike-xxxx` y copia las líneas `CONSULTA` (¿alguna de las dos rutas devuelve el pago?).
7. **Aplicación:** si el Brick no monta o da error de credenciales, di si la aplicación creada es de tipo «Checkout Bricks» o «Checkout API», y si hace falta crear otra.

## 3. Al terminar

```powershell
Remove-Item Env:MP_PUBLIC_KEY, Env:MP_ACCESS_TOKEN
```

Para apagar el servidor: `Ctrl+C`. Sin webhooks: no registres ninguna URL todavía.
