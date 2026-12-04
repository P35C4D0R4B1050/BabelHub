// BabelHub: mostrar u ocultar un código secreto de un solo uso (hoy, el código de aprobación de Yape de «/checkout/pago», ecommerce-pagos PAG-56).
// Mejora progresiva, sin dependencias, sin eval y sin estilos en línea (CSP): el campo nace como type="password" en el HTML y este guion solo cambia su tipo.
// Todo ocurre en el navegador: no hace solicitudes ni usa almacenamiento, cookies ni consola, y no copia el valor fuera de su campo. El botón nace oculto y solo se muestra con el guion (nada inerte sin él).
(function (entorno) {
  'use strict';

  function ponerVisible(boton, campo, visible) {
    campo.setAttribute('type', visible ? 'text' : 'password');
    var texto = boton.querySelector('[data-bh-ver-texto]');
    if (texto) {
      texto.textContent = visible ? 'Ocultar' : 'Mostrar';
    }

    Array.prototype.forEach.call(boton.querySelectorAll('[data-bh-ver-icono]'), function (icono) {
      var esDeOcultar = icono.getAttribute('data-bh-ver-icono') === 'ocultar';
      icono.classList.toggle('hidden', esDeOcultar !== visible);
    });
  }

  function mejorar(documento) {
    var pares = [];
    Array.prototype.forEach.call(documento.querySelectorAll('[data-bh-ver-secreto]'), function (boton) {
      var campo = documento.getElementById(boton.getAttribute('data-bh-ver-secreto'));
      if (!campo || boton.bhListo) {
        return;
      }

      boton.bhListo = true;
      pares.push({ boton: boton, campo: campo });
      boton.addEventListener('click', function () {
        ponerVisible(boton, campo, campo.getAttribute('type') === 'password');
      });
      boton.classList.remove('hidden');
      ponerVisible(boton, campo, false);
    });
    return pares;
  }

  // Vuelve a ocultar todo: al enviar, al cambiar de medio, al salir de la página o volver desde el historial el código nunca queda a la vista.
  // Al cambiar de medio o salir de la página, además, se borra el código: no debe quedar escrito en un campo que ya no se ve.
  function ocultarTodo(documento, pares, borrar) {
    pares.forEach(function (par) {
      ponerVisible(par.boton, par.campo, false);
      if (borrar) {
        par.campo.value = '';
      }
    });
  }

  if (typeof module === 'object' && module.exports) {
    module.exports = { mejorar: mejorar, ocultarTodo: ocultarTodo };
  }

  if (entorno.document) {
    var documento = entorno.document;
    var pares = mejorar(documento);
    var ocultar = function (borrar) {
      ocultarTodo(documento, pares, borrar === true);
    };

    // En captura: se oculta antes de que el guion del pago lea el código y lo limpie.
    documento.addEventListener('click', function (evento) {
      var objetivo = evento.target && evento.target.closest ? evento.target.closest('#bh-yape-pagar') : null;
      if (objetivo) {
        ocultar(false);
      }
    }, true);
    documento.addEventListener('change', function (evento) {
      if (evento.target && evento.target.name === 'bh-medio-ui') {
        ocultar(true);
      }
    });
    ['pagehide', 'pageshow'].forEach(function (momento) {
      entorno.addEventListener(momento, function () {
        ocultar(true);
      });
    });
  }
})(typeof window !== 'undefined' ? window : globalThis);
