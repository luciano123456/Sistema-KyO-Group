/**
 * Selección múltiple + eliminación masiva en DataTables.
 * Click = una fila | Ctrl/Cmd = toggle | Shift = rango.
 * FAB "Eliminar (N)" al seleccionar.
 *
 * Config por tabla (data-* o registro KYO_BULK_GRIDS):
 *   data-dt-row-select="multi" | "single" | "off"
 *   data-bulk-delete-url="/Entidad/Eliminar"
 *   data-bulk-delete-masivo="/Entidad/EliminarMasivo"
 *   data-bulk-entity="insumo"
 *   data-bulk-method="DELETE" | "POST"
 */
(function (w, $) {
    if (!$) return;

    const INTERACTIVE_SEL = [
        'button', 'a', 'input', 'select', 'textarea', 'label',
        '.rp-row-actions', '.btn', '.dropdown-menu', '.btn-ico',
        '.vp-edit', '.vp-accept', '.vp-cancel', '.select2-container',
        '.icon-btn'
    ].join(',');

    const SEL_CLASSES = ['dt-row-selected', 'selected', 'seleccionada', 'row-selected'];

    /** Grillas conocidas (Index) — se pueden sobrescribir con data-* */
    const KYO_BULK_GRIDS = {
        '#grd_Insumos': {
            deleteUrl: '/Insumos/Eliminar',
            entity: 'insumo',
            onDeleted: function () {
                if (typeof aplicarFiltrosInsumos === 'function') aplicarFiltrosInsumos();
                else if (w.gridInsumos) kyoGridReload(w.gridInsumos);
            }
        },
        '#grd_Proveedores': {
            deleteUrl: '/Proveedores/Eliminar',
            entity: 'proveedor',
            onDeleted: function () {
                if (typeof listaProveedores === 'function') listaProveedores();
                else if (w.gridProveedores) kyoGridReload(w.gridProveedores);
            }
        },
        '#grd_InsumosProveedor': {
            deleteMasivoUrl: '/ProveedoresInsumos/EliminarMasivo',
            deleteUrl: '/ProveedoresInsumos/Eliminar',
            entity: 'insumo de proveedor',
            onDeleted: function () {
                if (typeof aplicarFiltros === 'function') aplicarFiltros();
                else if (w.gridInsumos) kyoGridReload(w.gridInsumos);
            }
        },
        '#grd_Recetas': {
            deleteUrl: '/Recetas/Eliminar',
            entity: 'receta',
            onDeleted: function () {
                if (typeof aplicarFiltros === 'function') aplicarFiltros();
                else if (w.gridRecetas) kyoGridReload(w.gridRecetas);
            }
        },
        '#grd_SubRecetas': {
            deleteUrl: '/SubRecetas/Eliminar',
            entity: 'subreceta',
            onDeleted: function () {
                if (typeof aplicarFiltros === 'function') aplicarFiltros();
                else if (w.gridSubRecetas) kyoGridReload(w.gridSubRecetas);
            }
        },
        '#grd_OrdenesCompra': {
            deleteUrl: '/OrdenesCompras/Eliminar',
            entity: 'orden de compra',
            onDeleted: function () {
                if (typeof aplicarFiltrosOC === 'function') aplicarFiltrosOC();
                else if (w.gridOrdenes) kyoGridReload(w.gridOrdenes);
            }
        },
        '#grd_Compras': {
            deleteUrl: '/Compras/Eliminar',
            entity: 'compra',
            onDeleted: function () {
                if (typeof aplicarFiltrosCompras === 'function') aplicarFiltrosCompras();
                else if (w.gridCompras) kyoGridReload(w.gridCompras);
            }
        },
        '#grd_Usuarios': {
            deleteUrl: '/Usuarios/Eliminar',
            entity: 'usuario',
            onDeleted: function () {
                if (typeof listaUsuarios === 'function') listaUsuarios();
                else if (w.gridUsuarios) kyoGridReload(w.gridUsuarios);
            }
        },
        '#grd_RankingVentas': {
            deleteUrl: '/RankingVentas/Eliminar',
            method: 'POST',
            bodyMode: 'jsonId',
            entity: 'importación',
            onDeleted: function () {
                if (w.gridRankingVentas && typeof kyoGridReload === 'function') kyoGridReload(w.gridRankingVentas);
                if (typeof cargarKpis === 'function') cargarKpis();
            }
        }
    };

    const stateByTable = new WeakMap();

    function authHdrs() {
        if (typeof authHeaders === 'function') return authHeaders();
        const t = w.token
            || (typeof token !== 'undefined' ? token : null)
            || localStorage.getItem('JwtToken')
            || localStorage.getItem('token')
            || '';
        const h = { Accept: 'application/json', 'Content-Type': 'application/json' };
        if (t) h.Authorization = 'Bearer ' + t;
        return h;
    }

    function ensureBulkBar() {
        let bar = document.getElementById('kyoBulkBar');
        if (bar) return bar;
        bar = document.createElement('div');
        bar.id = 'kyoBulkBar';
        bar.className = 'kyo-bulk-bar';
        bar.setAttribute('role', 'toolbar');
        bar.setAttribute('aria-label', 'Acciones sobre selección');
        document.body.appendChild(bar);
        return bar;
    }

    function ensureFab() {
        let fab = document.getElementById('kyoBulkDeleteFab');
        if (fab) return fab;
        fab = document.createElement('button');
        fab.id = 'kyoBulkDeleteFab';
        fab.type = 'button';
        fab.className = 'kyo-bulk-fab';
        fab.setAttribute('aria-label', 'Eliminar seleccionados');
        fab.innerHTML = '<i class="fa fa-trash" aria-hidden="true"></i><span class="kyo-bulk-fab__label">Eliminar</span><span class="kyo-bulk-fab__count">(0)</span>';
        fab.hidden = true;
        // Al final de la barra: Ajustar precios queda a la izquierda de Eliminar
        ensureBulkBar().appendChild(fab);
        fab.addEventListener('click', onFabClick);
        return fab;
    }

    function getActiveBulkState() {
        let found = null;
        document.querySelectorAll('table.dataTable, table.dt-dark').forEach((table) => {
            const st = stateByTable.get(table);
            if (st && st.selected.size > 0) found = st;
        });
        return found;
    }

    function syncBulkBarVisibility() {
        const bar = document.getElementById('kyoBulkBar');
        if (!bar) return;
        const any = !!bar.querySelector('.kyo-bulk-fab.is-visible, #fabEliminarPI.show-fab');
        bar.classList.toggle('is-active', any);
    }

    // Exponer para que otras pantallas (p.ej. ajuste masivo) usen la misma barra
    w.KyoBulkBar = { ensure: ensureBulkBar, sync: syncBulkBarVisibility };

    function updateFab(st) {
        const fab = ensureFab();
        const active = st && st.selected.size > 0 ? st : getActiveBulkState();
        const cfg = active && (active.config || resolveConfig(active.table));
        const canDelete = !!(cfg && (cfg.deleteUrl || cfg.deleteMasivoUrl));
        if (!active || active.selected.size === 0 || !canDelete) {
            fab.classList.remove('is-visible');
            fab.hidden = true;
            fab.dataset.tableId = '';
            syncBulkBarVisibility();
            return;
        }
        const n = active.selected.size;
        fab.querySelector('.kyo-bulk-fab__count').textContent = '(' + n + ')';
        fab.dataset.tableId = active.table.id || '';
        fab.hidden = false;
        fab.classList.add('is-visible');
        syncBulkBarVisibility();
    }

    function rowIdFromData(data) {
        if (!data) return '';
        const id = data.Id ?? data.id;
        return id == null || id === '' ? '' : String(id);
    }

    function rowDisplayName(data) {
        if (!data) return '';
        const nombre = data.Nombre ?? data.nombre ?? data.Proveedor ?? data.proveedor
            ?? data.Descripcion ?? data.descripcion ?? data.Titulo ?? data.titulo
            ?? data.NombreArchivo ?? (data.IdVenta ? 'Venta ' + data.IdVenta : '') ?? '';
        return String(nombre || '').trim();
    }

    function rememberLabel(st, id, data) {
        if (!st.labels) st.labels = new Map();
        const nombre = rowDisplayName(data);
        st.labels.set(String(id), nombre ? `${nombre} (#${id})` : `#${id}`);
    }

    function labelFor(st, id) {
        const key = String(id);
        if (st.labels && st.labels.has(key)) return st.labels.get(key);
        const dt = st.dt || getDt(st.table);
        if (dt) {
            let found = '';
            dt.rows().every(function () {
                const data = this.data();
                if (rowIdFromData(data) === key) found = rowDisplayName(data);
            });
            if (found) return `${found} (#${id})`;
        }
        return `#${id}`;
    }

    // total: cantidad real de fallas cuando el backend solo envió las primeras (borrado masivo de miles)
    function textoFallas(failed, okCount, total) {
        const n = Math.max(failed.length, Number(total) || 0);
        let detalle = failed.map((f) => `${f.label}: ${f.motivo}`).join('\n');
        if (n > failed.length) detalle += `\n… y ${n - failed.length} más.`;
        if (!okCount)
            return `No se pudo eliminar ninguno de los seleccionados.\n${detalle}`;
        return `Se eliminaron ${okCount}. No se pudieron eliminar ${n}.\n${detalle}`;
    }

    function avisarFallas(failed, okCount, total) {
        const texto = textoFallas(failed, okCount, total);
        const ms = Math.min(20000, 6000 + failed.length * 1200);
        if (typeof KyoToast !== 'undefined' && KyoToast.show)
            KyoToast.show(okCount ? 'warn' : 'error', texto, { duration: ms });
        else if (!okCount && typeof errorModal === 'function')
            errorModal(texto);
        else if (typeof advertenciaModal === 'function')
            advertenciaModal(texto);
    }

    function motivoRespuesta(j, fallback) {
        return (j && (j.mensaje || j.Mensaje)) || fallback || 'No se pudo eliminar.';
    }

    function getDt(table) {
        if (!$.fn.dataTable || !$.fn.dataTable.isDataTable(table)) return null;
        return $(table).DataTable();
    }

    function clearClasses(tr) {
        if (!tr) return;
        SEL_CLASSES.forEach((c) => tr.classList.remove(c));
    }

    function applyClasses(tr) {
        if (!tr) return;
        tr.classList.add('dt-row-selected', 'selected', 'row-selected');
    }

    function syncVisual(st) {
        const dt = st.dt || getDt(st.table);
        if (!dt) return;
        dt.rows({ page: 'current' }).every(function () {
            const id = rowIdFromData(this.data());
            const tr = this.node();
            if (!tr) return;
            if (id && st.selected.has(id)) applyClasses(tr);
            else clearClasses(tr);
        });
        updateFab(st);
        document.dispatchEvent(new CustomEvent('kyoBulkSelectionChanged', {
            detail: {
                tableId: st.table.id || '',
                ids: Array.from(st.selected)
            }
        }));
    }

    function resolveConfig(table) {
        const idSel = table.id ? '#' + table.id : '';
        const preset = (idSel && KYO_BULK_GRIDS[idSel]) ? { ...KYO_BULK_GRIDS[idSel] } : {};
        const ds = table.dataset || {};
        if (ds.bulkDeleteUrl) preset.deleteUrl = ds.bulkDeleteUrl;
        if (ds.bulkDeleteMasivo) preset.deleteMasivoUrl = ds.bulkDeleteMasivo;
        if (ds.bulkEntity) preset.entity = ds.bulkEntity;
        if (ds.bulkMethod) preset.method = ds.bulkMethod;
        return preset;
    }

    function getMode(table) {
        const raw = (table.getAttribute('data-dt-row-select') || '').toLowerCase();
        if (raw === 'off' || raw === 'none') return 'off';
        if (raw === 'single') return 'single';
        if (raw === 'multi') return 'multi';
        // Por defecto: multi si hay config de delete, si no single
        const cfg = resolveConfig(table);
        if (cfg.deleteUrl || cfg.deleteMasivoUrl) return 'multi';
        return 'single';
    }

    function isSelectable(table) {
        if (!table) return false;
        if (getMode(table) === 'off') return false;
        return table.classList.contains('dataTable')
            || table.classList.contains('dt-dark')
            || ($.fn.dataTable && $.fn.dataTable.isDataTable(table));
    }

    function ensureState(table) {
        let st = stateByTable.get(table);
        if (st) return st;
        st = {
            table,
            selected: new Set(),
            labels: new Map(),
            lastIndex: null,
            dt: null,
            config: resolveConfig(table),
            mode: getMode(table)
        };
        stateByTable.set(table, st);
        return st;
    }

    function handleRowClick(e) {
        const tr = e.currentTarget;
        const table = tr.closest('table');
        if (!isSelectable(table)) return;
        if ($(e.target).closest(INTERACTIVE_SEL).length) return;

        const st = ensureState(table);
        st.mode = getMode(table);
        st.config = resolveConfig(table);
        if (st.mode === 'off') return;

        const dt = getDt(table);
        st.dt = dt;
        if (!dt) {
            // Sin DataTable: toggle simple
            if (st.mode === 'multi' && (e.ctrlKey || e.metaKey)) {
                if (tr.classList.contains('dt-row-selected')) clearClasses(tr);
                else applyClasses(tr);
            } else {
                table.querySelectorAll('tbody tr').forEach((r) => clearClasses(r));
                applyClasses(tr);
            }
            return;
        }

        const row = dt.row(tr);
        const data = row.data();
        const id = rowIdFromData(data);
        if (!id) return;
        if (!st.labels) st.labels = new Map();

        const nodes = Array.from(dt.rows({ order: 'applied', search: 'applied' }).nodes());
        const currentIndex = nodes.indexOf(tr);

        if (st.mode === 'single') {
            st.selected.clear();
            st.labels.clear();
            st.selected.add(id);
            rememberLabel(st, id, data);
            st.lastIndex = currentIndex;
        } else if (e.shiftKey && st.lastIndex != null) {
            const start = Math.min(st.lastIndex, currentIndex);
            const end = Math.max(st.lastIndex, currentIndex);
            st.selected.clear();
            st.labels.clear();
            for (let i = start; i <= end; i++) {
                const rowData = dt.row(nodes[i]).data();
                const rid = rowIdFromData(rowData);
                if (!rid) continue;
                st.selected.add(rid);
                rememberLabel(st, rid, rowData);
            }
        } else if (e.ctrlKey || e.metaKey) {
            if (st.selected.has(id)) {
                st.selected.delete(id);
                st.labels.delete(id);
            } else {
                st.selected.add(id);
                rememberLabel(st, id, data);
            }
            st.lastIndex = currentIndex;
        } else {
            st.selected.clear();
            st.labels.clear();
            st.selected.add(id);
            rememberLabel(st, id, data);
            st.lastIndex = currentIndex;
        }

        syncVisual(st);
    }

    function bindTable(table) {
        if (!table || table.dataset.kyoBulkBound) return;
        table.dataset.kyoBulkBound = '1';
        ensureState(table);
        $(table).on('click.kyoBulk', 'tbody tr', handleRowClick);

        if ($.fn.dataTable && $.fn.dataTable.isDataTable(table)) {
            const dt = $(table).DataTable();
            const st = ensureState(table);
            st.dt = dt;
            dt.on('draw.kyoBulk', function () {
                syncVisual(st);
            });
        }
    }

    function scanTables(root) {
        (root || document).querySelectorAll('table.dataTable, table.dt-dark').forEach(bindTable);
    }

    async function deleteOne(cfg, id, cascade) {
        const method = (cfg.method || 'DELETE').toUpperCase();
        const headers = authHdrs();

        if (cfg.bodyMode === 'jsonId') {
            const r = await fetch(cfg.deleteUrl, {
                method: method === 'DELETE' ? 'POST' : method,
                headers,
                body: JSON.stringify({ Id: Number(id) })
            });
            if (!r.ok) throw new Error(await r.text().catch(() => 'Error al eliminar'));
            return r.json();
        }

        let url = cfg.deleteUrl || '';
        const sep = url.includes('?') ? '&' : '?';
        if (!/[?&]id=/i.test(url)) url += `${sep}id=${encodeURIComponent(id)}`;
        if (cascade) url += (url.includes('?') ? '&' : '?') + 'cascade=true';

        const r = await fetch(url, { method, headers });
        if (!r.ok) throw new Error(await r.text().catch(() => 'Error al eliminar'));
        return r.json();
    }

    function needsCascade(j) {
        return (j?.tipo === 'relacion' || j?.Tipo === 'relacion')
            || (Array.isArray(j?.dependencias) && j.dependencias.length > 0)
            || (Array.isArray(j?.Dependencias) && j.Dependencias.length > 0);
    }

    let bulkDeleteBusy = false;
    let eliminandoVisible = false;

    function setFabBusy(busy) {
        const fab = document.getElementById('kyoBulkDeleteFab');
        if (!fab) return;
        fab.disabled = !!busy;
        fab.classList.toggle('is-busy', !!busy);
        fab.setAttribute('aria-busy', busy ? 'true' : 'false');
    }

    function textoEliminando(done, total, masivo) {
        if (masivo) return total > 1 ? `Eliminando ${total} registros…` : 'Eliminando…';
        if (total > 1) return `Eliminando ${done} de ${total}…`;
        return 'Eliminando…';
    }

    function beginEliminando(done, total, masivo) {
        const msg = textoEliminando(done, total, masivo);
        const hint = 'No cierres esta pantalla';
        if (!eliminandoVisible) {
            if (typeof kyoShowTableLoading === 'function') kyoShowTableLoading(msg, hint);
            eliminandoVisible = true;
        } else if (typeof kyoSetTableLoadingMessage === 'function') {
            kyoSetTableLoadingMessage(msg, hint);
        }
        setFabBusy(true);
    }

    function pauseEliminando() {
        if (!eliminandoVisible) return;
        if (typeof kyoHideTableLoading === 'function') kyoHideTableLoading();
        eliminandoVisible = false;
    }

    function endEliminando() {
        pauseEliminando();
        setFabBusy(false);
    }

    async function onFabClick() {
        if (bulkDeleteBusy) return;
        const st = getActiveBulkState();
        if (!st || st.selected.size === 0) return;

        const cfg = st.config || resolveConfig(st.table);
        if (!cfg.deleteUrl && !cfg.deleteMasivoUrl) {
            if (typeof advertenciaModal === 'function')
                advertenciaModal('Esta grilla no permite eliminación masiva.');
            return;
        }

        const ids = Array.from(st.selected).map(Number).filter((x) => !Number.isNaN(x));
        if (ids.length === 0) return;

        const entity = cfg.entity || 'registro';
        const plural = ids.length === 1 ? entity : (entity.endsWith('s') ? entity : entity + 's');
        // confirmMsg permite avisar de efectos colaterales ({n} = cantidad, {entidad} = nombre ya pluralizado)
        const textoConfirmar = cfg.confirmMsg
            ? String(cfg.confirmMsg).replace(/\{n\}/g, ids.length).replace(/\{entidad\}/g, plural)
            : `¿Eliminar ${ids.length} ${plural} seleccionado(s)?`;
        const ok = await (typeof confirmarModal === 'function'
            ? confirmarModal(textoConfirmar, {
                title: 'Eliminar',
                okText: 'Sí, eliminar',
                cancelText: 'Cancelar'
            })
            : Promise.resolve(window.confirm(`¿Eliminar ${ids.length}?`)));
        if (!ok) return;

        bulkDeleteBusy = true;
        try {
            let partialWarn = false;
            if (cfg.deleteMasivoUrl) {
                beginEliminando(ids.length, ids.length, true);
                const postMasivo = async (payload) => {
                    const res = await fetch(cfg.deleteMasivoUrl, {
                        method: 'POST',
                        headers: authHdrs(),
                        body: JSON.stringify(payload)
                    });
                    const j = await res.json().catch(() => null);
                    if (!res.ok) throw new Error(j?.mensaje || j?.Mensaje || 'No se pudo eliminar.');
                    if (j?.valor !== true && j?.Valor !== true && j?.ok !== true) {
                        throw new Error(j?.mensaje || j?.Mensaje || 'La operación no pudo completarse.');
                    }
                    // Borrado parcial: el backend informa cuáles no se pudieron eliminar y por qué.
                    const lista = Array.isArray(j?.fallidos) ? j.fallidos : (Array.isArray(j?.Fallidos) ? j.Fallidos : []);
                    const fallidos = lista.map((f) => ({
                        id: f.id ?? f.Id,
                        label: f.etiqueta || f.Etiqueta || `#${f.id ?? f.Id}`,
                        motivo: f.motivo || f.Motivo || 'No se pudo eliminar.'
                    }));
                    return {
                        eliminados: Number(j.eliminados ?? j.Eliminados) || 0,
                        fallidos,
                        total: Math.max(fallidos.length, Number(j.totalFallidos ?? j.TotalFallidos) || 0),
                        bloqueados: (j.bloqueadosIds || j.BloqueadosIds || []).map(Number),
                        lineasCompra: Number(j.lineasCompra ?? j.LineasCompra) || 0
                    };
                };

                const r1 = await postMasivo({ ids });
                let eliminados = r1.eliminados;
                let fallidos = r1.fallidos;
                let totalFallas = r1.total;

                // Los que quedaron solo por tener compras: se ofrece eliminarlos en cascada.
                if (r1.bloqueados.length) {
                    pauseEliminando();
                    const n = r1.bloqueados.length;
                    const entidad = cfg.entity || 'registro';
                    const mensaje = `Se eliminaron ${eliminados}. Quedan ${n} ${entidad}${n === 1 ? '' : 's'} que tienen movimientos asociados (compras). ¿Querés eliminarlos igual, en cascada?`;
                    const dependencias = [
                        { entidad: 'Líneas de compras', cantidad: r1.lineasCompra, detalle: 'Se eliminan del detalle de las compras que usan estos ítems' },
                        { entidad: 'Vínculos con insumos', detalle: 'Se eliminan junto con cada ítem' },
                        { entidad: 'Órdenes de compra', detalle: 'Las líneas que los usan quedan sin lista asociada' }
                    ];
                    const aceptar = typeof kyoConfirmarCascada === 'function'
                        ? await kyoConfirmarCascada({
                            titulo: 'Registros con compras asociadas',
                            mensaje,
                            dependencias,
                            labelSi: `Sí, eliminar los ${n} en cascada`,
                            subSi: 'Borra los ítems y sus líneas de compras',
                            labelNo: 'No, conservarlos',
                            subNo: 'Quedan sin modificar'
                        })
                        : window.confirm(mensaje);

                    if (aceptar) {
                        beginEliminando(n, n, true);
                        const r2 = await postMasivo({ ids: r1.bloqueados, cascade: true });
                        eliminados += r2.eliminados;
                        const resueltos = new Set(r1.bloqueados);
                        fallidos = fallidos.filter((f) => !resueltos.has(Number(f.id))).concat(r2.fallidos);
                        totalFallas = Math.max(0, r1.total - n) + r2.total;
                    }
                }

                if (fallidos.length || totalFallas) {
                    partialWarn = true;
                    avisarFallas(fallidos, eliminados, totalFallas);
                }
            } else {
                let okCount = 0;
                const failed = [];
                const blocked = [];
                let paso = 0;

                for (const id of ids) {
                    paso += 1;
                    beginEliminando(paso, ids.length, false);
                    const label = labelFor(st, id);
                    let j;
                    try {
                        j = await deleteOne(cfg, id, false);
                    } catch (e) {
                        failed.push({ id, label, motivo: e.message || 'Error al eliminar' });
                        continue;
                    }
                    if (j?.valor || j?.Valor || j?.ok) {
                        okCount++;
                        continue;
                    }
                    const cascadeOk = j?.cascadeDisponible === true || j?.CascadeDisponible === true;
                    if (needsCascade(j) && cascadeOk) {
                        blocked.push({ id, label, j });
                    } else {
                        failed.push({ id, label, motivo: motivoRespuesta(j) });
                    }
                }

                if (blocked.length) {
                    pauseEliminando();
                    const entity = cfg.entity || 'registro';
                    const plural = blocked.length === 1
                        ? entity
                        : (/[aeiouáéíóú]$/i.test(entity) ? entity + 's' : entity + 'es');
                    const encabezado = blocked.length === 1
                        ? (blocked[0].j.mensaje || blocked[0].j.Mensaje || 'Tiene registros asociados.')
                        : `No se pueden eliminar ${blocked.length} ${plural} porque tienen registros asociados.`;
                    const aceptar = typeof kyoConfirmarCascada === 'function'
                        ? await kyoConfirmarCascada({
                            titulo: 'Registros asociados',
                            mensaje: encabezado + ' ¿Eliminar en cascada los restantes seleccionados?',
                            grupos: blocked.map((b) => ({
                                titulo: b.label,
                                dependencias: b.j.dependencias || b.j.Dependencias || []
                            }))
                        })
                        : window.confirm('¿Eliminar en cascada?');
                    if (aceptar) {
                        let cascada = 0;
                        for (const b of blocked) {
                            cascada += 1;
                            beginEliminando(cascada, blocked.length, false);
                            try {
                                const j = await deleteOne(cfg, b.id, true);
                                if (j?.valor || j?.Valor || j?.ok) okCount++;
                                else failed.push({ id: b.id, label: b.label, motivo: motivoRespuesta(j, 'No se pudo eliminar en cascada.') });
                            } catch (e) {
                                failed.push({ id: b.id, label: b.label, motivo: e.message || 'Error al eliminar en cascada' });
                            }
                        }
                    } else if (okCount > 0 && failed.length === 0) {
                        partialWarn = true;
                        if (typeof advertenciaModal === 'function')
                            advertenciaModal(`Se eliminaron ${okCount} sin registros asociados. No se modificaron los que tienen dependencias.`);
                    } else if (okCount === 0 && failed.length === 0) {
                        return;
                    }
                }

                if (failed.length) {
                    partialWarn = true;
                    avisarFallas(failed, okCount);
                }
            }

            st.selected.clear();
            if (st.labels) st.labels.clear();
            st.lastIndex = null;
            syncVisual(st);
            updateFab(null);

            if (typeof cfg.onDeleted === 'function') await cfg.onDeleted();
            else if (st.dt) {
                if (typeof kyoGridReload === 'function') kyoGridReload(st.dt);
                else st.dt.ajax.reload(null, false);
            }

            if (!partialWarn && typeof exitoModal === 'function')
                exitoModal('Eliminados correctamente.');
        } catch (err) {
            console.error(err);
            if (typeof errorModal === 'function') errorModal(err.message || 'No se pudo eliminar.');
        } finally {
            endEliminando();
            bulkDeleteBusy = false;
        }
    }

    $(document).ready(function () {
        ensureFab();
        scanTables();

        if (typeof MutationObserver !== 'undefined') {
            const obs = new MutationObserver((muts) => {
                muts.forEach((m) => {
                    m.addedNodes.forEach((node) => {
                        if (node.nodeType !== 1) return;
                        if (node.matches?.('table.dataTable, table.dt-dark')) bindTable(node);
                        else scanTables(node);
                    });
                });
            });
            obs.observe(document.body, { childList: true, subtree: true });
        }
    });

    if ($.fn.dataTable && !$.fn.dataTable.ext._kyoBulkInit) {
        $.fn.dataTable.ext._kyoBulkInit = true;
        $(document).on('init.dt', function (_e, settings) {
            bindTable(settings.nTable);
            const st = ensureState(settings.nTable);
            st.dt = $(settings.nTable).DataTable();
            st.config = resolveConfig(settings.nTable);
            st.mode = getMode(settings.nTable);
        });
    }

    w.KyoBulkSelect = {
        grids: KYO_BULK_GRIDS,
        bind: bindTable,
        getMode: function (tableOrSel) {
            const table = typeof tableOrSel === 'string'
                ? document.querySelector(tableOrSel)
                : tableOrSel;
            return table ? getMode(table) : 'off';
        },
        setSelected: function (tableOrSel, id, data, selected, options) {
            const table = typeof tableOrSel === 'string'
                ? document.querySelector(tableOrSel)
                : tableOrSel;
            if (!table || !isSelectable(table)) return;

            const st = ensureState(table);
            st.dt = st.dt || getDt(table);
            st.mode = getMode(table);
            st.config = resolveConfig(table);
            const key = id == null ? '' : String(id);
            if (!key || st.mode === 'off') return;

            const opts = options || {};
            if (st.mode === 'single' || opts.replace === true) {
                st.selected.clear();
                st.labels.clear();
            }

            if (selected === false) {
                st.selected.delete(key);
                st.labels.delete(key);
            } else {
                st.selected.add(key);
                rememberLabel(st, key, data);
            }
            syncVisual(st);
        },
        setItems: function (tableOrSel, items, options) {
            const table = typeof tableOrSel === 'string'
                ? document.querySelector(tableOrSel)
                : tableOrSel;
            if (!table || !isSelectable(table)) return;

            const st = ensureState(table);
            st.dt = st.dt || getDt(table);
            st.mode = getMode(table);
            st.config = resolveConfig(table);
            if (st.mode === 'off') return;

            const opts = options || {};
            if (opts.replace !== false || st.mode === 'single') {
                st.selected.clear();
                st.labels.clear();
            }

            (items || []).forEach((item) => {
                const key = item?.id == null ? '' : String(item.id);
                if (!key) return;
                st.selected.add(key);
                rememberLabel(st, key, item.data);
            });
            syncVisual(st);
        },
        clear: function (tableOrSel) {
            const table = typeof tableOrSel === 'string'
                ? document.querySelector(tableOrSel)
                : tableOrSel;
            if (!table) return;
            const st = stateByTable.get(table);
            if (!st) return;
            st.selected.clear();
            if (st.labels) st.labels.clear();
            st.lastIndex = null;
            syncVisual(st);
        },
        getSelected: function (tableOrSel) {
            const table = typeof tableOrSel === 'string'
                ? document.querySelector(tableOrSel)
                : tableOrSel;
            const st = table && stateByTable.get(table);
            return st ? Array.from(st.selected) : [];
        }
    };

    // Compat con API previa
    w.KyoDataTableRows = {
        clearTableSelection: function (table, except) {
            if (!table) return;
            const st = stateByTable.get(table);
            if (st) {
                st.selected.clear();
                if (st.labels) st.labels.clear();
                if (except) {
                    const dt = getDt(table);
                    if (dt) {
                        const row = dt.row(except);
                        const rid = rowIdFromData(row.data());
                        if (rid) {
                            st.selected.add(rid);
                            rememberLabel(st, rid, row.data());
                        }
                    }
                }
                syncVisual(st);
                return;
            }
            table.querySelectorAll('tbody tr').forEach((tr) => {
                if (tr !== except) clearClasses(tr);
            });
        },
        clearRowSelection: clearClasses,
        applyRowSelection: applyClasses,
        bindTable: bindTable
    };
})(window, window.jQuery);
