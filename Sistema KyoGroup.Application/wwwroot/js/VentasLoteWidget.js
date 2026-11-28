/* Cartel flotante (abajo a la izquierda) con el avance de la carga de ventas en segundo plano.
   Está en todas las pantallas del sistema: los Excel se cargan en el servidor, así que la carga sigue aunque cambies de
   pantalla. Mientras haya algo cargándose consulta el estado cada pocos segundos; al terminar queda el resultado
   hasta que lo cierres. Otras pestañas se enteran por localStorage.
   Se usa como window.VentasLoteWidget.refresh() (lo llama Cargar Excel después de mandar cada archivo). */
(function (w) {
    'use strict';
    if (w.VentasLoteWidget) return;
    const FLAG = 'kyo.ventas.lote';
    const OPEN = 'kyo.ventas.lote.open';
    const token = () => w.token || localStorage.getItem('JwtToken') || '';
    if (!token() || !w.fetch) return;

    const esc = s => String(s == null ? '' : s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    const fmt = n => Number(n || 0).toLocaleString('es-AR');
    const plural = (n, one, many) => `${fmt(n)} ${n === 1 ? one : many}`;
    let root = null, timer = 0, data = null, running = false, wasActive = false;
    /** Si mandamos un archivo a la cola, esperamos avisar aunque la carga termine tan rápido que nunca la veamos «activa». */
    let expectCompletion = false;
    let open = false;
    try { open = sessionStorage.getItem(OPEN) === '1'; } catch { /* sin sessionStorage */ }

    async function call(url, method) {
        const response = await fetch(url, { method: method || 'GET', headers: { Authorization: 'Bearer ' + token() } });
        const body = await response.json().catch(() => ({}));
        if (!response.ok) throw Object.assign(new Error(body.mensaje || body.Mensaje || 'No se pudo completar la acción.'), { status: response.status });
        return body;
    }
    const setFlag = on => {
        try { if (on) { if (!localStorage.getItem(FLAG)) localStorage.setItem(FLAG, '1'); } else localStorage.removeItem(FLAG); } catch { /* sin localStorage */ }
    };

    /* ---------- Textos y estados ---------- */
    const STATE = {
        Pendiente: { icon: 'fa-clock-o', label: 'En espera', tone: 'wait' },
        Procesando: { icon: 'fa-spinner fa-spin', label: 'Cargando…', tone: 'run' },
        Listo: { icon: 'fa-check-circle', label: 'Cargado', tone: 'ok' },
        Error: { icon: 'fa-times-circle', label: 'Con error', tone: 'bad' },
        Cancelado: { icon: 'fa-ban', label: 'Cancelado', tone: 'wait' }
    };
    function summary(d) {
        const finished = d.Listos + d.Errores + d.Cancelados;
        if (d.Activo) {
            const current = d.Items.find(i => i.Estado === 'Procesando');
            return {
                tone: 'run', icon: 'fa-spinner fa-spin',
                title: 'Cargando ventas en segundo plano',
                sub: `${fmt(finished)} de ${fmt(d.Total)} ${d.Total === 1 ? 'archivo' : 'archivos'}${current ? ` · ahora: ${current.Archivo}` : ''}`
            };
        }
        if (d.Errores) {
            return {
                tone: 'warn', icon: 'fa-exclamation-triangle',
                title: 'La carga terminó con errores',
                sub: `${plural(d.Listos, 'archivo cargado', 'archivos cargados')} · ${plural(d.Errores, 'con error', 'con errores')}${d.Cancelados ? ` · ${plural(d.Cancelados, 'cancelado', 'cancelados')}` : ''}`
            };
        }
        return {
            tone: 'ok', icon: 'fa-check-circle',
            title: d.Listos ? 'Listo: ventas cargadas' : 'Carga cancelada',
            sub: d.Listos ? `Se ${d.Listos === 1 ? 'cargó' : 'cargaron'} ${plural(d.Listos, 'archivo', 'archivos')} sin problemas.` : `${plural(d.Cancelados, 'archivo cancelado', 'archivos cancelados')}.`
        };
    }

    /* ---------- Dibujo ---------- */
    function ensureRoot() {
        if (root) return root;
        root = document.createElement('aside');
        root.id = 'kyoVentasLote';
        root.className = 'kvl';
        root.hidden = true;
        // El aviso para lectores de pantalla vive afuera de lo que se redibuja, así no se repite en cada consulta.
        root.innerHTML = '<div class="kvl-inner"></div><span class="visually-hidden" role="status" aria-live="polite"></span>';
        root.addEventListener('click', onClick);
        document.body.appendChild(root);
        return root;
    }
    function itemHtml(i) {
        const s = STATE[i.Estado] || STATE.Pendiente;
        const note = (i.Estado === 'Error' || i.Estado === 'Listo') && i.Mensaje ? `<small class="kvl-note">${esc(i.Mensaje)}</small>` : '';
        const retry = i.Estado === 'Error' ? `<button type="button" class="kvl-link" data-kvl="retry" data-id="${esc(i.Id)}"><i class="fa fa-refresh" aria-hidden="true"></i> Reintentar</button>` : '';
        return `<li class="kvl-item kvl-item--${s.tone}">
            <i class="fa ${s.icon}" aria-hidden="true"></i>
            <div class="kvl-item-text"><strong title="${esc(i.Archivo)}">${esc(i.Archivo)}</strong><span>${s.label}</span>${note}</div>${retry}</li>`;
    }
    function paint() {
        if (!data || !data.Total) { if (root) { root.hidden = true; root.querySelector('.kvl-inner').innerHTML = ''; } return; }
        const el = ensureRoot();
        const inner = el.querySelector('.kvl-inner');
        const s = summary(data);
        const finished = data.Listos + data.Errores + data.Cancelados;
        const pct = Math.round(finished * 100 / Math.max(1, data.Total));
        const list = inner.querySelector('.kvl-list');
        const scroll = list ? list.scrollTop : 0;
        el.hidden = false;
        el.className = `kvl kvl--${s.tone}${open ? ' is-open' : ''}`;
        inner.innerHTML = `
            <div class="kvl-head">
                <span class="kvl-ico" aria-hidden="true"><i class="fa ${s.icon}"></i></span>
                <div class="kvl-titles"><strong>${esc(s.title)}</strong><span>${esc(s.sub)}</span></div>
                <button type="button" class="kvl-btn" data-kvl="toggle" aria-expanded="${open ? 'true' : 'false'}" aria-label="${open ? 'Ocultar el detalle' : 'Ver el detalle de cada archivo'}" title="${open ? 'Ocultar detalle' : 'Ver detalle'}"><i class="fa fa-chevron-${open ? 'down' : 'up'}" aria-hidden="true"></i></button>
                ${data.Activo ? '' : '<button type="button" class="kvl-btn" data-kvl="close" aria-label="Cerrar este aviso" title="Cerrar"><i class="fa fa-times" aria-hidden="true"></i></button>'}
            </div>
            <div class="kvl-bar" role="progressbar" aria-valuemin="0" aria-valuemax="100" aria-valuenow="${pct}" aria-label="Avance de la carga"><span style="width:${pct}%"></span></div>
            <div class="kvl-body"${open ? '' : ' hidden'}>
                <ul class="kvl-list">${data.Items.map(itemHtml).join('')}</ul>
                <div class="kvl-actions">
                    <a class="kvl-link" href="/Ventas?sec=importar"><i class="fa fa-upload" aria-hidden="true"></i> Ir a Cargar Excel</a>
                    ${data.Pendientes ? '<button type="button" class="kvl-link kvl-link--bad" data-kvl="cancel"><i class="fa fa-ban" aria-hidden="true"></i> Cancelar los que faltan</button>' : ''}
                </div>
            </div>`;
        const fresh = inner.querySelector('.kvl-list');
        if (fresh) fresh.scrollTop = scroll;
    }
    /** Aviso para lectores de pantalla solo cuando algo cambia de verdad (no en cada consulta). */
    function announce(text) {
        const live = root?.querySelector('[role="status"]');
        if (live) live.textContent = text;
    }

    /* ---------- Consulta ---------- */
    function schedule(ms) {
        clearTimeout(timer);
        timer = setTimeout(refresh, ms);
    }
    async function refresh() {
        if (running) return;
        running = true;
        clearTimeout(timer);
        let failed = false;
        try {
            data = await call('/Ventas/EstadoImportaciones');
        } catch (e) {
            failed = true;
            if (e.status === 401) { running = false; return; }
        }
        running = false;
        if (failed) { if (wasActive) schedule(6000); return; }

        if (!data.Total) setFlag(false); else setFlag(true);
        const active = !!data.Activo;
        const finished = data.Listos + data.Errores + data.Cancelados;
        const batchDone = !active && data.Total > 0 && finished >= data.Total;
        // Terminó de verdad: o la vimos pasar de activa→quieta, o terminó tan rápido que solo la encontramos ya lista.
        const justFinished = (wasActive && !active) || (expectCompletion && batchDone);
        if (justFinished) {
            expectCompletion = false;
            if (data.Errores) { open = true; try { sessionStorage.setItem(OPEN, '1'); } catch { /* ok */ } }
            const s = summary(data);
            paint();
            announce(`${s.title}. ${s.sub}`);
            w.dispatchEvent(new CustomEvent('kyo:ventas-importadas', { detail: data }));
        } else {
            paint();
            if (!wasActive && active) announce('Empezó la carga de ventas en segundo plano.');
        }
        wasActive = active;
        if (active || (expectCompletion && !batchDone)) schedule(document.hidden ? 6000 : 2000);
    }

    /* ---------- Acciones ---------- */
    async function onClick(e) {
        const button = e.target.closest('[data-kvl]');
        if (!button || button.disabled) return;
        const act = button.dataset.kvl;
        try {
            if (act === 'toggle') {
                open = !open;
                try { sessionStorage.setItem(OPEN, open ? '1' : '0'); } catch { /* ok */ }
                paint();
            } else if (act === 'close') {
                await call('/Ventas/DescartarImportaciones', 'POST');
                data = null; wasActive = false; setFlag(false); paint();
            } else if (act === 'cancel') {
                if (!confirm('¿Cancelar los archivos que todavía no empezaron a cargarse? Los que ya se cargaron quedan cargados.')) return;
                button.disabled = true;
                await call('/Ventas/CancelarImportaciones', 'POST');
                refresh();
            } else if (act === 'retry') {
                button.disabled = true;
                await call('/Ventas/ReintentarImportacion?id=' + encodeURIComponent(button.dataset.id), 'POST');
                wasActive = false; expectCompletion = true; refresh();
            }
        } catch (err) {
            alert(err.message || 'No se pudo completar la acción.');
            refresh();
        }
    }

    // Otra pestaña mandó, canceló o cerró algo: se vuelve a consultar.
    w.addEventListener('storage', e => { if (e.key === FLAG) refresh(); });
    document.addEventListener('visibilitychange', () => { if (!document.hidden && wasActive) refresh(); });

    w.VentasLoteWidget = {
        /** Consulta ya mismo (por ejemplo, después de mandar un archivo a cargar). */
        refresh() { expectCompletion = true; setFlag(true); refresh(); }
    };

    // Al abrir cualquier pantalla: si había una carga en curso o sin cerrar, el cartel reaparece.
    const start = () => { try { if (localStorage.getItem(FLAG)) refresh(); } catch { /* ok */ } };
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start); else start();
})(window);
