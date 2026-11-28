/* Ventas > Cargar Excel: la parte visual y de bloqueo de la carga del archivo.
   - Zona para soltar el archivo con sus estados: libre, leyendo, cargando, error y listo.
   - Pasos de arriba (1. Elegir archivo ... 4. Cargar) que siguen lo que pasa.
   - Mientras se lee o se carga, no se puede elegir otro archivo ni cambiar de pestaña.
   La lógica de datos (leer, mostrar, cargar) vive en VentasImportar.js, que usa esto como window.VentasImportUI. */
(function () {
    'use strict';
    const drop = document.getElementById('vxDrop');
    const input = document.getElementById('vxFile');
    if (!drop || !input) return;

    const wizard = document.getElementById('vxWizard');
    const previewHost = document.getElementById('vxPreview');
    const localSelect = document.getElementById('vxImportLocal');
    const prelocal = localSelect ? localSelect.closest('.vx-prelocal') : null;
    const tabsNav = document.getElementById('vxTabs');
    const MAX_MB = 25, MAX_BYTES = MAX_MB * 1024 * 1024;

    const esc = s => String(s == null ? '' : s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    const sizeText = bytes => bytes >= 1048576
        ? `${(bytes / 1048576).toFixed(1).replace('.', ',')} MB`
        : `${Math.max(1, Math.round(bytes / 1024))} KB`;

    let busy = false, held = false, kind = '', startedAt = 0, timer = 0, shownMsg = '';

    /* ---------- Textos de cada trabajo ---------- */
    const WORK = {
        reading: {
            title: 'Leyendo el archivo…',
            msg: 'Esto puede tardar unos segundos. No cierres esta pantalla.',
            slowAt: 12,
            slowMsg: 'Seguimos leyendo. Si el archivo tiene muchas filas, puede tardar un poco más.',
            stepLabel: 'Leyendo el archivo…'
        },
        importing: {
            title: 'Cargando las ventas…',
            msg: 'Esto puede tardar hasta un minuto si hay muchas ventas. No cierres esta pantalla.',
            slowAt: 40,
            slowMsg: 'Ya falta poco. Seguimos cargando, no cierres esta pantalla.',
            stepLabel: 'Cargando…'
        }
    };
    function elapsedText(s) {
        if (s < 3) return '';
        if (s < 60) return `Van ${s} segundos`;
        const m = Math.floor(s / 60), r = s % 60;
        return `Van ${m} ${m === 1 ? 'minuto' : 'minutos'}${r ? ` y ${r} ${r === 1 ? 'segundo' : 'segundos'}` : ''}`;
    }

    /* ---------- Pasos de arriba ---------- */
    const items = wizard ? Array.from(wizard.querySelectorAll('li')) : [];
    const labels = items.map(li => li.textContent.replace(/^\s*\d+\.\s*/, '').trim());
    items.forEach(li => {
        li.innerHTML = '<span class="vx-step-dot" aria-hidden="true"></span><span class="vx-step-label"></span><span class="visually-hidden vx-step-state"></span>';
    });
    let current = 1;
    function paintSteps() {
        items.forEach((li, i) => {
            const n = i + 1;
            const done = n < current, here = n === current;
            const working = here && ((kind === 'reading' && n === 1) || (kind === 'importing' && n === 4));
            li.classList.toggle('is-done', done);
            li.classList.toggle('is-active', here);
            li.classList.toggle('is-busy', working);
            if (here) li.setAttribute('aria-current', 'step'); else li.removeAttribute('aria-current');
            li.querySelector('.vx-step-dot').innerHTML = done ? '<i class="fa fa-check"></i>' : working ? '<i class="fa fa-spinner fa-spin"></i>' : String(n);
            li.querySelector('.vx-step-label').textContent = working ? WORK[kind].stepLabel : labels[i];
            li.querySelector('.vx-step-state').textContent = done ? ' (hecho)' : here ? (working ? ' (en curso)' : ' (paso actual)') : '';
        });
    }
    /** n = paso en el que estamos (1 a 4). Los anteriores quedan hechos; 5 deja todo hecho. */
    function steps(n) { current = Math.max(1, Math.min(5, n)); paintSteps(); }

    /* ---------- Zona del archivo ---------- */
    const live = document.createElement('div');
    live.className = 'vx-upload-live';
    live.id = 'vxLive';
    live.tabIndex = -1;
    live.setAttribute('role', 'status');
    live.setAttribute('aria-live', 'polite');
    drop.appendChild(live);

    function fileChip(file) {
        if (!file || !file.name) return '';
        return `<p class="vx-live-file"><i class="fa fa-file-excel-o" aria-hidden="true"></i><strong title="${esc(file.name)}">${esc(file.name)}</strong>${file.size ? `<small>${sizeText(file.size)}</small>` : ''}</p>`;
    }
    const bar = '<div class="vx-progress" role="progressbar" aria-label="En curso" aria-busy="true"><span></span></div>';

    function setState(state, html) {
        if (state) drop.dataset.state = state; else delete drop.dataset.state;
        drop.classList.toggle('is-busy', busy);
        if (busy) drop.setAttribute('aria-busy', 'true'); else drop.removeAttribute('aria-busy');
        live.innerHTML = html || '';
    }
    function workHtml(file) {
        const w = WORK[kind];
        return `<span class="vx-live-ico" aria-hidden="true"><i class="fa fa-spinner fa-spin"></i></span>
            <h2>${w.title}</h2>
            ${fileChip(file)}
            ${bar}
            <p class="vx-live-msg" data-vx-msg>${w.msg}</p>
            <p class="vx-live-time" data-vx-elapsed aria-hidden="true"></p>`;
    }

    /* ---------- Bloqueo mientras se trabaja ---------- */
    function lockPreview(on) {
        if (!previewHost) return;
        previewHost.classList.toggle('is-locked', on);
        previewHost.querySelectorAll('button, input, select, textarea').forEach(el => {
            if (on) {
                if (!el.disabled) { el.disabled = true; el.dataset.vxLocked = '1'; }
            } else if (el.dataset.vxLocked) {
                el.disabled = false; delete el.dataset.vxLocked;
            }
        });
    }
    function lockTabs(on) {
        if (wizard) wizard.classList.toggle('is-locked', on);
        if (!tabsNav) return;
        tabsNav.classList.toggle('is-locked', on);
        tabsNav.querySelectorAll('.vx-tab:not(.is-active)').forEach(b => {
            if (on && !b.disabled) { b.disabled = true; b.dataset.vxLocked = '1'; }
        });
        if (!on) tabsNav.querySelectorAll('.vx-tab[data-vx-locked]').forEach(b => { b.disabled = false; delete b.dataset.vxLocked; });
    }
    function lock(on) {
        input.disabled = on;
        const choose = document.getElementById('vxChoose');
        if (choose) choose.disabled = on;
        if (localSelect) localSelect.disabled = on;
        if (prelocal) prelocal.classList.toggle('is-locked', on);
        lockTabs(on || held);
        if (kind === 'importing' || !on) lockPreview(on);
    }
    /** Para la carga de varios archivos (VentasImportarLote.js): avisa antes de cerrar la pantalla y frena el cambio de pestaña,
     *  pero deja la zona de archivos libre para seguir sumando. */
    function hold(on) {
        held = !!on;
        lockTabs(held || busy);
    }
    window.addEventListener('beforeunload', e => {
        if (!busy && !held) return;
        e.preventDefault();
        e.returnValue = '';
    });

    /* ---------- Reloj: tiempo transcurrido y mensajes para esperar tranquilo ---------- */
    function tick() {
        const w = WORK[kind];
        if (!w) return;
        const s = Math.floor((Date.now() - startedAt) / 1000);
        const msg = s >= w.slowAt ? w.slowMsg : w.msg;
        document.querySelectorAll('[data-vx-elapsed]').forEach(el => { el.textContent = elapsedText(s); });
        if (msg !== shownMsg) {
            shownMsg = msg;
            document.querySelectorAll('[data-vx-msg]').forEach(el => { el.textContent = msg; });
        }
    }
    function progressBox() {
        const w = WORK.importing;
        return `<div class="vxi-progress-box" id="vxActionProgress" role="status" tabindex="-1">
            <div class="vxi-progress-head"><i class="fa fa-spinner fa-spin" aria-hidden="true"></i><strong>${w.title}</strong><span class="vx-live-time" data-vx-elapsed aria-hidden="true"></span></div>
            ${bar}
            <p class="vx-live-msg" data-vx-msg>${w.msg}</p>
        </div>`;
    }

    /* ---------- API ---------- */
    /** Empieza a leer ('reading') o a cargar ('importing'): bloquea todo lo que permitiría cambiar de archivo. */
    function begin(what, file) {
        if (!WORK[what]) return;
        busy = true; kind = what; startedAt = Date.now(); shownMsg = '';
        lock(true);
        setState(what, workHtml(file));
        live.setAttribute('aria-live', what === 'importing' ? 'off' : 'polite');
        steps(what === 'reading' ? 1 : 4);
        if (what === 'importing') {
            const bar2 = document.getElementById('vxActionBar');
            if (bar2) {
                bar2.querySelector('#vxActionProgress')?.remove();
                bar2.insertAdjacentHTML('afterbegin', progressBox());
                bar2.querySelector('#vxActionProgress').focus({ preventScroll: true });
            }
        } else {
            live.focus({ preventScroll: true });
        }
        clearInterval(timer);
        timer = setInterval(tick, 1000);
        tick();
    }
    /** Termina el trabajo y vuelve a permitir todo. Después hay que llamar a idle(), error() o success(). */
    function end() {
        busy = false;
        clearInterval(timer); timer = 0;
        document.getElementById('vxActionProgress')?.remove();
        const was = kind;
        lock(false);
        kind = '';
        drop.classList.remove('is-busy', 'is-denied');
        drop.removeAttribute('aria-busy');
        live.setAttribute('aria-live', 'polite');
        paintSteps();
        return was;
    }
    function idle() {
        setState('', '');
        input.value = '';
        steps(1);
    }
    function error(title, message, file) {
        setState('error', `<span class="vx-live-ico vx-live-ico--bad" aria-hidden="true"><i class="fa fa-exclamation-triangle"></i></span>
            <h2>${esc(title)}</h2>
            ${fileChip(file)}
            <p class="vx-live-msg">${esc(message)}</p>
            <button class="btn btn-new" type="button" data-vx-pick><i class="fa fa-refresh" aria-hidden="true"></i> Probar de nuevo</button>
            <p class="vx-live-hint">También podés arrastrar otro archivo hasta acá.</p>`);
        input.value = '';
        const retry = live.querySelector('[data-vx-pick]');
        if (retry) retry.focus({ preventScroll: true });
    }
    function success(message, file) {
        setState('done', `<span class="vx-live-ico vx-live-ico--ok" aria-hidden="true"><i class="fa fa-check"></i></span>
            <h2>¡Listo!</h2>
            ${fileChip(file)}
            <p class="vx-live-msg">${esc(message)}</p>
            <button class="btn btn-outline-secondary" type="button" data-vx-pick><i class="fa fa-upload" aria-hidden="true"></i> Cargar otro archivo</button>`);
        input.value = '';
        steps(5);
        live.focus({ preventScroll: true });
    }
    /** Revisa lo que eligió la persona. Devuelve { file } si sirve, { error } con un mensaje claro si no, o {} si no eligió nada. */
    function check(list) {
        const files = Array.from(list || []);
        if (!files.length) return {};
        // Con varios archivos, VentasImportarLote.js revisa de a uno.
        if (files.length > 1) return { error: 'Elegiste más de un archivo y no se pudo armar el lote. Recargá la página y probá de nuevo.' };
        const f = files[0];
        const name = f.name || '';
        const ext = ((name.match(/\.([^.]+)$/) || [])[1] || '').toLowerCase();
        if (ext === 'xls') return { error: 'Este Excel es de una versión muy vieja (.xls) y no lo podemos leer. Abrilo en Excel, elegí «Guardar como» y guardalo como «Libro de Excel (.xlsx)».', file: f };
        if (ext === 'csv') return { error: 'Este archivo es un CSV y necesitamos un Excel. Abrilo en Excel, elegí «Guardar como» y guardalo como «Libro de Excel (.xlsx)».', file: f };
        if (ext !== 'xlsx' && ext !== 'xlsm') return { error: 'Este archivo no es un Excel. Tiene que terminar en .xlsx o .xlsm.', file: f };
        if (!f.size) return { error: 'Este archivo está vacío. Elegí otro.', file: f };
        if (f.size > MAX_BYTES) return { error: `Este archivo pesa ${sizeText(f.size)} y el máximo es ${MAX_MB} MB. Probá con un período más corto.`, file: f };
        return { file: f };
    }
    /** Traduce un fallo técnico a una frase que entienda cualquiera. */
    function friendly(e, fallback) {
        if (e && (e.name === 'TypeError' || /failed to fetch|networkerror|load failed/i.test(e.message || ''))) {
            return 'No pudimos comunicarnos con el sistema. Revisá tu conexión a internet y probá de nuevo.';
        }
        if (e && e.status === 413) return `El archivo es demasiado grande. El máximo es ${MAX_MB} MB.`;
        if (e && e.status === 401) return 'Tu sesión venció. Volvé a iniciar sesión.';
        return (e && e.message) || fallback || 'Ocurrió un problema. Probá de nuevo.';
    }

    /* ---------- Elegir o soltar el archivo ---------- */
    let handler = null, depth = 0;
    const hasFiles = e => Array.from((e.dataTransfer && e.dataTransfer.types) || []).indexOf('Files') >= 0;
    const mark = on => {
        drop.classList.toggle('is-over', on && !busy);
        drop.classList.toggle('is-denied', on && busy);
    };
    drop.addEventListener('dragenter', e => { if (!hasFiles(e)) return; e.preventDefault(); depth++; mark(true); });
    drop.addEventListener('dragover', e => {
        if (!hasFiles(e)) return;
        e.preventDefault();
        e.dataTransfer.dropEffect = busy ? 'none' : 'copy';
        mark(true);
    });
    drop.addEventListener('dragleave', () => { depth = Math.max(0, depth - 1); if (!depth) mark(false); });
    drop.addEventListener('drop', e => {
        e.preventDefault(); depth = 0; mark(false);
        if (busy || !handler) return;
        handler(Array.from(e.dataTransfer.files || []));
    });
    // Si se suelta un archivo afuera de la zona mientras se trabaja, el navegador lo abriría y se perdería todo.
    ['dragover', 'drop'].forEach(type => window.addEventListener(type, e => {
        if (busy && hasFiles(e)) { e.preventDefault(); if (e.dataTransfer) e.dataTransfer.dropEffect = 'none'; }
    }));
    drop.addEventListener('click', e => {
        if (busy) { e.preventDefault(); return; }
        if (e.target === input) return;
        const button = e.target.closest('button');
        const free = !drop.dataset.state;
        if ((button && (button.id === 'vxChoose' || button.hasAttribute('data-vx-pick'))) || (free && !button)) input.click();
    });
    input.addEventListener('change', () => {
        const list = Array.from(input.files || []);
        input.value = '';
        if (busy || !handler || !list.length) return;
        handler(list);
    });

    window.VentasImportUI = {
        onFiles(fn) { handler = fn; },
        isBusy: () => busy,
        begin, end, idle, error, success, steps, check, friendly, hold
    };
    paintSteps();
})();
