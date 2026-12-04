// El pago con Mercado Pago (T63; PAG-55, PAG-56, PAG-64): el formulario de tarjeta es el Card Payment Brick de la pasarela y Yape es un formulario propio.
// Reglas: ningún dato de tarjeta pasa por BabelHub (los campos viven en marcos de la pasarela); el código OTP de Yape sale del campo, se entrega al SDK y se borra: nunca se envía a BabelHub, no se guarda en el almacenamiento ni en la dirección;
// al servidor solo viajan el token, el documento (tarjeta), el celular (Yape) y la marca de la tarjeta, por el formulario oculto. Sin eval ni estilos propios en línea.
(function () {
  'use strict';

  var raiz = document.getElementById('bh-pago-mp');
  var formulario = document.getElementById('formulario-de-pago');
  if (!raiz || !formulario) {
    return;
  }

  var contenido = raiz.querySelector('[data-bh-mp-contenido]');
  var sinSdk = raiz.querySelector('[data-bh-sdk-no-disponible]');
  var mensaje = document.getElementById('bh-mp-error');
  var textoDelMensaje = mensaje.querySelector('[data-bh-mp-error-texto]');
  var cargando = raiz.querySelector('[data-bh-mp-cargando]');
  var procesando = raiz.querySelector('[data-bh-mp-procesando]');
  var enviado = false;

  function ocultarCargando() {
    if (cargando) { cargando.classList.add('hidden'); }
  }

  function noDisponible() {
    ocultarCargando();
    if (contenido) { contenido.classList.add('hidden'); }
    if (sinSdk) { sinSdk.classList.remove('hidden'); }
  }

  function error(texto) {
    textoDelMensaje.textContent = texto;
    mensaje.classList.remove('hidden');
    mensaje.focus();
  }

  function limpiarError() {
    textoDelMensaje.textContent = '';
    mensaje.classList.add('hidden');
  }

  function campo(nombre) {
    return formulario.elements.namedItem(nombre);
  }

  // Entrega los datos mínimos al servidor con el formulario oculto (con su protección contra falsificación) y lo envía una sola vez.
  function enviar(medio, token, documento, celular, metodo) {
    if (enviado) { return; }
    enviado = true;
    // El servidor puede tardar unos segundos en cobrar: se avisa y no se admite otro envío.
    raiz.setAttribute('aria-busy', 'true');
    if (procesando) { procesando.classList.remove('hidden'); }
    var botonDeYape = document.getElementById('bh-yape-pagar');
    if (botonDeYape) { botonDeYape.disabled = true; }
    campo('medio').value = medio;
    campo('tokenDelMedio').value = token;
    campo('documento').value = documento || '';
    campo('celular').value = celular || '';
    campo('metodoDePago').value = metodo || '';
    formulario.submit();
  }

  if (typeof window.MercadoPago !== 'function') {
    noDisponible();
    return;
  }

  var mp;
  try {
    mp = new window.MercadoPago(raiz.getAttribute('data-llave-publica'), { locale: 'es-PE' });
  } catch (e) {
    noDisponible();
    return;
  }

  // Tarjeta: el Brick tokeniza y entrega el token, la marca y el documento; el importe y las cuotas que trae no se usan (el servidor fija ambos).
  mp.bricks().create('cardPayment', 'bh-brick-tarjeta', {
    initialization: { amount: Number(raiz.getAttribute('data-total')) },
    customization: { paymentMethods: { minInstallments: 1, maxInstallments: 1 } },
    callbacks: {
      onReady: function () { ocultarCargando(); limpiarError(); },
      onError: function () { ocultarCargando(); error('No pudimos mostrar el formulario de la tarjeta. No se te cobró nada; vuelve a intentarlo.'); },
      onSubmit: function (datos) {
        var documento = datos && datos.payer && datos.payer.identification ? datos.payer.identification.number : '';
        enviar('tarjeta', datos.token, documento, '', datos.payment_method_id);
        return Promise.resolve();
      }
    }
  });

  // Yape: el celular y el código se validan por su forma y el SDK entrega un token de un solo uso.
  var panelTarjeta = document.getElementById('bh-panel-tarjeta');
  var panelYape = document.getElementById('bh-panel-yape');
  Array.prototype.forEach.call(document.querySelectorAll('input[name="bh-medio-ui"]'), function (radio) {
    radio.addEventListener('change', function () {
      limpiarError();
      var esYape = radio.value === 'yape' && radio.checked;
      panelYape.classList.toggle('hidden', !esYape);
      panelTarjeta.classList.toggle('hidden', esYape);
    });
  });

  var botonYape = document.getElementById('bh-yape-pagar');
  botonYape.addEventListener('click', function () {
    limpiarError();
    var celular = document.getElementById('bh-yape-celular');
    var otp = document.getElementById('bh-yape-otp');
    if (!/^[0-9]{9}$/.test(celular.value)) { error('Escribe tu celular de Yape con nueve dígitos.'); celular.focus(); return; }
    if (!/^[0-9]{6}$/.test(otp.value)) { error('Escribe el código de seis dígitos de tu app de Yape.'); otp.focus(); return; }
    botonYape.disabled = true;
    var numero = celular.value;
    mp.yape({ otp: otp.value, phoneNumber: numero }).create().then(function (respuesta) {
      otp.value = '';
      if (!respuesta || !respuesta.id) { throw new Error('sin token'); }
      enviar('yape', respuesta.id, '', numero, 'yape');
    }).catch(function () {
      otp.value = '';
      botonYape.disabled = false;
      error('No pudimos validar tu código de Yape. No se te cobró nada; revisa el código e inténtalo de nuevo.');
    });
  });
})();
