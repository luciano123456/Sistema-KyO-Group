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

    const root = document.querySelector('.pd-editor');
    let id = Number(root?.dataset.id || 0);
    let lineas = [];
    let bloqueado = false;
    const catalogo = new Map();

    const money = n => Number(n || 0).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' });
    const num = v => (typeof formatearSinMiles === 'function'
        ? formatearSinMiles(v)
        : (Number(String(v ?? '').replace(/\./g, '').replace(',', '.')) || 0));
    const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    const iso = d => {
        const x = new Date(d);
        if (Number.isNaN(x.getTime())) return '';
        return x.toISOString().slice(0, 10);
    };

    async function cargarLocales() {
        const r = await pdFetch('/Locales/Lista');
        const data = await r.json();
        const sel = document.getElementById('pdLocal');
        sel.innerHTML = '<option value="">Elegí un local</option>';
        (data || []).forEach(l => {
            const o = document.createElement('option');
            o.value = l.Id;
            o.textContent = l.Nombre || ('Local ' + l.Id);
            sel.appendChild(o);
        });
    }

    function fmtQty(n, digits) {
        return Number(n).toLocaleString('es-AR', { maximumFractionDigits: digits });
    }

    function tipoDe(l) {
        const t = l.Tipo || 'Insumo';
        if (t === 'Receta' || t === 'SubReceta') return t;
        return 'Insumo';
    }

    function claseTipo(t) {
        if (t === 'Receta') return 'stk-tipo stk-tipo--receta';
        if (t === 'SubReceta') return 'stk-tipo stk-tipo--subreceta';
        return 'stk-tipo stk-tipo--insumo';
    }

    function etiquetaTipo(t) {
        if (t === 'SubReceta') return 'Subreceta';
        return t;
    }

    async function cargarEstados(nombre) {
        const r = await pdFetch('/PedidosEstados/Lista');
        const data = await r.json();
        if (!r.ok) throw new Error(data.mensaje || 'No se pudieron cargar los estados.');
        const sel = document.getElementById('pdEstado');
        const $el = window.jQuery && window.jQuery(sel);
        sel.innerHTML = '';
        let idMatch = '';
        let idBorrador = '';
        (data || []).forEach(x => {
            sel.appendChild(new Option(x.Nombre, String(x.Id)));
            if (x.Nombre === nombre) idMatch = String(x.Id);
            if (x.Nombre === 'Borrador') idBorrador = String(x.Id);
        });
        if (!idMatch && nombre) {
            sel.appendChild(new Option(nombre, nombre));
            idMatch = nombre;
        }
        const val = idMatch || idBorrador || (sel.options[0] ? sel.options[0].value : '');
        sel.value = val;
        if ($el && $el.data('select2')) $el.val(val).trigger('change.select2');
    }

    function estadoSeleccionado() {
        const sel = document.getElementById('pdEstado');
        const opt = sel.selectedOptions && sel.selectedOptions[0];
        const texto = (opt ? opt.textContent : sel.value) || '';
        return texto.trim() || 'Borrador';
    }

    function pintar() {
        const body = document.getElementById('pdLineas');
        body.innerHTML = '';
        const grupos = new Map();
        lineas.forEach((l, i) => {
            const key = l.Proveedor || 'Sin proveedor';
            if (!grupos.has(key)) grupos.set(key, []);
            grupos.get(key).push({ l, i });
        });
        grupos.forEach((items, prov) => {
            const total = items.reduce((a, x) => a + Number(x.l.Cantidad || 0) * Number(x.l.PrecioUnitario || 0), 0);
            const box = document.createElement('section');
            box.className = 'pd-prov';
            box.innerHTML = `<div class="pd-prov-head"><div>${esc(prov)}</div><span>${items.length} · ${money(total)}</span></div>`;
            items.forEach(({ l, i }) => {
                const sub = Number(l.Cantidad || 0) * Number(l.PrecioUnitario || 0);
                const row = document.createElement('article');
                row.className = 'pd-line';
                const tipo = tipoDe(l);
                row.innerHTML = `
                    <div class="pd-line-top">
                        <div class="pd-line-main">
                            <div class="pd-line-name"><span class="${claseTipo(tipo)}">${etiquetaTipo(tipo)}</span> ${esc(l.Insumo)}</div>
                            <div class="pd-line-meta">${esc(l.Sku) || 'Sin SKU'} · ${esc(l.Proveedor) || 'Sin proveedor'}</div>
                        </div>
                        <div class="pd-metrics">
                            <span>Teórico <b>${l.ConsumoTeorico != null ? fmtQty(l.ConsumoTeorico, 4) : '—'}</b></span>
                            <span>Stock <b>${l.Stock != null ? fmtQty(l.Stock, 2) : '—'}</b></span>
                        </div>
                        <div class="pd-subtotal">${money(sub)}</div>
                        <button type="button" class="pd-del" data-del="${i}" title="Quitar" ${bloqueado ? 'disabled' : ''}><i class="fa fa-times"></i></button>
                    </div>
                    <div class="pd-facts">
                        ${dato('Marca', l.Marca)}
                        ${dato('Presentación', l.Presentacion)}
                        ${dato('UM', l.UnidadMedida)}
                        <span><em>Precio</em>${money(l.PrecioUnitario)}</span>
                        ${dato('Entrega', l.DiaEntrega)}
                        <label class="pd-pedir">Pedir<input class="pd-cant" data-k="Cantidad" data-i="${i}" value="${esc(l.Cantidad ?? 0)}" ${bloqueado ? 'disabled' : ''} /></label>
                    </div>`;
                box.appendChild(row);
            });
            body.appendChild(box);
        });
        const proveedores = grupos.size;
        document.getElementById('pdResumenLineas').textContent = lineas.length
            ? lineas.length + (lineas.length === 1 ? ' ítem · ' : ' ítems · ') + proveedores + (proveedores === 1 ? ' proveedor' : ' proveedores')
            : 'Sin líneas';
        document.getElementById('pdLineasVacio').hidden = lineas.length > 0;
        pintarPago();
    }

    function pintarPago() {
        const ivaPct = num(document.getElementById('pdIva').value);
        const map = new Map();
        lineas.forEach(l => {
            const neto = Number(l.Cantidad || 0) * Number(l.PrecioUnitario || 0);
            if (neto === 0) return;
            const key = l.Proveedor || 'Sin proveedor';
            map.set(key, (map.get(key) || 0) + neto);
        });
        const body = document.getElementById('pdPago');
        body.innerHTML = '';
        let neto = 0;
        map.forEach((n, prov) => {
            neto += n;
            const iva = n * ivaPct / 100;
            const tr = document.createElement('tr');
            tr.innerHTML = `<td>${esc(prov)}</td><td class="text-end">${money(n)}</td><td class="text-end">${money(iva)}</td><td class="text-end">${money(n + iva)}</td>`;
            body.appendChild(tr);
        });
        const iva = neto * ivaPct / 100;
        document.getElementById('pdNeto').textContent = money(neto);
        document.getElementById('pdIvaTot').textContent = money(iva);
        document.getElementById('pdConIva').textContent = money(neto + iva);
    }

    function dato(label, value) {
        const texto = String(value ?? '').trim();
        if (!texto) return '';
        return `<span><em>${esc(label)}</em>${esc(texto)}</span>`;
    }

    function leerInputs() {
        document.querySelectorAll('#pdLineas [data-k="Cantidad"]').forEach(el => {
            const i = Number(el.dataset.i);
            if (!lineas[i]) return;
            lineas[i].Cantidad = num(el.value);
        });
    }

    function payload() {
        leerInputs();
        return {
            Id: id,
            IdLocal: Number(document.getElementById('pdLocal').value || 0),
            Fecha: document.getElementById('pdFecha').value,
            DiasCubiertos: formatearSinMiles(document.getElementById('pdDias').value) || 7,
            IvaPorcentaje: num(document.getElementById('pdIva').value),
            Estado: estadoSeleccionado(),
            Nota: document.getElementById('pdNota').value,
            Lineas: lineas
        };
    }

    async function guardar() {
        if (bloqueado) return advertenciaModal('Este pedido ya no se edita.');
        const r = await pdFetch('/Pedidos/Guardar', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload())
        });
        const data = await r.json();
        if (!r.ok || data.valor === false) return errorModal(data.mensaje || 'No se pudo guardar.');
        id = data.id || id;
        root.dataset.id = id;
        document.getElementById('pdTitulo').textContent = 'Pedido #' + id;
        history.replaceState(null, '', '/Pedidos/Editor/' + id);
        exitoModal(data.mensaje || 'Pedido guardado.');
    }

    async function sugerir() {
        if (bloqueado) return advertenciaModal('Este pedido ya no se edita.');
        const idLocal = document.getElementById('pdLocal').value;
        if (!idLocal) return advertenciaModal('Elegí el local.');
        const desde = document.getElementById('pdDesde').value;
        const hasta = document.getElementById('pdHasta').value;
        const dias = formatearSinMiles(document.getElementById('pdDias').value) || 7;
        const r = await pdFetch(`/Pedidos/Sugerir?idLocal=${idLocal}&desde=${desde}&hasta=${hasta}&dias=${dias}`);
        const data = await r.json();
        if (!r.ok) return errorModal(data.mensaje || 'No se pudo calcular el sugerido.');
        const avisos = document.getElementById('pdAvisos');
        const textos = data.Avisos || [];
        avisos.innerHTML = textos.map(a => `<div>${esc(a)}</div>`).join('');
        avisos.hidden = textos.length === 0;
        if ((data.Lineas || []).length === 0) return;
        if (lineas.length && !(await confirmarModal('Esto reemplaza las líneas actuales por el sugerido.', {
            title: 'Reemplazar líneas',
            okText: 'Sí, continuar',
            cancelText: 'Cancelar'
        }))) return;
        lineas = data.Lineas;
        pintar();
    }

    async function emitir() {
        if (!id) return advertenciaModal('Guardá el pedido antes de emitir las órdenes.');
        if (!(await confirmarModal('Se va a crear una orden de compra por cada proveedor.', {
            title: 'Emitir órdenes',
            okText: 'Sí, continuar',
            cancelText: 'Cancelar'
        }))) return;
        await guardar();
        const r = await pdFetch('/Pedidos/Emitir?id=' + id, { method: 'POST' });
        const data = await r.json();
        if (!r.ok || data.valor === false) return errorModal(data.mensaje || 'No se pudieron emitir las órdenes.');
        exitoModal(data.mensaje || 'Órdenes emitidas.');
        await abrir();
    }

    const avisoEliminar = 'Se elimina el pedido completo. Si ya se emitió, también se borran las órdenes de compra de ese pedido y las compras vinculadas, y se revierten el stock y la cuenta corriente. No queda a medias: si algo no se puede deshacer, no se borra nada. ¿Continuar?';

    async function eliminar() {
        if (!id) return advertenciaModal('Este pedido todavía no está guardado.');
        if (!(await confirmarModal(avisoEliminar, {
            title: 'Eliminar pedido',
            okText: 'Sí, eliminar',
            cancelText: 'Cancelar'
        }))) return;
        const r = await pdFetch('/Pedidos/Eliminar?id=' + id, { method: 'POST' });
        const data = await r.json();
        if (!r.ok || data.valor === false) return errorModal(data.mensaje || 'No se pudo eliminar.');
        exitoModal(data.mensaje || 'Pedido eliminado.');
        window.location.href = '/Pedidos';
    }

    async function abrir() {
        if (!id) return;
        const r = await pdFetch('/Pedidos/Obtener?id=' + id);
        const p = await r.json();
        if (!r.ok) return errorModal(p.mensaje || 'No se pudo abrir el pedido.');
        document.getElementById('pdLocal').value = p.IdLocal;
        document.getElementById('pdFecha').value = iso(p.Fecha);
        document.getElementById('pdDias').value = p.DiasCubiertos || 7;
        document.getElementById('pdIva').value = p.IvaPorcentaje ?? 21;
        document.getElementById('pdNota').value = p.Nota || '';
        await cargarEstados(p.Estado || 'Borrador');
        lineas = (p.Lineas || []).map(l => Object.assign({ Tipo: l.Tipo || 'Insumo' }, l));
        bloqueado = p.Estado === 'Emitido' || p.Estado === 'Anulado';
        const selEstado = document.getElementById('pdEstado');
        selEstado.disabled = bloqueado;
        const plus = selEstado.closest('.input-plus')?.querySelector('.btn-plus');
        if (plus) plus.disabled = bloqueado;
        if (window.jQuery && jQuery(selEstado).data('select2'))
            jQuery(selEstado).prop('disabled', bloqueado).trigger('change.select2');
        const selItem = document.getElementById('pdItem');
        selItem.disabled = bloqueado;
        if (window.jQuery && jQuery(selItem).data('select2'))
            jQuery(selItem).prop('disabled', bloqueado).trigger('change.select2');
        const avisos = document.getElementById('pdAvisos');
        avisos.textContent = bloqueado ? 'Pedido ' + p.Estado + '. No se puede modificar.' : '';
        avisos.hidden = !bloqueado;
        pintar();
    }

    function mismaLinea(l, it) {
        const tipo = it.Tipo || 'Insumo';
        if (tipo === 'Receta') return tipoDe(l) === 'Receta' && Number(l.IdReceta) === Number(it.Id);
        if (tipo === 'SubReceta') return tipoDe(l) === 'SubReceta' && Number(l.IdSubReceta) === Number(it.Id);
        return tipoDe(l) === 'Insumo' && Number(l.IdInsumo) === Number(it.Id);
    }

    function claveItem(it) {
        return (it.Tipo || 'Insumo') + ':' + it.Id;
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
            Cantidad: 1,
            DiaEntrega: it.DiaEntrega || '',
            EstadoLinea: 'Pendiente',
            Stock: null,
            ConsumoTeorico: null
        });
        pintar();
    }

    function llenarCatalogo(items) {
        const sel = document.getElementById('pdItem');
        const $el = window.jQuery && jQuery(sel);
        if ($el && $el.data('select2')) $el.select2('destroy');
        const ph = document.createElement('option');
        ph.value = '';
        ph.disabled = true;
        ph.selected = true;
        ph.textContent = 'Agregar insumo, receta o subreceta';
        sel.innerHTML = '';
        sel.appendChild(ph);
        catalogo.clear();
        (items || []).forEach(it => {
            const key = claveItem(it);
            catalogo.set(key, it);
            const sku = it.Sku ? ' · ' + it.Sku : '';
            const prov = it.Proveedor ? ' · ' + it.Proveedor : '';
            sel.appendChild(new Option(etiquetaTipo(it.Tipo) + ' · ' + it.Descripcion + sku + prov, key));
        });
        sel.disabled = bloqueado;
        if (window.KyoSelect2) window.KyoSelect2.init(sel, { minimumResultsForSearch: 0 });
        else if ($el) $el.select2({ width: '100%', placeholder: ph.textContent, minimumResultsForSearch: 0 });
        wireItemSelect();
    }

    async function cargarCatalogo() {
        const r = await pdFetch('/Pedidos/Catalogo');
        const data = await r.json();
        if (!r.ok) throw new Error(data.mensaje || 'No se pudo cargar el catálogo.');
        llenarCatalogo(data);
    }

    function wireItemSelect() {
        if (!window.jQuery) return;
        const $el = jQuery('#pdItem');
        $el.off('select2:select.pd').on('select2:select.pd', function (e) {
            const it = catalogo.get(String(e.params.data.id));
            agregarItem(it);
            $el.val(null).trigger('change');
        });
    }

    wireItemSelect();

    document.getElementById('pdLineas').addEventListener('input', e => {
        if (!e.target.dataset || e.target.dataset.k !== 'Cantidad') return;
        leerInputs();
        const i = Number(e.target.dataset.i);
        const row = e.target.closest('.pd-line');
        const cell = row?.querySelector('.pd-subtotal');
        if (cell && lineas[i]) cell.textContent = money(Number(lineas[i].Cantidad || 0) * Number(lineas[i].PrecioUnitario || 0));
        pintarPago();
    });
    document.getElementById('pdLineas').addEventListener('click', e => {
        const btn = e.target.closest('[data-del]');
        if (!btn || bloqueado) return;
        leerInputs();
        lineas.splice(Number(btn.dataset.del), 1);
        pintar();
    });

    document.getElementById('pdIva').addEventListener('input', pintarPago);
    document.getElementById('pdGuardar').addEventListener('click', () => guardar().catch(e => errorModal(e.message)));
    document.getElementById('pdSugerir').addEventListener('click', () => sugerir().catch(e => errorModal(e.message)));
    document.getElementById('pdEmitir').addEventListener('click', () => emitir().catch(e => errorModal(e.message)));
    document.getElementById('pdEliminar').addEventListener('click', () => eliminar().catch(e => errorModal(e.message)));

    const hoy = new Date();
    const hace = new Date();
    hace.setDate(hoy.getDate() - 30);
    document.getElementById('pdFecha').value = iso(hoy);
    document.getElementById('pdHasta').value = iso(hoy);
    document.getElementById('pdDesde').value = iso(hace);

    Promise.all([cargarLocales(), cargarEstados('Borrador'), cargarCatalogo()])
        .then(() => { if (id) return abrir(); })
        .catch(e => errorModal(e.message));
})();
