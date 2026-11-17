(function () {
    'use strict';
    const C = window.VentasCore;
    if (!C) return;

    function badge(value) {
        const text = String(value || 'Pendiente');
        const key = text.toLowerCase();
        const css = /conciliad|resuelta|clasificado/.test(key) ? 'ok' : /diferencia|alta|error/.test(key) ? 'bad' : 'warn';
        return `<span class="vx-badge vx-badge--${css}">${C.esc(text)}</span>`;
    }

    function initPanel(root) {
        const screen = root.dataset.ventasPanel;
        if (!['operaciones', 'conciliacion', 'ajustes', 'calidad'].includes(screen)) return;

        const body = root.querySelector('[data-role="rows"]');
        const state = root.querySelector('[data-role="state"]');
        const pager = root.querySelector('[data-role="pager"]');
        const form = root.querySelector('[data-role="filters"]');
        const local = root.querySelector('[data-role="local"]');
        const size = 25;
        let current = 1;

        function values() {
            return {
                idLocal: local?.value || '',
                desde: root.querySelector('[data-role="desde"]')?.value || '',
                hasta: root.querySelector('[data-role="hasta"]')?.value || '',
                estado: root.querySelector('[data-role="estado"]')?.value || '',
                severidad: root.querySelector('[data-role="severidad"]')?.value || '',
                buscar: root.querySelector('[data-role="buscar"]')?.value || ''
            };
        }

        function endpoint(pageNumber) {
            const v = values();
            if (screen === 'operaciones') return '/Ventas/OperacionesPaginadas?' + C.query({ pagina: pageNumber, tamano: size, ...v });
            if (screen === 'conciliacion') return '/Ventas/Conciliaciones?' + C.query(v);
            if (screen === 'ajustes') return '/Ventas/Ajustes?' + C.query({ pagina: pageNumber, tamano: size, ...v });
            return '/Ventas/Incidencias?' + C.query({ pagina: pageNumber, tamano: size, estado: v.estado, severidad: v.severidad });
        }

        function row(x) {
            if (screen === 'operaciones') return `<tr><td>${C.date(x.Fecha)}</td><td>${C.esc(x.LocalNombre)}</td><td>${C.esc(x.IdVenta)}</td><td>${C.esc(x.Canal || '—')}</td><td>${C.esc(x.Turno || '—')}</td><td class="text-end">${C.money(x.Total)}</td><td>${x.Anulada ? badge('Anulada') : badge(x.EsNotaCredito ? 'Nota crédito' : 'Activa')}</td><td><a class="btn btn-sm btn-outline-primary" href="/Ventas/Detalle/${Number(x.Id)}">Ver</a></td></tr>`;
            if (screen === 'conciliacion') return `<tr><td>${C.date(x.PeriodoDesde)}</td><td>${C.esc(x.LocalNombre)}</td><td class="text-end">${C.money(x.TotalDetalle)}</td><td class="text-end">${C.money(x.TotalSnapshot)}</td><td class="text-end">${C.money(x.TotalCierreZ)}</td><td class="text-end">${C.money(x.DiferenciaDetalleSnapshot ?? x.Diferencia)}</td><td>${badge(x.Estado)}</td></tr>`;
            if (screen === 'ajustes') return `<tr><td>${C.date(x.Fecha)}</td><td>${Number(x.IdLocal)}</td><td>${C.esc(x.IdVentaOrigen || '—')}</td><td>${C.esc(x.Categoria || x.Regla || '—')}</td><td class="text-end">${C.money(x.ValorOriginal)}</td><td class="text-end">${C.money(x.ValorCobrado)}</td><td class="text-end">${C.money(x.Diferencia)}</td><td>${badge(x.Estado)}</td></tr>`;
            return `<tr><td>${C.date(x.FechaRegistra)}</td><td>${C.esc(x.Tipo)}</td><td>${badge(x.Severidad)}</td><td>${C.esc(x.Codigo || '—')}</td><td>${C.esc(x.Descripcion)}</td><td>${badge(x.Estado)}</td><td>${String(x.Estado).toLowerCase() === 'resuelta' ? '' : `<button class="btn btn-sm btn-outline-success" data-resolve="${Number(x.Id)}">Resolver</button>`}</td></tr>`;
        }

        async function load(pageNumber) {
            current = pageNumber || 1;
            if (!body) return;
            body.innerHTML = '';
            if (pager) pager.innerHTML = '';
            C.state(state, 'loading', 'Cargando información…');
            C.saveFilters(values());
            try {
                const data = await C.get(endpoint(current));
                const items = Array.isArray(data) ? data : (data.Items || data.items || []);
                const total = Array.isArray(data) ? data.length : Number(data.Total ?? data.total ?? items.length);
                if (!items.length) {
                    C.state(state, 'empty', 'No hay resultados para los filtros seleccionados.',
                        'Cuando importes ventas, van a aparecer acá.');
                    return;
                }
                if (state) { state.hidden = true; state.innerHTML = ''; }
                body.innerHTML = items.map(row).join('');
                if (screen !== 'conciliacion' && pager) C.pager(pager, current, size, total, load);
            } catch (e) {
                if (C.isSchemaError(e)) {
                    C.state(state, 'empty', 'Todavía no hay tablas de ventas.',
                        'Aplicá el script 026_Ventas_Ranking_Completo.sql y reiniciá la app.');
                } else {
                    C.state(state, 'error', e.message || 'No se pudo cargar la información.');
                }
            }
        }

        body?.addEventListener('click', async e => {
            const button = e.target.closest('[data-resolve]');
            if (!button) return;
            button.disabled = true;
            try {
                await C.get('/Ventas/ResolverIncidencia/' + button.dataset.resolve, { method: 'POST', body: JSON.stringify({ Estado: 'Resuelta' }) });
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
            const saved = C.filters();
            if (local) {
                await C.locales(local);
                local.value = saved.idLocal || '';
            }
            const map = {
                desde: saved.desde, hasta: saved.hasta, estado: saved.estado,
                severidad: saved.severidad, buscar: saved.buscar
            };
            Object.entries(map).forEach(([role, val]) => {
                const el = root.querySelector(`[data-role="${role}"]`);
                if (el && val != null && val !== '') el.value = val;
            });
            form?.addEventListener('submit', e => { e.preventDefault(); load(1); });
            load(1);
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
