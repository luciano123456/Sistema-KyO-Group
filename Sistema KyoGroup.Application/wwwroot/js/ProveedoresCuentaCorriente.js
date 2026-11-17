/* ============================================================================
 * ProveedoresCuentaCorriente.js — Vista master-detail global CC
 * ============================================================================ */

let pccGridMovimientos = null;
let pccProveedorSeleccionado = null;
let pccListaCache = [];

const pccToken = () => localStorage.getItem('JwtToken') || (typeof token !== 'undefined' ? token : '');

function pccAuthHeaders(extra = {}) {
    const t = pccToken();
    return t
        ? { 'Authorization': 'Bearer ' + t, 'Content-Type': 'application/json', ...extra }
        : { 'Content-Type': 'application/json', ...extra };
}

async function pccFetchJson(url, options = {}) {
    const res = await fetch(url, { ...options, headers: pccAuthHeaders(options.headers || {}) });
    if (!res.ok) {
        let msg = res.statusText;
        try { const j = await res.json(); msg = j?.mensaje || msg; } catch { /* ignore */ }
        throw new Error(msg);
    }
    const ct = res.headers.get('content-type') || '';
    return ct.includes('application/json') ? res.json() : res.text();
}

const pccFmtMoney = v => {
    const n = Number(v ?? 0);
    return new Intl.NumberFormat('es-AR', { style: 'currency', currency: 'ARS', maximumFractionDigits: 2 }).format(n);
};

const pccFmtDate = v => {
    if (!v) return '';
    try { return new Date(v).toLocaleDateString('es-AR'); }
    catch { return String(v); }
};

function pccSaldoClass(saldo) {
    const n = Number(saldo ?? 0);
    if (n > 0) return 'positivo';
    if (n < 0) return 'negativo';
    return 'cero';
}

/* ===================== Init ===================== */
$(document).ready(function () {
    pccCargarProveedores();

    let debounceTimer;
    document.getElementById('pccBuscar')?.addEventListener('input', function () {
        clearTimeout(debounceTimer);
        debounceTimer = setTimeout(pccCargarProveedores, 350);
    });

    document.getElementById('pccSoloConSaldo')?.addEventListener('change', pccCargarProveedores);
    document.getElementById('pccBtnPagoMasivo')?.addEventListener('click', pccAbrirMasivo);
    pccInitMasivo();
});

/* ===================== Master: proveedores ===================== */
async function pccCargarProveedores() {
    const buscar = document.getElementById('pccBuscar')?.value?.trim() || '';
    const soloConSaldo = document.getElementById('pccSoloConSaldo')?.checked || false;
    const params = new URLSearchParams();
    if (buscar) params.set('buscar', buscar);
    if (soloConSaldo) params.set('soloConSaldo', 'true');

    const container = document.getElementById('pccListaProveedores');
    if (!container) return;

    try {
        const data = await pccFetchJson(`/ProveedoresCuentaCorriente/Proveedores?${params}`);
        pccListaCache = data || [];
        pccRenderListaProveedores(pccListaCache);

        if (pccProveedorSeleccionado) {
            const still = pccListaCache.find(p => p.Id === pccProveedorSeleccionado);
            if (still) pccSeleccionarProveedor(still.Id, still.Nombre, still.Saldo, false);
        }
    } catch (err) {
        console.error(err);
        container.innerHTML = '<div class="pg-cc-empty text-danger p-3 text-center">Error al cargar proveedores.</div>';
    }
}

function pccRenderListaProveedores(lista) {
    const container = document.getElementById('pccListaProveedores');
    if (!container) return;

    if (!lista.length) {
        container.innerHTML = '<div class="pg-cc-empty text-muted-cc p-3 text-center">Sin resultados.</div>';
        return;
    }

    container.innerHTML = lista.map(p => {
        const active = pccProveedorSeleccionado === p.Id ? ' is-active' : '';
        const cuit = p.Cuit ? `<div class="pg-cc-cuit">${pccHtml(p.Cuit)}</div>` : '';
        return `
            <div class="pg-cc-proveedor-item${active}" data-id="${p.Id}" data-nombre="${pccAttr(p.Nombre)}" data-saldo="${p.Saldo ?? 0}">
                <div>
                    <div class="pg-cc-nombre">${pccHtml(p.Nombre)}</div>
                    ${cuit}
                </div>
                <div class="pg-cc-saldo ${pccSaldoClass(p.Saldo)}">${pccFmtMoney(p.Saldo)}</div>
            </div>`;
    }).join('');

    container.querySelectorAll('.pg-cc-proveedor-item').forEach(el => {
        el.addEventListener('click', () => {
            pccSeleccionarProveedor(
                Number(el.dataset.id),
                el.dataset.nombre || '',
                Number(el.dataset.saldo || 0)
            );
        });
    });
}

function pccHtml(str) {
    return String(str || '')
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;');
}

function pccAttr(str) {
    return pccHtml(str);
}

function pccSeleccionarProveedor(id, nombre, saldo, recargar = true) {
    pccProveedorSeleccionado = id;

    document.querySelectorAll('.pg-cc-proveedor-item').forEach(el => {
        el.classList.toggle('is-active', Number(el.dataset.id) === id);
    });

    document.getElementById('pccDetalleTitulo').textContent = nombre || 'Proveedor';
    document.getElementById('pccKpiProveedor').textContent = nombre || '—';

    if (recargar) pccCargarMovimientos();
    else {
        const kpiSaldo = document.getElementById('pccKpiSaldoActual');
        if (kpiSaldo) kpiSaldo.textContent = pccFmtMoney(saldo);
    }
}

/* ===================== Detail: movimientos + KPIs ===================== */
async function pccCargarMovimientos() {
    const id = pccProveedorSeleccionado;
    if (!id) {
        advertenciaModal('Seleccione un proveedor.');
        return;
    }

    const params = new URLSearchParams({ idProveedor: id });
    const fd = document.getElementById('pccFechaDesde')?.value;
    const fh = document.getElementById('pccFechaHasta')?.value;
    const tipo = document.getElementById('pccTipoMov')?.value;
    if (fd) params.set('fechaDesde', fd);
    if (fh) params.set('fechaHasta', fh);
    if (tipo) params.set('tipoMov', tipo);

    try {
        const [movs, resumen] = await Promise.all([
            pccFetchJson(`/ProveedoresCuentaCorriente/Movimientos?${params}`),
            pccFetchJson(`/ProveedoresCuentaCorriente/Resumen?${params}`)
        ]);

        pccActualizarKpis(resumen);
        pccConfigGridMovimientos(movs || []);
    } catch (err) {
        console.error(err);
        errorModal('No se pudieron cargar los movimientos.');
    }
}

function pccActualizarKpis(r) {
    const set = (id, val) => { const el = document.getElementById(id); if (el) el.textContent = pccFmtMoney(val); };
    set('pccKpiSaldoAnterior', r?.SaldoAnterior);
    set('pccKpiDebe', r?.Debe);
    set('pccKpiHaber', r?.Haber);
    set('pccKpiSaldoActual', r?.SaldoActual);
}

function pccConSaldoAcumulado(rows) {
    const list = Array.isArray(rows) ? rows.slice() : [];
    list.sort((a, b) => {
        const da = new Date(a.Fecha || 0).getTime();
        const db = new Date(b.Fecha || 0).getTime();
        if (da !== db) return da - db;
        return Number(a.Id || 0) - Number(b.Id || 0);
    });
    let saldo = 0;
    return list.map(m => {
        saldo += Number(m.Debe || 0) - Number(m.Haber || 0);
        return { ...m, Saldo: saldo };
    });
}

function pccRenderDebe(d, t) {
    if (t !== 'display') return d;
    const n = Number(d || 0);
    if (!n) return `<span class="cc-amt cc-amt--muted">${pccFmtMoney(0)}</span>`;
    return `<span class="cc-amt cc-amt--debe">${pccFmtMoney(n)}</span>`;
}

function pccRenderHaber(d, t) {
    if (t !== 'display') return d;
    const n = Number(d || 0);
    if (!n) return `<span class="cc-amt cc-amt--muted">${pccFmtMoney(0)}</span>`;
    return `<span class="cc-amt cc-amt--haber">${pccFmtMoney(n)}</span>`;
}

function pccRenderSaldo(d, t) {
    if (t !== 'display') return d;
    const n = Number(d || 0);
    const cls = n > 0 ? 'is-positivo' : (n < 0 ? 'is-negativo' : '');
    return `<span class="cc-amt cc-amt--saldo ${cls}">${pccFmtMoney(n)}</span>`;
}

function pccConfigGridMovimientos(data) {
    const rows = pccConSaldoAcumulado(data);
    const cols = [
        columnaGridId(),
        { data: 'Fecha', render: (d, t) => t === 'display' ? pccFmtDate(d) : d },
        { data: 'TipoMov' },
        { data: 'Concepto' },
        { data: 'Debe', className: 'text-end', render: pccRenderDebe },
        { data: 'Haber', className: 'text-end', render: pccRenderHaber },
        { data: 'Saldo', className: 'text-end', render: pccRenderSaldo }
    ];

    if (!pccGridMovimientos) {
        kyoEnsureFilterRow('#grd_PccMovimientos');
        pccGridMovimientos = $('#grd_PccMovimientos').DataTable({
            data: rows,
            language: window.kyoDtLanguageEs,
            scrollX: false,
            columns: cols,
            order: [[1, 'asc'], [0, 'asc']],
            pageLength: 25,
            orderCellsTop: true,
            initComplete: async function () {
                await kyoBindColumnFilters(this.api(), {
                    columns: [
                        { index: 0, filterType: 'text', placeholder: 'Id…' },
                        { index: 1, filterType: 'text', placeholder: 'Fecha…' },
                        { index: 2, filterType: 'text', placeholder: 'Tipo…' },
                        { index: 3, filterType: 'text', placeholder: 'Concepto…' },
                        { index: 4, filterType: 'text', placeholder: 'Debe…' },
                        { index: 5, filterType: 'text', placeholder: 'Haber…' },
                        { index: 6, filterType: 'text', placeholder: 'Saldo…' }
                    ],
                    skipIndexes: []
                });
            }
        });
    } else {
        if (pccGridMovimientos.columns().count() !== cols.length) {
            pccGridMovimientos.destroy();
            pccGridMovimientos = null;
            $('#grd_PccMovimientos').find('tbody').empty();
            return pccConfigGridMovimientos(data);
        }
        pccGridMovimientos.clear().rows.add(rows).draw();
    }
}

/* ===================== Pago masivo ===================== */
let pccMasivoData = [];
let pccMasivoElegidas = new Map();
let pccMasivoCuentas = [];
let pccMasivoSucio = false;
let pccMasivoAbierto = false;

function pccHoy() {
    const d = new Date();
    const m = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${d.getFullYear()}-${m}-${day}`;
}

function pccFmtCant(n) {
    return new Intl.NumberFormat('es-AR', { maximumFractionDigits: 2 }).format(Number(n || 0));
}

function pccInitMasivo() {
    const root = document.getElementById('pccMasivo');
    if (!root) return;
    if (root.parentElement !== document.body) document.body.appendChild(root);

    root.querySelectorAll('[data-pcc-masivo-cerrar]').forEach(el => {
        el.addEventListener('click', () => pccCerrarMasivo(false));
    });
    document.getElementById('pccMasivoTodas')?.addEventListener('click', () => pccMasivoMarcar(true));
    document.getElementById('pccMasivoNinguna')?.addEventListener('click', () => pccMasivoMarcar(false));
    document.getElementById('pccMasivoBuscar')?.addEventListener('input', pccRenderMasivo);
    document.getElementById('pccMasivoPagar')?.addEventListener('click', pccConfirmarMasivo);
    document.addEventListener('keydown', (e) => {
        if (!pccMasivoAbierto || e.key !== 'Escape') return;
        if (document.getElementById('kyoConfirmRoot')?.classList.contains('is-open')) return;
        pccCerrarMasivo(false);
    });

    const body = document.getElementById('pccMasivoBody');
    body?.addEventListener('change', pccMasivoOnChange);
    body?.addEventListener('input', pccMasivoOnImporte);
    body?.addEventListener('blur', pccMasivoOnBlur, true);
}

async function pccAbrirMasivo() {
    const root = document.getElementById('pccMasivo');
    if (!root) return;
    root.hidden = false;
    document.body.classList.add('pcc-masivo-open');
    pccMasivoAbierto = true;
    pccMasivoSucio = false;

    const fecha = document.getElementById('pccMasivoFecha');
    if (fecha && !fecha.value) fecha.value = pccHoy();

    const body = document.getElementById('pccMasivoBody');
    if (body) body.innerHTML = '<div class="pcc-masivo-empty">Cargando lo que le debés a cada proveedor…</div>';

    try {
        await pccCargarCuentasMasivo();
        pccMasivoData = await pccFetchJson('/ProveedoresCuentaCorriente/DeudaCompras') || [];
        pccMasivoElegidas = new Map();
        pccMasivoMarcar(true, false);
    } catch (err) {
        console.error(err);
        if (body) body.innerHTML = `<div class="pcc-masivo-empty">${pccHtml(err.message || 'No se pudo cargar la deuda.')}</div>`;
    }
}

async function pccCerrarMasivo(forzar) {
    if (!forzar && pccMasivoSucio && pccMasivoElegidas.size) {
        const ok = await confirmarModal('Hay compras marcadas. ¿Cerrar sin pagar?', {
            title: 'Cerrar pago masivo',
            okText: 'Cerrar',
            cancelText: 'Seguir acá'
        });
        if (!ok) return;
    }
    const root = document.getElementById('pccMasivo');
    if (root) root.hidden = true;
    document.body.classList.remove('pcc-masivo-open');
    pccMasivoAbierto = false;
}

async function pccCargarCuentasMasivo() {
    if (pccMasivoCuentas.length) return;
    const data = await pccFetchJson('/Cuentas/Lista?soloActivas=true');
    pccMasivoCuentas = Array.isArray(data) ? data : [];
    const sel = document.getElementById('pccMasivoCuenta');
    if (!sel) return;
    const actual = sel.value;
    sel.innerHTML = '<option value="">Elegí la cuenta…</option>' + pccMasivoCuentas.map(c => {
        const extra = c.Tipo ? ` · ${pccHtml(c.Tipo)}` : '';
        return `<option value="${c.Id}">${pccHtml(c.Nombre)}${extra}</option>`;
    }).join('');
    if (actual) sel.value = actual;
    else if (pccMasivoCuentas.length === 1) sel.value = String(pccMasivoCuentas[0].Id);
}

function pccMasivoMarcar(marcar, sucio) {
    pccMasivoElegidas = new Map();
    if (marcar) {
        pccMasivoData.forEach(p => {
            (p.Compras || []).forEach(c => {
                pccMasivoElegidas.set(c.IdCompra, Number(c.Pendiente || 0));
            });
        });
    }
    if (sucio !== false) pccMasivoSucio = true;
    pccRenderMasivo();
}

function pccMasivoFiltradas() {
    const q = (document.getElementById('pccMasivoBuscar')?.value || '').trim().toLowerCase();
    if (!q) return pccMasivoData;
    return pccMasivoData.filter(p => {
        const cab = `${p.Nombre || ''} ${p.Cuit || ''}`.toLowerCase();
        if (cab.includes(q)) return true;
        return (p.Compras || []).some(c => {
            if (String(c.IdCompra).includes(q)) return true;
            if ((c.Local || '').toLowerCase().includes(q)) return true;
            return (c.Items || []).some(it => (it.Nombre || '').toLowerCase().includes(q));
        });
    }).map(p => {
        if (`${p.Nombre || ''} ${p.Cuit || ''}`.toLowerCase().includes(q)) return p;
        return {
            ...p,
            Compras: (p.Compras || []).filter(c => {
                if (String(c.IdCompra).includes(q)) return true;
                if ((c.Local || '').toLowerCase().includes(q)) return true;
                return (c.Items || []).some(it => (it.Nombre || '').toLowerCase().includes(q));
            })
        };
    });
}

function pccRenderMasivo() {
    const body = document.getElementById('pccMasivoBody');
    if (!body) return;
    const scroll = body.scrollTop;
    const lista = pccMasivoFiltradas();

    const chips = document.getElementById('pccMasivoChips');
    const deuda = pccMasivoData.reduce((a, p) => a + Number(p.DeudaCompras || 0), 0);
    const compras = pccMasivoData.reduce((a, p) => a + (p.Compras || []).length, 0);
    if (chips) {
        chips.innerHTML = `
            <span>${pccMasivoData.length} proveedor${pccMasivoData.length === 1 ? '' : 'es'}</span>
            <span>${compras} compra${compras === 1 ? '' : 's'} con deuda</span>
            <span>Total adeudado ${pccFmtMoney(deuda)}</span>`;
    }

    if (!pccMasivoData.length) {
        body.innerHTML = '<div class="pcc-masivo-empty">No hay compras pendientes de pago. Cuando una compra quede en cuenta corriente, aparece acá.</div>';
        pccActualizarTotalMasivo();
        return;
    }
    if (!lista.length) {
        body.innerHTML = '<div class="pcc-masivo-empty">Ningún proveedor coincide con la búsqueda.</div>';
        pccActualizarTotalMasivo();
        return;
    }

    body.innerHTML = lista.map(pccHtmlProveedorMasivo).join('');
    body.querySelectorAll('.pcc-masivo-prov-check').forEach(chk => {
        const id = Number(chk.dataset.prov);
        const prov = pccMasivoData.find(x => x.Id === id);
        const comprasProv = prov?.Compras || [];
        const marcadas = comprasProv.filter(c => pccMasivoElegidas.has(c.IdCompra)).length;
        chk.checked = marcadas > 0 && marcadas === comprasProv.length;
        chk.indeterminate = marcadas > 0 && marcadas < comprasProv.length;
    });
    body.scrollTop = scroll;
    pccActualizarTotalMasivo();
}

function pccHtmlProveedorMasivo(p) {
    const compras = p.Compras || [];
    const sel = compras.reduce((a, c) => a + (pccMasivoElegidas.get(c.IdCompra) || 0), 0);
    let otros = '';
    const delta = Number(p.Otros || 0);
    if (delta > 0.009) {
        otros = `<p class="pcc-masivo-otros">Además hay ${pccFmtMoney(delta)} de gastos u otros movimientos. Este pago no los cancela.</p>`;
    } else if (delta < -0.009) {
        otros = `<p class="pcc-masivo-otros">La cuenta tiene ${pccFmtMoney(Math.abs(delta))} de créditos que no están aplicados a estas compras.</p>`;
    }

    return `
        <article class="pcc-masivo-card">
            <header class="pcc-masivo-card-head">
                <label class="pcc-masivo-check">
                    <input type="checkbox" class="pcc-masivo-prov-check" data-prov="${p.Id}" />
                    <span>
                        <strong>${pccHtml(p.Nombre)}</strong>
                        ${p.Cuit ? `<small>${pccHtml(p.Cuit)}</small>` : ''}
                    </span>
                </label>
                <div class="pcc-masivo-card-nums">
                    <div>
                        <span>Le debés</span>
                        <b>${pccFmtMoney(p.DeudaCompras)}</b>
                    </div>
                    <div>
                        <span>Vas a pagar</span>
                        <b class="is-pay" data-prov-total="${p.Id}">${pccFmtMoney(sel)}</b>
                    </div>
                </div>
            </header>
            ${otros}
            <div class="pcc-masivo-compras">
                ${compras.map(pccHtmlCompraMasivo).join('')}
            </div>
        </article>`;
}

function pccHtmlCompraMasivo(c) {
    const marcada = pccMasivoElegidas.has(c.IdCompra);
    const importe = marcada ? pccMasivoElegidas.get(c.IdCompra) : Number(c.Pendiente || 0);
    const items = c.Items || [];
    const lineas = items.length
        ? items.map(it => `
            <li>
                <span>${pccHtml(it.Nombre)}</span>
                <span>${pccFmtCant(it.Cantidad)}${it.Unidad ? ' ' + pccHtml(it.Unidad) : ''}</span>
                <span>${pccFmtMoney(it.Subtotal)}</span>
            </li>`).join('')
        : '<li class="is-empty"><span>Esta compra no tiene insumos cargados.</span></li>';

    const yaPago = Number(c.Pagado || 0) > 0.009
        ? `<span>Ya pagado ${pccFmtMoney(c.Pagado)}</span>`
        : '';

    return `
        <div class="pcc-masivo-compra${marcada ? ' is-on' : ''}" data-compra-row="${c.IdCompra}">
            <label class="pcc-masivo-check">
                <input type="checkbox" class="pcc-masivo-compra-check" data-compra="${c.IdCompra}" ${marcada ? 'checked' : ''} />
                <span>
                    <strong>Compra #${c.IdCompra}</strong>
                    <small>${pccFmtDate(c.Fecha)}${c.Local ? ' · ' + pccHtml(c.Local) : ''}</small>
                </span>
            </label>
            <ul class="pcc-masivo-items">${lineas}</ul>
            <div class="pcc-masivo-compra-pay">
                <div class="pcc-masivo-compra-meta">
                    <span>Compra ${pccFmtMoney(c.Importe)}</span>
                    ${yaPago}
                    <span>Pendiente ${pccFmtMoney(c.Pendiente)}</span>
                </div>
                <label>
                    <span>A pagar</span>
                    <input type="number" class="pcc-masivo-importe" data-compra="${c.IdCompra}" data-max="${c.Pendiente}"
                           min="0" max="${c.Pendiente}" step="0.01" value="${Number(importe).toFixed(2)}" ${marcada ? '' : 'disabled'} />
                </label>
            </div>
        </div>`;
}

function pccMasivoOnChange(e) {
    const t = e.target;
    if (t.classList.contains('pcc-masivo-prov-check')) {
        const id = Number(t.dataset.prov);
        const prov = pccMasivoData.find(p => p.Id === id);
        (prov?.Compras || []).forEach(c => {
            if (t.checked) pccMasivoElegidas.set(c.IdCompra, Number(c.Pendiente || 0));
            else pccMasivoElegidas.delete(c.IdCompra);
        });
        pccMasivoSucio = true;
        pccRenderMasivo();
        return;
    }
    if (t.classList.contains('pcc-masivo-compra-check')) {
        const id = Number(t.dataset.compra);
        const max = pccPendienteCompra(id);
        if (t.checked) pccMasivoElegidas.set(id, max);
        else pccMasivoElegidas.delete(id);
        pccMasivoSucio = true;
        pccRenderMasivo();
    }
}

function pccMasivoOnImporte(e) {
    const t = e.target;
    if (!t.classList.contains('pcc-masivo-importe')) return;
    const id = Number(t.dataset.compra);
    const max = Number(t.dataset.max || 0);
    let n = Number(t.value);
    if (!Number.isFinite(n) || n <= 0) {
        pccMasivoElegidas.delete(id);
    } else {
        if (n > max) n = max;
        pccMasivoElegidas.set(id, Math.round(n * 100) / 100);
        const chk = document.querySelector(`.pcc-masivo-compra-check[data-compra="${id}"]`);
        if (chk) chk.checked = true;
        t.closest('.pcc-masivo-compra')?.classList.add('is-on');
    }
    pccMasivoSucio = true;
    pccActualizarTotalesParciales();
}

function pccMasivoOnBlur(e) {
    const t = e.target;
    if (!t.classList?.contains('pcc-masivo-importe')) return;
    const id = Number(t.dataset.compra);
    if (!pccMasivoElegidas.has(id)) {
        t.value = Number(t.dataset.max || 0).toFixed(2);
        t.disabled = true;
        t.closest('.pcc-masivo-compra')?.classList.remove('is-on');
        const chk = document.querySelector(`.pcc-masivo-compra-check[data-compra="${id}"]`);
        if (chk) chk.checked = false;
        pccRenderMasivo();
        return;
    }
    t.value = Number(pccMasivoElegidas.get(id)).toFixed(2);
}

function pccPendienteCompra(id) {
    for (const p of pccMasivoData) {
        const c = (p.Compras || []).find(x => x.IdCompra === id);
        if (c) return Number(c.Pendiente || 0);
    }
    return 0;
}

function pccActualizarTotalesParciales() {
    pccMasivoData.forEach(p => {
        const sel = (p.Compras || []).reduce((a, c) => a + (pccMasivoElegidas.get(c.IdCompra) || 0), 0);
        const el = document.querySelector(`[data-prov-total="${p.Id}"]`);
        if (el) el.textContent = pccFmtMoney(sel);
        const chk = document.querySelector(`.pcc-masivo-prov-check[data-prov="${p.Id}"]`);
        if (chk) {
            const marcadas = (p.Compras || []).filter(c => pccMasivoElegidas.has(c.IdCompra)).length;
            const total = (p.Compras || []).length;
            chk.checked = marcadas > 0 && marcadas === total;
            chk.indeterminate = marcadas > 0 && marcadas < total;
        }
    });
    pccActualizarTotalMasivo();
}

function pccActualizarTotalMasivo() {
    let total = 0;
    let compras = 0;
    const provs = new Set();
    pccMasivoElegidas.forEach((importe, id) => {
        if (importe <= 0) return;
        total += importe;
        compras++;
        const prov = pccMasivoData.find(p => (p.Compras || []).some(c => c.IdCompra === id));
        if (prov) provs.add(prov.Id);
    });
    const resumen = document.getElementById('pccMasivoResumen');
    const totalEl = document.getElementById('pccMasivoTotal');
    const btn = document.getElementById('pccMasivoPagar');
    if (resumen) {
        resumen.textContent = compras
            ? `${provs.size} proveedor${provs.size === 1 ? '' : 'es'} · ${compras} compra${compras === 1 ? '' : 's'}`
            : 'Nada seleccionado';
    }
    if (totalEl) totalEl.textContent = pccFmtMoney(total);
    if (btn) btn.disabled = compras === 0;
}

async function pccConfirmarMasivo() {
    const items = [];
    pccMasivoElegidas.forEach((importe, id) => {
        if (importe > 0) items.push({ IdCompra: id, Importe: Math.round(importe * 100) / 100 });
    });
    if (!items.length) {
        advertenciaModal('Elegí al menos una compra.');
        return;
    }
    const idCuenta = Number(document.getElementById('pccMasivoCuenta')?.value || 0);
    if (!idCuenta) {
        advertenciaModal('Elegí la cuenta de la que sale el dinero.');
        document.getElementById('pccMasivoCuenta')?.focus();
        return;
    }

    const porProv = new Map();
    items.forEach(item => {
        const prov = pccMasivoData.find(p => (p.Compras || []).some(c => c.IdCompra === item.IdCompra));
        if (!prov) return;
        if (!porProv.has(prov.Id)) porProv.set(prov.Id, { nombre: prov.Nombre, compras: 0, total: 0 });
        const g = porProv.get(prov.Id);
        g.compras += 1;
        g.total += item.Importe;
    });
    const total = items.reduce((a, x) => a + x.Importe, 0);
    const cuenta = pccMasivoCuentas.find(c => Number(c.Id) === idCuenta);
    const lista = [...porProv.values()].map(g =>
        `${g.nombre}: ${g.compras} compra${g.compras === 1 ? '' : 's'} · ${pccFmtMoney(g.total)}`);

    const ok = await confirmarModal(
        `Vas a pagar ${pccFmtMoney(total)} desde ${cuenta?.Nombre || 'la cuenta elegida'}. Se genera un pago por proveedor y queda aplicado a cada compra.`,
        { title: 'Registrar pago masivo', okText: 'Sí, pagar', cancelText: 'Volver', list: lista }
    );
    if (!ok) return;

    const btn = document.getElementById('pccMasivoPagar');
    if (btn) btn.disabled = true;
    try {
        const res = await pccFetchJson('/ProveedoresCuentaCorriente/PagarMasivo', {
            method: 'POST',
            body: JSON.stringify({
                Fecha: document.getElementById('pccMasivoFecha')?.value || pccHoy(),
                IdCuenta: idCuenta,
                Concepto: document.getElementById('pccMasivoConcepto')?.value?.trim() || '',
                NotaInterna: document.getElementById('pccMasivoNota')?.value?.trim() || '',
                Items: items
            })
        });
        if (!res?.valor) {
            errorModal(res?.mensaje || 'No se pudo registrar el pago.');
            return;
        }
        exitoModal(res.mensaje || 'Pagos registrados.');
        pccMasivoSucio = false;
        pccMasivoElegidas = new Map();
        await pccCerrarMasivo(true);
        await pccCargarProveedores();
        if (pccProveedorSeleccionado) await pccCargarMovimientos();
    } catch (err) {
        errorModal(err.message || 'No se pudo registrar el pago.');
    } finally {
        if (btn) btn.disabled = pccMasivoElegidas.size === 0;
    }
}
