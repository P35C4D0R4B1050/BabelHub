// Las sugerencias del buscador de listas (web-busqueda-en-listas BUS-07, BUS-10): mejora un formulario que ya funciona sin guiones. Sin dependencias, sin eval y sin escribir HTML:
// cada sugerencia se pinta como texto. Combobox con lista (ARIA 1.2): flechas para recorrer, Intro para elegir y buscar, Escape para cerrar.
(function () {
  'use strict';

  var PAUSA_AL_ESCRIBIR = 300;
  var MINIMO = 3;
  var ESPERA_POR_OMISION = 60;
  // Tras un fallo o un rechazo no se vuelve a pedir hasta que pase la espera; con la sesión vencida o sin permiso, no se repite.
  var sinSugerenciasHasta = 0;

  function preparar(campo) {
    var direccion = campo.getAttribute('data-bh-sugerencias');
    if (!direccion || campo.getAttribute('role') === 'combobox') {
      return;
    }

    var lista = document.createElement('ul');
    lista.id = campo.id + '-sugerencias';
    lista.className = 'bh-sugerencias';
    lista.setAttribute('role', 'listbox');
    lista.setAttribute('aria-label', 'Sugerencias');
    lista.hidden = true;
    var anuncio = document.createElement('p');
    anuncio.className = 'sr-only';
    anuncio.setAttribute('aria-live', 'polite');
    campo.parentElement.appendChild(lista);
    campo.parentElement.appendChild(anuncio);
    campo.setAttribute('role', 'combobox');
    campo.setAttribute('aria-autocomplete', 'list');
    campo.setAttribute('aria-expanded', 'false');
    campo.setAttribute('aria-controls', lista.id);
    campo.setAttribute('autocomplete', 'off');
    campo.setAttribute('spellcheck', 'false');

    var temporizador = null;
    var peticion = null;
    var activa = -1;

    function cerrar() {
      lista.hidden = true;
      lista.textContent = '';
      anuncio.textContent = '';
      activa = -1;
      campo.setAttribute('aria-expanded', 'false');
      campo.removeAttribute('aria-activedescendant');
    }

    function olvidar() {
      window.clearTimeout(temporizador);
      if (peticion) {
        peticion.abort();
        peticion = null;
      }
    }

    function activar(indice) {
      var opciones = lista.children;
      if (!opciones.length) {
        return;
      }

      activa = (indice + opciones.length) % opciones.length;
      for (var i = 0; i < opciones.length; i++) {
        opciones[i].setAttribute('aria-selected', i === activa ? 'true' : 'false');
      }

      campo.setAttribute('aria-activedescendant', opciones[activa].id);
      opciones[activa].scrollIntoView({ block: 'nearest' });
    }

    // Elegir una sugerencia equivale a escribir su texto y enviar la búsqueda.
    function elegir(texto) {
      campo.value = texto;
      olvidar();
      cerrar();
      campo.form.requestSubmit();
    }

    function pintar(sugerencias) {
      cerrar();
      sugerencias.forEach(function (sugerencia, i) {
        var opcion = document.createElement('li');
        opcion.id = lista.id + '-' + i;
        opcion.setAttribute('role', 'option');
        opcion.setAttribute('aria-selected', 'false');
        opcion.textContent = sugerencia.texto;
        // El campo no pierde el foco al pulsar una opción.
        opcion.addEventListener('mousedown', function (evento) { evento.preventDefault(); });
        opcion.addEventListener('click', function () { elegir(sugerencia.texto); });
        lista.appendChild(opcion);
      });
      if (sugerencias.length) {
        lista.hidden = false;
        campo.setAttribute('aria-expanded', 'true');
        anuncio.textContent = sugerencias.length === 1 ? '1 sugerencia. Usa las flechas para elegirla.' : sugerencias.length + ' sugerencias. Usa las flechas para elegir una.';
      }
    }

    function esperar(respuesta) {
      if (respuesta && (respuesta.status === 401 || respuesta.status === 403)) {
        sinSugerenciasHasta = Number.POSITIVE_INFINITY;
        return;
      }

      // Un texto que el servidor no admite no detiene las siguientes.
      if (respuesta && respuesta.status === 400) {
        return;
      }

      var segundos = respuesta ? parseInt(respuesta.headers.get('Retry-After'), 10) : NaN;
      sinSugerenciasHasta = Date.now() + (segundos > 0 ? segundos : ESPERA_POR_OMISION) * 1000;
    }

    function pedir() {
      var texto = campo.value.trim();
      if (texto.length < MINIMO || Date.now() < sinSugerenciasHasta) {
        cerrar();
        return;
      }

      peticion = new AbortController();
      window.fetch(direccion + '&q=' + encodeURIComponent(texto), { credentials: 'same-origin', redirect: 'error', headers: { Accept: 'application/json' }, signal: peticion.signal })
        .then(function (respuesta) {
          if (!respuesta.ok) {
            esperar(respuesta);
            cerrar();
            return null;
          }

          return respuesta.json();
        })
        .then(function (datos) {
          if (datos && campo.value.trim() === texto && document.activeElement === campo) {
            pintar(datos.sugerencias);
          }
        })
        .catch(function (error) {
          // Sin respuesta: se calla y lo escrito se conserva.
          if (error.name !== 'AbortError') {
            esperar(null);
            cerrar();
          }
        });
    }

    campo.addEventListener('input', function () {
      olvidar();
      if (campo.value.trim().length < MINIMO) {
        cerrar();
        return;
      }

      temporizador = window.setTimeout(pedir, PAUSA_AL_ESCRIBIR);
    });

    campo.addEventListener('keydown', function (evento) {
      if (lista.hidden) {
        return;
      }

      if (evento.key === 'ArrowDown' || evento.key === 'ArrowUp') {
        evento.preventDefault();
        activar(activa < 0 && evento.key === 'ArrowUp' ? -1 : activa + (evento.key === 'ArrowDown' ? 1 : -1));
      } else if (evento.key === 'Enter' && activa >= 0) {
        evento.preventDefault();
        elegir(lista.children[activa].textContent);
      } else if (evento.key === 'Escape') {
        evento.preventDefault();
        olvidar();
        cerrar();
      }
    });

    campo.addEventListener('blur', function () {
      olvidar();
      cerrar();
    });
    campo.form.addEventListener('submit', function () {
      olvidar();
      cerrar();
    });
  }

  function prepararTodos(raiz) {
    raiz.querySelectorAll('input[data-bh-sugerencias]').forEach(preparar);
  }

  prepararTodos(document);
  document.addEventListener('htmx:afterSettle', function () { prepararTodos(document); });
  // Al volver atrás htmx repone la página pedida de nuevo al servidor.
  document.addEventListener('htmx:historyRestore', function () { prepararTodos(document); });

  // Con htmx solo cambian los resultados: al terminar, el embudo se cierra para no taparlos y, si el foco estaba dentro, vuelve a su botón.
  document.addEventListener('htmx:afterRequest', function (evento) {
    var origen = evento.detail ? evento.detail.elt : null;
    var embudo = origen && origen.matches && origen.matches('form.bh-buscador') ? origen.querySelector('details.bh-embudo[open]') : null;
    if (!embudo) {
      return;
    }

    var conElFoco = embudo.contains(document.activeElement);
    embudo.open = false;
    if (conElFoco) {
      embudo.querySelector('summary').focus();
    }
  });
})();
