(function () {
    'use strict';
    const C = window.VentasCore;
    const form = document.getElementById('vxDashboardFilters');
    if (!C || !form) return;

    const local = document.getElementById('vxDashLocal');
    const desde = document.getElementById('vxDashDesde');
    const hasta = document.getElementById('vxDashHasta');
    const banner = document.getElementById('vxSetupBanner');

    const set = (id, value) => {
        const el = document.getElementById(id);
        if (el) el.textContent = value;
    };

    function filters() {
        return {
            idLocal: C.localId(local),
            desde: desde?.value || '',
            hasta: hasta?.value || ''
        };
    }

    function zeroKpis() {
        set('kpiVenta', C.money(0));
        set('kpiVentaSub', 'Venta bruta ' + C.money(0));
        set('kpiOperaciones', '0');
        set('kpiTicket', 'Ticket promedio ' + C.money(0));
        set('kpiCobrado', C.money(0));
        set('kpiDiferencia', 'Diferencia con lo vendido ' + C.money(0));
        set('kpiCompletitud', '0%');
        set('kpiDias', '0 de 0 días');
    }

    function showSchemaBanner(show) {
        if (!banner) return;
        banner.classList.toggle('d-none', !show);
    }

    async function loadDashboard() {
        const f = filters();
        const d = await C.get('/Ventas/Dashboard?' + C.query(f));
        set('kpiVenta', C.money(d.VentaNeta));
        set('kpiVentaSub', 'Venta bruta ' + C.money(d.VentaBruta));
        set('kpiOperaciones', Number(d.Operaciones || 0).toLocaleString('es-AR'));
        set('kpiTicket', 'Ticket promedio ' + C.money(d.TicketPromedio));
        set('kpiCobrado', C.money(d.TotalCobrado));
        set('kpiDiferencia', 'Diferencia con lo vendido ' + C.money(d.DiferenciaConciliacion));
        set('kpiCompletitud', Number(d.Completitud?.Porcentaje || 0).toLocaleString('es-AR', { maximumFractionDigits: 1 }) + '%');
        set('kpiDias', `${d.Completitud?.DiasCompletos || 0} de ${d.Completitud?.DiasEsperados || 0} días (sumando todos los locales)`);
    }

    /** Indicadores del resumen. La lista de archivos cargados es una grilla aparte (VentasGrillas.js). */
    async function loadKpis() {
        showSchemaBanner(false);
        try {
            await loadDashboard();
        } catch (e) {
            zeroKpis();
            if (C.isSchemaError(e)) showSchemaBanner(true);
            else window.KyoToast?.show('error', e.message || 'No se pudo cargar el resumen.');
        }
    }

    function load() {
        C.saveFilters(filters());
        window.dispatchEvent(new CustomEvent('vx:archivos-recargar'));
        return loadKpis();
    }


    document.addEventListener('DOMContentLoaded', async () => {
        const saved = C.filters();
        await C.locales(local, saved.idLocal);
        const today = new Date();
        const prior = new Date(today);
        prior.setDate(today.getDate() - 30);
        if (desde) desde.value = saved.desde || C.isoDate(prior);
        if (hasta) hasta.value = saved.hasta || C.isoDate(today);
        form.addEventListener('submit', e => { e.preventDefault(); load(); });
        // Las grillas avisan cuando se borra o se carga algo: se refrescan los indicadores.
        window.addEventListener('vx:datos-cambiaron', loadKpis);
        zeroKpis();
        load();
        window.addEventListener('vx:section', ev => {
            if (ev.detail?.name === 'dashboard') load();
        });
    });
})();
