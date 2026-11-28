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

    const root = document.querySelector('.pd-carga-local');
    let id = Number(root?.dataset.id || 0);
    let lineas = [];
    let bloqueado = false;
    let estadoActual = 'SolicitudLocal';
    const catalogo = new Map();

    const num = v => (typeof formatearSinMiles === 'function'
        ? formatearSinMiles(v)
        : (Number(String(v ?? '').replace(/\./g, '').replace(',', '.')) || 0));
    const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    const iso = d => {
        const x = new Date(d);
        if (Number.isNaN(x.getTime())) return '';
        return x.toISOString().slice(0, 10);
    };
    const fmtQty = (n, digits) => n == null || n === '' ? '—' : Number(n).toLocaleString('es-AR', { maximumFractionDigits: digits ?? 4 });

    function tipoDe(l) {
        const t = l.Tipo || 'Insumo';
        if (t === 'Receta' || t === 'SubReceta') return t;
        return 'Insumo';
    }
    function etiquetaTipo(t) {
        if (t === 'SubReceta') return 'Subreceta';
        return t;
    }
    function claveItem(it) {
        return (it.Tipo || 'Insumo') + ':' + it.Id;
    }
    function mismaLinea(l, it) {
        const tipo = it.Tipo || 'Insumo';
        if (tipo === 'Receta') return tipoDe(l) === 'Receta' && Number(l.IdReceta) === Number(it.Id);
        if (tipo === 'SubReceta') return tipoDe(l) === 'SubReceta' && Number(l.IdSubReceta) === Number(it.Id);
        return tipoDe(l) === 'Insumo' && Number(l.IdInsumo) === Number(it.Id);
    }

    async function cargarLocales() {
        const r = await pdFetch('/Locales/Lista');
        const data = await r.json();
        const sel = document.getElementById('pdClLocal');
        const pref = Number(root.dataset.idLocal || 0);
        sel.innerHTML = '<option value="">Elegí un local</option>';
        (data || []).forEach(l => {
            const o = new Option(l.Nombre || ('Local ' + l.Id), l.Id);
            if (pref && Number(l.Id) === pref) o.selected = true;
            sel.appendChild(o);
        });
        if (window.KyoSelect2) window.KyoSelect2.init(sel);
    }

    function leerInputs() {
        document.querySelectorAll('#pdClBody [data-k="CantidadPedidoLocal"]').forEach(el => {
            const i = Number(el.dataset.i);
            if (!lineas[i]) return;
            lineas[i].CantidadPedidoLocal = num(el.value);
        });
    }

    function pintarEstado() {
        const box = document.getElementById('pdClEstado');
        if (!id) {
            box.hidden = true;
            return;
        }
        box.textContent = `Pedido #${id} · ${estadoActual}`;
        box.hidden = false;
        document.getElementById('pdClTitulo').textContent = 'Pedido del local #' + id;
    }

    function pintar() {
        const body = document.getElementById('pdClBody');
        body.innerHTML = '';
        lineas.forEach((l, i) => {
            const pedLocal = l.CantidadPedidoLocal != null ? l.CantidadPedidoLocal : '';
            const conf = l.Cantidad;
            const ajustado = l.CantidadPedidoLocal != null && Math.abs(Number(conf) - Number(l.CantidadPedidoLocal)) > 0.0001;
            const tr = document.createElement('tr');
            if (ajustado) tr.classList.add('pd-row-ajustado');
            tr.innerHTML = `
                <td>
                    <div class="pd-line-name">${esc(l.Insumo)}</div>
                    <div class="pd-line-meta">${esc(etiquetaTipo(tipoDe(l)))} · ${esc(l.Sku) || 'Sin SKU'}${l.Presentacion ? ' · ' + esc(l.Presentacion) : ''}</div>
                </td>
                <td class="num pd-col-pri">${fmtQty(l.Stock, 2)}</td>
                <td class="num pd-col-pri">${fmtQty(l.ConsumoTeorico, 4)}</td>
                <td class="num">
                    <input class="form-control form-control-sm pd-cant-local" data-k="CantidadPedidoLocal" data-i="${i}"
                        value="${esc(pedLocal)}" ${bloqueado ? 'disabled' : ''} />
                </td>
                <td class="num">${fmtQty(conf, 4)}</td>
                <td class="pd-motivo-cell">${l.MotivoAjuste ? esc(l.MotivoAjuste) : '<span class="rd-um">—</span>'}</td>
                <td><button type="button" class="pd-del" data-del="${i}" title="Quitar" ${bloqueado ? 'disabled' : ''}><i class="fa fa-times"></i></button></td>`;
            body.appendChild(tr);
        });
        const resumen = document.getElementById('pdClResumen');
        if (resumen) resumen.textContent = lineas.length
            ? `(${lineas.length})`
            : '';
        document.getElementById('pdClVacio').hidden = lineas.length > 0;
        pintarEstado();
    }

    function payload(estado) {
        leerInputs();
        return {
            Id: id,
            IdLocal: Number(document.getElementById('pdClLocal').value || 0),
            Fecha: document.getElementById('pdClFecha').value,
            DiasCubiertos: formatearSinMiles(document.getElementById('pdClDias').value) || 7,
            IvaPorcentaje: 21,
            Estado: estado || estadoActual || 'SolicitudLocal',
            Nota: document.getElementById('pdClNota').value,
            ModoCargaLocal: true,
            Lineas: lineas.map(l => Object.assign({}, l, {
                CantidadPedidoLocal: l.CantidadPedidoLocal != null ? Number(l.CantidadPedidoLocal) : 0,
                Cantidad: Number(l.Cantidad || 0)
            }))
        };
    }

    async function guardar(estadoOverride) {
        if (bloqueado) return advertenciaModal('Este pedido ya no se edita.');
        const idLocal = Number(document.getElementById('pdClLocal').value || 0);
        if (!idLocal) return advertenciaModal('Elegí el local.');
        if (!lineas.length) return advertenciaModal('Agregá al menos un ítem.');
        const r = await pdFetch('/Pedidos/Guardar', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload(estadoOverride))
        });
        const data = await r.json();
        if (!r.ok || data.valor === false) return errorModal(data.mensaje || 'No se pudo guardar.');
        id = data.id || id;
        root.dataset.id = id;
        estadoActual = estadoOverride || estadoActual || 'SolicitudLocal';
        history.replaceState(null, '', '/Pedidos/CargaLocal/' + id);
        exitoModal(data.mensaje || 'Pedido guardado.');
        await abrir(id);
    }

    async function abrir(pedidoId) {
        const r = await pdFetch('/Pedidos/Obtener?id=' + pedidoId);
        const p = await r.json();
        if (!r.ok) return errorModal(p.mensaje || 'No se pudo abrir el pedido.');
        id = p.Id;
        root.dataset.id = id;
        const $loc = window.jQuery && jQuery('#pdClLocal');
        if ($loc) $loc.val(String(p.IdLocal)).trigger('change');
        else document.getElementById('pdClLocal').value = p.IdLocal;
        document.getElementById('pdClFecha').value = iso(p.Fecha);
        document.getElementById('pdClDias').value = p.DiasCubiertos || 7;
        document.getElementById('pdClNota').value = p.Nota || '';
        estadoActual = p.Estado || 'SolicitudLocal';
        bloqueado = p.Estado === 'Emitido' || p.Estado === 'Anulado';
        lineas = (p.Lineas || []).map(l => Object.assign({ Tipo: l.Tipo || 'Insumo' }, l));
        pintar();
    }

    async function abrirAbierto() {
        const idLocal = Number(document.getElementById('pdClLocal').value || 0);
        if (!idLocal) return advertenciaModal('Elegí el local.');
        const r = await pdFetch('/Pedidos/AbiertoLocal?idLocal=' + idLocal);
        const data = await r.json();
        if (!r.ok) return errorModal(data.mensaje || 'No se pudo buscar el pedido.');
        if (!data.existe) {
            id = 0;
            root.dataset.id = 0;
            estadoActual = 'SolicitudLocal';
            bloqueado = false;
            lineas = [];
            pintar();
            return advertenciaModal('No hay pedido abierto para ese local. Agregá ítems y guardá uno nuevo.');
        }
        await abrir(data.pedido.Id);
    }

    async function sugerir() {
        if (bloqueado) return advertenciaModal('Este pedido ya no se edita.');
        const idLocal = Number(document.getElementById('pdClLocal').value || 0);
        if (!idLocal) return advertenciaModal('Elegí el local.');
        const dias = formatearSinMiles(document.getElementById('pdClDias').value) || 7;
        const hoy = new Date();
        const hace = new Date();
        hace.setDate(hoy.getDate() - 30);
        const r = await pdFetch(`/Pedidos/Sugerir?idLocal=${idLocal}&desde=${iso(hace)}&hasta=${iso(hoy)}&dias=${dias}`);
        const data = await r.json();
        if (!r.ok) return errorModal(data.mensaje || 'No se pudo calcular el sugerido.');
        if (!(data.Lineas || []).length) return advertenciaModal('No hubo ítems sugeridos para ese local.');
        if (lineas.length && !(await confirmarModal('Esto reemplaza las líneas por el sugerido del ranking (como pedido del local).', {
            title: 'Completar con sugerido',
            okText: 'Sí, cargar',
            cancelText: 'Cancelar'
        }))) return;
        lineas = (data.Lineas || []).map(l => {
            const sug = l.CantidadSugerida != null ? l.CantidadSugerida : l.Cantidad;
            return Object.assign({}, l, {
                CantidadSugerida: sug,
                CantidadPedidoLocal: sug,
                Cantidad: sug,
                MotivoAjuste: null
            });
        });
        pintar();
    }

    function agregarItem(it) {
        if (!it || bloqueado) return;
        if (lineas.some(l => mismaLinea(l, it))) return advertenciaModal('Ese ítem ya está en el pedido.');
        const tipo = it.Tipo || 'Insumo';
        lineas.push({
            Tipo: tipo,
            IdInsumo: tipo === 'Insumo' ? it.Id : 0,
            IdReceta: tipo === 'Receta' ? it.Id : null,
            IdSubReceta: tipo === 'SubReceta' ? it.Id : null,
            Sku: it.Sku,
            Insumo: it.Descripcion,
            IdProveedor: it.IdProveedor,
            Proveedor: it.Proveedor || 'Sin proveedor',
            IdListaProveedor: it.IdListaProveedor,
            Marca: it.Marca || '',
            Presentacion: it.Presentacion || '',
            UnidadMedida: it.Unidad || '',
            PrecioUnitario: it.PrecioUnitario,
            Cantidad: 0,
            CantidadPedidoLocal: 1,
            DiaEntrega: it.DiaEntrega || '',
            EstadoLinea: 'Pendiente',
            Stock: null,
            ConsumoTeorico: null,
            CantidadSugerida: null,
            MotivoAjuste: null
        });
        pintar();
    }

    async function cargarCatalogo() {
        const r = await pdFetch('/Pedidos/Catalogo');
        const data = await r.json();
        if (!r.ok) throw new Error(data.mensaje || 'No se pudo cargar el catálogo.');
        const sel = document.getElementById('pdClItem');
        const $el = window.jQuery && jQuery(sel);
        if ($el && $el.data('select2')) $el.select2('destroy');
        sel.innerHTML = '';
        const ph = new Option('Agregar insumo, receta o subreceta', '', true, true);
        ph.disabled = true;
        sel.appendChild(ph);
        catalogo.clear();
        (data || []).forEach(it => {
            const key = claveItem(it);
            catalogo.set(key, it);
            const sku = it.Sku ? ' · ' + it.Sku : '';
            const prov = it.Proveedor ? ' · ' + it.Proveedor : '';
            sel.appendChild(new Option(etiquetaTipo(it.Tipo) + ' · ' + it.Descripcion + sku + prov, key));
        });
        if (window.KyoSelect2) window.KyoSelect2.init(sel, { minimumResultsForSearch: 0 });
        else if ($el) $el.select2({ width: '100%', minimumResultsForSearch: 0 });
        if (window.jQuery) {
            jQuery('#pdClItem').off('select2:select.pdcl').on('select2:select.pdcl', function (e) {
                agregarItem(catalogo.get(String(e.params.data.id)));
                jQuery(this).val(null).trigger('change');
            });
        }
    }

    document.getElementById('pdClBody').addEventListener('click', e => {
        const btn = e.target.closest('[data-del]');
        if (!btn || bloqueado) return;
        leerInputs();
        lineas.splice(Number(btn.dataset.del), 1);
        pintar();
    });

    document.getElementById('pdClAbrir').addEventListener('click', () => abrirAbierto().catch(e => errorModal(e.message)));
    document.getElementById('pdClGuardar').addEventListener('click', () => guardar('SolicitudLocal').catch(e => errorModal(e.message)));
    document.getElementById('pdClEnviar').addEventListener('click', () => guardar('RevisionCompras').catch(e => errorModal(e.message)));
    document.getElementById('pdClSugerir').addEventListener('click', () => sugerir().catch(e => errorModal(e.message)));

    document.getElementById('pdClFecha').value = iso(new Date());

    Promise.all([cargarLocales(), cargarCatalogo()])
        .then(() => { if (id) return abrir(id); })
        .catch(e => errorModal(e.message));
})();
