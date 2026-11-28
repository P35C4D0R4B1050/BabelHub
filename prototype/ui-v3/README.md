# Prototipo v3 de BabelHub

Prototipo **para aprobar** la nueva identidad visual antes de llevarla a la aplicación (versión siguiente a `v0.1.3`). Es HTML estático con datos ficticios: no forma parte de la solución .NET. Parte de `prototype/ui-v2/` (estructura, celdas del catálogo, animaciones y muestrario de la portada) y refleja todo lo que `v0.1.3` agregó (venta por sucursal, costos de envío, ayudas de contraseña, QR, acceso del personal). La segunda vuelta (28-nov) agregó el logotipo vectorizado de la imagen autorizada, el buscador común de tablas y listas, los actores que faltaban (encargado de sucursal, traslados de logística, sucursales y rutas), los indicadores y los comprobantes de demostración de `v0.1.4`; ver «Segunda vuelta».

## Cómo abrirlo

No necesita construirse: el CSS compilado está versionado.

```bash
node prototype/ui-v3/fuente/servir.mjs 8083
```

Abre `http://127.0.0.1:8083/` (índice de pantallas) o `http://127.0.0.1:8083/componentes.html`. El servidor es mínimo, sin dependencias, solo escucha en `127.0.0.1` y envía la **misma CSP estricta** que exige la aplicación (`script-src 'self'; style-src 'self'`): si algo estuviera en línea, el navegador lo bloquearía. También hay una configuración `prototipo-ui-v3` en `.claude/launch.json`. Con Python: `python -m http.server 8083 --directory prototype/ui-v3`.

- **Tema:** el selector de la cabecera (dispositivo, claro, oscuro). Sin elegir, manda la preferencia del sistema. En una URL, `?tema=oscuro` lo fija.
- **Estados:** cada pantalla muestra al pie «Otros estados de esta pantalla» (vacío, error, no disponible, sin permiso y los propios); en la aplicación aparece uno a la vez.
- **Formularios:** en el prototipo navegan con `GET` a la pantalla siguiente para poder recorrerlo; los nombres de campos son los de la aplicación, que conserva sus `action` y `method`.

### Regenerarlo

```bash
bash prototype/ui-v3/construir.sh
```

1. `fuente/construir.mjs` (Node, sin paquetes) escribe `pantallas/*.html`, `index.html`, `componentes.html`, el logotipo, el icono del sitio, los iconos y las portadas.
2. La CLI de Tailwind CSS 4.3.3 con daisyUI 5.7.50 compila `css/entrada.css` en `css/estilos.css`. Son **las mismas herramientas de la aplicación**, en `.herramientas/` (fuera de Git) y verificadas por su SHA-256 contra `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/Web/versiones.json`; si faltan, `bash scripts/construir-estilos.sh` las descarga y verifica.

### Revisarlo

```bash
node prototype/ui-v3/fuente/revisar.mjs --axe <ruta>/axe.min.js [--capturas <carpeta>]
```

Abre cada pantalla en Edge sin interfaz (protocolo CDP, sin dependencias) a 1280 y 375 px, en claro y oscuro, mide el desbordamiento horizontal, corre axe-core (WCAG 2.1 A y AA) y guarda capturas de página completa. axe-core no se versiona: se usó el 4.14.0 que trae el paquete NuGet `Deque.AxeCore.Commons` de las pruebas.

## Estructura

| Ruta | Contenido |
| :--- | :--- |
| `index.html` | Índice de todas las pantallas. |
| `componentes.html` | Marca (logotipo, símbolo e icono), tipografía, botones, campos (con error, deshabilitado y foco), contraseña, etiquetas, avisos, estados, libros, tabla, QR y pasos. |
| `pantallas/<identificador>.html` | Una por pantalla de los inventarios 13 y 14 (`claude/paquete-diseno`). |
| `css/entrada.css` | Hoja de entrada: los dos temas daisyUI (únicos colores), fuentes y componentes `bh-*`. |
| `css/estilos.css` | Hoja compilada (versionada). |
| `js/prototipo.js` | Mejoras progresivas: tema, máximo por sucursal, cantidad del carrito, imprimir, copiar enlace, «Sorpréndeme». |
| `js/buscador.js` | Buscador común de tablas y listas: autocompletado (combobox ARIA 1.2), filtros del embudo, filtros activos, conteo, paginación y estado vacío. Sin él, el formulario se envía por `GET`. |
| `js/contrasenas.js` | **Copia sin cambios** del de la aplicación (mostrar u ocultar, barra orientativa, coincidencia). |
| `img/logo.svg`, `img/simbolo.svg` (color del texto), `img/logo-claro.svg`, `img/logo-oscuro.svg`, `img/favicon.svg` | Logotipo vectorizado de `referencias/25-logotipo.webp`. Las páginas lo llevan una vez como `<symbol>` y lo usan con `<use>`. |
| `img/iconos/*.svg` | Iconos con `currentColor`, con los nombres de la aplicación y los nuevos. |
| `img/portadas/*.svg` | Portadas ilustradas propias. |
| `fuentes/` | Inter y DM Serif Display autoalojadas, con sus licencias. |
| `fuente/` | Generador (`construir.mjs` y módulos por área: `sucursal.mjs`, `indicadores.mjs`, `graficos.mjs`, `comprobantes.mjs`…), servidor, revisor y `vectorizar-logo.mjs` (escribe `logo-trazos.mjs`). |
| `capturas/` | Selección de capturas de página completa para la persona responsable (portada en las cuatro vistas; el resto, escritorio claro y teléfono oscuro). Son 60 archivos; el juego completo de 344 se regenera con `revisar.mjs --capturas`. |
| `referencias/` | Las dos imágenes de referencia del pedido (portada y logotipo). |

## Mapa pantalla → archivo

| Pantalla | Identificador | Archivo |
| :--- | :--- | :--- |
| **Tienda: descubrir** | | |
| Inicio | `tienda-inicio` | [pantallas/tienda-inicio.html](pantallas/tienda-inicio.html) |
| Catálogo | `tienda-catalogo` | [pantallas/tienda-catalogo.html](pantallas/tienda-catalogo.html) |
| Ficha del libro | `tienda-ficha` | [pantallas/tienda-ficha.html](pantallas/tienda-ficha.html) |
| El índice infinito | `tienda-indice-infinito` | [pantallas/tienda-indice-infinito.html](pantallas/tienda-indice-infinito.html) |
| **Tienda: comprar** | | |
| Carrito | `tienda-carrito` | [pantallas/tienda-carrito.html](pantallas/tienda-carrito.html) |
| Finalizar compra | `tienda-checkout` | [pantallas/tienda-checkout.html](pantallas/tienda-checkout.html) |
| El pago de tu compra (sin pasarela) | `tienda-pago` | [pantallas/tienda-pago.html](pantallas/tienda-pago.html) |
| Estado de tu pago | `tienda-pago-estado` | [pantallas/tienda-pago-estado.html](pantallas/tienda-pago-estado.html) |
| **Tienda: después de comprar** | | |
| Mis pedidos | `tienda-mis-pedidos` | [pantallas/tienda-mis-pedidos.html](pantallas/tienda-mis-pedidos.html) |
| Detalle del pedido | `tienda-pedido-detalle` | [pantallas/tienda-pedido-detalle.html](pantallas/tienda-pedido-detalle.html) |
| Seguimiento del envío | `tienda-pedido-envios` | [pantallas/tienda-pedido-envios.html](pantallas/tienda-pedido-envios.html) |
| Comprobante (imprimible) | `tienda-comprobante` | [pantallas/tienda-comprobante.html](pantallas/tienda-comprobante.html) |
| Devolver un pedido | `tienda-devolver` | [pantallas/tienda-devolver.html](pantallas/tienda-devolver.html) |
| Mis devoluciones | `tienda-devoluciones` | [pantallas/tienda-devoluciones.html](pantallas/tienda-devoluciones.html) |
| Detalle de devolución | `tienda-devolucion-detalle` | [pantallas/tienda-devolucion-detalle.html](pantallas/tienda-devolucion-detalle.html) |
| Mi biblioteca | `tienda-biblioteca` | [pantallas/tienda-biblioteca.html](pantallas/tienda-biblioteca.html) |
| **Tienda: Libro de Reclamaciones** | | |
| Libro de Reclamaciones | `tienda-libro-reclamaciones` | [pantallas/tienda-libro-reclamaciones.html](pantallas/tienda-libro-reclamaciones.html) |
| Constancia | `tienda-reclamacion-constancia` | [pantallas/tienda-reclamacion-constancia.html](pantallas/tienda-reclamacion-constancia.html) |
| Mis hojas | `tienda-mis-hojas` | [pantallas/tienda-mis-hojas.html](pantallas/tienda-mis-hojas.html) |
| Una hoja | `tienda-mi-hoja` | [pantallas/tienda-mi-hoja.html](pantallas/tienda-mi-hoja.html) |
| **Tienda: cuenta nueva** | | |
| Crear mi cuenta | `tienda-registro` | [pantallas/tienda-registro.html](pantallas/tienda-registro.html) |
| Verifica tu correo | `tienda-verificacion` | [pantallas/tienda-verificacion.html](pantallas/tienda-verificacion.html) |
| Recupera tu acceso | `tienda-recuperacion` | [pantallas/tienda-recuperacion.html](pantallas/tienda-recuperacion.html) |
| Contraseña nueva | `tienda-recuperacion-confirmar` | [pantallas/tienda-recuperacion-confirmar.html](pantallas/tienda-recuperacion-confirmar.html) |
| Listo | `tienda-registro-listo` | [pantallas/tienda-registro-listo.html](pantallas/tienda-registro-listo.html) |
| **Comunes: ingreso** | | |
| Ingresar | `comun-ingreso` | [pantallas/comun-ingreso.html](pantallas/comun-ingreso.html) |
| Segundo factor | `comun-ingreso-segundo-factor` | [pantallas/comun-ingreso-segundo-factor.html](pantallas/comun-ingreso-segundo-factor.html) |
| Configurar segundo factor | `comun-ingreso-configurar-segundo-factor` | [pantallas/comun-ingreso-configurar-segundo-factor.html](pantallas/comun-ingreso-configurar-segundo-factor.html) |
| Contraseña temporal | `comun-ingreso-contrasena-temporal` | [pantallas/comun-ingreso-contrasena-temporal.html](pantallas/comun-ingreso-contrasena-temporal.html) |
| Códigos de respaldo | `comun-ingreso-codigos-de-respaldo` | [pantallas/comun-ingreso-codigos-de-respaldo.html](pantallas/comun-ingreso-codigos-de-respaldo.html) |
| **Comunes: Mi cuenta** | | |
| Resumen | `comun-cuenta-resumen` | [pantallas/comun-cuenta-resumen.html](pantallas/comun-cuenta-resumen.html) |
| Mis datos | `comun-cuenta-datos` | [pantallas/comun-cuenta-datos.html](pantallas/comun-cuenta-datos.html) |
| Segundo factor | `comun-cuenta-segundo-factor` | [pantallas/comun-cuenta-segundo-factor.html](pantallas/comun-cuenta-segundo-factor.html) |
| Códigos nuevos | `comun-cuenta-codigos` | [pantallas/comun-cuenta-codigos.html](pantallas/comun-cuenta-codigos.html) |
| Correo | `comun-cuenta-correo` | [pantallas/comun-cuenta-correo.html](pantallas/comun-cuenta-correo.html) |
| Avisos | `comun-cuenta-avisos` | [pantallas/comun-cuenta-avisos.html](pantallas/comun-cuenta-avisos.html) |
| Mis datos personales | `comun-cuenta-solicitudes` | [pantallas/comun-cuenta-solicitudes.html](pantallas/comun-cuenta-solicitudes.html) |
| Cancelar mi cuenta | `comun-cuenta-cancelacion` | [pantallas/comun-cuenta-cancelacion.html](pantallas/comun-cuenta-cancelacion.html) |
| **Comunes: información y estados** | | |
| Aceptar textos | `comun-aceptar-textos` | [pantallas/comun-aceptar-textos.html](pantallas/comun-aceptar-textos.html) |
| Texto legal | `comun-texto-legal` | [pantallas/comun-texto-legal.html](pantallas/comun-texto-legal.html) |
| Contacto | `comun-contacto` | [pantallas/comun-contacto.html](pantallas/comun-contacto.html) |
| Verificación de comprobante (la abre el QR) | `comun-comprobante-verificacion` | [pantallas/comun-comprobante-verificacion.html](pantallas/comun-comprobante-verificacion.html) |
| Error | `comun-estado-error` | [pantallas/comun-estado-error.html](pantallas/comun-estado-error.html) |
| Sin permiso | `comun-estado-sin-permiso` | [pantallas/comun-estado-sin-permiso.html](pantallas/comun-estado-sin-permiso.html) |
| No disponible | `comun-estado-no-disponible` | [pantallas/comun-estado-no-disponible.html](pantallas/comun-estado-no-disponible.html) |
| **Gestión: administración** | | |
| Indicadores | `admin-indicadores` | [pantallas/admin-indicadores.html](pantallas/admin-indicadores.html) |
| Catálogo nacional | `admin-catalogo` | [pantallas/admin-catalogo.html](pantallas/admin-catalogo.html) |
| Nueva obra | `admin-obra-nueva` | [pantallas/admin-obra-nueva.html](pantallas/admin-obra-nueva.html) |
| Obra | `admin-obra` | [pantallas/admin-obra.html](pantallas/admin-obra.html) |
| Ingresos de mercadería | `admin-ingresos-de-edicion` | [pantallas/admin-ingresos-de-edicion.html](pantallas/admin-ingresos-de-edicion.html) |
| Sucursales y rutas | `admin-sucursales` | [pantallas/admin-sucursales.html](pantallas/admin-sucursales.html) |
| Pedidos | `admin-pedidos` | [pantallas/admin-pedidos.html](pantallas/admin-pedidos.html) |
| Detalle del pedido | `admin-pedido-detalle` | [pantallas/admin-pedido-detalle.html](pantallas/admin-pedido-detalle.html) |
| Operaciones fallidas | `admin-operaciones-fallidas` | [pantallas/admin-operaciones-fallidas.html](pantallas/admin-operaciones-fallidas.html) |
| Comprobantes | `admin-comprobantes` | [pantallas/admin-comprobantes.html](pantallas/admin-comprobantes.html) |
| Comprobante (gestión) | `admin-comprobante` | [pantallas/admin-comprobante.html](pantallas/admin-comprobante.html) |
| Devoluciones | `admin-devoluciones` | [pantallas/admin-devoluciones.html](pantallas/admin-devoluciones.html) |
| Reportes de archivos | `admin-devoluciones-reportes` | [pantallas/admin-devoluciones-reportes.html](pantallas/admin-devoluciones-reportes.html) |
| Detalle de devolución | `admin-devolucion-detalle` | [pantallas/admin-devolucion-detalle.html](pantallas/admin-devolucion-detalle.html) |
| Reembolsos pendientes | `admin-reembolsos` | [pantallas/admin-reembolsos.html](pantallas/admin-reembolsos.html) |
| Costos de envío | `admin-costos-de-envio` | [pantallas/admin-costos-de-envio.html](pantallas/admin-costos-de-envio.html) |
| Ayudas de la biblioteca | `admin-ayudas-de-biblioteca` | [pantallas/admin-ayudas-de-biblioteca.html](pantallas/admin-ayudas-de-biblioteca.html) |
| Biblioteca del cliente | `admin-biblioteca-de-cliente` | [pantallas/admin-biblioteca-de-cliente.html](pantallas/admin-biblioteca-de-cliente.html) |
| Hojas de reclamación | `admin-reclamaciones` | [pantallas/admin-reclamaciones.html](pantallas/admin-reclamaciones.html) |
| Detalle de hoja | `admin-reclamacion-detalle` | [pantallas/admin-reclamacion-detalle.html](pantallas/admin-reclamacion-detalle.html) |
| Usuarios y roles | `admin-usuarios` | [pantallas/admin-usuarios.html](pantallas/admin-usuarios.html) |
| Solicitudes de datos | `admin-solicitudes-de-datos` | [pantallas/admin-solicitudes-de-datos.html](pantallas/admin-solicitudes-de-datos.html) |
| Detalle de solicitud | `admin-solicitud-detalle` | [pantallas/admin-solicitud-detalle.html](pantallas/admin-solicitud-detalle.html) |
| Auditoría | `admin-auditoria` | [pantallas/admin-auditoria.html](pantallas/admin-auditoria.html) |
| Alertas de seguridad | `admin-alertas` | [pantallas/admin-alertas.html](pantallas/admin-alertas.html) |
| **Gestión: encargado de sucursal** | | |
| Resumen | `sucursal-resumen` | [pantallas/sucursal-resumen.html](pantallas/sucursal-resumen.html) |
| Inventario | `sucursal-inventario` | [pantallas/sucursal-inventario.html](pantallas/sucursal-inventario.html) |
| Ajustes (ajustar e historial) | `sucursal-ajustes` | [pantallas/sucursal-ajustes.html](pantallas/sucursal-ajustes.html) |
| Pedidos de recojo | `sucursal-pedidos-de-recojo` | [pantallas/sucursal-pedidos-de-recojo.html](pantallas/sucursal-pedidos-de-recojo.html) |
| Detalle (sucursal) | `sucursal-pedido-detalle` | [pantallas/sucursal-pedido-detalle.html](pantallas/sucursal-pedido-detalle.html) |
| Devoluciones de impresos | `sucursal-devoluciones` | [pantallas/sucursal-devoluciones.html](pantallas/sucursal-devoluciones.html) |
| Detalle (sucursal) | `sucursal-devolucion-detalle` | [pantallas/sucursal-devolucion-detalle.html](pantallas/sucursal-devolucion-detalle.html) |
| Traslados (entrantes y salientes) | `sucursal-traslados` | [pantallas/sucursal-traslados.html](pantallas/sucursal-traslados.html) |
| Pedir mercadería | `sucursal-traslado-nuevo` | [pantallas/sucursal-traslado-nuevo.html](pantallas/sucursal-traslado-nuevo.html) |
| Indicadores de la sucursal | `sucursal-indicadores` | [pantallas/sucursal-indicadores.html](pantallas/sucursal-indicadores.html) |
| **Gestión: logística** | | |
| Traslados nacionales | `logistica-traslados` | [pantallas/logistica-traslados.html](pantallas/logistica-traslados.html) |
| Envíos | `logistica-envios` | [pantallas/logistica-envios.html](pantallas/logistica-envios.html) |
| Pedidos a domicilio | `logistica-pedidos` | [pantallas/logistica-pedidos.html](pantallas/logistica-pedidos.html) |
| Detalle (logística) | `logistica-pedido-detalle` | [pantallas/logistica-pedido-detalle.html](pantallas/logistica-pedido-detalle.html) |

**Sin archivo propio:** las pantallas comunes vistas desde la gestión (`gestion-*` de la referencia) usan las mismas páginas `comun-*`; sus diferencias (sin «Crea tu cuenta» ni «Olvidé mi contraseña», pestañas reducidas de Mi cuenta) están en las variantes de cada una, como indica el inventario 14.

## Qué cambió

### Segunda vuelta (28-nov, ajustes de la persona)

1. **Logotipo de la imagen autorizada.** `fuente/vectorizar-logo.mjs` lo saca de los píxeles de `referencias/25-logotipo.webp`, sin redibujarlo: Edge decodifica la imagen, se calcula la tinta de cada píxel y se trazan los contornos al 50 % con precisión de subpíxel (marching squares y Douglas-Peucker a 0,3 px). Al superponerlo con el original difieren 0,33 % de los píxeles de tinta, todos en el borde. Símbolo y nombre son trazos: no depende de ninguna fuente. Hay versión clara, oscura, con color del texto, solo el símbolo e icono del sitio, todos sin `<style>`.
2. **Buscador común de tablas y listas** (`buscador()` y `tablaBuscable()` en `fuente/base.mjs`, `js/buscador.js`) en el catálogo, Mis pedidos, Mi biblioteca, Mis hojas, Mis devoluciones y todas las tablas de la administración, la sucursal y la logística.
   - Barra de búsqueda con autocompletado accesible: combobox ARIA 1.2, flechas, Enter, Escape y anuncio del número de sugerencias.
   - Botón de embudo que abre los filtros y reemplaza las filas de chips y pestañas.
   - Filtros activos visibles, cada uno con su botón para quitarlo, y «Limpiar».
   - Conteo «Mostrando 1–8 de 12», paginación y estado vacío.
   - Funciona en el prototipo y la dirección refleja el filtro. Sin JavaScript es un formulario `GET` con `q`, los filtros y `pagina`.
3. **Sin avisos «Pagos simulados» ni «Envíos simulados».** La pantalla de pago muestra lo que muestra la tienda desplegada sin pasarela: «El pago de tu compra», «El pago en línea estará disponible pronto», sin formulario ni botón de pagar, con «Volver al carrito». El formulario de pago queda como otro estado. El checkout ya no lleva avisos.
4. **QR del segundo factor compacto**: sin relleno extra (el margen de 4 módulos ya es el del código, el mínimo de lectura), 11 rem, en una caja con la clave y el código, alineados.
5. **Indicadores** de la administración (red, región o sucursal) y del encargado (solo su sucursal), con gráficos propios en SVG y HTML, sin librerías ni estilos en línea:
   - columnas por día, barras, barra de proporción y barras apiladas;
   - etiquetas directas, aviso por marca (`<title>`) y «Ver tabla»;
   - colores solo de los temas: secundario y coral de texto, validados para daltonismo en claro y en oscuro.
   Muestran ventas, unidades, pedidos por estado, ventas por formato, títulos más vendidos, stock físico/reservado/vendible, traslados y reembolsos. **No hay egresos ni utilidad**: el único egreso son los reembolsos.
6. **Actores que faltaban**:
   - encargado de sucursal: Resumen con alertas y accesos rápidos, Inventario, Ajustes con historial, Pedidos de recojo, Traslados con su nueva solicitud, Devoluciones e Indicadores;
   - logística: Traslados nacionales con registro de guía, además de Envíos;
   - administración: Sucursales y rutas, con vendidos por sucursal y total, fuente de recepción y rutas.
   Menú lateral por rol y **cambiador de actor** «Ver como:» en la barra del prototipo. Las acciones de los traslados siguen `specs/inventario-traslados`: el origen aprueba, rechaza con motivo, despacha o cancela; el destino recibe; logística solo registra la guía.
7. **Comprobantes de demostración** (`v0.1.4`):
   - «Datos del comprobante» en el checkout: boleta con DNI o carné de extranjería obligatorio, o factura con RUC, razón social y dirección fiscal en lugar del DNI. El cambio de campos se hace con CSS (`:has`), sin JavaScript.
   - Vista imprimible con la marca «Documento de demostración, sin valor tributario», RUC del emisor ficticio, tipo y serie, adquirente, código de cliente, tabla de ítems, importe en letras, subtotal, envío por sucursal, IGV S/ 0,00 y total, y abajo el QR con la dirección de verificación. Sin leyendas ni sellos de SUNAT.
   - Página de verificación que abre el QR: tipo, serie, fecha, total y estado, sin datos personales. Con sesión del titular o del personal autorizado aparece «Ver el comprobante completo».
   - Acceso desde el detalle del pedido del cliente y de la administración, y lista «Comprobantes» con el buscador común: se busca por serie o por pedido, nunca por nombre, DNI ni correo.

### Datos que hoy no tiene ninguna API (la aplicación aún no tiene estas pantallas)

Revisado contra `src/BabelHub.Shared/Contratos/Inventario`, los endpoints del Inventario y `Areas/Sucursal` del E-commerce.

| Dato que muestra el prototipo | Situación |
| :--- | :--- |
| Título, autor e ISBN en las existencias | `ExistenciaDto` solo trae `edicionId`; hay que cruzarlo con el catálogo. Tampoco hay búsqueda por texto. |
| Vendidos (30 días) **por título** | Solo existe el total por sucursal (`GET /unidades-vendidas`, `UnidadesVendidasDto`). |
| Resumen y alertas del encargado | No hay endpoint: se arman con `/fuentes/{codigo}`, `/existencias?estado=bajo|sin-stock` y `/traslados`. |
| Filtro de ajustes por motivo | `GET /ajustes` no filtra por motivo. |
| Operador de la guía de un traslado | `RegistrarGuiaDto` solo trae la guía (el prototipo pide solo el número). |
| Conteo de traslados por estado | No hay endpoint de conteos: se calcula con `GET /traslados?estado=`. |
| Encargado de cada sucursal | `FuenteDetalleDto` no lo trae, aunque FUE-11 lo pide. |
| Cantidad vendible del origen al pedir un traslado | `OrigenPosibleDto` no la trae a propósito (el encargado no averigua cuánto tiene cada sucursal). El prototipo sigue al contrato y no muestra «(vendible N)», a diferencia de v2. |
| **Indicadores** (ventas en soles, pedidos, % digital, ventas por formato, títulos más vendidos, variación, filtro por periodo o región) | Sin spec ni API: RF21 es de fase posterior. Solo existen las unidades vendidas a 30 días y los traslados por estado. |
| Comprobantes (boleta, factura, verificación) | Decididos para `v0.1.4`; aún sin spec ni API. |

### Respecto a v2

- **Logotipo** vectorizado de la imagen autorizada (ver «Segunda vuelta»). Las páginas lo usan desde un `<symbol>` con el color del texto, así que sirve igual en claro, en oscuro y en el pie.
- **Portada** con la distribución de v2 (titular, llamada a la acción, pila de libros a la derecha y debajo el muestrario: «Nuevos y destacados», «Disponibles al instante», «Colecciones», «¿No sabes qué leer?» y el índice infinito), pero:
  - libros con aspecto de objeto: lomo sombreado, brillo, sombra proyectada, canto de hojas en el destacado y un **estante** «Últimos libros» con tabla;
  - la **greca escalonada** a la izquierda, que se dibuja al cargar (solo sin `prefers-reduced-motion`); en oscuro, el mismo lenguaje en morado;
  - el titular de la aplicación «Cada libro abre *otra puerta*» en mayúsculas y minúsculas (v2 usaba versales cursivas).
- **Sin CDN**: v2 cargaba Tailwind y daisyUI de jsdelivr y las fuentes de Google; v3 usa la CLI verificada y fuentes autoalojadas.
- **Sin JavaScript** todo se lee y se recorre: v2 dibujaba cada pantalla con JavaScript; v3 es HTML estático.
- **Sin selector de sucursal en la cabecera** (la imagen de referencia lo mostraba; no se copió).
- **Gestión** con barra lateral en escritorio (el menú ya no se parte en dos filas) y títulos proporcionados (`bh-titulo`), con las pantallas reales de `v0.1.3` y, desde la segunda vuelta, también las de v2 que la aplicación aún no tiene (resumen, inventario, ajustes y traslados de la sucursal, traslados de logística, sucursales e indicadores), ajustadas a las specs y a los contratos del Inventario.
- Se mantienen las animaciones que gustaban: celda del catálogo que se invierte al pasar, portada que se inclina, tarjetas que suben, aparición escalonada, salida suave de «Sorpréndeme» y el rebote del importe del carrito.

### Respecto a la aplicación (propuestas para aprobar)

Ninguna cambia datos, campos ni textos de las pruebas. Las que cambian composición:

1. **Selector de tema**: tres botones con icono (dispositivo, sol, luna) en lugar de la lista «Dispositivo / Claro / Oscuro». Es un formulario con `name="tema"` y los mismos tres valores, con nombres accesibles «Dispositivo», «Claro» y «Oscuro», y funciona sin JavaScript (cada botón envía). En la aplicación sigue siendo `POST /preferencias/tema`.
2. **Carrito con miniatura de portada** en cada línea (hoy un icono de libro).
3. **Muestrario de la portada**: «Nuevos y destacados», «Disponibles al instante» y «Colecciones» requieren una lista curada o una consulta al catálogo que hoy la portada no hace. Si no se aprueba, la portada queda con el héroe, el estante y la tarjeta del índice infinito.
4. **Libro destacado y estante** de la portada: necesitan elegir qué libros mostrar (por ejemplo, los últimos publicados).
5. **Pestañas de Mi cuenta** en columna lateral en escritorio (en el teléfono, fila desplazable).
6. **Avisos suaves**: el texto va con el color de la base y el color del aviso en el borde y el icono (daisyUI dejaba el amarillo en 1,56:1 sobre crema).
7. **«Ver el pedido»** en lugar de «Ver detalle» en las listas de pedidos: el nombre accesible sigue siendo «Ver el pedido {número}» (el que buscan las pruebas), pero ahora contiene el texto visible, como pide WCAG 2.5.3 (axe lo marcaba como `label-content-name-mismatch`). **Cambia un texto visible: hay que pedirlo.**
8. **Gestión en el teléfono**: el selector de tema pasa al menú desplegable, porque marca, insignia, tema y menú no caben en 375 px.
9. **Logotipo en las páginas**: un `<symbol>` por página, usado con `<use href="#bh-logo">` y el color del texto. Funciona también al abrir el archivo directamente, sin servidor, y en la aplicación iría en `_Layout`. Los archivos sueltos de `img/` sirven para documentos y redes.
10. **Buscador común en lugar de chips y pestañas de filtro**: el catálogo deja la columna de filtros de v2 por la barra con embudo, que tiene los mismos filtros además de precio y sucursal, y la cuadrícula gana ancho. Es una decisión de composición: si se prefiere la columna, el panel del embudo puede ir fijo a la izquierda en escritorio. Las fechas de la auditoría (desde y hasta) las sigue filtrando el servidor.
11. **Menús nuevos**: el encargado pierde «Envíos», que es de logística según `05-actores-y-permisos.md` (antes estaba por error), y gana Resumen, Inventario, Ajustes, Traslados e Indicadores. Logística gana Traslados. La administración gana Indicadores, Sucursales y rutas, y Comprobantes.
12. **Comprobante en el pedido**: el botón está en el detalle del cliente y de la administración. Falta decidir si la sucursal y la logística también lo ven (hoy no).

## Licencias de los recursos

| Recurso | Origen y licencia |
| :--- | :--- |
| Logotipo | Vectorizado de la imagen que la persona responsable autorizó (`referencias/25-logotipo.webp`). |
| Greca, portadas ilustradas, códigos QR de muestra, gráficos | Dibujos propios de este prototipo (formas geométricas generadas en `fuente/`). Sin imágenes de terceros. Los títulos de las portadas son obras reales usadas como dato de ejemplo; las ilustraciones no reproducen ninguna portada publicada. |
| Iconos (`img/iconos/`) | [Heroicons](https://heroicons.com) v2, contorno, © Tailwind Labs, licencia MIT. Son los mismos trazos que ya usan la aplicación y v2. |
| Inter y DM Serif Display (`fuentes/`) | SIL Open Font License 1.1 (archivos `LICENSE-*.txt`), los mismos de la aplicación (`wwwroot/lib/fuentes`). Los logotipos ya no llevan fuentes incrustadas. |
| Tailwind CSS 4.3.3, daisyUI 5.7.50 | MIT. Solo herramientas de construcción, verificadas por huella; el resultado es `css/estilos.css`. |
| `js/contrasenas.js` | Código de la aplicación, sin cambios. |
| axe-core 4.14.0 (solo para revisar, no se versiona) | MPL-2.0, Deque Systems. |

## Contraste medido

WCAG 2.1, valores de los tokens (iguales a `Api/Web/Estilos/app.css`, salvo las variables nuevas `--bh-greca`, `--bh-tinta-sombra`, `--bh-luz`, `--bh-hojas` y `--bh-hojas-linea`). Texto normal exige 4,5:1; foco y componentes, 3:1.

| Par | Claro | Oscuro |
| :--- | ---: | ---: |
| Texto / base-100 | 13,52:1 | 14,37:1 |
| Texto / base-200 | 12,43:1 | 13,19:1 |
| Texto / base-300 (estante, esqueleto) | 10,15:1 | 11,72:1 |
| Primario (botón coral) | 5,11:1 | 5,11:1 |
| Secundario (celda al pasar) | 12,43:1 | 8,39:1 |
| Acento (colección) | 5,04:1 | 6,25:1 |
| Neutro (pie, índice infinito) | 12,43:1 | 11,72:1 |
| Info | 5,79:1 | 8,39:1 |
| Éxito | 6,03:1 | 11,65:1 |
| Aviso | 8,33:1 | 10,44:1 |
| Error | 5,99:1 | 7,73:1 |
| Coral de texto / base-100 | 5,51:1 | 6,69:1 |
| Foco / base-100 (no texto) | 5,33:1 | 8,39:1 |
| Greca / base-100 (decorativa) | 4,10:1 | 6,25:1 |
| Icono de aviso / base-100 | 5,32:1 | 10,44:1 |
| Serie 1 de los gráficos (secundario) / base-100 (no texto) | 13,52:1 | 8,39:1 |
| Serie 2 de los gráficos (coral de texto) / base-100 (no texto) | 5,51:1 | 6,69:1 |

Las dos series se distinguen también para daltonismo: el validador de paletas da una ΔE mínima de 20,3 en claro y 14,3 en oscuro, con un mínimo exigido de 8. El azul marino del tema claro queda fuera de la banda de luminosidad y croma «ideal» del validador. Se mantiene porque es el color del tema, y cada gráfico lleva etiquetas directas y tabla.

Además, axe-core (WCAG 2.1 A y AA, incluido `color-contrast`) pasa sin infracciones en todas las pantallas a 1280 y 375 px en los dos temas, y ninguna desborda en horizontal a 375 px (ver «Verificación»).

## Reglas que cumple (contrato del prototipo)

- Solo archivos locales; sin `<style>`, `style="…"`, `<script>` con código ni `onclick`; colores solo en los dos temas de `css/entrada.css` (las portadas son imágenes y llevan sus colores dentro, como una portada real).
- Componentes con los nombres de la aplicación (`btn`, `input`, `alert`, `table`, `join`, `bh-chip`, `bh-grid`, `bh-celda`, `bh-portada`, `bh-qr`, `bh-medidor`, `bh-estado`, `bh-esqueleto`…); los nuevos son `bh-libro-grande`, `bh-estante`, `bh-greca`, `bh-con-greca`, `bh-regla`, `bh-tema`, `bh-titulo`, `bh-subtitulo`, `bh-tabla`, `bh-caja`, `bh-caja-suave`, `bh-datos`, `bh-pasos`, `bh-lateral`, `bh-insignia`, `bh-tarjeta-indice`, `bh-marca`, `bh-logo`, `bh-simbolo` y `bh-portada-reemplazo`, todos en `componentes.html`. También `bh-buscador`, `bh-combo`, `bh-sugerencias`, `bh-embudo`, `bh-activos`, `bh-filtro-activo`, `bh-kpi`, `bh-grafico` (`bh-barras`, `bh-columnas`, `bh-proporcion`, `bh-leyenda`, `bh-ver-tabla`), `bh-acceso`, `bh-comprobante` y `bh-demo-banda`, que se ven en sus pantallas.
- Atributos y textos que no se rompen: `data-bh-sucursal-de-ficha`, `data-bh-maximo`, `data-bh-cantidad`, `data-bh-anuncio`, `data-bh-campo-de-contrasena`, `data-bh-nueva`, `data-bh-repite`, `data-bh-nombre`, `data-bh-qr`, `data-bh-secreto`, `data-bh-acceso-del-personal`, `data-bh-pago-no-disponible` (`data-bh-pagos-simulados` y `data-bh-envios-simulados` siguen en la aplicación, pero el prototipo ya no los muestra), `data-bh-buscador`, `data-bh-fila`, `data-bh-cuenta-regresiva`, `data-bh-vencido`, `data-bh-icono`, `data-bh-imprimir`, `data-bh-formulario`, `data-confirmar`; regiones y nombres accesibles del inventario.
- Toda tabla va en `div.bh-tabla` con `tabindex="0" role="region" aria-label="…"`, `caption` oculto y `th scope`.
- Foco visible, enlace «Saltar al contenido», `prefers-reduced-motion` (todas las animaciones están dentro de `no-preference`), objetivos táctiles de 24 px o más, estado con texto e icono.

## Plan de traslado a la aplicación

Rutas relativas a `src/BabelHub.Ecommerce/BabelHub.Ecommerce.Api/`. El orden respeta las dependencias; lo que está en la misma fase puede ir en paralelo (archivos distintos).

**Fase 0 — Fundamentos (secuencial, una persona o agente)**

1. `Web/Estilos/app.css`: añadir las variables nuevas de los temas y los componentes de `css/entrada.css` (todo lo que está después de los temas). Los tokens existentes no cambian. Correr `SistemaDeDisenoTests` (contraste).
2. `wwwroot/img/`: logotipo, icono del sitio e iconos nuevos (`sol`, `luna`, `dispositivo`, `rayo`, `flecha`, `devolver`, `escudo`, `campana`…), y registrar los nombres en `<bh-icono>` (`TagHelpers`).
3. `Views/Shared/_Layout.cshtml` (icono del sitio), `_Cabecera.cshtml` (marca nueva, selector de tema segmentado con los mismos valores, menú móvil) y `_Pie.cshtml` (marca). Probar los recorridos de tema y de «Acceso del personal».
4. Componentes compartidos: `Components/BhEstado`, `bh-disponibilidad` (iconos nuevos), `_CampoDeContrasena.cshtml` (solo clases), `_CodigoQr.cshtml` (solo clases).

**Fase 1 — Tienda (en paralelo, un carril por grupo)**

- **A. Descubrir:** `Areas/Tienda/Views/Inicio` (héroe, greca, libro destacado, estante; muestrario si se aprueba la propuesta 3, que necesita una consulta en la Aplicación), `Catalogo/Index` y su parcial de resultados (celdas), `Catalogo/Obra.cshtml` (libro grande, caja de compra), `IndiceInfinito`.
- **B. Comprar:** `Carrito/Index.cshtml`, `Checkout/Index.cshtml`, las vistas de pago y su estado. Conservar `data-bh-cantidad`, `data-bh-anuncio`, `noscript` y los formularios.
- **C. Después de comprar:** `Views/Shared/Pedidos/_ListaDePedidos.cshtml` y `_DetalleDePedido.cshtml` (**compartidas con la gestión**: coordinar con el carril E), `Areas/Tienda/Views/Devoluciones/{Lista,Detalle}.cshtml` (también compartidas), `Biblioteca`.
- **D. Cuenta y acceso:** `Views/Ingreso`, `Areas/Tienda/Views/Registro`, `Views/Cuenta`, `Reclamaciones`, textos legales, contacto y `Views/Estados`.

**Fase 2 — Gestión (en paralelo después de C)**

- **E. Marco de la gestión:** cabecera con insignia y barra lateral (menú de `ResolverMenu`, sin cambiar sus entradas).
- **F. Administración:** `Areas/Admin/Views/*` (catálogo y obra conservan `admin-catalogo.js`, costos de envío, usuarios, auditoría, alertas, reclamaciones, solicitudes, reembolsos, ayudas).
- **G. Sucursal y logística:** sus vistas solo cambian clases; las acciones de líneas vienen del parcial compartido.
- **H. Buscador común:** un parcial `_Buscador.cshtml` con `wwwroot/js/buscador.js`. Ya funciona como formulario `GET` contra los listados existentes, que paginan en el servidor; el autocompletado y el filtrado en vivo son mejoras. Va antes de F y G o con ellos, coordinando las listas.

**Fase 4 — Pantallas nuevas (requieren spec, plan y API antes de la interfaz)**

- **I. Encargado y sucursales:** Resumen, Inventario, Ajustes, Traslados, logística de traslados y Sucursales y rutas, sobre los endpoints del Inventario que ya existen. Antes hay que cerrar los vacíos de la tabla «Datos que hoy no tiene ninguna API».
- **J. Indicadores:** una spec nueva (RF21), con sus consultas en la Aplicación.
- **K. Comprobantes (`v0.1.4`):** spec y plan con revisión de seguridad (datos personales en el comprobante y verificación pública sin ellos), y después las cuatro pantallas.

**Fase 3 — Verificación (al final de cada fase)**

`dotnet build BabelHub.sln -warnaserror`; pruebas de pantallas (`FullyQualifiedName~Pantallas|FullyQualifiedName~.Web.`); recorridos Playwright con axe en escritorio y teléfono, claro y oscuro; `bash scripts/guardia-ui.sh`; capturas comparadas con `prototype/ui-v3/capturas/` y aprobación de la persona antes de publicar.

## Verificación hecha

- `fuente/revisar.mjs` sobre las 84 pantallas, el índice y los componentes, a 1280 y 375 px, en claro y oscuro (344 vistas, segunda vuelta del 2026-11-28): axe-core 4.14.0 sin infracciones WCAG 2.1 A/AA; ningún elemento sale del ancho a 375 px (se mide elemento por elemento, fuera de las tablas desplazables); ninguna violación de la CSP estricta en Edge sin interfaz.
- Buscador probado en el navegador integrado: autocompletado con flechas y Enter, filtro desde el embudo, conteo, filtros activos con su botón para quitarlos, «Limpiar», paginación (página 2 de 2 en el catálogo) y la dirección que refleja el filtro.
- Logotipo superpuesto con la imagen original (0,33 % de píxeles distintos, solo en el borde) y revisado en la cabecera a tamaño real, en claro y en oscuro.
- En el navegador integrado: tema (dispositivo, claro y oscuro, con persistencia), cantidad del carrito que actualiza el importe y anuncia «Cantidad actualizada.», máximo de la ficha que sigue a la sucursal elegida, contraseña con «Mostrar», barra «Fuerte» y «Las contraseñas todavía no coinciden».
- Revisión visual de capturas de página completa (portada, catálogo, ficha, carrito, checkout, ingreso, cuenta, catálogo y costos de la administración): se corrigieron la marca del pie (azul sobre azul en claro), la cabecera de la gestión en el teléfono y el botón «Mostrar».
- En el panel del navegador integrado aparecen dos avisos de CSP por «estilo en línea» que no vienen del prototipo (no hay ningún `style` en los archivos y Edge sin interfaz no los registra): los inyecta el propio panel.

**No verificado:** lectores de pantalla reales (NVDA, VoiceOver); Safari y Firefox; el rendimiento en 4G (las portadas son SVG de 3 a 9 kB y la hoja compilada pesa unos 120 kB sin comprimir); la impresión de la constancia, de los códigos de respaldo y del comprobante (las reglas de impresión existen, pero no se imprimió); la lectura real del QR con un teléfono (los QR son de muestra y no codifican la dirección).
