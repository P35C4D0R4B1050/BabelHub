// Prototipo v3 de BabelHub: solo mejoras progresivas para recorrer la maqueta. Sin dependencias, sin eval, sin estilos en línea.
// Sin este archivo todo se lee y los formularios navegan; el tema sigue al dispositivo.
(function () {
  'use strict';

  // ---------- Tema: «dispositivo» no fija data-theme (manda prefers-color-scheme, como en la aplicación) ----------
  var CLAVE = 'bh3_tema';
  var TEMAS = { claro: 'babelhub', oscuro: 'babelhub-dark' };
  var guardar = function (v) { try { localStorage.setItem(CLAVE, v); } catch (e) { /* sin almacenamiento */ } };
  var leer = function () { try { return localStorage.getItem(CLAVE) || 'dispositivo'; } catch (e) { return 'dispositivo'; } };
  var aplicar = function (v) {
    if (TEMAS[v]) document.documentElement.setAttribute('data-theme', TEMAS[v]);
    else document.documentElement.removeAttribute('data-theme');
  };

  var url = new URL(location.href);
  var pedido = url.searchParams.get('tema');
  if (pedido) {
    guardar(pedido);
    url.searchParams.delete('tema');
    history.replaceState(null, '', url);
  }
  aplicar(leer());

  var listo = function (fn) {
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', fn);
    else fn();
  };

  listo(function () {
    var marcar = function () {
      var actual = leer();
      document.querySelectorAll('[data-bh-tema] button[name="tema"]').forEach(function (b) {
        b.setAttribute('aria-pressed', String(b.value === actual));
      });
    };
    marcar();
    document.querySelectorAll('[data-bh-tema]').forEach(function (f) {
      f.addEventListener('submit', function (e) {
        e.preventDefault();
        var v = e.submitter && e.submitter.value;
        if (!v) return;
        guardar(v);
        aplicar(v);
        marcar();
      });
    });

    // ---------- Ficha: la cantidad máxima sigue a la sucursal elegida (data-bh-sucursal-de-ficha, data-bh-maximo) ----------
    document.querySelectorAll('select[data-bh-sucursal-de-ficha]').forEach(function (sel) {
      var campo = sel.form && sel.form.querySelector('input[name="cantidad"]');
      var ayuda = sel.form && sel.form.querySelector('[data-bh-maximo-texto]');
      var actualizar = function () {
        var op = sel.selectedOptions[0];
        var max = Number(op && op.getAttribute('data-bh-maximo')) || 20;
        if (!campo) return;
        campo.max = String(max);
        if (Number(campo.value) > max) campo.value = String(max);
        if (ayuda) ayuda.textContent = sel.value ? 'Máximo ' + max + (max === 1 ? ' unidad' : ' unidades') + ' en esta sucursal.' : '';
      };
      sel.addEventListener('change', actualizar);
      actualizar();
    });

    // ---------- Carrito: la cantidad se actualiza sola (form[data-bh-cantidad]); sin JavaScript queda «Actualizar» ----------
    document.querySelectorAll('form[data-bh-cantidad]').forEach(function (f) {
      var campo = f.querySelector('input[name="cantidad"]');
      var anuncio = document.querySelector('[data-bh-anuncio]');
      if (!campo) return;
      campo.addEventListener('change', function () {
        // Nunca más de lo que atiende la sucursal (atributo max) ni menos de una unidad, como hace la aplicación.
        var max = Number(campo.max) || 20;
        var pedido = Math.floor(Number(campo.value)) || 1;
        var cantidad = Math.min(Math.max(pedido, 1), max);
        campo.value = String(cantidad);
        var precio = Number(f.getAttribute('data-precio'));
        var total = f.closest('article') && f.closest('article').querySelector('[data-bh-importe]');
        if (total && precio) {
          total.textContent = 'S/ ' + (precio * cantidad).toFixed(2).replace('.', ',');
          var unidades = total.parentElement.querySelector('[data-bh-unidades]');
          if (unidades) unidades.textContent = String(cantidad);
          total.classList.remove('bh-bump'); void total.offsetWidth; total.classList.add('bh-bump');
        }
        if (anuncio) anuncio.textContent = pedido > max ? 'Ajustamos la cantidad a ' + max + ', el máximo disponible en su sucursal.' : 'Cantidad actualizada.';
        campo.focus();
      });
    });

    // ---------- Imprimir (data-bh-imprimir) ----------
    document.querySelectorAll('[data-bh-imprimir]').forEach(function (b) {
      b.addEventListener('click', function () { window.print(); });
    });

    // ---------- Índice infinito: copiar enlace ----------
    var copiar = document.getElementById('copiar-enlace');
    if (copiar) {
      copiar.hidden = false;
      copiar.addEventListener('click', function () {
        var campo = document.getElementById('direccion-de-la-pagina');
        var aviso = document.getElementById('aviso-de-copia');
        var texto = location.origin + (copiar.getAttribute('data-ruta') || '');
        var ok = function () { aviso.textContent = 'Enlace copiado.'; };
        var no = function () { aviso.textContent = 'Copia el enlace desde el campo de dirección.'; if (campo) campo.select(); };
        if (navigator.clipboard) navigator.clipboard.writeText(texto).then(ok, no); else no();
      });
    }

    // ---------- «Sorpréndeme»: transición corta antes de ir a la ficha ----------
    document.querySelectorAll('[data-bh-sorpresa]').forEach(function (a) {
      a.addEventListener('click', function (e) {
        if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
        e.preventDefault();
        document.body.classList.add('bh-sale');
        setTimeout(function () { location.href = a.href; }, 240);
      });
    });

    // ---------- Foco inicial en avisos (data-bh-foco-inicial) solo si la pantalla no tiene variantes de muestra ----------
    var inicial = document.querySelector('main [data-bh-foco-inicial]');
    if (inicial && !inicial.closest('.bh-variantes')) inicial.focus({ preventScroll: true });
  });
})();
