/* ============================================================================
 * ProveedoresInsumosImport.js
 *  - Importación inteligente de listas de precios (xlsx / xls / csv / pdf)
 *      · multiarchivo, proveedor por archivo (con sugerencia automática)
 *      · detección de columnas editable, vista previa de cambios, importación masiva
 *  - Vinculación inteligente con insumos (sugerencias por parecido, aceptar en lote)
 * Depende de: jQuery, Bootstrap 5, site.js (exitoModal / errorModal / confirmarModal)
 * ========================================================================= */
(function (w) {
    'use strict';

    const API = '/ProveedoresInsumos/';
    const jwt = () => ((typeof token !== 'undefined' && token) ? token : (localStorage.getItem('JwtToken') || ''));
    const $id = id => document.getElementById(id);

    /* ------------------------------------------------------------ utilidades */
    const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    const fmtMoney = n => (n == null || !isFinite(n)) ? '-' :
        '$ ' + Number(n).toFixed(2).replace('.', ',').replace(/\B(?=(\d{3})+(?!\d))/g, '.');
    const fmtInt = n => Number(n || 0).toLocaleString('es-AR');
    const fmtSize = b => b >= 1048576 ? (b / 1048576).toFixed(1) + ' MB' : Math.max(1, Math.round(b / 1024)) + ' KB';
    const r2 = n => Math.round((n + Number.EPSILON) * 100) / 100;
    const sleep = ms => new Promise(r => setTimeout(r, ms));

    /* Select2 global (site-select2.js): reemplaza opciones y refresca el widget */
    function s2Opciones(sel, html, valor) {
        sel.innerHTML = html;
        if (valor != null) sel.value = valor;
        if (w.KyoSelect2) w.KyoSelect2.refresh(sel);
    }
    function s2Iniciar(root) {
        if (w.KyoSelect2 && root) w.KyoSelect2.initAll(root);
    }

    /* ---- Scroll blindado --------------------------------------------------------------
     * Causas típicas de "se rompe el scroll de la derecha":
     *  1) Se re-dibuja una zona (innerHTML) con un Select2 abierto: el desplegable queda huérfano dentro de
     *     .modal (position:absolute), tapa la rueda y hace que .modal tenga su propia barra de scroll.
     *  2) Re-dibujos que mueven el scrollTop mientras se analizan archivos.
     * Por eso: se destruyen los Select2 antes de re-dibujar, se limpian huérfanos, se conserva el scrollTop
     * y hay una red de seguridad para la rueda del mouse.
     * ------------------------------------------------------------------------------- */
    const hayS2Abierto = () => !!document.querySelector('select.select2-hidden-accessible') &&
        Array.from(document.querySelectorAll('select.select2-hidden-accessible'))
            .some(s => { try { return w.jQuery(s).data('select2') && w.jQuery(s).select2('isOpen'); } catch { return false; } });

    function s2Destruir(root) {
        if (!root || !w.jQuery) return;
        root.querySelectorAll('select').forEach(s => {
            try { if (w.jQuery(s).data('select2')) w.jQuery(s).select2('destroy'); } catch { }
        });
    }

    /** Desplegables de Select2 que quedaron colgados de .modal / body sin un select abierto que los use. */
    function s2LimpiarHuerfanos() {
        if (hayS2Abierto()) return;
        document.querySelectorAll('#modalImpInt > .select2-container, #modalVinc > .select2-container, body > .select2-container--open')
            .forEach(c => c.remove());
    }

    /** Ejecuta un re-dibujado sin perder la posición del scroll ni dejar Select2 huérfanos. */
    function redibujar(bodyId, zona, fn) {
        const body = $id(bodyId);
        const top = body ? body.scrollTop : 0;
        if (zona) s2Destruir(zona);
        fn();
        s2LimpiarHuerfanos();
        if (body) {
            body.scrollTop = top;
            requestAnimationFrame(() => { if (body.scrollTop !== top && body.scrollHeight - body.clientHeight >= top) body.scrollTop = top; });
        }
    }

    function protegerScroll(modalId, bodyId) {
        const modal = $id(modalId), body = $id(bodyId);
        if (!modal || !body) return;

        // Red de seguridad: si la rueda no movió el cuerpo (y podía moverse), lo movemos nosotros.
        modal.addEventListener('wheel', e => {
            if (e.ctrlKey || Math.abs(e.deltaY) < Math.abs(e.deltaX)) return;
            if (e.target.closest && e.target.closest('.select2-results__options, .vres, textarea')) return;
            const antes = body.scrollTop;
            const dy = e.deltaMode === 1 ? e.deltaY * 16 : e.deltaMode === 2 ? e.deltaY * body.clientHeight : e.deltaY;
            requestAnimationFrame(() => requestAnimationFrame(() => {
                if (Math.abs(body.scrollTop - antes) > 0.5) return;           // el navegador ya scrolleó
                const max = body.scrollHeight - body.clientHeight;
                if (max <= 0) return;
                if ((dy < 0 && antes <= 0) || (dy > 0 && antes >= max - 1)) return;
                body.scrollTop = antes + dy;
            }));
        }, { passive: true });

        // Limpieza periódica mientras el modal está abierto.
        let timer = null;
        modal.addEventListener('shown.bs.modal', () => {
            clearInterval(timer);
            timer = setInterval(() => {
                if (!modal.classList.contains('show')) { clearInterval(timer); return; }
                s2LimpiarHuerfanos();
                if (modal.scrollTop) modal.scrollTop = 0;                     // .modal nunca debe scrollear solo
            }, 1200);
        });
        modal.addEventListener('hidden.bs.modal', () => { clearInterval(timer); s2LimpiarHuerfanos(); });
        modal.addEventListener('scroll', () => { if (modal.scrollTop) modal.scrollTop = 0; }, { passive: true });
    }

    function msgDe(j, def) { return (j && (j.Mensaje || j.mensaje || j.title || j.detail)) || def; }

    async function api(path, opt = {}) {
        const headers = { 'Authorization': 'Bearer ' + jwt() };
        let body;
        if (opt.form) body = opt.form;
        else if (opt.json !== undefined) { headers['Content-Type'] = 'application/json;charset=utf-8'; body = JSON.stringify(opt.json); }
        const r = await fetch(API + path, { method: opt.method || (body ? 'POST' : 'GET'), headers, body });
        let j = null;
        try { j = await r.json(); } catch { }
        if (!r.ok) throw new Error(msgDe(j, 'Error ' + r.status));
        return j;
    }

    function parseNum(v) {
        if (v == null || v === '') return NaN;
        if (typeof v === 'number') return v;
        let s = String(v).replace(/\u00A0/g, ' ').trim();
        s = s.replace(/(?:USD|ARS|U\$S|AR\$|\$|%)/gi, '').replace(/\s+/g, '');
        s = s.replace(/[^\d.,-]/g, '');
        if (!s || s === '-' || s === ',' || s === '.') return NaN;
        const c = s.lastIndexOf(','), d = s.lastIndexOf('.');
        if (c !== -1 && d !== -1) {
            const dec = c > d ? ',' : '.', mil = dec === ',' ? '.' : ',';
            s = s.split(mil).join('').replace(dec, '.');
        } else if (c !== -1) {
            s = s.split('.').join('');
            s = s.replace(/,([^,]*)$/, '.$1').replace(/,/g, '');
        } else {
            s = s.replace(/\.(?=.*\.)/g, '');
        }
        const n = parseFloat(s);
        return isFinite(n) ? n : NaN;
    }

    function parsePct(v) {
        if (v == null || v === '') return NaN;
        if (typeof v === 'number') return (v > 0 && v < 1) ? r2(v * 100) : v;
        const raw = String(v);
        const n = parseNum(raw);
        if (!isFinite(n)) return NaN;
        return (!raw.includes('%') && n > 0 && n < 1) ? r2(n * 100) : n;
    }

    const cellStr = v => {
        if (v == null) return '';
        if (typeof v === 'number') return Number.isInteger(v) ? String(v) : String(r2(v));
        return String(v).replace(/\s+/g, ' ').trim();
    };

    function iconoArchivo(tipo, nombre) {
        const t = (tipo || (nombre || '').split('.').pop() || '').toLowerCase();
        if (t.includes('pdf')) return '<i class="fa fa-file-pdf-o pi-ico-pdf"></i>';
        if (t.includes('csv')) return '<i class="fa fa-file-text-o pi-ico-csv"></i>';
        return '<i class="fa fa-file-excel-o pi-ico-xls"></i>';
    }

    const ROLES = [
        ['codigo', 'Código'],
        ['descripcion', 'Descripción'],
        ['presentacion', 'Presentación'],
        ['precio', 'Precio (total)'],
        ['precioUnitario', 'Precio unitario'],
        ['cantidad', 'Cantidad'],
        ['descuento', '% Descuento'],
        ['categoria', 'Categoría (no se guarda)'],
        ['ignorar', '— Ignorar —']
    ];

    const RX_UM = /^(un|u|unid|unidad(es)?|kg|kgs|lt|lts|l|gr|grs|g|cc|ml|c\/u|x|caja|bulto|pack)\.?$/i;

    function limpiarNombreArchivo(n) {
        return String(n || '')
            .replace(/\.[a-z0-9]+$/i, '')
            .replace(/#\s*\d+/g, ' ')
            .replace(/\(\s*[\d\-\/.]+\s*\)/g, ' ')
            .replace(/[_\-]+/g, ' ')
            .replace(/\s+/g, ' ').trim();
    }

    /* ======================================================================
     *  IMPORTADOR
     * ==================================================================== */
    // step = paso actual · max = paso más avanzado desbloqueado (los visitados se pueden reabrir desde la barra)
    const S = { revSel: null, files: [], step: 1, max: 1, provs: [], seq: 0, analizando: 0, cola: [], importando: false };

    async function cargarProveedores(force) {
        if (S.provs.length && !force) return S.provs;
        const r = await fetch('/Proveedores/Lista', { headers: { 'Authorization': 'Bearer ' + jwt() } });
        const j = await r.json();
        S.provs = (Array.isArray(j) ? j : []).map(p => ({ id: p.Id, nombre: p.Nombre, fantasia: p.Fantasia || '' }))
            .filter(p => p.id > 0 && p.nombre)
            .sort((a, b) => a.nombre.localeCompare(b.nombre, 'es'));
        return S.provs;
    }

    const optsProv = (sel, conNuevo) => {
        let h = '<option value="">— Elegir proveedor —</option>';
        S.provs.forEach(p => { h += `<option value="${p.id}" data-fantasia="${esc(p.fantasia || '')}"${String(sel) === String(p.id) ? ' selected' : ''}>${esc(p.nombre)}</option>`; });
        if (conNuevo) h += '<option value="__nuevo">＋ Nuevo proveedor…</option>';
        return h;
    };

    function resetImport() {
        S.files = []; S.revSel = null; S.step = 1; S.max = 1; S.seq = 0; S.cola = []; S.analizando = 0; S.importando = false;
        $id('piFileList').innerHTML = '';
        s2Destruir($id('piCards'));
        s2LimpiarHuerfanos();
        $id('piCards').innerHTML = '';
        $id('piRevision').innerHTML = '';
        $id('piResultado').innerHTML = '';
    }

    async function abrirImportador() {
        resetImport();
        const el = $id('modalImpInt');
        bootstrap.Modal.getOrCreateInstance(el).show();
        irPaso(1);
        try {
            await cargarProveedores(true);
            s2Opciones($id('piProvTodos'), optsProv('', false));
        } catch (e) { errorModal('No se pudo cargar la lista de proveedores.'); }
    }

    /* -------------------------------- paso 1: subir y analizar */
    function agregarArchivos(lista) {
        const ok = /\.(xlsx|xls|csv|pdf)$/i;
        let rechazados = 0;
        Array.from(lista).forEach(f => {
            if (!ok.test(f.name)) { rechazados++; return; }
            S.files.push({
                id: ++S.seq, nombre: f.name, bytes: f.size, blob: f, estado: 'cola', error: '', data: null,
                provId: null, sugerido: null, sugerencias: [], tablas: [], abierto: null, preview: null, items: null,
                resultado: null, creandoProv: false, nombreNuevo: ''
            });
        });
        if (rechazados) advertenciaModal(rechazados + ' archivo(s) ignorado(s): solo se aceptan .xlsx, .xls, .csv o .pdf');
        renderListaArchivos();
        procesarCola();
    }

    function procesarCola() {
        while (S.analizando < 2) {
            const f = S.files.find(x => x.estado === 'cola');
            if (!f) break;
            S.analizando++;
            f.estado = 'analizando';
            renderListaArchivos();
            analizarArchivo(f).finally(() => {
                S.analizando--;
                renderListaArchivos();
                if (S.step === 2) renderCardsSeguro();
                procesarCola();
            });
        }
    }

    async function analizarArchivo(f) {
        try {
            const fd = new FormData();
            fd.append('archivo', f.blob, f.nombre);
            const j = await api('AnalizarArchivo', { form: fd });
            f.data = j;
            f.tablas = (j.Tablas || []).map(t => {
                const roles = (t.Roles || []).slice();
                const tb = {
                    ref: t, roles, incluir: true,
                    descFijo: t.DescuentoFijo != null ? Number(t.DescuentoFijo) : null,
                    memoKey: null, memo: null
                };
                tb.incluir = construirItems(tb).items.length > 0;
                return tb;
            });
            const sug = j.ProveedorSugerido;
            if (sug && sug.Id > 0) {
                f.sugerido = { id: sug.Id, nombre: sug.Nombre, score: sug.Score, motivo: sug.Motivo };
                if (sug.Score >= 55) f.provId = sug.Id;
            }
            f.sugerencias = (j.Sugerencias || [])
                .filter(s => s.Id > 0)
                .map(s => ({ id: s.Id, nombre: s.Nombre, score: s.Score, motivo: s.Motivo }));
            f.estado = 'ok';
        } catch (e) {
            f.estado = 'error';
            f.error = e.message || 'No se pudo leer el archivo';
        }
    }

    const totalFilas = f => f.tablas.filter(t => t.incluir).reduce((a, t) => a + construirItems(t).items.length, 0);

    function renderListaArchivos() {
        const cont = $id('piFileList');
        cont.innerHTML = S.files.map(f => {
            let estado;
            if (f.estado === 'cola') estado = '<span class="pi-pill">En cola…</span>';
            else if (f.estado === 'analizando') estado = '<span class="pi-pill pi-pill-run"><span class="spinner-border spinner-border-sm me-1"></span>Analizando…</span>';
            else if (f.estado === 'error') estado = `<span class="pi-pill pi-pill-err" title="${esc(f.error)}"><i class="fa fa-exclamation-triangle"></i> ${esc(f.error)}</span>`;
            else {
                const nt = f.tablas.length, nf = f.tablas.reduce((a, t) => a + construirItems(t).items.length, 0);
                estado = `<span class="pi-pill pi-pill-ok"><i class="fa fa-check"></i> ${nt} tabla${nt === 1 ? '' : 's'} · ${fmtInt(nf)} ítems</span>`;
                if (f.sugerido && f.provId === f.sugerido.id) estado += ` <span class="pi-pill pi-pill-prov"><i class="fa fa-truck"></i> ${esc(f.sugerido.nombre)}</span>`;
            }
            return `<div class="pi-file" data-fid="${f.id}">
                <div class="pi-file-ico">${iconoArchivo(f.data && f.data.Tipo, f.nombre)}</div>
                <div class="pi-file-main"><div class="pi-file-name" title="${esc(f.nombre)}">${esc(f.nombre)}</div>
                    <div class="pi-file-meta">${fmtSize(f.bytes)}</div></div>
                <div class="pi-file-state">${estado}</div>
                <button type="button" class="btn btn-sm btn-link text-danger pi-file-del" title="Quitar"><i class="fa fa-times"></i></button>
            </div>`;
        }).join('');
        actualizarFooter();
    }

    /* -------------------------------- construcción de ítems */
    function indices(roles, rol) {
        const r = [];
        roles.forEach((x, i) => { if (x === rol) r.push(i); });
        return r;
    }

    function construirItems(tb) {
        const key = tb.roles.join('|') + '#' + (tb.descFijo ?? '');
        if (tb.memoKey === key && tb.memo) return tb.memo;

        const R = tb.roles;
        const iCod = indices(R, 'codigo')[0] ?? -1;
        const iDesc = indices(R, 'descripcion');
        const iPres = indices(R, 'presentacion')[0] ?? -1;
        const iPre = indices(R, 'precio')[0] ?? -1;
        const iPu = indices(R, 'precioUnitario')[0] ?? -1;
        const iCant = indices(R, 'cantidad')[0] ?? -1;
        const iDto = indices(R, 'descuento')[0] ?? -1;

        const items = [];
        let omitidas = 0;
        const omitIdx = new Set();
        const filas = tb.ref.Filas || [];
        for (let k = 0; k < filas.length; k++) {
            const row = filas[k];
            const codigo = iCod >= 0 ? cellStr(row[iCod]) : '';
            let desc = iDesc.map(i => cellStr(row[i])).filter(Boolean).join(' ');
            if (iPres >= 0) {
                const p = cellStr(row[iPres]);
                if (p && !RX_UM.test(p) && !desc.toLowerCase().includes(p.toLowerCase())) desc = (desc + ' ' + p).trim();
            }
            const precio = iPre >= 0 ? parseNum(row[iPre]) : NaN;
            const pu = iPu >= 0 ? parseNum(row[iPu]) : NaN;
            let cant = iCant >= 0 ? parseNum(row[iCant]) : NaN;
            if (!isFinite(cant) || cant <= 0) cant = 1;
            let dto = iDto >= 0 ? parsePct(row[iDto]) : NaN;
            if (!isFinite(dto)) dto = tb.descFijo != null ? tb.descFijo : 0;
            if (dto < 0 || dto >= 100) dto = 0;

            const tienePrecio = (isFinite(precio) && precio > 0) || (isFinite(pu) && pu > 0);
            if (!tienePrecio || (!codigo && !desc)) { omitidas++; omitIdx.add(k); continue; }

            items.push({
                Codigo: codigo || null,
                Descripcion: desc || codigo,
                Costo: isFinite(precio) && precio > 0 ? r2(precio) : 0,
                Cantidad: r2(cant),
                PorcDesc: r2(dto),
                CostoUnitario: isFinite(pu) && pu > 0 ? r2(pu) : 0
            });
        }
        tb.memoKey = key;
        tb.memo = { items, omitidas, omitIdx };
        return tb.memo;
    }

    const cuCalc = it => it.CostoUnitario > 0 ? it.CostoUnitario
        : r2(it.Costo / (it.Cantidad > 0 ? it.Cantidad : 1) * (1 - (it.PorcDesc || 0) / 100));

    function itemsDeArchivo(f) {
        const items = [];
        let omitidas = 0;
        f.tablas.filter(t => t.incluir).forEach(t => {
            const r = construirItems(t);
            r.items.forEach(i => items.push(i));
            omitidas += r.omitidas;
        });
        return { items, omitidas };
    }

    /* -------------------------------- paso 2: tarjetas por archivo */
    const listo = f => f.estado === 'ok' && f.provId && !f.creandoProv && itemsDeArchivo(f).items.length > 0;

    function renderCards() {
        const abiertoPorDefecto = S.files.filter(f => f.estado === 'ok').length <= 2;
        const html = S.files.filter(f => f.estado === 'ok').map(f => {
            if (f.abierto === null) f.abierto = abiertoPorDefecto;
            const { items, omitidas } = itemsDeArchivo(f);
            const ok = listo(f);

            let provHtml;
            if (f.creandoProv) {
                provHtml = `<div class="input-group input-group-sm pi-newprov">
                    <input type="text" class="form-control pi-newprov-in" value="${esc(f.nombreNuevo)}" placeholder="Nombre del proveedor" maxlength="200" />
                    <button class="btn btn-new pi-newprov-ok" type="button"><i class="fa fa-check"></i> Crear</button>
                    <button class="btn btn-outline-secondary pi-newprov-no" type="button"><i class="fa fa-times"></i></button></div>`;
            } else {
                provHtml = `<select class="form-select form-select-sm pi-prov" data-s2-fantasia>${optsProv(f.provId, true)}</select>`;
                if (f.sugerencias && f.sugerencias.length) {
                    provHtml += `<div class="pi-sugs"><span class="pi-sugs-t"><i class="fa fa-lightbulb-o"></i> Sugerencias:</span>` +
                        f.sugerencias.map(s => `<button type="button" class="pi-sug-chip${Number(f.provId) === s.id ? ' is-on' : ''}" data-sid="${s.id}" title="${esc(s.motivo || '')}">
                            ${esc(s.nombre)} <small>${s.score}%</small></button>`).join('') +
                        `</div>`;
                } else if (f.sugerido && f.provId !== f.sugerido.id) {
                    provHtml += `<button type="button" class="btn btn-link btn-sm p-0 pi-usar-sug" title="${esc(f.sugerido.motivo || '')}">
                        <i class="fa fa-lightbulb-o"></i> ¿Será ${esc(f.sugerido.nombre)}?</button>`;
                } else if (f.sugerido && f.provId === f.sugerido.id) {
                    provHtml += `<small class="pi-sug-ok"><i class="fa fa-lightbulb-o"></i> Sugerido (${esc(f.sugerido.motivo || 'coincidencia')})</small>`;
                }
            }

            const avisos = (f.data.Avisos || []).map(a => `<div class="pi-aviso"><i class="fa fa-info-circle"></i> ${esc(a)}</div>`).join('');
            const tablas = f.tablas.map((t, ti) => renderTabla(f, t, ti)).join('');

            return `<div class="pi-card ${ok ? 'is-ok' : 'is-pend'}" data-fid="${f.id}">
                <div class="pi-card-h">
                    <div class="pi-file-ico">${iconoArchivo(f.data.Tipo, f.nombre)}</div>
                    <div class="pi-card-t">
                        <div class="pi-file-name" title="${esc(f.nombre)}">${esc(f.nombre)}</div>
                        <div class="pi-file-meta">${f.tablas.length} tabla${f.tablas.length === 1 ? '' : 's'} · ${fmtInt(items.length)} ítems con precio${omitidas ? ' · ' + fmtInt(omitidas) + ' filas sin precio omitidas' : ''}</div>
                    </div>
                    <div class="pi-card-prov">${provHtml}</div>
                    <div class="pi-card-state">${ok ? '<span class="pi-pill pi-pill-ok"><i class="fa fa-check"></i> Listo</span>'
                    : (!f.provId ? '<span class="pi-pill pi-pill-warn">Falta proveedor</span>' : '<span class="pi-pill pi-pill-warn">Sin ítems</span>')}</div>
                    <button type="button" class="btn btn-sm btn-outline-secondary pi-toggle" title="Ver columnas y datos"><i class="fa fa-chevron-${f.abierto ? 'up' : 'down'}"></i></button>
                    <button type="button" class="btn btn-sm btn-link text-danger pi-file-del" title="Quitar archivo"><i class="fa fa-times"></i></button>
                </div>
                <div class="pi-card-b ${f.abierto ? '' : 'd-none'}">${avisos}${tablas}</div>
            </div>`;
        }).join('');

        const errores = S.files.filter(f => f.estado === 'error').map(f =>
            `<div class="pi-card is-err"><div class="pi-card-h"><div class="pi-file-ico">${iconoArchivo('', f.nombre)}</div>
             <div class="pi-card-t"><div class="pi-file-name">${esc(f.nombre)}</div><div class="pi-file-meta text-danger">${esc(f.error)}</div></div>
             <button type="button" class="btn btn-sm btn-link text-danger pi-file-del" data-fid="${f.id}"><i class="fa fa-times"></i></button></div></div>`).join('');

        redibujar('piBody', $id('piCards'), () => {
            $id('piCards').innerHTML = html + errores || '<div class="text-muted p-4 text-center">No hay archivos analizados.</div>';
            s2Iniciar($id('piCards'));
        });
        actualizarFooter();
    }

    // Re-dibujado de tarjetas agrupado (varios análisis terminan juntos) y sin pisar un desplegable abierto.
    let cardsTimer = null;
    function renderCardsSeguro() {
        clearTimeout(cardsTimer);
        cardsTimer = setTimeout(function intentar() {
            if (S.step !== 2) return;
            if (hayS2Abierto() || document.activeElement?.closest?.('#piCards input')) { cardsTimer = setTimeout(intentar, 500); return; }
            renderCards();
        }, 60);
    }

    function renderTabla(f, t, ti) {
        const ref = t.ref;
        const { items, omitidas, omitIdx } = construirItems(t);
        const ncol = (ref.Encabezados || []).length;
        const todas = ref.Filas || [];
        const indices = [];
        for (let k = 0; k < todas.length; k++) { if (!t.soloOmit || omitIdx.has(k)) indices.push(k); }
        const tope = t.vista || 100;
        const muestra = indices.slice(0, tope);
        const head = (ref.Encabezados || []).map(h => `<th title="${esc(h)}">${esc(h || '—')}</th>`).join('');
        const sel = t.roles.map((r, ci) => `<td><select class="form-select form-select-sm pi-rol ${r === 'ignorar' ? 'is-ign' : ''}" data-ci="${ci}" data-s2-skip>${
            ROLES.map(([v, l]) => `<option value="${v}"${v === r ? ' selected' : ''}>${l}</option>`).join('')}</select></td>`).join('');
        const body = muestra.map(k => { const row = todas[k]; return `<tr class="${omitIdx.has(k) ? 'pi-row-omit' : ''}" title="${omitIdx.has(k) ? 'Esta fila no se importa (sin precio o sin descripción)' : ''}"><td class="pi-rn">${k + 1}</td>${Array.from({ length: ncol }, (_, ci) => {
            const v = row[ci];
            const cls = t.roles[ci] === 'ignorar' ? 'pi-col-ign' : '';
            return `<td class="${cls}" title="${esc(cellStr(v))}">${esc(cellStr(v))}</td>`;
        }).join('')}</tr>`; }).join('');

        const titulo = [ref.Hoja, ref.Titulo].filter(x => x && x.trim()).join(' · ') || ('Tabla ' + (ti + 1));
        const falta = [];
        if (!t.roles.includes('descripcion') && !t.roles.includes('codigo')) falta.push('descripción o código');
        if (!t.roles.includes('precio') && !t.roles.includes('precioUnitario')) falta.push('precio');

        return `<div class="pi-tabla ${t.incluir ? '' : 'is-off'}" data-ti="${ti}">
            <div class="pi-tabla-h">
                <label class="pi-chk"><input type="checkbox" class="pi-inc" ${t.incluir ? 'checked' : ''} /> <b>${esc(titulo)}</b></label>
                <span class="pi-pill">${fmtInt((ref.Filas || []).length)} filas</span>
                <span class="pi-pill ${items.length ? 'pi-pill-ok' : 'pi-pill-warn'}">${fmtInt(items.length)} importables</span>
                ${omitidas ? `<span class="pi-pill" title="Filas sin precio o sin descripción">${fmtInt(omitidas)} omitidas</span>` : ''}
                ${ref.Inferida ? '<span class="pi-pill pi-pill-warn" title="No se encontró un encabezado claro: revisá las columnas"><i class="fa fa-exclamation-triangle"></i> Columnas inferidas</span>' : ''}
                <span class="pi-dto ms-auto"><label>Descuento fijo %</label>
                    <input type="number" class="form-control form-control-sm pi-dto-in" min="0" max="99" step="0.01" value="${t.descFijo ?? ''}" placeholder="0" /></span>
            </div>
            ${ref.Nota ? `<div class="pi-aviso"><i class="fa fa-info-circle"></i> ${esc(ref.Nota)}</div>` : ''}
            ${falta.length && t.incluir ? `<div class="pi-aviso pi-aviso-warn"><i class="fa fa-exclamation-triangle"></i> Falta asignar: ${falta.join(' y ')}.</div>` : ''}
            <div class="pi-scroll"><table class="pi-mini">
                <thead><tr><th class="pi-rn">#</th>${head}</tr><tr class="pi-roles"><td class="pi-rn"></td>${sel}</tr></thead>
                <tbody>${body}</tbody></table></div>
            <div class="pi-tabla-pie">
                <span class="text-muted small">Mostrando ${fmtInt(Math.min(tope, indices.length))} de ${fmtInt(indices.length)} fila(s)${t.soloOmit ? ' omitidas' : ''}. Las filas en rojo no se importan.</span>
                ${indices.length > tope ? `<button type="button" class="btn btn-sm btn-outline-secondary pi-tabla-mas" data-n="200">Mostrar 200 más</button> <button type="button" class="btn btn-sm btn-outline-secondary pi-tabla-mas" data-n="all">Mostrar todas</button>` : ''}
                ${omitidas ? `<button type="button" class="btn btn-sm btn-link pi-tabla-omit">${t.soloOmit ? 'Ver todas las filas' : 'Ver solo las omitidas'}</button>` : ''}
            </div>
        </div>`;
    }

    /* -------------------------------- paso 3: revisión */
    const ESTADOS = {
        n: ['Nuevo', 'st-n'], m: ['Modificado', 'st-m'], i: ['Sin cambios', 'st-i'],
        d: ['Duplicado', 'st-d'], x: ['Inválido', 'st-x']
    };

    async function calcularRevision() {
        const listos = S.files.filter(listo);
        if (!listos.length) return false;
        mostrarCarga(true, 'Comparando con las listas actuales…');
        try {
            for (const f of listos) {
                const { items, omitidas } = itemsDeArchivo(f);
                f.items = items; f.omitidas = omitidas;
                f.provNombre = (S.provs.find(p => p.id === Number(f.provId)) || {}).nombre || '';
                f.filtroDetalle = f.filtroDetalle || 'cambios';
                f.busca = f.busca || '';
                f.vista = 150;
                if (!f.resultado) f.preview = await api('PrevisualizarImportacion', { json: { IdProveedor: Number(f.provId), Items: items } });
            }
            return true;
        } catch (e) {
            errorModal(e.message || 'No se pudo calcular la vista previa');
            return false;
        } finally { mostrarCarga(false); }
    }

    function chip(txt, n, cls) { return `<span class="pi-chipn ${cls}"><b>${fmtInt(n)}</b> ${txt}</span>`; }

    const sinAcentos = s => String(s ?? '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().trim();

    function pendiente(f) { return f.items && f.preview && !f.resultado && ((f.preview.Nuevos || 0) + (f.preview.Modificados || 0)) > 0; }

    function renderRevision() {
        const listos = S.files.filter(f => f.items && (f.preview || f.resultado));
        if (!listos.length) {
            $id('piRevision').innerHTML = '<div class="text-muted p-4 text-center">Nada para revisar.</div>';
            actualizarFooter();
            return;
        }
        if (!listos.some(f => f.id === S.revSel)) S.revSel = (listos.find(pendiente) || listos[0]).id;

        const tabs = listos.map(f => {
            const p = f.preview || {};
            const res = f.resultado;
            const mini = res
                ? `<span class="pi-pill pi-pill-ok"><i class="fa fa-check-circle"></i> Importado</span>`
                : `<span class="pi-rtab-n c-n">${fmtInt(p.Nuevos)} nuevos</span><span class="pi-rtab-n c-m">${fmtInt(p.Modificados)} modif.</span>`;
            return `<button type="button" class="pi-rtab ${f.id === S.revSel ? 'is-active' : ''} ${res ? 'is-done' : ''}" data-fid="${f.id}" title="${esc(f.nombre)}">
                <span class="pi-rtab-t">${iconoArchivo(f.data.Tipo, f.nombre)} <b>${esc(f.nombre)}</b></span>
                <span class="pi-rtab-p"><i class="fa fa-truck"></i> ${esc(f.provNombre)}</span>
                <span class="pi-rtab-c">${mini}</span></button>`;
        }).join('');

        const sel = listos.find(f => f.id === S.revSel);
        redibujar('piBody', $id('piRevision'), () => {
            $id('piRevision').innerHTML = `<div class="pi-rtabs">${tabs}</div>${renderPanel(sel)}`;
        });
        actualizarFooter();
    }

    function veredicto(p) {
        const ps = p.PromedioSubaPct || 0, pb = p.PromedioBajaPct || 0;
        if (!p.Subas && !p.Bajas) return '';
        if (pb > ps) return '<div class="mt-1"><i class="fa fa-arrow-down pi-t-down"></i> La baja promedio supera al aumento promedio.</div>';
        if (ps > pb) return '<div class="mt-1"><i class="fa fa-arrow-up pi-t-up"></i> El aumento promedio supera a la baja promedio.</div>';
        return '<div class="mt-1"><i class="fa fa-balance-scale"></i> Las subas y bajas se equilibran.</div>';
    }

    function renderPanel(f) {
        const p = f.preview || {};
        const res = f.resultado;
        const aImportar = (p.Nuevos || 0) + (p.Modificados || 0);
        let estado;
        if (res) estado = `<span class="pi-pill pi-pill-ok"><i class="fa fa-check-circle"></i> Importado · ${fmtInt(res.Nuevos)} nuevos, ${fmtInt(res.Actualizados)} actualizados</span>`;
        else if (!aImportar) estado = '<span class="pi-pill">Sin cambios para importar</span>';
        else estado = `<span class="pi-pill pi-pill-run">${fmtInt(aImportar)} para importar</span>`;

        const extra = [
            chip('sin cambios', p.SinCambios, 'c-i'),
            p.Duplicados ? chip('duplicados (se usa el último)', p.Duplicados, 'c-d') : '',
            p.Invalidos ? chip('inválidos (sin precio)', p.Invalidos, 'c-x') : '',
            f.omitidas ? `<span class="pi-chipn c-i" title="Filas del archivo sin precio o sin descripción">${fmtInt(f.omitidas)} filas omitidas del archivo</span>` : '',
            p.ExistentesNoIncluidos ? `<span class="pi-chipn c-i" title="Ítems del proveedor que no vienen en esta lista (no se tocan)">${fmtInt(p.ExistentesNoIncluidos)} existentes no incluidos</span>` : ''
        ].join('');

        return `<div class="pi-panel ${res ? 'is-done' : ''}" data-fid="${f.id}">
            <div class="pi-card-h">
                <div class="pi-file-ico">${iconoArchivo(f.data.Tipo, f.nombre)}</div>
                <div class="pi-card-t"><div class="pi-file-name" title="${esc(f.nombre)}">${esc(f.nombre)}</div>
                    <div class="pi-file-meta"><i class="fa fa-truck"></i> ${esc(f.provNombre)} · ${fmtInt(f.items.length)} ítems</div></div>
                <div class="pi-card-state">${estado}</div>
                <button type="button" class="btn btn-sm btn-new pi-importar-uno" ${res || !aImportar ? 'disabled' : ''}><i class="fa fa-check"></i> Importar este</button>
            </div>
            <div class="pi-resumen">
                <div class="pi-resumen-txt">
                    Se registraron <b>${fmtInt(p.Nuevos)}</b> <span class="pi-t-n">nuevos insumos</span> y <b>${fmtInt(p.Modificados)}</b> <span class="pi-t-m">modificados</span>.<br>
                    <b>${fmtInt(p.Subas)}</b> con <span class="pi-t-up">aumento de precio unitario</span> (promedio <b class="pi-t-up">+${(p.PromedioSubaPct || 0).toFixed(1)}%</b>)<br>
                    <b>${fmtInt(p.Bajas)}</b> con <span class="pi-t-down">baja de precio unitario</span> (promedio <b class="pi-t-down">-${(p.PromedioBajaPct || 0).toFixed(1)}%</b>)
                    ${veredicto(p)}
                </div>
                <div class="pi-resumen-chips">${extra}</div>
            </div>
            <div class="pi-rbar">
                <input type="search" class="form-control form-control-sm pi-rbusca" placeholder="Buscar por código o descripción…" value="${esc(f.busca || '')}" />
                <span class="pi-hint"><i class="fa fa-pencil"></i> Doble clic en Total, % Desc o Cantidad para corregir · <i class="fa fa-trash"></i> quita la fila</span>
            </div>
            <div class="pi-rtabla-wrap">${renderTablaRev(f)}</div>
        </div>`;
    }

    const FILTROS_REV = [['cambios', 'Nuevos y modificados'], ['n', 'Nuevos'], ['m', 'Modificados'], ['sube', 'Subas'], ['baja', 'Bajas'], ['i', 'Sin cambios'], ['dx', 'Duplicados / inválidos'], ['todo', 'Todos']];

    function filtroPasa(filtro, e) {
        const sube = e.E === 'm' && e.Ua != null && e.Nu > r2(e.Ua) + 0.004;
        const baja = e.E === 'm' && e.Ua != null && e.Nu < r2(e.Ua) - 0.004;
        switch (filtro) {
            case 'cambios': return e.E === 'n' || e.E === 'm';
            case 'n': case 'm': case 'i': return e.E === filtro;
            case 'sube': return sube;
            case 'baja': return baja;
            case 'dx': return e.E === 'd' || e.E === 'x';
            default: return true;
        }
    }

    function renderTablaRev(f) {
        const est = (f.preview && f.preview.Estados) || [];
        const filtro = f.filtroDetalle || 'cambios';
        const q = sinAcentos(f.busca || '');

        const conteo = {};
        FILTROS_REV.forEach(([v]) => { conteo[v] = 0; });
        const filas = [];
        for (let k = 0; k < f.items.length && k < est.length; k++) {
            const e = est[k];
            FILTROS_REV.forEach(([v]) => { if (filtroPasa(v, e)) conteo[v]++; });
            if (!filtroPasa(filtro, e)) continue;
            if (q) {
                const it = f.items[k];
                if (!(sinAcentos(it.Descripcion).includes(q) || sinAcentos(it.Codigo).includes(q))) continue;
            }
            filas.push(k);
        }

        const tope = f.vista || 150;
        const dif = (a, b) => (a != null && b != null);
        const chg = (nuevo, ant, cambio) => cambio ? `<span class="pi-chg"><b>${nuevo}</b><s>${ant}</s></span>` : nuevo;

        const rows = filas.slice(0, tope).map(k => {
            const it = f.items[k], e = est[k], [lbl, cls] = ESTADOS[e.E] || ['?', ''];
            const hay = e.Ua != null && e.E !== 'x' && e.E !== 'd';
            const ua = hay ? r2(e.Ua) : null;
            let difV = '—', difP = '—', claseD = '';
            if (hay && e.Nu > 0) {
                const dv = r2(e.Nu - ua);
                if (Math.abs(dv) >= 0.005) {
                    claseD = dv > 0 ? 'pi-up' : 'pi-down';
                    difV = (dv > 0 ? '+' : '-') + fmtMoney(Math.abs(dv));
                    difP = ua > 0 ? (dv > 0 ? '+' : '-') + Math.abs(dv / ua * 100).toFixed(1) + '%' : '—';
                } else { difV = fmtMoney(0); difP = '0.0%'; }
            }
            const cTot = hay && r2(e.Ca ?? 0) !== e.Nc, cPor = hay && r2(e.Pa ?? 0) !== e.Np, cCan = hay && r2(e.Qa ?? 1) !== e.Nq;
            const kAnt = e.Ka && sinAcentos(e.Ka) !== sinAcentos(it.Codigo) ? `<small class="pi-prevdesc">antes: ${esc(e.Ka)}</small>` : '';
            const dAnt = e.Da && sinAcentos(e.Da) !== sinAcentos(it.Descripcion) ? `<small class="pi-prevdesc" title="${esc(e.Da)}">antes: ${esc(e.Da)}</small>` : '';
            return `<tr class="pi-r-${e.E}" data-k="${k}">
                <td><span class="pi-st ${cls}">${lbl}</span></td>
                <td>${esc(it.Codigo || '')}${kAnt}</td>
                <td class="pi-td-desc" title="${esc(it.Descripcion)}">${esc(it.Descripcion)}${dAnt}</td>
                <td class="text-end">${hay ? fmtMoney(e.Ca) : '—'}</td>
                <td class="text-end pi-ed ${cTot ? 'is-chg' : ''}" data-campo="Costo" title="Doble clic para editar">${chg(fmtMoney(e.Nc || 0), hay ? fmtMoney(e.Ca) : '', cTot)}</td>
                <td class="text-end pi-ed ${cPor ? 'is-chg' : ''}" data-campo="PorcDesc" title="Doble clic para editar">${chg(Number(e.Np || 0).toFixed(2) + '%', hay ? (e.Pa ?? 0).toFixed(2) + '%' : '', cPor)}</td>
                <td class="text-end pi-ed ${cCan ? 'is-chg' : ''}" data-campo="Cantidad" title="Doble clic para editar">${chg(String(e.Nq ?? 1), hay ? String(e.Qa ?? 1) : '', cCan)}</td>
                <td class="text-end">${hay ? fmtMoney(ua) : '—'}</td>
                <td class="text-end fw-semibold">${fmtMoney(e.Nu || 0)}</td>
                <td class="text-end ${claseD}">${difV}</td>
                <td class="text-end ${claseD}">${difP}</td>
                <td class="text-center"><button type="button" class="btn btn-sm text-danger pi-del" title="Quitar este ítem de la importación"><i class="fa fa-trash"></i></button></td>
            </tr>`;
        }).join('');

        return `<div class="pi-det-bar">${FILTROS_REV.map(([v, l]) =>
            `<button type="button" class="btn btn-sm pi-fdet ${filtro === v ? 'btn-new' : 'btn-outline-secondary'}" data-f="${v}">${l} <span class="pi-fcount">${fmtInt(conteo[v])}</span></button>`).join('')}
            <span class="ms-auto text-muted small">${fmtInt(filas.length)} fila(s)${q ? ' con la búsqueda' : ''}</span></div>
            <div class="pi-scroll pi-scroll-det"><table class="pi-mini pi-mini-det pi-mini-rev"><thead><tr>
                <th>Estado</th><th>Código</th><th>Descripción</th><th class="text-end">Total anterior</th><th class="text-end">Total nuevo</th>
                <th class="text-end">% Desc</th><th class="text-end">Cant.</th><th class="text-end">Unit. anterior</th><th class="text-end">Unit. nuevo</th>
                <th class="text-end">Dif. $</th><th class="text-end">Dif. %</th><th></th></tr></thead>
            <tbody>${rows || '<tr><td colspan="12" class="text-center text-muted p-3">Nada para mostrar con este filtro.</td></tr>'}</tbody></table></div>
            ${filas.length > tope ? `<div class="text-center mt-2"><button type="button" class="btn btn-sm btn-outline-secondary pi-det-mas">Mostrar más (${fmtInt(filas.length - tope)} restantes)</button></div>` : ''}`;
    }

    function refrescarTablaRev(f) {
        const wrap = document.querySelector(`#piRevision .pi-panel[data-fid="${f.id}"] .pi-rtabla-wrap`);
        if (wrap) wrap.innerHTML = renderTablaRev(f);
    }

    /** Vuelve a comparar contra la base después de editar/quitar filas. */
    async function recalcularArchivo(f) {
        mostrarCarga(true, 'Recalculando…');
        try {
            f.preview = await api('PrevisualizarImportacion', { json: { IdProveedor: Number(f.provId), Items: f.items } });
            renderRevision();
        } catch (e) {
            errorModal(e.message || 'No se pudo recalcular');
        } finally { mostrarCarga(false); }
    }

    /** Fija los valores normalizados del servidor en el ítem para poder editar un campo y re-derivar el resto. */
    function fijarNormalizado(f, k) {
        const it = f.items[k], e = f.preview.Estados[k];
        it.Costo = e.Nc; it.Cantidad = e.Nq > 0 ? e.Nq : 1; it.PorcDesc = e.Np; it.CostoUnitario = 0;
        return it;
    }

    function editarCelda(td, f) {
        if (td.querySelector('input')) return;
        const k = Number(td.closest('tr').dataset.k), campo = td.dataset.campo;
        const e = f.preview.Estados[k];
        const actual = campo === 'Costo' ? e.Nc : campo === 'PorcDesc' ? e.Np : e.Nq;
        const original = td.innerHTML;
        td.innerHTML = `<input type="text" class="form-control form-control-sm pi-ed-in" value="${actual}" />`;
        const inp = td.querySelector('input');
        inp.focus(); inp.select();
        let hecho = false;
        const cancelar = () => { if (hecho) return; hecho = true; td.innerHTML = original; };
        const aceptar = async () => {
            if (hecho) return; hecho = true;
            let v = campo === 'PorcDesc' ? parsePct(inp.value) : parseNum(inp.value);
            if (!isFinite(v) || (campo === 'Costo' && v <= 0) || (campo === 'Cantidad' && v <= 0) || (campo === 'PorcDesc' && (v < 0 || v >= 100))) {
                advertenciaModal('Valor inválido.'); td.innerHTML = original; return;
            }
            const it = fijarNormalizado(f, k);
            it[campo] = r2(v);
            await recalcularArchivo(f);
        };
        inp.addEventListener('keydown', ev => {
            if (ev.key === 'Enter') { ev.preventDefault(); aceptar(); }
            else if (ev.key === 'Escape') { ev.preventDefault(); cancelar(); }
        });
        inp.addEventListener('blur', aceptar);
    }

    async function importarArchivo(f) {
        mostrarCarga(true, `Importando ${f.nombre}…`);
        try {
            const r = await api('ImportarMasivo', { json: { IdProveedor: Number(f.provId), Items: f.items } });
            if (!r.Valor) throw new Error(r.Mensaje || 'No se pudo importar');
            f.resultado = r;
            return true;
        } catch (e) {
            errorModal(`${f.nombre}: ${e.message}`);
            return false;
        } finally { mostrarCarga(false); }
    }

    async function importarTodo() {
        if (S.importando) return;
        const pend = S.files.filter(f => f.items && f.preview && !f.resultado && ((f.preview.Nuevos || 0) + (f.preview.Modificados || 0)) > 0);
        if (!pend.length) { irPaso(4); return; }
        const tot = pend.reduce((a, f) => a + f.preview.Nuevos + f.preview.Modificados, 0);
        const okc = await confirmarModal(`Se importarán ${fmtInt(tot)} cambios en ${pend.length} lista(s) de proveedores. ¿Continuar?`, { title: 'Importar listas', okText: 'Sí, importar' });
        if (!okc) return;
        S.importando = true;
        let fallo = false;
        for (const f of pend) { if (!(await importarArchivo(f))) { fallo = true; break; } }
        S.importando = false;
        refrescarGrilla();
        if (fallo) { renderRevision(); return; }
        irPaso(4);
    }

    /* -------------------------------- paso 4: resultado */
    function renderResultado() {
        const hechos = S.files.filter(f => f.resultado);
        const tot = hechos.reduce((a, f) => ({
            n: a.n + f.resultado.Nuevos, u: a.u + f.resultado.Actualizados, s: a.s + f.resultado.SinCambios,
            d: a.d + (f.resultado.Duplicados || 0), x: a.x + (f.resultado.Invalidos || 0)
        }), { n: 0, u: 0, s: 0, d: 0, x: 0 });
        const filas = hechos.map(f => `<tr><td>${iconoArchivo(f.data.Tipo, f.nombre)} ${esc(f.nombre)}</td><td>${esc(f.resultado.Proveedor || f.provNombre)}</td>
            <td class="text-end">${fmtInt(f.resultado.Nuevos)}</td><td class="text-end">${fmtInt(f.resultado.Actualizados)}</td><td class="text-end">${fmtInt(f.resultado.SinCambios)}</td>
            <td class="text-end">${fmtInt((f.resultado.Duplicados || 0) + (f.resultado.Invalidos || 0))}</td></tr>`).join('');
        const idsProv = [...new Set(hechos.map(f => f.resultado.IdProveedor).filter(Boolean))];
        $id('piResultado').innerHTML = `<div class="pi-result">
            <div class="pi-result-ico"><i class="fa fa-check-circle"></i></div>
            <h4 class="fw-bold">${hechos.length ? '¡Importación completada!' : 'No había cambios para importar'}</h4>
            <div class="pi-chips justify-content-center">${chip('nuevos', tot.n, 'c-n')}${chip('actualizados', tot.u, 'c-m')}${chip('sin cambios', tot.s, 'c-i')}${tot.d + tot.x ? chip('omitidos', tot.d + tot.x, 'c-d') : ''}</div>
            ${hechos.length ? `<div class="pi-scroll mt-3"><table class="pi-mini pi-mini-det"><thead><tr><th>Archivo</th><th>Proveedor</th><th class="text-end">Nuevos</th><th class="text-end">Actualizados</th><th class="text-end">Sin cambios</th><th class="text-end">Omitidos</th></tr></thead><tbody>${filas}</tbody></table></div>` : ''}
            <div class="pi-result-cta">
                <div class="pi-cta-card">
                    <div><b><i class="fa fa-link"></i> ¿Vinculamos con tus insumos?</b>
                    <div class="small text-muted">Encontramos coincidencias automáticas entre lo que importaste y tus insumos. Aceptalas de a una o todas juntas.</div></div>
                    <button type="button" class="btn btn-new" id="piCtaVincular" data-ids="${idsProv.join(',')}"><i class="fa fa-magic"></i> Ver coincidencias</button>
                </div>
                <button type="button" class="btn btn-outline-secondary" id="piCtaOtra"><i class="fa fa-plus"></i> Importar más listas</button>
            </div></div>`;
        actualizarFooter();
    }

    /* -------------------------------- navegación */
    function mostrarCarga(on, txt) {
        $id('piLoading').classList.toggle('d-none', !on);
        if (txt) $id('piLoadingTxt').textContent = txt;
    }

    function irPaso(n) {
        S.step = n;
        S.max = Math.max(S.max, n);
        for (let i = 1; i <= 4; i++) $id('piPane' + i).classList.toggle('d-none', i !== n);
        document.querySelectorAll('#piSteps .pi-step').forEach(el => {
            const s = Number(el.dataset.step);
            el.classList.toggle('is-active', s === n);
            el.classList.toggle('is-done', s !== n && s <= S.max);
            el.classList.toggle('is-locked', s > S.max);
            el.title = s === n ? '' : (s <= S.max ? 'Ir a este paso' : 'Todavía no está disponible: completá los pasos anteriores');
        });
        if (n === 2) renderCards();
        if (n === 3) renderRevision();
        if (n === 4) renderResultado();
        $id('piBody').scrollTop = 0;
        actualizarFooter();
    }

    function actualizarFooter() {
        const n = S.step;
        const btnA = $id('piBtnAtras'), btnS = $id('piBtnSiguiente'), btnT = $id('piBtnImportarTodo'), btnC = $id('piBtnCerrar'), info = $id('piFooterInfo');
        if (!btnA) return;
        btnA.classList.toggle('d-none', n === 1 || n === 4);
        btnS.classList.toggle('d-none', n >= 3);
        btnT.classList.toggle('d-none', n !== 3);
        btnC.classList.toggle('d-none', false);
        let t = '';
        if (n === 1) {
            const ok = S.files.filter(f => f.estado === 'ok').length, run = S.files.some(f => f.estado === 'cola' || f.estado === 'analizando');
            btnS.disabled = !ok || run;
            btnS.innerHTML = 'Continuar <i class="fa fa-arrow-right"></i>';
            t = S.files.length ? `${ok} de ${S.files.length} archivo(s) listos` : '';
        } else if (n === 2) {
            const ok = S.files.filter(listo).length, tot = S.files.filter(f => f.estado === 'ok').length;
            btnS.disabled = !ok;
            btnS.innerHTML = 'Revisar cambios <i class="fa fa-arrow-right"></i>';
            t = `${ok} de ${tot} listo(s)` + (tot - ok ? ` · ${tot - ok} sin proveedor o sin ítems (no se importarán)` : '');
        } else if (n === 3) {
            const pend = S.files.filter(f => f.items && f.preview && !f.resultado && ((f.preview.Nuevos || 0) + (f.preview.Modificados || 0)) > 0);
            const tot = pend.reduce((a, f) => a + f.preview.Nuevos + f.preview.Modificados, 0);
            btnT.disabled = false;
            btnT.innerHTML = pend.length ? `<i class="fa fa-check"></i> Importar todo (${fmtInt(tot)} cambios)` : '<i class="fa fa-flag-checkered"></i> Terminar';
            t = pend.length ? `${pend.length} lista(s) pendientes` : 'No quedan listas por importar';
        }
        info.textContent = t;
    }

    /* -------------------------------- eventos del importador */
    function initImportador() {
        const drop = $id('piDrop'), inp = $id('piFile');
        if (!drop) return;
        drop.addEventListener('click', () => inp.click());
        drop.addEventListener('keydown', e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); inp.click(); } });
        inp.addEventListener('change', () => { if (inp.files.length) agregarArchivos(inp.files); inp.value = ''; });
        ['dragenter', 'dragover'].forEach(ev => drop.addEventListener(ev, e => { e.preventDefault(); drop.classList.add('is-over'); }));
        ['dragleave', 'drop'].forEach(ev => drop.addEventListener(ev, e => { e.preventDefault(); drop.classList.remove('is-over'); }));
        drop.addEventListener('drop', e => {
            e.stopPropagation();
            if (e.dataTransfer && e.dataTransfer.files.length) agregarArchivos(e.dataTransfer.files);
        });
        // soltar en cualquier parte del modal
        const modal = $id('modalImpInt');
        modal.addEventListener('dragover', e => e.preventDefault());
        modal.addEventListener('drop', e => {
            e.preventDefault();
            if ((S.step === 1 || S.step === 2) && e.dataTransfer && e.dataTransfer.files.length) {
                agregarArchivos(e.dataTransfer.files);
                if (S.step === 2) renderCards();
            }
        });

        $id('piBtnMasArchivos').addEventListener('click', () => { irPaso(1); inp.click(); });
        $id('piBtnAtras').addEventListener('click', () => irPaso(Math.max(1, S.step - 1)));
        $id('piBtnSiguiente').addEventListener('click', async () => {
            if (S.step === 1) irPaso(2);
            else if (S.step === 2) { if (await calcularRevision()) irPaso(3); }
        });
        $id('piBtnImportarTodo').addEventListener('click', importarTodo);

        // barra de pasos: se puede ir y volver entre los pasos ya visitados (hasta S.max);
        // los que todavía no se desbloquearon solo se alcanzan avanzando con los botones.
        document.querySelectorAll('#piSteps .pi-step').forEach(el => {
            el.addEventListener('click', async () => {
                const n = Number(el.dataset.step);
                if (n === S.step || n > S.max) return;
                if (n === 3) {
                    // los archivos pudieron cambiar: se vuelve a comparar antes de mostrar la revisión
                    if (!S.files.some(listo)) { advertenciaModal('Para ver la revisión, al menos un archivo tiene que tener proveedor e ítems.'); return; }
                    if (await calcularRevision()) irPaso(3);
                    return;
                }
                irPaso(n);
            });
        });

        $id('piBtnProvTodos').addEventListener('click', () => {
            const v = $id('piProvTodos').value;
            if (!v) { advertenciaModal('Elegí un proveedor para aplicar a todos.'); return; }
            S.files.filter(f => f.estado === 'ok').forEach(f => { f.provId = Number(v); f.creandoProv = false; });
            renderCards();
        });
        $id('piBtnProvSug').addEventListener('click', () => {
            let n = 0;
            S.files.filter(f => f.estado === 'ok' && f.sugerido && !f.provId).forEach(f => { f.provId = f.sugerido.id; n++; });
            if (!n) infoToast('No hay sugerencias pendientes.');
            renderCards();
        });

        // lista de archivos (paso 1)
        $id('piFileList').addEventListener('click', e => {
            const del = e.target.closest('.pi-file-del');
            if (!del) return;
            const fid = Number(del.closest('.pi-file').dataset.fid);
            S.files = S.files.filter(f => f.id !== fid);
            renderListaArchivos();
        });

        // tarjetas (paso 2)
        const cards = $id('piCards');
        const fDe = el => S.files.find(f => f.id === Number(el.closest('.pi-card').dataset.fid));
        cards.addEventListener('click', e => {
            const card = e.target.closest('.pi-card'); if (!card) return;
            const f = fDe(e.target);
            if (e.target.closest('.pi-file-del')) {
                const fid = f ? f.id : Number(e.target.closest('[data-fid]').dataset.fid);
                S.files = S.files.filter(x => x.id !== fid); renderCards(); return;
            }
            if (!f) return;
            if (e.target.closest('.pi-toggle')) { f.abierto = !f.abierto; renderCards(); return; }
            const tbMas = e.target.closest('.pi-tabla-mas'), tbOm = e.target.closest('.pi-tabla-omit');
            if (tbMas || tbOm) {
                const tbl = f.tablas[Number(e.target.closest('.pi-tabla').dataset.ti)];
                if (tbMas) tbl.vista = tbMas.dataset.n === 'all' ? 1e9 : (tbl.vista || 100) + Number(tbMas.dataset.n);
                else { tbl.soloOmit = !tbl.soloOmit; tbl.vista = 100; }
                renderCards(); return;
            }
            const chip = e.target.closest('.pi-sug-chip');
            if (chip) { f.provId = Number(chip.dataset.sid); f.creandoProv = false; renderCards(); return; }
            if (e.target.closest('.pi-usar-sug')) { f.provId = f.sugerido.id; renderCards(); return; }
            if (e.target.closest('.pi-newprov-no')) { f.creandoProv = false; renderCards(); return; }
            if (e.target.closest('.pi-newprov-ok')) { crearProveedor(f, card.querySelector('.pi-newprov-in').value); return; }
        });
        cards.addEventListener('keydown', e => {
            if (e.key === 'Enter' && e.target.classList.contains('pi-newprov-in')) {
                e.preventDefault();
                crearProveedor(fDe(e.target), e.target.value);
            }
        });
        cards.addEventListener('input', e => {
            if (e.target.classList.contains('pi-newprov-in')) fDe(e.target).nombreNuevo = e.target.value;
        });
        w.jQuery(cards).on('change', e => {
            const t = e.target;
            const f = fDe(t); if (!f) return;
            if (t.classList.contains('pi-prov')) {
                if (t.value === '__nuevo') {
                    f.creandoProv = true;
                    f.nombreNuevo = f.nombreNuevo || (f.sugerido && f.sugerido.nombre) || limpiarNombreArchivo(f.nombre);
                } else f.provId = t.value ? Number(t.value) : null;
                renderCards();
                const inp2 = cards.querySelector(`.pi-card[data-fid="${f.id}"] .pi-newprov-in`);
                if (inp2) { inp2.focus(); inp2.select(); }
                return;
            }
            const tb = f.tablas[Number(t.closest('.pi-tabla')?.dataset.ti)];
            if (!tb) return;
            if (t.classList.contains('pi-inc')) { tb.incluir = t.checked; renderCards(); return; }
            if (t.classList.contains('pi-rol')) {
                const ci = Number(t.dataset.ci), val = t.value;
                // roles únicos (excepto descripcion / ignorar / categoria): quitar de la otra columna
                if (!['descripcion', 'ignorar', 'categoria'].includes(val))
                    tb.roles = tb.roles.map((r, i) => (i !== ci && r === val) ? 'ignorar' : r);
                tb.roles[ci] = val;
                renderCards(); return;
            }
            if (t.classList.contains('pi-dto-in')) {
                const n = parseNum(t.value);
                tb.descFijo = isFinite(n) && n > 0 && n < 100 ? n : null;
                renderCards();
            }
        });

        // revisión (paso 3)
        const rev = $id('piRevision');
        const fRev = el => { const n = el.closest('[data-fid]'); return n ? S.files.find(x => x.id === Number(n.dataset.fid)) : null; };
        let bt = null;
        rev.addEventListener('click', async e => {
            const tab = e.target.closest('.pi-rtab');
            if (tab) { S.revSel = Number(tab.dataset.fid); renderRevision(); return; }
            const f = fRev(e.target); if (!f) return;
            const fd = e.target.closest('.pi-fdet');
            if (fd) { f.filtroDetalle = fd.dataset.f; f.vista = 150; refrescarTablaRev(f); return; }
            if (e.target.closest('.pi-det-mas')) { f.vista = (f.vista || 150) + 300; refrescarTablaRev(f); return; }
            const del = e.target.closest('.pi-del');
            if (del) {
                if (f.resultado) return;
                const k = Number(del.closest('tr').dataset.k);
                f.items.splice(k, 1);
                f.preview.Estados.splice(k, 1);
                await recalcularArchivo(f);
                return;
            }
            if (e.target.closest('.pi-importar-uno')) {
                if (await importarArchivo(f)) {
                    exitoModal(`Importado: ${f.resultado.Nuevos} nuevos, ${f.resultado.Actualizados} actualizados`);
                    refrescarGrilla();
                    const quedan = S.files.some(pendiente);
                    if (!quedan) irPaso(4); else renderRevision();
                }
            }
        });
        rev.addEventListener('dblclick', e => {
            const td = e.target.closest('.pi-ed'); if (!td) return;
            const f = fRev(td); if (!f || f.resultado) return;
            editarCelda(td, f);
        });
        rev.addEventListener('input', e => {
            if (!e.target.classList.contains('pi-rbusca')) return;
            const f = fRev(e.target); if (!f) return;
            clearTimeout(bt);
            bt = setTimeout(() => { f.busca = e.target.value; f.vista = 150; refrescarTablaRev(f); }, 200);
        });

        // resultado (paso 4)
        $id('piResultado').addEventListener('click', e => {
            if (e.target.closest('#piCtaOtra')) { resetImport(); irPaso(1); return; }
            const b = e.target.closest('#piCtaVincular');
            if (b) {
                const ids = (b.dataset.ids || '').split(',').filter(Boolean);
                bootstrap.Modal.getInstance($id('modalImpInt')).hide();
                setTimeout(() => abrirVinculacion(ids.length === 1 ? Number(ids[0]) : -1), 350);
            }
        });

        modal.addEventListener('hidden.bs.modal', () => {
            if (S.files.some(f => f.resultado)) refrescarGrilla();
        });
    }

    async function crearProveedor(f, nombre) {
        nombre = (nombre || '').trim();
        if (nombre.length < 2) { advertenciaModal('Ingresá el nombre del proveedor.'); return; }
        try {
            const j = await api('CrearProveedorRapido', { json: { Nombre: nombre } });
            if (!j.valor) throw new Error(j.mensaje || 'No se pudo crear');
            const id = Number(j.id);
            if (!S.provs.some(p => p.id === id)) {
                S.provs.push({ id, nombre: j.nombre });
                S.provs.sort((a, b) => a.nombre.localeCompare(b.nombre, 'es'));
            }
            s2Opciones($id('piProvTodos'), optsProv('', false));
            f.provId = id; f.creandoProv = false;
            if (j.existente) infoToast(j.mensaje || 'Ya existía ese proveedor; se usó el existente.');
            else exitoModal('Proveedor creado');
            renderCards();
        } catch (e) { errorModal(e.message || 'No se pudo crear el proveedor'); }
    }

    /* ======================================================================
     *  VINCULACIÓN
     * ==================================================================== */
    // chip: filtro activo de las estadísticas → null (vista normal: con sugerencia) | 'todos' | 'con' | 'sin'
    const V = { items: [], sel: new Set(), filtrados: [], visibles: 100, stats: null, vinculadosSesion: 0, cargando: false, reqSeq: 0, chip: null };

    const elegido = r => r.manual || (r.Candidatos && r.Candidatos[r.ci]) || null;
    const scoreDe = r => { const c = elegido(r); return c ? (c.manual ? 100 : c.Score) : 0; };
    const nivelDe = s => s >= 85 ? 'alta' : s >= 65 ? 'media' : 'baja';
    const COLL = new Intl.Collator('es', { numeric: true, sensitivity: 'base' });

    /* ---- Inteligencia de revisión ----------------------------------------------------
     *  ambigua : dos insumos casi igual de parecidos y todavía nadie eligió cuál (el servidor marca r.Ambigua)
     *  repetida: el proveedor ya tiene otro ítem vinculado a ese insumo, o dos ítems del lote apuntan al mismo
     *  segura  : lo único que se acepta "en bloque": buen puntaje, sin ambigüedad y sin repetidos
     * ------------------------------------------------------------------------------- */
    function dupMap() {
        if (V.dupMap) return V.dupMap;
        const m = new Map();
        V.items.forEach(r => {
            const c = elegido(r); if (!c) return;
            const k = r.IdProveedor + '|' + c.IdInsumo;
            const g = m.get(k); if (g) g.push(r); else m.set(k, [r]);
        });
        return (V.dupMap = m);
    }
    const ambiguaPend = r => !!r.Ambigua && !r.resuelta && !r.manual;
    function textoAmbigua(r) {
        const o = r.Candidatos && r.Candidatos[1];
        return o ? `También se parece a «${o.Descripcion}» (${o.Score}%): elegí cuál es` : 'Hay otra opción casi igual de parecida: elegí cuál es';
    }
    function conflictoDe(r) {
        const c = elegido(r); if (!c) return null;
        if (c.YaVinculadoCon) return `Este proveedor ya tiene vinculado «${c.YaVinculadoCon}» a ese insumo`;
        const g = dupMap().get(r.IdProveedor + '|' + c.IdInsumo);
        if (g && g.length > 1) {
            const otro = g.find(x => x !== r);
            return `«${otro.Descripcion}» (mismo proveedor) apunta al mismo insumo`;
        }
        return null;
    }
    const paraRevisar = r => !r.sinSug && !!elegido(r) && (ambiguaPend(r) || !!conflictoDe(r));
    const segura = (r, um) => !!elegido(r) && scoreDe(r) >= um && !paraRevisar(r);
    // el umbral de "aceptar" nunca baja de 40 ni pasa de 100 (antes un "1" aceptaba todo)
    function umbral() {
        const v = Number($id('vincUmbral').value);
        return Math.min(100, Math.max(40, Number.isFinite(v) && v > 0 ? v : 85));
    }

    async function abrirVinculacion(idProveedor) {
        const el = $id('modalVinc');
        bootstrap.Modal.getOrCreateInstance(el).show();
        try { await cargarProveedores(); } catch { }
        let ini = idProveedor;
        if (ini == null) { ini = typeof getProveedorFiltro === 'function' ? getProveedorFiltro() : -1; }
        s2Opciones($id('vincProv'), '<option value="-1">Todos los proveedores</option>' +
            S.provs.map(p => `<option value="${p.id}">${esc(p.nombre)}</option>`).join(''), String(ini > 0 ? ini : -1));
        V.vinculadosSesion = 0;
        cargarSugerencias();
    }

    async function cargarSugerencias() {
        const seq = ++V.reqSeq;
        V.cargando = true;
        $id('vincLoading').classList.remove('d-none');
        $id('vincLoadingTxt').textContent = 'Buscando coincidencias… (puede tardar unos segundos con catálogos grandes)';
        $id('vincLista').innerHTML = '';
        try {
            const prov = Number($id('vincProv').value) || -1;
            const min = Number($id('vincMin').value) || 45;
            const j = await api(`SugerenciasVinculo?idProveedor=${prov}&minScore=${min}&take=2500`);
            if (seq !== V.reqSeq) return;
            V.stats = j;
            V.items = (j.Items || []).map(r => { r.ci = 0; r.manual = null; r.buscando = false; r.sinSug = false; r.resuelta = false; return r; })
                .concat((j.ItemsSinSugerencia || []).map(r => { r.ci = 0; r.manual = null; r.buscando = false; r.sinSug = true; r.resuelta = false; return r; }));
            V.dupMap = null;
            V.sel = new Set();
        } catch (e) {
            if (seq !== V.reqSeq) return;
            errorModal(e.message || 'No se pudieron calcular las sugerencias');
            V.items = []; V.stats = null;
        } finally {
            if (seq === V.reqSeq) { V.cargando = false; $id('vincLoading').classList.add('d-none'); }
        }
        if (seq === V.reqSeq) { V.visibles = 100; filtrarVinc(); }
    }

    function filtrarVinc() {
        V.dupMap = null;
        const nivel = $id('vincNivel').value, q = ($id('vincBuscar').value || '').trim().toLowerCase();
        V.filtrados = V.items.filter(r => {
            // chips: sin chip se ven solo los que tienen sugerencia; 'todos' suma los sin coincidencia
            if (V.chip === 'sin' && !r.sinSug) return false;
            if (V.chip === 'rev' && !paraRevisar(r)) return false;
            if ((V.chip === 'con' || !V.chip) && r.sinSug) return false;
            if (nivel !== 'todas' && (r.sinSug || nivelDe(scoreDe(r)) !== nivel)) return false;
            if (q && !((r.Descripcion || '').toLowerCase().includes(q) || (r.Codigo || '').toLowerCase().includes(q))) return false;
            return true;
        });
        const ord = ($id('vincOrden') || {}).value;
        if (ord === 'prov') V.filtrados.sort((a, b) => COLL.compare(a.Proveedor || '', b.Proveedor || '') || (scoreDe(b) - scoreDe(a)));
        else if (ord === 'desc') V.filtrados.sort((a, b) => COLL.compare(a.Descripcion || '', b.Descripcion || ''));
        else V.filtrados.sort((a, b) => (Number(a.sinSug) - Number(b.sinSug)) || (scoreDe(b) - scoreDe(a)));
        renderVinc();
    }

    function badgeScore(r) {
        const c = elegido(r);
        if (!c) return '';
        if (c.manual) return '<span class="pi-badge b-manual" title="Elegido manualmente">manual</span>';
        return `<span class="pi-badge b-${nivelDe(c.Score)}" title="${esc(c.Motivo || '')}">${c.Score}%</span>`;
    }

    function rowHtml(r) {
        const c = elegido(r);
        const cands = r.Candidatos || [];
        let opts = '';
        if (r.manual) opts += `<option value="m" selected>Manual · ${esc(r.manual.Descripcion)}</option>`;
        opts += cands.map((x, i) => `<option value="${i}"${(!r.manual && i === r.ci) ? ' selected' : ''}>${x.Score}% · ${esc(x.Descripcion)}${x.Sku ? ' (' + esc(x.Sku) + ')' : ''}</option>`).join('');
        const why = c && !c.manual ? (c.Origen === 'alias' ? `<i class="fa fa-lightbulb-o"></i> ${esc(c.Motivo)}` : esc(c.Motivo)) : '';
        const amb = !r.sinSug && c && ambiguaPend(r);
        const con = !r.sinSug && c ? conflictoDe(r) : null;
        const flags = (amb ? `<div class="pi-vflag pi-vflag-amb"><i class="fa fa-question-circle"></i> ${esc(textoAmbigua(r))}</div>` : '')
            + (con ? `<div class="pi-vflag pi-vflag-con"><i class="fa fa-exclamation-triangle"></i> ${esc(con)}</div>` : '');
        return `<div class="pi-vrow ${V.sel.has(r.IdLista) ? 'is-sel' : ''}${flags ? ' is-rev' : ''}" data-id="${r.IdLista}">
            <label class="pi-vchk"><input type="checkbox" class="vchk" ${V.sel.has(r.IdLista) ? 'checked' : ''} ${c ? '' : 'disabled'} /></label>
            <div class="pi-vleft">
                <div class="pi-vprov"><i class="fa fa-truck"></i> ${esc(r.Proveedor)}${r.Codigo ? ' · <span class="pi-vcod">' + esc(r.Codigo) + '</span>' : ''}</div>
                <div class="pi-vdesc" title="${esc(r.Descripcion)}">${esc(r.Descripcion)}</div>
                <div class="pi-vprice">${fmtMoney(r.CostoUnitario)} <small>unit.</small></div>
            </div>
            <div class="pi-varrow"><i class="fa fa-long-arrow-right"></i></div>
            <div class="pi-vright">
                ${c ? `<div class="pi-vsel">${badgeScore(r)} <b>${esc(c.Descripcion)}</b>${c.Sku ? ' <small class="text-muted">' + esc(c.Sku) + '</small>' : ''}</div>
                    <div class="pi-vwhy">${why}</div>
                    ${flags}
                    ${(cands.length > 1 || r.manual) ? `<select class="form-select form-select-sm vcand" data-s2-skip>${opts}</select>` : ''}`
                : '<div class="text-muted">Sin sugerencia</div>'}
                <div class="pi-vsearch ${r.buscando ? '' : 'd-none'}">
                    <input type="search" class="form-control form-control-sm vq" placeholder="Buscar insumo por nombre o SKU…" />
                    <div class="vres"></div>
                </div>
            </div>
            <div class="pi-vbtn">
                <button type="button" class="btn btn-new btn-sm vlink" ${c ? '' : 'disabled'} title="Vincular con el insumo elegido"><i class="fa fa-link"></i> Vincular</button>
                <button type="button" class="btn btn-outline-secondary btn-sm vbuscar" title="Buscar otro insumo"><i class="fa fa-search"></i></button>
                <button type="button" class="btn btn-outline-secondary btn-sm vskip" title="Ocultar (no vincular ahora)"><i class="fa fa-eye-slash"></i></button>
            </div>
        </div>`;
    }

    function renderVinc() {
        const body = $id('vincBody'), top = body.scrollTop;
        const lista = V.filtrados.slice(0, V.visibles);
        $id('vincLista').innerHTML = lista.length ? lista.map(rowHtml).join('') :
            `<div class="pi-vempty"><i class="fa fa-smile-o"></i><div>${V.cargando ? '' : ((V.stats && V.stats.TotalSinVincular === 0) ? '¡Todo vinculado! No quedan ítems sin vincular.'
            : (!V.items.length && V.vinculadosSesion) ? '¡Listo! Vinculaste todas las sugerencias disponibles.'
            : 'No hay coincidencias para mostrar con estos filtros.')}</div></div>`;
        $id('vincMasWrap').classList.toggle('d-none', V.filtrados.length <= V.visibles);
        $id('vincMas').textContent = `Mostrar más (${fmtInt(V.filtrados.length - V.visibles)} restantes)`;
        body.scrollTop = top;
        actualizarVincUI();
    }

    function actualizarVincUI() {
        const s = V.stats;
        const nSin = V.items.filter(r => r.sinSug).length;
        const pendientes = V.items.length - nSin;
        V.dupMap = null;
        const nRev = V.items.filter(paraRevisar).length;
        const chipF = (k, cls, n, txt, tip) =>
            `<button type="button" class="pi-chipn pi-chipf ${cls}${V.chip === k ? ' is-on' : ''}" data-chip="${k}" aria-pressed="${V.chip === k}" title="${V.chip === k ? 'Quitar filtro' : tip}"><b>${fmtInt(n)}</b> ${txt}</button>`;
        $id('vincStats').innerHTML = s ? [
            chipF('todos', 'c-m', Math.max(0, s.TotalSinVincular - V.vinculadosSesion), 'sin vincular', 'Ver todos los ítems sin vincular (con y sin sugerencia)'),
            chipF('con', 'c-n', pendientes, 'con sugerencia', 'Ver solo los que tienen sugerencia'),
            (nRev > 0 || V.chip === 'rev') ? chipF('rev', 'c-d', nRev, 'para revisar', 'Ver solo las dudosas: hay otra opción casi igual o el insumo ya está vinculado a otro ítem del proveedor') : '',
            (nSin > 0 || V.chip === 'sin') ? chipF('sin', 'c-i', nSin, 'sin coincidencia', 'Ver solo los que no tienen coincidencia automática (podés buscar el insumo a mano)') : '',
            V.vinculadosSesion ? `<span class="pi-chipn c-ok"><i class="fa fa-check"></i> <b>${fmtInt(V.vinculadosSesion)}</b> vinculados ahora</span>` : '',
            s.NoMostradas ? `<span class="pi-chipn c-d" title="Vinculá estos y recargá para ver el resto"><b>${fmtInt(s.NoMostradas)}</b> más sin mostrar <button type="button" class="btn btn-link btn-sm p-0 ms-1" id="vincRecargar">recargar</button></span>` : '',
            `<span class="text-muted small ms-auto">Catálogo: ${fmtInt(s.InsumosCatalogo)} insumos</span>`
        ].join('') : '';

        const n = [...V.sel].filter(id => V.items.some(r => r.IdLista === id)).length;
        $id('vincSelN').textContent = n;
        $id('vincBtnSel').disabled = n === 0;
        const um = umbral();
        const nAuto = V.filtrados.filter(r => segura(r, um)).length;
        const nFuera = V.filtrados.filter(r => elegido(r) && scoreDe(r) >= um && paraRevisar(r)).length;
        $id('vincAutoN').textContent = nAuto;
        const bAuto = $id('vincBtnAuto');
        bAuto.title = nFuera ? `${fmtInt(nFuera)} con ese puntaje quedan afuera por ser dudosas (ver «para revisar»)` : 'Vincula las sugerencias seguras de esta vista';
        $id('vincFooterInfo').textContent = V.filtrados.length ? `Mostrando ${Math.min(V.visibles, V.filtrados.length)} de ${fmtInt(V.filtrados.length)}` : '';
    }

    function reemplazarFila(r) {
        V.dupMap = null;
        const el = document.querySelector(`#vincLista .pi-vrow[data-id="${r.IdLista}"]`);
        if (!el) return;
        const tmp = document.createElement('div');
        tmp.innerHTML = rowHtml(r);
        el.replaceWith(tmp.firstElementChild);
        actualizarVincUI();
    }

    async function vincularFilas(rows) {
        rows = rows.filter(r => elegido(r));
        if (!rows.length) return 0;
        const body = $id('vincBody');
        $id('vincLoading').classList.remove('d-none');
        let hechos = 0;
        try {
            const CH = 400;
            for (let i = 0; i < rows.length; i += CH) {
                const parte = rows.slice(i, i + CH);
                $id('vincLoadingTxt').textContent = `Vinculando… ${Math.min(i + CH, rows.length)} / ${rows.length}`;
                const j = await api('VincularLote', { json: { Items: parte.map(r => ({ IdLista: r.IdLista, IdInsumo: elegido(r).IdInsumo })) } });
                if (!j.valor) throw new Error(j.mensaje || 'No se pudo vincular');
                const ids = new Set(parte.map(r => r.IdLista));
                V.items = V.items.filter(r => !ids.has(r.IdLista));
                ids.forEach(id => V.sel.delete(id));
                hechos += parte.length;
                V.vinculadosSesion += parte.length;
            }
        } catch (e) {
            errorModal(e.message || 'Error al vincular');
        } finally {
            $id('vincLoading').classList.add('d-none');
        }
        const top = body.scrollTop;
        filtrarVinc();
        body.scrollTop = top;
        if (hechos) refrescarKpiVinculos();
        return hechos;
    }

    function initVinculacion() {
        const lista = $id('vincLista');
        if (!lista) return;
        const rDe = el => V.items.find(r => r.IdLista === Number(el.closest('.pi-vrow').dataset.id));
        let timer = null;

        w.jQuery($id('vincProv')).on('change', cargarSugerencias);
        $id('vincNivel').addEventListener('change', () => { V.visibles = 100; filtrarVinc(); });
        $id('vincBuscar').addEventListener('input', () => { clearTimeout(timer); timer = setTimeout(() => { V.visibles = 100; filtrarVinc(); }, 200); });
        $id('vincMin').addEventListener('input', () => { $id('vincMinLbl').textContent = $id('vincMin').value; });
        $id('vincMin').addEventListener('change', cargarSugerencias);
        $id('vincUmbral').addEventListener('input', actualizarVincUI);
        $id('vincUmbral').addEventListener('change', () => { $id('vincUmbral').value = umbral(); actualizarVincUI(); });
        $id('vincOrden').addEventListener('change', () => { V.visibles = 100; filtrarVinc(); });
        $id('vincMas').addEventListener('click', () => { V.visibles += 150; renderVinc(); });
        $id('vincStats').addEventListener('click', e => {
            if (e.target.id === 'vincRecargar') { cargarSugerencias(); return; }
            // chips de estadísticas: un clic filtra; otro clic sobre el mismo quita el filtro
            const b = e.target.closest('.pi-chipf');
            if (!b) return;
            V.chip = (V.chip === b.dataset.chip) ? null : b.dataset.chip;
            V.visibles = 100;
            $id('vincSelTodo').checked = false;
            filtrarVinc();
        });

        $id('vincSelTodo').addEventListener('change', e => {
            if (e.target.checked) V.filtrados.forEach(r => { if (elegido(r)) V.sel.add(r.IdLista); });
            else V.filtrados.forEach(r => V.sel.delete(r.IdLista));
            renderVinc();
        });

        $id('vincBtnSel').addEventListener('click', async () => {
            const rows = V.items.filter(r => V.sel.has(r.IdLista));
            const n = await vincularFilas(rows);
            if (n) exitoModal(`${n} ítem(s) vinculados`);
            $id('vincSelTodo').checked = false;
        });

        $id('vincBtnAuto').addEventListener('click', async () => {
            const um = umbral();
            $id('vincUmbral').value = um;
            const rows = V.filtrados.filter(r => segura(r, um));
            const fuera = V.filtrados.filter(r => elegido(r) && scoreDe(r) >= um && paraRevisar(r)).length;
            if (!rows.length) { advertenciaModal(fuera ? `Las ${fmtInt(fuera)} sugerencias con ${um}% o más son dudosas: revisalas una por una (filtro «para revisar»).` : `No hay sugerencias con ${um}% o más en esta vista.`); return; }
            const ok = await confirmarModal(`Se vincularán ${fmtInt(rows.length)} ítem(s) con su mejor sugerencia (coincidencia ≥ ${um}%).`
                + (fuera ? ` Quedan afuera ${fmtInt(fuera)} dudosa(s) para que las revises vos.` : '') + ' ¿Continuar?', { title: 'Aceptar sugerencias seguras', okText: 'Sí, vincular' });
            if (!ok) return;
            const n = await vincularFilas(rows);
            if (n) exitoModal(`${n} ítem(s) vinculados automáticamente`);
        });

        lista.addEventListener('change', e => {
            const row = e.target.closest('.pi-vrow'); if (!row) return;
            const r = rDe(e.target);
            if (e.target.classList.contains('vchk')) {
                if (e.target.checked) V.sel.add(r.IdLista); else V.sel.delete(r.IdLista);
                row.classList.toggle('is-sel', e.target.checked);
                actualizarVincUI();
            } else if (e.target.classList.contains('vcand')) {
                if (e.target.value === 'm') return;
                r.manual = null; r.ci = Number(e.target.value); r.resuelta = true;
                reemplazarFila(r);
            }
        });

        lista.addEventListener('click', async e => {
            const row = e.target.closest('.pi-vrow'); if (!row) return;
            const r = rDe(e.target);
            if (e.target.closest('.vlink')) {
                const n = await vincularFilas([r]);
                if (n) infoToast('Vinculado');
            } else if (e.target.closest('.vskip')) {
                V.items = V.items.filter(x => x !== r); V.sel.delete(r.IdLista);
                const top = $id('vincBody').scrollTop; filtrarVinc(); $id('vincBody').scrollTop = top;
            } else if (e.target.closest('.vbuscar')) {
                r.buscando = !r.buscando;
                reemplazarFila(r);
                if (r.buscando) { const q = document.querySelector(`#vincLista .pi-vrow[data-id="${r.IdLista}"] .vq`); if (q) q.focus(); }
            } else if (e.target.closest('.vopt')) {
                const o = e.target.closest('.vopt');
                r.manual = { manual: true, IdInsumo: Number(o.dataset.iid), Descripcion: o.dataset.desc, Sku: o.dataset.sku, Score: 100, Motivo: '' };
                r.resuelta = true;
                r.buscando = false;
                reemplazarFila(r);
            }
        });

        let qt = null;
        lista.addEventListener('input', e => {
            if (!e.target.classList.contains('vq')) return;
            const box = e.target.closest('.pi-vsearch').querySelector('.vres');
            const q = e.target.value.trim();
            clearTimeout(qt);
            if (q.length < 2) { box.innerHTML = ''; return; }
            qt = setTimeout(async () => {
                box.innerHTML = '<div class="p-2 small text-muted">Buscando…</div>';
                try {
                    const res = await api('BuscarInsumos?take=20&q=' + encodeURIComponent(q));
                    box.innerHTML = res.length ? res.map(x => `<div class="vopt" data-iid="${x.id}" data-desc="${esc(x.descripcion)}" data-sku="${esc(x.sku || '')}">
                        <b>${esc(x.descripcion)}</b> <small class="text-muted">${esc(x.sku || '')}</small></div>`).join('')
                        : '<div class="p-2 small text-muted">Sin resultados</div>';
                } catch { box.innerHTML = '<div class="p-2 small text-danger">Error al buscar</div>'; }
            }, 250);
        });

        $id('modalVinc').addEventListener('hidden.bs.modal', () => {
            if (V.vinculadosSesion) refrescarGrilla();
            V.items = []; V.filtrados = []; V.chip = null;
        });
    }

    /* ------------------------------------------------------------ KPI + grilla */
    async function refrescarKpiVinculos() {
        const el = $id('kpiSinVincular');
        if (!el) return;
        try {
            const prov = (typeof getProveedorFiltro === 'function') ? getProveedorFiltro() : -1;
            const j = await api('ResumenVinculos?idProveedor=' + (prov > 0 ? prov : -1));
            el.textContent = fmtInt(j.sinVincular);
            el.closest('.cc-stat')?.classList.toggle('is-alert', j.sinVincular > 0);
        } catch { }
    }

    function refrescarGrilla() {
        try { if (typeof aplicarFiltros === 'function') aplicarFiltros(); } catch { }
        refrescarKpiVinculos();
    }

    /* ------------------------------------------------------------ arranque */
    w.abrirImportadorInteligente = abrirImportador;
    w.abrirVinculacionInsumos = abrirVinculacion;
    w.PIImp = { refrescarKpiVinculos };

    function boot() {
        initImportador();
        initVinculacion();
        protegerScroll('modalImpInt', 'piBody');
        protegerScroll('modalVinc', 'vincBody');
        refrescarKpiVinculos();
        const sel = $id('ProveedorFiltro');
        if (sel && w.jQuery) w.jQuery(sel).on('change', () => setTimeout(refrescarKpiVinculos, 50));
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', boot);
    else boot();
})(window);
