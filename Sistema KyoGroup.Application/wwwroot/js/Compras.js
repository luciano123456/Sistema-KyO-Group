/********************  Compras.js (INDEX → patrón OrdenesCompras)  ********************/
let gridCompras;
let isEditing = false;

/* ================== AUTH / FETCH HELPERS ================== */
function authHeaders(extra = {}) {
    const t = (typeof token !== 'undefined' && token) ? token : '';
    return t ? { 'Authorization': 'Bearer ' + t, ...extra } : { ...extra };
}
async function fetchJson(url, options = {}) {
    const opts = { ...options, headers: authHeaders(options.headers || {}) };
    const r = await fetch(url, opts);
    if ((r.status === 401 || r.status === 403) && typeof advertenciaModal === 'function') {
        advertenciaModal('Sesión expirada o sin permisos.');
    }
    if (!r.ok) throw new Error(await r.text().catch(() => 'Error HTTP'));
    return await r.json();
}

/* ================== CONFIG DE FILTROS POR COLUMNA ================== */
/* 0 Acciones | 1 Id | 2 Nro. Factura | 3 Fecha | 4 UN | 5 Local | 6 Proveedor | 7 O.C. | 8 Subtotal | 9 SubtotalFinal | 10 Nota | 11 Pagado | 12 Pendiente | 13 Estado */
const columnConfig = [
    { index: 2, filterType: 'text' },                                          // Nro. Factura
    { index: 3, filterType: 'text' },                                          // Fecha
    { index: 4, filterType: 'select', fetchDataFunc: listaUnidadesNegocioFilter }, // UN
    {
        index: 5,
        filterType: 'select',
        dependsOnIndex: 4,
        fetchDataFunc: (idUN) => listaLocalesFilter(Number(idUN || document.getElementById('UnidadNegocioFiltro')?.value || -1))
    },
    { index: 6, filterType: 'select', fetchDataFunc: listaProveedoresFilter }, // Proveedor
    { index: 7, filterType: 'text' },                                          // O.C.
    { index: 8, filterType: 'text' },                                          // Subtotal
    { index: 9, filterType: 'text' },                                          // Subtotal Final
    { index: 10, filterType: 'text' },                                          // Nota
    { index: 11, filterType: 'text' },                                          // Pagado
    { index: 12, filterType: 'text' },                                          // Pendiente
    { index: 13, filterType: 'text' },                                          // Estado
];

/* ================== FORMATOS / KPIs ================== */
const _num = v => Number(v ?? 0);
const fmtARS = v => new Intl.NumberFormat('es-AR', {
    style: 'currency',
    currency: 'ARS',
    maximumFractionDigits: 2
}).format(_num(v));
const fmtDec = v => new Intl.NumberFormat('es-AR', { maximumFractionDigits: 2 }).format(_num(v));
const fmtDate = v => {
    if (!v) return '';
    try { return new Date(v).toLocaleDateString('es-AR'); }
    catch { return String(v); }
};
function formatNumber(v) { return fmtDec(v); }

function renderKpis(rows) {
    try {
        const data = Array.isArray(rows) ? rows : [];
        const cant = data.length;
        const totFinal = data.reduce((a, r) => a + _num(r.SubtotalFinal), 0);

        const $ = id => document.getElementById(id);
        const pend = data.reduce((a, r) => a + _num(r.Pendiente), 0);
        $('kpiCantidadCompras') && ($('kpiCantidadCompras').textContent = fmtDec(cant));
        $('kpiSubtotalFinalCompras') && ($('kpiSubtotalFinalCompras').textContent = fmtARS(totFinal));
        $('kpiPendientesCompras') && ($('kpiPendientesCompras').textContent = fmtARS(pend));
    } catch { /* noop */ }
}

/* ================== TOGGLE FILTROS (panel + thead .filters) ================== */
const LS_FILTROS_VISIBLE = 'Compras_FiltrosVisible';
function setFiltrosState(show) {
    const panel = document.getElementById('formFiltrosCompras');
    const icon = document.getElementById('iconFiltrosCompras');

    if (panel) panel.style.display = show ? 'block' : 'none';
    if (icon) icon.className = show ? 'fa fa-arrow-up me-2' : 'fa fa-arrow-down me-2';

    localStorage.setItem(LS_FILTROS_VISIBLE, show ? '1' : '0');
}
function initToggleFiltrosCompras() {
    const btn = document.getElementById('btnToggleFiltrosCompras');
    if (!btn) return;

    const visible = (localStorage.getItem(LS_FILTROS_VISIBLE) ?? '1') === '1';
    setFiltrosState(visible);

    btn.addEventListener('click', () => {
        const now = (localStorage.getItem(LS_FILTROS_VISIBLE) ?? '1') === '1';
        setFiltrosState(!now);
    });
}

/* ================== INIT ================== */
$(document).ready(async () => {

    // Fechas default: últimos 7 días
    try {
        const fd = document.getElementById('FechaDesdeFiltro');
        const fh = document.getElementById('FechaHastaFiltro');
        if (fd && fh && typeof moment !== 'undefined') {
            fd.value = moment().subtract(7, 'days').format('YYYY-MM-DD');
            fh.value = moment().format('YYYY-MM-DD');
        }
    } catch { }

    // Filtros superiores
    await listaUnidadesNegocioFiltro();
    await listaProveedoresFiltro();
    prepararLocalTopInicial();

    $('#UnidadNegocioFiltro').on('change', async function () {
        const idUN = Number($(this).val() ?? -1);
        await poblarLocalesTop(idUN);
    });

    // Primer listado
    await aplicarFiltrosCompras();

    // Toggle filtros
    initToggleFiltrosCompras();
});

/* ================== CRUD ================== */
function nuevaCompra() {
    window.location.href = "/Compras/NuevoModif";
}
function revisarComprasDesdeOrdenes() {
    window.location.href = "/Compras/NuevoModif?lote=1";
}
function editarCompra(id) {
    window.location.href = '/Compras/NuevoModif/' + id;
}
function duplicarCompra(id) {
    window.location.href = '/Compras/NuevoModif?duplicar=' + id;
}

async function eliminarCompra(id) {
    let cambios = [];
    try {
        const data = await fetchJson(`/Compras/ImpactoPreciosEliminar?id=${id}`, { headers: authHeaders() });
        cambios = data?.cambios || data?.Cambios || [];
    } catch (e) {
        console.warn('No se pudo obtener impacto de precios', e);
    }

    const ok = await confirmarImpactoPreciosCompra('eliminar', cambios, {
        mensaje: cambios.length
            ? 'Al eliminar esta compra se revertirán estos precios de lista al valor anterior:'
            : '¿Desea eliminar la Compra?'
    });
    if (!ok) return false;

    try {
        const r = await fetch(`/Compras/Eliminar?id=${id}`, {
            method: 'DELETE',
            headers: authHeaders()
        });
        if (!r.ok) throw new Error(await r.text().catch(() => 'Error al eliminar.'));
        const j = await r.json();
        if (j?.valor || j?.Valor) {
            await aplicarFiltrosCompras();
            exitoModal(j.mensaje || j.Mensaje || 'Compra eliminada correctamente');
            return true;
        }
        errorModal(j?.mensaje || j?.Mensaje || 'No se pudo eliminar la compra.');
        return false;
    } catch (e) {
        console.error(e);
        errorModal('No se pudo eliminar la compra.');
        return false;
    }
}

/* ================== VER ORDEN DE COMPRA ================== */
function verOrdenCompra(idOC) {
    if (!idOC) return;
    window.location.href = `/OrdenesCompras/NuevoModif/${idOC}`;
}

/* ================== FILTRO SUPERIOR ================== */
async function aplicarFiltrosCompras() {
    const und = Number(document.getElementById("UnidadNegocioFiltro")?.value ?? -1);

    const locSel = document.getElementById("LocalFiltro");
    let loc = -1;
    if (locSel && !locSel.disabled) {
        const val = locSel.value;
        loc = (val === '' || val === '-1') ? -1 : Number(val);
    }

    const prvSel = document.getElementById("ProveedorFiltro");
    let prv = -1;
    if (prvSel) {
        const val = prvSel.value;
        prv = (val === '' || val === '-1') ? -1 : Number(val);
    }

    const fD = document.getElementById("FechaDesdeFiltro")?.value || '';
    const fH = document.getElementById("FechaHastaFiltro")?.value || '';

    await listaCompras({
        IdUnidadNegocio: und,
        IdLocal: loc,
        IdProveedor: prv,
        FechaDesde: fD,
        FechaHasta: fH
    });
}

function limpiarFiltrosCompras() {
    const UN = document.getElementById("UnidadNegocioFiltro");
    const PRV = document.getElementById("ProveedorFiltro");
    const FD = document.getElementById("FechaDesdeFiltro");
    const FH = document.getElementById("FechaHastaFiltro");

    if (UN) UN.value = -1;
    prepararLocalTopInicial();
    if (PRV) PRV.value = -1;

    if (FD && FH && typeof moment !== 'undefined') {
        FD.value = moment().subtract(7, 'days').format('YYYY-MM-DD');
        FH.value = moment().format('YYYY-MM-DD');
    }

    aplicarFiltrosCompras();
}

/* ================== LISTADO (usa ComprasController.Lista) ================== */
async function listaCompras(f) {
    const qs = new URLSearchParams();
    if (typeof f?.IdUnidadNegocio !== 'undefined') qs.append('IdUnidadNegocio', String(f.IdUnidadNegocio));
    if (f?.IdLocal && f.IdLocal > 0) qs.append('IdLocal', String(f.IdLocal));
    if (f?.IdProveedor && f.IdProveedor > 0) qs.append('IdProveedor', String(f.IdProveedor));
    if (f?.FechaDesde) qs.append('FechaDesde', f.FechaDesde);
    if (f?.FechaHasta) qs.append('FechaHasta', f.FechaHasta);

    let data = [];
    try {
        data = await fetchJson(`/Compras/Lista?${qs.toString()}`, { headers: authHeaders() });
    } catch (e) {
        console.error(e);
    }

    renderKpis(data || []);
    await configurarDataTableCompras(data || []);
}

/* ================== DATATABLE ================== */
async function configurarDataTableCompras(data) {
    if (window.ensureKyoExportLibs) await window.ensureKyoExportLibs();
    if (!gridCompras) {
        $('#grd_Compras thead tr').clone(true).addClass('filters').appendTo('#grd_Compras thead');

        gridCompras = $('#grd_Compras').DataTable({
            data: data,
            language: window.kyoDtLanguageEs,
            scrollX: false,
            scrollCollapse: true,
            columns: [
                (window.KyoRowDetail ? KyoRowDetail.columnaAcciones : columnaGridAcciones)({ editar: 'editarCompra', duplicar: 'duplicarCompra', historial: 'verHistorialCompra', eliminar: 'eliminarCompra' }),
                columnaGridId(),
                {
                    data: null,
                    title: 'Nro. Factura',
                    render: r => {
                        const nro = (r.NroFactura || '').toString().trim();
                        if (!nro) return '<span class="text-muted">—</span>';
                        const tipo = (r.TipoFactura || '').toString().trim();
                        return tipo
                            ? `<span title="${tipo}">${nro}</span>`
                            : nro;
                    }
                },
                { data: null, title: 'Fecha', render: r => fmtDate(r.Fecha) },
                {
                    data: null,
                    title: 'Unidad Negocio',
                    render: r => r.UnidadNegocio || r.UnidadNegocioNombre || r.NombreUnidadNegocio || r.IdUnidadNegocio || ''
                },
                {
                    data: null,
                    title: 'Local',
                    render: r => r.Local || r.LocalNombre || r.NombreLocal || r.IdLocal || ''
                },
                {
                    data: null,
                    title: 'Proveedor',
                    render: r => r.Proveedor || r.ProveedorNombre || r.NombreProveedor || r.IdProveedor || ''
                },
                {
                    data: 'OrdenCompra',
                    title: 'O.C.',
                    render: function (val) {
                        if (val && val > 0) {
                            return `
        <button class="btn btn-sm btn-link"
                title="Ver Orden de Compra"
                onclick="verOrdenCompra(${val})">
          <i class="fa fa-eye text-info fa-lg"></i>
        </button>`;
                        }
                        return "<span class='text-muted'>—</span>";
                    },
                    orderable: false,
                    searchable: false
                },
                {
                    data: null,
                    title: 'Subtotal',
                    render: r => fmtARS(r.Subtotal ?? r.SubtotalFinal ?? 0)
                },
                {
                    data: 'SubtotalFinal',
                    title: 'Subtotal Final',
                    render: d => fmtARS(d)
                },
                { data: 'NotaInterna', title: 'Nota Interna', render: d => d || '' },
                { data: 'Pagado', title: 'Pagado', render: d => fmtARS(d) },
                { data: 'Pendiente', title: 'Pendiente', render: d => fmtARS(d) },
                {
                    data: 'EstadoPago',
                    title: 'Pago',
                    render: (d, t) => {
                        if (t !== 'display') return d || '';
                        const map = { Pagada: 'success', Parcial: 'warning', Pendiente: 'danger', 'Sin cargo': 'secondary' };
                        const cls = map[d] || 'secondary';
                        return `<span class="badge bg-${cls}">${d || '—'}</span>`;
                    }
                },
            ],

            dom: 'Bfrtip',
            buttons: [
                {
                    extend: 'excelHtml5',
                    text: 'Exportar Excel',
                    filename: 'Compras',
                    title: '',
                    exportOptions: { columns: ':visible' },
                    className: 'btn-exportar-excel'
                },
                {
                    extend: 'pdfHtml5',
                    text: 'Exportar PDF',
                    filename: 'Compras',
                    title: '',
                    exportOptions: { columns: ':visible' },
                    className: 'btn-exportar-pdf'
                },
                {
                    extend: 'print',
                    text: 'Imprimir',
                    title: '',
                    exportOptions: { columns: ':visible' },
                    className: 'btn-exportar-print'
                },
                'pageLength'
            ],
            orderCellsTop: true,
            fixedHeader: false,

            initComplete: async function () {
                const api = this.api();

                await kyoBindColumnFilters(api, {
                    columns: columnConfig,
                    skipIndexes: [0]
                });

                configurarOpcionesColumnasCompras();

                setTimeout(() => gridCompras.columns.adjust(), 10);

                if (window.CompraDetalle) CompraDetalle.enlazar('#grd_Compras', () => gridCompras);

                // UX (hover + doble click + selección)
                $('#grd_Compras tbody').on('dblclick', 'tr', function () {
                    const id = gridCompras.row(this).data()?.Id;
                    if (id) editarCompra(id);
                });

                const visible = (localStorage.getItem(LS_FILTROS_VISIBLE) ?? '1') === '1';
                setFiltrosState(visible);
            },
        });

    } else {
        gridCompras.clear().rows.add(data).draw();
        renderKpis(data || []);
        const visible = (localStorage.getItem(LS_FILTROS_VISIBLE) ?? '1') === '1';
        setFiltrosState(visible);
    }
}

/* ================== CONFIGURAR OPCIONES COLUMNAS ================== */
function configurarOpcionesColumnasCompras() {
    initGridColumnConfig({
        gridSelector: '#grd_Compras',
        menuSelector: '#configColumnasMenuCompras',
        storageKey: 'Compras_Columnas',
        skipColumn: (_col, index) => index === 0,
    });
}

/* ================== LISTAS PARA COMBOS (selects de filtros) ================== */
async function listaUnidadesNegocioFilter() {
    const data = await fetchJson(`/UnidadesNegocio/ListaUsuario`, { headers: authHeaders() });
    return data.map(x => ({ Id: x.Id, Nombre: x.Nombre }));
}
async function listaLocalesFilter(idUnidadNegocio = -1) {
    const mapLocal = (x) => ({
        Id: x.Id,
        Nombre: x.Nombre,
        IdUnidadNegocio: x.IdUnidadNegocio ?? x.IdCombo
    });

    if (!(Number(idUnidadNegocio) > 0)) {
        const data = await fetchJson(`/Locales/Lista`, { headers: authHeaders() });
        return (data || []).map(mapLocal);
    }

    try {
        const data = await fetchJson(`/Locales/ListaPorUnidad?IdUnidadNegocio=${idUnidadNegocio}`, { headers: authHeaders() });
        return (data || []).map(mapLocal);
    } catch {
        const data = await fetchJson(`/Locales/Lista`, { headers: authHeaders() });
        const arr = (data || []).map(mapLocal);
        return arr.filter(x => Number(x.IdUnidadNegocio ?? -999) === Number(idUnidadNegocio));
    }
}
async function listaProveedoresFilter() {
    const data = await fetchJson(`/Proveedores/Lista`, { headers: authHeaders() });
    return data.map(x => ({ Id: x.Id, Nombre: x.Nombre }));
}

/* ===== Filtros superiores (Top) ===== */
async function listaUnidadesNegocioFiltro() {
    const data = await listaUnidadesNegocioFilter();
    const select = document.getElementById("UnidadNegocioFiltro");
    if (!select) return;
    select.innerHTML = '';
    const option = document.createElement("option");
    option.value = -1; option.text = "-"; select.appendChild(option);
    data.forEach(d => {
        const o = document.createElement("option");
        o.value = d.Id; o.text = d.Nombre; select.appendChild(o);
    });
}
async function listaProveedoresFiltro() {
    const data = await listaProveedoresFilter();
    const select = document.getElementById("ProveedorFiltro");
    if (!select) return;
    select.innerHTML = '';
    const opt = document.createElement('option'); opt.value = -1; opt.text = '-';
    select.appendChild(opt);
    data.forEach(d => {
        const o = document.createElement('option');
        o.value = d.Id; o.text = d.Nombre; select.appendChild(o);
    });
}

/* ===== Local (top) → VACÍO y DESHABILITADO hasta elegir UN ===== */
function prepararLocalTopInicial() {
    const select = document.getElementById("LocalFiltro");
    if (!select) return;
    select.innerHTML = '';
    const placeholder = document.createElement('option');
    placeholder.value = '';
    placeholder.text = '— seleccione unidad —';
    placeholder.disabled = true;
    placeholder.selected = true;
    select.appendChild(placeholder);
    select.disabled = true;
}
async function poblarLocalesTop(idUnidadNegocio = -1) {
    const select = document.getElementById("LocalFiltro");
    if (!select) return;

    if (!(idUnidadNegocio > 0)) {
        prepararLocalTopInicial();
        return;
    }

    select.disabled = false;
    select.innerHTML = '';
    const dash = document.createElement('option'); dash.value = -1; dash.text = '-';
    select.appendChild(dash);

    const data = await listaLocalesFilter(idUnidadNegocio);
    data.forEach(d => {
        const o = document.createElement('option');
        o.value = d.Id; o.text = d.Nombre;
        select.appendChild(o);
    });

    select.value = -1;
}



