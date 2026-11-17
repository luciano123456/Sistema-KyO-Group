(function () {
    'use strict';
    const C = window.VentasCore;
    const form = document.getElementById('vxAnalysisFilters');
    if (!C || !form) return;
    const local = document.getElementById('vxAnLocal');
    const desde = document.getElementById('vxAnDesde');
    const hasta = document.getElementById('vxAnHasta');
    const state = document.getElementById('vxAnalysisState');
    const charts = {};
    const palette = ['#e8879f', '#8bc34a', '#f39c12', '#1e88e5', '#26a69a', '#ef5350', '#29b6f6'];
    let booted = false;

    const set = (id, value) => {
        const el = document.getElementById(id);
        if (el) el.textContent = value;
    };
    const filters = () => ({
        idLocal: local?.value || '',
        desde: desde?.value || '',
        hasta: hasta?.value || ''
    });

    function chart(id, config) {
        if (!window.Chart) return;
        charts[id]?.destroy();
        charts[id] = new Chart(document.getElementById(id), config);
    }

    function list(hostId, items, payment) {
        const host = document.getElementById(hostId);
        if (!host) return;
        host.innerHTML = items.length
            ? `<div class="vx-mini-list">${items.slice(0, 8).map(x => `<div><span>${C.esc(x.Nombre)}${payment && !x.Vinculado ? ' <em>sin vincular</em>' : ''}</span><strong>${C.money(x.Importe)}</strong></div>`).join('')}</div>`
            : '<div class="vx-state-inline">Sin datos.</div>';
    }

    async function load() {
        C.saveFilters(filters());
        C.state(state, 'loading', 'Calculando análisis…');
        try {
            const q = C.query(filters());
            const [dashboard, daily, channels, payments] = await Promise.all([
                C.get('/Ventas/Dashboard?' + q), C.get('/Ventas/SerieDiaria?' + q),
                C.get('/Ventas/Canales?' + q), C.get('/Ventas/Medios?' + q)
            ]);
            if (state) { state.hidden = true; state.innerHTML = ''; }
            set('aVenta', C.money(dashboard.VentaNeta)); set('aGross', `Bruta ${C.money(dashboard.VentaBruta)}`);
            set('aTicket', C.money(dashboard.TicketPromedio)); set('aOps', `${Number(dashboard.Operaciones || 0).toLocaleString('es-AR')} operaciones`);
            set('aSalon', C.money(dashboard.VentaSalon)); set('aOutside', `Fuera salón ${C.money(dashboard.VentaFueraSalon)}`);
            set('aCollected', C.money(dashboard.TotalCobrado)); set('aAdjustments', `Ajustes ${C.money(dashboard.Ajustes)}`);
            chart('chartDaily', { type: 'line', data: { labels: daily.map(x => C.date(x.Fecha)), datasets: [{ label: 'Venta neta', data: daily.map(x => x.VentaNeta), borderColor: palette[0], backgroundColor: 'rgba(49,87,213,.12)', fill: true, tension: .25 }, { label: 'Cobrado', data: daily.map(x => x.TotalCobrado), borderColor: palette[1], tension: .25 }] }, options: { responsive: true, maintainAspectRatio: false, interaction: { mode: 'index', intersect: false }, plugins: { legend: { position: 'bottom' } } } });
            chart('chartChannels', { type: 'doughnut', data: { labels: channels.map(x => x.Nombre), datasets: [{ data: channels.map(x => x.Importe), backgroundColor: palette }] }, options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { display: false } } } });
            chart('chartPayments', { type: 'doughnut', data: { labels: payments.map(x => x.Nombre), datasets: [{ data: payments.map(x => x.Importe), backgroundColor: palette.slice().reverse() }] }, options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { display: false } } } });
            list('channelRows', channels, false); list('paymentRows', payments, true);
        } catch (e) {
            if (state) state.hidden = false;
            if (C.isSchemaError(e)) {
                C.state(state, 'empty', 'Todavía no hay datos para analizar.',
                    'Aplicá el script 026 e importá ventas para ver gráficos.');
            } else {
                C.state(state, 'error', e.message || 'No se pudo generar el análisis.');
            }
        }
    }

    async function boot() {
        if (booted) { load(); return; }
        booted = true;
        const saved = C.filters();
        await C.locales(local);
        if (local) local.value = saved.idLocal || '';
        const today = new Date(), prior = new Date(today);
        prior.setDate(today.getDate() - 30);
        if (desde) desde.value = saved.desde || prior.toISOString().slice(0, 10);
        if (hasta) hasta.value = saved.hasta || today.toISOString().slice(0, 10);
        form.addEventListener('submit', e => { e.preventDefault(); load(); });
        load();
    }

    document.addEventListener('DOMContentLoaded', () => {
        const panel = document.querySelector('[data-ventas-panel="analisis"]');
        if (panel && (panel.classList.contains('is-active') || !panel.hidden)) boot();
        window.addEventListener('vx:section', ev => {
            if (ev.detail?.name === 'analisis') boot();
        });
    });
})();
