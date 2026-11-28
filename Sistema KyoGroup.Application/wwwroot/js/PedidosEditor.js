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

    function localesSeleccionados() {
        const sel = document.getElementById('pdLocal');
        if (!sel) return [];
        const $el = window.jQuery && jQuery(sel);
        const raw = $el && $el.data('select2') ? $el.val() : Array.from(sel.selectedOptions || []).map(o => o.value);
        if (Array.isArray(raw)) return raw.map(Number).filter(n => n > 0);
        const n = Number(raw || 0);
        return n > 0 ? [n] : [];
    }

    /** Alta: multi-local → N pedidos. Edición: un solo local (Pedido.IdLocal). */
    function configurarModoLocales(multi) {
        const sel = document.getElementById('pdLocal');
        if (!sel) return;
        const prev = localesSeleccionados();
        const $el = window.jQuery && jQuery(sel);
        if ($el && $el.data('select2')) $el.select2('destroy');

        if (multi) {
            sel.setAttribute('multiple', 'multiple');
            sel.setAttribute('data-s2-allow-clear', '');
        } else {
            sel.removeAttribute('multiple');
            sel.removeAttribute('data-s2-allow-clear');
        }

        const lbl = document.getElementById('pdLocalLabel');
        if (lbl) lbl.textContent = multi ? 'Locales' : 'Local';

        if (window.KyoSelect2) window.KyoSelect2.init(sel);
        else if ($el) $el.select2({
            width: '100%',
            placeholder: multi ? 'Seleccioná uno o más locales' : 'Elegí un local',
            allowClear: !!multi
        });

        if (prev.length) {
            const val = multi ? prev.map(String) : String(prev[0]);
            if ($el) $el.val(val).trigger('change');
            else sel.value = String(prev[0]);
        }
    }

    async function cargarLocales() {
        const r = await pdFetch('/Locales/Lista');
        const data = await r.json();
        const sel = document.getElementById('pdLocal');
        const multi = !id;
        sel.innerHTML = '';
        if (!multi) {
            const ph = document.createElement('option');
            ph.value = '';
            ph.textContent = 'Elegí un local';
            sel.appendChild(ph);
        }
        (data || []).forEach(l => {
            const o = document.createElement('option');
            o.value = l.Id;
            o.textContent = l.Nombre || ('Local ' + l.Id);
            sel.appendChild(o);
        });
        configurarModoLocales(multi);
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
                const sug = l.CantidadSugerida != null ? l.CantidadSugerida : null;
                const pedLocal = l.CantidadPedidoLocal;
                const ajustado = pedLocal != null && Math.abs(Number(l.Cantidad || 0) - Number(pedLocal)) > 0.0001;
                const verSug = !!document.getElementById('pdVerSugerido')?.checked;
                if (ajustado) row.classList.add('pd-line--ajustado');
                row.innerHTML = `
                    <div class="pd-line-top">
                        <div class="pd-line-main">
                            <div class="pd-line-name"><span class="${claseTipo(tipo)}">${etiquetaTipo(tipo)}</span> ${esc(l.Insumo)}</div>
                            <div class="pd-line-meta">${esc(l.Sku) || 'Sin SKU'} · ${esc(l.Proveedor) || 'Sin proveedor'}${l.Presentacion ? ' · ' + esc(l.Presentacion) : ''}</div>
                        </div>
                        <div class="pd-metrics" title="Jerarquía: stock · teórico · pedido local · (sugerido)">
                            <span class="pd-metric pd-metric--stock">
                                <em>Stock del local</em>
                                <b>${l.Stock != null ? fmtQty(l.Stock, 2) : '—'}</b>
                            </span>
                            <span class="pd-metric pd-metric--teo">
                                <em>Teórico</em>
                                <b>${l.ConsumoTeorico != null ? fmtQty(l.ConsumoTeorico, 4) : '—'}</b>
                            </span>
                            <span class="pd-metric pd-metric--local">
                                <em>Pedido local</em>
                                <b>${pedLocal != null ? fmtQty(pedLocal, 4) : '—'}</b>
                            </span>
                            <span class="pd-metric pd-metric--sug" ${verSug ? '' : 'hidden'}>
                                <em>Sugerido</em>
                                <b>${sug != null ? fmtQty(sug, 4) : '—'}</b>
                            </span>
                        </div>
                        <div class="pd-subtotal">${money(sub)}</div>
                        <button type="button" class="pd-del" data-del="${i}" title="Quitar" ${bloqueado ? 'disabled' : ''}><i class="fa fa-times"></i></button>
                    </div>
                    <div class="pd-facts">
                        ${dato('Marca', l.Marca)}
                        ${dato('Presentación', l.Presentacion)}
                        ${dato('UM', l.UnidadMedida)}
                        <span class="pd-fact-precio"><em>Precio por presentación</em>${money(l.PrecioUnitario)}</span>
                        ${dato('Entrega', l.DiaEntrega)}
                        <label class="pd-pedir">A pedir (Compras)<input class="pd-cant" data-k="Cantidad" data-i="${i}" value="${esc(l.Cantidad ?? 0)}" ${bloqueado ? 'disabled' : ''} /></label>
                        <label class="pd-motivo ${ajustado ? 'pd-motivo--req' : ''}">Motivo ajuste
                            <input class="pd-motivo-inp" data-k="MotivoAjuste" data-i="${i}" value="${esc(l.MotivoAjuste || '')}" placeholder="${ajustado ? 'Obligatorio si cambiás vs local' : ''}" ${bloqueado ? 'disabled' : ''} />
                        </label>
                    </div>`;
                box.appendChild(row);
            });
            body.appendChild(box);
        });
        const vacio = document.getElementById('pdLineasVacio');
        if (vacio) vacio.hidden = lineas.length > 0;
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
        if (!map.size) {
            const tr = document.createElement('tr');
            tr.innerHTML = `<td colspan="4" class="pd-pago-empty">${
                lineas.length
                    ? 'Cargá cantidades en «A pedir (Compras)» para ver el resumen por proveedor.'
                    : 'Sin líneas para comprar.'
            }</td>`;
            body.appendChild(tr);
        } else {
            map.forEach((n, prov) => {
                neto += n;
                const iva = n * ivaPct / 100;
                const tr = document.createElement('tr');
                tr.innerHTML = `<td>${esc(prov)}</td><td class="text-end">${money(n)}</td><td class="text-end">${money(iva)}</td><td class="text-end">${money(n + iva)}</td>`;
                body.appendChild(tr);
            });
        }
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
        document.querySelectorAll('#pdLineas [data-k="MotivoAjuste"]').forEach(el => {
            const i = Number(el.dataset.i);
            if (!lineas[i]) return;
            lineas[i].MotivoAjuste = (el.value || '').trim() || null;
        });
    }

    function payload(idLocalOverride) {
        leerInputs();
        const locales = localesSeleccionados();
        return {
            Id: id,
            IdLocal: idLocalOverride != null ? idLocalOverride : (locales[0] || 0),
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
        const locales = localesSeleccionados();
        if (!locales.length) return advertenciaModal('Elegí al menos un local.');
        leerInputs();
        const sinMotivo = lineas.filter(l =>
            l.CantidadPedidoLocal != null
            && Math.abs(Number(l.Cantidad || 0) - Number(l.CantidadPedidoLocal)) > 0.0001
            && !String(l.MotivoAjuste || '').trim());
        if (sinMotivo.length) {
            const ok = await confirmarModal(
                `Hay ${sinMotivo.length} línea(s) con cantidad distinta al pedido del local y sin motivo. ¿Guardar igual?`,
                { title: 'Motivo de ajuste', okText: 'Sí, guardar', cancelText: 'Revisar' });
            if (!ok) return;
        }

        // Nuevo + varios locales → un pedido por local (mismo detalle). Compatible con IdLocal único.
        if (!id && locales.length > 1) {
            let ok = 0;
            let lastMsg = '';
            for (const idLocal of locales) {
                const r = await pdFetch('/Pedidos/Guardar', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify(Object.assign(payload(idLocal), { Id: 0 }))
                });
                const data = await r.json();
                if (!r.ok || data.valor === false) {
                    lastMsg = data.mensaje || 'No se pudo guardar.';
                    continue;
                }
                ok++;
            }
            if (ok === 0) return errorModal(lastMsg || 'No se pudo guardar ningún pedido.');
            exitoModal(ok === locales.length
                ? `Se crearon ${ok} pedidos (uno por local).`
                : `Se crearon ${ok} de ${locales.length} pedidos.`);
            window.location.href = '/Pedidos';
            return;
        }

        const r = await pdFetch('/Pedidos/Guardar', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(payload(locales[0]))
        });
        const data = await r.json();
        if (!r.ok || data.valor === false) return errorModal(data.mensaje || 'No se pudo guardar.');
        id = data.id || id;
        root.dataset.id = id;
        document.getElementById('pdTitulo').textContent = 'Pedido #' + id;
        history.replaceState(null, '', '/Pedidos/Editor/' + id);
        configurarModoLocales(false);
        const $loc = window.jQuery && jQuery('#pdLocal');
        if ($loc) $loc.val(String(locales[0])).trigger('change');
        else document.getElementById('pdLocal').value = String(locales[0]);
        exitoModal(data.mensaje || 'Pedido guardado.');
    }

    async function sugerir() {
        if (bloqueado) return advertenciaModal('Este pedido ya no se edita.');
        const locales = localesSeleccionados();
        if (!locales.length) return advertenciaModal('Elegí el local.');
        if (locales.length > 1) {
            return advertenciaModal('Para el sugerido elegí un solo local (usa stock y ventas de ese local).');
        }
        const idLocal = locales[0];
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
        if (lineas.length && !(await confirmarModal('Esto reemplaza las líneas actuales por el pedido sugerido del ranking.', {
            title: 'Pedido sugerido',
            okText: 'Sí, cargar sugerido',
            cancelText: 'Cancelar'
        }))) return;
        lineas = (data.Lineas || []).map(l => Object.assign({}, l, {
            CantidadSugerida: l.CantidadSugerida != null ? l.CantidadSugerida : l.Cantidad,
            CantidadPedidoLocal: l.CantidadPedidoLocal != null ? l.CantidadPedidoLocal : null,
            MotivoAjuste: l.MotivoAjuste || null
        }));
        pintar();
        document.getElementById('pdLineas')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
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
        configurarModoLocales(false);
        const $loc = window.jQuery && jQuery('#pdLocal');
        if ($loc) $loc.val(String(p.IdLocal)).trigger('change');
        else document.getElementById('pdLocal').value = p.IdLocal;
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
            CantidadPedidoLocal: null,
            DiaEntrega: it.DiaEntrega || '',
            EstadoLinea: 'Pendiente',
            Stock: null,
            ConsumoTeorico: null,
            CantidadSugerida: null,
            MotivoAjuste: null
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
        if (!e.target.dataset) return;
        if (e.target.dataset.k === 'MotivoAjuste') {
            leerInputs();
            return;
        }
        if (e.target.dataset.k !== 'Cantidad') return;
        leerInputs();
        const i = Number(e.target.dataset.i);
        const row = e.target.closest('.pd-line');
        const cell = row?.querySelector('.pd-subtotal');
        if (cell && lineas[i]) cell.textContent = money(Number(lineas[i].Cantidad || 0) * Number(lineas[i].PrecioUnitario || 0));
        if (lineas[i]) {
            const ped = lineas[i].CantidadPedidoLocal;
            const aj = ped != null && Math.abs(Number(lineas[i].Cantidad || 0) - Number(ped)) > 0.0001;
            row?.classList.toggle('pd-line--ajustado', aj);
            const lab = row?.querySelector('.pd-motivo');
            lab?.classList.toggle('pd-motivo--req', aj);
        }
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
    document.getElementById('pdVerSugerido')?.addEventListener('change', () => {
        leerInputs();
        pintar();
    });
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

    const params = new URLSearchParams(window.location.search);
    const modoSugerido = params.get('sugerido') === '1';
    if (modoSugerido) {
        const panel = document.getElementById('pdPanelSugerido');
        panel?.classList.add('pd-panel-sugerido--focus');
        setTimeout(() => panel?.scrollIntoView({ behavior: 'smooth', block: 'center' }), 200);
    }

    Promise.all([cargarLocales(), cargarEstados('Borrador'), cargarCatalogo()])
        .then(() => { if (id) return abrir(); })
        .catch(e => errorModal(e.message));
})();
