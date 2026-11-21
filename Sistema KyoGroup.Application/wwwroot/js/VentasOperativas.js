(function () {
    'use strict';
    const C = window.VentasCore;
    if (!C) return;

    /* ---- Panel desplegable con toda la información de una venta ---- */
    const hasText = v => v != null && String(v).trim() !== '';
    const dateTime = v => {
        const d = new Date(v);
        if (Number.isNaN(d.getTime())) return '—';
        const hour = d.toLocaleTimeString('es-AR', { hour: '2-digit', minute: '2-digit', hour12: false });
        return `${d.toLocaleDateString('es-AR')} · ${hour}`;
    };
    const day = v => {
        const d = new Date(v);
        return Number.isNaN(d.getTime()) ? '—' : d.toLocaleDateString('es-AR');
    };
    /** Muestra solo los datos que existen; `always` fuerza mostrar «—» en los datos principales y `wide` ocupa toda la fila. */
    function facts(list) {
        return list
            .filter(([, value, always]) => always || hasText(value))
            .map(([label, value, , wide]) => `<div${wide ? ' class="is-wide"' : ''}><dt>${C.esc(label)}</dt><dd>${hasText(value) ? C.esc(value) : '—'}</dd></div>`)
            .join('');
    }
    const box = (icon, title, inner, extra) =>
        `<section class="vx-op-box${extra ? ' ' + extra : ''}"><h3><i class="fa ${icon}" aria-hidden="true"></i> ${C.esc(title)}</h3>${inner}</section>`;
    const SOURCE_LABELS = { fuentedetalle: 'Excel de ventas por ticket', fuenteconsolidada: 'Resumen diario' };

    function saleState(d) {
        return d.Anulada ? 'Anulada' : d.EsNotaCredito ? 'NotaCredito' : 'Activa';
    }

    function moneyBox(d) {
        const total = Number(d.Total || 0), paid = Number(d.ImporteCobrado || 0);
        const noPayData = !(d.Pagos || []).length && paid === 0;
        const diff = total - paid;
        const line = (label, value, cls) => `<div class="vx-op-line${cls ? ' ' + cls : ''}"><span>${C.esc(label)}</span><strong>${value}</strong></div>`;
        let diffHtml;
        if (noPayData) diffHtml = line('Diferencia', '—') + '<p class="vx-op-note">Este Excel no trae cuánto se cobró de esta venta.</p>';
        else if (Math.abs(diff) < 0.005) diffHtml = line('Diferencia', C.money(0), 'is-ok') + '<p class="vx-op-note vx-op-note--ok"><i class="fa fa-check" aria-hidden="true"></i> Se cobró todo el total.</p>';
        else diffHtml = line('Diferencia', C.money(diff), 'is-warn') +
            `<p class="vx-op-note vx-op-note--warn">Se cobró ${C.money(Math.abs(diff))} ${diff > 0 ? 'menos' : 'más'} que el total. Puede ser un descuento, una invitación o un redondeo.</p>`;
        // Solo se detallan los conceptos que tienen valor; si no hay ninguno, el subtotal sería igual al total y sobra.
        const extras = [['Descuentos', d.Descuento], ['Recargos', d.Recargo], ['Impuestos', d.Impuestos]]
            .filter(([, v]) => Math.abs(Number(v || 0)) >= 0.005);
        const breakdown = extras.length
            ? line('Subtotal', C.money(d.Subtotal)) + extras.map(([label, v]) => line(label, C.money(v))).join('')
            : '';
        return box('fa-usd', 'Importes',
            breakdown +
            line('Total', C.money(d.Total), 'is-total') +
            (d.TotalOrigen != null && Math.abs(Number(d.TotalOrigen) - total) >= 0.005 ? line('Total original del Excel', C.money(d.TotalOrigen)) : '') +
            line('Cobrado', noPayData ? '—' : C.money(paid)) +
            diffHtml, 'vx-op-box--money');
    }

    function paymentsBox(d) {
        const pays = d.Pagos || [];
        let inner;
        if (!pays.length) {
            inner = '<p class="vx-op-empty">No hay detalle de pagos para esta venta.</p>';
        } else {
            inner = `<ul class="vx-op-pays">${pays.map(p => {
                const ref = hasText(p.Referencia) && String(p.Referencia).trim().toLowerCase() !== String(p.Medio || '').trim().toLowerCase()
                    ? `<small>En el Excel figura como «${C.esc(p.Referencia)}»</small>` : '';
                const cur = p.Moneda && p.Moneda !== 'ARS' ? ` <em>${C.esc(p.Moneda)}</em>` : '';
                return `<li><span>${C.esc(p.Medio || 'Sin medio de pago')}${ref}</span><strong>${C.money(p.Importe)}${cur}</strong></li>`;
            }).join('')}</ul>`;
        }
        // Si ya se ve igual que el medio de pago de arriba, repetirlo solo ensucia.
        const original = String(d.FormaPagoOriginal || '').trim().toLowerCase();
        if (hasText(d.FormaPagoOriginal) && !pays.some(p => String(p.Medio || '').trim().toLowerCase() === original)) {
            inner += `<p class="vx-op-note">Forma de pago original del Excel: <strong>${C.esc(d.FormaPagoOriginal)}</strong></p>`;
        }
        if (hasText(d.TarjetaVip)) inner += `<p class="vx-op-note">Tarjeta: <strong>${C.esc(d.TarjetaVip)}</strong></p>`;
        return box('fa-credit-card', 'Formas de pago', inner);
    }

    function warningsBox(d) {
        const items = [];
        (d.Avisos || []).forEach(a => {
            const lvl = C.LEVELS[C.levelOf(a)];
            items.push(`<li><span class="vx-badge vx-badge--${lvl.css}">${C.esc(lvl.label)}</span><span>${C.esc(C.issueText(a))}</span></li>`);
        });
        (d.Ajustes || []).forEach(a => {
            const parts = [];
            if (a.ValorOriginal != null) parts.push(`precio original ${C.money(a.ValorOriginal)}`);
            if (a.ValorCobrado != null) parts.push(`cobrado ${C.money(a.ValorCobrado)}`);
            if (a.Diferencia != null) parts.push(`diferencia ${C.money(a.Diferencia)}`);
            const why = a.Categoria || a.Motivo;
            items.push(`<li><span class="vx-badge vx-badge--warn">Diferencia de cobro</span><span>${C.esc(parts.join(', ') || 'Hay una diferencia de cobro anotada.')}${why ? ` · Motivo: ${C.esc(why)}` : ''}${a.Estado ? ` · ${C.esc(C.label(a.Estado))}` : ''}</span></li>`);
        });
        if (d.Anulada) items.unshift(`<li><span class="vx-badge vx-badge--bad">Anulada</span><span>Esta venta está anulada${hasText(d.MotivoAnulacion) ? `: ${C.esc(d.MotivoAnulacion)}` : ''}${d.FechaAnulacion ? ` (${day(d.FechaAnulacion)})` : ''}.</span></li>`);
        // Sin avisos no hay tarjeta: alcanza con el chip verde del encabezado.
        return items.length ? box('fa-bell-o', 'Avisos de esta venta', `<ul class="vx-op-warns">${items.join('')}</ul>`, 'vx-op-box--full') : '';
    }

    function saleDetailHtml(d) {
        const source = SOURCE_LABELS[String(d.ImportacionTipoFuente || '').toLowerCase()] || d.ImportacionTipoFuente;
        const sameDay = day(d.FechaNegocio) === day(d.Fecha);
        const sale = facts([
            ['Fecha y hora', dateTime(d.Fecha), true],
            ['Día de la venta', sameDay ? '' : day(d.FechaNegocio)],
            ['Local', d.LocalNombre, true], ['Canal', d.Canal, true], ['Turno', d.Turno, true],
            ['Mesa', d.Mesa], ['Cubiertos', Number(d.Cubiertos || 0) > 0 ? Number(d.Cubiertos).toLocaleString('es-AR') : ''],
            ['N° de venta', d.IdVenta, true], ['Concepto', d.Concepto], ['Punto de venta', d.PuntoDeVenta], ['Identificador', d.Identificador, false, true]
        ]);
        const people = facts([
            ['Mozo / vendedor', d.Mozo], ['Cliente', d.Cliente], ['N° de cliente', d.IdCliente],
            ['Razón social', d.RazonSocial], ['Documento', d.NumeroDocumento],
            ['Tipo de comprobante', d.TipoComprobante], ['N° de comprobante', d.NroComp]
        ]);
        const origin = facts([
            ['Archivo', d.ImportacionArchivo, true, true], ['Tipo de archivo', source], ['Hoja', d.ImportacionHoja],
            ['Cargado el', d.ImportacionFecha ? dateTime(d.ImportacionFecha) : ''],
            ['Fila del Excel', d.NumeroFilaOrigen != null ? `Fila ${d.NumeroFilaOrigen}` : ''],
            ['Carga N°', d.IdImportacion ? `N° ${d.IdImportacion}` : '']
        ]);
        const warnings = warningsBox(d);
        return `<div class="vx-op-panel">
            <div class="vx-op-head">
                <div class="vx-op-head-title">
                    <strong>Venta N° ${C.esc(d.IdVenta)}</strong>${C.badge(saleState(d))}
                    ${warnings ? '' : '<span class="vx-op-chip vx-op-chip--ok"><i class="fa fa-check" aria-hidden="true"></i> Sin avisos</span>'}
                </div>
                <a class="btn btn-sm btn-outline-primary" href="/Ventas/Detalle/${Number(d.Id)}"><i class="fa fa-external-link" aria-hidden="true"></i> Abrir en página</a>
            </div>
            <div class="vx-op-grid">
                ${box('fa-file-text-o', 'Datos de la venta', `<dl class="vx-op-dl">${sale}</dl>`, 'vx-op-box--wide')}
                ${moneyBox(d)}
                ${paymentsBox(d)}
                ${people ? box('fa-user-o', 'Cliente y comprobante', `<dl class="vx-op-dl">${people}</dl>`) : ''}
                ${box('fa-file-excel-o', 'De dónde salió', `<dl class="vx-op-dl">${origin}</dl>`)}
                ${warnings}
            </div>
        </div>`;
    }

    // La grilla de ventas (VentasGrillas.js) usa el mismo panel para la fila desplegable.
    window.VentasVenta = { detailHtml: saleDetailHtml, state: saleState };

    // Control diario, Diferencias de cobro y Ventas cargadas viven en VentasGrillas.js, con la misma grilla que los ABM.
    // Acá queda solo «Avisos» (lista de tarjetas).
    function initPanel(root) {
        const screen = root.dataset.ventasPanel;
        if (screen !== 'calidad') return;

        const issuesHost = root.querySelector('[data-role="issues"]');
        const state = root.querySelector('[data-role="state"]');
        const pager = root.querySelector('[data-role="pager"]');
        const form = root.querySelector('[data-role="filters"]');
        const local = root.querySelector('[data-role="local"]');
        const size = 200;
        let current = 1;

        function values() {
            return {
                idLocal: C.localId(local),
                estado: root.querySelector('[data-role="estado"]')?.value || '',
                severidad: root.querySelector('[data-role="severidad"]')?.value || ''
            };
        }

        const endpoint = pageNumber => {
            const v = values();
            return '/Ventas/Incidencias?' + C.query({ pagina: pageNumber, tamano: size, idLocal: v.idLocal, estado: v.estado, severidad: v.severidad });
        };

        const isOpen = x => String(x.Estado || '').toLowerCase() !== 'resuelta';
        function renderIssues(items) {
            issuesHost.innerHTML = C.issuesHtml(items, {
                itemAction: x => isOpen(x)
                    ? `<button type="button" class="btn btn-sm btn-outline-success" data-resolve="${Number(x.Id)}">Marcar como revisado</button>`
                    : `<span class="vx-issue-done"><i class="fa fa-check" aria-hidden="true"></i> Revisado</span>`,
                groupAction: g => {
                    const ids = g.items.filter(isOpen).map(x => Number(x.Id));
                    return ids.length > 1
                        ? `<button type="button" class="btn btn-sm btn-outline-success" data-resolve="${ids.join(',')}">Marcar los ${ids.length} como revisados</button>`
                        : '';
                }
            });
        }

        let requestSeq = 0;
        async function load(pageNumber) {
            const seq = ++requestSeq;
            current = pageNumber || 1;
            if (issuesHost) issuesHost.innerHTML = '';
            if (pager) pager.innerHTML = '';
            C.state(state, 'loading', 'Cargando…');
            C.saveFilters({ ...C.filters(), ...values() });
            try {
                const data = await C.get(endpoint(current));
                if (seq !== requestSeq) return;
                const items = Array.isArray(data) ? data : (data.Items || data.items || []);
                const total = Array.isArray(data) ? data.length : Number(data.Total ?? data.total ?? items.length);
                if (!items.length) {
                    C.state(state, 'empty', 'No hay avisos para mostrar.', 'Cuando cargues un Excel, si encontramos algo para revisar va a aparecer acá.');
                    return;
                }
                if (state) { state.hidden = true; state.innerHTML = ''; }
                renderIssues(items);
                if (pager) C.pager(pager, current, size, total, load);
            } catch (e) {
                if (seq !== requestSeq) return;
                if (C.isSchemaError(e)) {
                    C.state(state, 'empty', 'Todavía no hay datos de ventas.', C.NOT_INSTALLED);
                } else {
                    C.errorState(state, e, () => load(current), 'No se pudo cargar la información.');
                }
            }
        }

        root.addEventListener('click', async e => {
            const button = e.target.closest('[data-resolve]');
            if (!button) return;
            e.preventDefault();
            button.disabled = true;
            try {
                for (const id of button.dataset.resolve.split(',')) {
                    await C.get('/Ventas/ResolverIncidencia/' + Number(id), { method: 'POST', body: JSON.stringify({ Estado: 'Resuelta' }) });
                }
                await load(current);
            } catch (err) {
                button.disabled = false;
                if (window.errorModal) errorModal(err.message);
            }
        });

        let loaded = false;
        async function ensure() {
            if (loaded) return;
            loaded = true;
            form?.addEventListener('submit', e => { e.preventDefault(); load(1); });
            try {
                const saved = C.filters();
                if (local) await C.locales(local, saved.idLocal);
                ['estado', 'severidad'].forEach(role => {
                    const field = root.querySelector(`[data-role="${role}"]`);
                    const val = saved[role];
                    if (!field || val == null || val === '') return;
                    if (field.tagName === 'SELECT' && ![...field.options].some(o => o.value === val)) return;
                    field.value = val;
                });
            } finally {
                load(1);
            }
        }

        if (root.classList.contains('is-active') || !root.hidden) ensure();
        window.addEventListener('vx:section', ev => {
            if (ev.detail?.name === screen) ensure();
        });
    }

    document.addEventListener('DOMContentLoaded', () => {
        document.querySelectorAll('[data-ventas-panel]').forEach(initPanel);
    });
})();
