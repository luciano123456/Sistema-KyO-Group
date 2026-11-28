/* Ventas > Cargar Excel: carga de VARIOS Excel a la vez (lote).
   - Se eligen o sueltan muchos archivos juntos (y se pueden ir sumando más a la lista).
   - Cada archivo se lee solo, de a dos por vez, y queda con su estado: leyendo, listo, falta el local, ya cargado, con error.
   - El local se reconoce solo (por el nombre del archivo o por los locales que trae el resumen diario) y se puede corregir fila por fila
     o aplicar el mismo local a todos de un saque.
   - Los archivos repetidos (en la lista o ya cargados antes) se detectan y no se cargan dos veces.
   - Al confirmar se cargan de a uno: si uno falla, el resto sigue, y después se puede reintentar solo el que falló.
   Si se elige un solo archivo, sigue el camino de siempre (VentasImportar.js). Esta pieza se usa como window.VentasImportLote. */
(function () {
    'use strict';
    const C = window.VentasCore;
    const UI = window.VentasImportUI;
    const host = document.getElementById('vxBatch');
    const drop = document.getElementById('vxDrop');
    const fileInput = document.getElementById('vxFile');
    if (!C || !UI || !host || !drop) return;

    const esc = C.esc;
    const MAX_FILES = 40, READ_PARALLEL = 2;
    const fmt = n => Number(n || 0).toLocaleString('es-AR');
    const plural = (n, one, many) => `${fmt(n)} ${n === 1 ? one : many}`;
    const sizeText = bytes => bytes >= 1048576
        ? `${(bytes / 1048576).toFixed(1).replace('.', ',')} MB`
        : `${Math.max(1, Math.round(bytes / 1024))} KB`;

    let ctx = null;
    let items = [], seq = 0, reading = 0;
    let importing = false, stopRequested = false, replaceAll = false;
    let progress = { done: 0, total: 0, name: '' };
    let lastRun = null, notice = '';
    let dropHtml = null;

    /* ---------- Helpers de datos ---------- */
    const locals = () => (ctx ? ctx.locales() : []);
    const localById = id => locals().find(x => Number(x.Id) === Number(id));
    const dataOf = item => item.preview?.Transaccional || item.preview?.Consolidado;
    const find = id => items.find(x => x.id === Number(id));
    const isTrans = item => item.kind === 'trans';
    const baseName = name => String(name || '').replace(/\.[^.]+$/, '');

    function periodText(x) {
        if (!x.PeriodoDesde && !x.PeriodoHasta) return '—';
        const a = C.date(x.PeriodoDesde), b = C.date(x.PeriodoHasta);
        return a === b ? a : `${a} al ${b}`;
    }

    /** Resume lo leído del Excel en lo que se muestra en la fila, así se puede soltar el detalle pesado al terminar. */
    function buildInfo(item) {
        const x = dataOf(item), trans = isTrans(item);
        item.issues = x.Incidencias || [];
        item.totals = C.issueSummary(item.issues).totals;
        item.info = {
            period: periodText(x),
            stat: trans ? plural(Number(x.CantidadOperaciones || x.Operaciones?.length || 0), 'venta', 'ventas')
                : plural(Number(x.CantidadSnapshots || x.Snapshots?.length || 0), 'día con resumen', 'días con resumen'),
            total: C.money(x.TotalCalculado),
            totalLabel: trans ? 'Total vendido' : 'Venta neta',
            kind: trans ? 'Ventas por ticket' : 'Resumen diario'
        };
    }

    /* ---------- Locales de cada archivo ---------- */
    const chipLocals = item => (item.chips || []).map(id => locals().find(x => String(Number(x.Id)) === id)).filter(Boolean);
    /** Resumen diario: para cada local que trae el Excel, a cuál del sistema corresponde (0 = no se carga). */
    function plan(item) {
        const picked = chipLocals(item);
        return (item.origins || []).map(origin => {
            const found = ctx.findLocal(origin, picked);
            return { origin, id: found ? Number(found.Id) : Number(item.manual[origin] || 0), auto: !!found };
        });
    }
    const needsLocal = item => isTrans(item) ? !item.idLocal : !plan(item).some(p => p.id > 0);

    /** Local cuyo nombre aparece en el nombre del archivo (el más largo si hay varios; nada si hay empate). */
    function guessFromName(fileName) {
        const n = ctx.normName(baseName(fileName));
        const hits = locals().map(l => ({ l, m: ctx.normName(l.Nombre) })).filter(e => e.m.length >= 4 && n.includes(e.m));
        if (!hits.length) return null;
        const best = Math.max(...hits.map(e => e.m.length));
        const top = hits.filter(e => e.m.length === best);
        return top.length === 1 ? top[0].l : null;
    }

    function setupLocals(item, pre) {
        if (isTrans(item)) {
            const byPre = pre && localById(pre) ? String(Number(pre)) : '';
            const guess = byPre ? null : guessFromName(item.file.name);
            item.idLocal = byPre || (guess ? String(Number(guess.Id)) : '');
            item.localSource = byPre ? 'pre' : guess ? 'name' : '';
        } else {
            const x = item.preview.Consolidado;
            item.origins = [...new Set([...(x.Snapshots || []).map(v => v.LocalOrigen), ...(x.Ajustes || []).map(v => v.LocalOrigen)].filter(Boolean))];
            item.chips = ctx.autoChips(item.origins);
            item.manual = {};
        }
    }

    /** Pregunta al sistema si este archivo ya se cargó en el local elegido (sin releer el Excel). */
    async function verifyDb(item) {
        const token = item.vtoken = (item.vtoken || 0) + 1;
        item.dupDb = false;
        if (!isTrans(item) || !item.idLocal || !item.hash) { paintItem(item); paintSummary(); return; }
        try {
            const r = await C.get(`/Ventas/ArchivoYaCargado?hash=${encodeURIComponent(item.hash)}&idLocal=${encodeURIComponent(item.idLocal)}`);
            if (token !== item.vtoken) return;
            item.dupDb = !!(r.yaImportado ?? r.YaImportado);
        } catch { item.dupDb = false; }
        if (!items.includes(item)) return;
        paintItem(item); paintSummary();
    }

    /** Marca los archivos repetidos dentro de la lista (el primero queda, los demás se saltean). */
    function refreshDups() {
        const seen = new Set();
        items.forEach(i => {
            i.dupBatch = false;
            if (!i.hash || !['ready', 'sending', 'failed'].includes(i.status)) return;
            if (seen.has(i.hash)) i.dupBatch = true; else seen.add(i.hash);
        });
    }

    /* ---------- Estado de cada archivo ---------- */
    const loadable = i => i.status === 'ready' || i.status === 'failed';
    /** Por qué un archivo no se puede cargar ahora ('' si se puede). */
    function blocker(item) {
        if (!loadable(item)) return 'status';
        if (item.dupBatch) return 'batch';
        if (needsLocal(item)) return 'local';
        if (item.dupDb && !replaceAll) return 'dup';
        return '';
    }
    const included = i => !blocker(i) && i.include !== false;

    function stateOf(item) {
        switch (item.status) {
            case 'queued': return { tone: 'info', icon: 'fa-clock-o', label: 'En espera' };
            case 'reading': return { tone: 'info', icon: 'fa-spinner fa-spin', label: 'Leyendo…' };
            case 'error': return { tone: 'bad', icon: 'fa-times-circle', label: 'No se pudo leer' };
            case 'sending': return { tone: 'info', icon: 'fa-spinner fa-spin', label: 'Enviando…' };
            case 'failed': return { tone: 'bad', icon: 'fa-times-circle', label: 'No se pudo enviar' };
        }
        const why = blocker(item);
        if (why === 'batch') return { tone: 'warn', icon: 'fa-files-o', label: 'Repetido en la lista' };
        if (why === 'local') return { tone: 'warn', icon: 'fa-map-marker', label: 'Falta el local' };
        if (why === 'dup') return { tone: 'warn', icon: 'fa-repeat', label: 'Ya cargado antes' };
        if (item.include === false) return { tone: 'muted', icon: 'fa-minus-circle', label: 'No se carga' };
        if (item.dupDb) return { tone: 'info', icon: 'fa-refresh', label: 'Se reemplaza' };
        if (item.totals?.error) return { tone: 'warn', icon: 'fa-exclamation-triangle', label: 'Listo, con errores' };
        return { tone: 'ok', icon: 'fa-check-circle', label: 'Listo para cargar' };
    }

    /* ---------- Piezas visuales ---------- */
    const localOptions = selected => '<option value="">Elegir local…</option>' +
        locals().map(x => `<option value="${Number(x.Id)}" ${Number(selected) === Number(x.Id) ? 'selected' : ''}>${esc(x.Nombre)}</option>`).join('');

    function localHtml(item, dis) {
        if (!loadable(item)) return '';
        if (isTrans(item)) {
            const hint = item.localSource === 'name' ? '<small>Lo elegimos por el nombre del archivo: revisá que sea el correcto.</small>'
                : item.localSource === 'pre' ? '<small>Es el local que elegiste antes de cargar los archivos.</small>' : '';
            return `<div class="vxb-local"><label for="vxbL${item.id}"><i class="fa fa-map-marker" aria-hidden="true"></i> Local</label>
                <select class="form-select form-select-sm" id="vxbL${item.id}" data-s2-skip data-act="local"${dis}>${localOptions(item.idLocal)}</select>${hint}</div>`;
        }
        const p = plan(item);
        if (!p.length) return '<div class="vxb-local vxb-local--note"><i class="fa fa-exclamation-triangle" aria-hidden="true"></i><span>No encontramos locales en este archivo.</span></div>';
        const ready = p.filter(x => x.id > 0), lost = p.filter(x => !(x.id > 0));
        const names = [...new Set(ready.map(x => localById(x.id)?.Nombre).filter(Boolean))];
        const summary = `<div class="vxb-local vxb-local--note"><i class="fa fa-map-marker" aria-hidden="true"></i><span>${ready.length ? `Se cargan ${ready.length} de ${p.length} locales del archivo: ${names.map(esc).join(', ')}.` : `Ninguno de los ${p.length} locales del archivo se reconoció todavía.`}</span></div>`;
        const manual = lost.map((x, i) => `<div class="vxb-local"><label for="vxbM${item.id}_${i}">«${esc(x.origin)}» no se reconoció</label>
            <select class="form-select form-select-sm" id="vxbM${item.id}_${i}" data-s2-skip data-act="manual" data-origin="${esc(x.origin)}"${dis}>
            <option value="">No cargar sus ventas</option>${locals().map(l => `<option value="${Number(l.Id)}" ${Number(item.manual[x.origin]) === Number(l.Id) ? 'selected' : ''}>${esc(l.Nombre)}</option>`).join('')}</select></div>`).join('');
        return summary + manual;
    }

    function metaHtml(item) {
        const i = item.info;
        if (!i) return '';
        const t = item.totals || { error: 0, review: 0 };
        const chips = [
            t.error ? `<span class="vxb-flag vxb-flag--bad">${plural(t.error, 'error', 'errores')}</span>` : '',
            t.review ? `<span class="vxb-flag vxb-flag--warn">${plural(t.review, 'cosa para revisar', 'cosas para revisar')}</span>` : ''
        ].join('');
        const toggle = item.issues?.length
            ? `<button type="button" class="vxb-link" data-act="toggle" aria-expanded="${item.open ? 'true' : 'false'}"><i class="fa fa-chevron-${item.open ? 'up' : 'down'}" aria-hidden="true"></i> ${item.open ? 'Ocultar avisos' : `Ver avisos (${fmt(item.issues.length)})`}</button>` : '';
        return `<div class="vxb-meta">
            <span class="vxb-chip-kind">${esc(i.kind)}</span>
            <span><i class="fa fa-calendar" aria-hidden="true"></i> ${esc(i.period)}</span>
            <span><i class="fa fa-list-ol" aria-hidden="true"></i> ${esc(i.stat)}</span>
            <span class="vxb-money"><i class="fa fa-usd" aria-hidden="true"></i> ${esc(i.totalLabel)}: <strong>${esc(i.total)}</strong></span>
            ${chips}${toggle}</div>`;
    }

    function detailHtml(item) {
        if (!item.open || !item.issues?.length) return '';
        const s = C.issueSummary(item.issues);
        return `<div class="vxb-detail"><p class="vxi-lead">Encontramos ${esc(s.text)}. ${s.totals.error ? 'Las filas con error no se cargan; el resto sí.' : 'Podés cargar el archivo igual y revisar estos casos después.'}</p>
            <div class="vxi-issues">${C.issuesHtml(item.issues)}</div></div>`;
    }

    function messageHtml(item) {
        if (item.status === 'error') {
            const retry = item.stage === 'read' ? '<button type="button" class="btn btn-sm btn-outline-secondary" data-act="retry"><i class="fa fa-refresh" aria-hidden="true"></i> Probar de nuevo</button>' : '';
            return `<div class="vxb-msg vxb-msg--bad"><i class="fa fa-exclamation-triangle" aria-hidden="true"></i><span>${esc(item.error)}</span>${retry}</div>`;
        }
        if (item.status === 'failed') {
            return `<div class="vxb-msg vxb-msg--bad"><i class="fa fa-exclamation-triangle" aria-hidden="true"></i><span>${esc(item.error)} Este archivo no se mandó; podés reintentar con «Cargar».</span></div>`;
        }
        if (item.status === 'ready' && blocker(item) === 'batch') {
            return '<div class="vxb-msg vxb-msg--warn"><i class="fa fa-info-circle" aria-hidden="true"></i><span>Este archivo es igual a otro de la lista, así que no se carga dos veces. Podés quitarlo.</span></div>';
        }
        if (item.status === 'ready' && blocker(item) === 'dup') {
            return '<div class="vxb-msg vxb-msg--warn"><i class="fa fa-info-circle" aria-hidden="true"></i><span>Este archivo ya se cargó antes en ese local. Para cargarlo de nuevo, activá «Reemplazar si ya estaba cargado» abajo.</span></div>';
        }
        return '';
    }

    function rowHtml(item) {
        const st = stateOf(item), dis = importing ? ' disabled' : '';
        const showCheck = loadable(item);
        const why = blocker(item);
        const check = showCheck
            ? `<input class="form-check-input" type="checkbox" data-act="include" id="vxbC${item.id}" aria-label="Cargar ${esc(item.file.name)}" ${included(item) ? 'checked' : ''} ${why || importing ? 'disabled' : ''}>`
            : '';
        const removable = item.status !== 'sending' && !importing;
        return `<li class="vxb-item vxb-item--${st.tone}" id="vxbItem${item.id}" data-id="${item.id}">
            <div class="vxb-main">
                <span class="vxb-check">${check}</span>
                <span class="vxb-ico" aria-hidden="true"><i class="fa fa-file-excel-o"></i></span>
                <div class="vxb-text"><strong class="vxb-name" title="${esc(item.file.name)}">${esc(item.file.name)}</strong><span class="vxb-sub">${sizeText(item.file.size)}</span></div>
                <span class="vxb-state vxb-state--${st.tone}" role="status"><i class="fa ${st.icon}" aria-hidden="true"></i> ${st.label}</span>
                <button type="button" class="vxb-x" data-act="remove" aria-label="Quitar ${esc(item.file.name)} de la lista" title="Quitar de la lista"${removable ? '' : ' disabled'}><i class="fa fa-times" aria-hidden="true"></i></button>
            </div>
            ${metaHtml(item)}${localHtml(item, dis)}${messageHtml(item)}${detailHtml(item)}
        </li>`;
    }

    function paintItem(item) {
        const li = document.getElementById(`vxbItem${item.id}`);
        if (li) li.outerHTML = rowHtml(item);
    }
    function paintList() {
        const list = document.getElementById('vxbList');
        if (list) list.innerHTML = items.map(rowHtml).join('');
    }

    /** Estructura fija del panel. Lo que cambia seguido se actualiza por partes (paintSummary) para no cerrar selectores abiertos. */
    function paintAll() {
        host.classList.remove('d-none');
        host.innerHTML = `<section class="vxi-card vxb-card" aria-label="Lote de archivos">
            <header class="vxi-card-head">
                <span class="vxi-card-icon" aria-hidden="true"><i class="fa fa-files-o"></i></span>
                <div class="vxi-card-titles"><h3>Archivos a cargar</h3><p>Se leen solos. Revisá el local de cada uno y cargalos todos juntos.</p></div>
                <span class="vxi-count-chip" id="vxbTotal" title="Cantidad de archivos"></span>
            </header>
            <div class="vxi-card-body">
                <div class="vxb-status" id="vxbStatus" aria-live="polite"></div>
                <div class="vxb-tools" id="vxbTools" hidden>
                    <label for="vxbAllLocal"><i class="fa fa-map-marker" aria-hidden="true"></i> Mismo local para varios archivos</label>
                    <div class="vxb-tools-row">
                        <select class="form-select form-select-sm" id="vxbAllLocal" data-s2-skip>${localOptions(ctx.preLocal())}</select>
                        <button type="button" class="btn btn-sm btn-outline-secondary" data-act="apply-missing" title="Elige este local solo en los archivos que todavía no tienen uno">A los que faltan</button>
                        <button type="button" class="btn btn-sm btn-outline-secondary" data-act="apply-all" title="Cambia el local de todos los archivos de ventas por ticket">A todos</button>
                    </div>
                    <small>Sirve para los Excel de ventas por ticket. Los resúmenes diarios traen sus propios locales.</small>
                </div>
                <div id="vxbRun"></div>
                <ul class="vxb-list" id="vxbList"></ul>
            </div>
        </section>
        <div class="vxi-actionbar" id="vxbBar">
            <div class="vxb-prog" id="vxbProg" hidden></div>
            <div class="vxi-action-row">
                <label class="vxi-replace" for="vxbReplace">
                    <input class="form-check-input" type="checkbox" id="vxbReplace" ${replaceAll ? 'checked' : ''} ${importing ? 'disabled' : ''} />
                    <span><strong>Reemplazar si ya estaba cargado</strong><small>Úsalo solo si estas ventas o estos días ya se habían cargado antes.</small></span>
                </label>
                <div class="vxi-action-btns">
                    <button class="btn btn-outline-secondary" type="button" data-act="clear" ${importing ? 'disabled' : ''}>Limpiar lista</button>
                    <button class="btn btn-new vxi-primary" type="button" id="vxbImport" data-act="import"></button>
                </div>
            </div>
        </div>`;
        paintList();
        paintSummary();
    }

    const chip = (n, label, tone) => n ? `<span class="vxb-pill vxb-pill--${tone}"><strong>${fmt(n)}</strong> ${label}</span>` : '';

    function counts() {
        const c = { total: items.length, queued: 0, reading: 0, ok: 0, local: 0, dup: 0, batch: 0, error: 0, failed: 0, off: 0 };
        items.forEach(i => {
            if (i.status === 'queued') c.queued++;
            else if (i.status === 'reading') c.reading++;
            else if (i.status === 'error') c.error++;
            else if (i.status === 'failed') c.failed++;
            else if (i.status === 'ready') {
                const why = blocker(i);
                if (why === 'local') c.local++; else if (why === 'dup') c.dup++; else if (why === 'batch') c.batch++;
                else if (i.include === false) c.off++; else c.ok++;
            }
        });
        return c;
    }

    /** Actualiza solo lo que cambia: estado general, contadores, botón de cargar y avance. */
    function paintSummary() {
        if (!items.length || !document.getElementById('vxbStatus')) return;
        const c = counts();
        const pending = c.queued + c.reading;
        document.getElementById('vxbTotal').textContent = fmt(c.total);

        let line = '';
        if (pending) {
            const done = items.filter(i => !['queued', 'reading'].includes(i.status)).length;
            const pct = Math.round(done * 100 / Math.max(1, c.total));
            line = `<div class="vxb-reading"><div class="vxb-reading-head"><i class="fa fa-spinner fa-spin" aria-hidden="true"></i><strong>Leyendo archivos: ${fmt(done)} de ${fmt(c.total)}</strong></div>
                <div class="vxb-bar" role="progressbar" aria-valuemin="0" aria-valuemax="100" aria-valuenow="${pct}" aria-label="Lectura de archivos"><span style="width:${pct}%"></span></div></div>`;
        }
        const pills = [
            chip(c.ok, c.ok === 1 ? 'listo para cargar' : 'listos para cargar', 'ok'),
            chip(c.local, 'sin local', 'warn'),
            chip(c.dup, c.dup === 1 ? 'ya cargado antes' : 'ya cargados antes', 'warn'),
            chip(c.batch, c.batch === 1 ? 'repetido' : 'repetidos', 'warn'),
            chip(c.off, 'sin marcar', 'muted'),
            chip(c.error, 'con error de lectura', 'bad'),
            chip(c.failed, c.failed === 1 ? 'no se pudo enviar' : 'no se pudieron enviar', 'bad')
        ].join('');
        const note = notice ? `<p class="vxb-notice"><i class="fa fa-info-circle" aria-hidden="true"></i> ${esc(notice)}</p>` : '';
        document.getElementById('vxbStatus').innerHTML = `${line}<div class="vxb-pills">${pills}</div>${note}`;

        document.getElementById('vxbTools').hidden = !items.some(i => isTrans(i) && loadable(i));

        // Resultado de la última carga
        const run = document.getElementById('vxbRun');
        if (run) {
            if (lastRun && !importing) {
                const bad = lastRun.failed;
                run.innerHTML = `<div class="vxb-result vxb-result--warn" role="status">
                    <i class="fa fa-exclamation-triangle" aria-hidden="true"></i>
                    <div><strong>${lastRun.stopped ? 'El envío se detuvo' : 'Algunos archivos no se pudieron enviar'}</strong>
                    <span>${plural(lastRun.sent, 'archivo ya se está cargando', 'archivos ya se están cargando')} en segundo plano${bad ? `; ${plural(bad, 'no se pudo enviar', 'no se pudieron enviar')} (se ve abajo cuál y por qué)` : ''}${lastRun.stopped ? `; ${plural(lastRun.left, 'quedó sin enviar', 'quedaron sin enviar')}` : ''}.</span></div></div>`;
            } else run.innerHTML = '';
        }

        // Barra de acciones
        const n = items.filter(included).length;
        const button = document.getElementById('vxbImport');
        const prog = document.getElementById('vxbProg');
        if (importing) {
            const pct = Math.round(progress.done * 100 / Math.max(1, progress.total));
            prog.hidden = false;
            prog.innerHTML = `<div class="vxi-progress-box" role="status">
                <div class="vxi-progress-head"><i class="fa fa-spinner fa-spin" aria-hidden="true"></i><strong>Enviando ${fmt(Math.min(progress.done + 1, progress.total))} de ${fmt(progress.total)}${progress.name ? `: ${esc(progress.name)}` : ''}</strong>
                    <button type="button" class="vxb-link vxb-stop" data-act="stop"${stopRequested ? ' disabled' : ''}><i class="fa fa-stop-circle-o" aria-hidden="true"></i> ${stopRequested ? 'Deteniendo…' : 'Detener'}</button></div>
                <div class="vxb-bar" role="progressbar" aria-valuemin="0" aria-valuemax="100" aria-valuenow="${pct}" aria-label="Envío de archivos"><span style="width:${pct}%"></span></div>
                <p class="vx-live-msg">Esperá un momento mientras se mandan. Después la carga sigue sola: podés irte a otra pantalla.</p></div>`;
            button.disabled = true;
            button.innerHTML = '<i class="fa fa-spinner fa-spin" aria-hidden="true"></i> Enviando…';
        } else {
            prog.hidden = true; prog.innerHTML = '';
            button.disabled = !n || pending > 0;
            button.innerHTML = n ? `<i class="fa fa-check" aria-hidden="true"></i> Cargar ${plural(n, 'archivo', 'archivos')}` : '<i class="fa fa-check" aria-hidden="true"></i> Cargar archivos';
            button.title = pending ? 'Esperá a que termine de leer los archivos.' : n ? '' : 'No hay ningún archivo listo para cargar.';
        }

        // Pasos de arriba
        UI.steps(pending ? 1 : importing ? 4 : n ? 4 : (c.local || c.dup) ? 3 : 2);
    }

    /* ---------- Lectura de los archivos ---------- */
    const hold = () => UI.hold(reading > 0 || importing || items.some(i => i.status === 'queued'));

    function pump() {
        while (reading < READ_PARALLEL) {
            const next = items.find(i => i.status === 'queued');
            if (!next) break;
            read(next);
        }
        hold();
    }

    async function read(item) {
        reading++;
        item.status = 'reading'; paintItem(item); paintSummary();
        const pre = item.pre;
        try {
            const fd = new FormData(); fd.append('files', item.file);
            const response = await fetch('/Ventas/Previsualizar', { method: 'POST', headers: C.headers(false), body: fd });
            const data = await response.json().catch(() => ({}));
            if (!response.ok) throw Object.assign(new Error(data.mensaje || data.Mensaje || `No se pudo leer el archivo (código ${response.status}).`), { status: response.status });
            item.preview = Array.isArray(data) ? data[0] : data;
            if (!item.preview?.Transaccional && !item.preview?.Consolidado) throw new Error('No reconocimos este Excel como un archivo de ventas. Revisá que sea el que baja del sistema de ventas.');
            item.kind = item.preview.Transaccional ? 'trans' : 'cons';
            item.hash = item.preview.HashSHA256 || dataOf(item).HashSHA256 || '';
            buildInfo(item);
            setupLocals(item, pre);
            item.status = 'ready';
        } catch (e) {
            item.status = 'error'; item.stage = 'read'; item.preview = null;
            item.error = UI.friendly(e, 'No se pudo leer el archivo.');
        } finally {
            reading--;
        }
        if (items.includes(item)) {
            // Solo se redibujan las filas que cambiaron, así no se cierra un selector que la persona esté usando.
            const before = new Map(items.map(i => [i.id, i.dupBatch]));
            refreshDups();
            items.forEach(i => { if (i === item || before.get(i.id) !== i.dupBatch) paintItem(i); });
            paintSummary();
            if (item.status === 'ready') verifyDb(item);
        }
        pump();
    }

    /* ---------- Sumar y quitar archivos ---------- */
    function enter() {
        if (host.classList.contains('d-none') || !items.length) {
            ctx.enter();
            drop.classList.add('vx-upload--compact');
            const h2 = drop.querySelector(':scope > h2'), btn = document.getElementById('vxChoose');
            if (dropHtml === null) dropHtml = { h2: h2?.textContent, btn: btn?.innerHTML };
            if (h2) h2.textContent = 'Sumá más archivos al lote';
            if (btn) btn.innerHTML = '<i class="fa fa-plus" aria-hidden="true"></i> Elegir más archivos';
        }
    }
    function leave() {
        items = []; lastRun = null; notice = ''; replaceAll = false; importing = false; stopRequested = false;
        host.innerHTML = ''; host.classList.add('d-none');
        drop.classList.remove('vx-upload--compact');
        const h2 = drop.querySelector(':scope > h2'), btn = document.getElementById('vxChoose');
        if (dropHtml) { if (h2 && dropHtml.h2) h2.textContent = dropHtml.h2; if (btn && dropHtml.btn) btn.innerHTML = dropHtml.btn; dropHtml = null; }
        UI.hold(false);
        UI.idle();
        ctx.leave();
    }
    function lockZone(on) {
        const choose = document.getElementById('vxChoose');
        if (choose) choose.disabled = on;
        if (fileInput) fileInput.disabled = on;
    }

    function add(files) {
        const list = Array.from(files || []);
        if (!list.length) return;
        if (importing) { notice = 'Esperá a que termine el envío para sumar más archivos.'; paintSummary(); return; }
        enter();
        const pre = ctx.preLocal();
        let added = 0, repeated = 0, over = 0;
        list.forEach(f => {
            const sig = `${f.name}|${f.size}|${f.lastModified}`;
            if (items.some(i => i.sig === sig)) { repeated++; return; }
            if (items.length >= MAX_FILES) { over++; return; }
            const item = { id: ++seq, file: f, sig, status: 'queued', include: true, open: false, manual: {}, pre };
            const check = UI.check([f]);
            if (check.error) { item.status = 'error'; item.stage = 'check'; item.error = check.error; }
            items.push(item); added++;
        });
        const parts = [];
        if (repeated) parts.push(`${plural(repeated, 'archivo ya estaba', 'archivos ya estaban')} en la lista y no se sumó`);
        if (over) parts.push(`el máximo es ${MAX_FILES} archivos por vez: ${plural(over, 'quedó afuera', 'quedaron afuera')}`);
        notice = parts.length ? parts.join('. ') + '.' : '';
        if (!items.length) { leave(); return; }
        lastRun = null;
        refreshDups();
        paintAll();
        if (added) document.getElementById('vxbList')?.closest('.vxb-card')?.scrollIntoView({ behavior: window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth', block: 'start' });
        pump();
    }

    function remove(item) {
        if (!item || importing || item.status === 'sending') return;
        items = items.filter(i => i !== item);
        if (!items.length) { leave(); return; }
        refreshDups(); paintList(); paintSummary(); hold();
    }

    /* ---------- Cargar ---------- */
    async function importAll() {
        if (importing || items.some(i => i.status === 'queued' || i.status === 'reading')) return;
        const queue = items.filter(included);
        if (!queue.length) return;
        importing = true; stopRequested = false; lastRun = null; notice = '';
        progress = { done: 0, total: queue.length, name: '' };
        lockZone(true); hold(); paintAll();
        // Cada archivo se manda al servidor, que lo carga solo en segundo plano (de a uno, en orden).
        // Así la persona puede irse a otra pantalla apenas termina el envío; el avance lo muestra el cartel de abajo (VentasLoteWidget.js).
        let sent = 0, failed = 0, stopped = false, halted = false;
        for (const item of queue) {
            if (stopRequested || halted) { stopped = true; break; }
            if (!items.includes(item)) { progress.total--; continue; }
            progress.name = item.file.name;
            item.status = 'sending'; paintItem(item); paintSummary();
            try {
                const fd = new FormData();
                fd.append('file', item.file);
                fd.append('reemplazar', replaceAll ? 'true' : 'false');
                if (isTrans(item)) fd.append('idLocal', item.idLocal);
                else {
                    const mapa = {};
                    plan(item).forEach(p => { mapa[p.origin] = p.id > 0 ? p.id : 0; });
                    fd.append('mapaLocales', JSON.stringify(mapa));
                }
                const response = await fetch('/Ventas/EncolarImportacion', { method: 'POST', headers: C.headers(false), body: fd });
                const data = await response.json().catch(() => ({}));
                if (!response.ok) throw Object.assign(new Error(data.mensaje || data.Mensaje || `No se pudo enviar el archivo (código ${response.status}).`), { status: response.status });
                item.status = 'sent'; sent++;
                // El cartel de abajo se entera enseguida, así aparece desde el primer archivo.
                window.VentasLoteWidget?.refresh();
            } catch (e) {
                item.status = 'failed'; item.error = UI.friendly(e, 'No se pudo enviar el archivo.'); failed++;
                // Si la sesión venció, seguir intentando con los demás no sirve: se frena.
                if (e && e.status === 401) halted = true;
            }
            progress.done++;
            paintItem(item); paintSummary();
        }
        importing = false; stopRequested = false; lockZone(false);
        // Lo enviado ya no es parte de este lote: pasó a la cola del servidor.
        items = items.filter(i => i.status !== 'sent');
        hold();
        if (!items.length) {
            leave();
            UI.success(`${plural(sent, 'archivo se está cargando', 'archivos se están cargando')} en segundo plano. Podés seguir trabajando en otras pantallas: abajo a la izquierda ves el avance.`);
            return;
        }
        lastRun = { sent, failed, total: queue.length, stopped, left: queue.length - progress.done };
        paintAll();
        document.getElementById('vxbRun')?.scrollIntoView({ behavior: window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth', block: 'center' });
    }

    /* ---------- Local elegido ---------- */
    function setLocal(item, value, source) {
        item.idLocal = localById(value) ? String(Number(value)) : '';
        item.localSource = item.idLocal ? source : '';
        item.dupDb = false;
        paintItem(item); paintSummary();
        verifyDb(item);
    }
    function applyAll(onlyMissing) {
        const select = document.getElementById('vxbAllLocal');
        const value = select?.value;
        if (!value || !localById(value)) { notice = 'Elegí primero un local en la lista de arriba.'; paintSummary(); return; }
        let changed = 0;
        items.forEach(i => {
            if (!isTrans(i) || !loadable(i) || i.status === 'sending') return;
            if (onlyMissing && i.idLocal) return;
            i.idLocal = String(Number(value)); i.localSource = 'manual'; i.dupDb = false; changed++;
        });
        notice = changed ? `Aplicamos «${localById(value).Nombre}» a ${plural(changed, 'archivo', 'archivos')}.` : 'No había archivos para cambiar.';
        paintList(); paintSummary();
        items.filter(i => isTrans(i) && loadable(i)).forEach(verifyDb);
    }

    /* ---------- Eventos ---------- */
    host.addEventListener('click', e => {
        const target = e.target.closest('[data-act]');
        if (!target || target.disabled) return;
        const act = target.dataset.act;
        const item = find(target.closest('[data-id]')?.dataset.id);
        switch (act) {
            case 'remove': remove(item); break;
            case 'toggle': if (item) { item.open = !item.open; paintItem(item); } break;
            case 'retry':
                if (item) { item.status = 'queued'; item.error = ''; paintItem(item); paintSummary(); pump(); }
                break;
            case 'apply-missing': applyAll(true); break;
            case 'apply-all': applyAll(false); break;
            case 'import': importAll(); break;
            case 'stop': stopRequested = true; paintSummary(); break;
            case 'clear': if (!importing) leave(); break;
        }
    });
    host.addEventListener('change', e => {
        const el = e.target;
        if (el.id === 'vxbReplace') { replaceAll = el.checked; paintList(); paintSummary(); return; }
        const item = find(el.closest('[data-id]')?.dataset.id);
        if (!item) return;
        switch (el.dataset.act) {
            case 'include': item.include = el.checked; paintItem(item); paintSummary(); break;
            case 'local': setLocal(item, el.value, 'manual'); break;
            case 'manual': {
                const origin = el.dataset.origin;
                if (localById(el.value)) item.manual[origin] = Number(el.value); else delete item.manual[origin];
                paintItem(item); paintSummary();
                break;
            }
        }
    });

    window.VentasImportLote = {
        init(context) { ctx = context; },
        add,
        isActive: () => items.length > 0
    };
})();
