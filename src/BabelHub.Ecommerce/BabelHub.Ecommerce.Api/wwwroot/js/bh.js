// BabelHub: JavaScript propio mínimo (docs/06 §3). Sin dependencias, sin eval y sin scripts en línea (CSP, WEB-18).
// Solo mejora lo que ya funciona sin JavaScript: el selector de tema envía su formulario y la cantidad del carrito, con el botón de <noscript>.
(function () {
  'use strict';

  var UN_ANIO = 60 * 60 * 24 * 365;
  var TEMAS = { 'babelhub': true, 'babelhub-dark': true };

  function guardarCookie(nombre, valor) {
    document.cookie = nombre + '=' + encodeURIComponent(valor) + '; path=/; max-age=' + UN_ANIO + '; samesite=lax; secure';
  }

  function borrarCookie(nombre) {
    document.cookie = nombre + '=; path=/; max-age=0; samesite=lax; secure';
  }

  // Antiforgery (WEB-05): htmx envía el token del <meta> en la cabecera de cada solicitud que cambia algo; los formularios normales llevan su campo oculto.
  document.addEventListener('htmx:configRequest', function (evento) {
    var meta = document.querySelector('meta[name="csrf-token"]');
    if (meta && meta.content) {
      evento.detail.headers['RequestVerificationToken'] = meta.content;
    }
  });

  // Los avisos de la búsqueda del catálogo (filtro inválido, búsqueda muy amplia, límite, servicio no disponible) vienen como 400, 422, 429 y 503 con el parcial de resultados:
  // htmx no cambia el contenido con esos códigos por defecto, así que se pide solo para esa región.
  document.addEventListener('htmx:beforeSwap', function (evento) {
    var estado = evento.detail.xhr ? evento.detail.xhr.status : 0;
    var destino = evento.detail.target;
    if (destino && destino.id === 'resultados' && (estado === 400 || estado === 422 || estado === 429 || estado === 503)) {
      evento.detail.shouldSwap = true;
      evento.detail.isError = false;
    }
  });

  // Imprimir (la constancia de una hoja de reclamación): un manejador por atributo, porque la política de contenido no admite scripts en línea.
  document.addEventListener('click', function (evento) {
    var boton = evento.target instanceof Element ? evento.target.closest('[data-bh-imprimir]') : null;
    if (boton) {
      window.print();
    }
  });

  // Filas de la portada (MUE-19): los controles aparecen solo si hay obras fuera de la vista y quedan inactivos en su extremo (aria-disabled, para no perder el foco). La fila funciona sin este guion.
  Array.prototype.forEach.call(document.querySelectorAll('[data-bh-carrusel]'), function (carrusel) {
    var fila = carrusel.querySelector('[data-bh-fila]');
    var controles = carrusel.querySelector('[data-bh-controles]');
    if (!fila || !controles) {
      return;
    }

    var pintar = function () {
      var resto = fila.scrollWidth - fila.clientWidth;
      controles.hidden = resto <= 1;
      Array.prototype.forEach.call(controles.querySelectorAll('[data-bh-paso]'), function (boton) {
        var alExtremo = boton.getAttribute('data-bh-paso') === '-1' ? fila.scrollLeft <= 1 : fila.scrollLeft >= resto - 1;
        boton.setAttribute('aria-disabled', alExtremo ? 'true' : 'false');
      });
    };

    controles.addEventListener('click', function (evento) {
      var boton = evento.target instanceof Element ? evento.target.closest('[data-bh-paso]') : null;
      if (!boton || boton.getAttribute('aria-disabled') === 'true') {
        return;
      }

      var quieto = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
      fila.scrollBy({ left: Number(boton.getAttribute('data-bh-paso')) * fila.clientWidth, behavior: quieto ? 'auto' : 'smooth' });
    });
    fila.addEventListener('scroll', pintar, { passive: true });
    window.addEventListener('resize', pintar);
    pintar();
  });

  // El foco pasa al mensaje de error de una pantalla repintada por el servidor (docs/06 §8): el aviso marcado con data-bh-foco-inicial.
  var avisoInicial = document.querySelector('[data-bh-foco-inicial]');
  if (avisoInicial) {
    avisoInicial.focus();
  }

  // Cuenta regresiva del pago (PAG-01): el servidor da el instante de vencimiento; sin script la página muestra la hora fija. Al llegar a cero se avisa y se deshabilita el envío (el servidor igual lo rechazaría).
  Array.prototype.forEach.call(document.querySelectorAll('[data-bh-cuenta-regresiva]'), function (nodo) {
    var vence = Date.parse(nodo.getAttribute('data-bh-cuenta-regresiva'));
    var restante = nodo.querySelector('[data-bh-restante]');
    if (isNaN(vence)) {
      return;
    }

    var reloj = null;
    var pintar = function () {
      var segundos = Math.max(0, Math.round((vence - Date.now()) / 1000));
      if (segundos === 0) {
        window.clearInterval(reloj);
        if (restante) {
          restante.textContent = '';
        }

        var aviso = document.querySelector('[data-bh-vencido]');
        if (aviso) {
          aviso.classList.remove('hidden');
        }

        Array.prototype.forEach.call(document.querySelectorAll('[data-bh-deshabilitar-al-vencer]'), function (boton) {
          boton.disabled = true;
        });
        return;
      }

      if (restante) {
        var minutos = Math.floor(segundos / 60);
        var resto = segundos % 60;
        restante.textContent = ' (te quedan ' + (minutos < 10 ? '0' : '') + minutos + ':' + (resto < 10 ? '0' : '') + resto + ')';
      }
    };

    pintar();
    reloj = window.setInterval(pintar, 1000);
  });

  // Tema (WEB-09): tres botones (dispositivo, claro, oscuro) que sin JavaScript envían su formulario; aquí se aplica al instante, se recuerda y se marca el elegido en todos los selectores de la página. Sin elección manda la preferencia del dispositivo.
  Array.prototype.forEach.call(document.querySelectorAll('form[data-bh-tema]'), function (formulario) {
    formulario.addEventListener('click', function (evento) {
      var boton = evento.target instanceof Element ? evento.target.closest('button[name="tema"]') : null;
      if (!boton) {
        return;
      }

      evento.preventDefault();
      var valor = boton.value;
      if (TEMAS[valor] === true) {
        document.documentElement.setAttribute('data-theme', valor);
        guardarCookie('bh-tema', valor);
      } else {
        valor = '';
        document.documentElement.removeAttribute('data-theme');
        borrarCookie('bh-tema');
      }

      Array.prototype.forEach.call(document.querySelectorAll('form[data-bh-tema] button[name="tema"]'), function (otro) {
        otro.setAttribute('aria-pressed', otro.value === valor ? 'true' : 'false');
      });
    });
  });

  // Sucursal de la ficha (CAR-42): al elegirla, el máximo de la cantidad es lo que se puede pedir en ella (el servidor lo vuelve a comprobar).
  Array.prototype.forEach.call(document.querySelectorAll('[data-bh-sucursal-de-ficha]'), function (selector) {
    var cantidad = selector.form ? selector.form.querySelector('input[name="cantidad"]') : null;
    if (!cantidad) {
      return;
    }

    selector.addEventListener('change', function () {
      var opcion = selector.options[selector.selectedIndex];
      var maximo = parseInt(opcion ? opcion.getAttribute('data-bh-maximo') : '', 10);
      if (!isNaN(maximo)) {
        cantidad.max = String(maximo);
        if (parseInt(cantidad.value, 10) > maximo) {
          cantidad.value = String(maximo);
        }
      }
    });
  });

  // Cantidad de una línea del carrito (CAR-44): al confirmar el cambio se envía su formulario; al volver, la línea recupera el foco y se anuncia el resultado.
  var CLAVE_DE_LA_LINEA = 'bh-linea-cambiada';
  Array.prototype.forEach.call(document.querySelectorAll('form[data-bh-cantidad]'), function (formulario) {
    var cantidad = formulario.querySelector('input[name="cantidad"]');
    var enviando = false;
    formulario.addEventListener('submit', function (evento) {
      if (enviando) {
        evento.preventDefault();
        return;
      }

      enviando = true;
      try {
        window.sessionStorage.setItem(CLAVE_DE_LA_LINEA, formulario.getAttribute('data-bh-cantidad'));
      } catch (sinAlmacen) {
        // Sin almacenamiento solo se pierde el foco al volver.
      }
    });
    if (cantidad) {
      cantidad.addEventListener('change', function () {
        formulario.requestSubmit();
      });
    }
  });

  var anuncio = document.querySelector('[data-bh-anuncio]');
  if (anuncio) {
    var cambiada = null;
    try {
      cambiada = window.sessionStorage.getItem(CLAVE_DE_LA_LINEA);
      window.sessionStorage.removeItem(CLAVE_DE_LA_LINEA);
    } catch (sinAlmacen) {
      cambiada = null;
    }

    var forma = cambiada && /^[0-9a-f-]{36}$/.test(cambiada) ? document.querySelector('form[data-bh-cantidad="' + cambiada + '"]') : null;
    if (forma && !document.querySelector('[data-bh-foco-inicial]')) {
      forma.querySelector('input[name="cantidad"]').focus();
      // La región viva anuncia lo que cambia después de cargar la página.
      window.setTimeout(function () {
        anuncio.textContent = 'Cantidad actualizada.';
      }, 100);
    }
  }

  // La portada de una línea del carrito que no carga se oculta: queda el marcador del libro (degradación elegante). El evento «error» no burbujea, por eso se escucha en captura.
  function ocultarPortadaRota(img) {
    img.hidden = true;
  }

  document.addEventListener('error', function (evento) {
    var img = evento.target;
    if (img && img.tagName === 'IMG' && img.hasAttribute('data-bh-portada-linea')) {
      ocultarPortadaRota(img);
    }
  }, true);

  Array.prototype.forEach.call(document.querySelectorAll('img[data-bh-portada-linea]'), function (img) {
    if (img.complete && img.naturalWidth === 0) {
      ocultarPortadaRota(img);
    }
  });
})();

// Leyenda de las pestañas de formato de la ficha (web-ficha-ampliada FIC-14, FIC-21): sale con el cursor y el foco (CSS); Escape la descarta y vuelve al salir de la pestaña (WCAG 1.4.13).
(function () {
  'use strict';

  document.addEventListener('keydown', function (evento) {
    if (evento.key !== 'Escape') {
      return;
    }
    document.querySelectorAll('.bh-pestana-caja').forEach(function (caja) {
      if (caja.matches(':hover, :focus-within')) {
        caja.classList.add('bh-leyenda-oculta');
      }
    });
  });

  function reponer(evento) {
    var caja = evento.target.closest ? evento.target.closest('.bh-pestana-caja') : null;
    if (caja && !caja.contains(evento.relatedTarget)) {
      caja.classList.remove('bh-leyenda-oculta');
    }
  }

  document.addEventListener('mouseout', reponer);
  document.addEventListener('focusout', reponer);
})();
