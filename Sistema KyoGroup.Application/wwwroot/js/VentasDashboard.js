(function () {
    'use strict';
    const C = window.VentasCore;
    const form = document.getElementById('vxDashboardFilters');
    if (!C || !form) return;

    const rows = document.getElementById('vxHistoryRows');
    const state = document.getElementById('vxHistoryState');
    const pager = document.getElementById('vxHistoryPager');
    const local = document.getElementById('vxDashLocal');
    const desde = document.getElementById('vxDashDesde');
    const hasta = document.getElementById('vxDashHasta');
    const banner = document.getElementById('vxSetupBanner');
    const size = 15;

    const set = (id, value) => {
        const el = document.getElementById(id);
        if (el) el.textContent = value;
    };

    function filters() {
        return {
            idLocal: local?.value || '',
            desde: desde?.value || '',
            hasta: hasta?.value || ''
        };
    }

    function zeroKpis() {
        set('kpiVenta', C.money(0));
        set('kpiVentaSub', 'Bruta ' + C.money(0));
        set('kpiOperaciones', '0');
        set('kpiTicket', 'Ticket ' + C.money(0));
        set('kpiCobrado', C.money(0));
        set('kpiDiferencia', 'Diferencia $0');
        set('kpiCompletitud', '0%');
        set('kpiDias', '0 de 0 días/local');
    }

    function showSchemaBanner(show) {
        if (!banner) return;
        banner.classList.toggle('d-none', !show);
    }

    async function loadDashboard() {
        const f = filters();
        const d = await C.get('/Ventas/Dashboard?' + C.query(f));
        set('kpiVenta', C.money(d.VentaNeta));
        set('kpiVentaSub', 'Bruta ' + C.money(d.VentaBruta));
        set('kpiOperaciones', Number(d.Operaciones || 0).toLocaleString('es-AR'));
        set('kpiTicket', 'Ticket ' + C.money(d.TicketPromedio));
        set('kpiCobrado', C.money(d.TotalCobrado));
        set('kpiDiferencia', 'Diferencia ' + C.money(d.DiferenciaConciliacion));
        set('kpiCompletitud', Number(d.Completitud?.Porcentaje || 0).toLocaleString('es-AR', { maximumFractionDigits: 1 }) + '%');
        set('kpiDias', `${d.Completitud?.DiasCompletos || 0} de ${d.Completitud?.DiasEsperados || 0} días/local`);
    }

    async function loadHistory(page) {
        rows.innerHTML = '';
        pager.innerHTML = '';
        C.state(state, 'loading', 'Cargando importaciones…');
        const data = await C.get('/Ventas/Historial?' + C.query({ pagina: page, tamano: size, ...filters() }));
        const items = data.Items || data.items || [];
        if (!items.length) {
            C.state(state, 'empty', 'Todavía no hay importaciones para este período.', 'Importá un Excel de detalle o el consolidado desde Importar.');
            return;
        }
        state.hidden = true;
        state.innerHTML = '';
        rows.innerHTML = items.map(x => `<tr>
            <td>${C.date(x.FechaImportacion)}</td>
            <td>${C.date(x.PeriodoDesde)} – ${C.date(x.PeriodoHasta)}</td>
            <td>${C.esc(x.LocalNombre)}</td>
            <td><span class="vx-badge vx-badge--info">${C.esc(x.TipoFuente || x.Formato)}</span></td>
            <td title="${C.esc(x.NombreArchivo)}">${C.esc(x.NombreArchivo)}</td>
            <td class="text-end">${Number(x.CantidadRegistros || 0).toLocaleString('es-AR')}</td>
            <td class="text-end">${C.money(x.TotalCalculado)}</td>
            <td>${Number(x.IncidenciasAbiertas || 0)
                ? `<a href="#" data-vx-goto="calidad" class="vx-badge vx-badge--warn">${Number(x.IncidenciasAbiertas)} abiertas</a>`
                : '<span class="vx-badge vx-badge--ok">Validada</span>'}</td>
        </tr>`).join('');
        C.pager(pager, page, size, Number(data.Total || data.total || 0), loadHistory);
    }

    async function load(page) {
        C.saveFilters(filters());
        showSchemaBanner(false);
        try {
            await Promise.all([loadDashboard(), loadHistory(page || 1)]);
        } catch (e) {
            zeroKpis();
            if (C.isSchemaError(e)) {
                showSchemaBanner(true);
                C.state(state, 'empty', 'Todavía no hay datos de ventas.', 'Aplicá el script 026 y después importá el primer Excel.');
            } else {
                C.state(state, 'error', e.message || 'No se pudo cargar el dashboard.');
            }
        }
    }

    document.addEventListener('DOMContentLoaded', async () => {
        const saved = C.filters();
        await C.locales(local);
        if (local) local.value = saved.idLocal || '';
        const today = new Date();
        const prior = new Date(today);
        prior.setDate(today.getDate() - 30);
        if (desde) desde.value = saved.desde || prior.toISOString().slice(0, 10);
        if (hasta) hasta.value = saved.hasta || today.toISOString().slice(0, 10);
        form.addEventListener('submit', e => { e.preventDefault(); load(1); });
        zeroKpis();
        load(1);
        window.addEventListener('vx:section', ev => {
            if (ev.detail?.name === 'dashboard') load(1);
        });
    });
})();
