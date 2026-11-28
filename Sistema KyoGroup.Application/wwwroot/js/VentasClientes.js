(function () {
    'use strict';
    const C = window.VentasCore;
    const form = document.getElementById('vxClientesFilters');
    if (!C || !form) return;

    const local = document.getElementById('vxCliLocal');
    const desde = document.getElementById('vxCliDesde');
    const hasta = document.getElementById('vxCliHasta');
    const buscar = document.getElementById('vxCliBuscar');
    const orden = document.getElementById('vxCliOrden');
    const state = document.getElementById('vxClientesState');
    const tableWrap = document.getElementById('vxClientesTableWrap');
    const body = document.getElementById('vxClientesBody');
    const pager = document.getElementById('vxClientesPager');
    const drill = document.getElementById('vxClienteDrill');
    const drillTitle = document.getElementById('vxClienteDrillTitle');
    const drillSub = document.getElementById('vxClienteDrillSub');
    const drillState = document.getElementById('vxClienteDrillState');
    const drillWrap = document.getElementById('vxClienteDrillTableWrap');
    const drillBody = document.getElementById('vxClienteDrillBody');
    const drillPager = document.getElementById('vxClienteDrillPager');
    const drillClose = document.getElementById('vxClienteDrillClose');

    let booted = false;
    let page = 1;
    const pageSize = 25;
    let drillPage = 1;
    let selected = null;

    const set = (id, value) => {
        const el = document.getElementById(id);
        if (el) el.textContent = value;
    };

    function filters() {
        return {
            idLocal: C.localId(local),
            desde: desde?.value || '',
            hasta: hasta?.value || '',
            buscar: (buscar?.value || '').trim(),
            orden: orden?.value || 'monto'
        };
    }

    function zeroKpis() {
        set('cliKpiClientes', '0');
        set('cliKpiClientesSub', 'En el período filtrado');
        set('cliKpiVentas', '0');
        set('cliKpiVentasSub', 'Tickets identificados');
        set('cliKpiMonto', C.money(0));
        set('cliKpiMontoSub', 'Suma de totales');
        set('cliKpiTicket', C.money(0));
        set('cliKpiTicketSub', 'Entre clientes del ranking');
    }

    function medal(pos) {
        if (pos === 1) return 'vx-rank-medal vx-rank-medal--gold';
        if (pos === 2) return 'vx-rank-medal vx-rank-medal--silver';
        if (pos === 3) return 'vx-rank-medal vx-rank-medal--bronze';
        return 'vx-rank-pos';
    }

    function renderRanking(data) {
        const items = data.Items || [];
        const totalClientes = Number(data.ClientesDistintos || data.Total || 0);
        const ventas = Number(data.VentasConCliente || 0);
        const monto = Number(data.MontoTotalClientes || 0);
        set('cliKpiClientes', totalClientes.toLocaleString('es-AR'));
        set('cliKpiClientesSub', totalClientes === 1 ? '1 cliente en el ranking' : `${totalClientes.toLocaleString('es-AR')} clientes en el ranking`);
        set('cliKpiVentas', ventas.toLocaleString('es-AR'));
        set('cliKpiVentasSub', ventas === 1 ? '1 ticket con cliente' : `${ventas.toLocaleString('es-AR')} tickets con cliente`);
        set('cliKpiMonto', C.money(monto));
        set('cliKpiMontoSub', 'Suma de totales del ranking');
        set('cliKpiTicket', C.money(ventas ? monto / ventas : 0));
        set('cliKpiTicketSub', 'Ticket promedio de esas ventas');

        if (!items.length) {
            if (tableWrap) tableWrap.hidden = true;
            if (body) body.innerHTML = '';
            if (pager) pager.innerHTML = '';
            C.state(state, 'empty', 'No hay clientes con compras en estas fechas.',
                'El ranking usa ventas por ticket con nombre, documento o N° de cliente. Las ventas de mostrador sin cliente no aparecen.');
            return;
        }

        if (state) { state.hidden = true; state.innerHTML = ''; }
        if (tableWrap) tableWrap.hidden = false;
        body.innerHTML = items.map(x => {
            const pos = Number(x.Posicion || 0);
            const active = selected && selected.clave === x.Clave ? ' is-selected' : '';
            const doc = x.Documento || x.IdCliente || '—';
            const sub = x.IdCliente && x.Documento
                ? `<small class="vx-rank-sub">N° ${C.esc(x.IdCliente)}</small>` : '';
            return `<tr class="vx-rank-row${active}" data-clave="${C.esc(x.Clave)}" data-nombre="${C.esc(x.Nombre)}" tabindex="0" role="button" title="Ver compras de este cliente">
                <td><span class="${medal(pos)}">${pos}</span></td>
                <td><strong class="vx-rank-name">${C.esc(x.Nombre)}</strong>${sub}</td>
                <td>${C.esc(doc)}</td>
                <td>${Number(x.CantidadVentas || 0).toLocaleString('es-AR')}</td>
                <td><strong>${C.money(x.MontoTotal)}</strong></td>
                <td>${C.money(x.MontoCobrado)}</td>
                <td>${C.money(x.TicketPromedio)}</td>
                <td>${C.date(x.UltimaCompra)}</td>
                <td><span class="vx-rank-open"><i class="fa fa-list" aria-hidden="true"></i> Ver ventas</span></td>
            </tr>`;
        }).join('');
        C.pager(pager, page, pageSize, data.Total || 0, p => { page = p; loadRanking(); });
    }

    async function loadRanking() {
        C.saveFilters({
            idLocal: filters().idLocal,
            desde: filters().desde,
            hasta: filters().hasta
        });
        C.state(state, 'loading', 'Armando el ranking de clientes…');
        if (tableWrap) tableWrap.hidden = true;
        try {
            const q = C.query({ ...filters(), pagina: page, tamano: pageSize });
            const data = await C.get('/Ventas/RankingClientes?' + q);
            renderRanking(data || {});
            if (selected) {
                const still = (data?.Items || []).some(x => x.Clave === selected.clave);
                if (still) loadDrill(false);
                else closeDrill();
            }
        } catch (e) {
            zeroKpis();
            if (tableWrap) tableWrap.hidden = true;
            if (C.isSchemaError(e)) {
                C.state(state, 'empty', 'Todavía no hay datos para mostrar.', C.NOT_INSTALLED);
            } else {
                C.errorState(state, e, () => loadRanking(), 'No se pudo armar el ranking.');
            }
        }
    }

    function closeDrill() {
        selected = null;
        body?.querySelectorAll('.vx-rank-row.is-selected').forEach(r => r.classList.remove('is-selected'));
        if (drill) drill.classList.add('d-none');
        if (drillBody) drillBody.innerHTML = '';
        if (drillWrap) drillWrap.hidden = true;
        if (drillPager) drillPager.innerHTML = '';
        if (drillState) { drillState.hidden = true; drillState.innerHTML = ''; }
    }

    function openDrill(clave, nombre) {
        selected = { clave, nombre };
        body?.querySelectorAll('.vx-rank-row').forEach(r => {
            r.classList.toggle('is-selected', r.dataset.clave === clave);
        });
        if (drillTitle) drillTitle.textContent = `Compras de ${nombre || 'este cliente'}`;
        if (drillSub) drillSub.textContent = 'Ventas del mismo local y período del ranking. Tocá «Ver» para abrir el detalle.';
        if (drill) drill.classList.remove('d-none');
        drillPage = 1;
        loadDrill(true);
        drill?.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
    }

    function renderDrill(data) {
        const items = data.Items || [];
        if (!items.length) {
            if (drillWrap) drillWrap.hidden = true;
            if (drillBody) drillBody.innerHTML = '';
            if (drillPager) drillPager.innerHTML = '';
            C.state(drillState, 'empty', 'Este cliente no tiene ventas en el período filtrado.');
            return;
        }
        if (drillState) { drillState.hidden = true; drillState.innerHTML = ''; }
        if (drillWrap) drillWrap.hidden = false;
        drillBody.innerHTML = items.map(x => {
            const estado = x.Anulada ? C.badge('Anulada') : x.EsNotaCredito ? C.badge('NotaCredito') : '';
            return `<tr>
                <td>${C.date(x.Fecha)}</td>
                <td>${C.esc(x.LocalNombre || '—')}</td>
                <td>${C.esc(x.IdVenta || '—')} ${estado}</td>
                <td>${C.esc(x.Canal || '—')}</td>
                <td>${C.esc(x.Turno || '—')}</td>
                <td><strong>${C.money(x.Total)}</strong></td>
                <td>${C.money(x.ImporteCobrado)}</td>
                <td><a class="btn btn-sm btn-outline-secondary" href="/Ventas/Detalle/${Number(x.Id)}" title="Abrir detalle de la venta"><i class="fa fa-external-link" aria-hidden="true"></i> Ver</a></td>
            </tr>`;
        }).join('');
        C.pager(drillPager, drillPage, pageSize, data.Total || 0, p => { drillPage = p; loadDrill(false); });
    }

    async function loadDrill(showLoading) {
        if (!selected?.clave) return;
        if (showLoading) C.state(drillState, 'loading', 'Buscando las ventas de este cliente…');
        if (drillWrap && showLoading) drillWrap.hidden = true;
        try {
            const q = C.query({
                clave: selected.clave,
                idLocal: filters().idLocal,
                desde: filters().desde,
                hasta: filters().hasta,
                pagina: drillPage,
                tamano: pageSize
            });
            const data = await C.get('/Ventas/RankingClienteVentas?' + q);
            renderDrill(data || {});
        } catch (e) {
            if (drillWrap) drillWrap.hidden = true;
            C.errorState(drillState, e, () => loadDrill(true), 'No se pudieron cargar las ventas del cliente.');
        }
    }

    function load() {
        page = 1;
        closeDrill();
        return loadRanking();
    }

    async function boot() {
        if (booted) { loadRanking(); return; }
        booted = true;
        const saved = C.filters();
        await C.locales(local, saved.idLocal);
        const today = new Date();
        const prior = new Date(today);
        prior.setDate(today.getDate() - 30);
        if (desde) desde.value = saved.desde || C.isoDate(prior);
        if (hasta) hasta.value = saved.hasta || C.isoDate(today);
        form.addEventListener('submit', e => { e.preventDefault(); load(); });
        body?.addEventListener('click', e => {
            const row = e.target.closest('.vx-rank-row');
            if (!row) return;
            openDrill(row.dataset.clave, row.dataset.nombre);
        });
        body?.addEventListener('keydown', e => {
            if (e.key !== 'Enter' && e.key !== ' ') return;
            const row = e.target.closest('.vx-rank-row');
            if (!row) return;
            e.preventDefault();
            openDrill(row.dataset.clave, row.dataset.nombre);
        });
        drillClose?.addEventListener('click', closeDrill);
        zeroKpis();
        load();
    }

    document.addEventListener('DOMContentLoaded', () => {
        const panel = document.querySelector('[data-ventas-panel="clientes"]');
        if (panel && (panel.classList.contains('is-active') || !panel.hidden)) boot();
        window.addEventListener('vx:section', ev => {
            if (ev.detail?.name === 'clientes') boot();
        });
        window.addEventListener('vx:datos-cambiaron', () => {
            if (booted) loadRanking();
        });
    });
})();
