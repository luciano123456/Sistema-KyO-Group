/* ============================================================================
 * Stock.js — Hub: Resumen / Inventario / Movimientos / Alertas / Análisis
 * ========================================================================== */

const STK_MESES = ['Ene', 'Feb', 'Mar', 'Abr', 'May', 'Jun', 'Jul', 'Ago', 'Sep', 'Oct', 'Nov', 'Dic'];

const STK = {
    tab: 'resumen',
    sentido: 'IN',
    charts: {},
    locales: [],
    axSel: null,
    axFilas: [],
    axAnio: new Date().getFullYear(),
    titulos: {
        resumen: { t: 'Resumen', s: 'Saldos por local, alertas y el pulso de ingresos y egresos.' },
        inventario: { t: 'Inventario', s: 'Stock de insumos, recetas y subrecetas por local.' },
        movimientos: { t: 'Movimientos', s: 'Histórico: compras, ventas, ajustes y transferencias entre locales.' },
        alertas: { t: 'Alertas', s: 'Agotados y por debajo del mínimo, por local.' },
        analisis: { t: 'Análisis', s: 'Control mensual, mix y tops de lo que entra y sale (sin transferencias).' }
    }
};

document.addEventListener('DOMContentLoaded', async () => {
    if (!document.getElementById('stkHub')) return;
    await cargarLocales();
    wireTabs();
    wireAjuste();
    wireTransfer();
    document.getElementById('invBtnBuscar')?.addEventListener('click', () => cargarInventario());
    document.getElementById('invTexto')?.addEventListener('keydown', e => { if (e.key === 'Enter') cargarInventario(); });
    document.getElementById('movBtnBuscar')?.addEventListener('click', () => cargarMovimientos());
    wireAnalisis();
    aplicarFiltrosUrlStock();
    const hoy = typeof TS !== 'undefined' ? TS.hoy() : new Date().toISOString().slice(0, 10);
    const f = document.getElementById('ajFecha');
    if (f) f.value = hoy;
    const tf = document.getElementById('trFecha');
    if (tf) tf.value = hoy;
    activarTab(tabDesdeUrl() || 'resumen', { silencioso: true });
});

async function cargarLocales() {
    try {
        const data = await TS.get('/Locales/Lista');
        STK.locales = Array.isArray(data) ? data : [];
    } catch (err) {
        console.error(err);
        STK.locales = [];
    }
    llenarSelectLocal('#invLocal', { todos: true });
    llenarSelectLocal('#movLocal', { todos: true });
    llenarSelectLocal('#axLocal', { todos: true });
    llenarSelectLocal('#ajLocal', { todos: false });
    llenarSelectLocal('#trOrigen', { todos: false });
    llenarSelectLocal('#trDestino', { todos: false });
}

function llenarSelectLocal(sel, { todos = false, valor } = {}) {
    const el = typeof sel === 'string' ? document.querySelector(sel) : sel;
    if (!el) return;
    const opts = [];
    if (todos) opts.push('<option value="">Todos</option>');
    opts.push('<option value="0">Depósito general</option>');
    (STK.locales || []).forEach(l => {
        opts.push(`<option value="${l.Id}">${TS.html(l.Nombre || ('Local #' + l.Id))}</option>`);
    });
    const previo = valor !== undefined ? String(valor) : el.value;
    el.innerHTML = opts.join('');
    if (previo !== '' && el.querySelector(`option[value="${CSS.escape(previo)}"]`)) el.value = previo;
    if (window.KyoSelect2) window.KyoSelect2.refresh(el);
}

let stkSilenciarTipo = false;

function bindCambioTipo(id, handler) {
    const el = document.getElementById(id);
    if (!el) return;
    let t;
    const run = () => {
        if (stkSilenciarTipo) return;
        clearTimeout(t);
        t = setTimeout(handler, 0);
    };
    el.addEventListener('change', run);
    if (window.jQuery) $(el).off('select2:select.stkTipo').on('select2:select.stkTipo', run);
}

function setTipoSelect(id, tipo) {
    const el = document.getElementById(id);
    if (!el) return;
    const val = String(tipo || 'INSUMO').toUpperCase();
    if (window.KyoSelect2?.setValue) KyoSelect2.setValue(el, val);
    else el.value = val;
}

function filasCatalogoStock(items) {
    return (items || []).map(x => ({
        Id: x.Id,
        Nombre: `${x.Nombre || ''}${x.Sku ? ' · ' + x.Sku : ''}`
    }));
}

async function llenarCatalogoItem(selId, tipo, idPref) {
    const tipoNorm = String(tipo || 'INSUMO').toUpperCase();
    const items = await TS.get('/Stock/Catalogo', { tipo: tipoNorm });
    const el = document.getElementById(selId);
    if (!el) return;
    el.value = '';
    TS.llenar(el, filasCatalogoStock(items), { vacio: false, value: 'Id', text: 'Nombre' });
    if (idPref != null && idPref !== '' && el.querySelector(`option[value="${CSS.escape(String(idPref))}"]`)) {
        if (window.KyoSelect2?.setValue) KyoSelect2.setValue(el, idPref);
        else el.value = String(idPref);
    } else if (window.KyoSelect2) {
        window.KyoSelect2.refresh(el);
    }
}

function paramLocal(id) {
    const v = document.getElementById(id)?.value;
    return v === '' || v === undefined ? undefined : Number(v);
}

function wireTabs() {
    document.querySelectorAll('[data-stk-tab]').forEach(btn => {
        btn.addEventListener('click', e => {
            e.preventDefault();
            activarTab(btn.getAttribute('data-stk-tab'));
        });
    });
}

function tabDesdeUrl() {
    const q = new URLSearchParams(location.search).get('tab');
    const v = (q || '').toLowerCase();
    if (['resumen', 'inventario', 'movimientos', 'alertas', 'analisis'].includes(v)) return v;
    if (v === 'historial') return 'movimientos';
    return null;
}

function aplicarFiltrosUrlStock() {
    const q = new URLSearchParams(location.search);
    const desde = q.get('desde');
    const hasta = q.get('hasta');
    const elD = document.getElementById('movDesde');
    const elH = document.getElementById('movHasta');
    if (desde && elD) elD.value = desde;
    if (hasta && elH) elH.value = hasta;
}

async function activarTab(tab, opciones = {}) {
    const t = ['resumen', 'inventario', 'movimientos', 'alertas', 'analisis'].includes(tab) ? tab : 'resumen';
    STK.tab = t;
    document.querySelectorAll('[data-stk-tab]').forEach(btn => {
        btn.classList.toggle('active', btn.getAttribute('data-stk-tab') === t);
    });
    const map = {
        resumen: 'stkSectionResumen',
        inventario: 'stkSectionInventario',
        movimientos: 'stkSectionMovimientos',
        alertas: 'stkSectionAlertas',
        analisis: 'stkSectionAnalisis'
    };
    document.querySelectorAll('.fg-section').forEach(sec => {
        const show = sec.id === map[t];
        sec.hidden = !show;
        sec.classList.toggle('active', show);
    });
    const meta = STK.titulos[t];
    const tit = document.getElementById('stkTitulo');
    const sub = document.getElementById('stkSub');
    if (tit) tit.textContent = meta.t;
    if (sub) sub.textContent = meta.s;
    if (!opciones.silencioso) {
        try {
            const url = new URL(location.href);
            url.searchParams.set('tab', t);
            history.replaceState(null, '', url.toString());
        } catch { /* noop */ }
    }
    if (t === 'resumen') await cargarResumen();
    if (t === 'inventario') await cargarInventario();
    if (t === 'movimientos') await cargarMovimientos();
    if (t === 'alertas') await cargarAlertas();
    if (t === 'analisis') await cargarAnalisis();
}

function etiquetaTipo(t) {
    const u = String(t || '').toUpperCase();
    if (u === 'RECETA') return 'Receta';
    if (u === 'SUBRECETA') return 'Subreceta';
    return 'Insumo';
}

function claveTipo(t) {
    const u = String(t || '').toUpperCase();
    if (u === 'RECETA') return 'receta';
    if (u === 'SUBRECETA') return 'subreceta';
    return 'insumo';
}

function htmlTipo(t) {
    return `<span class="stk-tipo stk-tipo--${claveTipo(t)}">${etiquetaTipo(t)}</span>`;
}

function renderTipoDt(d, type) {
    return type === 'display' ? htmlTipo(d) : etiquetaTipo(d);
}

function pillStock(row) {
    return window.KyoStock
        ? KyoStock.render(row.Stock, 'display', { Stock: row.Stock, StockMinimo: row.Minimo, StockAlerta: row.Alerta })
        : String(row.Stock ?? 0);
}

function chartOf(id, cfg) {
    if (STK.charts[id]) STK.charts[id].destroy();
    const el = document.getElementById(id);
    if (!el || typeof Chart === 'undefined') return;
    STK.charts[id] = new Chart(el, cfg);
}

function renderRank(el, items) {
    if (!el) return;
    const max = Math.max(...(items || []).map(x => Number(x.Cantidad || 0)), 1);
    if (!items || !items.length) {
        el.innerHTML = '<p class="text-muted mb-0">Sin movimientos en el período.</p>';
        return;
    }
    el.innerHTML = `<div class="stk-rank">${items.map(x => {
        const pct = Math.max(8, (Number(x.Cantidad) / max) * 100);
        return `<div class="stk-rank-row">
            <div class="flex-grow-1">
                <div class="fw-bold">${TS.html(x.Nombre || '—')}</div>
                ${htmlTipo(x.TipoItem)}
                <div class="stk-rank-bar mt-1" style="width:${pct}%"></div>
            </div>
            <strong>${TS.num(x.Cantidad)}</strong>
        </div>`;
    }).join('')}</div>`;
}

window.stkEliminarMovimiento = async function (id) {
    const ok = typeof confirmarModal === 'function'
        ? await confirmarModal('¿Eliminar este ajuste manual? Se revierte el stock del ítem.', {
            title: 'Eliminar movimiento',
            okText: 'Sí, eliminar',
            cancelText: 'Cancelar'
        })
        : window.confirm('¿Eliminar este ajuste manual? Se revierte el stock del ítem.');
    if (!ok) return;
    const r = await TS.ejecutar(TS.del(`/Stock/EliminarMovimiento?${TS.qs({ id })}`), {
        exito: 'Movimiento eliminado. El stock se revirtió.'
    });
    if (r) await recargarActivo();
};

function recargarActivo() {
    if (STK.tab === 'inventario') return cargarInventario();
    if (STK.tab === 'movimientos') return cargarMovimientos();
    if (STK.tab === 'alertas') return cargarAlertas();
    return cargarResumen();
}

async function cargarResumen() {
    try {
        const [r, a] = await Promise.all([
            TS.get('/Stock/Resumen'),
            TS.get('/Stock/Alertas')
        ]);
        const set = (id, v) => { const el = document.getElementById(id); if (el) el.textContent = v; };
        set('stkKpiCon', TS.num(r?.ItemsConStock));
        set('stkKpiSin', TS.num(r?.SinStock));
        set('stkKpiBajo', TS.num(r?.BajoMinimo));
        set('stkKpiIn', TS.num(r?.IngresosMes));
        set('stkKpiOut', TS.num(r?.EgresosMes));
        set('stkKpiMov', TS.num(r?.MovimientosMes));

        const box = document.getElementById('stkResumenAlertas');
        const list = Array.isArray(a) ? a.slice(0, 8) : [];
        if (box) {
            box.innerHTML = list.length
                ? list.map(x => `<div class="stk-rank-row">
                    <div class="flex-grow-1"><div class="fw-bold">${TS.html(x.Nombre)}</div>
                    ${htmlTipo(x.TipoItem)} <span class="stk-tipo-meta">${TS.html(x.Local || 'Depósito general')}</span></div>
                    ${pillStock(x)}
                </div>`).join('')
                : '<p class="text-muted mb-0">Sin alertas por ahora.</p>';
        }

        TS.get('/Stock/Analisis', { anio: new Date().getFullYear() }).then(ax => {
            const mensual = ax?.Mensual || [];
            chartOf('stkChartResumen', {
                type: 'line',
                data: {
                    labels: mensual.map(x => x.Periodo),
                    datasets: [
                        { label: 'Ingresos', data: mensual.map(x => x.Ingresos), borderColor: '#5f8f4a', backgroundColor: 'rgba(95,143,74,.15)', fill: true, tension: .35 },
                        { label: 'Egresos', data: mensual.map(x => x.Egresos), borderColor: '#c62828', backgroundColor: 'rgba(198,40,40,.12)', fill: true, tension: .35 }
                    ]
                },
                options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { position: 'bottom' } } }
            });
        }).catch(err => console.error(err));
    } catch (err) {
        console.error(err);
        if (typeof errorModal === 'function') errorModal(err.message || 'No se pudo cargar el resumen de stock.');
    }
}

async function cargarInventario() {
    try {
        const data = await TS.get('/Stock/Inventario', {
            tipo: document.getElementById('invTipo')?.value,
            alerta: document.getElementById('invAlerta')?.value,
            texto: document.getElementById('invTexto')?.value,
            idLocal: paramLocal('invLocal')
        });
        const rows = Array.isArray(data) ? data : [];
        const $t = $('#grdStockInv');
        if ($.fn.DataTable.isDataTable($t)) {
            $t.DataTable().clear().rows.add(rows).draw();
            return;
        }
        $t.DataTable({
            data: rows,
            pageLength: 25,
            order: [[7, 'asc']],
            language: window.kyoDtLanguageEs,
            columns: [
                {
                    data: null, orderable: false, searchable: false, className: 'text-center rp-col-acciones',
                    render: (_, t, row) => {
                        if (t !== 'display') return '';
                        return `<div class="rp-row-actions">
                            <button type="button" class="btn btn-sm rp-act rp-act-edit" title="Ajustar" onclick="stkAbrirAjuste('${row.TipoItem}',${row.IdItem},${row.IdLocal || 0})"><i class="fa fa-pencil-square-o"></i></button>
                            <button type="button" class="btn btn-sm rp-act rp-act-view" title="Transferir" onclick="stkAbrirTransferencia('${row.TipoItem}',${row.IdItem},${row.IdLocal || 0})"><i class="fa fa-random"></i></button>
                        </div>`;
                    }
                },
                { data: 'TipoItem', render: (d, t) => renderTipoDt(d, t) },
                { data: 'Nombre' },
                { data: 'Sku', defaultContent: '—' },
                { data: 'Unidad', defaultContent: '—' },
                { data: 'Categoria', defaultContent: '—' },
                { data: 'Local', defaultContent: 'Depósito general' },
                { data: 'Stock', render: (d, t, row) => t === 'display' ? pillStock(row) : d },
                { data: 'Minimo', render: (d, t) => t === 'display' ? TS.num(d) : d },
                { data: 'UltimoMovimiento', render: d => d ? TS.dateTime(d) : '—' }
            ]
        });
    } catch (err) {
        console.error(err);
        if (typeof errorModal === 'function') errorModal(err.message || 'No se pudo cargar el inventario.');
    }
}

async function cargarMovimientos() {
    try {
        const data = await TS.get('/Stock/Historial', {
            tipo: document.getElementById('movTipo')?.value,
            origen: document.getElementById('movOrigen')?.value,
            desde: fechaQuery('movDesde'),
            hasta: fechaQuery('movHasta'),
            idLocal: paramLocal('movLocal')
        });
        const rows = Array.isArray(data) ? data : [];
        const $t = $('#grdStockMov');
        if ($.fn.DataTable.isDataTable($t)) {
            const dt = $t.DataTable();
            if (dt.columns().count() === 10) {
                dt.clear().rows.add(rows).draw();
                return;
            }
            dt.destroy();
        }
        $t.DataTable({
            data: rows,
            pageLength: 25,
            order: [[0, 'desc']],
            language: window.kyoDtLanguageEs,
            columns: [
                { data: 'Fecha', render: d => TS.dateTime(d) },
                { data: 'TipoItem', render: (d, t) => renderTipoDt(d, t) },
                { data: 'Nombre' },
                {
                    data: 'Cantidad',
                    render: (d, t) => {
                        if (t !== 'display') return d;
                        const n = Number(d);
                        const cls = n < 0 ? 'text-danger' : 'text-success';
                        const sign = n > 0 ? '+' : '';
                        return `<span class="${cls} fw-bold">${sign}${TS.num(n)}</span>`;
                    }
                },
                { data: 'StockResultante', render: d => TS.num(d) },
                { data: 'Origen' },
                { data: 'Concepto' },
                { data: 'Local', defaultContent: '—' },
                { data: 'Usuario', defaultContent: '—' },
                {
                    data: null,
                    orderable: false,
                    searchable: false,
                    className: 'text-center rp-col-acciones',
                    render: (_, t, row) => {
                        if (t !== 'display') return '';
                        const origen = String(row.Origen || '').toUpperCase();
                        if (origen !== 'MANUAL') return '';
                        return `<div class="rp-row-actions" data-id="${row.Id}">
                            <button type="button" class="btn btn-sm rp-act rp-act-del" title="Eliminar ajuste" onclick="stkEliminarMovimiento(${row.Id})">
                                <i class="fa fa-trash-o"></i>
                            </button>
                        </div>`;
                    }
                }
            ]
        });
    } catch (err) {
        console.error(err);
        if (typeof errorModal === 'function') errorModal(err.message || 'No se pudo cargar el histórico.');
    }
}

async function cargarAlertas() {
    try {
        const data = await TS.get('/Stock/Alertas');
        const rows = Array.isArray(data) ? data : [];
        const $t = $('#grdStockAlertas');
        if ($.fn.DataTable.isDataTable($t)) {
            $t.DataTable().clear().rows.add(rows).draw();
            return;
        }
        $t.DataTable({
            data: rows,
            pageLength: 25,
            language: window.kyoDtLanguageEs,
            columns: [
                { data: 'TipoItem', render: (d, t) => renderTipoDt(d, t) },
                { data: 'Nombre' },
                { data: 'Sku', defaultContent: '—' },
                { data: 'Local', defaultContent: 'Depósito general' },
                { data: 'Stock', render: (d, t, row) => t === 'display' ? pillStock(row) : d },
                { data: 'Minimo', render: d => TS.num(d) },
                {
                    data: null, orderable: false,
                    render: (_, __, row) =>
                        `<button type="button" class="ts-btn ts-btn--ghost" onclick="stkAbrirAjuste('${row.TipoItem}',${row.IdItem},${row.IdLocal || 0})">Reponer</button>
                         <button type="button" class="ts-btn ts-btn--ghost" onclick="stkAbrirTransferencia('${row.TipoItem}',${row.IdItem},${row.IdLocal || 0})">Transferir</button>`
                }
            ]
        });
    } catch (err) {
        console.error(err);
        if (typeof errorModal === 'function') errorModal(err.message || 'No se pudieron cargar las alertas.');
    }
}

function numCortoStk(v) {
    const n = Number(v || 0);
    const abs = Math.abs(n);
    if (abs >= 1000000) return (n / 1000000).toFixed(1).replace('.', ',') + ' M';
    if (abs >= 10000) return (n / 1000).toFixed(1).replace('.', ',') + ' mil';
    return TS.num(n);
}

function rangoMes(anio, mes) {
    const desde = `${anio}-${String(mes).padStart(2, '0')}-01`;
    const ultimo = new Date(anio, mes, 0).getDate();
    const hasta = `${anio}-${String(mes).padStart(2, '0')}-${String(ultimo).padStart(2, '0')}`;
    return { desde, hasta };
}

function filasMensualStk(mensual, anio) {
    const src = Array.isArray(mensual) ? mensual : [];
    return STK_MESES.map((nombre, i) => {
        const raw = src[i] || {};
        const ingresos = Number(raw.Ingresos || 0);
        const egresos = Number(raw.Egresos || 0);
        return {
            Anio: anio,
            Mes: i + 1,
            MesNombre: nombre,
            Ingresos: ingresos,
            Egresos: egresos,
            Neto: ingresos - egresos,
            Volumen: ingresos + egresos
        };
    });
}

function textoPeriodoAx(anio) {
    const d = document.getElementById('axDesde')?.value;
    const h = document.getElementById('axHasta')?.value;
    if (d && h) {
        const fmt = v => (typeof TS !== 'undefined' && TS.date) ? TS.date(v) : v;
        return `${fmt(d)} — ${fmt(h)}`;
    }
    return String(anio);
}

function renderControlMensualStk(filas, anio, kpiFilas) {
    STK.axFilas = filas;
    STK.axAnio = anio;
    const kpis = Array.isArray(kpiFilas) ? kpiFilas : filas;
    const totIn = kpis.reduce((s, f) => s + f.Ingresos, 0);
    const totOut = kpis.reduce((s, f) => s + f.Egresos, 0);
    const neto = totIn - totOut;
    const conMov = kpis.filter(f => f.Volumen > 0).length;

    const set = (id, v) => { const el = document.getElementById(id); if (el) el.textContent = v; };
    set('stkAxKpiIn', TS.num(totIn));
    set('stkAxKpiOut', TS.num(totOut));
    set('stkAxKpiMeses', String(conMov));
    set('stkAxKpiAnioHint', textoPeriodoAx(anio));
    const netoEl = document.getElementById('stkAxKpiNeto');
    if (netoEl) {
        netoEl.textContent = TS.num(neto);
        netoEl.style.color = neto >= 0 ? 'var(--oa-leaf, #5f8f4a)' : '#c0392b';
    }

    const conDatos = filas.filter(f => f.Volumen > 0);
    const maxIn = conDatos.reduce((best, f) => !best || f.Ingresos > best.Ingresos ? f : best, null);
    const maxOut = conDatos.reduce((best, f) => !best || f.Egresos > best.Egresos ? f : best, null);
    const maxNeto = conDatos.reduce((best, f) => !best || f.Neto > best.Neto ? f : best, null);
    const minNeto = conDatos.reduce((best, f) => !best || f.Neto < best.Neto ? f : best, null);

    const cont = document.getElementById('stkAxCallouts');
    if (cont) {
        const items = [
            { cls: 'min', lab: 'Mes con más ingreso', fila: maxIn, campo: 'Ingresos' },
            { cls: 'max', lab: 'Mes con más egreso', fila: maxOut, campo: 'Egresos' },
            { cls: 'best', lab: 'Mejor neto', fila: maxNeto, campo: 'Neto' },
            { cls: 'worst', lab: 'Peor neto', fila: minNeto, campo: 'Neto' }
        ];
        cont.innerHTML = items.map(it => `
            <button type="button" class="fg-cm-callout fg-cm-callout--${it.cls}" data-mes="${it.fila?.Mes || ''}">
                <small>${it.lab}</small>
                <strong>${it.fila ? `${it.fila.MesNombre} ${it.fila.Anio}` : '—'}</strong>
                <span>${it.fila ? TS.num(it.fila[it.campo]) : '—'}</span>
            </button>`).join('');
        cont.querySelectorAll('.fg-cm-callout').forEach(btn => {
            btn.addEventListener('click', () => {
                const mes = Number(btn.dataset.mes);
                if (mes) seleccionarMesStk(anio, mes);
            });
            btn.addEventListener('dblclick', () => {
                const mes = Number(btn.dataset.mes);
                if (mes) irAMovimientosMesStk(anio, mes);
            });
        });
    }

    renderHeatStk(filas, anio);
    renderTablaStk(filas, anio);
}

function renderHeatStk(filas, anio) {
    const heat = document.getElementById('stkAxHeat');
    if (!heat) return;
    const max = Math.max(1, ...filas.map(f => f.Volumen));
    const head = `<div class="fg-cm-heat-row"><div class="fg-cm-heat-lab"></div>${STK_MESES.map(m => `<div class="fg-cm-heat-lab" style="justify-content:center">${m}</div>`).join('')}</div>`;
    const cells = filas.map(f => {
        const pct = Math.round((f.Volumen / max) * 100);
        const sel = STK.axSel && STK.axSel.anio === anio && STK.axSel.mes === f.Mes ? ' is-sel' : '';
        const hot = pct >= 70 ? ' is-hot' : '';
        const bg = `rgba(201,162,74,${0.08 + (pct / 100) * 0.55})`;
        const netoCls = f.Neto >= 0 ? 'is-pos' : 'is-neg';
        return `<button type="button" class="fg-cm-heat-cell${sel}${hot}" data-mes="${f.Mes}" style="background:${bg}">
            <strong>${f.Volumen ? numCortoStk(f.Ingresos) : '—'}</strong>
            <small class="${netoCls}">${f.Volumen ? numCortoStk(f.Neto) : ''}</small>
        </button>`;
    }).join('');
    heat.innerHTML = head + `<div class="fg-cm-heat-row"><div class="fg-cm-heat-lab">${anio}</div>${cells}</div>`;
    heat.querySelectorAll('.fg-cm-heat-cell').forEach(btn => {
        btn.addEventListener('click', () => seleccionarMesStk(anio, Number(btn.dataset.mes)));
        btn.addEventListener('dblclick', () => irAMovimientosMesStk(anio, Number(btn.dataset.mes)));
    });
}

function renderTablaStk(filas, anio) {
    const body = document.getElementById('stkAxBody');
    if (!body) return;
    const max = Math.max(1, ...filas.map(f => f.Volumen));
    body.innerHTML = filas.map(f => {
        const pct = Math.round((f.Volumen / max) * 100);
        const netoCls = f.Neto >= 0 ? 'fg-cm-amt-pos' : 'fg-cm-amt-neg';
        const sel = STK.axSel && STK.axSel.anio === anio && STK.axSel.mes === f.Mes ? ' is-sel' : '';
        return `<tr class="${sel.trim()}" data-mes="${f.Mes}">
            <td><strong>${f.MesNombre} ${f.Anio}</strong></td>
            <td>${TS.num(f.Ingresos)}</td>
            <td>${TS.num(f.Egresos)}</td>
            <td class="${netoCls}">${TS.num(f.Neto)}</td>
            <td>${TS.num(f.Volumen)}<span class="fg-cm-bar"><span style="width:${pct}%"></span></span></td>
        </tr>`;
    }).join('');
    body.querySelectorAll('tr[data-mes]').forEach(tr => {
        tr.addEventListener('click', () => seleccionarMesStk(anio, Number(tr.dataset.mes)));
        tr.addEventListener('dblclick', () => irAMovimientosMesStk(anio, Number(tr.dataset.mes)));
    });
}

function seleccionarMesStk(anio, mes) {
    STK.axSel = { anio, mes };
    const hint = document.getElementById('stkAxMesHint');
    if (hint) hint.textContent = `${STK_MESES[mes - 1]} ${anio} · doble click para abrir Movimientos`;
    renderHeatStk(STK.axFilas, anio);
    renderTablaStk(STK.axFilas, anio);
}

function irAMovimientosMesStk(anio, mes) {
    const { desde, hasta } = rangoMes(anio, mes);
    const elD = document.getElementById('movDesde');
    const elH = document.getElementById('movHasta');
    if (elD) elD.value = desde;
    if (elH) elH.value = hasta;
    try {
        const url = new URL(location.href);
        url.searchParams.set('tab', 'movimientos');
        url.searchParams.set('desde', desde);
        url.searchParams.set('hasta', hasta);
        history.replaceState(null, '', url.toString());
    } catch { /* noop */ }
    activarTab('movimientos', { silencioso: true });
}

function fechaQuery(id) {
    const raw = (document.getElementById(id)?.value || '').trim();
    if (!raw) return undefined;
    let iso = raw;
    if (!/^\d{4}-\d{2}-\d{2}$/.test(raw)) {
        if (typeof TS === 'undefined' || !TS.isoDate) return undefined;
        iso = TS.isoDate(raw);
    }
    if (!/^\d{4}-\d{2}-\d{2}$/.test(iso) || iso < '1900-01-01') return undefined;
    const [y, m, d] = iso.split('-').map(Number);
    const dt = new Date(y, m - 1, d);
    if (dt.getFullYear() !== y || dt.getMonth() !== m - 1 || dt.getDate() !== d) return undefined;
    return iso;
}

function axFiltro() {
    return {
        desde: fechaQuery('axDesde'),
        hasta: fechaQuery('axHasta'),
        idLocal: paramLocal('axLocal')
    };
}

function wireAnalisis() {
    const desdeEl = document.getElementById('axDesde');
    if (!desdeEl || desdeEl.dataset.wired) return;
    desdeEl.dataset.wired = '1';
    const r = typeof TS !== 'undefined' && TS.rango ? TS.rango('mes') : null;
    if (r) {
        const d = document.getElementById('axDesde');
        const h = document.getElementById('axHasta');
        if (d && !d.value) d.value = r.desde;
        if (h && !h.value) h.value = r.hasta;
    }
    document.querySelectorAll('#axChipsRango .ts-chip').forEach(chip => {
        chip.addEventListener('click', () => {
            const clave = TS.chipActivo('#axChipsRango', chip);
            const rg = TS.rango(clave);
            document.getElementById('axDesde').value = rg.desde;
            document.getElementById('axHasta').value = rg.hasta;
            programarAnalisis();
        });
    });
    ['axDesde', 'axHasta'].forEach(id => {
        document.getElementById(id)?.addEventListener('change', () => {
            document.querySelectorAll('#axChipsRango .ts-chip').forEach(c => c.classList.remove('active'));
            programarAnalisis();
        });
    });
    document.getElementById('axLocal')?.addEventListener('change', () => programarAnalisis());
    document.getElementById('axBtn')?.addEventListener('click', () => cargarAnalisis());
}

function programarAnalisis() {
    clearTimeout(STK.axTimer);
    STK.axTimer = setTimeout(() => cargarAnalisis(), 180);
}

async function cargarAnalisis() {
    const seq = (STK.axSeq = (STK.axSeq || 0) + 1);
    try {
        const f = axFiltro();
        const ax = await TS.get('/Stock/Analisis', f);
        if (seq !== STK.axSeq) return;
        const anio = Number(ax?.Anio) || (f.hasta ? new Date(f.hasta + 'T12:00:00').getFullYear() : new Date().getFullYear());
        const mensual = ax?.Mensual || [];
        const mensualRango = ax?.MensualRango || mensual;
        const filas = filasMensualStk(mensual, anio);
        const filasRango = filasMensualStk(mensualRango, anio);
        if (!STK.axSel || STK.axSel.anio !== anio) STK.axSel = null;
        renderControlMensualStk(filas, anio, filasRango);

        chartOf('stkChartMensual', {
            type: 'bar',
            data: {
                labels: STK_MESES,
                datasets: [
                    { label: 'Ingresos', data: filasRango.map(x => x.Ingresos), backgroundColor: '#c9a24a' },
                    { label: 'Egresos', data: filasRango.map(x => x.Egresos), backgroundColor: '#e0685f' }
                ]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: { legend: { position: 'bottom' } },
                scales: { x: { ticks: { maxRotation: 0, autoSkip: false } } }
            }
        });
        const mix = ax?.MixTipo || [];
        chartOf('stkChartMix', {
            type: 'doughnut',
            data: {
                labels: mix.map(x => x.Nombre || etiquetaTipo(x.TipoItem)),
                datasets: [{ data: mix.map(x => x.Cantidad), backgroundColor: ['#c9a24a', '#5f8f4a', '#5b8def'] }]
            },
            options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { position: 'bottom' } } }
        });
        renderRank(document.getElementById('stkTopIn'), ax?.TopIngresos);
        renderRank(document.getElementById('stkTopOut'), ax?.TopEgresos);
    } catch (err) {
        if (seq !== STK.axSeq) return;
        console.error(err);
        if (typeof errorModal === 'function') errorModal(err.message || 'No se pudo cargar el análisis.');
    }
}

function quitarSentidoAjusteUi() {
    document.querySelectorAll('#stkSwitchSentido button, #stkSwitchSentido [data-sentido]').forEach(b => {
        const s = (b.getAttribute('data-sentido') || '').toUpperCase();
        const txt = (b.textContent || '').replace(/\s+/g, ' ').trim();
        if ((s && s !== 'IN' && s !== 'OUT') || /dejar\s*en/i.test(txt)) b.remove();
    });
}

function wireAjuste() {
    quitarSentidoAjusteUi();
    document.getElementById('stkBtnAjuste')?.addEventListener('click', () => stkAbrirAjuste());
    bindCambioTipo('ajTipo', () => cargarCatalogoAjuste());
    document.querySelectorAll('#stkSwitchSentido [data-sentido]').forEach(btn => {
        btn.addEventListener('click', () => {
            const s = btn.getAttribute('data-sentido');
            if (s !== 'IN' && s !== 'OUT') return;
            STK.sentido = s;
            document.querySelectorAll('#stkSwitchSentido [data-sentido]').forEach(b => b.classList.toggle('active', b === btn));
        });
    });
    document.getElementById('ajBtnGuardar')?.addEventListener('click', guardarAjuste);
}

window.stkAbrirAjuste = async function (tipo, idItem, idLocal) {
    quitarSentidoAjusteUi();
    STK.sentido = 'IN';
    document.querySelectorAll('#stkSwitchSentido [data-sentido]').forEach(b => {
        b.classList.toggle('active', b.getAttribute('data-sentido') === 'IN');
    });
    stkSilenciarTipo = true;
    try {
        if (tipo) setTipoSelect('ajTipo', tipo);
        llenarSelectLocal('#ajLocal', { todos: false, valor: idLocal ?? 0 });
        await cargarCatalogoAjuste(idItem);
    } finally {
        stkSilenciarTipo = false;
    }
    bootstrap.Modal.getOrCreateInstance(document.getElementById('mdlStockAjuste')).show();
};

async function cargarCatalogoAjuste(idPref) {
    const tipo = document.getElementById('ajTipo')?.value || 'INSUMO';
    await llenarCatalogoItem('ajItem', tipo, idPref);
}

async function guardarAjuste() {
    const minRaw = document.getElementById('ajMinimo')?.value;
    const r = await TS.ejecutar(TS.post('/Stock/Movimiento', {
        TipoItem: document.getElementById('ajTipo').value,
        IdItem: Number(document.getElementById('ajItem').value || 0),
        Cantidad: formatearSinMiles(document.getElementById('ajCantidad').value),
        Sentido: STK.sentido === 'OUT' ? 'OUT' : 'IN',
        StockMinimo: minRaw === '' ? null : formatearSinMiles(minRaw),
        Concepto: document.getElementById('ajConcepto').value,
        Fecha: document.getElementById('ajFecha').value,
        IdLocal: Number(document.getElementById('ajLocal')?.value || 0)
    }), { exito: 'Stock actualizado.' });
    if (!r) return;
    bootstrap.Modal.getInstance(document.getElementById('mdlStockAjuste'))?.hide();
    document.getElementById('ajCantidad').value = '';
    document.getElementById('ajConcepto').value = '';
    await recargarActivo();
}

function wireTransfer() {
    document.getElementById('stkBtnTransferir')?.addEventListener('click', () => stkAbrirTransferencia());
    bindCambioTipo('trTipo', () => cargarCatalogoTransfer());
    document.getElementById('trItem')?.addEventListener('change', actualizarHintTransfer);
    document.getElementById('trOrigen')?.addEventListener('change', actualizarHintTransfer);
    if (window.jQuery) {
        $('#trItem').off('select2:select.stkHint').on('select2:select.stkHint', actualizarHintTransfer);
        $('#trOrigen').off('select2:select.stkHint').on('select2:select.stkHint', actualizarHintTransfer);
    }
    document.getElementById('trBtnGuardar')?.addEventListener('click', guardarTransferencia);
}

window.stkAbrirTransferencia = async function (tipo, idItem, idLocalOrigen) {
    stkSilenciarTipo = true;
    try {
        if (tipo) setTipoSelect('trTipo', tipo);
        llenarSelectLocal('#trOrigen', { todos: false, valor: idLocalOrigen ?? 0 });
        const destDefault = STK.locales.find(l => String(l.Id) !== String(idLocalOrigen ?? 0));
        llenarSelectLocal('#trDestino', { todos: false, valor: destDefault?.Id ?? 0 });
        document.getElementById('trCantidad').value = '';
        document.getElementById('trConcepto').value = '';
        const tf = document.getElementById('trFecha');
        if (tf && !tf.value) tf.value = TS.hoy();
        await cargarCatalogoTransfer(idItem);
    } finally {
        stkSilenciarTipo = false;
    }
    bootstrap.Modal.getOrCreateInstance(document.getElementById('mdlStockTransfer')).show();
};

async function cargarCatalogoTransfer(idPref) {
    const tipo = document.getElementById('trTipo')?.value || 'INSUMO';
    await llenarCatalogoItem('trItem', tipo, idPref);
    await actualizarHintTransfer();
}

async function actualizarHintTransfer() {
    const hint = document.getElementById('trSaldoOrigen');
    if (!hint) return;
    const idItem = Number(document.getElementById('trItem')?.value || 0);
    if (!idItem) { hint.textContent = ''; return; }
    try {
        const rows = await TS.get('/Stock/Inventario', {
            tipo: document.getElementById('trTipo').value,
            idLocal: Number(document.getElementById('trOrigen').value || 0)
        });
        const row = (rows || []).find(x => x.IdItem === idItem);
        hint.innerHTML = row
            ? `Disponible <strong>${TS.num(row.Stock)}</strong>`
            : 'Sin saldo en origen';
    } catch {
        hint.textContent = '';
    }
}

async function guardarTransferencia() {
    const r = await TS.ejecutar(TS.post('/Stock/Transferir', {
        TipoItem: document.getElementById('trTipo').value,
        IdItem: Number(document.getElementById('trItem').value || 0),
        Cantidad: formatearSinMiles(document.getElementById('trCantidad').value),
        IdLocalOrigen: Number(document.getElementById('trOrigen').value || 0),
        IdLocalDestino: Number(document.getElementById('trDestino').value || 0),
        Concepto: document.getElementById('trConcepto').value,
        Fecha: document.getElementById('trFecha').value
    }), { exito: 'Transferencia registrada.' });
    if (!r) return;
    bootstrap.Modal.getInstance(document.getElementById('mdlStockTransfer'))?.hide();
    await recargarActivo();
}
