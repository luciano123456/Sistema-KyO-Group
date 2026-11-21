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

// Los que tienen saldo van primero: primero a los que les debemos (mayor deuda arriba),
// después los que nos deben a nosotros, y al final los que están en cero (por nombre).
function pccOrdenarPorSaldo(lista) {
    const grupo = (p) => {
        const s = Number(p.Saldo ?? 0);
        return s > 0 ? 0 : (s < 0 ? 1 : 2);
    };
    return [...lista].sort((a, b) => {
        const ga = grupo(a), gb = grupo(b);
        if (ga !== gb) return ga - gb;
        if (ga !== 2) {
            const d = Math.abs(Number(b.Saldo ?? 0)) - Math.abs(Number(a.Saldo ?? 0));
            if (d !== 0) return d;
        }
        return String(a.Nombre || '').localeCompare(String(b.Nombre || ''), 'es', { sensitivity: 'base' });
    });
}

// leyenda del saldo: positivo = se les debe, negativo = nos deben
function pccSaldoTitulo(saldo) {
    const n = Number(saldo ?? 0);
    if (n > 0) return 'Les debemos';
    if (n < 0) return 'Nos deben';
    return 'Sin saldo';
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
    pccInitCompra();
    pccInitPagoProveedor();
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
        pccListaCache = pccOrdenarPorSaldo(data || []);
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
                <div class="pg-cc-saldo ${pccSaldoClass(p.Saldo)}" title="${pccSaldoTitulo(p.Saldo)}">${pccFmtMoney(p.Saldo)}</div>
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

        pccCompraOlvidar(); // los pagos pudieron cambiar el estado de las compras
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

// Id de la compra a la que apunta un movimiento: en la CC, IdMov es el Id de la compra (no el Id del movimiento)
function pccIdCompraDeMov(m) {
    if (!m || String(m.TipoMov || '').toUpperCase() !== 'COMPRA') return 0;
    const n = Number(m.IdMov);
    return Number.isFinite(n) && n > 0 ? n : 0;
}

// En los movimientos de compra el concepto se vuelve un enlace + ojito que abre la compra sin salir de la pantalla
// Id del pago al que apunta un movimiento PAGO (IdMov = ProveedoresPago.Id). Sirve tanto para pagos sueltos como imputados a compras.
function pccIdPagoDeMov(m) {
    if (!m || String(m.TipoMov || '').toUpperCase() !== 'PAGO') return 0;
    const n = Number(m.IdMov);
    return Number.isFinite(n) && n > 0 ? n : 0;
}

function pccRenderConcepto(d, t, row) {
    if (t !== 'display') return d;
    const txt = pccHtml(d);

    // pagos: tachito para eliminarlos (pago a cuenta o imputado a compras, da igual)
    const idPago = pccIdPagoDeMov(row);
    if (idPago) {
        const tip = `Eliminar el pago #${idPago}`;
        return `<span class="pcc-concepto">`
            + `<button type="button" class="btn btn-sm rp-act rp-act-del pcc-del-pago pcc-ver-compra--ico" data-pago="${idPago}" data-importe="${Number(row.Haber || 0)}" data-concepto="${pccAttr(d)}" title="${tip}" aria-label="${tip}"><i class="fa fa-trash-o"></i></button>`
            + `<span class="pcc-concepto-txt">${txt}</span>`
            + `</span>`;
    }

    const idCompra = pccIdCompraDeMov(row);
    if (!idCompra) return txt;
    const tip = `Ver la compra #${idCompra}`;
    return `<span class="pcc-concepto">`
        + `<button type="button" class="btn btn-sm rp-act rp-act-view pcc-ver-compra pcc-ver-compra--ico" data-compra="${idCompra}" title="${tip}" aria-label="${tip}"><i class="fa fa-eye"></i></button>`
        + `<button type="button" class="pcc-ver-compra pcc-concepto-link" data-compra="${idCompra}" title="${tip}">${txt}</button>`
        + `</span>`;
}

function pccConfigGridMovimientos(data) {
    const rows = pccConSaldoAcumulado(data);
    const cols = [
        columnaGridId(),
        { data: 'Fecha', render: (d, t) => t === 'display' ? pccFmtDate(d) : d },
        { data: 'TipoMov' },
        { data: 'Concepto', render: pccRenderConcepto },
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

/* ===================== Ver compra (visor sin salir de la pantalla) ===================== */
// Reutiliza el renderer de ComprasDetalle.js (CompraDetalle.render) y el endpoint /Compras/EditarInfo.
// El estado de pago / local / unidad salen de /Compras/Lista filtrado por el proveedor elegido.
let pccCompraAbierta = false;
let pccCompraId = 0;
let pccCompraSeq = 0;
let pccCompraDatosCache = new Map();   // idCompra -> Promise<datos>
let pccCompraFilasCache = new Map();   // idProveedor -> Promise<Map<idCompra, fila>>

function pccCompraOlvidar() {
    pccCompraDatosCache = new Map();
    pccCompraFilasCache = new Map();
}

async function pccFetchCompra(url) {
    const res = await fetch(url, { headers: pccAuthHeaders() });
    if (res.status === 404) throw new Error('No se encontró la compra o no tenés acceso a ella.');
    if (res.status === 401 || res.status === 403) throw new Error('No tenés permiso para ver esta compra.');
    if (!res.ok) throw new Error('No se pudo cargar la compra (' + res.status + ').');
    return res.json();
}

function pccCompraDatos(id) {
    if (!pccCompraDatosCache.has(id)) {
        const p = pccFetchCompra('/Compras/EditarInfo?id=' + encodeURIComponent(id));
        p.catch(() => pccCompraDatosCache.delete(id));
        pccCompraDatosCache.set(id, p);
    }
    return pccCompraDatosCache.get(id);
}

// datos de lista de las compras del proveedor (local, unidad, pagado, pendiente, estado): una sola llamada por proveedor
function pccCompraFilas(idProveedor) {
    if (!pccCompraFilasCache.has(idProveedor)) {
        const p = pccFetchCompra('/Compras/Lista?IdProveedor=' + encodeURIComponent(idProveedor))
            .then(lista => new Map((Array.isArray(lista) ? lista : []).map(c => [Number(c.Id), c])));
        p.catch(() => pccCompraFilasCache.delete(idProveedor));
        pccCompraFilasCache.set(idProveedor, p);
    }
    return pccCompraFilasCache.get(idProveedor);
}

// ids de las compras visibles en el grid, en el orden y filtro actuales (para navegar con ‹ ›)
function pccComprasVisibles() {
    if (!pccGridMovimientos) return [];
    const ids = [];
    pccGridMovimientos.rows({ search: 'applied', order: 'current' }).data().each(m => {
        const id = pccIdCompraDeMov(m);
        if (id && !ids.includes(id)) ids.push(id);
    });
    return ids;
}

function pccCompraActualizarNav() {
    const ids = pccComprasVisibles();
    const i = ids.indexOf(pccCompraId);
    const prev = document.getElementById('pccCompraPrev');
    const next = document.getElementById('pccCompraNext');
    const pos = document.getElementById('pccCompraPos');
    if (prev) prev.disabled = i <= 0;
    if (next) next.disabled = i < 0 || i >= ids.length - 1;
    if (pos) pos.textContent = i >= 0 && ids.length > 1 ? `${i + 1} de ${ids.length}` : '';
}

function pccCompraNavegar(dir) {
    const ids = pccComprasVisibles();
    const i = ids.indexOf(pccCompraId);
    const destino = ids[i + dir];
    if (i >= 0 && destino) pccAbrirCompra(destino);
}

function pccInitCompra() {
    const root = document.getElementById('pccCompra');
    if (!root) return;
    if (root.parentElement !== document.body) document.body.appendChild(root);

    // ojito / concepto de las filas de compra (botones: el selector de filas del grid ya los ignora)
    $(document).on('click', '#grd_PccMovimientos .pcc-ver-compra', function (e) {
        e.preventDefault();
        e.stopPropagation();
        const id = Number(this.dataset.compra);
        if (id) pccAbrirCompra(id);
    });

    root.querySelectorAll('[data-pcc-compra-cerrar]').forEach(el => el.addEventListener('click', pccCerrarCompra));
    document.getElementById('pccCompraPrev')?.addEventListener('click', () => pccCompraNavegar(-1));
    document.getElementById('pccCompraNext')?.addEventListener('click', () => pccCompraNavegar(1));
    document.getElementById('pccCompraAbrir')?.addEventListener('click', () => {
        if (pccCompraId) window.location.href = '/Compras/NuevoModif/' + pccCompraId;
    });

    // botones del panel armados por KyoRowDetail (ej. "Ver orden #N") y reintentar
    document.getElementById('pccCompraBody')?.addEventListener('click', (e) => {
        const href = e.target.closest('[data-rd-href]');
        if (href) { window.location.href = href.getAttribute('data-rd-href'); return; }
        if (e.target.closest('[data-pcc-compra-retry]') && pccCompraId) pccAbrirCompra(pccCompraId);
    });

    document.addEventListener('keydown', (e) => {
        if (!pccCompraAbierta) return;
        if (e.key === 'Escape') { pccCerrarCompra(); return; }
        if (e.target.closest?.('input, textarea, select')) return;
        if (e.key === 'ArrowLeft') pccCompraNavegar(-1);
        if (e.key === 'ArrowRight') pccCompraNavegar(1);
    });
}

function pccCerrarCompra() {
    const root = document.getElementById('pccCompra');
    if (root) root.hidden = true;
    document.body.classList.remove('pcc-compra-open');
    pccCompraAbierta = false;
    pccCompraSeq++; // descarta respuestas en vuelo
}

async function pccAbrirCompra(id) {
    const root = document.getElementById('pccCompra');
    const body = document.getElementById('pccCompraBody');
    if (!root || !body) return;

    const seq = ++pccCompraSeq;
    pccCompraId = id;
    pccCompraAbierta = true;
    root.hidden = false;
    document.body.classList.add('pcc-compra-open');

    const nombreProv = pccListaCache.find(p => p.Id === pccProveedorSeleccionado)?.Nombre
        || document.getElementById('pccDetalleTitulo')?.textContent || '';
    const titulo = document.getElementById('pccCompraTitulo');
    const sub = document.getElementById('pccCompraSub');
    if (titulo) titulo.textContent = 'Compra #' + id;
    if (sub) sub.textContent = nombreProv ? `Cuenta corriente · ${nombreProv}` : 'Cuenta corriente';
    pccCompraActualizarNav();

    body.scrollTop = 0;
    body.innerHTML = '<div class="rd-loading"><span class="rd-spin"></span> Cargando compra…</div>';

    try {
        const [datos, filas] = await Promise.all([
            pccCompraDatos(id),
            pccCompraFilas(pccProveedorSeleccionado).catch(() => new Map())
        ]);
        if (seq !== pccCompraSeq) return;
        const fila = filas.get(id) || { Proveedor: nombreProv, Fecha: datos?.Fecha };
        body.innerHTML = '<div class="pcc-compra-rd">' + window.CompraDetalle.render(datos, fila, { sinEditar: true }) + '</div>';
        body.scrollTop = 0;
    } catch (err) {
        if (seq !== pccCompraSeq) return;
        console.error(err);
        body.innerHTML = `<div class="rd-error"><i class="fa fa-exclamation-triangle"></i> ${pccHtml(err.message || 'No se pudo cargar la compra.')}
            <button type="button" class="btn btn-sm rd-btn" data-pcc-compra-retry>Reintentar</button></div>`;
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

/* ===================== Registrar pago a un proveedor (a cuenta o imputado a una compra) ===================== */
// Sin compra: POST RegistrarPago (pago suelto al proveedor, se aplica FIFO a sus compras).
// Con compra: POST PagarMasivo con un solo ítem, así queda imputado a esa compra puntual.
let pccPagoProveedores = [];   // todos los proveedores con su saldo (para el selector)
let pccPagoDeuda = [];         // compras con deuda pendiente, agrupadas por proveedor

function pccInitPagoProveedor() {
    document.getElementById('pccBtnPagoProveedor')?.addEventListener('click', pccAbrirPagoProveedor);
    document.getElementById('pccPagoProveedor')?.addEventListener('change', pccPagoOnProveedorChange);
    document.getElementById('pccPagoCompra')?.addEventListener('change', pccPagoOnCompraChange);
    document.getElementById('pccBtnGuardarPago')?.addEventListener('click', pccGuardarPagoProveedor);

    // tachito de las filas PAGO del grid de movimientos
    $(document).on('click', '#grd_PccMovimientos .pcc-del-pago', function (e) {
        e.preventDefault();
        e.stopPropagation();
        const id = Number(this.dataset.pago);
        if (id) pccEliminarPagoMovimiento(id, Number(this.dataset.importe || 0), this.dataset.concepto || '', this);
    });
}

async function pccEliminarPagoMovimiento(idPago, importe, concepto, btn) {
    const detalle = [concepto ? `"${concepto}"` : '', importe > 0 ? pccFmtMoney(importe) : ''].filter(Boolean).join(' · ');
    const ok = await confirmarModal(
        `¿Eliminar el pago #${idPago}${detalle ? ' (' + detalle + ')' : ''}? Se revierte el movimiento en la cuenta corriente y el egreso en caja. Si estaba imputado a compras, vuelven a quedar con deuda pendiente.`,
        { title: 'Eliminar pago', okText: 'Sí, eliminar', cancelText: 'Cancelar' }
    );
    if (!ok) return;

    if (btn) btn.disabled = true;
    try {
        const res = await pccFetchJson(`/ProveedoresCuentaCorriente/EliminarPago?id=${idPago}`, { method: 'DELETE' });
        if (!res?.valor) {
            errorModal(res?.mensaje || 'No se pudo eliminar el pago.');
            return;
        }
        exitoModal(res.mensaje || 'Pago eliminado.');
        await pccCargarProveedores();      // refresca saldos del master
        await pccCargarMovimientos();      // y la grilla + KPIs del proveedor abierto
    } catch (err) {
        console.error(err);
        errorModal(err.message || 'No se pudo eliminar el pago.');
    } finally {
        if (btn) btn.disabled = false;
    }
}

async function pccAbrirPagoProveedor() {
    const modalEl = document.getElementById('pccModalPago');
    if (!modalEl) return;

    const selProv = document.getElementById('pccPagoProveedor');
    const selCompra = document.getElementById('pccPagoCompra');
    document.getElementById('pccPagoFecha').value = pccHoy();
    document.getElementById('pccPagoImporte').value = '';
    document.getElementById('pccPagoConcepto').value = '';
    document.getElementById('pccPagoNota').value = '';
    selProv.innerHTML = '<option value="">Cargando proveedores…</option>';
    selProv.disabled = true;
    selCompra.innerHTML = '<option value="">Sin compra (a cuenta del proveedor)</option>';
    selCompra.disabled = true;
    pccPagoActualizarSaldo(null);

    bootstrap.Modal.getOrCreateInstance(modalEl).show();

    try {
        const [provs, deuda] = await Promise.all([
            pccFetchJson('/ProveedoresCuentaCorriente/Proveedores'),
            pccFetchJson('/ProveedoresCuentaCorriente/DeudaCompras'),
            pccCargarCuentasPago()
        ]);
        pccPagoProveedores = Array.isArray(provs) ? provs : [];
        pccPagoDeuda = Array.isArray(deuda) ? deuda : [];

        selProv.innerHTML = '<option value="">Elegí el proveedor…</option>' + pccPagoProveedores.map(p =>
            `<option value="${p.Id}">${pccHtml(p.Nombre)}${p.Cuit ? ' · ' + pccHtml(p.Cuit) : ''}</option>`
        ).join('');
        selProv.disabled = false;
        if (pccProveedorSeleccionado && pccPagoProveedores.some(p => p.Id === pccProveedorSeleccionado)) {
            selProv.value = String(pccProveedorSeleccionado);
        }
        pccPagoOnProveedorChange();
    } catch (err) {
        console.error(err);
        bootstrap.Modal.getInstance(modalEl)?.hide();
        errorModal(err.message || 'No se pudieron cargar los datos para registrar el pago.');
    }
}

async function pccCargarCuentasPago() {
    if (!pccMasivoCuentas.length) {
        const data = await pccFetchJson('/Cuentas/Lista?soloActivas=true');
        pccMasivoCuentas = Array.isArray(data) ? data : [];
    }
    const sel = document.getElementById('pccPagoCuenta');
    if (!sel) return;
    const actual = sel.value;
    sel.innerHTML = '<option value="">Elegí la cuenta…</option>' + pccMasivoCuentas.map(c => {
        const extra = c.Tipo ? ` · ${pccHtml(c.Tipo)}` : '';
        return `<option value="${c.Id}">${pccHtml(c.Nombre)}${extra}</option>`;
    }).join('');
    if (actual) sel.value = actual;
    else if (pccMasivoCuentas.length === 1) sel.value = String(pccMasivoCuentas[0].Id);
}

function pccPagoActualizarSaldo(saldo) {
    const el = document.getElementById('pccPagoSaldo');
    if (!el) return;
    el.textContent = saldo == null
        ? ''
        : `Saldo actual: ${pccFmtMoney(saldo)} · ${pccSaldoTitulo(saldo)}`;
}

function pccPagoOnProveedorChange() {
    const id = Number(document.getElementById('pccPagoProveedor')?.value || 0);
    const prov = pccPagoProveedores.find(p => p.Id === id);
    pccPagoActualizarSaldo(prov ? prov.Saldo : null);

    const selCompra = document.getElementById('pccPagoCompra');
    const compras = (pccPagoDeuda.find(p => p.Id === id)?.Compras || [])
        .filter(c => Number(c.Pendiente || 0) > 0.009);
    selCompra.innerHTML = '<option value="">Sin compra (a cuenta del proveedor)</option>' + compras.map(c =>
        `<option value="${c.IdCompra}" data-pendiente="${Number(c.Pendiente || 0)}">Compra #${c.IdCompra} · ${pccFmtDate(c.Fecha)} · pendiente ${pccFmtMoney(c.Pendiente)}</option>`
    ).join('');
    selCompra.value = '';
    selCompra.disabled = !id;
    pccPagoOnCompraChange();
}

function pccPagoOnCompraChange() {
    const selCompra = document.getElementById('pccPagoCompra');
    const importe = document.getElementById('pccPagoImporte');
    const concepto = document.getElementById('pccPagoConcepto');
    const pendiente = Number(selCompra?.selectedOptions?.[0]?.dataset?.pendiente || 0);
    if (pendiente > 0) {
        // al imputar a una compra, por defecto se propone pagar lo pendiente completo
        importe.value = pendiente.toFixed(2);
        concepto.placeholder = 'Opcional: si lo dejás vacío se arma con el número de compra';
    } else {
        concepto.placeholder = 'Ej: Transferencia, cheque, efectivo…';
    }
}

async function pccGuardarPagoProveedor() {
    const idProv = Number(document.getElementById('pccPagoProveedor')?.value || 0);
    const idCuenta = Number(document.getElementById('pccPagoCuenta')?.value || 0);
    const idCompra = Number(document.getElementById('pccPagoCompra')?.value || 0);
    const fecha = document.getElementById('pccPagoFecha')?.value || '';
    const importe = Math.round(Number(parseNumeroLoose(document.getElementById('pccPagoImporte')?.value)) * 100) / 100;
    const concepto = document.getElementById('pccPagoConcepto')?.value?.trim() || '';
    const nota = document.getElementById('pccPagoNota')?.value?.trim() || '';

    if (!idProv) { advertenciaModal('Elegí el proveedor.'); return; }
    if (!idCuenta) { advertenciaModal('Elegí la cuenta de la que sale el dinero.'); return; }
    if (!fecha) { advertenciaModal('Indicá la fecha del pago.'); return; }
    if (!(importe > 0)) { advertenciaModal('El importe debe ser mayor a cero.'); return; }
    if (!idCompra && !concepto) { advertenciaModal('Indicá un concepto para el pago a cuenta.'); return; }

    if (idCompra) {
        const pendiente = Number(document.getElementById('pccPagoCompra')?.selectedOptions?.[0]?.dataset?.pendiente || 0);
        if (importe > pendiente + 0.009) {
            advertenciaModal(`La compra #${idCompra} tiene ${pccFmtMoney(pendiente)} pendientes. Bajá el importe o pagalo a cuenta del proveedor.`);
            return;
        }
    }

    const btn = document.getElementById('pccBtnGuardarPago');
    if (btn) btn.disabled = true;
    try {
        const res = idCompra
            ? await pccFetchJson('/ProveedoresCuentaCorriente/PagarMasivo', {
                method: 'POST',
                body: JSON.stringify({
                    Fecha: fecha,
                    IdCuenta: idCuenta,
                    Concepto: concepto,
                    NotaInterna: nota,
                    Items: [{ IdCompra: idCompra, Importe: importe }]
                })
            })
            : await pccFetchJson('/ProveedoresCuentaCorriente/RegistrarPago', {
                method: 'POST',
                body: JSON.stringify({
                    Id: 0,
                    IdProveedor: idProv,
                    Fecha: fecha,
                    IdCuenta: idCuenta,
                    Concepto: concepto,
                    Importe: importe,
                    NotaInterna: nota
                })
            });

        if (!res?.valor) {
            errorModal(res?.mensaje || 'No se pudo registrar el pago.');
            return;
        }

        bootstrap.Modal.getInstance(document.getElementById('pccModalPago'))?.hide();
        exitoModal(res.mensaje || 'Pago registrado.');

        // refresca el master y deja seleccionado al proveedor que se le pagó
        await pccCargarProveedores();
        const prov = pccListaCache.find(p => p.Id === idProv) || pccPagoProveedores.find(p => p.Id === idProv);
        pccSeleccionarProveedor(idProv, prov?.Nombre, prov?.Saldo, true);
    } catch (err) {
        console.error(err);
        errorModal(err.message || 'No se pudo registrar el pago.');
    } finally {
        if (btn) btn.disabled = false;
    }
}
