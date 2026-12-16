// El asistente de compra en la tienda (asistente-compra-ia T16, D13; maqueta aprobada tienda/asistente.html). Sin dependencias, sin eval y sin código en línea (CSP).
// - El panel se abre y se cierra con el botón o con Escape, que devuelve el foco al botón (ASI-27). No es modal: la tienda sigue usable detrás.
// - Una consulta a la vez (ASI-34): mientras se busca, el envío queda desactivado y el panel lo anuncia.
// - La conversación vive solo en sessionStorage (ASI-30): las 2 últimas preguntas ya redactadas por el servidor y las obras mostradas, ligadas a la marca de la sesión; si la
//   marca no coincide, no hay sesión o el servidor responde «solo clientes», se borra antes de pintar nada. Lo que escribe la persona se pinta con textContent.
// - Los errores llegan como application/problem+json y cada código pinta su estado con los textos de la maqueta.
(function () {
  'use strict';

  var CLAVE = 'bh-asistente';
  var MAXIMO = 500;
  var PREVIAS = 2;

  var panel = document.getElementById('asi-panel');
  if (!panel) {
    return;
  }

  var boton = document.getElementById('asi-boton');
  var log = document.getElementById('asi-log');
  var formulario = document.getElementById('asi-form');
  var texto = document.getElementById('asi-texto');
  var enviar = document.getElementById('asi-enviar');
  var cuenta = document.getElementById('asi-cuenta');
  var cerrar = document.getElementById('asi-cerrar');
  var marca = panel.getAttribute('data-marca') || '';
  var estado = panel.getAttribute('data-estado');
  var aPaginaCompleta = panel.getAttribute('data-pagina') === '1';
  var buscando = false;

  // ---------- Conversación de la pestaña ----------

  function leer() {
    try {
      var guardada = JSON.parse(window.sessionStorage.getItem(CLAVE) || 'null');
      return guardada && guardada.marca === marca && Array.isArray(guardada.turnos) ? guardada : null;
    } catch (e) {
      return null;
    }
  }

  function guardar(turnos) {
    try {
      window.sessionStorage.setItem(CLAVE, JSON.stringify({ marca: marca, turnos: turnos.slice(-PREVIAS) }));
    } catch (e) {
      // Sin almacenamiento, el asistente sigue sin conversación.
    }
  }

  function olvidar() {
    try {
      window.sessionStorage.removeItem(CLAVE);
    } catch (e) {
      // Nada que borrar.
    }
  }

  // Sin sesión de cliente o con otra sesión, la conversación se borra antes de pintar.
  var conversacion = estado === 'cliente' && marca ? leer() : null;
  if (!conversacion) {
    olvidar();
  }

  // ---------- Pintado ----------

  function burbujaPropia(valor) {
    var fila = document.createElement('div');
    fila.className = 'chat chat-end';
    var burbuja = document.createElement('div');
    burbuja.className = 'chat-bubble chat-bubble-primary whitespace-pre-wrap text-sm';
    burbuja.textContent = valor;
    fila.appendChild(burbuja);
    log.appendChild(fila);
    return fila;
  }

  function aviso(tipo, titulo, detalle, enlace) {
    var caja = document.createElement('div');
    caja.setAttribute('role', 'status');
    caja.className = 'alert alert-soft items-start text-sm alert-' + tipo;
    caja.setAttribute('data-asi-aviso', '');
    var cuerpo = document.createElement('div');
    var t = document.createElement('p');
    t.className = 'font-semibold';
    t.textContent = titulo;
    var d = document.createElement('p');
    d.textContent = detalle;
    cuerpo.appendChild(t);
    cuerpo.appendChild(d);
    if (enlace) {
      var a = document.createElement('a');
      a.className = 'btn btn-outline btn-sm mt-2';
      a.href = enlace.ruta;
      a.textContent = enlace.texto;
      cuerpo.appendChild(a);
    }

    caja.appendChild(cuerpo);
    log.appendChild(caja);
    caja.scrollIntoView({ block: 'nearest' });
  }

  function quitarAvisos() {
    Array.prototype.forEach.call(log.querySelectorAll('[data-asi-aviso]'), function (n) {
      n.remove();
    });
  }

  function buscandoEnElLog() {
    var fila = document.createElement('div');
    fila.className = 'chat chat-start';
    fila.setAttribute('role', 'status');
    var burbuja = document.createElement('div');
    burbuja.className = 'chat-bubble inline-flex items-center gap-2 bg-base-200 text-sm text-base-content';
    var puntos = document.createElement('span');
    puntos.className = 'loading loading-dots loading-sm bh-asi-giro';
    puntos.setAttribute('aria-hidden', 'true');
    burbuja.appendChild(puntos);
    burbuja.appendChild(document.createTextNode('Buscando en el catálogo…'));
    fila.appendChild(burbuja);
    log.appendChild(fila);
    fila.scrollIntoView({ block: 'nearest' });
    return fila;
  }

  function sinSugerencias() {
    var sugerencias = document.getElementById('asi-sugerencias');
    if (sugerencias) {
      sugerencias.remove();
    }
  }

  function quitarFormulario() {
    if (formulario) {
      formulario.remove();
      formulario = null;
    }
  }

  // Lo que quedó de la conversación de esta pestaña: las preguntas, sin las respuestas (no se guardan).
  if (conversacion && conversacion.turnos.length > 0) {
    sinSugerencias();
    conversacion.turnos.forEach(function (turno) {
      burbujaPropia(turno.pregunta);
    });
    var nota = document.createElement('p');
    nota.className = 'text-center text-xs opacity-70';
    nota.textContent = 'Seguimos con tu conversación de esta pestaña: puedes pedir algo parecido a los libros que te mostré.';
    log.appendChild(nota);
  }

  // ---------- Apertura y cierre ----------

  function abrir() {
    panel.setAttribute('data-abierto', '');
    if (boton) {
      boton.setAttribute('aria-expanded', 'true');
    }

    (texto || cerrar || panel).focus();
  }

  function cerrarPanel() {
    panel.removeAttribute('data-abierto');
    if (boton) {
      boton.setAttribute('aria-expanded', 'false');
      boton.focus();
    }
  }

  if (aPaginaCompleta) {
    panel.setAttribute('data-abierto', '');
  } else {
    if (boton) {
      boton.addEventListener('click', function () {
        if (panel.hasAttribute('data-abierto')) {
          cerrarPanel();
        } else {
          abrir();
        }
      });
    }

    if (cerrar) {
      cerrar.addEventListener('click', cerrarPanel);
    }

    panel.addEventListener('keydown', function (evento) {
      if (evento.key === 'Escape') {
        evento.preventDefault();
        cerrarPanel();
      }
    });
  }

  // ---------- Consulta ----------

  function verificacion() {
    var campo = formulario ? formulario.querySelector('[name="cf-turnstile-response"]') : null;
    return campo ? campo.value : '';
  }

  function reiniciarVerificacion() {
    if (aPaginaCompleta && window.turnstile && typeof window.turnstile.reset === 'function') {
      try {
        window.turnstile.reset();
      } catch (e) {
        // El desafío se vuelve a pedir en la página.
      }
    }
  }

  function ocupado(si) {
    buscando = si;
    if (enviar) {
      enviar.disabled = si;
    }

    if (formulario) {
      formulario.setAttribute('aria-busy', si ? 'true' : 'false');
    }
  }

  function motivo(problema) {
    var errores = problema && Array.isArray(problema.errores) ? problema.errores : [];
    for (var i = 0; i < errores.length; i++) {
      if (errores[i] && errores[i].campo === 'motivo') {
        return errores[i].clave;
      }
    }

    return '';
  }

  function pintarProblema(codigo, problema) {
    switch (codigo) {
      case 'ECO-ASI-OCUPADO':
        aviso('warning', 'El asistente está ocupado', 'Hay muchas consultas en este momento. Inténtalo de nuevo en unos segundos.');
        break;
      case 'ECO-LIMITE-EXCEDIDO':
        aviso('warning', 'Hiciste muchas consultas seguidas', 'Espera ' + ((problema && problema.retryAfterSeconds) || 60) + ' segundos antes de volver a preguntar.');
        break;
      case 'ECO-ASI-CONSULTA-DEMASIADO-LARGA':
        aviso('error', 'Tu consulta es demasiado larga', 'Escribe ' + MAXIMO + ' caracteres como máximo.');
        break;
      case 'ECO-ASI-CUERPO-DEMASIADO-GRANDE':
      case 'ECO-VALIDACION-INVALIDA':
        aviso('error', 'No pudimos leer tu consulta', 'Escribe tu pregunta e inténtalo de nuevo.');
        break;
      case 'ECO-VERIFICACION-REQUERIDA':
      case 'ECO-VERIFICACION-FALLIDA':
        aviso('warning', 'Confirma que eres una persona', aPaginaCompleta
          ? 'Completa la verificación de abajo y vuelve a enviar tu pregunta.'
          : 'Para seguir, completa una verificación rápida en la página del asistente; tu conversación sigue en esta pestaña.', aPaginaCompleta ? null : { ruta: '/asistente', texto: 'Ir a verificar' });
        break;
      case 'ECO-ASI-SOLO-CLIENTES':
        olvidar();
        quitarFormulario();
        aviso('info', 'Ingresa con tu cuenta de cliente', 'El asistente es para clientes con cuenta.', { ruta: '/ingreso', texto: 'Ingresar' });
        break;
      case 'ECO-TEXTOS-PENDIENTES':
        quitarFormulario();
        aviso('info', 'Acepta la política de privacidad', 'Actualizamos la política de privacidad: ahora explica cómo se tratan las consultas al asistente. Acéptala para seguir usándolo.', { ruta: '/textos/aceptar', texto: 'Revisar y aceptar' });
        break;
      case 'ECO-ASI-NO-DISPONIBLE':
        switch (motivo(problema)) {
          case 'tope-diario':
            quitarFormulario();
            aviso('info', 'Disponible otra vez mañana', 'El asistente alcanzó su límite de uso de hoy. La tienda funciona con normalidad.');
            break;
          case 'apagado':
            quitarFormulario();
            aviso('info', 'El asistente no está disponible', 'Lo reactivaremos pronto. Puedes buscar libros con el buscador de la tienda.');
            break;
          default:
            aviso('error', 'El asistente no está disponible', 'Puedes seguir comprando con normalidad. Vuelve a intentarlo más tarde.');
        }

        break;
      default:
        aviso('error', 'El asistente no está disponible', 'Puedes seguir comprando con normalidad. Vuelve a intentarlo más tarde.');
    }
  }

  function consultar(valor) {
    if (buscando || !formulario) {
      return;
    }

    var pregunta = (valor || '').replace(/\s+$/, '');
    if (!pregunta.trim()) {
      texto.focus();
      return;
    }

    quitarAvisos();
    if (pregunta.length > MAXIMO) {
      pintarProblema('ECO-ASI-CONSULTA-DEMASIADO-LARGA');
      return;
    }

    sinSugerencias();
    ocupado(true);
    var propia = burbujaPropia(pregunta);
    var espera = buscandoEnElLog();
    var previa = leer();
    var turnos = previa ? previa.turnos : [];
    var cuerpo = new URLSearchParams();
    cuerpo.append('consulta', pregunta);
    turnos.forEach(function (turno) {
      cuerpo.append('previas', turno.pregunta);
    });
    turnos.forEach(function (turno) {
      (turno.obras || []).forEach(function (obra) {
        cuerpo.append('obras', obra);
      });
    });
    cuerpo.append('marca', marca);
    var token = verificacion();
    if (token) {
      cuerpo.append('cf-turnstile-response', token);
    }

    var meta = document.querySelector('meta[name="csrf-token"]');
    var cabeceras = { 'Accept': 'text/html, application/problem+json', 'Content-Type': 'application/x-www-form-urlencoded' };
    if (meta && meta.content) {
      cabeceras['RequestVerificationToken'] = meta.content;
    }

    fetch('/asistente/consultas', { method: 'POST', body: cuerpo.toString(), headers: cabeceras, credentials: 'same-origin', redirect: 'error' })
      .then(function (respuesta) {
        var tipo = respuesta.headers.get('Content-Type') || '';
        if (respuesta.ok && tipo.indexOf('text/html') === 0) {
          return respuesta.text().then(function (html) {
            var documento = new DOMParser().parseFromString(html, 'text/html');
            var nodo = documento.querySelector('[data-asi-respuesta]');
            espera.remove();
            if (!nodo) {
              pintarProblema('');
              return;
            }

            // El servidor devuelve la pregunta ya redactada: es la que se guarda y la que queda a la vista.
            var redactada = nodo.getAttribute('data-pregunta') || '';
            propia.firstChild.textContent = redactada;
            log.appendChild(document.adoptNode(nodo));
            nodo.scrollIntoView({ block: 'nearest' });
            var obras = (nodo.getAttribute('data-obras') || '').split(',').filter(function (o) {
              return o;
            });
            turnos.push({ pregunta: redactada, obras: obras });
            guardar(turnos);
            if (texto) {
              texto.value = '';
              cuenta.textContent = '0/' + MAXIMO;
            }
          });
        }

        return respuesta.json().catch(function () {
          return null;
        }).then(function (problema) {
          espera.remove();
          propia.remove();
          pintarProblema(problema && problema.code ? problema.code : '', problema);
        });
      })
      .catch(function () {
        espera.remove();
        propia.remove();
        pintarProblema('');
      })
      .then(function () {
        ocupado(false);
        reiniciarVerificacion();
        if (texto && formulario) {
          texto.focus();
        }
      });
  }

  if (formulario) {
    formulario.addEventListener('submit', function (evento) {
      evento.preventDefault();
      consultar(texto.value);
    });

    texto.addEventListener('input', function () {
      cuenta.textContent = texto.value.length + '/' + MAXIMO;
    });

    texto.addEventListener('keydown', function (evento) {
      if (evento.key === 'Enter' && !evento.shiftKey && !evento.isComposing) {
        evento.preventDefault();
        consultar(texto.value);
      }
    });

    log.addEventListener('click', function (evento) {
      var sugerencia = evento.target instanceof Element ? evento.target.closest('[data-asi-sugerencia]') : null;
      if (sugerencia) {
        consultar(sugerencia.getAttribute('data-asi-sugerencia'));
      }
    });
  }
})();
