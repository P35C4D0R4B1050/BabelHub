// Buscador de tablas y listas (form[data-bh-buscador]): búsqueda con autocompletado (combobox ARIA 1.2), filtros en el
// panel del embudo, filtros activos con «Limpiar», conteo, paginación y estado vacío. Mejora progresiva: sin este archivo
// el formulario se envía por GET con los mismos nombres de campo (q, filtros y pagina) y el servidor filtra.
// Las filas llevan data-bh-fila, data-bh-f-<campo>="valor otro" y, si aportan sugerencias, data-bh-sugerir="a|b".
// Sin dependencias, sin eval, sin estilos en línea (solo atributos hidden y clases).
(function () {
  'use strict';

  var normal = function (t) { return String(t || '').normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().trim(); };

  function iniciar(form) {
    var objetivo = document.getElementById(form.getAttribute('data-bh-objetivo'));
    if (!objetivo) return;
    var filas = Array.prototype.slice.call(objetivo.querySelectorAll('[data-bh-fila]'));
    var porPagina = Number(form.getAttribute('data-bh-por-pagina')) || 10;
    var nombreItems = form.getAttribute('data-bh-items') || 'resultados';
    var campo = form.querySelector('input[name="q"]');
    var lista = form.querySelector('[role="listbox"]');
    var anuncioSug = form.querySelector('[data-bh-anuncio-sugerencias]');
    var panel = form.querySelector('details.bh-embudo');
    var activos = form.querySelector('[data-bh-activos]');
    var activosLista = form.querySelector('[data-bh-activos-lista]');
    var numFiltros = form.querySelector('[data-bh-num-filtros]');
    var conteo = document.querySelector('[data-bh-conteo="' + form.id + '"]');
    var vacio = document.querySelector('[data-bh-vacio="' + form.id + '"]');
    var navPag = document.querySelector('[data-bh-paginacion="' + form.id + '"]');
    var contenedor = objetivo.querySelector('[data-bh-contenedor]') || objetivo;
    var pagina = 1;

    // ---------- Estado inicial desde la dirección (lo que enviaría el GET) ----------
    var params = new URL(location.href).searchParams;
    if (campo && params.get('q')) campo.value = params.get('q');
    form.querySelectorAll('.bh-embudo input, .bh-embudo select').forEach(function (c) {
      var valores = params.getAll(c.name);
      if (!valores.length) return;
      if (c.type === 'checkbox' || c.type === 'radio') c.checked = valores.indexOf(c.value) >= 0;
      else c.value = valores[0];
    });
    pagina = Math.max(1, Number(params.get('pagina')) || 1);

    // Sugerencias: los valores que las filas declaran, sin repetir
    var sugerencias = [];
    filas.forEach(function (f) {
      (f.getAttribute('data-bh-sugerir') || '').split('|').forEach(function (s) {
        s = s.trim();
        if (s && sugerencias.indexOf(s) < 0) sugerencias.push(s);
      });
    });

    var filtrosElegidos = function () {
      var porCampo = {};
      form.querySelectorAll('.bh-embudo input:checked, .bh-embudo select').forEach(function (c) {
        if (!c.value) return;
        if (c.type === 'radio' && !c.value) return;
        (porCampo[c.name] = porCampo[c.name] || []).push(c);
      });
      return porCampo;
    };

    function aplicar(opciones) {
      opciones = opciones || {};
      var q = normal(campo && campo.value);
      var elegidos = filtrosElegidos();
      var visibles = filas.filter(function (f) {
        if (q && normal(f.textContent + ' ' + (f.getAttribute('data-bh-sugerir') || '')).indexOf(q) < 0) return false;
        return Object.keys(elegidos).every(function (nombre) {
          var valores = (f.getAttribute('data-bh-f-' + nombre) || '').split(' ');
          return elegidos[nombre].some(function (c) { return valores.indexOf(c.value) >= 0; });
        });
      });
      var paginas = Math.max(1, Math.ceil(visibles.length / porPagina));
      if (opciones.reiniciar) pagina = 1;
      pagina = Math.min(pagina, paginas);
      filas.forEach(function (f) { f.hidden = true; });
      visibles.slice((pagina - 1) * porPagina, pagina * porPagina).forEach(function (f) { f.hidden = false; });

      // Conteo y estado vacío
      var desde = visibles.length ? (pagina - 1) * porPagina + 1 : 0;
      var hasta = Math.min(pagina * porPagina, visibles.length);
      if (conteo) conteo.textContent = visibles.length ? (visibles.length > porPagina ? 'Mostrando ' + desde + '–' + hasta + ' de ' + visibles.length + ' ' + nombreItems : visibles.length + ' ' + (visibles.length === 1 ? (form.getAttribute('data-bh-item') || 'resultado') : nombreItems)) : 'Sin ' + nombreItems + ' con esta búsqueda';
      if (vacio) vacio.hidden = visibles.length > 0;
      contenedor.hidden = visibles.length === 0;

      // Paginación
      if (navPag) {
        navPag.hidden = paginas < 2;
        var ant = navPag.querySelector('[rel="prev"], [data-bh-anterior]');
        var sig = navPag.querySelector('[rel="next"], [data-bh-siguiente]');
        var texto = navPag.querySelector('[data-bh-pagina-texto]');
        if (texto) texto.textContent = 'Página ' + pagina + ' de ' + paginas;
        [[ant, pagina > 1, pagina - 1], [sig, pagina < paginas, pagina + 1]].forEach(function (x) {
          if (!x[0]) return;
          x[0].classList.toggle('btn-disabled', !x[1]);
          if (x[1]) { x[0].removeAttribute('aria-disabled'); x[0].setAttribute('href', '?pagina=' + x[2]); }
          else { x[0].setAttribute('aria-disabled', 'true'); x[0].removeAttribute('href'); }
          x[0].setAttribute('data-bh-ir', String(x[2]));
        });
      }

      // Filtros activos (búsqueda incluida), cada uno con su botón para quitarlo
      var piezas = [];
      if (q) piezas.push({ texto: 'Búsqueda: «' + campo.value.trim() + '»', quitar: function () { campo.value = ''; } });
      Object.keys(elegidos).forEach(function (nombre) {
        elegidos[nombre].forEach(function (c) {
          var grupo = c.closest('[data-bh-grupo]');
          var titulo = grupo ? grupo.getAttribute('data-bh-grupo') : nombre;
          var etiqueta = c.tagName === 'SELECT' ? c.selectedOptions[0].textContent : (c.closest('label') ? c.closest('label').textContent : c.value);
          piezas.push({ texto: titulo + ': ' + etiqueta.trim(), quitar: function () { if (c.tagName === 'SELECT') c.value = ''; else c.checked = false; } });
        });
      });
      if (activos && activosLista) {
        activosLista.textContent = '';
        piezas.forEach(function (p) {
          var li = document.createElement('li');
          var b = document.createElement('button');
          b.type = 'button';
          b.className = 'bh-filtro-activo';
          b.setAttribute('aria-label', 'Quitar el filtro ' + p.texto);
          var span = document.createElement('span');
          span.textContent = p.texto;
          var x = document.createElement('span');
          x.setAttribute('aria-hidden', 'true');
          x.textContent = '×';
          b.appendChild(span); b.appendChild(x);
          b.addEventListener('click', function () {
            p.quitar(); aplicar({ reiniciar: true });
            var primero = activosLista.querySelector('button');
            (primero || campo).focus();
          });
          li.appendChild(b);
          activosLista.appendChild(li);
        });
        activos.hidden = piezas.length === 0;
      }
      var n = Object.keys(elegidos).reduce(function (s, k) { return s + elegidos[k].length; }, 0);
      if (numFiltros) { numFiltros.textContent = String(n); numFiltros.hidden = n === 0; }
      var resumen = form.querySelector('[data-bh-embudo-resumen]');
      if (resumen) resumen.textContent = n ? n + (n === 1 ? ' filtro activo' : ' filtros activos') : 'sin filtros';

      // La dirección refleja lo que enviaría el formulario
      if (!opciones.sinUrl) {
        var u = new URL(location.href);
        ['q', 'pagina'].forEach(function (k) { u.searchParams.delete(k); });
        form.querySelectorAll('.bh-embudo [name]').forEach(function (c) { u.searchParams.delete(c.name); });
        if (q) u.searchParams.set('q', campo.value.trim());
        Object.keys(elegidos).forEach(function (k) { elegidos[k].forEach(function (c) { u.searchParams.append(k, c.value); }); });
        if (pagina > 1) u.searchParams.set('pagina', String(pagina));
        history.replaceState(null, '', u);
      }
    }

    // ---------- Combobox con autocompletado ----------
    var activo = -1;
    var opciones = [];
    function cerrar() {
      if (!lista) return;
      lista.hidden = true;
      campo.setAttribute('aria-expanded', 'false');
      campo.removeAttribute('aria-activedescendant');
      activo = -1;
    }
    function marcarActivo(i) {
      opciones.forEach(function (o, j) { o.setAttribute('aria-selected', String(j === i)); });
      activo = i;
      if (i >= 0) { campo.setAttribute('aria-activedescendant', opciones[i].id); opciones[i].scrollIntoView({ block: 'nearest' }); }
      else campo.removeAttribute('aria-activedescendant');
    }
    function elegir(texto) {
      campo.value = texto;
      cerrar();
      aplicar({ reiniciar: true });
    }
    function sugerir() {
      if (!lista) return;
      var q = normal(campo.value);
      var encontradas = q ? sugerencias.filter(function (s) { return normal(s).indexOf(q) >= 0 && normal(s) !== q; }).slice(0, 6) : [];
      lista.textContent = '';
      opciones = encontradas.map(function (s, i) {
        var li = document.createElement('li');
        li.id = form.id + '-opcion-' + i;
        li.setAttribute('role', 'option');
        li.setAttribute('aria-selected', 'false');
        li.textContent = s;
        li.addEventListener('mousedown', function (e) { e.preventDefault(); });
        li.addEventListener('click', function () { elegir(s); campo.focus(); });
        lista.appendChild(li);
        return li;
      });
      activo = -1;
      if (opciones.length) { lista.hidden = false; campo.setAttribute('aria-expanded', 'true'); }
      else cerrar();
      if (anuncioSug) anuncioSug.textContent = q ? (opciones.length ? opciones.length + (opciones.length === 1 ? ' sugerencia. Usa las flechas para elegirla.' : ' sugerencias. Usa las flechas para elegir una.') : '') : '';
    }
    var espera;
    if (campo) {
      campo.addEventListener('input', function () {
        sugerir();
        clearTimeout(espera);
        espera = setTimeout(function () { aplicar({ reiniciar: true }); }, 180);
      });
      campo.addEventListener('keydown', function (e) {
        var abierta = lista && !lista.hidden;
        if (e.key === 'ArrowDown') {
          e.preventDefault();
          if (!abierta) { sugerir(); return; }
          marcarActivo(activo + 1 >= opciones.length ? 0 : activo + 1);
        } else if (e.key === 'ArrowUp') {
          if (!abierta) return;
          e.preventDefault();
          marcarActivo(activo <= 0 ? opciones.length - 1 : activo - 1);
        } else if (e.key === 'Enter') {
          if (abierta && activo >= 0) { e.preventDefault(); elegir(opciones[activo].textContent); }
        } else if (e.key === 'Escape') {
          if (abierta) { e.preventDefault(); cerrar(); }
          else if (campo.value) { e.preventDefault(); campo.value = ''; aplicar({ reiniciar: true }); }
        } else if (e.key === 'Tab') cerrar();
      });
      campo.addEventListener('blur', function () { setTimeout(cerrar, 0); });
    }

    // ---------- Filtros del embudo: se aplican al cambiar; «Aplicar» cierra el panel ----------
    form.querySelectorAll('.bh-embudo input, .bh-embudo select').forEach(function (c) {
      c.addEventListener('change', function () { aplicar({ reiniciar: true }); });
    });
    form.addEventListener('submit', function (e) {
      e.preventDefault();
      cerrar();
      aplicar({ reiniciar: true });
      if (panel && panel.open && e.submitter && panel.contains(e.submitter)) {
        panel.open = false;
        panel.querySelector('summary').focus();
      }
    });
    document.querySelectorAll('[data-bh-limpiar="' + form.id + '"]').forEach(function (b) {
      b.addEventListener('click', function (e) {
        e.preventDefault();
        if (campo) campo.value = '';
        form.querySelectorAll('.bh-embudo input').forEach(function (c) { if (c.type === 'checkbox' || c.type === 'radio') c.checked = c.hasAttribute('data-bh-predeterminado'); });
        form.querySelectorAll('.bh-embudo select').forEach(function (c) { c.value = ''; });
        aplicar({ reiniciar: true });
        (campo || form.querySelector('summary')).focus();
      });
    });
    if (panel) {
      panel.addEventListener('keydown', function (e) {
        if (e.key === 'Escape' && panel.open) { panel.open = false; panel.querySelector('summary').focus(); }
      });
      document.addEventListener('click', function (e) { if (panel.open && !panel.contains(e.target)) panel.open = false; });
    }
    if (navPag) {
      navPag.addEventListener('click', function (e) {
        var a = e.target.closest('[data-bh-ir]');
        if (!a) return;
        e.preventDefault();
        if (a.getAttribute('aria-disabled') === 'true') return;
        pagina = Number(a.getAttribute('data-bh-ir'));
        aplicar();
        if (conteo) { conteo.setAttribute('tabindex', '-1'); conteo.focus(); }
      });
    }
    aplicar({ sinUrl: true });
  }

  var listo = function (fn) { if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', fn); else fn(); };
  listo(function () { document.querySelectorAll('form[data-bh-buscador]').forEach(iniciar); });
})();
