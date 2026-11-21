/********************  RecetaS.JS (COMPLETO)  ********************/
let gridRecetas;
let isEditing = false;

/* ================== AUTH / FETCH HELPERS ================== */
// Usa "token" global (mismo que tus otras pantallas)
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
const columnConfig = [
    { index: 2, filterType: 'text' },                                       // Descripción
    { index: 3, filterType: 'text' },                                       // SKU
    { index: 4, filterType: 'select', fetchDataFunc: listaUnidadesNegocioFilter }, // Unidad Negocio
    { index: 5, filterType: 'select', fetchDataFunc: listaUnidadesMedidaFilter },  // Unidad Medida
    { index: 6, filterType: 'select', fetchDataFunc: listaRecetasCategoriaFilter },// CategorÍa
    { index: 7, filterType: 'text' },                                       // Stock
    { index: 8, filterType: 'text' },                                       // Costo SubRecetas
    { index: 9, filterType: 'text' },                                       // Costo Insumos
    { index: 10, filterType: 'text' },                                      // Rendimiento
    { index: 11, filterType: 'text' },                                      // Costo Unitario
    { index: 12, filterType: 'text' },                                      // Costo Porción
];

/* ================== FORMATOS / KPIs ================== */
const _num = v => Number(v ?? 0);
const fmtARS = v => new Intl.NumberFormat('es-AR', { style: 'currency', currency: 'ARS', maximumFractionDigits: 2 }).format(_num(v));
const fmtDec = v => new Intl.NumberFormat('es-AR', { maximumFractionDigits: 2 }).format(_num(v));
function formatNumber(v) { return fmtDec(v); }

// KPIs (Cantidad, Costo SubRecetas total, Costo Insumos total)
function renderKpisServer(kpis) {
    try {
        const k = kpis || {};
        const $ = id => document.getElementById(id);
        if ($('kpiCantidad')) $('kpiCantidad').textContent = fmtDec(k.Cantidad ?? 0);
        if ($('kpiCostoSubRecetas')) $('kpiCostoSubRecetas').textContent = fmtARS(k.CostoSubRecetas ?? 0);
        if ($('kpiCostoInsumos')) $('kpiCostoInsumos').textContent = fmtARS(k.CostoInsumos ?? 0);
    } catch { /* no romper si no están los elementos */ }
}

/* ================== TOGGLE FILTROS (panel + thead .filters) ================== */
// Igual que SubRecetas.js. Si tu Index usa otro id, hay fallback.
const LS_FILTROS_VISIBLE_REC = 'Recetas_FiltrosVisible';
function setFiltrosStateRec(show) {
    const panel = document.getElementById('formFiltrosRec') || document.getElementById('Filtros');
    const icon = document.getElementById('iconFiltrosI'); // mismo id que usás en otras pantallas
    if (panel) panel.style.display = show ? 'block' : 'none';
    // Los filtros por columna del thead siempre visibles
    const row = document.querySelector('#grd_Recetas thead tr.filters');
    if (row) row.style.display = '';
    if (icon) icon.className = show ? 'fa fa-arrow-up me-2' : 'fa fa-arrow-down me-2';
    localStorage.setItem(LS_FILTROS_VISIBLE_REC, show ? '1' : '0');
    setTimeout(() => gridRecetas?.columns?.adjust(), 60);
}
function initToggleFiltrosRec() {
    const btn = document.getElementById('btnToggleFiltrosI');
    if (!btn) return;
    const visible = (localStorage.getItem(LS_FILTROS_VISIBLE_REC) ?? '1') === '1';
    setFiltrosStateRec(visible);
    btn.addEventListener('click', () => {
        const now = (localStorage.getItem(LS_FILTROS_VISIBLE_REC) ?? '1') === '1';
        setFiltrosStateRec(!now);
    });
}

/* ================== INIT ================== */
$(document).ready(() => {
    listaUnidadesNegocioFiltro();
    initRecetasGrid();

    $('#txtDescripcion, #txtCostoUnitario, #txtSku').on('input', function () { validarCampos(); });

    // Inicializar toggle (primer render, aunque todavía no exista thead.filters)
    initToggleFiltrosRec();
});

/* ================== CRUD ================== */
function guardarCambios() {
    if (!validarCampos()) { errorModal('Debes completar los campos requeridos'); return; }

    return withBusy("#btnGuardar", () => {
        const idReceta = $("#txtId").val();
        const nuevoModelo = {
            "Id": idReceta !== "" ? idReceta : 0,
            "Descripcion": $("#txtDescripcion").val(),
            "IdUnidadMedida": $("#UnidadesMedida").val(),
            "IdUnidadNegocio": $("#UnidadesNegocio").val(),
            "IdCategoria": $("#Categorias").val(),
            "Sku": $("#txtSku").val(),
            "CostoUnitario": formatearSinMiles($("#txtCostoUnitario").val()),
        };

        const url = idReceta === "" ? "Recetas/Insertar" : "Recetas/Actualizar";
        const method = idReceta === "" ? "POST" : "PUT";

        return fetch(url, {
            method: method,
            headers: authHeaders({ 'Content-Type': 'application/json;charset=utf-8' }),
            body: JSON.stringify(nuevoModelo)
        })
            .then(r => { if (!r.ok) throw new Error(r.statusText); return r.json(); })
            .then(_ => {
                const mensaje = idReceta === "" ? "Receta registrada correctamente" : "Receta modificada correctamente";
                $('#modalEdicion').modal('hide');
                exitoModal(mensaje);
                aplicarFiltros();
            })
            .catch(err => { console.error('Error:', err); errorModal('Ocurrió un error al guardar.'); });
    });
}

function validarCampos() {
    const descripcion = $("#txtDescripcion").val();
    const sku = $("#txtSku").val();
    const costoUnitario = $("#txtCostoUnitario").val();
    const okDesc = descripcion !== "";
    const okSku = sku !== "";
    const okCosto = costoUnitario !== "";

    $("#lblDescripcion").css("color", okDesc ? "" : "red");
    $("#txtDescripcion").css("border-color", okDesc ? "" : "red");
    $("#lblSku").css("color", okSku ? "" : "red");
    $("#txtSku").css("border-color", okSku ? "" : "red");
    $("#lblCostoUnitario").css("color", okCosto ? "" : "red");
    $("#txtCostoUnitario").css("border-color", okCosto ? "" : "red");

    return okDesc && okSku && okCosto;
}

async function nuevoReceta() { window.location.href = "/Recetas/NuevoModif"; }

async function mostrarModal(modelo) {
    const campos = ["Id", "Sku", "CostoUnitario", "Descripcion"];
    campos.forEach(campo => { $(`#txt${campo}`).val(modelo[campo]); });

    listaUnidadesNegocio();
    listaUnidadesMedida();
    listaRecetasCategoria();

    $('#modalEdicion').modal('show');
    $("#btnGuardar").text("Guardar");
    $("#modalEdicionLabel").text("Editar Receta");

    $('#lblDescripcion, #txtDescripcion').css('color', '').css('border-color', '');
    $('#lblSku, #txtSku').css('color', '').css('border-color', '');
    $('#lblCostoUnitario, #txtCostoUnitario').css('color', '').css('border-color', '');
}

function limpiarModal() {
    const campos = ["Id", "Sku", "CostoUnitario", "Descripcion"];
    campos.forEach(campo => { $(`#txt${campo}`).val(""); });

    $('#lblDescripcion, #txtDescripcion').css('color', '').css('border-color', '');
    $('#lblSku, #txtSku').css('color', '').css('border-color', '');
    $('#lblCostoUnitario, #txtCostoUnitario').css('color', '').css('border-color', '');
}

/* ================== FILTRO SUPERIOR ================== */
async function aplicarFiltros() {
    if (gridRecetas) kyoGridReload(gridRecetas);
    else await initRecetasGrid();
}

async function listaRecetas() {
    await aplicarFiltros();
}

function editarReceta(id) { window.location.href = '/Recetas/NuevoModif/' + id; }
function duplicarReceta(id) { window.location.href = '/Recetas/NuevoModif?duplicar=' + id; }

async function verHistorialReceta(id) {
    try {
        const data = await fetchJson(`/Recetas/Historial?id=${id}`, { headers: authHeaders() });
        renderHistorialModal(data || [], `Historial Receta #${id}`);
    } catch (e) {
        console.error(e);
        errorModal('No se pudo cargar el historial.');
    }
}

async function eliminarReceta(id) {
    return eliminarConCascada({
        url: '/Recetas/Eliminar',
        id,
        confirmMsg: '¿Desea eliminar la Receta?',
        headers: () => authHeaders(),
        onSuccess: async (j) => {
            aplicarFiltros();
            exitoModal(j.mensaje || 'Receta eliminada correctamente');
        }
    });
}

function agregarBotonesExportRecetas() {
    if (!gridRecetas || !$.fn.dataTable.Buttons) return;
    const st = gridRecetas.settings()[0];
    if (st._kyoExport) return;
    st._kyoExport = true;
    const defs = [
        { extend: 'excelHtml5', text: 'Exportar Excel', filename: 'Reporte Recetas', title: '', exportOptions: { columns: ':visible' }, className: 'btn-exportar-excel' },
        { extend: 'pdfHtml5', text: 'Exportar PDF', filename: 'Reporte Recetas', title: '', exportOptions: { columns: ':visible' }, className: 'btn-exportar-pdf' },
        { extend: 'print', text: 'Imprimir', title: '', exportOptions: { columns: ':visible' }, className: 'btn-exportar-print' }
    ];
    defs.forEach((d, i) => {
        try { gridRecetas.button().add(i, d); } catch { /* la página ya está usable */ }
    });
}

async function initRecetasGrid() {
    if (gridRecetas) {
        kyoGridReload(gridRecetas);
        return;
    }

    const libs = window.ensureKyoExportLibs ? window.ensureKyoExportLibs() : Promise.resolve();
    $('#grd_Recetas thead tr').clone(true).addClass('filters').appendTo('#grd_Recetas thead');

    const baseAjax = kyoServerGridAjax('/Recetas/ListaPaginada', () => ({
        IdUnidadNegocio: document.getElementById('UnidadNegocioFiltro')?.value ?? -1
    }));

    gridRecetas = $('#grd_Recetas').DataTable({
            serverSide: true,
            processing: true,
            pageLength: 25,
            order: [[2, 'asc']],
            ajax: function (data, callback) {
                baseAjax(data, function (json) {
                    renderKpisServer(json && json.kpis);
                    callback(json);
                });
            },
            language: window.kyoDtLanguageEs,
            scrollX: false,
            scrollCollapse: true,
            columns: [
                columnaGridAcciones(
                    { editar: 'editarReceta', duplicar: 'duplicarReceta', historial: 'verHistorialReceta', eliminar: 'eliminarReceta' },
                    null,
                    // flecha que despliega el detalle de la receta + los botones de siempre
                    (id, type) => {
                        const botones = renderAccionesGrid(id, { editar: 'editarReceta', duplicar: 'duplicarReceta', historial: 'verHistorialReceta', eliminar: 'eliminarReceta' });
                        return window.RecetaDetalle
                            ? botones.replace('<div class="rp-row-actions" data-id="' + id + '">', '<div class="rp-row-actions" data-id="' + id + '">' + RecetaDetalle.boton())
                            : botones;
                    }),
                columnaGridId(),
                { data: 'Descripcion', title: 'Descripción' },
                { data: 'Sku', title: 'SKU' },
                { data: 'UnidadNegocio', title: 'Unidad Negocio' },
                { data: 'UnidadMedida', title: 'Unidad Medida' },
                { data: 'Categoria', title: 'Categoría' },
                { data: 'Stock', title: 'Stock', render: (d, t, row) => window.KyoStock ? KyoStock.render(d, t, row) : d },
                { data: 'CostoSubRecetas', title: 'Costo SubRecetas' },
                { data: 'CostoInsumos', title: 'Costo Insumos' },
                { data: 'Rendimiento', title: 'Rendimiento' },
                { data: 'CostoUnitario', title: 'Costo Unitario' },
                { data: 'CostoPorcion', title: 'Costo Porción' },
                {
                    data: 'FechaRegistra', title: 'Creado',
                    render: (d, t, row) => t === 'display'
                        ? `${row.UsuarioRegistra || '—'}<br><small class="text-muted">${d ? new Date(d).toLocaleString('es-AR') : '—'}</small>`
                        : d
                },
                {
                    data: 'FechaModifica', title: 'Últ. modificación',
                    render: (d, t, row) => t === 'display'
                        ? `${row.UsuarioModifica || '—'}<br><small class="text-muted">${d ? new Date(d).toLocaleString('es-AR') : '—'}</small>`
                        : d
                },
            ],

            dom: 'Bfrtip',
            buttons: ['pageLength'],
            orderCellsTop: true,
            fixedHeader: false,
            columnDefs: [
                { targets: [8, 9, 11, 12], render: function (d, t) { return (t === 'display') ? fmtARS(d) : d; } },
                { targets: [10], render: function (d, t) { return (t === 'display') ? fmtDec(d) : d; } }, // Rendimiento
            ],

            initComplete: async function () {
                var api = this.api();

                await kyoBindColumnFilters(api, {
                    columns: columnConfig,
                    skipIndexes: [0]
                });

                configurarOpcionesColumnas();

                // Flecha de cada fila: despliega insumos y subrecetas de la receta
                if (window.RecetaDetalle) RecetaDetalle.enlazar('#grd_Recetas', () => gridRecetas);

                setTimeout(() => gridRecetas.columns.adjust(), 10);

                $('#grd_Recetas tbody').on('dblclick', 'tr', function () {
                    var id = gridRecetas.row(this).data()?.Id;
                    if (id) editarReceta(id);
                });

                // Reaplicar toggle ahora que existe thead.filters
                const visible = (localStorage.getItem(LS_FILTROS_VISIBLE_REC) ?? '1') === '1';
                setFiltrosStateRec(visible);
                libs.then(() => agregarBotonesExportRecetas()).catch(() => { });
            },
        });
}

async function configurarDataTable() {
    await initRecetasGrid();
}

/* ================== CONFIGURAR OPCIONES COLUMNAS ================== */
function configurarOpcionesColumnas() {
    initGridColumnConfig({
        gridSelector: '#grd_Recetas',
        menuSelector: '#configColumnasMenu',
        storageKey: 'Recetas_Columnas',
    });
}

/* ================== LISTAS PARA COMBOS ================== */
async function listaUnidadesNegocioFilter() {
    const url = `/UnidadesNegocio/ListaUsuario`;
    const data = await fetchJson(url, { headers: authHeaders() });
    return data.map(x => ({ Id: x.Id, Nombre: x.Nombre }));
}
async function listaUnidadesMedidaFilter() {
    const url = `/UnidadesMedida/Lista`;
    const data = await fetchJson(url, { headers: authHeaders() });
    return data.map(x => ({ Id: x.Id, Nombre: x.Nombre }));
}
async function listaRecetasCategoriaFilter() {
    const url = `/RecetasCategoria/Lista`;
    const data = await fetchJson(url, { headers: authHeaders() });
    return data.map(x => ({ Id: x.Id, Nombre: x.Nombre }));
}

async function listaUnidadesNegocio() {
    const data = await listaUnidadesNegocioFilter();
    $('#UnidadesNegocio').empty();
    const select = document.getElementById("UnidadesNegocio");
    data.forEach(d => {
        const option = document.createElement("option");
        option.value = d.Id; option.text = d.Nombre; select.appendChild(option);
    });
}
async function listaUnidadesMedida() {
    const data = await listaUnidadesMedidaFilter();
    $('#UnidadesMedida').empty();
    const select = document.getElementById("UnidadesMedida");
    data.forEach(d => {
        const option = document.createElement("option");
        option.value = d.Id; option.text = d.Nombre; select.appendChild(option);
    });
}
async function listaRecetasCategoria() {
    const data = await listaRecetasCategoriaFilter();
    $('#Categorias').empty();
    const select = document.getElementById("Categorias");
    data.forEach(d => {
        const option = document.createElement("option");
        option.value = d.Id; option.text = d.Nombre; select.appendChild(option);
    });
}

async function listaUnidadesNegocioFiltro() {
    const data = await listaUnidadesNegocioFilter();
    $('#UnidadNegocioFiltro').empty();
    const select = document.getElementById("UnidadNegocioFiltro");
    if (select) {
        const option = document.createElement("option");
        option.value = -1; option.text = "-"; select.appendChild(option);
        data.forEach(d => {
            const o = document.createElement("option");
            o.value = d.Id; o.text = d.Nombre; select.appendChild(o);
        });
    }
}

/********************  FIN RecetaS.JS  ********************/
