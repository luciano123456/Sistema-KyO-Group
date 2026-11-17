(function (w) {
    'use strict';
    const key = 'kyo.ventas.filtros';
    const esc = value => String(value ?? '').replace(/[&<>"']/g, c => ({
        '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    }[c]));
    const money = value => Number(value || 0).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' });
    const date = value => {
        if (!value) return '—';
        const d = new Date(value);
        return Number.isNaN(d.getTime()) ? '—' : d.toLocaleDateString('es-AR');
    };
    const headers = json => {
        const result = { Authorization: 'Bearer ' + (w.token || localStorage.getItem('JwtToken') || '') };
        if (json) result['Content-Type'] = 'application/json';
        return result;
    };
    const NOT_INSTALLED = 'El módulo de ventas todavía no está instalado. Avisale al administrador del sistema.';
    function friendlyError(status, data) {
        const msg = data?.mensaje || data?.Mensaje || '';
        if (status === 401) return 'Tu sesión venció. Volvé a iniciar sesión.';
        if (status === 404) return NOT_INSTALLED;
        if (status === 409) return msg || 'Estos datos ya estaban cargados.';
        if (status >= 500) {
            if (/Invalid object name|no existe|does not exist|SqlException/i.test(msg)) return NOT_INSTALLED;
            const base = msg || 'Hubo un problema en el servidor. Probá de nuevo en unos minutos.';
            return data?.Detalle ? `${base} (Detalle técnico: ${data.Detalle})` : base;
        }
        return msg || `No se pudo completar la acción (código ${status}).`;
    }
    const GET_TIMEOUT_MS = 90000;
    async function get(url, options) {
        const { timeout, ...rest } = options || {};
        const isRead = !rest.method || String(rest.method).toUpperCase() === 'GET';
        const limit = timeout ?? (isRead ? GET_TIMEOUT_MS : 0);
        const ctrl = limit > 0 && !rest.signal && w.AbortController ? new AbortController() : null;
        const timer = ctrl ? setTimeout(() => ctrl.abort(), limit) : null;
        let response;
        try {
            response = await fetch(url, {
                ...rest,
                ...(ctrl ? { signal: ctrl.signal } : {}),
                headers: { ...headers(!!rest.body), ...(rest.headers || {}) }
            });
        } catch (e) {
            const err = new Error(e?.name === 'AbortError'
                ? 'El servidor tardó demasiado en responder. Probá con menos días o volvé a intentar.'
                : 'No se pudo conectar con el servidor. Revisá la conexión a internet y probá de nuevo.');
            err.status = 0;
            err.network = true;
            throw err;
        } finally {
            if (timer) clearTimeout(timer);
        }
        const data = await response.json().catch(() => ({}));
        if (!response.ok) {
            const err = new Error(friendlyError(response.status, data));
            err.status = response.status;
            err.data = data;
            throw err;
        }
        return data;
    }
    function filters() {
        try { return JSON.parse(localStorage.getItem(key)) || {}; } catch { return {}; }
    }
    function saveFilters(value) { localStorage.setItem(key, JSON.stringify(value)); }
    function query(values) {
        const search = new URLSearchParams();
        Object.entries(values || {}).forEach(([k, v]) => {
            if (v !== '' && v != null) search.set(k, v);
        });
        return search.toString();
    }
    /** Select2 se arma al cargar la página, con el select vacío y el texto «Seleccionar»; hay que rehacerlo con las opciones nuevas. */
    function refreshSelect2(select, extraOpts) {
        const $ = w.jQuery;
        if (!$ || !$(select).data('select2')) return;
        $(select).select2('destroy');
        if (w.KyoSelect2?.init) w.KyoSelect2.init(select, extraOpts);
    }
    /** Locales asignados al usuario (cada uno con su unidad de negocio en IdCombo / NombreCombo). */
    async function localesAsignados() {
        try {
            const response = await get('/Locales/Asignados');
            return Array.isArray(response) ? response : (response?.data || []);
        } catch { return []; }
    }
    /**
     * Llena un filtro de local con «Todos los locales» (valor "0" = todos los asignados) y los locales del usuario.
     * El valor "" no sirve: Select2 lo toma como placeholder y lo esconde de la lista.
     * Si `selected` no es uno de los locales asignados, queda «Todos los locales».
     */
    async function locales(select, selected) {
        if (!select) return [];
        const list = await localesAsignados();
        select.innerHTML = '<option value="0">Todos los locales</option>' + list.map(x =>
            `<option value="${Number(x.Id)}">${esc(x.Nombre)}</option>`).join('');
        const wanted = String(selected ?? '');
        select.value = list.some(x => String(x.Id) === wanted) ? wanted : '0';
        refreshSelect2(select, { allowClear: false });
        if (w.jQuery && w.jQuery(select).data('select2')) w.jQuery(select).trigger('change.select2');
        return list;
    }
    /** Id de local para mandar al servidor: 0 / vacío = todos los asignados. */
    function localId(select) {
        const id = Number(select?.value || 0);
        return id > 0 ? id : '';
    }
    /** Estado de error con botón «Reintentar». */
    function errorState(host, err, retry, fallback) {
        if (!host) return;
        state(host, 'error', err?.message || fallback || 'No se pudo cargar la información.');
        if (typeof retry !== 'function') return;
        const box = host.querySelector('.vx-state');
        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'btn btn-sm btn-outline-secondary vx-state-retry';
        button.innerHTML = '<i class="fa fa-refresh" aria-hidden="true"></i> Reintentar';
        button.addEventListener('click', () => retry());
        box?.appendChild(button);
    }
    /** Fecha local en formato yyyy-MM-dd (toISOString usa UTC y de noche da el día siguiente). */
    function isoDate(d) {
        const x = d instanceof Date ? d : new Date(d);
        const p = n => String(n).padStart(2, '0');
        return `${x.getFullYear()}-${p(x.getMonth() + 1)}-${p(x.getDate())}`;
    }
    function state(host, type, text, hint) {
        if (!host) return;
        const icon = type === 'loading' ? 'fa-spinner fa-spin'
            : type === 'error' ? 'fa-exclamation-triangle'
            : type === 'empty' ? 'fa-inbox'
            : 'fa-info-circle';
        host.hidden = false;
        host.innerHTML = `<div class="vx-state vx-state--${esc(type)}">
            <i class="fa ${icon}" aria-hidden="true"></i>
            <span>${esc(text)}</span>
            ${hint ? `<div class="vx-state-hint">${esc(hint)}</div>` : ''}
        </div>`;
    }
    function pager(host, page, size, total, load) {
        if (!host) return;
        const pages = Math.max(1, Math.ceil((total || 0) / size));
        host.innerHTML = `<button class="btn btn-sm btn-outline-secondary" ${page <= 1 ? 'disabled' : ''} data-page="${page - 1}">Anterior</button>
            <span>Página ${page} de ${pages} · ${Number(total || 0).toLocaleString('es-AR')} resultados</span>
            <button class="btn btn-sm btn-outline-secondary" ${page >= pages ? 'disabled' : ''} data-page="${page + 1}">Siguiente</button>`;
        host.onclick = e => {
            const button = e.target.closest('[data-page]');
            if (button && !button.disabled) load(Number(button.dataset.page));
        };
    }
    function isSchemaError(err) {
        const text = String(err?.message || '');
        return err?.status === 404 || text === NOT_INSTALLED || /Invalid object name|no existen/i.test(text);
    }

    /* ---- Textos para personas: estados, avisos y su importancia ---- */
    const LABELS = {
        abierta: 'Pendiente', resuelta: 'Revisado',
        revisar: 'Para revisar', clasificado: 'Con motivo',
        conciliado: 'Coincide', tolerancia: 'Diferencia chica (hasta $ 100)', diferenciamaterial: 'Diferencia importante',
        faltadetalle: 'Sin tickets para comparar', faltaconsolidado: 'Sin resumen para comparar', faltaz: 'Falta el cierre Z',
        fuentedetalle: 'Ventas por ticket', fuenteconsolidada: 'Resumen diario', derivadoconsulta: 'Calculado',
        confirmada: 'Cargada', activa: 'Válida', anulada: 'Anulada', notacredito: 'Nota de crédito',
        error: 'Error', warning: 'Revisar', info: 'Informativo'
    };
    const BADGE_OK = /^(conciliado|resuelta|clasificado|activa|confirmada)$/;
    const BADGE_BAD = /^(diferenciamaterial|error|anulada)$/;
    const BADGE_INFO = /^(info|fuentedetalle|fuenteconsolidada|derivadoconsulta|notacredito)$/;
    const labelKey = value => String(value ?? '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/[^a-z0-9]/gi, '').toLowerCase();
    const label = value => LABELS[labelKey(value)] || String(value ?? '') || '—';
    function badge(value) {
        const key = labelKey(value);
        const css = BADGE_OK.test(key) ? 'ok' : BADGE_BAD.test(key) ? 'bad' : BADGE_INFO.test(key) ? 'info' : 'warn';
        return `<span class="vx-badge vx-badge--${css}">${esc(label(value || 'Pendiente'))}</span>`;
    }

    const LEVELS = {
        error: { label: 'Error', css: 'bad', icon: 'fa-times-circle', order: 0 },
        review: { label: 'Revisar', css: 'warn', icon: 'fa-exclamation-circle', order: 1 },
        info: { label: 'Informativo', css: 'info', icon: 'fa-info-circle', order: 2 }
    };
    const count = (n, one, many) => `${Number(n).toLocaleString('es-AR')} ${n === 1 ? one : many}`;
    const toNumber = text => {
        let s = String(text || '').trim();
        if (s.includes(',')) s = s.replace(/\./g, '').replace(',', '.');
        const n = Number(s);
        return Number.isFinite(n) ? n : 0;
    };
    const NUM = '(-?[\\d.,]+)';
    function mismatch(where, field, declared, calcText, calculated, isCount) {
        const f = v => isCount ? Number(v).toLocaleString('es-AR') : money(v);
        return `${where}: ${field} dice ${f(declared)}, pero ${calcText} da ${f(calculated)} (diferencia de ${f(Math.abs(declared - calculated))}). Revisá esa fila.`;
    }
    function summaryCheck(field, calcText, isCount) {
        return {
            level: 'review',
            title: n => `${count(n, 'día', 'días')} donde ${field} no coincide con ${calcText}`,
            hint: 'Puede ser un error de carga en el resumen diario. Revisá esas filas en el Excel.',
            legacy: (d, row) => {
                const m = d.match(new RegExp(`declarado ${NUM}, calculado ${NUM}`, 'i'));
                return m && mismatch(`Hoja HISTORICO, fila ${row}`, field, toNumber(m[1]), calcText, toNumber(m[2]), isCount);
            }
        };
    }
    const ISSUES = {
        MEDIOS_CONCATENADOS: {
            level: 'info',
            title: n => `${count(n, 'venta pagada', 'ventas pagadas')} con varios medios a la vez (por ejemplo, efectivo + tarjeta)`,
            hint: 'Informativo, no requiere acción. Se guardaron tal cual vienen en el Excel.',
            legacy: (d, row) => /concatenad/i.test(d) &&
                `Fila ${row}: el pago combina varios medios (por ejemplo, efectivo + tarjeta) en una sola celda. Se guardó tal cual; no hace falta hacer nada.`
        },
        TOTAL_DESCUENTO_IMPORTE: {
            level: 'review',
            title: n => `${count(n, 'venta', 'ventas')} donde el total menos el descuento no coincide con lo cobrado`,
            hint: 'Suele ser un redondeo o un recargo. Si está bien, marcalo como revisado.',
            legacy: (d, row) => {
                const m = d.match(new RegExp(`\\(${NUM}\\) difiere de Importe \\(${NUM}\\)`, 'i'));
                if (!m) return null;
                const a = toNumber(m[1]), b = toNumber(m[2]);
                return `Fila ${row}: el total menos el descuento da ${money(a)}, pero lo cobrado fue ${money(b)} (diferencia de ${money(Math.abs(a - b))}). Revisá si es un redondeo.`;
            }
        },
        FECHA_INVALIDA: {
            level: 'error',
            title: n => `${count(n, 'fila', 'filas')} sin una fecha válida`,
            hint: 'Estas filas no se cargaron. Corregí la fecha en el Excel y volvé a cargarlo.',
            legacy: (d, row) => /fecha inv/i.test(d) && `Fila ${row}: la fecha está vacía o no se entiende. Esta fila no se cargó; corregila en el Excel.`
        },
        NUMERO_INVALIDO: {
            level: 'error',
            title: n => `${count(n, 'fila', 'filas')} con importes que no son números`,
            hint: 'Revisá en el Excel las columnas Total, Descuento e Importe de esas filas.',
            legacy: (d, row) => /no es num/i.test(d) && `Fila ${row}: el total, el descuento o el importe cobrado no es un número. Revisá esa fila en el Excel.`
        },
        VENTA_NETA: summaryCheck('la venta neta', 'la venta bruta menos las notas de crédito'),
        FUERA_SALON: summaryCheck('la venta fuera del salón', 'la suma de día + noche'),
        VENTA_SALON: summaryCheck('la venta en el salón', 'la suma de día + noche'),
        PEDIDOS: summaryCheck('el total de pedidos', 'retiro + domicilio + PedidosYa', true),
        CIERRE_Z: summaryCheck('el cierre Z neto', 'el cierre Z bruto menos las notas de crédito'),
        AJUSTE_DIFERENCIA: {
            level: 'review',
            title: n => `${count(n, 'diferencia de cobro', 'diferencias de cobro')} donde la cuenta no da`,
            hint: 'En la hoja CONTROL $1, el precio original menos lo cobrado no coincide con la diferencia anotada.',
            legacy: (d, row) => /ValorOriginal/i.test(d) &&
                `Hoja CONTROL $1, fila ${row}: el precio original menos lo cobrado no coincide con la diferencia anotada. Revisá esa fila.`
        },
        BASE_SOLAPADA: {
            level: 'info',
            title: () => 'La hoja BASE repite días que ya están en HISTORICO',
            hint: 'Informativo, no requiere acción. Esos días no se sumaron dos veces.',
            legacy: d => {
                const m = d.match(/BASE contiene (\d+) filas/i);
                return m && `La hoja BASE repite ${count(Number(m[1]), 'día que ya está', 'días que ya están')} en HISTORICO. No se sumaron dos veces; no hace falta hacer nada.`;
            }
        }
    };
    function levelOf(issue) {
        const known = ISSUES[issue?.Codigo]?.level;
        if (known) return known;
        const s = String(issue?.Severidad || '');
        return /error|alta/i.test(s) ? 'error' : /info|baja/i.test(s) ? 'info' : 'review';
    }
    function issueText(issue) {
        const d = String(issue?.Descripcion || '');
        const row = (d.match(/fila\s+(\d+)/i) || [])[1] || '?';
        return ISSUES[issue?.Codigo]?.legacy?.(d, row) || d || 'Aviso sin detalle.';
    }
    /** Número de fila del Excel que menciona el aviso (y la hoja, si es un resumen diario). */
    function issueRef(issue) {
        const d = String(issue?.Descripcion || '');
        const m = d.match(/fila\s+(\d+)/i);
        if (!m) return null;
        const sheet = /hoja\s+control/i.test(d) ? 'c' : /hoja\s+historico/i.test(d) ? 'h' : 't';
        return { sheet, row: Number(m[1]), key: `${sheet}:${m[1]}` };
    }
    function issueGroups(list) {
        const map = new Map();
        (list || []).forEach(issue => {
            const key = issue?.Codigo || issue?.Descripcion || '';
            if (!map.has(key)) map.set(key, { key, level: levelOf(issue), def: ISSUES[issue?.Codigo], items: [] });
            map.get(key).items.push(issue);
        });
        return [...map.values()].map(g => ({
            ...g,
            title: g.def ? g.def.title(g.items.length) : (g.items.length === 1 ? issueText(g.items[0]) : `${count(g.items.length, 'aviso', 'avisos')}: ${issueText(g.items[0])}`),
            hint: g.def?.hint || ''
        })).sort((a, b) => LEVELS[a.level].order - LEVELS[b.level].order || b.items.length - a.items.length);
    }
    function issueSummary(list) {
        const totals = { error: 0, review: 0, info: 0 };
        (list || []).forEach(x => { totals[levelOf(x)]++; });
        const parts = [];
        if (totals.error) parts.push(count(totals.error, 'error', 'errores'));
        if (totals.review) parts.push(count(totals.review, 'cosa para revisar', 'cosas para revisar'));
        if (totals.info) parts.push(count(totals.info, 'aviso informativo', 'avisos informativos'));
        return { totals, text: parts.length ? parts.join(', ').replace(/, ([^,]*)$/, ' y $1') : '' };
    }
    /** opts.itemAction(issue) y opts.groupAction(group) devuelven HTML opcional para botones. */
    function issuesHtml(list, opts) {
        const max = opts?.maxItems || 100;
        return issueGroups(list).map(g => {
            const lvl = LEVELS[g.level];
            const shown = g.items.slice(0, max);
            const rest = g.items.length - shown.length;
            return `<details class="vx-issue vx-issue--${lvl.css}"${opts?.open ? ' open' : ''}>
                <summary>
                    <span class="vx-badge vx-badge--${lvl.css}"><i class="fa ${lvl.icon}" aria-hidden="true"></i> ${lvl.label}</span>
                    <span class="vx-issue-title">${esc(g.title)}</span>
                    <span class="vx-issue-count" title="Casos de este tipo">${g.items.length.toLocaleString('es-AR')}</span>
                    <span class="vx-issue-more">Ver detalle</span>
                </summary>
                ${g.hint ? `<p class="vx-issue-hint">${esc(g.hint)}</p>` : ''}
                ${opts?.groupAction ? `<div class="vx-issue-actions">${opts.groupAction(g)}</div>` : ''}
                <ul class="vx-issue-list">${shown.map(x => {
                    const key = opts?.rowKey ? opts.rowKey(x) : null;
                    const jump = key ? ` class="is-jump" tabindex="0" role="button" data-row-key="${esc(key)}" data-level="${g.level}" title="Tocá para ver esta fila en la tabla"` : '';
                    return `<li${jump}><span>${esc(issueText(x))}</span>${key ? '<em class="vx-issue-goto"><i class="fa fa-arrow-down" aria-hidden="true"></i> Ver en la tabla</em>' : ''}${opts?.itemAction ? opts.itemAction(x) : ''}</li>`;
                }).join('')}</ul>
                ${rest > 0 ? `<p class="vx-issue-hint">Y ${count(rest, 'caso más', 'casos más')} del mismo tipo.</p>` : ''}
            </details>`;
        }).join('');
    }

    w.VentasCore = {
        esc, money, date, headers, get, filters, saveFilters, query, locales, localesAsignados, localId, state, errorState, isoDate, pager, isSchemaError,
        label, badge, issueText, issueRef, levelOf, LEVELS, issueGroups, issueSummary, issuesHtml, NOT_INSTALLED
    };
})(window);
