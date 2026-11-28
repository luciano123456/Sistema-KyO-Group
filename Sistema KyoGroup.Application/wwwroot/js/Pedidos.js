(function () {
    function authHeaders(extra) {
        const t = (typeof token !== 'undefined' && token) ? token : (localStorage.getItem('JwtToken') || '');
        return t ? Object.assign({ 'Authorization': 'Bearer ' + t }, extra || {}) : (extra || {});
    }
    function pdFetch(url, options) {
        const opts = Object.assign({}, options || {});
        opts.headers = authHeaders(opts.headers || {});
        return fetch(url, opts);
    }

    const money = n => Number(n || 0).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' });
    const avisoEliminar = 'Se elimina el pedido completo. Si ya se emitió, también se borran las órdenes de compra de ese pedido y las compras vinculadas, y se revierten el stock y la cuenta corriente. No queda a medias: si algo no se puede deshacer, no se borra nada. ¿Continuar?';
    let grid;

    window.abrirPedido = id => { window.location.href = '/Pedidos/Editor/' + id; };

    window.eliminarPedido = async function (id) {
        if (!(await confirmarModal(avisoEliminar, {
            title: 'Eliminar pedido',
            okText: 'Sí, eliminar',
            cancelText: 'Cancelar'
        }))) return;
        try {
            const r = await pdFetch('/Pedidos/Eliminar?id=' + id, { method: 'POST' });
            const data = await r.json();
            if (!r.ok || data.valor === false) return errorModal(data.mensaje || 'No se pudo eliminar.');
            exitoModal(data.mensaje || 'Pedido eliminado.');
            await cargar();
        } catch (e) {
            errorModal(e.message);
        }
    };

    async function estados() {
        const sel = document.getElementById('pdFiltroEstado');
        const prev = sel.value;
        let nombres = ['Borrador', 'Confirmado', 'Emitido', 'Anulado'];
        try {
            const r = await pdFetch('/PedidosEstados/Lista');
            const data = await r.json();
            if (r.ok && Array.isArray(data) && data.length) {
                nombres = data.map(x => x.Nombre);
                ['Emitido', 'Anulado'].forEach(n => { if (!nombres.includes(n)) nombres.push(n); });
            }
        } catch { /* el listado sigue con los estados de sistema */ }
        sel.innerHTML = '<option value="-1">Todos</option>';
        nombres.forEach(n => sel.appendChild(new Option(n, n)));
        if ([...sel.options].some(o => o.value === prev)) sel.value = prev;
        const $el = window.jQuery && window.jQuery(sel);
        if ($el && $el.data('select2')) $el.val(sel.value).trigger('change.select2');
    }

    async function locales() {
        const r = await pdFetch('/Locales/Lista');
        const data = await r.json();
        const sel = document.getElementById('pdFiltroLocal');
        (data || []).forEach(l => sel.appendChild(new Option(l.Nombre || ('Local ' + l.Id), l.Id)));
    }

    function pintar(rows) {
        document.getElementById('pdKpiCant').textContent = rows.length;
        document.getElementById('pdKpiCurso').textContent = rows.filter(x => x.Estado !== 'Emitido' && x.Estado !== 'Anulado').length;
        document.getElementById('pdKpiTotal').textContent = money(rows.reduce((a, x) => a + Number(x.Total || 0), 0));

        const columnas = [
            window.KyoRowDetail
                ? KyoRowDetail.columnaAcciones({ ver: 'abrirPedido', eliminar: 'eliminarPedido' })
                : columnaGridAcciones({ ver: 'abrirPedido', eliminar: 'eliminarPedido' }),
            columnaGridId(),
            { data: 'Fecha', title: 'Fecha', render: d => d ? new Date(d).toLocaleDateString('es-AR') : '' },
            { data: 'Local', title: 'Local' },
            { data: 'Estado', title: 'Estado' },
            { data: 'DiasCubiertos', title: 'Días', className: 'text-end' },
            { data: 'Lineas', title: 'Líneas', className: 'text-end' },
            { data: 'Total', title: 'Total', className: 'text-end', render: d => money(d) }
        ];

        if (grid) {
            grid.clear().rows.add(rows).draw();
            return;
        }
        grid = jQuery('#grd_Pedidos').DataTable({
            data: rows,
            columns: columnas,
            language: window.kyoDtLanguageEs || {},
            order: [[2, 'desc']],
            columnDefs: columnDefsGridLista(),
            dom: 'frtip',
            initComplete: function () {
                if (window.PedidoDetalle) PedidoDetalle.enlazar('#grd_Pedidos', () => grid);
            }
        });
    }

    async function cargar() {
        const idLocal = document.getElementById('pdFiltroLocal').value || '0';
        const estado = document.getElementById('pdFiltroEstado').value || '-1';
        const r = await pdFetch(`/Pedidos/Lista?idLocal=${idLocal}&estado=${encodeURIComponent(estado)}`);
        const data = await r.json();
        if (!r.ok) return errorModal(data.mensaje || 'No se pudo listar los pedidos.');
        pintar(data || []);
    }

    document.getElementById('pdNuevo').addEventListener('click', () => { window.location.href = '/Pedidos/Editor'; });
    document.getElementById('pdNuevoSugerido')?.addEventListener('click', () => {
        window.location.href = '/Pedidos/Editor?sugerido=1';
    });
    document.getElementById('pdCargaLocal')?.addEventListener('click', () => {
        window.location.href = '/Pedidos/CargaLocal';
    });
    document.getElementById('pdComparativa')?.addEventListener('click', () => {
        window.location.href = '/Pedidos/Comparativa';
    });
    document.getElementById('pdBuscarLista').addEventListener('click', () => cargar().catch(e => errorModal(e.message)));
    document.getElementById('pdLimpiar').addEventListener('click', () => {
        document.getElementById('pdFiltroLocal').value = '0';
        document.getElementById('pdFiltroEstado').value = '-1';
        ['pdFiltroLocal', 'pdFiltroEstado'].forEach(id => {
            const $el = window.jQuery && jQuery('#' + id);
            if ($el && $el.data('select2')) $el.trigger('change.select2');
        });
        cargar().catch(e => errorModal(e.message));
    });
    document.getElementById('btnToggleFiltrosPedidos').addEventListener('click', () => {
        const form = document.getElementById('formFiltrosPedidos');
        form.hidden = !form.hidden;
        document.getElementById('iconFiltrosPedidos').className = form.hidden ? 'fa fa-arrow-right me-2' : 'fa fa-arrow-down me-2';
    });

    Promise.all([locales(), estados()]).then(cargar).catch(e => errorModal(e.message));
})();
