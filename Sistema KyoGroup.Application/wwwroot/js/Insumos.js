/* =============================================================
 * Insumos.js (FULL) ? adaptado a header KPI + filtros
 * Sin remover nada. Agrega KPIs + filtros top + token en fetch.
 * ============================================================= */

let gridInsumos;
let isEditing = false;

const columnConfig = [
    { index: 2, filterType: 'text' },
    { index: 3, filterType: 'text' },
    { index: 4, filterType: 'text' },
    { index: 5, filterType: 'text' },
    { index: 6, filterType: 'select', fetchDataFunc: listaUnidadesMedidaFilter },
    { index: 7, filterType: 'text' },
    { index: 8, filterType: 'select', fetchDataFunc: listaInsumosCategoriaFilter },
    { index: 9, filterType: 'text' },
    { index: 10, filterType: 'text' },
    { index: 11, filterType: 'text' },
    { index: 12, filterType: 'text' },
    { index: 13, filterType: 'text' },
    { index: 14, filterType: 'text' },
    { index: 15, filterType: 'text' },
    { index: 17, filterType: 'text' },
    { index: 18, filterType: 'text' },
    { index: 19, filterType: 'text' },
];

let unidadesNegocioSeleccionados = [];
let ProveedoresAsignados = [];

/* ==========================
 * Helpers formateo / num
 * ========================== */
function _num(n) { return parseFloat(n) || 0; }
function formatNumber(n) {
    try {
        const val = _num(n);
        return new Intl.NumberFormat('es-AR', { style: 'currency', currency: 'ARS', maximumFractionDigits: 2 }).format(val);
    } catch {
        const v = Math.round(_num(n) * 100) / 100;
        return '$' + v.toLocaleString('es-AR', { minimumFractionDigits: 2 });
    }
}

/* ==========================
 * KPIs (NUEVO)
 * ========================== */
function actualizarKpisInsumos(data) {
    const arr = Array.isArray(data) ? data : [];
    const total = arr.length;
    let conProv = 0, sinProv = 0;
    let sumaCosto = 0, countCosto = 0;

    for (const r of arr) {
        const cantProv = _num(r.CantidadProveedores);
        if (cantProv > 0) conProv++; else sinProv++;

        const cu = _num(r.CostoUnitario);
        if (cu > 0) { sumaCosto += cu; countCosto++; }
    }

    const promedio = countCosto > 0 ? (sumaCosto / countCosto) : 0;

    const elTot = document.getElementById('kpiCantInsumos');
    const elSin = document.getElementById('kpiSinProveedor');

    if (elTot) elTot.textContent = total;
    if (elSin) elSin.textContent = sinProv;
}

/* ==========================
 * READY
 * ========================== */
$(document).ready(() => {

    // Cargar opciones del filtro top y luego grilla server-side
    _cargarFiltrosInsumos().then(() => {
        initInsumosGrid();
        cargarKpisInsumos();
    });
    iniciarImportacionInsumos();

    // Inicializar combos, validaciones del form de edición
    document.querySelectorAll("#formInsumo input, #formInsumo select, #formInsumo textarea, #btnUnidadesNegocio").forEach(el => {
        el.setAttribute("autocomplete", "off");
        el.addEventListener("input", () => validarCampoIndividual(el));
        el.addEventListener("change", () => validarCampoIndividual(el));
        el.addEventListener("blur", () => validarCampoIndividual(el));
    });

    document.querySelectorAll(".unidades-check").forEach(cb => {
        cb.addEventListener("change", function () {
            actualizarTextoUnidadesNegocio();
            validarCampoIndividual(document.getElementById("btnUnidadesNegocio"));
        });
    });

    document.getElementById("btnUnidadesNegocio")?.addEventListener("blur", function () {
        validarCampoIndividual(this);
    });


    // Carga de listas para el modal (cuando corresponda)
    listaUnidadesNegocio();
});

/* ============================================================
 * CRUD / Guardado
 * ============================================================ */
function guardarCambios() {
    if (!validarCampos()) return;

    return withBusy("#btnGuardar", () => {
        const idInsumo = $("#txtId").val();

        const esNuevo = !idInsumo || idInsumo === "0";
        const nuevoModelo = {
            Id: esNuevo ? 0 : parseInt(idInsumo),
            Descripcion: $("#txtDescripcion").val(),
            Sku: $("#txtSku").val(),
            Presentacion: $("#txtPresentacion").val(),
            IdTipo: idSelectOpcional("#Tipos"),
            Orden: numeroOpcional("#txtOrden"),
            Activo: $("#chkActivo").is(":checked"),
            CodRubro: $("#txtCodRubro").val(),
            CodProducto: $("#txtCodProducto").val(),
            StockDely: $("#chkStockDely").is(":checked"),
            StockSalon: $("#chkStockSalon").is(":checked"),
            IvaPorc: numeroOpcional("#txtIva"),
            TipoRendimiento: parseInt($("#cboTipoRendimiento").val() || '0', 10) || 0,
            Rendimiento: (() => {
                const tipo = parseInt($("#cboTipoRendimiento").val() || '0', 10) || 0;
                if (tipo === 0) return 1;
                const n = parseFloat(String($("#txtRendimiento").val() || '').replace(',', '.'));
                return Number.isFinite(n) && n > 0 ? n : 1;
            })(),
            IdUnidadMedida: parseInt($("#UnidadesMedida").val()),
            IdCategoria: parseInt($("#Categorias").val()),
            InsumosUnidadesNegocios: unidadesNegocioSeleccionados.map(id => ({ IdUnidadNegocio: id })),
            InsumosProveedores: ProveedoresAsignados.map(p => ({
                IdProveedor: p.IdProveedor,
                IdListaProveedor: p.IdListaProveedor
            }))
        };

        const url = esNuevo ? "/Insumos/Insertar" : "/Insumos/Actualizar";
        const method = esNuevo ? "POST" : "PUT";

        return fetch(url, {
            method,
            headers: {
                'Authorization': 'Bearer ' + token,
                'Content-Type': 'application/json;charset=utf-8'
            },
            body: JSON.stringify(nuevoModelo)
        })
            .then(async response => {
                const data = await response.json();

                if (data.valor == false && data.mensaje != null) {
                    errorModal(data.mensaje);
                    return;
                } else if (data.valor == false) {
                    errorModal("El insumo no se ha podido guardar correctamente");
                    return;
                }

                if (!esNuevo) {
                    if (typeof bsHide === 'function') bsHide('#modalEdicion');
                    else $('#modalEdicion').modal('hide');
                } else {
                    limpiarModal();
                    seleccionarTodasUN();
                }

                exitoModal(data.mensaje || "Insumo guardado correctamente");

                if (typeof aplicarFiltros === 'function') aplicarFiltros();
                else aplicarFiltrosInsumos();

            })
            .catch(error => {
                errorModal(error.message);
                console.error('Error:', error);
            });
    });
}

async function nuevoInsumo() {
    try {
        limpiarModal();
        await listaUnidadesNegocio(true);
        await listaUnidadesMedida();
        await listaInsumosCategoria();
        await listaInsumosTipo();

        if (typeof bsShow === 'function') bsShow('#modalEdicion');
        else $('#modalEdicion').modal('show');

        $("#btnGuardar").text("Registrar");
        $("#modalEdicionLabel").text("Nuevo Insumo");
    } catch (err) {
        console.error(err);
        errorModal(err?.message || "No se pudo abrir el alta de insumo.");
    }
}

function seleccionarTodasUN() {
    const master = document.getElementById('checkTodosUnidades');
    if (master) {
        master.checked = true;
        master.dispatchEvent(new Event('change', { bubbles: true }));
    }
}




async function mostrarModal(modelo) {
    try {
        limpiarModal();

        const idVal = modelo?.Id && Number(modelo.Id) > 0 ? modelo.Id : "";
        $("#txtId").val(idVal);
        $("#txtSku").val(modelo?.Sku ?? "");
        $("#txtDescripcion").val(modelo?.Descripcion ?? "");
        $("#txtPresentacion").val(modelo?.Presentacion ?? "");
        $("#txtOrden").val(modelo?.Orden ?? "");
        $("#txtCodRubro").val(modelo?.CodRubro ?? "");
        $("#txtCodProducto").val(modelo?.CodProducto ?? "");
        $("#txtIva").val(modelo?.IvaPorc ?? "");
        const tipoRend = Number(modelo?.TipoRendimiento);
        $("#cboTipoRendimiento").val(Number.isFinite(tipoRend) ? String(tipoRend) : '0');
        const rend = Number(modelo?.Rendimiento);
        $("#txtRendimiento").val(Number.isFinite(rend) && rend > 0 ? rend : 1);
        actualizarUiRendimientoInsumo();
        const chkActivo = document.getElementById("chkActivo");
        const chkDely = document.getElementById("chkStockDely");
        const chkSalon = document.getElementById("chkStockSalon");
        if (chkActivo) chkActivo.checked = modelo?.Activo !== false;
        if (chkDely) chkDely.checked = modelo?.StockDely === true;
        if (chkSalon) chkSalon.checked = modelo?.StockSalon === true;

        await listaUnidadesNegocio();
        await listaUnidadesMedida();
        await listaInsumosCategoria();
        await listaInsumosTipo();
        setInfoAuditoria(modelo);

        const idCat = modelo?.IdCategoria ?? "";
        const idUm = modelo?.IdUnidadMedida ?? "";
        const idTipo = modelo?.IdTipo ?? "";
        if (window.KyoSelect2?.setValue) {
            KyoSelect2.setValue(document.getElementById('Categorias'), idCat);
            KyoSelect2.setValue(document.getElementById('UnidadesMedida'), idUm);
            KyoSelect2.setValue(document.getElementById('Tipos'), idTipo);
        } else {
            const cat = document.getElementById("Categorias");
            const um = document.getElementById("UnidadesMedida");
            const tipo = document.getElementById("Tipos");
            if (cat) cat.value = String(idCat);
            if (um) um.value = String(idUm);
            if (tipo) tipo.value = String(idTipo);
            $("#Categorias").trigger('change');
            $("#UnidadesMedida").trigger('change');
            $("#Tipos").trigger('change');
        }

        const unidades = unwrapJsonList(modelo?.InsumosUnidadesNegocios || modelo?.insumosUnidadesNegocios);
        const idsUnidades = unidades.map(x => parseInt(x.IdUnidadNegocio ?? x.idUnidadNegocio)).filter(n => Number.isFinite(n));
        unidadesNegocioSeleccionados = [];

        document.querySelectorAll(".unidades-check").forEach(cb => {
            const id = parseInt(cb.value);
            const seleccionado = idsUnidades.includes(id);
            cb.checked = seleccionado;
            if (seleccionado) unidadesNegocioSeleccionados.push(id);
        });

        actualizarTextoUnidadesNegocio();

        const proveedores = unwrapJsonList(modelo?.InsumosProveedores || modelo?.insumosProveedores);
        ProveedoresAsignados = proveedores.map(x => ({
            IdInsumo: x.IdInsumo ?? x.idInsumo,
            IdProveedor: x.IdProveedor ?? x.idProveedor,
            IdListaProveedor: x.IdListaProveedor ?? x.idListaProveedor
        }));
        actualizarBadgeProveedoresAsignados();

        if (typeof bsShow === 'function') bsShow('#modalEdicion');
        else $('#modalEdicion').modal('show');
        $("#btnGuardar").text(idVal ? "Guardar" : "Registrar");
        $("#modalEdicionLabel").text(idVal ? "Editar Insumo" : "Duplicar Insumo");
    } catch (err) {
        console.error(err);
        errorModal(err?.message || "No se pudo abrir el insumo.");
    }
}

function unwrapJsonList(data) {
    if (data == null) return [];
    if (Array.isArray(data)) return data;
    if (Array.isArray(data.$values)) return data.$values;
    if (Array.isArray(data.values)) return data.values;
    return [];
}

/* ============================================================
 * Filtros Top (NUEVO) + compatibilidad con tu aplicarFiltros()
 * ============================================================ */
function _defaultUnidadNegocio() { return '-1'; }

async function _cargarFiltrosInsumos() {
    const data = await listaUnidadesNegocioFilter();
    const sel = document.getElementById("UnidadNegocioFiltro");
    if (!sel) return;

    sel.innerHTML = "";
    const opAll = document.createElement("option");
    opAll.value = "-1";
    opAll.textContent = "Todos";
    sel.appendChild(opAll);

    data.forEach(x => {
        const op = document.createElement("option");
        op.value = x.Id;
        op.textContent = x.Nombre;
        sel.appendChild(op);
    });

    // Si tenés Select2 disponible
    if (window.$ && typeof $().select2 === 'function') {
        $("#UnidadNegocioFiltro").select2({ placeholder: "Todos", allowClear: false, width: "100%" });
    }
}

async function aplicarFiltrosInsumos() {
    if (gridInsumos) {
        kyoGridReload(gridInsumos);
    } else {
        await initInsumosGrid();
    }
    await cargarKpisInsumos();
}

// Wrapper para no romper llamadas existentes
async function aplicarFiltros() {
    await aplicarFiltrosInsumos();
}

async function limpiarFiltrosInsumos() {
    const sel = document.getElementById("UnidadNegocioFiltro");
    if (sel) {
        sel.value = _defaultUnidadNegocio();
        if (window.$ && typeof $().select2 === 'function') {
            $("#UnidadNegocioFiltro").val(_defaultUnidadNegocio()).trigger('change.select2');
        }
    }

    // Limpiar filtros de columnas (thead clonado)
    if (window.gridInsumos) {
        const api = $('#grd_Insumos').DataTable();
        $('#grd_Insumos thead tr.filters th input').each(function () { this.value = ''; });
        $('#grd_Insumos thead tr.filters th select').each(function () { $(this).val('').trigger('change.select2'); });
        api.columns().search('').draw();
    }

    await aplicarFiltrosInsumos();
}

/* ============================================================
 * Data fetch
 * ============================================================ */
async function aplicarFiltrosOldCompat() { // (por si lo llamabas en algún lado)
    return aplicarFiltrosInsumos();
}

async function cargarKpisInsumos() {
    const un = document.getElementById("UnidadNegocioFiltro")?.value || _defaultUnidadNegocio();
    try {
        const response = await fetch(`/Insumos/Kpis?IdUnidadNegocio=${un}`, {
            method: 'GET',
            headers: { 'Authorization': 'Bearer ' + token, 'Content-Type': 'application/json' }
        });
        const data = await response.json();
        const elTot = document.getElementById('kpiCantInsumos');
        const elSin = document.getElementById('kpiSinProveedor');
        if (elTot) elTot.textContent = data.total ?? 0;
        if (elSin) elSin.textContent = data.sinProveedor ?? 0;
    } catch { /* KPIs opcionales */ }
}

async function listaInsumos(UnidadNegocio) {
    await aplicarFiltrosInsumos();
}

const editarInsumo = id => {
    fetch("/Insumos/EditarInfo?id=" + id, {
        method: 'GET',
        headers: {
            'Authorization': 'Bearer ' + token,
            'Content-Type': 'application/json'
        }
    })
        .then(async response => {
            if (!response.ok) throw new Error("No se pudo cargar el insumo.");
            const dataJson = await response.json();
            if (dataJson?.valor === false) throw new Error(dataJson.mensaje || "No se pudo cargar el insumo.");
            if (!dataJson) throw new Error("No se pudo cargar el insumo.");
            await mostrarModal(dataJson);
        })
        .catch((err) => {
            console.error(err);
            errorModal(err?.message || "Ha ocurrido un error.");
        });
};

async function eliminarInsumo(id) {
    return eliminarConCascada({
        url: '/Insumos/Eliminar',
        id,
        confirmMsg: '¿Desea eliminar el Insumo?',
        headers: () => ({
            'Authorization': 'Bearer ' + token,
            'Content-Type': 'application/json'
        }),
        onSuccess: async (j) => {
            aplicarFiltrosInsumos();
            exitoModal(j.mensaje || 'Insumo eliminado correctamente');
        }
    });
}

/* ============================================================
 * Filtro "Asociado" con iconos: Todos / Asociado / Sin asociar
 * (el servidor lo recibe como columns[idx][search][value] = "1" | "0")
 * ============================================================ */
function bindFiltroAsociado(api, idx) {
    const $thead = $(api.table().header()).closest('thead');
    const $cell = $thead.find('tr.filters th').eq(idx);
    if (!$cell.length) return;

    const opciones = [
        { valor: '', icono: 'fa-list-ul', clase: 'is-all', titulo: 'Todos' },
        { valor: '1', icono: 'fa-check', clase: 'is-yes', titulo: 'Solo asociados' },
        { valor: '0', icono: 'fa-times', clase: 'is-no', titulo: 'Solo sin asociar' }
    ];

    const $grupo = $('<div class="ins-asoc-filter" role="group" aria-label="Filtrar por asociado"></div>');
    opciones.forEach(function (o) {
        $('<button type="button" class="ins-asoc-btn"></button>')
            .addClass(o.clase)
            .toggleClass('active', o.valor === '')
            .attr({ title: o.titulo, 'aria-label': o.titulo, 'data-valor': o.valor })
            .html('<i class="fa ' + o.icono + '"></i>')
            .appendTo($grupo);
    });

    $grupo.on('click', '.ins-asoc-btn', function (e) {
        e.stopPropagation();
        const valor = String($(this).attr('data-valor') || '');
        $grupo.find('.ins-asoc-btn').removeClass('active');
        $(this).addClass('active');
        api.column(idx).search(valor, false, false).draw();
    });

    $cell.empty().append($grupo);
}

/* ============================================================
 * DataTable
 * ============================================================ */
async function initInsumosGrid() {
    if (window.ensureKyoExportLibs) await window.ensureKyoExportLibs();
    if (gridInsumos) return;

    $('#grd_Insumos thead tr').clone(true).addClass('filters').appendTo('#grd_Insumos thead');
    gridInsumos = $('#grd_Insumos').DataTable({
        serverSide: true,
        processing: true,
        ajax: kyoServerGridAjax('/Insumos/ListaPaginada', () => ({
            IdUnidadNegocio: document.getElementById('UnidadNegocioFiltro')?.value ?? _defaultUnidadNegocio()
        })),
            language: window.kyoDtLanguageEs,
            scrollX: true,
            scrollCollapse: true,
            order: [[2, 'asc']],
            columns: [
                columnaGridAcciones(null, null, function (id) {
                    return `<div class="rp-row-actions" data-id="${id}">
        <button type="button" class="btn btn-sm rp-act rp-act-edit" title="Editar" onclick="editarInsumo(${id})"><i class="fa fa-pencil-square-o"></i></button>
        <button type="button" class="btn btn-sm rp-act rp-act-view" title="Duplicar" onclick="duplicarInsumo(${id})"><i class="fa fa-clone"></i></button>
        <button type="button" class="btn btn-sm rp-act rp-act-view" title="Historial" onclick="verHistorialInsumo(${id})"><i class="fa fa-history"></i></button>
        <button type="button" class="btn btn-sm rp-act rp-act-del" title="Eliminar" onclick="eliminarInsumo(${id})"><i class="fa fa-trash-o"></i></button>
      </div>`;
                }),
                columnaGridId(),
                { data: 'Orden', defaultContent: '' },
                { data: 'Descripcion' },
                { data: 'Sku' },
                { data: 'Presentacion', defaultContent: '' },
                { data: 'UnidadMedida' },
                { data: 'Tipo', defaultContent: '' },
                { data: 'Categoria' },
                { data: 'Activo', render: (d, t) => t === 'sort' || t === 'type' ? (d ? 1 : 0) : insSiNo(d) },
                { data: 'CodRubro', defaultContent: '' },
                { data: 'CodProducto', defaultContent: '' },
                { data: 'StockDely', render: (d, t) => t === 'sort' || t === 'type' ? (d === true ? 1 : d === false ? 0 : -1) : insSiNo(d) },
                { data: 'StockSalon', render: (d, t) => t === 'sort' || t === 'type' ? (d === true ? 1 : d === false ? 0 : -1) : insSiNo(d) },
                { data: 'IvaPorc', render: (d, t) => t === 'sort' || t === 'type' ? (d ?? '') : insIva(d) },
                {
                    data: 'Rendimiento',
                    defaultContent: '1',
                    render: (d, t, row) => {
                        const n = Number(d);
                        const v = Number.isFinite(n) && n > 0 ? n : 1;
                        const tipo = Number(row?.TipoRendimiento ?? 0);
                        if (t === 'sort' || t === 'type') return v;
                        if (tipo === 1 && v < 1) {
                            const merma = Math.round((1 - v) * 100);
                            return `<span title="Aprovechamiento">Merma ${merma}%</span> <small class="text-muted">(${v})</small>`;
                        }
                        if (tipo === 2) {
                            return `<span title="Conversión">Conv. ${v}</span>`;
                        }
                        return '<span class="text-muted">—</span>';
                    }
                },
                { data: 'Stock', title: 'Stock', orderable: false, render: (d, t, row) => window.KyoStock ? KyoStock.render(d, t, row) : d },
                { data: 'FechaActualizacion' },
                { data: 'ProveedorDestacado' },
                { data: 'CostoUnitario' },
                {
                    data: null,
                    title: "Asociado",
                    className: "text-center",
                    orderable: false,
                    render: function (data, type, row) {
                        return row.CantidadProveedores > 0
                            ? "<i class='fa fa-check text-success'></i>"
                            : "<i class='fa fa-times text-danger'></i>";
                    }
                }
            ],
            dom: 'Bfrtip',
            buttons: [
                {
                    extend: 'excelHtml5',
                    text: 'Exportar Excel',
                    filename: 'Reporte Insumos',
                    title: '',
                    exportOptions: { columns: [2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 14, 15] },
                    className: 'btn-exportar-excel',
                },
                {
                    extend: 'pdfHtml5',
                    text: 'Exportar PDF',
                    filename: 'Reporte Insumos',
                    title: '',
                    exportOptions: { columns: [2, 3, 4, 5, 6, 7, 8] },
                    className: 'btn-exportar-pdf',
                },
                {
                    extend: 'print',
                    text: 'Imprimir',
                    title: '',
                    exportOptions: { columns: [2, 3, 4, 5, 6, 7, 8] },
                    className: 'btn-exportar-print'
                },
                'pageLength'
            ],
            orderCellsTop: true,
            fixedHeader: false,

            columnDefs: [
                {
                    render: function (data) {
                        if (data) {
                            const date = new Date(data);
                            return moment(date, 'YYYY-MM-DD hh:mm').format('DD/MM/YYYY hh:mm');
                        }
                        return '';
                    },
                    targets: [17]
                },
                {
                    render: function (data) {
                        return formatNumber(data);
                    },
                    targets: [19]
                }
            ],

            initComplete: async function () {
                const api = this.api();

                await kyoBindColumnFilters(api, {
                    columns: columnConfig,
                    skipIndexes: [0, 1, 20]
                });

                bindFiltroAsociado(api, 20);

                configurarOpcionesColumnas();

                setTimeout(function () {
                    gridInsumos.columns.adjust();
                }, 10);

                // KPIs desde endpoint dedicado (totales del filtro actual)
                cargarKpisInsumos();

                // (Permanece tu lógica de íconos de mapa si la usabas)
                $('body').on('mouseenter', '#grd_Insumos .fa-map-marker', function () {
                    $(this).css('cursor', 'pointer');
                });
                $('body').on('click', '#grd_Insumos .fa-map-marker', function () {
                    const locationText = $(this).parent().text().trim().replace(' ', ' ');
                    const url = 'https://www.google.com/maps?q=' + encodeURIComponent(locationText);
                    window.open(url, '_blank');
                });
            },
        });
}

/* compat: llamadas antiguas */
async function configurarDataTable() {
    await initInsumosGrid();
}

/* ============================================================
 * Configuración columnas (persistencia localStorage)
 * ============================================================ */
function configurarOpcionesColumnas() {
    initGridColumnConfig({
        gridSelector: '#grd_Insumos',
        menuSelector: '#configColumnasMenu',
        storageKey: 'Insumos_Columnas_v2',
    });
}

/* ============================================================
 * Listas (con token)
 * ============================================================ */
async function listaUnidadesNegocioFilter() {
    const url = `/UnidadesNegocio/Lista`;
    const response = await fetch(url, {
        method: 'GET',
        headers: {
            'Authorization': 'Bearer ' + token,
            'Content-Type': 'application/json'
        }
    });
    if (!response.ok) throw new Error('No se pudieron cargar las unidades de negocio.');
    const data = await response.json();
    if (!Array.isArray(data)) return [];
    return data.map(x => ({ Id: x.Id, Nombre: x.Nombre }));
}

async function listaUnidadesMedidaFilter() {
    const url = `/UnidadesMedida/Lista`;
    const response = await fetch(url, {
        method: 'GET',
        headers: {
            'Authorization': 'Bearer ' + token,
            'Content-Type': 'application/json'
        }
    });
    if (!response.ok) throw new Error('No se pudieron cargar las unidades de medida.');
    const data = await response.json();
    if (!Array.isArray(data)) return [];
    return data.map(x => ({ Id: x.Id, Nombre: x.Nombre }));
}

async function listaInsumosCategoriaFilter() {
    const url = `/InsumosCategoria/Lista`;
    const response = await fetch(url, {
        method: 'GET',
        headers: {
            'Authorization': 'Bearer ' + token,
            'Content-Type': 'application/json'
        }
    });
    if (!response.ok) throw new Error('No se pudieron cargar las categorías.');
    const data = await response.json();
    if (!Array.isArray(data)) return [];
    return data.map(x => ({ Id: x.Id, Nombre: x.Nombre }));
}

async function listaUnidadesNegocio(autoSelectAll = false) {
    const data = await listaUnidadesNegocioFilter();
    const contenedor = document.getElementById("listaUnidades");
    if (!contenedor) return;

    contenedor.innerHTML = `
        <div class="form-check">
            <input class="form-check-input" type="checkbox" id="checkTodosUnidades">
            <label class="form-check-label" for="checkTodosUnidades">Seleccionar todos</label>
        </div>
        <hr class="my-2" />
    `;

    (Array.isArray(data) ? data : []).forEach(p => {
        const wrapper = document.createElement("div");
        wrapper.className = "form-check";
        wrapper.innerHTML = `
            <input class="form-check-input unidades-check" type="checkbox" value="${p.Id}" id="unidadNegocio${p.Id}">
            <label class="form-check-label" for="unidadNegocio${p.Id}">${p.Nombre}</label>
        `;
        contenedor.appendChild(wrapper);
    });

    // Listeners
    const master = document.getElementById("checkTodosUnidades");
    if (!master) return;
    master.addEventListener("change", function () {
        document.querySelectorAll(".unidades-check").forEach(cb => cb.checked = this.checked);
        actualizarTextoUnidadesNegocio();
        validarCampoIndividual(document.getElementById("btnUnidadesNegocio"));
    });

    document.querySelectorAll(".unidades-check").forEach(cb => {
        cb.addEventListener("change", function () {
            actualizarTextoUnidadesNegocio();
            validarCampoIndividual(document.getElementById("btnUnidadesNegocio"));
        });
    });

    // AUTO: simular "Seleccionar todos" al terminar de armar la lista
    if (autoSelectAll) {
        master.checked = true;
        master.dispatchEvent(new Event('change', { bubbles: true }));
    }
}

async function listaUnidadesMedida() {
    const data = await listaUnidadesMedidaFilter();
    $('#UnidadesMedida option').remove();

    const select = document.getElementById("UnidadesMedida");
    const optionDefault = document.createElement("option");
    optionDefault.value = "";
    optionDefault.text = "Seleccionar";
    optionDefault.disabled = true;
    optionDefault.selected = true;
    select.appendChild(optionDefault);

    for (let i = 0; i < data.length; i++) {
        const option = document.createElement("option");
        option.value = data[i].Id;
        option.text = data[i].Nombre;
        select.appendChild(option);
    }
}

async function listaInsumosTipoFilter() {
    const response = await fetch('/InsumosTipo/Lista', {
        method: 'GET',
        headers: {
            'Authorization': 'Bearer ' + token,
            'Content-Type': 'application/json'
        }
    });
    if (!response.ok) throw new Error('No se pudieron cargar los tipos.');
    const data = await response.json();
    if (!Array.isArray(data)) return [];
    return data.map(x => ({ Id: x.Id, Nombre: x.Nombre }));
}

async function listaInsumosTipo() {
    const data = await listaInsumosTipoFilter();
    const select = document.getElementById("Tipos");
    if (!select) return;
    $('#Tipos option').remove();
    const optionDefault = document.createElement("option");
    optionDefault.value = "";
    optionDefault.text = "Seleccionar";
    optionDefault.disabled = true;
    optionDefault.selected = true;
    select.appendChild(optionDefault);
    for (let i = 0; i < data.length; i++) {
        const option = document.createElement("option");
        option.value = data[i].Id;
        option.text = data[i].Nombre;
        select.appendChild(option);
    }
}

function idSelectOpcional(sel) {
    const n = parseInt($(sel).val(), 10);
    return Number.isFinite(n) && n > 0 ? n : null;
}

async function listaInsumosCategoria() {
    const data = await listaInsumosCategoriaFilter();
    $('#Categorias option').remove();

    const select = document.getElementById("Categorias");
    const optionDefault = document.createElement("option");
    optionDefault.value = "";
    optionDefault.text = "Seleccionar";
    optionDefault.disabled = true;
    optionDefault.selected = true;
    select.appendChild(optionDefault);

    for (let i = 0; i < data.length; i++) {
        const option = document.createElement("option");
        option.value = data[i].Id;
        option.text = data[i].Nombre;
        select.appendChild(option);
    }
}

async function listaUnidadesNegocioFiltro() {
    // (mantengo por compatibilidad si lo llamabas)
    return listaUnidadesNegocioFilter();
}

/* ============================================================
 * Modal Proveedores Asignados
 * ============================================================ */
function _paEsc(s) {
    return String(s ?? '')
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;');
}

function actualizarBadgeProveedoresAsignados() {
    const badge = document.getElementById('badgeProveedoresAsignados');
    if (!badge) return;
    const n = Array.isArray(ProveedoresAsignados) ? ProveedoresAsignados.length : 0;
    badge.textContent = String(n);
    badge.classList.toggle('d-none', n <= 0);
}

function actualizarContadoresPa() {
    const rows = document.querySelectorAll('#tablaProveedoresAsignados tbody tr');
    let visible = 0;
    let selected = 0;
    let visibleChecked = 0;
    let visibleTotal = 0;

    rows.forEach(row => {
        if (row.style.display === 'none') return;
        visible++;
        const cb = row.querySelector('.chk-asignacion');
        if (!cb) return;
        visibleTotal++;
        if (cb.checked) {
            selected++;
            visibleChecked++;
        }
    });

    // Contar seleccionados (incluye ocultos por filtro)
    selected = document.querySelectorAll('#tablaProveedoresAsignados tbody .chk-asignacion:checked').length;

    const elV = document.getElementById('paVisibleCount');
    const elS = document.getElementById('paSelectedCount');
    if (elV) elV.textContent = String(visible);
    if (elS) elS.textContent = String(selected);

    const empty = document.getElementById('paEmptyState');
    if (empty) empty.classList.toggle('d-none', visible > 0);

    const master = document.getElementById('paCheckAllVisible');
    if (master) {
        master.indeterminate = visibleChecked > 0 && visibleChecked < visibleTotal;
        master.checked = visibleTotal > 0 && visibleChecked === visibleTotal;
    }
}

function toggleAsignacionesVisibles(checked) {
    document.querySelectorAll('#tablaProveedoresAsignados tbody tr').forEach(row => {
        if (row.style.display === 'none') return;
        const cb = row.querySelector('.chk-asignacion');
        if (!cb) return;
        cb.checked = !!checked;
        row.classList.toggle('fila-asignada', !!checked);
    });
    actualizarContadoresPa();
}

function abrirModalProveedoresAsignados() {
    const idInsumo = parseInt($("#txtId").val(), 10);
    const idI = Number.isFinite(idInsumo) && idInsumo > 0 ? idInsumo : 0;

    fetch(`/ProveedoresInsumos/Lista?idProveedor=-1`, {
        method: 'GET',
        headers: {
            'Authorization': 'Bearer ' + token,
            'Content-Type': 'application/json'
        }
    })
        .then(response => {
            if (!response.ok) throw new Error('No se pudo cargar la lista de proveedores.');
            return response.json();
        })
        .then(data => {
            const list = Array.isArray(data) ? data : (data?.$values || []);
            const tbody = document.querySelector("#tablaProveedoresAsignados tbody");
            tbody.innerHTML = "";

            const asignados = [];
            const noAsignados = [];

            list.forEach(item => {
                const idProv = parseInt(item.IdProveedor ?? item.idProveedor, 10);
                const idLista = parseInt(item.Id ?? item.id, 10);
                const isChecked = (ProveedoresAsignados || []).some(x =>
                    parseInt(x.IdListaProveedor, 10) === idLista &&
                    parseInt(x.IdProveedor, 10) === idProv
                );

                const codigo = item.Codigo ?? item.codigo ?? '';
                const desc = item.Descripcion ?? item.descripcion ?? '';
                const prov = item.Proveedor ?? item.proveedor ?? '';
                const costo = item.CostoUnitario ?? item.costoUnitario;

                const tr = document.createElement("tr");
                tr.className = isChecked ? "fila-asignada" : "";
                tr.innerHTML = `
                    <td>
                        <span class="pa-prov">${_paEsc(prov)}</span>
                    </td>
                    <td>
                        <div class="pa-desc">${_paEsc(desc)}</div>
                        ${costo != null && costo !== '' ? `<div class="pa-meta">Unitario: ${_paEsc(Number(costo).toLocaleString('es-AR', { minimumFractionDigits: 2, maximumFractionDigits: 4 }))}</div>` : ''}
                    </td>
                    <td><code class="pa-code">${codigo ? _paEsc(codigo) : '—'}</code></td>
                    <td class="text-center">
                        <input type="checkbox" class="form-check-input chk-asignacion"
                            data-idproveedor="${idProv}"
                            data-idlistaproveedor="${idLista}"
                            ${isChecked ? "checked" : ""}>
                    </td>
                `;

                isChecked ? asignados.push(tr) : noAsignados.push(tr);
            });

            [...asignados, ...noAsignados].forEach(tr => tbody.appendChild(tr));

            // Filtros limpios al abrir
            ['filtroDescripcionProveedor', 'filtroCodigoProveedor', 'filtroProveedor'].forEach(id => {
                const el = document.getElementById(id);
                if (el) el.value = '';
            });

            tbody.querySelectorAll('.chk-asignacion').forEach(cb => {
                cb.addEventListener('change', () => {
                    cb.closest('tr')?.classList.toggle('fila-asignada', cb.checked);
                    actualizarContadoresPa();
                });
            });

            filtrarTablaProveedor();

            if (typeof bsShow === 'function') {
                bsShow('#modalProveedoresAsignados', { backdrop: true, keyboard: true });
            } else {
                bootstrap.Modal.getOrCreateInstance(document.getElementById('modalProveedoresAsignados')).show();
            }
        })
        .catch(err => {
            console.error(err);
            errorModal(err.message || 'No se pudo abrir proveedores asignados.');
        });
}

async function guardarAsignacionesProveedores() {
    return withBusy("#btnGuardarAsignaciones", async () => {
        try {
            const checks = document.querySelectorAll("#tablaProveedoresAsignados .chk-asignacion");
            const idInsumo = parseInt($("#txtId").val(), 10);
            const idI = Number.isFinite(idInsumo) && idInsumo > 0 ? idInsumo : 0;

            const next = [];
            checks.forEach(cb => {
                if (!cb.checked) return;
                const idProveedor = parseInt(cb.dataset.idproveedor, 10);
                const idListaProveedor = parseInt(cb.dataset.idlistaproveedor, 10);
                if (!Number.isFinite(idProveedor) || !Number.isFinite(idListaProveedor)) return;
                next.push({
                    IdInsumo: idI || undefined,
                    IdProveedor: idProveedor,
                    IdListaProveedor: idListaProveedor
                });
            });

            ProveedoresAsignados = next;
            actualizarBadgeProveedoresAsignados();

            if (typeof bsHide === 'function') await bsHide('#modalProveedoresAsignados');
            else {
                const el = document.getElementById('modalProveedoresAsignados');
                if (el && window.bootstrap?.Modal) bootstrap.Modal.getOrCreateInstance(el).hide();
            }

            if (typeof exitoModal === 'function') {
                exitoModal(next.length
                    ? `${next.length} proveedor(es) vinculados. Guardá el insumo para confirmar.`
                    : 'Sin proveedores vinculados. Guardá el insumo para confirmar.');
            }
        } catch (e) {
            console.error(e);
            errorModal(e.message || 'No se pudieron aplicar las asignaciones.');
        }
    }, { label: "Aplicando..." });
}

function filtrarTablaProveedor() {
    const descripcion = (document.getElementById("filtroDescripcionProveedor")?.value || "").toLowerCase().trim();
    const codigo = (document.getElementById("filtroCodigoProveedor")?.value || "").toLowerCase().trim();
    const proveedor = (document.getElementById("filtroProveedor")?.value || "").toLowerCase().trim();

    document.querySelectorAll("#tablaProveedoresAsignados tbody tr").forEach(row => {
        const colProveedor = (row.children[0]?.textContent || "").toLowerCase();
        const colDescripcion = (row.children[1]?.textContent || "").toLowerCase();
        const colCodigo = (row.children[2]?.textContent || "").toLowerCase();

        const coincide =
            (!descripcion || colDescripcion.includes(descripcion)) &&
            (!codigo || colCodigo.includes(codigo)) &&
            (!proveedor || colProveedor.includes(proveedor));

        row.style.display = coincide ? "" : "none";
    });

    actualizarContadoresPa();
}

/* ============================================================
 * Validaciones y UI Unidades
 * ============================================================ */
function toggleUnidadesNegocio() {
    const lista = document.getElementById("listaUnidades");
    lista.classList.toggle("d-none");
}

// Evitar cierre al hacer clic dentro
document.getElementById("listaUnidades")?.addEventListener("click", function (e) {
    e.stopPropagation();
});

// Cerrar al hacer clic fuera
document.addEventListener("click", function (e) {
    const container = document.getElementById("listaUnidades");
    const button = document.getElementById("btnUnidadesNegocio");
    if (!container || !button) return;
    if (!container.contains(e.target) && !button.contains(e.target)) {
        container.classList.add("d-none");
    }
});

// Lógica "Seleccionar todos" (duplicada a propósito, mantengo lo tuyo)
document.getElementById("checkTodosUnidades")?.addEventListener("change", function () {
    const checkboxes = document.querySelectorAll(".unidad-check");
    checkboxes.forEach(cb => cb.checked = this.checked);
});

function actualizarTextoUnidadesNegocio() {
    const checks = document.querySelectorAll('.unidades-check:checked');
    const label = document.getElementById("btnUnidadesNegocio");

    if (checks.length === 0) {
        label.textContent = "Seleccionar Unidades";
    } else {
        label.textContent = armarResumenChecks(checks);
    }

    unidadesNegocioSeleccionados = Array.from(checks).map(cb => parseInt(cb.value));
}

function armarResumenChecks(checks, maxItems = 3, maxLength = 100) {
    const nombres = Array.from(checks).map(cb => cb.nextElementSibling.textContent.trim());
    let resumen = "";

    if (nombres.length <= maxItems) {
        resumen = nombres.join(", ");
    } else {
        resumen = nombres.join(", ");
        if (resumen.length > maxLength) {
            resumen = resumen.substring(0, maxLength).trim() + "...";
        }
    }

    return resumen;
}

function limpiarModal() {
    const formulario = document.querySelector("#formInsumo");
    if (!formulario) return;

    formulario.querySelectorAll("input, select, textarea").forEach(el => {
        if (el.tagName === "SELECT") el.selectedIndex = 0;
        else if (el.type === "checkbox") el.checked = el.id === "chkActivo";
        else el.value = "";
        el.classList.remove("is-invalid", "is-valid");
    });

    const cboTipo = document.getElementById("cboTipoRendimiento");
    if (cboTipo) cboTipo.value = "0";
    const txtRend = document.getElementById("txtRendimiento");
    if (txtRend) txtRend.value = "1";
    actualizarUiRendimientoInsumo();

    const el = document.getElementById('lblUltimaModif');
    if (el) el.textContent = "";

    // Limpiar Unidades de Negocio
    document.querySelectorAll('.unidades-check').forEach(cb => cb.checked = false);
    unidadesNegocioSeleccionados = [];
    const btnUnidades = document.getElementById("btnUnidadesNegocio");
    if (btnUnidades) {
        btnUnidades.textContent = "Seleccionar Unidades";
        btnUnidades.classList.remove("is-valid", "is-invalid");
    }



    const errorMsg = document.getElementById("errorCampos");
    if (errorMsg) errorMsg.classList.add("d-none");

    ProveedoresAsignados = [];
    actualizarBadgeProveedoresAsignados();
}

function numeroOpcional(sel) {
    const raw = ($(sel).val() || "").toString().trim().replace(",", ".");
    if (!raw) return null;
    const n = Number(raw);
    return Number.isFinite(n) ? n : null;
}

/** 0 Ninguno · 1 Aprovechamiento/merma · 2 Conversion */
function actualizarUiRendimientoInsumo() {
    const cbo = document.getElementById('cboTipoRendimiento');
    const tipo = parseInt(cbo?.value || '0', 10);
    const tipoN = Number.isFinite(tipo) ? tipo : 0;
    const wrap = document.getElementById('wrapRendimientoFactor');
    const lbl = document.getElementById('lblRendimientoFactor');
    const help = document.getElementById('helpRendimientoFactor');
    const txt = document.getElementById('txtRendimiento');
    if (!wrap || !lbl || !help || !txt) return;

    if (tipoN === 0) {
        wrap.classList.add('opacity-50');
        txt.readOnly = true;
        txt.value = '1';
        lbl.textContent = 'Factor';
        help.textContent = 'No hace falta. La receta ya dice cuánto comprar.';
        return;
    }

    wrap.classList.remove('opacity-50');
    txt.readOnly = false;
    if (tipoN === 1) {
        lbl.textContent = 'Cuánto se aprovecha (0 a 1)';
        help.textContent = 'Ej. salmón 0,60: de 1 kg comprado usás 600 g → 40% se pierde (piel, grasa, etc.).';
        const n = parseFloat(String(txt.value || '').replace(',', '.'));
        if (!Number.isFinite(n) || n <= 0 || n > 1) txt.value = '0.70';
        txt.max = '1';
        txt.step = '0.01';
    } else {
        lbl.textContent = 'Cuántas unidades salen de 1 compra';
        help.textContent = 'Ej. alga nori 100: 1 paquete = 100 láminas. Huevo 12: 1 maple = 12 unidades.';
        const n = parseFloat(String(txt.value || '').replace(',', '.'));
        if (!Number.isFinite(n) || n <= 0 || n === 1) txt.value = '100';
        txt.removeAttribute('max');
        txt.step = '1';
    }
}

$(document).on('change', '#cboTipoRendimiento', actualizarUiRendimientoInsumo);

function insSiNo(v) {
    if (v === true || v === 1 || v === "true") return "Sí";
    if (v === false || v === 0 || v === "false") return "No";
    return "";
}

function insIva(v) {
    if (v === null || v === undefined || v === "") return "";
    const n = Number(v);
    if (!Number.isFinite(n)) return "";
    return n.toLocaleString("es-AR", { maximumFractionDigits: 2 }) + "%";
}

function validarCampoIndividual(el) {
    const tag = el.tagName.toLowerCase();
    const id = el.id;
    const valor = el.value ? el.value.trim() : "";
    const feedback = el.nextElementSibling;
    const requeridos = new Set(["txtDescripcion", "txtSku", "UnidadesMedida", "Categorias"]);

    if (el.type === "checkbox" || el.type === "radio") return;
    if (tag === "input" || tag === "select" || tag === "textarea") {
        if (!requeridos.has(id) && id !== "btnUnidadesNegocio") {
            el.classList.remove("is-invalid");
            return;
        }
        if (feedback && feedback.classList.contains("invalid-feedback")) {
            feedback.textContent = "Campo obligatorio";
        }

        if (valor === "" || valor === "Seleccionar") {
            el.classList.remove("is-valid");
            el.classList.add("is-invalid");
        } else {
            el.classList.remove("is-invalid");
            el.classList.add("is-valid");
        }
    }

    if (id === "btnUnidadesNegocio") {
        if (unidadesNegocioSeleccionados.length === 0) {
            el.classList.remove("is-valid");
            el.classList.add("is-invalid");
        } else {
            el.classList.remove("is-invalid");
            el.classList.add("is-valid");
        }
    }

    verificarErroresGenerales();
}

function verificarErroresGenerales() {
    const errorMsg = document.getElementById("errorCampos");
    const hayInvalidos = document.querySelectorAll("#formInsumo .is-invalid").length > 0;
    if (!errorMsg) return;
    if (!hayInvalidos) errorMsg.classList.add("d-none");
}

function validarCampos() {
    let valido = true;

    // inputs/selects que validás en el modal
    const ids = ['#txtDescripcion', '#txtSku', '#UnidadesMedida', '#Categorias'];
    for (const sel of ids) {
        const el = document.querySelector(sel);
        if (!el) continue;
        const empty = _isEmpty(el);
        _setInvalid(el, empty);
        if (empty) valido = false;
    }

    // U. de Negocio (pseudo-select): usamos 3 fuentes para el conteo
    const btnUnidades = document.getElementById('btnUnidadesNegocio');
    if (btnUnidades) {
        // 1) array global si existe
        let count = Array.isArray(window.unidadesNegocioSeleccionados) ? window.unidadesNegocioSeleccionados.length : 0;
        // 2) fallback: checkboxes marcados dentro del dropdown
        if (!count) {
            const lista = document.getElementById('listaUnidades');
            if (lista) count = lista.querySelectorAll('.form-check-input[type="checkbox"]:not(#checkTodosUnidades):checked').length;
        }
        // 3) fallback: atributo data-count si lo usás
        if (!count) count = parseInt(btnUnidades.dataset.count || '0', 10) || 0;

        const inval = count <= 0;
        btnUnidades.classList.toggle('is-invalid', inval);
        btnUnidades.classList.toggle('is-valid', !inval);

        // feedback del contenedor
        const fb = _feedbackFor(btnUnidades);
        if (fb) fb.classList.toggle('d-none', !inval);
        if (inval) valido = false;
    }

    document.getElementById('errorCampos')?.classList.toggle('d-none', valido);
    return valido;
}
// ==============================
//  Filtros Insumos (completo)
// ==============================
const _KEY_UN_FILTRO = 'Insumos_Filtro_UnidadNegocio';
const _KEY_BAR_VISIBLE = 'Insumos_FiltroBar_Visible';

// === helpers
function ensureOpcionTodosUnidad() {
    const sel = document.getElementById('UnidadNegocioFiltro');
    if (!sel) return;
    const hasTodos = Array.from(sel.options).some(o => String(o.value) === '-1');
    if (!hasTodos) {
        const opt = document.createElement('option');
        opt.value = '-1';
        opt.textContent = 'Todos';
        sel.insertBefore(opt, sel.firstChild);
    }
}

function setUnidadNegocioFiltro(value) {
    const sel = document.getElementById('UnidadNegocioFiltro');
    if (!sel) return;
    ensureOpcionTodosUnidad();
    sel.value = String(value);

    // Si usás Select2 en este select:
    if (window.jQuery && jQuery.fn && jQuery.fn.select2) {
        jQuery(sel).val(String(value)).trigger('change.select2');
    }
    try { localStorage.setItem(_KEY_UN_FILTRO, String(value)); } catch { }
}

function getUnidadNegocioFiltro() {
    const sel = document.getElementById('UnidadNegocioFiltro');
    if (!sel) return -1;
    const v = sel.value ?? '-1';
    const n = Number(v);
    return Number.isFinite(n) ? n : -1;
}

// === init persistente del filtro + toggle de barra

function initFiltroUnidadNegocioPersistente() {
    ensureOpcionTodosUnidad();

    // Cargar valor guardado
    let saved = -1;
    try {
        const raw = localStorage.getItem(_KEY_UN_FILTRO);
        if (raw != null && raw !== '') {
            const n = Number(raw);
            if (Number.isFinite(n)) saved = n;
        }
    } catch { }

    setUnidadNegocioFiltro(saved);

    const btn = document.getElementById('btnToggleFiltrosI');
    const bar = document.getElementById('formFiltrosInsumos');
    const icon = document.getElementById('iconFiltrosI');

    if (!btn || !bar || !icon) return;

    // Leer visibilidad previa
    let visible = true;
    try {
        const raw = localStorage.getItem(_KEY_BAR_VISIBLE);
        if (raw !== null) visible = raw === '1';
    } catch { }

    bar.classList.toggle('d-none', !visible);
    icon.classList.toggle('fa-arrow-up', visible);
    icon.classList.toggle('fa-arrow-down', !visible);

    btn.addEventListener('click', () => {
        const oculto = bar.classList.toggle('d-none');   // true si queda oculto
        icon.classList.toggle('fa-arrow-up', !oculto);
        icon.classList.toggle('fa-arrow-down', oculto);
        try { localStorage.setItem(_KEY_BAR_VISIBLE, oculto ? '0' : '1'); } catch { }
    });
}



// Duplica un insumo: abre el modal precargado en modo INSERT (sin Id / SKU único)
async function duplicarInsumo(id) {
    try {
        const resp = await fetch("/Insumos/EditarInfo?id=" + id, {
            method: 'GET',
            headers: {
                'Authorization': 'Bearer ' + token,
                'Content-Type': 'application/json'
            }
        });
        if (!resp.ok) throw new Error("No se pudo cargar el insumo.");

        const origen = await resp.json();
        if (origen?.valor === false) throw new Error(origen.mensaje || "No se pudo cargar el insumo.");
        if (!origen) throw new Error("No se pudo cargar el insumo.");

        const skuOrigen = String(origen.Sku || "").trim();
        const unidades = unwrapJsonList(origen.InsumosUnidadesNegocios || origen.insumosUnidadesNegocios);
        const proveedores = unwrapJsonList(origen.InsumosProveedores || origen.insumosProveedores);

        const copia = {
            ...origen,
            Id: 0,
            Sku: skuOrigen ? `${skuOrigen}-COPIA` : "",
            Descripcion: typeof kyoTextoCopia === 'function'
                ? kyoTextoCopia(origen.Descripcion)
                : `${(origen.Descripcion || "").trim()} (copia)`.trim(),
            IdUsuarioRegistra: null,
            FechaRegistra: null,
            IdUsuarioModifica: null,
            FechaModifica: null,
            UsuarioRegistra: null,
            UsuarioModifica: null,
            InsumosUnidadesNegocios: unidades.map(u => ({
                IdUnidadNegocio: u.IdUnidadNegocio ?? u.idUnidadNegocio
            })),
            InsumosProveedores: proveedores.map(p => ({
                IdProveedor: p.IdProveedor ?? p.idProveedor,
                IdListaProveedor: p.IdListaProveedor ?? p.idListaProveedor
            }))
        };

        await mostrarModal(copia);
        $("#txtId").val("");
        $("#btnGuardar").text("Registrar");
        $("#modalEdicionLabel").text("Duplicar Insumo");
    } catch (e) {
        console.error(e);
        errorModal(e?.message || "Ha ocurrido un error al duplicar el insumo.");
    }
}


// Helper local para volver a traer categorías (ajústalo a tu endpoint real)
async function recargarCategoriasYSeleccionar(idSeleccionar = null) {
    const sel = document.getElementById('Categorias');
    if (!sel) return;

    // guardo por si quiero restaurar
    const prev = sel.value;

    let data;
    try {
        data = await fetchJson('/InsumosCategoria/Lista');
    } catch {
        data = [];
    }
    if (!Array.isArray(data)) data = [];

    // limpiar y agregar placeholder
    sel.innerHTML = '';
    const opt0 = new Option('Seleccionar', '-1', false, false);
    opt0.disabled = true;
    sel.add(opt0);

    // helpers para detectar claves
    const pickKey = (obj, keys) => keys.find(k => Object.prototype.hasOwnProperty.call(obj, k));
    const idKeys = ['id', 'Id', 'ID', 'IdCategoria', 'idCategoria'];
    const textKeys = ['nombre', 'Nombre', 'descripcion', 'Descripcion', 'name', 'Name'];

    // cargar opciones
    data.forEach(x => {
        const idKey = pickKey(x, idKeys);
        const txtKey = pickKey(x, textKeys);
        if (idKey && txtKey) {
            sel.add(new Option(String(x[txtKey]), String(x[idKey])));
        }
    });

    // decidir selección
    let valueToSelect = null;

    if (idSeleccionar != null) {
        valueToSelect = String(idSeleccionar);
    } else {
        // último option real (ignora placeholder)
        if (sel.options.length > 1) {
            valueToSelect = sel.options[sel.options.length - 1].value;
        }
    }

    // si no hay último o no existe en la lista, intento restaurar el valor previo
    if (valueToSelect && [...sel.options].some(o => o.value === valueToSelect)) {
        sel.value = valueToSelect;
    } else if (prev && [...sel.options].some(o => o.value === prev)) {
        sel.value = prev;
    } else {
        sel.value = '-1'; // queda en placeholder si no hay nada más
    }

    // disparar eventos y limpiar validación
    sel.dispatchEvent(new Event('change'));
    try { $('#Categorias').trigger('change.select2'); } catch { }
    sel.classList.remove('is-invalid');
}



// Botón [+] al lado de Categorías
// Carga /UnidadesMedida/Lista y selecciona el último (o por id si se pasa).
async function recargarUnidadesMedidaYSeleccionar(idSeleccionar = null) {
    const sel = document.getElementById('UnidadesMedida');
    if (!sel) return;

    let data;
    try { data = await fetchJson('/UnidadesMedida/Lista'); } catch { data = []; }
    if (!Array.isArray(data)) data = [];

    // Limpiar y placeholder
    sel.innerHTML = '';
    const opt0 = new Option('Seleccionar', '-1', false, false);
    opt0.disabled = true; opt0.selected = true;
    sel.add(opt0);

    // Normalizo claves y armo texto "Nombre (Abreviatura)" si existe
    const norm = (data || []).map(x => {
        const id = x.id ?? x.Id ?? x.ID ?? x.IdUnidadMedida ?? x.idUnidadMedida;
        const nombre = x.nombre ?? x.Nombre ?? x.descripcion ?? x.Descripcion ?? '';
        const abrev = x.abreviatura ?? x.Abreviatura ?? x.sigla ?? x.Sigla ?? '';
        const texto = abrev ? `${nombre} (${abrev})` : String(nombre);
        return { id, texto };
    }).filter(x => x.id != null);

    norm.forEach(x => sel.add(new Option(x.texto, String(x.id))));

    // Decidir selección
    if (idSeleccionar != null) {
        sel.value = String(idSeleccionar);
    } else if (sel.options.length > 1) {
        // último option real (ignora placeholder)
        sel.value = sel.options[sel.options.length - 1].value;
    } else {
        sel.value = '-1';
    }

    sel.dispatchEvent(new Event('change'));
    try { $('#UnidadesMedida').trigger('change.select2'); } catch { }
    sel.classList.remove('is-invalid');
}

let importInsPreview = null;
let importInsEditando = null;
let importInsGuardando = false;
let importInsExcluidas = new Set();

const camposEditIns = [
    { key: 'Descripcion', label: 'Producto', required: true },
    { key: 'Sku', label: 'Código', required: true },
    { key: 'Presentacion', label: 'Presentación' },
    { key: 'Unidad', label: 'Unidad' },
    { key: 'Tipo', label: 'Tipo' },
    { key: 'Rubro', label: 'Rubro' },
    { key: 'Activo', label: 'Activo' },
    { key: 'CodRubro', label: 'Cód. rubro' },
    { key: 'CodProducto', label: 'Cód. producto' },
    { key: 'Orden', label: 'Orden' },
    { key: 'StockDely', label: 'Stock dely' },
    { key: 'StockSalon', label: 'Stock salón' },
    { key: 'IvaPorc', label: 'IVA %' }
];

const importInsEstados = {
    alta: { texto: 'Alta', cls: 'ins-pill ins-pill--alta' },
    actualizacion: { texto: 'Actualización', cls: 'ins-pill ins-pill--act' },
    error: { texto: 'Error', cls: 'ins-pill ins-pill--err' },
    repetido: { texto: 'Repetido', cls: 'ins-pill ins-pill--muted' },
    sincambios: { texto: 'Sin cambios', cls: 'ins-pill ins-pill--muted' }
};

function textoBotonImportIns(n) {
    const cant = Number(n) || 0;
    return 'Importar ' + cant + (cant === 1 ? ' insumo' : ' insumos');
}

function iniciarImportacionInsumos() {
    const modal = document.getElementById('modalImportarInsumos');
    const input = document.getElementById('archivoInsumos');
    if (!modal || !input) return;
    modal.addEventListener('shown.bs.modal', () => {
        input.value = '';
        limpiarVistaImportIns();
    });
    input.addEventListener('change', () => {
        if (input.files && input.files[0]) previsualizarImportacionInsumos(input.files[0]);
    });
    document.getElementById('importInsBuscar')?.addEventListener('input', filtrarVistaImportIns);
    engancharFiltroImport(document.getElementById('importInsEstado'), filtrarVistaImportIns);
    document.getElementById('importInsStats')?.addEventListener('click', (ev) => {
        const stat = ev.target.closest('[data-filtro]');
        if (!stat) return;
        const sel = document.getElementById('importInsEstado');
        if (!sel) return;
        const filtro = stat.dataset.filtro || '';
        const actual = leerFiltroEstado(sel);
        escribirFiltroEstado(sel, filtro === 'todas' || actual === filtro ? '' : filtro);
        filtrarVistaImportIns();
    });
    document.getElementById('tablaImportIns')?.addEventListener('click', (ev) => {
        const editar = ev.target.closest('[data-editar-fila]');
        if (editar) { abrirEdicionFilaIns(editar.dataset.editarFila); return; }
        const revertir = ev.target.closest('[data-revertir-fila]');
        if (revertir && !revertir.disabled) { revertirFilaIns(revertir.dataset.revertirFila); return; }
        const quitar = ev.target.closest('[data-quitar-fila]');
        if (quitar) quitarFilaIns(quitar.dataset.quitarFila);
    });
    document.getElementById('formEditarFilaIns')?.addEventListener('submit', (ev) => {
        ev.preventDefault();
        guardarEdicionFilaIns();
    });
    document.getElementById('modalEditarFilaIns')?.addEventListener('shown.bs.modal', marcarBackdropEdicion);
    document.getElementById('modalEditarFilaIns')?.addEventListener('hidden.bs.modal', (ev) => {
        if (ev.target && ev.target.id !== 'modalEditarFilaIns') return;
        const padre = document.getElementById('modalImportarInsumos');
        if (padre?.classList.contains('show')) document.body.classList.add('modal-open');
        focoImportIns(false);
    });
    modal.addEventListener('hide.bs.modal', (ev) => {
        if (ev.target !== modal) return;
        const hijo = document.getElementById('modalEditarFilaIns');
        if (hijo?.classList.contains('show') && window.bootstrap)
            bootstrap.Modal.getOrCreateInstance(hijo).hide();
    });
}

function limpiarVistaImportIns() {
    importInsPreview = null;
    importInsExcluidas = new Set();
    document.getElementById('bloqueTablaIns')?.classList.add('d-none');
    document.getElementById('importInsFiltros')?.classList.add('d-none');
    document.getElementById('importInsStats')?.classList.add('d-none');
    document.getElementById('importInsAviso')?.classList.add('d-none');
    document.getElementById('importInsRubros')?.classList.add('d-none');
    document.getElementById('importInsError')?.classList.add('d-none');
    document.getElementById('importInsLoader')?.classList.add('d-none');
    const btn = document.getElementById('btnConfirmarImportIns');
    if (btn) {
        btn.disabled = true;
        btn.textContent = 'Importar';
    }
    const buscar = document.getElementById('importInsBuscar');
    if (buscar) buscar.value = '';
    escribirFiltroEstado(document.getElementById('importInsEstado'), '');
    const thead = document.querySelector('#tablaImportIns thead');
    const tbody = document.querySelector('#tablaImportIns tbody');
    if (thead) thead.innerHTML = '';
    if (tbody) tbody.innerHTML = '';
}

function authImportIns() {
    return { Authorization: 'Bearer ' + (window.token || localStorage.getItem('JwtToken') || '') };
}

async function leerJsonImportIns(resp) {
    const text = await resp.text();
    if (!text) throw new Error('El servidor no respondió.');
    try { return JSON.parse(text); }
    catch { throw new Error(resp.status === 401 ? 'Tenés que iniciar sesión.' : 'No se pudo leer la respuesta del servidor.'); }
}

async function descargarMaquetaInsumos() {
    const resp = await fetch('/Insumos/DescargarMaqueta', { headers: authImportIns() });
    if (!resp.ok) {
        errorModal(resp.status === 401 ? 'Tenés que iniciar sesión para descargar la maqueta.' : 'No se pudo descargar la maqueta.');
        return;
    }
    const blob = await resp.blob();
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'maqueta-insumos.xlsx';
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
}

async function previsualizarImportacionInsumos(archivo) {
    limpiarVistaImportIns();
    document.getElementById('importInsLoader')?.classList.remove('d-none');
    const fd = new FormData();
    fd.append('archivo', archivo);
    try {
        const resp = await fetch('/Insumos/PrevisualizarImportacion', { method: 'POST', headers: authImportIns(), body: fd });
        const data = await leerJsonImportIns(resp);
        if (!resp.ok || data.Ok === false) {
            mostrarErrorImportIns(data.Error || data.mensaje || 'No se pudo leer el archivo.');
            return;
        }
        importInsPreview = data;
        pintarVistaImportIns(data);
    } catch (err) {
        console.error(err);
        mostrarErrorImportIns(err.message || 'No se pudo leer el archivo.');
    } finally {
        document.getElementById('importInsLoader')?.classList.add('d-none');
    }
}

function mostrarErrorImportIns(texto) {
    const box = document.getElementById('importInsError');
    if (!box) return;
    box.textContent = texto;
    box.classList.remove('d-none');
}

function escImportIns(valor) {
    return String(valor ?? '').replace(/[&<>"']/g, ch => ({
        '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    }[ch]));
}

function columnasImportIns() {
    return [
        { key: 'Fila', titulo: '#', cls: 'ins-fila' },
        { key: 'Estado', titulo: 'Estado' },
        { key: 'Descripcion', titulo: 'Producto', falta: 'Producto', cls: 'ins-nombre' },
        { key: 'Sku', titulo: 'Código', falta: 'Código' },
        { key: 'Presentacion', titulo: 'Presentación', falta: 'Presentación' },
        { key: 'Unidad', titulo: 'Unidad', falta: 'Unidad' },
        { key: 'Tipo', titulo: 'Tipo', falta: 'Tipo' },
        { key: 'Rubro', titulo: 'Rubro', falta: 'Rubro' },
        { key: 'Activo', titulo: 'Activo', falta: 'Activo' },
        { key: 'CodRubro', titulo: 'Cód. rubro', falta: 'Cód. rubro' },
        { key: 'CodProducto', titulo: 'Cód. producto', falta: 'Cód. producto' },
        { key: 'Orden', titulo: 'Orden', falta: 'Orden' },
        { key: 'StockDely', titulo: 'Stock dely', falta: 'Stock dely' },
        { key: 'StockSalon', titulo: 'Stock salón', falta: 'Stock salón' },
        { key: 'IvaPorc', titulo: 'IVA %', falta: 'IVA' },
        { key: 'NombreSistema', titulo: 'En el sistema' },
        { key: 'Detalle', titulo: 'Detalle', cls: 'ins-detalle' }
    ];
}

function celdaVaciaImportIns(fila, col) {
    const faltantes = fila.Faltantes || [];
    if (!faltantes.length) return false;
    return [col.falta, col.titulo, col.key].some(k => k && faltantes.indexOf(k) >= 0);
}

function listaNombresImportIns(raw) {
    if (!Array.isArray(raw)) return [];
    return raw.map(item => typeof item === 'string' ? item.trim() : '').filter(Boolean);
}

function detalleImportIns(fila) {
    const partes = [];
    if (fila.Errores && fila.Errores.length)
        partes.push('<div class="ins-error-txt">' + fila.Errores.map(escImportIns).join('<br>') + '</div>');
    if (fila.Faltantes && fila.Faltantes.length)
        partes.push('<div class="ins-falta">Vacío: ' + fila.Faltantes.map(escImportIns).join(', ') + '</div>');
    if (fila.Observaciones && fila.Observaciones.length)
        partes.push('<div>' + fila.Observaciones.map(escImportIns).join('<br>') + '</div>');
    return partes.join('') || '';
}

function pintarStatsImportIns(data) {
    const box = document.getElementById('importInsStats');
    if (!box) return;
    const afuera = (data.Errores || 0) + (data.Omitidas || 0);
    const items = [
        { k: 'Altas', v: data.Altas || 0, cls: 'is-alta', filtro: 'alta' },
        { k: 'Actualizaciones', v: data.Actualizaciones || 0, cls: 'is-act', filtro: 'actualizacion' },
        { k: 'Errores / afuera', v: afuera, cls: afuera ? 'is-err' : '', filtro: 'afuera' },
        { k: 'Total', v: data.Total || 0, cls: 'is-total', filtro: 'todas' }
    ];
    box.innerHTML = items.map(it =>
        `<button type="button" class="ins-import-stat ${it.cls}" data-filtro="${it.filtro}">` +
        `<span class="k">${escImportIns(it.k)}</span><span class="v">${it.v}</span></button>`
    ).join('');
    box.classList.remove('d-none');
}

function textosImport(raw) {
    if (!Array.isArray(raw)) return [];
    return raw.map(x => String(x ?? '').trim()).filter(Boolean);
}

function motivoBloqueoImport(fila) {
    const errores = textosImport(fila.Errores || fila.errores).map(t => t.replace(/\.+$/, ''));
    if (errores.length) return errores.join('. ');
    const faltantes = textosImport(fila.Faltantes || fila.faltantes);
    if (faltantes.length) return 'Falta: ' + faltantes.join(', ');
    const obs = textosImport(fila.Observaciones || fila.observaciones).map(t => t.replace(/\.+$/, ''));
    if (obs.length) return obs.join('. ');
    return '';
}

function textoBloqueoImport(filas, nombreDe) {
    const bloquean = (filas || []).filter(f => f && (f.Bloquea || f.bloquea));
    if (!bloquean.length) return '';
    const max = 12;
    const lineas = bloquean.slice(0, max).map(f => {
        const nro = f.Fila ?? f.fila ?? '?';
        const nombre = String(nombreDe(f) || '').trim();
        const motivo = motivoBloqueoImport(f);
        const quien = nombre ? ('Fila ' + nro + ' — ' + nombre) : ('Fila ' + nro);
        return motivo ? (quien + ': ' + motivo) : quien;
    });
    const resto = bloquean.length - lineas.length;
    let texto = bloquean.length === 1
        ? ('No se puede confirmar. ' + lineas[0])
        : ('No se puede confirmar.\n' + lineas.join('\n'));
    if (resto > 0) texto += '\ny ' + resto + (resto === 1 ? ' fila más' : ' filas más');
    if (!/[.!?]$/.test(texto)) texto += '.';
    return texto;
}

function pintarAvisoImportIns(data) {
    const aviso = document.getElementById('importInsAviso');
    if (!aviso) return;
    const detalle = textoBloqueoImport(data && data.Filas, f => f.Descripcion || f.Sku || '');
    const texto = detalle || (data && !data.PuedeConfirmar && data.Confirmacion ? data.Confirmacion : '');
    if (!texto) {
        aviso.textContent = '';
        aviso.classList.add('d-none');
        return;
    }
    aviso.textContent = texto;
    aviso.classList.remove('d-none');
}

function pintarCatalogosImportIns(data) {
    const box = document.getElementById('importInsRubros');
    if (!box) return;
    const rubros = listaNombresImportIns(data.RubrosFaltantes || data.rubrosFaltantes);
    const unidades = listaNombresImportIns(data.UnidadesFaltantes || data.unidadesFaltantes);
    const tipos = listaNombresImportIns(data.TiposFaltantes || data.tiposFaltantes);
    if (!rubros.length && !unidades.length && !tipos.length) {
        box.innerHTML = '';
        box.classList.add('d-none');
        return;
    }
    const partes = [];
    if (rubros.length) partes.push(rubros.length === 1 ? '1 rubro sin catálogo' : (rubros.length + ' rubros sin catálogo'));
    if (unidades.length) partes.push(unidades.length === 1 ? '1 unidad sin catálogo' : (unidades.length + ' unidades sin catálogo'));
    if (tipos.length) partes.push(tipos.length === 1 ? '1 tipo sin catálogo' : (tipos.length + ' tipos sin catálogo'));
    box.innerHTML = '<span>' + escImportIns(partes.join(' · ')) + '</span>';
    box.classList.remove('d-none');
}

function pintarVistaImportIns(data) {
    const btn = document.getElementById('btnConfirmarImportIns');
    const cols = columnasImportIns();
    const thead = document.querySelector('#tablaImportIns thead');
    const tbody = document.querySelector('#tablaImportIns tbody');
    thead.innerHTML = '<tr><th class="ins-col-edit"><span class="visually-hidden">Acciones</span></th>' + cols.map(c => `<th${c.cls ? ` class="${c.cls}"` : ''}>${escImportIns(c.titulo)}</th>`).join('') + '</tr>';
    tbody.innerHTML = (data.Filas || []).map(fila => {
        const est = importInsEstados[fila.Estado] || { texto: fila.Estado, cls: 'ins-pill ins-pill--muted' };
        const tds = cols.map(c => {
            if (c.key === 'Estado')
                return `<td><span class="${est.cls}">${escImportIns(est.texto)}</span></td>`;
            if (c.key === 'Detalle')
                return `<td class="ins-detalle">${detalleImportIns(fila)}</td>`;
            if (c.key === 'Rubro' && fila.RubroInexistente)
                return `<td class="ins-falta">${escImportIns(fila.Rubro)}<div>No existe</div></td>`;
            if (c.key === 'Unidad' && fila.UnidadInexistente)
                return `<td class="ins-falta">${escImportIns(fila.Unidad)}<div>No existe</div></td>`;
            if (c.key === 'Tipo' && fila.TipoInexistente)
                return `<td class="ins-falta">${escImportIns(fila.Tipo)}<div>No existe</div></td>`;
            const valor = fila[c.key];
            const vacio = valor === null || valor === undefined || String(valor).trim() === '';
            const cls = [c.cls, vacio ? 'ins-vacio' : '', celdaVaciaImportIns(fila, c) ? 'ins-falta' : ''].filter(Boolean).join(' ');
            return `<td${cls ? ` class="${cls}"` : ''}>${vacio ? '—' : escImportIns(valor)}</td>`;
        }).join('');
        const nro = Number(fila.Fila) || 0;
        const revertir = fila.Editada
            ? `<button type="button" class="btn btn-sm rp-act rp-act-view" title="Volver al Excel" data-revertir-fila="${nro}"><i class="fa fa-undo"></i></button>`
            : `<button type="button" class="btn btn-sm rp-act rp-act-view" title="Sin cambios para revertir" data-revertir-fila="${nro}" disabled><i class="fa fa-undo"></i></button>`;
        return `<tr data-estado="${escImportIns(fila.Estado)}" data-faltantes="${(fila.Faltantes || []).length}">` +
            `<td class="ins-col-edit"><div class="rp-row-actions">` +
            `<button type="button" class="btn btn-sm rp-act rp-act-edit" title="Editar" data-editar-fila="${nro}"><i class="fa fa-pencil-square-o"></i></button>` +
            revertir +
            `<button type="button" class="btn btn-sm rp-act rp-act-del" title="Quitar de la importación" data-quitar-fila="${nro}"><i class="fa fa-trash-o"></i></button>` +
            `</div></td>${tds}</tr>`;
    }).join('');

    pintarStatsImportIns(data);
    pintarAvisoImportIns(data);
    pintarCatalogosImportIns(data);
    document.getElementById('bloqueTablaIns')?.classList.remove('d-none');
    document.getElementById('importInsFiltros')?.classList.remove('d-none');
    if (btn) {
        const nImport = (data.Altas || 0) + (data.Actualizaciones || 0);
        btn.disabled = !data.PuedeConfirmar;
        btn.textContent = data.PuedeConfirmar ? textoBotonImportIns(nImport) : 'Importación bloqueada';
    }
    filtrarVistaImportIns();
}

function engancharFiltroImport(sel, filtrar) {
    if (!sel || sel.dataset.impFiltro === '1') return;
    sel.dataset.impFiltro = '1';
    let todas = Array.prototype.find.call(sel.options, o => o.value === 'todas');
    if (!todas) {
        todas = Array.prototype.find.call(sel.options, o => o.value === '');
        if (!todas) {
            todas = document.createElement('option');
            todas.textContent = 'Todas las filas';
            sel.insertBefore(todas, sel.firstChild);
        }
        todas.value = 'todas';
    }
    if (!sel.value) sel.value = 'todas';
    const $ = window.jQuery;
    if ($) {
        $(sel).find('option').each(function () { $(this).removeData('data'); });
        if ($(sel).data('select2')) $(sel).val(sel.value).trigger('change.select2');
        $(sel).off('.impFiltro').on('change.impFiltro select2:select.impFiltro select2:clear.impFiltro', filtrar);
    }
    sel.addEventListener('change', filtrar);
}

function leerFiltroEstado(sel) {
    const v = (sel && sel.value ? sel.value : '').trim().toLowerCase();
    return !v || v === 'todas' ? '' : v;
}

function escribirFiltroEstado(sel, valor) {
    if (!sel) return;
    const v = !valor || valor === 'todas' ? 'todas' : valor;
    const $ = window.jQuery;
    if ($ && $(sel).data('select2')) $(sel).val(v).trigger('change.select2');
    else sel.value = v;
}

function filaPasaFiltroImport(tr, q, estado) {
    const okTexto = !q || (tr.textContent || '').toLowerCase().indexOf(q) >= 0;
    const rowEstado = (tr.getAttribute('data-estado') || '').trim().toLowerCase();
    let okEstado = !estado || rowEstado === estado;
    if (estado === 'faltantes') okEstado = Number(tr.getAttribute('data-faltantes') || 0) > 0;
    if (estado === 'afuera')
        okEstado = rowEstado === 'error' || rowEstado === 'noencontrado' || rowEstado === 'repetido' || rowEstado === 'sincambios';
    return okTexto && okEstado;
}

function filtrarVistaImportIns() {
    const q = (document.getElementById('importInsBuscar')?.value || '').trim().toLowerCase();
    const estado = leerFiltroEstado(document.getElementById('importInsEstado'));
    document.querySelectorAll('#tablaImportIns tbody tr').forEach(tr => {
        tr.classList.toggle('d-none', !filaPasaFiltroImport(tr, q, estado));
    });
    document.querySelectorAll('#importInsStats [data-filtro]').forEach(el => {
        const filtro = el.dataset.filtro || '';
        const activo = filtro === 'todas' ? !estado : filtro === estado;
        el.classList.toggle('is-on', !!estado && activo);
    });
}

function modalCatalogosInsumos(rubros, unidades, tipos) {
    const el = document.getElementById('modalInsumosCatalogos');
    if (!el || !window.bootstrap) return Promise.resolve(false);
    const sub = document.getElementById('modalInsumosCatalogosSub');
    const list = document.getElementById('modalInsumosCatalogosList');
    const chips = []
        .concat((rubros || []).map(n => '<span class="ins-chip"><i class="fa fa-tag"></i>' + escImportIns(n) + '</span>'))
        .concat((unidades || []).map(n => '<span class="ins-chip"><i class="fa fa-balance-scale"></i>' + escImportIns(n) + '</span>'))
        .concat((tipos || []).map(n => '<span class="ins-chip"><i class="fa fa-bookmark"></i>' + escImportIns(n) + '</span>'));
    if (sub) {
        const n = (rubros || []).length + (unidades || []).length + (tipos || []).length;
        sub.textContent = n === 1 ? '1 dato del Excel no existe en el sistema' : (n + ' datos del Excel no existen en el sistema');
    }
    if (list) list.innerHTML = chips.join('');
    const modal = bootstrap.Modal.getOrCreateInstance(el);
    return new Promise(resolve => {
        let done = false;
        const finish = (val) => {
            if (done) return;
            done = true;
            modal.hide();
            resolve(val);
        };
        document.getElementById('btnInsumosCatalogosCrear')?.addEventListener('click', () => finish(true), { once: true });
        document.getElementById('btnInsumosCatalogosCancelar')?.addEventListener('click', () => finish(false), { once: true });
        el.addEventListener('hidden.bs.modal', () => finish(false), { once: true });
        modal.show();
    });
}

function marcarBackdropEdicion() {
    const backs = document.querySelectorAll('.modal-backdrop');
    backs[backs.length - 1]?.classList.add('imp-edit-backdrop');
}

function focoImportIns(pausar) {
    const padre = document.getElementById('modalImportarInsumos');
    const inst = padre && window.bootstrap ? bootstrap.Modal.getOrCreateInstance(padre) : null;
    const trap = inst && inst._focustrap;
    if (!trap) return;
    if (pausar) trap.deactivate();
    else if (padre.classList.contains('show')) trap.activate();
}

function filaEdicionIns(fila) {
    const o = { Fila: Number(fila && fila.Fila) || 0, Editada: true };
    camposEditIns.forEach(c => {
        const v = fila ? fila[c.key] : '';
        o[c.key] = v == null ? '' : String(v);
    });
    return o;
}

function jsonEdicionesIns(extra) {
    const filas = (importInsPreview?.Filas || [])
        .filter(f => f && f.Editada && !importInsExcluidas.has(Number(f.Fila)) && Number(f.Fila) !== Number(extra?.Fila))
        .map(filaEdicionIns);
    if (extra && !importInsExcluidas.has(Number(extra.Fila))) filas.push(filaEdicionIns(extra));
    return filas.length ? JSON.stringify(filas) : '';
}

function formDataImportIns(archivo, extra, crearCatalogos) {
    const fd = new FormData();
    const ediciones = jsonEdicionesIns(extra);
    if (ediciones) fd.append('filas', ediciones);
    if (importInsExcluidas.size) fd.append('excluir', JSON.stringify([...importInsExcluidas]));
    if (crearCatalogos) fd.append('crearCatalogosFaltantes', 'true');
    fd.append('archivo', archivo);
    return fd;
}

function leerCamposEditIns() {
    const valores = {};
    document.querySelectorAll('#formEditarFilaIns [data-campo]').forEach(input => {
        const key = input.getAttribute('data-campo');
        if (key) valores[key] = (input.value || '').trim();
    });
    return valores;
}

function aplicarCamposEditIns(fila, valores) {
    camposEditIns.forEach(c => {
        if (Object.prototype.hasOwnProperty.call(valores, c.key)) fila[c.key] = valores[c.key];
    });
    fila.Editada = true;
}

function conservarTextosEditadosIns(data, antes, editada) {
    const filas = data && data.Filas;
    if (!Array.isArray(filas)) return;
    const fila = filas.find(f => Number(f.Fila) === Number(editada.Fila));
    if (!fila) return;
    camposEditIns.forEach(c => {
        const nuevo = editada[c.key] ?? '';
        const viejo = antes[c.key] ?? '';
        const servidor = fila[c.key] ?? '';
        if (String(nuevo) !== String(viejo) && String(servidor) === String(viejo))
            fila[c.key] = editada[c.key];
    });
    fila.Editada = true;
}

function mostrarErrorEditIns(texto) {
    const box = document.getElementById('importInsEditError');
    if (!box) return;
    box.textContent = texto || 'No se pudo actualizar la fila.';
    box.classList.remove('d-none');
}

function abrirEdicionFilaIns(nro) {
    const fila = (importInsPreview?.Filas || []).find(f => Number(f.Fila) === Number(nro));
    const form = document.getElementById('formEditarFilaIns');
    const modal = document.getElementById('modalEditarFilaIns');
    if (!fila || !form || !modal || !window.bootstrap) return;
    importInsEditando = fila.Fila;
    const titulo = document.getElementById('modalEditarFilaInsLabel');
    if (titulo) titulo.textContent = 'Editar fila ' + fila.Fila;
    form.innerHTML = camposEditIns.map(c =>
        `<label><span${c.required ? ' class="ins-edit-req"' : ''}>${escImportIns(c.label)}</span>` +
        `<input class="form-control form-control-sm" data-campo="${c.key}" value="${escImportIns(fila[c.key] ?? '')}" autocomplete="off" /></label>`
    ).join('');
    document.getElementById('importInsEditError')?.classList.add('d-none');
    focoImportIns(true);
    bootstrap.Modal.getOrCreateInstance(modal).show();
}

function repintarImportIns(data) {
    const wrap = document.getElementById('bloqueTablaIns');
    const top = wrap ? wrap.scrollTop : 0;
    const left = wrap ? wrap.scrollLeft : 0;
    importInsPreview = data;
    pintarVistaImportIns(data);
    filtrarVistaImportIns();
    if (wrap) {
        wrap.scrollTop = top;
        wrap.scrollLeft = left;
    }
}

async function guardarEdicionFilaIns() {
    if (importInsGuardando) return;
    const original = (importInsPreview?.Filas || []).find(f => Number(f.Fila) === Number(importInsEditando));
    if (!original) return;
    const archivo = document.getElementById('archivoInsumos')?.files?.[0];
    if (!archivo) {
        mostrarErrorEditIns('Volvé a elegir el archivo.');
        return;
    }
    const antes = {};
    camposEditIns.forEach(c => { antes[c.key] = original[c.key]; });
    const editadaAntes = !!original.Editada;
    const valores = leerCamposEditIns();
    const editada = Object.assign({}, original, valores, { Editada: true });
    aplicarCamposEditIns(original, valores);
    repintarImportIns(importInsPreview);
    importInsGuardando = true;
    const revertir = () => {
        if (!importInsPreview || !importInsPreview.Filas || importInsPreview.Filas.indexOf(original) < 0) return;
        camposEditIns.forEach(c => { original[c.key] = antes[c.key]; });
        original.Editada = editadaAntes;
        repintarImportIns(importInsPreview);
    };
    try {
        await withBusy('#btnGuardarFilaIns', async () => {
            const fd = formDataImportIns(archivo, editada, false);
            const resp = await fetch('/Insumos/RevalidarImportacion', { method: 'POST', headers: authImportIns(), body: fd });
            const data = await leerJsonImportIns(resp);
            if (!resp.ok || data.Ok === false) {
                revertir();
                mostrarErrorEditIns(data.Error || data.mensaje || 'No se pudo actualizar la fila.');
                return;
            }
            conservarTextosEditadosIns(data, antes, editada);
            repintarImportIns(data);
            const modal = document.getElementById('modalEditarFilaIns');
            if (modal && window.bootstrap) {
                try { bootstrap.Modal.getOrCreateInstance(modal).hide(); } catch (e) { /* la fila ya quedó actualizada */ }
            }
        });
    } catch (err) {
        console.error(err);
        revertir();
        mostrarErrorEditIns(err.message || 'No se pudo actualizar la fila.');
    } finally {
        importInsGuardando = false;
    }
}

async function revalidarImportIns() {
    if (importInsGuardando) return false;
    const archivo = document.getElementById('archivoInsumos')?.files?.[0];
    if (!archivo) {
        mostrarErrorImportIns('Volvé a elegir el archivo.');
        return false;
    }
    importInsGuardando = true;
    document.getElementById('importInsLoader')?.classList.remove('d-none');
    try {
        const fd = formDataImportIns(archivo, null, false);
        const resp = await fetch('/Insumos/RevalidarImportacion', { method: 'POST', headers: authImportIns(), body: fd });
        const data = await leerJsonImportIns(resp);
        if (!resp.ok || data.Ok === false) {
            mostrarErrorImportIns(data.Error || data.mensaje || 'No se pudo actualizar la vista previa.');
            return false;
        }
        repintarImportIns(data);
        return true;
    } catch (err) {
        console.error(err);
        mostrarErrorImportIns(err.message || 'No se pudo actualizar la vista previa.');
        return false;
    } finally {
        importInsGuardando = false;
        document.getElementById('importInsLoader')?.classList.add('d-none');
    }
}

async function quitarFilaIns(nro) {
    const n = Number(nro);
    if (!n || importInsGuardando) return;
    importInsExcluidas.add(n);
    const ok = await revalidarImportIns();
    if (!ok) importInsExcluidas.delete(n);
}

async function revertirFilaIns(nro) {
    const fila = (importInsPreview?.Filas || []).find(f => Number(f.Fila) === Number(nro));
    if (!fila || !fila.Editada || importInsGuardando) return;
    const previa = fila.Editada;
    fila.Editada = false;
    const ok = await revalidarImportIns();
    if (!ok) fila.Editada = previa;
}

async function confirmarImportacionInsumos(crearCatalogos) {
    if (importInsGuardando) return;
    if (!importInsPreview || !importInsPreview.PuedeConfirmar) return;
    const archivo = document.getElementById('archivoInsumos')?.files?.[0];
    if (!archivo) {
        mostrarErrorImportIns('Volvé a elegir el archivo.');
        return;
    }
    const rubros = listaNombresImportIns(importInsPreview.RubrosFaltantes || importInsPreview.rubrosFaltantes);
    const unidades = listaNombresImportIns(importInsPreview.UnidadesFaltantes || importInsPreview.unidadesFaltantes);
    const tipos = listaNombresImportIns(importInsPreview.TiposFaltantes || importInsPreview.tiposFaltantes);
    if (!crearCatalogos && (rubros.length || unidades.length || tipos.length)) {
        const ok = await modalCatalogosInsumos(rubros, unidades, tipos);
        if (!ok) return;
        return confirmarImportacionInsumos(true);
    }
    if (!crearCatalogos) {
        const nImport = (importInsPreview.Altas || 0) + (importInsPreview.Actualizaciones || 0);
        const aceptar = await confirmarModal(importInsPreview.Confirmacion, {
            title: 'Importar insumos',
            okText: textoBotonImportIns(nImport),
            cancelText: 'Cancelar'
        });
        if (!aceptar) return;
    }

    const resultado = await withBusy('#btnConfirmarImportIns', async () => {
        const fd = formDataImportIns(archivo, null, !!crearCatalogos);
        const resp = await fetch('/Insumos/ImportarExcel', { method: 'POST', headers: authImportIns(), body: fd });
        const data = await leerJsonImportIns(resp);
        const tipo = (data.tipo || data.Tipo || '').toString();
        const faltanR = listaNombresImportIns(data.rubrosFaltantes || data.RubrosFaltantes);
        const faltanU = listaNombresImportIns(data.unidadesFaltantes || data.UnidadesFaltantes);
        const faltanT = listaNombresImportIns(data.tiposFaltantes || data.TiposFaltantes);
        if (!crearCatalogos && tipo === 'catalogosFaltantes' && (faltanR.length || faltanU.length || faltanT.length))
            return { pedir: true, rubros: faltanR, unidades: faltanU, tipos: faltanT };
        if (!resp.ok || data.valor === false) {
            errorModal(data.mensaje || data.Error || 'No se pudo importar.');
            return;
        }
        const modal = document.getElementById('modalImportarInsumos');
        if (modal && window.bootstrap) bootstrap.Modal.getOrCreateInstance(modal).hide();
        else $('#modalImportarInsumos').modal('hide');
        exitoModal(data.mensaje || 'Insumos importados.');
        if (typeof aplicarFiltrosInsumos === 'function') aplicarFiltrosInsumos();
    });
    if (resultado && resultado.pedir) {
        const ok = await modalCatalogosInsumos(resultado.rubros, resultado.unidades, resultado.tipos);
        if (!ok) return;
        return confirmarImportacionInsumos(true);
    }
}


