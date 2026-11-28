(function () {
    'use strict';
    const C = window.VentasCore;
    const input = document.getElementById('vxFile');
    const UI = window.VentasImportUI;
    const Lote = window.VentasImportLote;
    if (!C || !input || !UI) return;
    const previewHost = document.getElementById('vxPreview');
    const localSelect = document.getElementById('vxImportLocal');
    let preview = null, locales = [];
    /* Una sola fuente de verdad para el local elegido (id como texto, '' si no hay). */
    let idLocal = '', busy = false, verifyToken = 0;
    /* Los select pasan por Select2 (site-select2.js), que avisa los cambios con jQuery: addEventListener no se entera. */
    const jq = window.jQuery;
    const preLocalBox = localSelect.closest('.vx-prelocal');
    const showPreLocal = show => preLocalBox?.classList.toggle('d-none', !show);
    const drop = document.getElementById('vxDrop');
    /** Con el Excel ya leído: paso 3 hasta que haya al menos un local elegido, paso 4 cuando ya se puede cargar. Mientras se trabaja, manda VentasImportUI. */
    const refreshSteps = () => {
        if (UI.isBusy()) return;
        UI.steps(!preview ? 1 : (preview.Transaccional ? !!idLocal : readyCount() > 0) ? 4 : 3);
    };
    const fmt = n => Number(n || 0).toLocaleString('es-AR');
    const esc = C.esc;
    const dash = '<span class="vxi-muted">—</span>';

    function optionList(selected) {
        return '<option value="">Elegir local…</option>' + locales.map(x => `<option value="${Number(x.Id)}" ${Number(selected) === Number(x.Id) ? 'selected' : ''}>${esc(x.Nombre)}</option>`).join('');
    }
    function localName(id) {
        const found = locales.find(x => Number(x.Id) === Number(id));
        return found ? found.Nombre : '';
    }

    /* ---------- Resumen diario: un solo selector con los locales elegidos ---------- */
    // Locales del Excel (origins), locales elegidos (chips: ids como texto) y, para los nombres que no
    // coinciden con ningún local del sistema, la elección manual (manual: nombre del Excel -> id).
    let origins = [], chips = [], manual = {};
    const NAME_PREFIXES = ['local', 'sucursal', 'sushi', 'kyogroup', 'kyo'];
    /** Misma regla que el servidor: sin tildes, mayúsculas ni símbolos, y sin prefijos como «Local» o «Sushi». */
    function normName(value) {
        let t = String(value || '').trim().toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/[^\p{L}\p{N}]/gu, '');
        // Se repite hasta que no quede ningún prefijo (p. ej. «Kyo Local Elcano»).
        for (let again = true; again;) {
            again = false;
            NAME_PREFIXES.forEach(p => { if (t.startsWith(p) && t.length > p.length) { t = t.slice(p.length); again = true; } });
        }
        return t;
    }
    /** true si los dos textos difieren en a lo sumo un carácter (uno de más, de menos o cambiado): «Alcano» ~ «Elcano». */
    function nearName(a, b) {
        if (a === b) return true;
        if (Math.min(a.length, b.length) < 5 || Math.abs(a.length - b.length) > 1) return false;
        let i = 0; while (i < a.length && i < b.length && a[i] === b[i]) i++;
        if (a.length === b.length) return a.slice(i + 1) === b.slice(i + 1);
        const [s, l] = a.length < b.length ? [a, b] : [b, a];
        return s.slice(i) === l.slice(i + 1);
    }
    /** Busca en una lista de locales el que corresponde al nombre del Excel: igual, o el único que lo contiene. */
    function findLocal(origin, pool) {
        const n = normName(origin);
        if (!n) return null;
        const named = pool.map(x => ({ x, n: normName(x.Nombre) })).filter(e => e.n);
        const exact = named.find(e => e.n === n);
        if (exact) return exact.x;
        const part = named.filter(e => e.n.includes(n) || n.includes(e.n));
        return part.length === 1 ? part[0].x : null;
    }
    /** Sugerencia para el aviso: el local que coincide, o el único casi igual (errores de tipeo). Nunca se elige solo por parecido. */
    function suggestLocal(origin, pool) {
        const exact = findLocal(origin, pool);
        if (exact) return exact;
        const n = normName(origin);
        const near = pool.filter(x => { const m = normName(x.Nombre); return m && nearName(n, m); });
        return near.length === 1 ? near[0] : null;
    }
    const chipLocals = () => chips.map(id => locales.find(x => String(Number(x.Id)) === id)).filter(Boolean);
    /** Para cada nombre del Excel: el local elegido (chip o elección manual) y si existe algún local con ese nombre. */
    function localPlan() {
        const picked = chipLocals();
        return origins.map(origin => {
            const chip = findLocal(origin, picked);
            const manualId = Number(manual[origin] || 0);
            return { origin, id: chip ? Number(chip.Id) : manualId, candidate: suggestLocal(origin, locales) };
        });
    }
    const readyCount = () => localPlan().filter(p => p.id > 0).length;
    const unitOf = x => Number(x.IdCombo) > 0 ? String(x.NombreCombo || `Unidad ${x.IdCombo}`) : '';
    /** Locales a elegir al principio: los de la unidad de negocio donde más nombres del Excel se reconocen. */
    function autoChips(list) {
        const units = [...new Set(locales.map(x => Number(x.IdCombo) || 0))];
        let best = [], bestScore = 0;
        (units.length > 1 ? units : [units[0]]).forEach(u => {
            const pool = locales.filter(x => (Number(x.IdCombo) || 0) === u);
            const found = list.map(o => findLocal(o, pool)).filter(Boolean);
            if (found.length > bestScore) { best = found; bestScore = found.length; }
        });
        return [...new Set(best.map(x => String(Number(x.Id))))];
    }
    function localOptionsMulti() {
        const opt = x => `<option value="${Number(x.Id)}" ${chips.includes(String(Number(x.Id))) ? 'selected' : ''}>${esc(x.Nombre)}</option>`;
        const groups = new Map();
        locales.forEach(x => { const u = unitOf(x); groups.set(u, [...(groups.get(u) || []), x]); });
        const named = [...groups.keys()].filter(Boolean);
        if (!named.length) return locales.map(opt).join('');
        return named.map(u => `<optgroup label="${esc(u)}">${groups.get(u).map(opt).join('')}</optgroup>`).join('') + (groups.get('') || []).map(opt).join('');
    }
    const listText = names => names.map(n => esc(n)).join(', ');
    function localStatusHtml() {
        const plan = localPlan(), total = plan.length, ready = plan.filter(p => p.id > 0).length;
        const names = listText(origins);
        const found = `Encontramos ${total} ${total === 1 ? 'local' : 'locales'} en el archivo: ${names}`;
        const missing = plan.filter(p => !(p.id > 0));
        let main, tone;
        if (!total) { main = 'No encontramos locales en este archivo.'; tone = 'bad'; }
        else if (!chips.length && !ready) { main = `${found}. Elegí al menos un local para poder cargarlo.`; tone = 'warn'; }
        else if (!missing.length) { main = `${found} — ${total === 1 ? 'reconocido' : 'todos reconocidos'}.`; tone = 'ok'; }
        else { main = `${found} — falta reconocer: ${listText(missing.map(p => p.origin))}.`; tone = 'warn'; }
        const extras = chipLocals().filter(l => !origins.some(o => findLocal(o, [l])));
        const count = `<span class="vxi-local-count">${chips.length} ${chips.length === 1 ? 'local elegido' : 'locales elegidos'}${ready ? ` · se van a cargar ${ready} de ${total}` : ''}.</span>`;
        const extra = extras.length ? `<span class="vxi-local-count">${extras.length === 1 ? 'Este local elegido no figura' : 'Estos locales elegidos no figuran'} en el archivo y no se usa${extras.length === 1 ? '' : 'n'}: ${listText(extras.map(l => l.Nombre))}.</span>` : '';
        const icon = tone === 'ok' ? 'fa-check-circle' : tone === 'bad' ? 'fa-times-circle' : 'fa-exclamation-triangle';
        return `<div class="vxi-local-line vxi-local-line--${tone}"><i class="fa ${icon}" aria-hidden="true"></i><span>${main}</span></div>${count}${extra}`;
    }
    function localWarnHtml() {
        // Nombres que sí existen en el sistema pero no están entre los chips: se pueden agregar con un toque.
        // Los que no existen en el sistema: aviso simple (se agregan desde el selector si existen, o se eligen abajo).
        return localPlan().filter(p => !(p.id > 0)).map(p => p.candidate
            ? `<li><i class="fa fa-exclamation-triangle" aria-hidden="true"></i><span>El local «${esc(p.origin)}» del archivo no está entre los elegidos — sus ventas no se cargarán.</span><button type="button" class="btn btn-sm btn-outline-secondary vxi-local-add" data-add-local="${Number(p.candidate.Id)}">Agregar «${esc(p.candidate.Nombre)}»</button></li>`
            : `<li><i class="fa fa-exclamation-triangle" aria-hidden="true"></i><span>El local «${esc(p.origin)}» del archivo no está entre los locales que tenés asignados. Agregalo en el selector o sus ventas no se cargarán.</span></li>`).join('');
    }
    /** Redibuja el estado de los locales (texto, avisos, tarjetas de arriba y botón) a partir del estado actual. */
    function paintLocales() {
        const status = document.getElementById('vxLocalStatus'), warn = document.getElementById('vxLocalWarn');
        if (!status || !preview?.Consolidado) return;
        status.innerHTML = localStatusHtml();
        const w = localWarnHtml();
        warn.innerHTML = w; warn.hidden = !w;
        replaceKpi('vxKpiLocales', localsKpi());
        refreshStatus(); updateConfirm();
    }
    function localsKpi() {
        const total = origins.length, ready = readyCount();
        return kpi('fa-map-marker', 'Locales', total ? `${ready} de ${total} listos` : 'Ninguno en el archivo', total && ready === total ? 'ok' : 'warn', 'vxKpiLocales');
    }
    /** Único punto donde cambian los locales elegidos del resumen diario. */
    function setChips(values) {
        const next = [...new Set((values || []).map(v => String(Number(v))).filter(v => locales.some(x => String(Number(x.Id)) === v)))];
        chips = next;
        const select = document.getElementById('vxMapLocales');
        if (select) {
            const current = [...select.selectedOptions].map(o => o.value).sort().join(',');
            if (current !== [...next].sort().join(',')) {
                if (jq) jq(select).val(next).trigger('change.select2');
                else [...select.options].forEach(o => { o.selected = next.includes(o.value); });
            }
            select.classList.remove('is-invalid');
        }
        const msg = document.getElementById('vxLocalMsg'); if (msg) msg.hidden = true;
        paintLocales();
    }
    function setManual(origin, value) {
        const id = locales.some(x => Number(x.Id) === Number(value)) ? Number(value) : 0;
        if (id) manual[origin] = id; else delete manual[origin];
        const msg = document.getElementById('vxLocalMsg'); if (msg) msg.hidden = true;
        paintLocales();
    }
    function initSelect2Multi(select) {
        if (!select || !jq || !jq.fn?.select2 || jq(select).data('select2')) return;
        jq(select).select2({ width: '100%', placeholder: 'Agregar local…', closeOnSelect: false, dropdownParent: jq(document.body), language: { noResults: () => 'Sin resultados' } });
        // El build normal de Select2 no trae dropdownCssClass: la lista (que vive en <body>) se marca al abrirla para poder darle estilo propio.
        jq(select).on('select2:open', () => jq('.select2-container--open .select2-dropdown').addClass('vxi-s2-drop'));
    }

    /* ---------- Piezas visuales ---------- */
    function card(icon, title, subtitle, body, extra) {
        return `<section class="vxi-card ${extra?.cls || ''}"${extra?.id ? ` id="${extra.id}"` : ''}>
            <header class="vxi-card-head">
                <span class="vxi-card-icon" aria-hidden="true"><i class="fa ${icon}"></i></span>
                <div class="vxi-card-titles"><h3>${title}</h3>${subtitle ? `<p>${subtitle}</p>` : ''}</div>
                ${extra?.side || ''}
            </header>
            <div class="vxi-card-body">${body}</div>
        </section>`;
    }
    function kpi(icon, label, value, tone, id) {
        return `<div class="vxi-kpi vxi-kpi--${tone || 'base'}">
            <span class="vxi-kpi-icon" aria-hidden="true"><i class="fa ${icon}"></i></span>
            <div class="vxi-kpi-text"><small>${label}</small><strong${id ? ` id="${id}"` : ''}>${value}</strong></div>
        </div>`;
    }
    function periodText(x) {
        if (!x.PeriodoDesde && !x.PeriodoHasta) return '—';
        const a = C.date(x.PeriodoDesde), b = C.date(x.PeriodoHasta);
        return a === b ? a : `${a} al ${b}`;
    }
    function statusKpi(x, totals) {
        const id = 'vxKpiEstado';
        if (preview?.Transaccional === x && !idLocal) return kpi('fa-map-marker', 'Estado', 'Falta elegir el local', 'warn', id);
        if (preview?.Consolidado === x && origins.length) {
            const ready = readyCount();
            if (!ready) return kpi('fa-map-marker', 'Estado', 'Falta elegir los locales', 'warn', id);
            if (ready < origins.length) return kpi('fa-map-marker', 'Estado', 'Faltan locales por elegir', 'warn', id);
        }
        if (x.YaImportado) return kpi('fa-repeat', 'Estado', 'Ya cargado antes', 'warn', id);
        if (totals.error) return kpi('fa-times-circle', 'Estado', 'Con errores', 'bad', id);
        if (totals.review) return kpi('fa-exclamation-triangle', 'Estado', 'Para revisar', 'warn', id);
        return kpi('fa-check-circle', 'Estado', 'Todo en orden', 'ok', id);
    }
    function localKpi() {
        const name = localName(idLocal);
        return kpi('fa-map-marker', 'Local', name ? esc(name) : 'Sin elegir', name ? 'base' : 'warn', 'vxKpiLocal');
    }
    /** Redibuja una tarjeta de arriba (Local o Estado) a partir del estado actual. */
    function replaceKpi(id, html) {
        const tile = document.getElementById(id)?.closest('.vxi-kpi');
        if (tile) tile.outerHTML = html;
    }

    /* ---------- Avisos ---------- */
    function incidentsBody(list) {
        if (!list?.length) {
            return '<div class="vxi-allgood"><i class="fa fa-check-circle" aria-hidden="true"></i><div><strong>Todo en orden</strong><span>No encontramos nada para revisar en este archivo.</span></div></div>';
        }
        const summary = C.issueSummary(list);
        const lead = summary.totals.error
            ? 'Las filas con error no se van a cargar; el resto sí.'
            : summary.totals.review
                ? 'Podés cargar el archivo igual y revisar estos casos después.'
                : 'No hace falta hacer nada; podés cargar el archivo.';
        return `<p class="vxi-lead">Encontramos ${esc(summary.text)}. ${lead}</p><div class="vxi-issues">${C.issuesHtml(list, { rowKey: i => C.issueRef(i)?.key || null })}</div>`;
    }

    /* ---------- Archivo + estado de verificación ---------- */
    function verifiedNote(x) {
        if (x.Operaciones && !idLocal) return `<div class="vxi-note vxi-note--info"><i class="fa fa-info-circle" aria-hidden="true"></i><div><strong>Falta elegir el local</strong><span>Cuando elijas el local, comprobamos si este archivo ya se cargó antes.</span></div></div>`;
        return x.YaImportado
            ? `<div class="vxi-note vxi-note--warn"><i class="fa fa-exclamation-triangle" aria-hidden="true"></i><div><strong>Este archivo ya se cargó antes</strong><span>El sistema lo reconoce y no lo carga dos veces. Si querés volver a cargarlo, activá «Reemplazar» abajo.</span></div></div>`
            : `<div class="vxi-note vxi-note--ok"><i class="fa fa-shield" aria-hidden="true"></i><div><strong>Archivo nuevo</strong><span>No se cargó antes. Si lo subís otra vez, el sistema lo reconoce y no se carga dos veces.</span></div></div>`;
    }
    function fileCard(x, kind) {
        const hash = x.HashSHA256 || x.Hash || '';
        const verified = `<div id="vxVerified">${verifiedNote(x)}</div>`;
        const code = hash ? `<details class="vxi-code"><summary>Ver código de verificación</summary><code>${esc(hash)}</code></details>` : '';
        return `<section class="vxi-file">
            <span class="vxi-file-icon" aria-hidden="true"><i class="fa fa-file-excel-o"></i></span>
            <div class="vxi-file-text">
                <span class="vxi-chip vxi-chip--info">${esc(kind)}</span>
                <h2 title="${esc(x.NombreArchivo || '')}">${esc(x.NombreArchivo || 'Archivo')}</h2>
            </div>
        </section>${verified}${code}`;
    }

    /* ---------- Tabla con todas las filas del archivo ---------- */
    // Solo se dibujan las filas que se ven (más unas pocas de margen), así 1.300 o 10.000 filas andan igual de rápido.
    const ROW_BUFFER = 10, ROW_HEIGHT = 44;
    let tbl = null;
    const money = v => C.money(v);
    const colDef = (h, w, num) => ({ h, w, num: !!num });

    function tableCard(cols, total, withIssues) {
        if (!total) return card('fa-table', 'Filas del archivo', '', '<div class="vxi-empty">Este archivo no tiene filas para mostrar.</div>');
        const sub = 'Todas las filas que leímos del Excel. El número de la izquierda es el de la fila en tu archivo.';
        const widths = cols.reduce((s, c) => s + c.w, 0);
        const colgroup = cols.map(c => `<col style="width:${c.w}rem">`).join('');
        const head = cols.map(c => `<th scope="col"${c.num ? ' class="vxi-num"' : ''}>${c.h}</th>`).join('');
        const legend = withIssues
            ? `<span class="vxi-legend" aria-hidden="true"><i class="vxi-dot vxi-dot--bad"></i>Error <i class="vxi-dot vxi-dot--warn"></i>Revisar <i class="vxi-dot vxi-dot--info"></i>Informativo</span>
               <label class="vxi-rows-only" for="vxOnlyIssues"><input class="form-check-input" type="checkbox" id="vxOnlyIssues" /> Solo filas con avisos</label>`
            : '';
        const body = `<div class="vxi-rows-bar">
                <span class="vxi-rows-count" id="vxRowsCount" aria-live="polite"></span>${legend}
                <button class="btn btn-sm btn-outline-secondary vxi-rows-back" type="button" id="vxRowsBack" hidden><i class="fa fa-arrow-up" aria-hidden="true"></i> Volver a los avisos</button>
            </div>
            <div class="vxi-rows-note" id="vxRowsNote" role="status" hidden></div>
            <div class="vxi-table-wrap vxi-table-wrap--rows" id="vxRows" tabindex="0" aria-label="Filas del archivo">
                <table class="vxi-table vxi-table--rows" style="min-width:${widths}rem"><colgroup>${colgroup}</colgroup><thead><tr>${head}</tr></thead><tbody id="vxRowsBody"></tbody></table>
            </div>`;
        return card('fa-table', 'Filas del archivo', sub, body, { id: 'vxRowsCard' });
    }

    /** Une los avisos con su fila: devuelve fila → { nivel más grave, textos } */
    function rowIssueMap(list) {
        const map = new Map();
        (list || []).forEach(issue => {
            const ref = C.issueRef(issue);
            if (!ref) return;
            const level = C.levelOf(issue);
            const item = map.get(ref.key) || { level, tips: [] };
            if (C.LEVELS[level].order < C.LEVELS[item.level].order) item.level = level;
            const text = C.issueText(issue);
            item.tips.push(`${C.LEVELS[level].label}: ${text.length > 160 ? text.slice(0, 157) + '…' : text}`);
            map.set(ref.key, item);
        });
        return map;
    }

    function rowHtml(r, index) {
        const target = tbl.target === r.key;
        const dot = r.level ? `<i class="vxi-dot vxi-dot--${C.LEVELS[r.level].css}" title="${esc(r.tips.join('\n'))}"></i>` : '<i class="vxi-dot vxi-dot--none"></i>';
        const cls = `vxi-r${index % 2 ? ' is-alt' : ''}${r.cont ? ' is-cont' : ''}${r.level ? ` has-issue has-issue--${C.LEVELS[r.level].css}` : ''}${target ? ' is-target' : ''}`;
        return `<tr class="${cls}" data-row-key="${esc(r.key)}"><td class="vxi-rowno">${dot}<span>${r.fila}</span></td>${r.cells}</tr>`;
    }
    function spacer(px, cols) {
        return px > 0 ? `<tr class="vxi-spacer" aria-hidden="true"><td colspan="${cols}" style="height:${px}px"></td></tr>` : '';
    }
    function paintRows(force) {
        const wrap = document.getElementById('vxRows'), body = document.getElementById('vxRowsBody');
        if (!tbl || !wrap || !body) return;
        const n = tbl.view.length, h = tbl.h;
        const visible = Math.ceil(Math.max(wrap.clientHeight, 480) / h);
        const first = Math.max(0, Math.min(n - 1, Math.floor((wrap.scrollTop - tbl.head) / h) - ROW_BUFFER));
        const last = Math.min(n, first + visible + ROW_BUFFER * 2 + 1);
        const sig = `${tbl.ver}|${first}|${last}|${tbl.target}|${h}`;
        if (!force && sig === tbl.sig) return;
        tbl.sig = sig;
        let html = spacer(first * h, tbl.cols.length);
        for (let i = first; i < last; i++) html += rowHtml(tbl.view[i], i);
        body.innerHTML = html + spacer((n - last) * h, tbl.cols.length);
    }
    function scheduleRows() {
        if (tbl.frame) return;
        tbl.frame = requestAnimationFrame(() => { tbl.frame = 0; paintRows(); });
    }
    function rowsCountText() {
        const total = tbl.rows.length, withIssues = tbl.rows.filter(r => r.level).length;
        const el = document.getElementById('vxRowsCount');
        if (!el) return;
        const base = tbl.only ? `${fmt(tbl.view.length)} filas con avisos de ${fmt(total)}` : `${fmt(total)} ${total === 1 ? 'fila' : 'filas'}`;
        el.textContent = !tbl.only && withIssues ? `${base} · ${fmt(withIssues)} con avisos` : base;
    }
    function setView() {
        tbl.view = tbl.only ? tbl.rows.filter(r => r.level) : tbl.rows;
        tbl.pos = new Map(tbl.view.map((r, i) => [r.key, i]));
        tbl.ver++;
        rowsCountText();
    }
    function initRows(rows, cols, issues) {
        const wrap = document.getElementById('vxRows');
        if (!wrap) { tbl = null; return; }
        rows.forEach(r => { const m = issues.get(r.key); if (m) { r.level = m.level; r.tips = m.tips; } });
        tbl = { rows, cols, view: rows, pos: null, only: false, h: ROW_HEIGHT, head: 40, target: null, timer: 0, frame: 0, ver: 0, sig: '' };
        setView();
        wrap.addEventListener('scroll', scheduleRows, { passive: true });
        paintRows(true);
        // Medimos la altura real de una fila y del encabezado para que el salto caiga justo.
        const tr = wrap.querySelector('tr.vxi-r'), th = wrap.querySelector('thead');
        if (th) tbl.head = th.offsetHeight;
        if (tr && Math.abs(tr.offsetHeight - tbl.h) > 0.5) { tbl.h = tr.offsetHeight; paintRows(true); }
    }
    function rowsNote(text) {
        const note = document.getElementById('vxRowsNote');
        if (!note) return;
        note.hidden = !text;
        note.innerHTML = text ? `<i class="fa fa-info-circle" aria-hidden="true"></i> ${esc(text)}` : '';
    }
    /** Lleva la vista hasta la fila del Excel que menciona un aviso y la resalta unos segundos. */
    function goToRow(key) {
        const card = document.getElementById('vxRowsCard'), wrap = document.getElementById('vxRows');
        if (!tbl || !card || !wrap) return;
        const behavior = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth';
        const fila = key.split(':')[1];
        if (!tbl.rows.some(r => r.key === key)) {
            rowsNote(`La fila ${fila} no aparece en la tabla porque no se va a cargar (tiene un error). Corregila en el Excel.`);
            card.scrollIntoView({ behavior, block: 'start' });
            return;
        }
        rowsNote('');
        if (!tbl.pos.has(key)) {
            tbl.only = false;
            const box = document.getElementById('vxOnlyIssues'); if (box) box.checked = false;
            setView();
        }
        tbl.target = key;
        clearTimeout(tbl.timer);
        tbl.timer = setTimeout(() => { if (tbl) { tbl.target = null; paintRows(); } }, 6000);
        const idx = tbl.pos.get(key);
        const top = Math.max(0, idx * tbl.h - (wrap.clientHeight - tbl.head - tbl.h) / 2);
        // Dibujamos primero el tramo de destino, así la fila ya está lista cuando llegamos.
        wrap.scrollTop = Math.abs(wrap.scrollTop - top) < wrap.clientHeight * 3 ? wrap.scrollTop : top;
        paintRows(true);
        wrap.scrollTo({ top, behavior });
        card.scrollIntoView({ behavior, block: 'start' });
        const back = document.getElementById('vxRowsBack'); if (back) back.hidden = false;
    }

    /* ---------- Local ---------- */
    function localCardTrans() {
        const body = `<div class="vxi-field">
                <label for="vxPreviewLocal">¿De qué local son estas ventas?</label>
                <select class="form-select" id="vxPreviewLocal">${optionList(idLocal)}</select>
                <small>Todas las ventas de este archivo se cargan en el local que elijas. Solo ves los locales que tenés asignados.</small>
                <div class="vxi-field-msg" id="vxLocalMsg" hidden></div>
            </div>`;
        return card('fa-map-marker', 'Local', 'Este archivo tiene las ventas de un solo local.', body, { id: 'vxLocalCard', cls: 'vxi-card--compact' });
    }
    function localCardConsolidated() {
        if (!origins.length) return card('fa-map-marker', 'Locales del archivo', '', '<div class="vxi-empty">No encontramos locales en este archivo.</div>', { id: 'vxLocalCard' });
        // Nombres del Excel que no se parecen a ningún local del sistema: se eligen a mano, solo esos.
        const lost = origins.filter(o => !findLocal(o, locales));
        const manualRows = lost.length
            ? `<div class="vxi-manual"><p>Si en el sistema se llama distinto, elegí a cuál corresponde. Si lo dejás sin elegir, sus ventas no se cargan.</p>${lost.map((name, i) => `<div class="vxi-field"><label for="vxManual${i}">«${esc(name)}» del archivo</label><select class="form-select vx-map-local" id="vxManual${i}" data-origin="${esc(name)}"><option value="">No cargar sus ventas</option>${locales.map(x => `<option value="${Number(x.Id)}">${esc(x.Nombre)}</option>`).join('')}</select></div>`).join('')}</div>`
            : '';
        const body = `<div class="vxi-field vxi-field--chips">
                <label for="vxMapLocales">Locales que se van a cargar</label>
                <select class="form-select" id="vxMapLocales" multiple data-s2-skip>${localOptionsMulti()}</select>
                <div class="d-flex flex-wrap gap-2 mt-2">
                    <button type="button" class="btn btn-sm btn-outline-secondary" data-chips="all" title="Elige todos tus locales que aparecen en el archivo">Elegir todos</button>
                    <button type="button" class="btn btn-sm btn-outline-secondary" data-chips="none">Quitar todos</button>
                </div>
                <div class="vxi-local-status" id="vxLocalStatus" role="status" aria-live="polite">${localStatusHtml()}</div>
                <ul class="vxi-local-warn" id="vxLocalWarn"${localWarnHtml() ? '' : ' hidden'}>${localWarnHtml()}</ul>
                <div class="vxi-field-msg" id="vxLocalMsg" hidden></div>
            </div>${manualRows}`;
        return card('fa-map-marker', 'Locales del archivo', 'Estos son los locales tuyos que reconocimos en el Excel. Podés sacar o agregar locales.', body, { id: 'vxLocalCard' });
    }

    /* ---------- Render principal ---------- */
    function renderTrans(x) {
        const totals = C.issueSummary(x.Incidencias).totals;
        const ventas = x.CantidadOperaciones || x.Operaciones?.length;
        const kpis = [
            kpi('fa-calendar', 'Período', periodText(x), 'base'),
            kpi('fa-shopping-cart', 'Ventas', fmt(ventas), 'base'),
            kpi('fa-usd', 'Total vendido', C.money(x.TotalCalculado), 'money'),
            localKpi(),
            statusKpi(x, totals)
        ].join('');
        const cols = [colDef('Fila', 7), colDef('Fecha', 7), colDef('N° de venta', 9), colDef('Canal', 11), colDef('Turno', 13), colDef('Comprobante', 13), colDef('Forma de pago', 13), colDef('Total', 9, true), colDef('Cobrado', 9, true)];
        // Una fila por cada línea de pago del Excel: así el número coincide con el de los avisos.
        const rows = [];
        (x.Operaciones || []).forEach(o => {
            const pagos = (o.Pagos || []).map(p => ({ p, fila: Number((String(p.IdPago || '').match(/:(\d+)$/) || [])[1]) || o.NumeroFilaOrigen }));
            if (!pagos.length) pagos.push({ p: null, fila: o.NumeroFilaOrigen });
            pagos.sort((a, b) => a.fila - b.fila).forEach((pg, i) => {
                const first = i === 0, mute = first ? '' : ' class="vxi-muted"';
                const total = first ? `<td class="vxi-num">${money(o.TotalOrigen ?? o.Total)}</td>` : `<td class="vxi-num">${dash}</td>`;
                const paid = pg.p ? pg.p.Importe : o.ImporteCobrado;
                rows.push({
                    key: `t:${pg.fila}`, fila: pg.fila, cont: !first,
                    cells: `<td${mute}>${C.date(o.Fecha)}</td><td${mute}>${esc(o.IdVenta)}</td><td${mute}>${o.Canal ? esc(o.Canal) : dash}</td><td${mute}>${o.Turno ? esc(o.Turno) : dash}</td><td${mute}>${esc(o.TipoComprobante || o.NroComp || '') || dash}</td><td>${pg.p?.MedioPagoOrigen ? esc(pg.p.MedioPagoOrigen) : dash}</td>${total}<td class="vxi-num">${money(paid)}</td>`
                });
            });
        });
        rows.sort((a, b) => a.fila - b.fila);
        const extra = x.TotalDeclarado == null ? '' : `<p class="vxi-foot">Total que figura en el Excel: <strong>${C.money(x.TotalDeclarado)}</strong></p>`;
        return { kpis, local: localCardTrans(), rows, cols, extra, kind: 'Ventas por ticket' };
    }
    function renderConsolidated(x) {
        const totals = C.issueSummary(x.Incidencias).totals;
        origins = [...new Set([...(x.Snapshots || []).map(v => v.LocalOrigen), ...(x.Ajustes || []).map(v => v.LocalOrigen)].filter(Boolean))];
        manual = {}; chips = autoChips(origins);
        const kpis = [
            kpi('fa-calendar', 'Período', periodText(x), 'base'),
            kpi('fa-list-alt', 'Días con resumen', fmt(x.CantidadSnapshots || x.Snapshots?.length), 'base'),
            kpi('fa-usd', 'Venta neta total', C.money(x.TotalCalculado), 'money'),
            localsKpi(),
            statusKpi(x, totals)
        ].join('');
        const cols = [colDef('Fila', 7), colDef('Tipo', 13), colDef('Fecha', 7), colDef('Local en el Excel', 14), colDef('N° de venta', 10), colDef('Importe', 11, true), colDef('Estado', 12)];
        const toRow = (v, sheet, type, amount) => ({
            key: `${sheet}:${v.NumeroFilaOrigen}`, fila: v.NumeroFilaOrigen,
            cells: `<td>${esc(type)}</td><td>${C.date(v.Fecha)}</td><td>${v.LocalOrigen ? esc(v.LocalOrigen) : dash}</td><td>${v.IdVentaOrigen ? esc(v.IdVentaOrigen) : dash}</td><td class="vxi-num">${money(amount)}</td><td>${v.Estado || v.EstadoCompletitud ? C.badge(v.Estado || v.EstadoCompletitud) : dash}</td>`
        });
        const rows = [
            ...(x.Snapshots || []).map(v => toRow(v, 'h', 'Resumen del día', v.VentaNeta)),
            ...(x.Ajustes || []).map(v => toRow(v, 'c', 'Diferencia de cobro', v.Diferencia))
        ];
        const extra = '<p class="vxi-foot">Se cargan las hojas HISTORICO y CONTROL $1. La hoja BASE no se carga porque repite datos.</p>';
        return { kpis, local: localCardConsolidated(), rows, cols, extra, kind: 'Resumen diario de locales' };
    }
    function render() {
        const x = preview.Transaccional || preview.Consolidado;
        const r = preview.Transaccional ? renderTrans(x) : renderConsolidated(x);
        const issuesCount = (x.Incidencias || []).length;
        const issueSide = issuesCount ? `<span class="vxi-count-chip" title="Cantidad de avisos">${fmt(issuesCount)}</span>` : '';
        previewHost.innerHTML = `
            ${card('fa-file-text-o', 'Archivo elegido', 'Revisá que sea el correcto antes de cargarlo.', fileCard(x, r.kind), { cls: 'vxi-card--file' })}
            <div class="vxi-kpis">${r.kpis}</div>
            ${r.local}
            ${card('fa-bell', 'Avisos sobre el archivo', 'Cosas que encontramos al leerlo. Tocá «Ver detalle» y después una fila para verla en la tabla.', incidentsBody(x.Incidencias), { side: issueSide, id: 'vxIssuesCard' })}
            ${tableCard(r.cols, r.rows.length, [...rowIssueMap(x.Incidencias).keys()].some(k => r.rows.some(row => row.key === k)))}${r.extra}
            <div class="vxi-actionbar" id="vxActionBar">
                <div class="vxi-action-msg" id="vxActionMsg" role="alert" hidden></div>
                <div class="vxi-action-row">
                    <label class="vxi-replace" for="vxReplace">
                        <input class="form-check-input" type="checkbox" id="vxReplace" />
                        <span><strong>Reemplazar si ya estaba cargado</strong><small>Úsalo solo si estas ventas o estos días ya se habían cargado antes.</small></span>
                    </label>
                    <div class="vxi-action-btns">
                        <button class="btn btn-outline-secondary" type="button" id="vxReset">Cancelar</button>
                        <button class="btn btn-new vxi-primary" type="button" id="vxConfirm"><i class="fa fa-check" aria-hidden="true"></i> Cargar archivo</button>
                    </div>
                </div>
            </div>`;
        previewHost.classList.remove('d-none');
        // Con el Excel ya leído, el local se elige en su tarjeta (un solo selector visible).
        showPreLocal(false);
        if (preview.Consolidado) initSelect2Multi(document.getElementById('vxMapLocales'));
        updateConfirm();
        if (r.rows.length) initRows(r.rows, r.cols, rowIssueMap(x.Incidencias)); else tbl = null;
    }
    function actionMsg(text) {
        const box = document.getElementById('vxActionMsg');
        if (!box) return;
        box.hidden = !text;
        box.innerHTML = text ? `<i class="fa fa-exclamation-triangle" aria-hidden="true"></i> ${esc(text)}` : '';
    }
    function localProblem(text, select) {
        const msg = document.getElementById('vxLocalMsg');
        if (msg) { msg.hidden = false; msg.innerHTML = `<i class="fa fa-exclamation-circle" aria-hidden="true"></i> ${esc(text)}`; }
        select?.classList.add('is-invalid');
        document.getElementById('vxLocalCard')?.scrollIntoView({ behavior: 'smooth', block: 'center' });
        select?.focus({ preventScroll: true });
    }

    /* ---------- Local elegido: una sola fuente de verdad ---------- */
    function updateConfirm() {
        refreshSteps();
        const button = document.getElementById('vxConfirm');
        if (!button || busy) return;
        const ready = preview?.Transaccional ? !!idLocal : readyCount() > 0;
        button.disabled = !ready;
        button.title = ready ? '' : (preview?.Transaccional ? 'Elegí primero de qué local son las ventas.' : 'Elegí al menos un local del archivo.');
    }
    function refreshStatus() {
        const x = preview?.Transaccional || preview?.Consolidado;
        if (!x) return;
        replaceKpi('vxKpiEstado', statusKpi(x, C.issueSummary(x.Incidencias).totals));
        const verified = document.getElementById('vxVerified');
        if (verified) verified.innerHTML = verifiedNote(x);
    }
    /** Vuelve a revisar si el archivo ya se cargó en el local elegido (sin releer el Excel). */
    async function verifyLoaded() {
        const x = preview?.Transaccional, token = ++verifyToken;
        if (!x) return;
        let loaded = false;
        if (idLocal && x.HashSHA256) {
            try {
                const r = await C.get(`/Ventas/ArchivoYaCargado?hash=${encodeURIComponent(x.HashSHA256)}&idLocal=${encodeURIComponent(idLocal)}`);
                loaded = !!(r.yaImportado ?? r.YaImportado);
            } catch { loaded = false; }
        }
        if (token !== verifyToken || preview?.Transaccional !== x) return;
        x.YaImportado = loaded;
        refreshStatus();
    }
    /** Único punto donde cambia el local: actualiza estado, selectores, tarjetas, botón y revisión de duplicado. */
    function setLocal(value) {
        idLocal = localName(value) ? String(Number(value)) : '';
        syncSelect(localSelect);
        const card = document.getElementById('vxPreviewLocal');
        if (card) { syncSelect(card); card.classList.remove('is-invalid'); }
        const msg = document.getElementById('vxLocalMsg'); if (msg) msg.hidden = true;
        replaceKpi('vxKpiLocal', localKpi());
        if (preview?.Transaccional) {
            preview.Transaccional.YaImportado = false;
            refreshStatus(); updateConfirm(); verifyLoaded();
        }
    }
    /** Deja el select mostrando el local del estado (también el cuadro de Select2, sin disparar otro cambio). */
    function syncSelect(select) {
        if (select.value !== idLocal) select.value = idLocal;
        if (jq && jq(select).data('select2')) jq(select).trigger('change.select2');
    }

    /** Lee el Excel elegido. La zona del archivo queda bloqueada con el avance hasta que termine (bien o mal). */
    /** Descarta la vista previa de un solo archivo y deja la zona lista para elegir otro. */
    function resetSingle() {
        tbl = null; preview = null; input.value = ''; previewHost.classList.add('d-none'); previewHost.innerHTML = ''; UI.idle(); showPreLocal(true);
    }
    async function upload(files) {
        if (UI.isBusy() || busy) return;
        // Varios archivos (o ya hay un lote armado): se arma el lote. Un solo archivo sigue el camino de siempre.
        const many = Array.from(files || []);
        if (Lote && (many.length > 1 || Lote.isActive())) { Lote.add(many); return; }
        const check = UI.check(files);
        if (check.error) { UI.error('No podemos usar este archivo', check.error, check.file); return; }
        const file = check.file;
        if (!file) return;
        const fd = new FormData(); fd.append('files', file);
        if (idLocal) fd.append('idLocal', idLocal);
        showPreLocal(true); previewHost.classList.add('d-none');
        UI.begin('reading', file);
        try {
            const response = await fetch('/Ventas/Previsualizar', { method: 'POST', headers: C.headers(false), body: fd });
            const data = await response.json().catch(() => ({}));
            if (!response.ok) throw Object.assign(new Error(data.mensaje || data.Mensaje || `No se pudo leer el archivo (código ${response.status}).`), { status: response.status });
            preview = Array.isArray(data) ? data[0] : data;
            if (!preview?.Transaccional && !preview?.Consolidado) throw new Error('No reconocimos este Excel como un archivo de ventas. Revisá que sea el que baja del sistema de ventas.');
            UI.end(); UI.idle();
            render();
            previewHost.scrollIntoView({ behavior: 'smooth', block: 'start' });
        } catch (e) {
            preview = null; tbl = null; previewHost.classList.add('d-none'); showPreLocal(true);
            UI.end(); UI.error('No pudimos leer el archivo', UI.friendly(e, 'No se pudo leer el archivo.'), file);
        }
    }
    async function confirm() {
        if (!preview || busy || UI.isBusy()) return;
        actionMsg('');
        const request = { IdLocal: null, ReemplazarSiExiste: document.getElementById('vxReplace').checked, MapaLocales: {}, Preview: preview };
        if (preview.Transaccional) {
            const select = document.getElementById('vxPreviewLocal');
            request.IdLocal = Number(idLocal || 0);
            if (!request.IdLocal) { localProblem('Elegí de qué local son estas ventas para poder cargar el archivo.', select); return; }
        } else {
            const plan = localPlan();
            if (!plan.some(p => p.id > 0)) { localProblem('Elegí al menos un local del archivo para poder cargarlo.', document.getElementById('vxMapLocales')); return; }
            // Id 0 = ese local del Excel no se carga (el servidor lo saltea).
            plan.forEach(p => { request.MapaLocales[p.origin] = p.id > 0 ? p.id : 0; });
        }
        const button = document.getElementById('vxConfirm');
        const loaded = preview.Transaccional || preview.Consolidado;
        const fileInfo = { name: loaded?.NombreArchivo || 'Archivo de ventas' };
        busy = true; UI.begin('importing', fileInfo);
        button.innerHTML = '<i class="fa fa-spinner fa-spin" aria-hidden="true"></i> Cargando…';
        try {
            const result = await C.get('/Ventas/ConfirmarImportacion', { method: 'POST', body: JSON.stringify(request) });
            busy = false; UI.end();
            previewHost.classList.add('d-none'); previewHost.innerHTML = '';
            tbl = null; preview = null; showPreLocal(true);
            UI.success(result.Mensaje || 'Las ventas se cargaron correctamente.', fileInfo);
            drop.scrollIntoView({ behavior: 'smooth', block: 'center' });
        } catch (e) {
            busy = false; UI.end(); UI.idle();
            actionMsg(UI.friendly(e, 'No se pudieron cargar las ventas.'));
            button.innerHTML = '<i class="fa fa-refresh" aria-hidden="true"></i> Probar de nuevo'; updateConfirm();
            button.focus({ preventScroll: true });
        }
    }
    document.addEventListener('DOMContentLoaded', async () => {
        locales = await C.localesAsignados();
        localSelect.innerHTML = optionList();
        // Elegir o soltar el archivo (con sus bloqueos y estados) lo maneja VentasImportUI; acá solo se recibe lo elegido.
        UI.onFiles(files => upload(files));
        // Carga de varios archivos: usa los mismos criterios para reconocer locales que el resto de la pantalla.
        Lote?.init({
            locales: () => locales,
            findLocal,
            normName,
            autoChips,
            preLocal: () => idLocal,
            enter: () => { resetSingle(); showPreLocal(false); },
            leave: () => showPreLocal(true)
        });
        const jumpFrom = target => {
            const li = target.closest('li.is-jump');
            if (!li) return false;
            goToRow(li.dataset.rowKey);
            return true;
        };
        previewHost.addEventListener('keydown', e => {
            if ((e.key === 'Enter' || e.key === ' ') && e.target.matches('li.is-jump')) { e.preventDefault(); jumpFrom(e.target); }
        });
        previewHost.addEventListener('click', e => {
            if (jumpFrom(e.target)) return;
            if (e.target.closest('#vxRowsBack')) {
                const issues = document.getElementById('vxIssuesCard');
                issues?.scrollIntoView({ behavior: window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth', block: 'start' });
                return;
            }
            const add = e.target.closest('[data-add-local]');
            if (add) { setChips([...chips, add.dataset.addLocal]); return; }
            const bulk = e.target.closest('[data-chips]');
            if (bulk) {
                const inFile = origins.map(o => findLocal(o, locales)).filter(Boolean);
                setChips(bulk.dataset.chips === 'all' ? (inFile.length ? inFile : locales).map(x => x.Id) : []);
                return;
            }
            if (e.target.closest('#vxConfirm')) confirm();
            else if (e.target.closest('#vxReset')) {
                resetSingle();
                drop.scrollIntoView({ behavior: 'smooth', block: 'center' });
            }
        });
        previewHost.addEventListener('change', e => {
            if (e.target.id === 'vxOnlyIssues' && tbl) {
                tbl.only = e.target.checked; tbl.target = null; rowsNote('');
                setView();
                const wrap = document.getElementById('vxRows'); if (wrap) wrap.scrollTop = 0;
                paintRows(true);
            }
        });
        const onSelect = select => {
            select.classList.remove('is-invalid');
            const msg = document.getElementById('vxLocalMsg'); if (msg) msg.hidden = true;
            if (select.id === 'vxPreviewLocal' || select === localSelect) setLocal(select.value);
            else if (select.id === 'vxMapLocales') setChips([...select.selectedOptions].map(o => o.value));
            else if (select.classList.contains('vx-map-local')) setManual(select.dataset.origin, select.value);
        };
        // Con jQuery, un solo manejador recibe tanto el cambio nativo como el que avisa Select2.
        if (jq) {
            jq(previewHost).on('change.vxLocal', 'select', function () { onSelect(this); });
            jq(localSelect).on('change.vxLocal', function () { onSelect(this); });
        } else {
            previewHost.addEventListener('change', e => { const s = e.target.closest('select'); if (s) onSelect(s); });
            localSelect.addEventListener('change', () => onSelect(localSelect));
        }
    });
})();
