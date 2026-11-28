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

    let filas = [];
    let dirty = new Map();

    const num = v => (typeof formatearSinMiles === 'function'
        ? formatearSinMiles(v)
        : (Number(String(v ?? '').replace(/\./g, '').replace(',', '.')) || 0));
    const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    const fmtQty = (n, digits) => n == null || n === '' ? '—' : Number(n).toLocaleString('es-AR', { maximumFractionDigits: digits ?? 4 });

    function clave(f) { return f.IdPedido + ':' + f.IdLinea; }

    function verSugerido() {
        return !!document.getElementById('pdCmpVerSugerido')?.checked;
    }

    function filtroTexto() {
        return (document.getElementById('pdCmpBuscar').value || '').trim().toLowerCase();
    }

    async function cargarLocales() {
        const r = await pdFetch('/Locales/Lista');
        const data = await r.json();
        const sel = document.getElementById('pdCmpLocal');
        (data || []).forEach(l => sel.appendChild(new Option(l.Nombre || ('Local ' + l.Id), l.Id)));
        if (window.KyoSelect2) window.KyoSelect2.init(sel);
    }

    function kpis(rows) {
        const locales = new Set(rows.map(r => r.IdLocal));
        const pedidos = new Set(rows.map(r => r.IdPedido));
        const ajustados = rows.filter(r => r.CantidadPedidoLocal != null
            && Math.abs(Number(r.Cantidad) - Number(r.CantidadPedidoLocal)) > 0.0001).length;
        const box = document.getElementById('pdCmpKpis');
        box.innerHTML = `
            <div class="pd-kpi"><span class="label">Ítems</span><strong>${rows.length}</strong></div>
            <div class="pd-kpi"><span class="label">Pedidos</span><strong>${pedidos.size}</strong></div>
            <div class="pd-kpi pd-kpi--sage"><span class="label">Locales</span><strong>${locales.size}</strong></div>
            <div class="pd-kpi"><span class="label">Ajustados</span><strong>${ajustados}</strong></div>`;
    }

    function valorEditado(f, campo) {
        const d = dirty.get(clave(f));
        if (d && d[campo] !== undefined) return d[campo];
        return f[campo];
    }

    function marcarDirty(f, campo, valor) {
        const k = clave(f);
        const d = dirty.get(k) || { IdPedido: f.IdPedido, IdLinea: f.IdLinea };
        d[campo] = valor;
        dirty.set(k, d);
        f[campo] = valor;
    }

    function pintar() {
        const body = document.getElementById('pdCmpBody');
        body.innerHTML = '';
        const q = filtroTexto();
        const sug = verSugerido();
        document.querySelectorAll('.pd-col-sug').forEach(el => { el.hidden = !sug; });

        const rows = filas.filter(f => {
            if (!q) return true;
            return (f.Insumo || '').toLowerCase().includes(q)
                || (f.Sku || '').toLowerCase().includes(q)
                || (f.Local || '').toLowerCase().includes(q);
        });

        rows.forEach(f => {
            const cant = valorEditado(f, 'Cantidad');
            const motivo = valorEditado(f, 'MotivoAjuste') || '';
            const pedLocal = f.CantidadPedidoLocal;
            const ajustado = pedLocal != null && Math.abs(Number(cant) - Number(pedLocal)) > 0.0001;
            const tr = document.createElement('tr');
            if (ajustado) tr.classList.add('pd-row-ajustado');
            tr.dataset.key = clave(f);
            tr.innerHTML = `
                <td>
                    <div class="pd-line-name">${esc(f.Insumo)}</div>
                    <div class="pd-line-meta">${esc(f.Sku) || 'Sin SKU'}${f.Presentacion ? ' · ' + esc(f.Presentacion) : ''}${f.Proveedor ? ' · ' + esc(f.Proveedor) : ''}</div>
                </td>
                <td>${esc(f.Local)}</td>
                <td class="num pd-col-pri"><b>${fmtQty(f.Stock, 2)}</b></td>
                <td class="num pd-col-pri">${fmtQty(f.ConsumoTeorico, 4)}</td>
                <td class="num pd-col-pri"><b>${fmtQty(pedLocal, 4)}</b></td>
                <td class="num">
                    <input class="form-control form-control-sm pd-cmp-cant" data-k="Cantidad" value="${esc(cant)}" />
                </td>
                <td class="num pd-col-sug" ${sug ? '' : 'hidden'}>${fmtQty(f.CantidadSugerida, 4)}</td>
                <td>
                    <input class="form-control form-control-sm pd-cmp-motivo" data-k="MotivoAjuste"
                        value="${esc(motivo)}" placeholder="${ajustado ? 'Motivo del ajuste' : ''}" />
                </td>
                <td><span class="pd-pill-estado">${esc(f.EstadoPedido)}</span></td>
                <td><a class="btn btn-sm btn-outline-primary" href="/Pedidos/Editor/${f.IdPedido}" title="Abrir pedido"><i class="fa fa-pencil"></i></a></td>`;
            body.appendChild(tr);

            const inpCant = tr.querySelector('.pd-cmp-cant');
            const inpMot = tr.querySelector('.pd-cmp-motivo');
            inpCant.addEventListener('change', () => {
                marcarDirty(f, 'Cantidad', num(inpCant.value));
                if (pedLocal != null && Math.abs(num(inpCant.value) - Number(pedLocal)) > 0.0001 && !inpMot.value.trim())
                    inpMot.focus();
                pintarFilaEstado(tr, f);
                kpis(filas);
            });
            inpMot.addEventListener('change', () => {
                marcarDirty(f, 'MotivoAjuste', inpMot.value.trim());
            });
        });

        document.getElementById('pdCmpVacio').hidden = rows.length > 0;
        kpis(rows);
    }

    function pintarFilaEstado(tr, f) {
        const cant = valorEditado(f, 'Cantidad');
        const ajustado = f.CantidadPedidoLocal != null
            && Math.abs(Number(cant) - Number(f.CantidadPedidoLocal)) > 0.0001;
        tr.classList.toggle('pd-row-ajustado', ajustado);
    }

    async function cargar() {
        const idLocal = document.getElementById('pdCmpLocal').value || '0';
        const soloAbiertos = document.getElementById('pdCmpAbiertos').value !== '0';
        const r = await pdFetch(`/Pedidos/ComparativaDatos?idLocal=${idLocal}&soloAbiertos=${soloAbiertos}`);
        const data = await r.json();
        if (!r.ok) return errorModal(data.mensaje || 'No se pudo cargar la comparativa.');
        filas = data || [];
        dirty.clear();
        pintar();
    }

    async function guardar() {
        if (!dirty.size) return advertenciaModal('No hay cambios para guardar.');
        const limpio = [];
        const sinMotivo = [];
        dirty.forEach(d => {
            const f = filas.find(x => x.IdPedido === d.IdPedido && x.IdLinea === d.IdLinea);
            if (!f) return;
            const cant = d.Cantidad !== undefined ? d.Cantidad : f.Cantidad;
            const motivo = d.MotivoAjuste !== undefined ? d.MotivoAjuste : (f.MotivoAjuste || '');
            if (f.CantidadPedidoLocal != null
                && Math.abs(Number(cant) - Number(f.CantidadPedidoLocal)) > 0.0001
                && !String(motivo || '').trim()) {
                sinMotivo.push(f.Insumo);
            }
            limpio.push({
                IdPedido: f.IdPedido,
                IdLinea: f.IdLinea,
                Cantidad: cant,
                MotivoAjuste: motivo || null
            });
        });
        if (sinMotivo.length) {
            const ok = await confirmarModal(
                `Hay ${sinMotivo.length} línea(s) ajustadas sin motivo (ej. ${sinMotivo[0]}). ¿Guardar igual?`,
                { title: 'Motivo de ajuste', okText: 'Sí, guardar', cancelText: 'Revisar' });
            if (!ok) return;
        }

        const r = await pdFetch('/Pedidos/GuardarAjustes', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ MarcarRevisionCompras: true, Lineas: limpio })
        });
        const data = await r.json();
        if (!r.ok || data.valor === false) return errorModal(data.mensaje || 'No se pudieron guardar los ajustes.');
        exitoModal(data.mensaje || 'Ajustes guardados.');
        dirty.clear();
        await cargar();
    }

    document.getElementById('pdCmpCargar').addEventListener('click', () => cargar().catch(e => errorModal(e.message)));
    document.getElementById('pdCmpGuardar').addEventListener('click', () => guardar().catch(e => errorModal(e.message)));
    document.getElementById('pdCmpVerSugerido').addEventListener('change', pintar);
    document.getElementById('pdCmpBuscar').addEventListener('input', () => {
        clearTimeout(window.__pdCmpT);
        window.__pdCmpT = setTimeout(pintar, 180);
    });

    cargarLocales().then(cargar).catch(e => errorModal(e.message));
})();
