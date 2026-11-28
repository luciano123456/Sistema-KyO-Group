/**
 * Ventas: «Archivos cargados» (pestaña Resumen) y «Ventas cargadas» (pestaña Ventas).
 * Usan la misma grilla que los ABM: paginado en el servidor, filtros por columna, selección de filas,
 * borrado masivo (botón flotante de site-grid-bulk.js), mismos íconos y configuración de columnas.
 */
(function (w) {
    'use strict';
    const C = w.VentasCore;
    const $ = w.jQuery;
    if (!C || !$) return;

    const el = id => document.getElementById(id);
    // Sin «Todos»: una grilla de ventas puede tener cientos de miles de filas.
    const LENGTH_MENU = [[10, 25, 50, 100], [10, 25, 50, 100]];
    const fmtInt = n => Number(n || 0).toLocaleString('es-AR');
    const money = (v, type) => (type === 'display' ? C.money(v) : v);
    const dateCell = (v, type) => (type === 'display' ? (v ? C.date(v) : '') : v);
    const muted = '<span class="vx-muted">—</span>';
    const amount = v => (v == null ? muted : C.money(v));
    const chip = (label, value, cls) => `<div class="vx-sum-item${cls ? ' ' + cls : ''}"><small>${C.esc(label)}</small><strong>${value}</strong></div>`;
    const plural = (n, one, many) => `${Number(n).toLocaleString('es-AR')} ${Number(n) === 1 ? one : many}`;

    function clearState(host) {
        if (!host) return;
        host.hidden = true;
        host.innerHTML = '';
    }

    /** Envuelve el ajax de la grilla: un error del servidor se ve como mensaje y no rompe la tabla. */
    function gridAjax(url, params, stateHost, onData) {
        const base = w.kyoServerGridAjax(url, params);
        return function (data, callback) {
            base(data, function (json) {
                if (json && Array.isArray(json.data)) {
                    if (json.instalado === false) C.state(stateHost, 'empty', 'Todavía no hay datos de ventas.', C.NOT_INSTALLED);
                    else if (json.mensaje) C.state(stateHost, 'error', json.mensaje);
                    else clearState(stateHost);
                    if (onData) onData(json);   // p. ej. el resumen de arriba de la grilla
                    callback(json);
                    return;
                }
                if (onData) onData(null);
                C.state(stateHost, 'error', json?.mensaje || json?.Mensaje || 'No se pudo cargar la lista. Probá de nuevo en un momento.');
                callback({ draw: data.draw, recordsTotal: 0, recordsFiltered: 0, data: [] });
            });
        };
    }

    const optionsLocales = async () => C.localesAsignados();
    const headerLabel = (_col, index, grid) => $(grid.column(index).header()).text().trim() || `Columna ${index}`;
    const adjustLater = api => setTimeout(() => { try { api.columns.adjust(); } catch { /* sin tabla visible */ } }, 60);

    function findRow(grid, id) {
        if (!grid) return null;
        return grid.rows().data().toArray().find(r => Number(r.Id) === Number(id)) || null;
    }

    /**
     * Recarga conservando la página. Va directo a ajax.reload y no por kyoGridReload: éste prende el cartel global
     * «Buscando…» y, si se recargan dos grillas a la vez, ese cartel se queda sin apagar.
     */
    function reload(grid) {
        if (grid) grid.ajax.reload(null, false);
    }

    /** Avisa que cambiaron las ventas cargadas: se refrescan las dos grillas y los indicadores del Resumen. */
    function datosCambiaron() {
        w.dispatchEvent(new CustomEvent('vx:datos-cambiaron'));
    }

    /* =========================================================
       Archivos cargados
       ========================================================= */
    let gridArchivos = null;

    const archivosParams = () => ({
        idLocal: C.localId(el('vxDashLocal')),
        desde: el('vxDashDesde')?.value || '',
        hasta: el('vxDashHasta')?.value || ''
    });

    function initArchivos() {
        if (gridArchivos) return gridArchivos;
        const table = el('grd_VentasArchivos');
        if (!table || typeof w.kyoServerGridAjax !== 'function' || !$.fn.DataTable) return null;
        const host = el('vxHistoryState');
        const filtros = [
            { index: 2, placeholder: 'dd/mm/aaaa' },
            { index: 3, placeholder: 'dd/mm/aaaa' },
            { index: 4, filterType: 'select', fetchDataFunc: optionsLocales },
            {
                index: 5, filterType: 'select',
                fetchDataFunc: async () => [{ Id: 'ticket', Nombre: 'Ventas por ticket' }, { Id: 'resumen', Nombre: 'Resumen diario' }]
            },
            { index: 7, placeholder: '>100' },
            { index: 8, placeholder: '>1000' },
            {
                index: 9, filterType: 'select',
                fetchDataFunc: async () => [{ Id: 'revisar', Nombre: 'Para revisar' }, { Id: 'orden', Nombre: 'Todo en orden' }]
            }
        ];

        gridArchivos = $(table).DataTable({
            processing: true,
            serverSide: true,
            searching: true,
            order: [[2, 'desc']],
            pageLength: 25,
            lengthMenu: LENGTH_MENU,
            language: w.kyoDtLanguageEs || undefined,
            columnDefs: columnDefsGridLista(),
            kyoColumnFilterSkip: [0],
            kyoColumnFilterColumns: filtros,
            ajax: gridAjax('/Ventas/HistorialGrid', archivosParams, host),
            columns: [
                columnaGridAcciones(null, null, id =>
                    `<div class="rp-row-actions" data-id="${id}"><button type="button" class="btn btn-sm rp-act rp-act-del" title="Eliminar este archivo y todas sus ventas" onclick="eliminarArchivoVentas(${id})"><i class="fa fa-trash-o"></i></button></div>`),
                columnaGridId(),
                { data: 'FechaImportacion', render: dateCell },
                {
                    data: 'PeriodoDesde',
                    render: (v, type, row) => (type === 'display' ? `${C.date(row.PeriodoDesde)} – ${C.date(row.PeriodoHasta)}` : v)
                },
                { data: 'LocalNombre', render: (v, type) => (type === 'display' ? C.esc(v) : v) },
                {
                    data: 'TipoFuente',
                    render: (v, type, row) => (type === 'display' ? C.badge(v || row.Formato) : v)
                },
                {
                    data: 'NombreArchivo',
                    render: (v, type) => (type === 'display' ? `<span title="${C.esc(v)}">${C.esc(v)}</span>` : v)
                },
                { data: 'CantidadRegistros', className: 'text-end', render: (v, type) => (type === 'display' ? fmtInt(v) : v) },
                { data: 'TotalCalculado', className: 'text-end', render: money },
                {
                    data: 'IncidenciasAbiertas',
                    render: (v, type) => {
                        if (type !== 'display') return v;
                        const n = Number(v || 0);
                        return n
                            ? `<a href="#" data-vx-goto="calidad" class="vx-badge vx-badge--warn">${fmtInt(n)} para revisar</a>`
                            : '<span class="vx-badge vx-badge--ok">Todo en orden</span>';
                    }
                }
            ],
            initComplete: async function () {
                const api = this.api();
                // Primero los filtros y recién después se ocultan las columnas guardadas: así cada filtro queda en su columna.
                await w.kyoBindColumnFilters(api, { columns: filtros, skipIndexes: [0] });
                initGridColumnConfig({
                    gridSelector: '#grd_VentasArchivos',
                    menuSelector: '#configColumnasMenuVentasArchivos',
                    storageKey: 'Ventas_Archivos_Columnas',
                    getLabel: headerLabel
                });
                adjustLater(api);
            }
        });
        return gridArchivos;
    }

    w.eliminarArchivoVentas = async function (id) {
        const nombre = findRow(gridArchivos, id)?.NombreArchivo || 'este archivo';
        const ok = await w.confirmarModal(
            `¿Eliminar «${nombre}»? Se borran todas sus ventas, resúmenes y avisos. Si volvés a cargar ese mismo Excel, vuelven a aparecer.`,
            { title: 'Eliminar archivo cargado', okText: 'Sí, eliminar', cancelText: 'Cancelar' });
        if (!ok) return;
        w.kyoShowTableLoading?.('Eliminando archivo y sus ventas…', 'No cierres esta pantalla');
        try {
            const r = await C.get('/Ventas/EliminarImportacion?' + C.query({ id }), { method: 'DELETE' });
            w.KyoToast?.show('success', r.Mensaje || 'El archivo se eliminó.');
            datosCambiaron();
        } catch (err) {
            w.KyoToast?.show('error', err.message || 'No se pudo eliminar el archivo.');
        } finally {
            w.kyoHideTableLoading?.();
        }
    };

    /* =========================================================
       Ventas cargadas (operaciones) con fila desplegable
       ========================================================= */
    let gridOps = null;
    let opsStarted = false;
    const detailCache = new Map();   // id -> datos completos de la venta (se piden una sola vez)
    const opsRoot = () => document.querySelector('[data-ventas-panel="operaciones"]');
    const opsField = role => opsRoot()?.querySelector(`[data-role="${role}"]`);

    const opsParams = () => ({
        idLocal: C.localId(opsField('local')),
        desde: opsField('desde')?.value || '',
        hasta: opsField('hasta')?.value || ''
    });

    /** Mesa, Subtotal y Descuento arrancan ocultas (se prenden desde «Columnas»); el resto de las columnas, a la vista. */
    function seedOpsColumns() {
        const key = 'Ventas_Operaciones_Columnas';
        try {
            if (localStorage.getItem(key) == null) {
                localStorage.setItem(key, JSON.stringify({ col_6: false, col_8: false, col_9: false }));
            }
        } catch { /* sin almacenamiento: quedan todas visibles */ }
    }

    /** Totales de lo filtrado (mismas fechas/local/columnas que la grilla; no solo la página). */
    function opsSummaryHtml(r) {
        const chips = [
            chip('Ventas', plural(r.Cantidad || 0, 'ticket', 'tickets')),
            chip('Total vendido', C.money(r.TotalVendido || 0)),
            chip('Cobrado', C.money(r.TotalCobrado || 0)),
            chip('Ticket promedio', C.money(r.TicketPromedio || 0)),
            chip('Cubiertos', Number(r.Cubiertos || 0).toLocaleString('es-AR'))
        ];
        if (Number(r.TotalDescuentos) > 0) chips.push(chip('Descuentos', C.money(r.TotalDescuentos)));
        if (Number(r.CantidadAnuladas) > 0) chips.push(chip('Anuladas', plural(r.CantidadAnuladas, 'venta', 'ventas'), 'is-warn'));
        if (Number(r.CantidadNotasCredito) > 0) chips.push(chip('Notas de crédito', plural(r.CantidadNotasCredito, 'venta', 'ventas'), 'is-warn'));
        return `<div class="vx-sum">${chips.join('')}</div>`;
    }

    function pintarOperaciones(json) {
        const host = el('vxOperacionesSummary');
        if (!host) return;
        const r = json && json.resumen;
        // Si el período tiene datos, mostramos el resumen aunque el filtro de columna no deje filas.
        host.innerHTML = r && json.recordsTotal ? opsSummaryHtml(r) : '';
    }

    function initOperaciones() {
        if (gridOps) return gridOps;
        const table = el('grd_VentasOperaciones');
        if (!table || typeof w.kyoServerGridAjax !== 'function' || !$.fn.DataTable) return null;
        seedOpsColumns();
        const filtros = [
            { index: 1, placeholder: 'dd/mm/aaaa' },
            { index: 2, filterType: 'select', fetchDataFunc: optionsLocales },
            { index: 8, placeholder: '>100' },
            { index: 9, placeholder: '>100' },
            { index: 10, placeholder: '>1000' },
            { index: 11, placeholder: '>1000' },
            {
                index: 12, filterType: 'select',
                fetchDataFunc: async () => [{ Id: 'a', Nombre: 'Activa' }, { Id: 'b', Nombre: 'Anulada' }, { Id: 'c', Nombre: 'Nota de crédito' }]
            }
        ];

        gridOps = $(table).DataTable({
            processing: true,
            serverSide: true,
            searching: true,
            order: [[1, 'desc']],
            pageLength: 25,
            lengthMenu: LENGTH_MENU,
            language: w.kyoDtLanguageEs || undefined,
            columnDefs: [{ targets: 0, className: 'rp-col-acciones', width: '1%', orderable: false }],
            kyoColumnFilterSkip: [0],
            kyoColumnFilterColumns: filtros,
            ajax: gridAjax('/Ventas/OperacionesGrid', opsParams, el('vxOperacionesState'), pintarOperaciones),
            columns: [
                columnaGridAcciones(null, null, id =>
                    `<div class="rp-row-actions" data-id="${id}">
                        <button type="button" class="btn btn-sm rp-act rp-act-view vx-op-expand" data-op-expand="${id}" aria-expanded="false" title="Ver todos los datos de la venta"><i class="fa fa-chevron-down"></i></button>
                        <a class="btn btn-sm rp-act rp-act-view" href="/Ventas/Detalle/${id}" title="Abrir la venta en su página"><i class="fa fa-external-link"></i></a>
                        <button type="button" class="btn btn-sm rp-act rp-act-del" title="Eliminar esta venta" onclick="eliminarVentaCargada(${id})"><i class="fa fa-trash-o"></i></button>
                    </div>`),
                { data: 'Fecha', render: dateCell },
                { data: 'LocalNombre', render: (v, type) => (type === 'display' ? C.esc(v) : v) },
                { data: 'IdVenta', render: (v, type) => (type === 'display' ? C.esc(v) : v) },
                { data: 'Canal', render: (v, type) => (type === 'display' ? C.esc(v || '—') : v) },
                { data: 'Turno', render: (v, type) => (type === 'display' ? C.esc(v || '—') : v) },
                { data: 'Mesa', render: (v, type) => (type === 'display' ? C.esc(v || '—') : v) },
                { data: 'TipoComprobante', render: (v, type) => (type === 'display' ? C.esc(v || '—') : v) },
                { data: 'Subtotal', className: 'text-end', render: money },
                { data: 'Descuento', className: 'text-end', render: money },
                { data: 'Total', className: 'text-end', render: money },
                { data: 'ImporteCobrado', className: 'text-end', render: money },
                {
                    data: 'Anulada',
                    render: (v, type, row) => {
                        const estado = w.VentasVenta ? w.VentasVenta.state(row) : (row.Anulada ? 'Anulada' : row.EsNotaCredito ? 'NotaCredito' : 'Activa');
                        return type === 'display' ? C.badge(estado) : estado;
                    }
                }
            ],
            initComplete: async function () {
                const api = this.api();
                // Primero los filtros y recién después se ocultan las columnas guardadas: así cada filtro queda en su columna.
                await w.kyoBindColumnFilters(api, { columns: filtros, skipIndexes: [0] });
                initGridColumnConfig({
                    gridSelector: '#grd_VentasOperaciones',
                    menuSelector: '#configColumnasMenuVentasOperaciones',
                    storageKey: 'Ventas_Operaciones_Columnas',
                    getLabel: headerLabel
                });
                adjustLater(api);
            }
        });

        $(table).on('draw.dt', () => detailCache.clear());
        $(table).on('click', '[data-op-expand]', function (e) {
            e.preventDefault();
            e.stopPropagation();
            toggleDetail(this);
        });
        return gridOps;
    }

    /* ---- Fila desplegable con todos los datos de la venta ---- */
    const LOADING = '<div class="vx-op-loading"><i class="fa fa-spinner fa-spin" aria-hidden="true"></i> Cargando los datos de la venta…</div>';

    function closeChild(row) {
        row.child.hide();
        const tr = $(row.node());
        tr.removeClass('shown');
        tr.find('[data-op-expand]').attr('aria-expanded', 'false');
    }

    async function fillDetail(id, host) {
        try {
            if (!detailCache.has(id)) detailCache.set(id, await C.get('/Ventas/ObtenerOperacion?' + C.query({ id })));
            if (!host.isConnected) return;
            host.innerHTML = w.VentasVenta
                ? w.VentasVenta.detailHtml(detailCache.get(id))
                : '<div class="vx-op-error" role="alert">No se pudo mostrar la venta.</div>';
        } catch (err) {
            detailCache.delete(id);
            if (!host.isConnected) return;
            host.innerHTML = `<div class="vx-op-error" role="alert"><i class="fa fa-exclamation-triangle" aria-hidden="true"></i><span>${C.esc(err.message || 'No se pudo cargar la venta.')}</span>
                <button type="button" class="btn btn-sm btn-outline-secondary" data-op-retry>Probar de nuevo</button></div>`;
        }
    }

    /** El panel ocupa el ancho visible de la tabla, aunque la tabla sea más ancha y tenga scroll horizontal. */
    function fitChild(host) {
        const wrap = host.closest('.kyo-dt-scroll') || host.closest('.dt-dark-wrap');
        if (wrap) host.style.width = Math.max(320, wrap.clientWidth - 24) + 'px';
    }

    function toggleDetail(button) {
        if (!gridOps) return;
        const tr = $(button).closest('tr');
        const row = gridOps.row(tr);
        if (!row.data()) return;
        if (row.child.isShown()) { closeChild(row); return; }

        gridOps.rows().every(function () { if (this.child.isShown()) closeChild(this); });
        const id = Number(row.data().Id);
        const host = document.createElement('div');
        host.className = 'vx-op-child-inner';
        host.setAttribute('aria-live', 'polite');
        host.innerHTML = LOADING;
        host.addEventListener('click', e => {
            if (!e.target.closest('[data-op-retry]')) return;
            host.innerHTML = LOADING;
            fillDetail(id, host);
        });
        row.child($(host), 'vx-op-child').show();
        tr.addClass('shown');
        $(button).attr('aria-expanded', 'true');
        fitChild(host);
        fillDetail(id, host);
    }

    w.eliminarVentaCargada = async function (id) {
        const venta = findRow(gridOps, id)?.IdVenta || 'esta venta';
        const ok = await w.confirmarModal(
            `¿Eliminar la venta ${venta}? Se borran sus pagos y avisos. El archivo sigue cargado con el resto de sus ventas. Si volvés a cargar ese mismo Excel con «Reemplazar», la venta vuelve a aparecer.`,
            { title: 'Eliminar venta', okText: 'Sí, eliminar', cancelText: 'Cancelar' });
        if (!ok) return;
        w.kyoShowTableLoading?.('Eliminando venta…', 'No cierres esta pantalla');
        try {
            await C.get('/Ventas/EliminarOperacion?' + C.query({ id }), { method: 'DELETE' });
            w.KyoToast?.show('success', `La venta ${venta} se eliminó.`);
            datosCambiaron();
        } catch (err) {
            w.KyoToast?.show('error', err.message || 'No se pudo eliminar la venta.');
        } finally {
            w.kyoHideTableLoading?.();
        }
    };

    /** Primera vez que se entra a la pestaña: filtros guardados, locales y recién ahí se arma la grilla. */
    async function ensureOperaciones() {
        if (opsStarted) {
            if (gridOps) adjustLater(gridOps);
            return;
        }
        opsStarted = true;
        const root = opsRoot();
        if (!root) return;
        const form = root.querySelector('[data-role="filters"]');
        try {
            const saved = C.filters();
            await C.locales(opsField('local'), saved.idLocal);
            [['desde', saved.desde], ['hasta', saved.hasta]].forEach(([role, value]) => {
                const input = opsField(role);
                if (input && value) input.value = value;
            });
        } finally {
            form?.addEventListener('submit', e => {
                e.preventDefault();
                C.saveFilters({ ...C.filters(), ...opsParams() });
                if (gridOps) gridOps.ajax.reload();
            });
            initOperaciones();
        }
    }

    /* =========================================================
       Control diario y Diferencias de cobro
       (sin selección ni borrado: son cálculos sobre las ventas cargadas)
       ========================================================= */
    const panelGrids = { conciliacion: null, ajustes: null };
    const panelStarted = {};
    const panelStale = {};
    const panelRoot = name => document.querySelector(`[data-ventas-panel="${name}"]`);
    const panelField = (name, role) => panelRoot(name)?.querySelector(`[data-role="${role}"]`);
    const panelParams = name => ({
        idLocal: C.localId(panelField(name, 'local')),
        desde: panelField(name, 'desde')?.value || '',
        hasta: panelField(name, 'hasta')?.value || ''
    });

    /** Primera vez que se entra a la pestaña: filtros guardados, locales y recién ahí se arma la grilla. */
    async function ensurePanel(name, init, rangoPorDefecto) {
        const root = panelRoot(name);
        if (!root) return;
        if (panelStarted[name]) {
            const g = panelGrids[name];
            if (g) {
                adjustLater(g);
                // Siempre recargar al volver a entrar: una carga en segundo plano puede haber
                // terminado sin marcar la pestaña como «stale» (p. ej. si terminó muy rápido).
                panelStale[name] = false;
                reload(g);
            }
            return;
        }
        panelStarted[name] = true;
        const form = root.querySelector('[data-role="filters"]');
        try {
            const saved = C.filters();
            await C.locales(panelField(name, 'local'), saved.idLocal);
            [['desde', saved.desde], ['hasta', saved.hasta]].forEach(([role, value]) => {
                const input = panelField(name, role);
                if (input && value) input.value = value;
            });
            if (rangoPorDefecto) {
                const hoy = new Date(), antes = new Date(hoy);
                antes.setDate(hoy.getDate() - 30);
                const hasta = panelField(name, 'hasta'), desde = panelField(name, 'desde');
                if (hasta && !hasta.value) hasta.value = C.isoDate(hoy);
                if (desde && !desde.value) desde.value = C.isoDate(antes);
            }
        } finally {
            form?.addEventListener('submit', e => {
                e.preventDefault();
                C.saveFilters({ ...C.filters(), ...panelParams(name) });
                if (panelGrids[name]) panelGrids[name].ajax.reload();
            });
            panelGrids[name] = init();
        }
    }

    /* ---- Control diario ---- */
    function diffCell(v) {
        if (v == null) return muted;
        const n = Number(v);
        const cls = Math.abs(n) < 0.005 ? 'is-ok' : Math.abs(n) <= 100 ? 'is-small' : 'is-bad';
        return `<span class="vx-amount ${cls}">${C.money(n)}</span>`;
    }

    function controlSummaryHtml(r) {
        let notice = '';
        if (!r.HayResumenDiario) {
            notice = `<div class="vx-notice" role="status"><i class="fa fa-info-circle" aria-hidden="true"></i>
                <div><strong>Todavía no hay resumen diario cargado.</strong> Con los tickets ya podés ver el control día a día. Cuando cargues el Excel de resumen diario en «Cargar Excel», también comparamos contra ese total y el cierre Z.</div>
                <button type="button" class="btn btn-sm btn-outline-primary" data-vx-goto="importar">Ir a «Cargar Excel»</button></div>`;
        } else if (!r.DiasConResumen) {
            notice = `<div class="vx-notice" role="status"><i class="fa fa-info-circle" aria-hidden="true"></i>
                <div><strong>No hay resumen diario para estas fechas${C.localId(panelField('conciliacion', 'local')) ? ' y este local' : ''}.</strong> Se muestran los tickets igual. Probá con otras fechas o cargá otro período del resumen.</div></div>`;
        }
        return notice + `<div class="vx-sum">
            ${chip('Días con datos', plural(r.Total || 0, 'día', 'días'))}
            ${chip('Coinciden', plural(r.DiasCoinciden || 0, 'día', 'días'), 'is-ok')}
            ${chip('Con diferencia', plural(r.DiasConDiferencia || 0, 'día', 'días'), r.DiasConDiferencia ? 'is-bad' : '')}
            ${chip('Sin resumen para comparar', plural(r.DiasSinResumen || 0, 'día', 'días'), r.DiasSinResumen ? 'is-warn' : '')}
            ${chip('Suma de tickets', C.money(r.SumaTickets || 0))}
            ${r.DiasSinTickets ? chip('Sin tickets', plural(r.DiasSinTickets, 'día', 'días'), 'is-warn') : ''}
        </div>`;
    }

    function pintarControl(json) {
        const host = el('vxControlSummary');
        if (!host) return;
        const r = json && json.resumen;
        if (!r || !json.recordsTotal) host.innerHTML = '';
        else host.innerHTML = controlSummaryHtml(r);
        if (json && !json.recordsTotal && json.instalado !== false && !json.mensaje) {
            C.state(el('vxControlState'), 'empty', 'No hay ventas cargadas para estas fechas.',
                r && r.HayResumenDiario === false
                    ? 'Probá con otras fechas u otro local. Para comparar necesitás el Excel de ventas por ticket y el resumen diario; los dos se cargan en «Cargar Excel».'
                    : 'Probá con otras fechas u otro local, o cargá el Excel de ventas por ticket en «Cargar Excel».');
        }
    }

    function initControl() {
        const table = el('grd_VentasControl');
        if (!table || typeof w.kyoServerGridAjax !== 'function' || !$.fn.DataTable) return null;
        const filtros = [
            { index: 0, placeholder: 'dd/mm/aaaa' },
            { index: 1, filterType: 'select', fetchDataFunc: optionsLocales },
            { index: 2, placeholder: '>1000' },
            { index: 3, placeholder: '>1000' },
            { index: 4, placeholder: '>1000' },
            { index: 5, placeholder: '>0' },
            {
                index: 6, filterType: 'select',
                fetchDataFunc: async () => ['Conciliado', 'Tolerancia', 'DiferenciaMaterial', 'FaltaDetalle', 'FaltaConsolidado', 'FaltaZ']
                    .map(k => ({ Id: k, Nombre: C.label(k) }))
            }
        ];
        const dinero = { className: 'text-end' };

        return $(table).DataTable({
            processing: true,
            serverSide: true,
            searching: true,
            order: [[0, 'desc']],
            pageLength: 25,
            lengthMenu: LENGTH_MENU,
            language: w.kyoDtLanguageEs || undefined,
            kyoColumnFilterSkip: [],
            kyoColumnFilterColumns: filtros,
            ajax: gridAjax('/Ventas/ConciliacionesGrid', () => panelParams('conciliacion'), el('vxControlState'), pintarControl),
            columns: [
                { data: 'PeriodoDesde', render: dateCell },
                { data: 'LocalNombre', render: (v, type) => (type === 'display' ? C.esc(v) : v) },
                {
                    data: 'TotalDetalle', ...dinero,
                    render: (v, type, row) => {
                        if (type !== 'display') return v;
                        if (v == null) return '<span class="vx-muted">Sin tickets</span>';
                        const n = Number(row.CantidadVentas || 0);
                        return `${C.money(v)}${n ? `<small class="vx-cell-sub">${n.toLocaleString('es-AR')} ${n === 1 ? 'venta' : 'ventas'}</small>` : ''}`;
                    }
                },
                { data: 'TotalSnapshot', ...dinero, render: (v, type) => (type === 'display' ? amount(v) : v) },
                { data: 'TotalCierreZ', ...dinero, render: (v, type) => (type === 'display' ? amount(v) : v) },
                { data: 'DiferenciaDetalleSnapshot', ...dinero, render: (v, type) => (type === 'display' ? diffCell(v) : v) },
                { data: 'Estado', render: (v, type) => (type === 'display' ? C.badge(v) : v) }
            ],
            initComplete: async function () {
                const api = this.api();
                await w.kyoBindColumnFilters(api, { columns: filtros, skipIndexes: [] });
                initGridColumnConfig({
                    gridSelector: '#grd_VentasControl',
                    menuSelector: '#configColumnasMenuVentasControl',
                    storageKey: 'Ventas_Control_Columnas',
                    getLabel: headerLabel
                });
                adjustLater(api);
            }
        });
    }

    /* ---- Diferencias de cobro ---- */
    const fromTickets = x => String(x.Fuente || '').toLowerCase() === 'fuentedetalle';

    function diffAmount(v) {
        if (v == null) return muted;
        const n = Number(v);
        if (Math.abs(n) < 0.005) return C.money(0);
        return `<span class="vx-amount ${n > 0 ? 'is-bad' : 'is-small'}">${C.money(Math.abs(n))}</span><small class="vx-cell-sub">${n > 0 ? 'de menos' : 'de más'}</small>`;
    }

    function diffSummaryHtml(r) {
        return `<div class="vx-sum">
            ${chip('Ventas con diferencia', plural(r.Total || 0, 'venta', 'ventas'))}
            ${chip('Se cobró de menos', C.money(r.CobradoDeMenos || 0), Number(r.CobradoDeMenos) ? 'is-bad' : '')}
            ${chip('Se cobró de más', C.money(r.CobradoDeMas || 0), Number(r.CobradoDeMas) ? 'is-warn' : '')}
            ${chip('De dónde salen', `${plural(r.DesdeTickets || 0, 'del Excel por ticket', 'del Excel por ticket')} · ${plural(r.DesdeResumenDiario || 0, 'del resumen diario', 'del resumen diario')}`)}
        </div>`;
    }

    function pintarAjustes(json) {
        const host = el('vxAjustesSummary');
        if (!host) return;
        const r = json && json.resumen;
        host.innerHTML = r && json.recordsTotal ? diffSummaryHtml(r) : '';
        if (json && !json.recordsTotal && json.instalado !== false && !json.mensaje) {
            C.state(el('vxAjustesState'), 'empty', 'No hay diferencias de cobro para estos filtros.',
                'Si cobraste todo al precio original, no aparece nada. Probá con otras fechas u otro local.');
        }
    }

    /** Panel de la fila desplegable: importes, motivo y de dónde sale la diferencia. */
    function diffDetailHtml(x) {
        const line = (label, value) => `<div class="vx-op-line"><span>${C.esc(label)}</span><strong>${value}</strong></div>`;
        const n = Number(x.Diferencia || 0);
        const text = Math.abs(n) < 0.005 ? 'No hay diferencia.'
            : `Se cobró ${C.money(Math.abs(n))} ${n > 0 ? 'menos' : 'más'} de lo que correspondía.`;
        const fila = x.NumeroFilaOrigen != null ? `, fila ${Number(x.NumeroFilaOrigen)}` : '';
        const origin = fromTickets(x) ? `Excel de ventas por ticket${fila}` : `Resumen diario, hoja CONTROL $1${fila}`;
        const money = [
            x.TotalVenta != null ? line('Total de la venta', C.money(x.TotalVenta)) : '',
            x.Descuento != null ? line('Descuento', C.money(x.Descuento)) : '',
            line(fromTickets(x) ? 'Precio original (total menos descuento)' : 'Precio original', amount(x.ValorOriginal)),
            line('Cobrado', amount(x.ValorCobrado)),
            line('Diferencia', amount(x.Diferencia == null ? null : Math.abs(n)))
        ].join('');
        const pct = x.Porcentaje == null ? null : Number(x.Porcentaje) * (Math.abs(Number(x.Porcentaje)) <= 1 ? 100 : 1);
        const extra = [
            ['Motivo', x.MotivoTexto],
            ['Por qué se clasificó así', x.ReglaTexto],
            ['De dónde sale', origin],
            ['Porcentaje', pct != null ? `${pct.toLocaleString('es-AR', { maximumFractionDigits: 2 })} %` : '']
        ].filter(([, v]) => v).map(([k, v]) => `<div><dt>${C.esc(k)}</dt><dd>${C.esc(v)}</dd></div>`).join('');
        return `<div class="vx-op-panel">
            <div class="vx-op-head">
                <div class="vx-op-head-title"><strong>Venta N° ${C.esc(x.IdVentaOrigen || '—')}</strong>${C.badge(x.Estado)}</div>
                ${x.IdOperacion ? `<a class="btn btn-sm btn-outline-primary" href="/Ventas/Detalle/${Number(x.IdOperacion)}"><i class="fa fa-external-link" aria-hidden="true"></i> Ver la venta</a>` : ''}
            </div>
            <div class="vx-op-grid">
                <section class="vx-op-box vx-op-box--money"><h3><i class="fa fa-usd" aria-hidden="true"></i> Importes</h3>${money}
                    <p class="vx-op-note${Math.abs(n) < 0.005 ? ' vx-op-note--ok' : ' vx-op-note--warn'}">${C.esc(text)}</p></section>
                <section class="vx-op-box"><h3><i class="fa fa-file-text-o" aria-hidden="true"></i> Por qué</h3><dl class="vx-op-dl">${extra}</dl>
                    ${x.IdOperacion ? '' : '<p class="vx-op-note">Esta venta no está en ningún Excel de ventas por ticket cargado, por eso no se puede abrir.</p>'}</section>
            </div></div>`;
    }

    function toggleDiff(tr) {
        const grid = panelGrids.ajustes;
        if (!grid) return;
        const row = grid.row(tr);
        const x = row.data();
        if (!x) return;
        if (row.child.isShown()) { closeChild(row); return; }
        grid.rows().every(function () { if (this.child.isShown()) closeChild(this); });
        const host = document.createElement('div');
        host.className = 'vx-op-child-inner';
        host.innerHTML = diffDetailHtml(x);
        row.child($(host), 'vx-op-child').show();
        $(tr).addClass('shown');
        $(tr).find('[data-op-expand]').attr('aria-expanded', 'true');
        fitChild(host);
    }

    function initAjustes() {
        const table = el('grd_VentasAjustes');
        if (!table || typeof w.kyoServerGridAjax !== 'function' || !$.fn.DataTable) return null;
        const filtros = [
            { index: 1, placeholder: 'dd/mm/aaaa' },
            { index: 2, filterType: 'select', fetchDataFunc: optionsLocales },
            { index: 5, placeholder: '>1000' },
            { index: 6, placeholder: '>1000' },
            { index: 7, placeholder: '>100' },
            {
                index: 8, filterType: 'select',
                fetchDataFunc: async () => ['Revisar', 'Clasificado'].map(k => ({ Id: k, Nombre: C.label(k) }))
            }
        ];
        const dinero = { className: 'text-end' };

        const grid = $(table).DataTable({
            processing: true,
            serverSide: true,
            searching: true,
            order: [[1, 'desc']],
            pageLength: 25,
            lengthMenu: LENGTH_MENU,
            language: w.kyoDtLanguageEs || undefined,
            columnDefs: [{ targets: 0, className: 'rp-col-acciones', width: '1%', orderable: false }],
            kyoColumnFilterSkip: [0],
            kyoColumnFilterColumns: filtros,
            ajax: gridAjax('/Ventas/AjustesGrid', () => panelParams('ajustes'), el('vxAjustesState'), pintarAjustes),
            columns: [
                {
                    data: null, defaultContent: '', title: '', orderable: false, searchable: false, className: 'text-center rp-col-acciones',
                    render: (v, type) => (type === 'display'
                        ? `<div class="rp-row-actions"><button type="button" class="btn btn-sm rp-act rp-act-view vx-op-expand" data-op-expand aria-expanded="false" title="Ver el detalle"><i class="fa fa-chevron-down"></i></button></div>`
                        : '')
                },
                { data: 'Fecha', render: dateCell },
                { data: 'LocalNombre', render: (v, type) => (type === 'display' ? C.esc(v || '—') : v) },
                {
                    data: 'IdVentaOrigen',
                    render: (v, type, row) => {
                        if (type !== 'display') return v;
                        return row.IdOperacion
                            ? `<a href="/Ventas/Detalle/${Number(row.IdOperacion)}" title="Abrir la venta">${C.esc(v || '—')}</a>`
                            : C.esc(v || '—');
                    }
                },
                {
                    data: 'MotivoTexto',
                    render: (v, type, row) => {
                        if (type !== 'display') return v;
                        const regla = row.ReglaTexto ? C.esc(row.ReglaTexto) + ' · ' : '';
                        return `${C.esc(v || 'Sin motivo anotado')}<small class="vx-cell-sub">${regla}${fromTickets(row) ? 'Excel por ticket' : 'Resumen diario (CONTROL $1)'}</small>`;
                    }
                },
                { data: 'ValorOriginal', ...dinero, render: (v, type) => (type === 'display' ? amount(v) : v) },
                { data: 'ValorCobrado', ...dinero, render: (v, type) => (type === 'display' ? amount(v) : v) },
                { data: 'Diferencia', ...dinero, render: (v, type) => (type === 'display' ? diffAmount(v) : v) },
                { data: 'Estado', render: (v, type) => (type === 'display' ? C.badge(v) : v) }
            ],
            initComplete: async function () {
                const api = this.api();
                await w.kyoBindColumnFilters(api, { columns: filtros, skipIndexes: [0] });
                initGridColumnConfig({
                    gridSelector: '#grd_VentasAjustes',
                    menuSelector: '#configColumnasMenuVentasAjustes',
                    storageKey: 'Ventas_Ajustes_Columnas',
                    getLabel: headerLabel
                });
                adjustLater(api);
            }
        });

        // Se despliega con la flecha o tocando la fila (si no se está seleccionando texto ni se tocó un link).
        $(table).on('click', 'tbody tr', function (e) {
            if ($(this).find('td.vx-op-child').length) return;
            if ($(e.target).closest('a').length) return;
            if (!$(e.target).closest('[data-op-expand]').length && String(w.getSelection?.() || '')) return;
            toggleDiff(this);
        });
        return grid;
    }

    /* =========================================================
       Borrado masivo (botón flotante de site-grid-bulk.js)
       ========================================================= */
    const bulk = w.KyoBulkSelect && w.KyoBulkSelect.grids;
    if (bulk) {
        bulk['#grd_VentasArchivos'] = {
            deleteMasivoUrl: '/Ventas/EliminarImportacionesMasivo',
            entity: 'archivo',
            confirmMsg: '¿Eliminar {n} {entidad} seleccionado(s)? Se borran todas sus ventas, resúmenes y avisos. Esto no se puede deshacer.',
            onDeleted: datosCambiaron
        };
        bulk['#grd_VentasOperaciones'] = {
            deleteMasivoUrl: '/Ventas/EliminarOperacionesMasivo',
            entity: 'venta',
            confirmMsg: '¿Eliminar {n} {entidad} seleccionada(s)? Se borran sus pagos y avisos; los archivos siguen cargados. Esto no se puede deshacer.',
            onDeleted: datosCambiaron
        };
    }

    /* =========================================================
       Eventos
       ========================================================= */
    // El Resumen avisa cada vez que cambian sus filtros o se vuelve a la pestaña.
    w.addEventListener('vx:archivos-recargar', () => {
        const primera = !gridArchivos;   // al armarse la grilla ya pide sus datos
        if (!initArchivos()) return;
        if (!primera) gridArchivos.ajax.reload();
    });

    w.addEventListener('vx:datos-cambiaron', () => {
        reload(gridArchivos);
        reload(gridOps);
        // Control diario y Diferencias de cobro se recalculan al volver a entrar si ahora están ocultos.
        Object.keys(panelGrids).forEach(name => {
            const g = panelGrids[name];
            if (!g) return;
            if (panelRoot(name)?.hidden) panelStale[name] = true;
            else reload(g);
        });
    });
    w.addEventListener('kyo:ventas-importadas', () => w.dispatchEvent(new CustomEvent('vx:datos-cambiaron')));

    w.addEventListener('vx:section', ev => {
        const name = ev.detail?.name;
        if (name === 'operaciones') ensureOperaciones();
        if (name === 'conciliacion') ensurePanel('conciliacion', initControl, true);
        if (name === 'ajustes') ensurePanel('ajustes', initAjustes, false);
        if (name === 'dashboard' && gridArchivos) adjustLater(gridArchivos);
    });

    document.addEventListener('DOMContentLoaded', () => {
        const root = opsRoot();
        if (root && !root.hidden) ensureOperaciones();
        const control = panelRoot('conciliacion');
        if (control && !control.hidden) ensurePanel('conciliacion', initControl, true);
        const ajustes = panelRoot('ajustes');
        if (ajustes && !ajustes.hidden) ensurePanel('ajustes', initAjustes, false);
    });
})(window);
