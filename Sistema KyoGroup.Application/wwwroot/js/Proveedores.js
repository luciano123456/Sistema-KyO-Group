let gridProveedores;

const provColumnConfig = [
    { index: 2, filterType: 'text' },
    { index: 3, filterType: 'text' },
    { index: 4, filterType: 'text' },
    { index: 5, filterType: 'text' },
    { index: 6, filterType: 'text' },
    { index: 7, filterType: 'text' },
    { index: 8, filterType: 'text' },
    { index: 9, filterType: 'text' },
    { index: 10, filterType: 'text' },
    { index: 11, filterType: 'text' }
];

function provTexto(id) {
    return ($(`#${id}`).val() || '').trim();
}

function provNumero(id) {
    const raw = provTexto(id).replace(',', '.');
    if (!raw) return null;
    const n = Number(raw);
    return Number.isFinite(n) ? n : null;
}

function fmtPorc(valor, tipo) {
    if (tipo && tipo !== 'display') return valor ?? '';
    if (valor === null || valor === undefined || valor === '') return '';
    const n = Number(valor);
    if (!Number.isFinite(n)) return '';
    return n.toLocaleString('es-AR', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' %';
}

$(document).ready(() => {
    initProveedoresGrid();
    iniciarImportacionProveedores();
    provCargarCatalogos();

    document.getElementById('modalProveedor')?.addEventListener('shown.bs.modal', () => {
        ['provRubro', 'provSubrubro', 'provFormaPago'].forEach(id => {
            const sel = document.getElementById(id);
            if (!sel || !window.jQuery || !$(sel).data('select2')) return;
            const val = sel.value;
            $(sel).select2('destroy');
            if (window.KyoSelect2?.init) KyoSelect2.init(sel, { allowClear: true, placeholder: 'Seleccionar' });
            if (window.KyoSelect2?.setValue) KyoSelect2.setValue(sel, val);
        });
    });

    document.querySelectorAll("#modalProveedor input").forEach(el => {
        el.setAttribute("autocomplete", "off");
        el.addEventListener("input", () => provValidarCampo(el));
        el.addEventListener("change", () => provValidarCampo(el));
        el.addEventListener("blur", () => provValidarCampo(el));
    });
});

async function listaProveedores() {
    if (gridProveedores) {
        kyoGridReload(gridProveedores);
    } else {
        await initProveedoresGrid();
    }
}

function nuevoProveedor() {
    window.location.href = '/Proveedores/Gestion?id=0';
}

async function mostrarProveedor(modelo) {
 
    provLimpiarModal();
    setInfoAuditoria(modelo);

    $("#provId").val(modelo.Id);
    $("#provNombre").val(modelo.Nombre);
    $("#provApodo").val(modelo.Apodo);
    $("#provUbicacion").val(modelo.Ubicacion);
    $("#provTelefono").val(modelo.Telefono);
    $("#provCbu").val(modelo.Cbu);
    $("#provCuit").val(modelo.Cuit);
    $("#provFantasia").val(modelo.Fantasia || '');
    $("#provPlazoDias").val(modelo.PlazoDias ?? '');
    $("#provCondicionPago").val(modelo.CondicionPago || '');
    $("#provPercIibb").val(modelo.PercepcionIibb ?? '');
    $("#provPercIva").val(modelo.PercepcionIva ?? '');
    $("#provOtrosImp").val(modelo.OtrosImpuestos ?? '');
    $("#provRetIibb").val(modelo.RetencionIibb ?? '');
    $("#provRetGan").val(modelo.RetencionGanancias ?? '');
    $("#provRetIva").val(modelo.RetencionIva ?? '');
    await provCargarCatalogos({
        provRubro: modelo.IdRubro,
        provSubrubro: modelo.IdSubrubro,
        provFormaPago: modelo.IdFormaPago
    });

    $('#modalProveedor').modal('show');
    $("#btnGuardarProv").text("Guardar");
    $("#modalProveedorLabel").text("Editar Proveedor");
}

function guardarProveedor() {
    if (!provValidarFormulario()) return;

    return withBusy("#btnGuardarProv", () => {
        const id = $("#provId").val();
        const payload = {
            Id: id !== "" ? Number(id) : 0,
            Nombre: provTexto("provNombre"),
            Apodo: provTexto("provApodo"),
            Ubicacion: provTexto("provUbicacion"),
            Telefono: provTexto("provTelefono"),
            Cbu: provTexto("provCbu"),
            Cuit: provTexto("provCuit"),
            Fantasia: provTexto("provFantasia"),
            IdRubro: provIdCatalogo("provRubro"),
            IdSubrubro: provIdCatalogo("provSubrubro"),
            IdFormaPago: provIdCatalogo("provFormaPago"),
            PlazoDias: provNumero("provPlazoDias"),
            CondicionPago: provTexto("provCondicionPago"),
            PercepcionIibb: provNumero("provPercIibb"),
            PercepcionIva: provNumero("provPercIva"),
            OtrosImpuestos: provNumero("provOtrosImp"),
            RetencionIibb: provNumero("provRetIibb"),
            RetencionGanancias: provNumero("provRetGan"),
            RetencionIva: provNumero("provRetIva")
        };

        const url = payload.Id === 0 ? "/Proveedores/Insertar" : "/Proveedores/Actualizar";
        const method = payload.Id === 0 ? "POST" : "PUT";

        return fetch(url, {
            method,
            headers: {
                'Authorization': 'Bearer ' + token,
                'Content-Type': 'application/json;charset=utf-8'
            },
            body: JSON.stringify(payload)
        })
            .then(r => { if (!r.ok) throw new Error(r.statusText); return r.json(); })
            .then(data => {
                const r = interpretarRespuestaApi(data);
                if (r.valor) {
                    $('#modalProveedor').modal('hide');
                    exitoModal(payload.Id === 0 ? "Proveedor registrado correctamente" : "Proveedor modificado correctamente");
                    listaProveedores();
                } else if (r.tipo === 'duplicado') {
                    mostrarErrorDuplicado(r.mensaje, r.idReferencia, `/Proveedores/Gestion?id=${r.idReferencia}`);
                } else {
                    errorModal(r.mensaje || "No se pudo completar la operación");
                }
            })
            .catch(err => {
                console.error(err);
                errorModal("Ha ocurrido un error");
            });
    });
}

async function eliminarProveedor(id) {
    return eliminarConCascada({
        url: '/Proveedores/Eliminar',
        id,
        confirmMsg: '¿Desea eliminar este proveedor?',
        headers: () => ({
            'Authorization': 'Bearer ' + token,
            'Content-Type': 'application/json'
        }),
        onSuccess: async (j) => {
            exitoModal(j.mensaje || 'Proveedor eliminado correctamente');
            listaProveedores();
        }
    });
}

/* ===================== DataTable ===================== */
async function initProveedoresGrid() {
    if (window.ensureKyoExportLibs) await window.ensureKyoExportLibs();
    if (gridProveedores) return;

    $('#grd_Proveedores thead tr').clone(true).addClass('filters').appendTo('#grd_Proveedores thead');

    gridProveedores = $('#grd_Proveedores').DataTable({
        serverSide: true,
        processing: true,
        ajax: kyoServerGridAjax('/Proveedores/ListaPaginada'),
        language: window.kyoDtLanguageEs,
        scrollX: true,
        scrollCollapse: false,
        autoWidth: false,
        responsive: false,
        order: [[2, 'asc']],
        columns: [
            columnaGridAcciones({ editar: 'provEditar', duplicar: 'provDuplicar', historial: 'verHistorialProveedor', eliminar: 'eliminarProveedor' }, 'Proveedores'),
            columnaGridId(),
            { data: 'Nombre' },
            { data: 'Fantasia' },
            { data: 'Rubro' },
            { data: 'Subrubro' },
            { data: 'Cuit' },
            { data: 'FormaPago' },
            { data: 'PlazoDias' },
            { data: 'CondicionPago' },
            { data: 'Ubicacion' },
            { data: 'Telefono' },
            { data: 'PercepcionIibb', render: fmtPorc },
            { data: 'PercepcionIva', render: fmtPorc },
            { data: 'OtrosImpuestos', render: fmtPorc },
            { data: 'RetencionIibb', render: fmtPorc },
            { data: 'RetencionGanancias', render: fmtPorc },
            { data: 'RetencionIva', render: fmtPorc },
            { data: 'Apodo' },
            { data: 'Cbu' }
        ],
        dom: 'Bfrtip',
        buttons: [
            {
                extend: 'excelHtml5',
                text: 'Exportar Excel',
                filename: 'Reporte Proveedores',
                title: '',
                exportOptions: { columns: [2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19] },
                className: 'btn-exportar-excel',
            },
            {
                extend: 'pdfHtml5',
                text: 'Exportar PDF',
                filename: 'Reporte Proveedores',
                title: '',
                exportOptions: { columns: [2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19] },
                orientation: 'landscape',
                className: 'btn-exportar-pdf',
            },
            {
                extend: 'print',
                text: 'Imprimir',
                title: '',
                exportOptions: { columns: [2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19] },
                className: 'btn-exportar-print'
            },
            'pageLength'
        ],
        orderCellsTop: true,
        fixedHeader: false,
        drawCallback: function () {
            const json = this.api().ajax.json();
            if (json) provActualizarKpi(json.recordsTotal);
        },

        initComplete: async function () {
            const api = this.api();

            await kyoBindColumnFilters(api, {
                columns: provColumnConfig,
                skipIndexes: [0, 1]
            });

            provConfigurarOpcionesColumnas();

            setTimeout(() => gridProveedores.columns.adjust(), 10);
        }
    });
}

async function provConfigDataTable() {
    await initProveedoresGrid();
}

function provEditar(id) {
    window.location.href = '/Proveedores/Gestion?id=' + id;
}
function provDuplicar(id) {
    window.location.href = '/Proveedores/Gestion?duplicar=' + id;
}

/* ===================== Columnas ===================== */
function provConfigurarOpcionesColumnas() {
    initGridColumnConfig({
        gridSelector: '#grd_Proveedores',
        menuSelector: '#configColumnasMenu',
        storageKey: 'Proveedores_Columnas_v3',
    });
}

/* ===================== Validaciones y helpers ===================== */
function provLimpiarModal() {
    const form = document.querySelector("#modalProveedor");
    if (!form) return;
    form.querySelectorAll("input").forEach(el => {
        el.value = "";
        el.classList.remove("is-invalid", "is-valid");
    });
    const errorMsg = document.getElementById("provErrorCampos");
    if (errorMsg) errorMsg.classList.add("d-none");
    const el = document.getElementById('lblUltimaModif');
    if (el) el.textContent = "";
}

function provValidarCampo(el) {
    const id = el.id;
    const valor = el.value ? el.value.trim() : "";
    const feedback = el.nextElementSibling;

    if (id !== "provNombre") return; // solo nombre obligatorio

    if (feedback && feedback.classList.contains("invalid-feedback")) {
        feedback.textContent = "Campo obligatorio";
    }

    if (valor === "") {
        el.classList.remove("is-valid");
        el.classList.add("is-invalid");
    } else {
        el.classList.remove("is-invalid");
        el.classList.add("is-valid");
    }
    const errorMsg = document.getElementById("provErrorCampos");
    if (errorMsg && !document.querySelector("#modalProveedor .is-invalid")) errorMsg.classList.add("d-none");
}

function provValidarFormulario() {
    const nombre = document.getElementById("provNombre");
    let ok = true;

    if (!nombre || !nombre.value.trim()) {
        nombre.classList.add("is-invalid");
        nombre.classList.remove("is-valid");
        ok = false;
    } else {
        nombre.classList.remove("is-invalid");
        nombre.classList.add("is-valid");
    }

    document.getElementById("provErrorCampos").classList.toggle("d-none", ok);
    return ok;
}

function provActualizarKpi(cant) {
    const total = typeof cant === 'number' ? cant : (Array.isArray(cant) ? cant.length : 0);
    const el = document.getElementById('kpiCantProveedores');
    if (el) el.textContent = total;
}

/* ===================== Importación Excel ===================== */
let importProvPreview = null;
let importProvEditando = null;
let importProvGuardando = false;
let importProvExcluidas = new Set();
let importProvCatalogos = null;

const importProvEstados = {
    alta: { texto: 'Alta', cls: 'prov-pill prov-pill--alta' },
    actualizacion: { texto: 'Actualización', cls: 'prov-pill prov-pill--act' },
    error: { texto: 'Error', cls: 'prov-pill prov-pill--err' },
    noencontrado: { texto: 'No encontrado', cls: 'prov-pill prov-pill--miss' },
    repetido: { texto: 'Repetido', cls: 'prov-pill prov-pill--muted' },
    sincambios: { texto: 'Sin cambios', cls: 'prov-pill prov-pill--muted' }
};

function provIdCatalogo(id) {
    const raw = provTexto(id);
    const n = Number(raw);
    return raw && Number.isFinite(n) && n > 0 ? n : null;
}

async function provCargarCatalogo(selectId, url, idSeleccionar) {
    const sel = document.getElementById(selectId);
    if (!sel) return;
    let data = [];
    try {
        const resp = await fetch(url, { headers: authImportProv() });
        if (resp.ok) data = await resp.json();
    } catch { data = []; }
    const actual = idSeleccionar != null && idSeleccionar !== '' ? String(idSeleccionar) : (sel.value || '');
    sel.innerHTML = '<option value="">Seleccionar</option>';
    (data || []).forEach(x => sel.appendChild(new Option(x.Nombre || x.nombre, x.Id || x.id)));
    if (window.jQuery && $(sel).data('select2')) $(sel).select2('destroy');
    if (window.KyoSelect2?.init) KyoSelect2.init(sel, { allowClear: true, placeholder: 'Seleccionar' });
    if (window.KyoSelect2?.setValue) KyoSelect2.setValue(sel, actual || '');
    else sel.value = actual || '';
}

function provCargarCatalogos(ids) {
    const sel = ids || {};
    return Promise.all([
        provCargarCatalogo('provRubro', '/ProveedoresRubros/Lista', sel.provRubro),
        provCargarCatalogo('provSubrubro', '/ProveedoresSubrubros/Lista', sel.provSubrubro),
        provCargarCatalogo('provFormaPago', '/ProveedoresFormasPago/Lista', sel.provFormaPago)
    ]);
}

function textoBotonImportProv(n) {
    const cant = Number(n) || 0;
    return 'Importar ' + cant + (cant === 1 ? ' proveedor' : ' proveedores');
}

function iniciarImportacionProveedores() {
    const modal = document.getElementById('modalImportarProveedores');
    const input = document.getElementById('archivoProveedores');
    if (!modal || !input) return;
    modal.addEventListener('shown.bs.modal', () => {
        input.value = '';
        limpiarVistaImportProv();
    });
    input.addEventListener('change', () => {
        if (input.files && input.files[0]) previsualizarImportacionProveedores(input.files[0]);
    });
    document.getElementById('importProvBuscar')?.addEventListener('input', filtrarVistaImportProv);
    engancharFiltroImport(document.getElementById('importProvEstado'), filtrarVistaImportProv);
    document.getElementById('importProvStats')?.addEventListener('click', (ev) => {
        const stat = ev.target.closest('[data-filtro]');
        if (!stat) return;
        const sel = document.getElementById('importProvEstado');
        if (!sel) return;
        const filtro = stat.dataset.filtro || '';
        const actual = leerFiltroEstado(sel);
        escribirFiltroEstado(sel, filtro === 'todas' || actual === filtro ? '' : filtro);
        filtrarVistaImportProv();
    });
    document.getElementById('tablaImportProv')?.addEventListener('click', (ev) => {
        const editar = ev.target.closest('[data-editar-fila]');
        if (editar) { abrirEdicionFilaProv(editar.dataset.editarFila); return; }
        const revertir = ev.target.closest('[data-revertir-fila]');
        if (revertir && !revertir.disabled) { revertirFilaProv(revertir.dataset.revertirFila); return; }
        const quitar = ev.target.closest('[data-quitar-fila]');
        if (quitar) quitarFilaProv(quitar.dataset.quitarFila);
    });
    document.getElementById('formEditarFilaProv')?.addEventListener('submit', (ev) => {
        ev.preventDefault();
        guardarEdicionFilaProv();
    });
    document.getElementById('modalEditarFilaProv')?.addEventListener('shown.bs.modal', () => {
        const backs = document.querySelectorAll('.modal-backdrop');
        backs[backs.length - 1]?.classList.add('imp-edit-backdrop');
    });
    document.getElementById('modalEditarFilaProv')?.addEventListener('hidden.bs.modal', (ev) => {
        if (ev.target && ev.target.id !== 'modalEditarFilaProv') return;
        destruirSelectsEditProv();
        const padre = document.getElementById('modalImportarProveedores');
        if (padre?.classList.contains('show')) document.body.classList.add('modal-open');
        focoImportProv(false);
    });
    modal.addEventListener('hide.bs.modal', (ev) => {
        if (ev.target !== modal) return;
        const hijo = document.getElementById('modalEditarFilaProv');
        if (hijo?.classList.contains('show') && window.bootstrap)
            bootstrap.Modal.getOrCreateInstance(hijo).hide();
    });
}

function limpiarVistaImportProv() {
    importProvPreview = null;
    importProvExcluidas = new Set();
    importProvCatalogos = null;
    document.getElementById('bloqueTablaProv')?.classList.add('d-none');
    document.getElementById('importProvFiltros')?.classList.add('d-none');
    document.getElementById('importProvStats')?.classList.add('d-none');
    document.getElementById('importProvAviso')?.classList.add('d-none');
    document.getElementById('importProvRubros')?.classList.add('d-none');
    document.getElementById('importProvError')?.classList.add('d-none');
    document.getElementById('importProvLoader')?.classList.add('d-none');
    const btn = document.getElementById('btnConfirmarImportProv');
    if (btn) {
        btn.disabled = true;
        btn.textContent = 'Importar';
    }
    const buscar = document.getElementById('importProvBuscar');
    if (buscar) buscar.value = '';
    escribirFiltroEstado(document.getElementById('importProvEstado'), '');
    const thead = document.querySelector('#tablaImportProv thead');
    const tbody = document.querySelector('#tablaImportProv tbody');
    if (thead) thead.innerHTML = '';
    if (tbody) tbody.innerHTML = '';
}

function authImportProv() {
    return { Authorization: 'Bearer ' + (window.token || localStorage.getItem('JwtToken') || '') };
}

async function leerJsonImportProv(resp) {
    const text = await resp.text();
    if (!text) throw new Error('El servidor no respondió.');
    try { return JSON.parse(text); }
    catch { throw new Error(resp.status === 401 ? 'Tenés que iniciar sesión.' : 'No se pudo leer la respuesta del servidor.'); }
}

async function descargarMaquetaProveedores() {
    const resp = await fetch('/Proveedores/DescargarMaqueta', { headers: authImportProv() });
    if (!resp.ok) {
        errorModal(resp.status === 401 ? 'Tenés que iniciar sesión para descargar la maqueta.' : 'No se pudo descargar la maqueta.');
        return;
    }
    const blob = await resp.blob();
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'maqueta-proveedores.xlsx';
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
}

async function previsualizarImportacionProveedores(archivo) {
    limpiarVistaImportProv();
    document.getElementById('importProvLoader')?.classList.remove('d-none');
    const fd = new FormData();
    fd.append('archivo', archivo);
    try {
        const resp = await fetch('/Proveedores/PrevisualizarImportacion', { method: 'POST', headers: authImportProv(), body: fd });
        const data = await leerJsonImportProv(resp);
        if (!resp.ok || data.Ok === false) {
            mostrarErrorImportProv(data.Error || data.mensaje || 'No se pudo leer el archivo.');
            return;
        }
        importProvPreview = data;
        pintarVistaImportProv(data);
    } catch (err) {
        console.error(err);
        mostrarErrorImportProv(err.message || 'No se pudo leer el archivo.');
    } finally {
        document.getElementById('importProvLoader')?.classList.add('d-none');
    }
}

function mostrarErrorImportProv(texto) {
    const box = document.getElementById('importProvError');
    if (!box) return;
    box.textContent = texto;
    box.classList.remove('d-none');
}

function escImportProv(valor) {
    return String(valor ?? '').replace(/[&<>"']/g, ch => ({
        '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    }[ch]));
}

function columnasImportProv(data) {
    const tiene = clave => (data.Columnas || []).indexOf(clave) >= 0;
    const cols = [
        { key: 'Fila', titulo: '#', cls: 'prov-fila' },
        { key: 'Estado', titulo: 'Estado' }
    ];
    if (data.Modo === 'parametros') {
        cols.push(
            { key: 'Nombre', titulo: 'Proveedor (archivo)', falta: 'Proveedor', cls: 'prov-nombre' },
            { key: 'Cuit', titulo: 'CUIT', falta: 'CUIT' },
            { key: 'NombreSistema', titulo: 'En el sistema' },
            { key: 'PercepcionIibb', titulo: 'Perc. IIBB', falta: 'Percepción IIBB' },
            { key: 'PercepcionIva', titulo: 'Perc. IVA', falta: 'Percepción IVA' },
            { key: 'OtrosImpuestos', titulo: 'Otros imp.', falta: 'Otros impuestos' },
            { key: 'RetencionIibb', titulo: 'Ret. IIBB', falta: 'Retención IIBB' },
            { key: 'RetencionGanancias', titulo: 'Ret. ganancias', falta: 'Retención ganancias' },
            { key: 'RetencionIva', titulo: 'Ret. IVA', falta: 'Retención IVA' }
        );
    } else {
        cols.push({ key: 'Nombre', titulo: 'Proveedor', falta: 'Proveedor', cls: 'prov-nombre' });
        if (tiene('Fantasia')) cols.push({ key: 'Fantasia', titulo: 'Fantasía', falta: 'Fantasía' });
        if (tiene('Rubro')) cols.push({ key: 'Rubro', titulo: 'Rubro', falta: 'Rubro', inexistente: 'RubroInexistente' });
        if (tiene('Subrubro')) cols.push({ key: 'Subrubro', titulo: 'Subrubro', falta: 'Subrubro', inexistente: 'SubrubroInexistente' });
        if (tiene('Cuit')) cols.push({ key: 'Cuit', titulo: 'CUIT', falta: 'CUIT' });
        if (tiene('FormaPago')) cols.push({ key: 'FormaPago', titulo: 'Forma de pago', falta: 'Forma de pago', inexistente: 'FormaPagoInexistente' });
        if (tiene('PlazoDias')) cols.push({ key: 'PlazoDias', titulo: 'Plazo días', falta: 'Plazo días' });
        if (tiene('CondicionPago')) cols.push({ key: 'CondicionPago', titulo: 'Condición', falta: 'Condición de pago' });
        if (tiene('Ubicacion')) cols.push({ key: 'Ubicacion', titulo: 'Ubicación', falta: 'Ubicación' });
        if (tiene('Telefono')) cols.push({ key: 'Telefono', titulo: 'Teléfono', falta: 'Teléfono' });
        if (tiene('Apodo')) cols.push({ key: 'Apodo', titulo: 'Apodo', falta: 'Apodo' });
        if (tiene('Cbu')) cols.push({ key: 'Cbu', titulo: 'CBU', falta: 'CBU' });
        if (data.IncluyeImpuestos) {
            cols.push(
                { key: 'PercepcionIibb', titulo: 'Perc. IIBB', falta: 'Percepción IIBB' },
                { key: 'PercepcionIva', titulo: 'Perc. IVA', falta: 'Percepción IVA' },
                { key: 'OtrosImpuestos', titulo: 'Otros imp.', falta: 'Otros impuestos' },
                { key: 'RetencionIibb', titulo: 'Ret. IIBB', falta: 'Retención IIBB' },
                { key: 'RetencionGanancias', titulo: 'Ret. ganancias', falta: 'Retención ganancias' },
                { key: 'RetencionIva', titulo: 'Ret. IVA', falta: 'Retención IVA' }
            );
        }
        cols.push({ key: 'NombreSistema', titulo: 'En el sistema' });
    }
    cols.push({ key: 'Detalle', titulo: 'Detalle', cls: 'prov-detalle' });
    return cols;
}

function celdaVaciaImportProv(fila, col) {
    const faltantes = fila.Faltantes || [];
    if (!faltantes.length) return false;
    return [col.falta, col.titulo, col.key].some(k => k && faltantes.indexOf(k) >= 0);
}

function nombresListaImportProv(raw) {
    if (!Array.isArray(raw)) return [];
    return raw.map(item => {
        if (typeof item === 'string') return item.trim();
        if (!item) return '';
        return String(item.Nombre || item.nombre || '').trim();
    }).filter(Boolean);
}

function catalogosFaltantesImportProv(data) {
    const src = data || {};
    return {
        rubros: nombresListaImportProv(src.RubrosFaltantes || src.rubrosFaltantes),
        subrubros: nombresListaImportProv(src.SubrubrosFaltantes || src.subrubrosFaltantes),
        formas: nombresListaImportProv(src.FormasPagoFaltantes || src.formasPagoFaltantes)
    };
}

function hayCatalogosImportProv(data) {
    const c = catalogosFaltantesImportProv(data);
    return c.rubros.length + c.subrubros.length + c.formas.length > 0;
}

function detalleImportProv(fila) {
    const partes = [];
    if (fila.Errores && fila.Errores.length)
        partes.push('<div class="prov-error-txt">' + fila.Errores.map(escImportProv).join('<br>') + '</div>');
    if (fila.Faltantes && fila.Faltantes.length)
        partes.push('<div class="prov-falta">Vacío: ' + fila.Faltantes.map(escImportProv).join(', ') + '</div>');
    if (fila.Observaciones && fila.Observaciones.length)
        partes.push('<div>' + fila.Observaciones.map(escImportProv).join('<br>') + '</div>');
    return partes.join('') || '';
}

function pintarStatsImportProv(data) {
    const box = document.getElementById('importProvStats');
    if (!box) return;
    const afuera = (data.Errores || 0) + (data.Omitidas || 0);
    const items = [
        { k: 'Altas', v: data.Altas || 0, cls: 'is-alta', filtro: 'alta' },
        { k: 'Actualizaciones', v: data.Actualizaciones || 0, cls: 'is-act', filtro: 'actualizacion' },
        { k: 'Errores / afuera', v: afuera, cls: afuera ? 'is-err' : '', filtro: 'afuera' },
        { k: 'Total', v: data.Total || 0, cls: 'is-total', filtro: 'todas' }
    ];
    box.innerHTML = items.map(it =>
        `<button type="button" class="prov-import-stat ${it.cls}" data-filtro="${it.filtro}">` +
        `<span class="k">${escImportProv(it.k)}</span><span class="v">${it.v}</span></button>`
    ).join('');
    box.classList.remove('d-none');
}

function textosImportProv(raw) {
    if (!Array.isArray(raw)) return [];
    return raw.map(x => String(x ?? '').trim()).filter(Boolean);
}

function motivoBloqueoImportProv(fila) {
    const errores = textosImportProv(fila.Errores || fila.errores).map(t => t.replace(/\.+$/, ''));
    if (errores.length) return errores.join('. ');
    const faltantes = textosImportProv(fila.Faltantes || fila.faltantes);
    if (faltantes.length) return 'Falta: ' + faltantes.join(', ');
    const obs = textosImportProv(fila.Observaciones || fila.observaciones).map(t => t.replace(/\.+$/, ''));
    if (obs.length) return obs.join('. ');
    return '';
}

function textoBloqueoImportProv(filas, nombreDe) {
    const bloquean = (filas || []).filter(f => f && (f.Bloquea || f.bloquea));
    if (!bloquean.length) return '';
    const max = 12;
    const lineas = bloquean.slice(0, max).map(f => {
        const nro = f.Fila ?? f.fila ?? '?';
        const nombre = String(nombreDe(f) || '').trim();
        const motivo = motivoBloqueoImportProv(f);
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

function pintarAvisoImportProv(data) {
    const aviso = document.getElementById('importProvAviso');
    if (!aviso) return;
    const detalle = textoBloqueoImportProv(data && data.Filas, f => f.Nombre || f.Fantasia || f.NombreArchivo || f.Cuit || '');
    const texto = detalle || (data && !data.PuedeConfirmar && data.Confirmacion ? data.Confirmacion : '');
    if (!texto) {
        aviso.textContent = '';
        aviso.classList.add('d-none');
        return;
    }
    aviso.textContent = texto;
    aviso.classList.remove('d-none');
}

function pintarRubrosImportProv(data) {
    const box = document.getElementById('importProvRubros');
    if (!box) return;
    const c = catalogosFaltantesImportProv(data);
    const partes = [];
    if (c.rubros.length) partes.push(c.rubros.length === 1 ? '1 rubro sin catálogo' : (c.rubros.length + ' rubros sin catálogo'));
    if (c.subrubros.length) partes.push(c.subrubros.length === 1 ? '1 subrubro sin catálogo' : (c.subrubros.length + ' subrubros sin catálogo'));
    if (c.formas.length) partes.push(c.formas.length === 1 ? '1 forma de pago sin catálogo' : (c.formas.length + ' formas de pago sin catálogo'));
    if (!partes.length) {
        box.innerHTML = '';
        box.classList.add('d-none');
        return;
    }
    box.innerHTML = `<span>${escImportProv(partes.join(' · '))}</span>` +
        '<button type="button" class="btn btn-sm btn-outline-primary" id="btnRubrosImportProv">Crear faltantes</button>';
    box.classList.remove('d-none');
    document.getElementById('btnRubrosImportProv')?.addEventListener('click', () => {
        window.completarRubrosProveedoresImport();
    });
}

function pintarVistaImportProv(data) {
    const btn = document.getElementById('btnConfirmarImportProv');
    const cols = columnasImportProv(data);
    const thead = document.querySelector('#tablaImportProv thead');
    const tbody = document.querySelector('#tablaImportProv tbody');
    thead.innerHTML = '<tr><th class="prov-col-edit"><span class="visually-hidden">Acciones</span></th>' + cols.map(c => `<th${c.cls ? ` class="${c.cls}"` : ''}>${escImportProv(c.titulo)}</th>`).join('') + '</tr>';
    tbody.innerHTML = (data.Filas || []).map(fila => {
        const est = importProvEstados[fila.Estado] || { texto: fila.Estado, cls: 'prov-pill prov-pill--muted' };
        const tds = cols.map(c => {
            if (c.key === 'Estado')
                return `<td><span class="${est.cls}">${escImportProv(est.texto)}</span></td>`;
            if (c.key === 'Detalle')
                return `<td class="prov-detalle">${detalleImportProv(fila)}</td>`;
            if (c.inexistente && fila[c.inexistente]) {
                const nombre = fila[c.key] ? escImportProv(fila[c.key]) : '—';
                return `<td class="prov-falta" title="No está en el catálogo">${nombre}<div>No existe</div></td>`;
            }
            const valor = fila[c.key];
            const vacio = valor === null || valor === undefined || String(valor).trim() === '';
            const cls = [c.cls, vacio ? 'prov-vacio' : '', celdaVaciaImportProv(fila, c) ? 'prov-falta' : ''].filter(Boolean).join(' ');
            return `<td${cls ? ` class="${cls}"` : ''}>${vacio ? '—' : escImportProv(valor)}</td>`;
        }).join('');
        const nro = Number(fila.Fila) || 0;
        const revertir = fila.Editada
            ? `<button type="button" class="btn btn-sm rp-act rp-act-view" title="Volver al Excel" data-revertir-fila="${nro}"><i class="fa fa-undo"></i></button>`
            : `<button type="button" class="btn btn-sm rp-act rp-act-view" title="Sin cambios para revertir" data-revertir-fila="${nro}" disabled><i class="fa fa-undo"></i></button>`;
        return `<tr data-estado="${escImportProv(fila.Estado)}" data-faltantes="${(fila.Faltantes || []).length}">` +
            `<td class="prov-col-edit"><div class="rp-row-actions">` +
            `<button type="button" class="btn btn-sm rp-act rp-act-edit" title="Editar" data-editar-fila="${nro}"><i class="fa fa-pencil-square-o"></i></button>` +
            revertir +
            `<button type="button" class="btn btn-sm rp-act rp-act-del" title="Quitar de la importación" data-quitar-fila="${nro}"><i class="fa fa-trash-o"></i></button>` +
            `</div></td>${tds}</tr>`;
    }).join('');

    pintarStatsImportProv(data);
    pintarAvisoImportProv(data);
    pintarRubrosImportProv(data);
    document.getElementById('bloqueTablaProv')?.classList.remove('d-none');
    document.getElementById('importProvFiltros')?.classList.remove('d-none');
    if (btn) {
        const nImport = (data.Altas || 0) + (data.Actualizaciones || 0);
        const hayCatalogos = hayCatalogosImportProv(data);
        btn.disabled = !data.PuedeConfirmar;
        btn.textContent = !data.PuedeConfirmar
            ? 'Importación bloqueada'
            : (hayCatalogos && nImport === 0 ? 'Crear catálogos e importar' : textoBotonImportProv(nImport));
    }
    filtrarVistaImportProv();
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

function filtrarVistaImportProv() {
    const q = (document.getElementById('importProvBuscar')?.value || '').trim().toLowerCase();
    const estado = leerFiltroEstado(document.getElementById('importProvEstado'));
    document.querySelectorAll('#tablaImportProv tbody tr').forEach(tr => {
        tr.classList.toggle('d-none', !filaPasaFiltroImport(tr, q, estado));
    });
    document.querySelectorAll('#importProvStats [data-filtro]').forEach(el => {
        const filtro = el.dataset.filtro || '';
        const activo = filtro === 'todas' ? !estado : filtro === estado;
        el.classList.toggle('is-on', !!estado && activo);
    });
}

function chipsCatalogoProv(prefijo, nombres) {
    return (nombres || []).map(n =>
        '<span class="vt-rubro-chip"><i class="fa fa-tag"></i>' + escImportProv(prefijo + ': ' + n) + '</span>'
    ).join('');
}

function provModalRubrosFaltantes(catalogos) {
    return new Promise((resolve) => {
        const el = document.getElementById('modalRubrosFaltantes');
        const c = catalogos && !Array.isArray(catalogos) ? catalogos : { rubros: catalogos || [] };
        const chips = chipsCatalogoProv('Rubro', c.rubros)
            + chipsCatalogoProv('Subrubro', c.subrubros)
            + chipsCatalogoProv('Forma de pago', c.formas);
        const n = (c.rubros || []).length + (c.subrubros || []).length + (c.formas || []).length;
        if (!el || typeof bootstrap === 'undefined') {
            const texto = n === 1
                ? 'Hay un dato del Excel que no existe. ¿Crearlo e importar?'
                : ('Hay ' + n + ' datos del Excel que no existen. ¿Crearlos e importar?');
            if (typeof confirmarModal === 'function') {
                confirmarModal(texto, { title: 'Catálogos sin alta', okText: 'Crear e importar', cancelText: 'Cancelar' }).then(resolve);
                return;
            }
            resolve(false);
            return;
        }
        const list = document.getElementById('modalRubrosFaltantesList');
        const sub = document.getElementById('modalRubrosFaltantesSub');
        if (sub) {
            sub.textContent = n === 1
                ? '1 dato del Excel no existe en el sistema'
                : (n + ' datos del Excel no existen en el sistema');
        }
        if (list) list.innerHTML = chips;
        const modal = bootstrap.Modal.getOrCreateInstance(el);
        let done = false;
        const finish = (val) => {
            if (done) return;
            done = true;
            modal.hide();
            resolve(val);
        };
        const btnOk = document.getElementById('btnRubrosCrearImportar');
        const btnCancel = document.getElementById('btnRubrosCancelar');
        const onOk = () => finish(true);
        const onCancel = () => finish(false);
        const onHidden = () => finish(false);
        btnOk?.addEventListener('click', onOk, { once: true });
        btnCancel?.addEventListener('click', onCancel, { once: true });
        el.addEventListener('hidden.bs.modal', onHidden, { once: true });
        modal.show();
    });
}

window.completarRubrosProveedoresImport = function () {
    return confirmarImportacionProveedores(false);
};

function camposEditProv() {
    const data = importProvPreview;
    if (!data) return [];
    const impuestos = [
        { key: 'PercepcionIibb', label: 'Percepción IIBB' },
        { key: 'PercepcionIva', label: 'Percepción IVA' },
        { key: 'OtrosImpuestos', label: 'Otros impuestos' },
        { key: 'RetencionIibb', label: 'Retención IIBB' },
        { key: 'RetencionGanancias', label: 'Retención ganancias' },
        { key: 'RetencionIva', label: 'Retención IVA' }
    ];
    if (data.Modo === 'parametros') {
        return [{ key: 'Nombre', label: 'Nombre' }, { key: 'Cuit', label: 'CUIT' }].concat(impuestos);
    }
    const campos = [
        { key: 'Nombre', label: 'Nombre', required: true },
        { key: 'Fantasia', label: 'Fantasía' },
        { key: 'Rubro', label: 'Rubro', catalogo: 'Rubro' },
        { key: 'Subrubro', label: 'Subrubro', catalogo: 'Subrubro' },
        { key: 'Cuit', label: 'CUIT' },
        { key: 'FormaPago', label: 'Forma de pago', catalogo: 'FormaPago' },
        { key: 'PlazoDias', label: 'Plazo días' },
        { key: 'CondicionPago', label: 'Condición de pago' },
        { key: 'Ubicacion', label: 'Ubicación' },
        { key: 'Telefono', label: 'Teléfono' },
        { key: 'Apodo', label: 'Apodo' },
        { key: 'Cbu', label: 'CBU' }
    ];
    if (data.IncluyeImpuestos) campos.push.apply(campos, impuestos);
    return campos;
}

function filaEdicionProv(fila) {
    const o = { Fila: Number(fila && fila.Fila) || 0, Editada: true };
    camposEditProv().forEach(c => {
        const v = fila ? fila[c.key] : '';
        o[c.key] = v == null ? '' : String(v);
    });
    return o;
}

function jsonEdicionesProv(extra) {
    const filas = (importProvPreview?.Filas || [])
        .filter(f => f && f.Editada && !importProvExcluidas.has(Number(f.Fila)) && Number(f.Fila) !== Number(extra?.Fila))
        .map(filaEdicionProv);
    if (extra && !importProvExcluidas.has(Number(extra.Fila))) filas.push(filaEdicionProv(extra));
    return filas.length ? JSON.stringify(filas) : '';
}

function formDataImportProv(archivo, extra, crearCatalogos) {
    const fd = new FormData();
    const ediciones = jsonEdicionesProv(extra);
    if (ediciones) fd.append('filas', ediciones);
    if (importProvExcluidas.size) fd.append('excluir', JSON.stringify([...importProvExcluidas]));
    if (crearCatalogos) fd.append('crearCatalogosFaltantes', 'true');
    fd.append('archivo', archivo);
    return fd;
}

function leerCamposEditProv() {
    const valores = {};
    document.querySelectorAll('#formEditarFilaProv [data-campo]').forEach(input => {
        const key = input.getAttribute('data-campo');
        if (key) valores[key] = (input.value || '').trim();
    });
    return valores;
}

function aplicarCamposEditProv(fila, valores) {
    camposEditProv().forEach(c => {
        if (Object.prototype.hasOwnProperty.call(valores, c.key)) fila[c.key] = valores[c.key];
    });
    fila.Editada = true;
}

function conservarTextosEditadosProv(data, antes, editada) {
    const filas = data && data.Filas;
    if (!Array.isArray(filas)) return;
    const fila = filas.find(f => Number(f.Fila) === Number(editada.Fila));
    if (!fila) return;
    camposEditProv().forEach(c => {
        const nuevo = editada[c.key] ?? '';
        const viejo = antes[c.key] ?? '';
        const servidor = fila[c.key] ?? '';
        if (String(nuevo) !== String(viejo) && String(servidor) === String(viejo))
            fila[c.key] = editada[c.key];
    });
    fila.Editada = true;
}

function normCatProv(valor) {
    return String(valor || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').trim().toUpperCase();
}

function opcionesCatalogoProv(items, actual) {
    const normActual = normCatProv(actual);
    let matched = false;
    const opts = ['<option value=""></option>'];
    (items || []).forEach(x => {
        const nombre = x.Nombre || x.nombre || '';
        const sel = !matched && normActual && normCatProv(nombre) === normActual;
        if (sel) matched = true;
        opts.push(`<option value="${escImportProv(nombre)}"${sel ? ' selected' : ''}>${escImportProv(nombre)}</option>`);
    });
    if (normActual && !matched)
        opts.push(`<option value="${escImportProv(actual)}" selected>${escImportProv(actual)}</option>`);
    return opts.join('');
}

async function asegurarCatalogosImportProv() {
    if (importProvCatalogos) return importProvCatalogos;
    const leer = async (url) => {
        try {
            const resp = await fetch(url, { headers: authImportProv() });
            if (!resp.ok) return [];
            const data = await resp.json();
            return Array.isArray(data) ? data : [];
        } catch { return []; }
    };
    const [rubros, sub, formas] = await Promise.all([
        leer('/ProveedoresRubros/Lista'),
        leer('/ProveedoresSubrubros/Lista'),
        leer('/ProveedoresFormasPago/Lista')
    ]);
    importProvCatalogos = { Rubro: rubros, Subrubro: sub, FormaPago: formas };
    return importProvCatalogos;
}

function destruirSelectsEditProv() {
    document.querySelectorAll('#formEditarFilaProv select').forEach(sel => {
        if (window.jQuery && $(sel).data('select2')) $(sel).select2('destroy');
    });
}

function focoImportProv(pausar) {
    const padre = document.getElementById('modalImportarProveedores');
    const inst = padre && window.bootstrap ? bootstrap.Modal.getOrCreateInstance(padre) : null;
    const trap = inst && inst._focustrap;
    if (!trap) return;
    if (pausar) trap.deactivate();
    else if (padre.classList.contains('show')) trap.activate();
}

function mostrarErrorEditProv(texto) {
    const box = document.getElementById('importProvEditError');
    if (!box) return;
    box.textContent = texto || 'No se pudo actualizar la fila.';
    box.classList.remove('d-none');
}

async function abrirEdicionFilaProv(nro) {
    const fila = (importProvPreview?.Filas || []).find(f => Number(f.Fila) === Number(nro));
    const form = document.getElementById('formEditarFilaProv');
    const modal = document.getElementById('modalEditarFilaProv');
    if (!fila || !form || !modal || !window.bootstrap) return;
    importProvEditando = fila.Fila;
    const titulo = document.getElementById('modalEditarFilaProvLabel');
    if (titulo) titulo.textContent = 'Editar fila ' + fila.Fila;
    const catalogos = await asegurarCatalogosImportProv();
    destruirSelectsEditProv();
    form.innerHTML = camposEditProv().map(c => {
        const etiqueta = `<span${c.required ? ' class="prov-edit-req"' : ''}>${escImportProv(c.label)}</span>`;
        if (c.catalogo) {
            return `<label>${etiqueta}<select class="form-select form-select-sm" data-campo="${c.key}" data-s2-allow-clear>${opcionesCatalogoProv(catalogos[c.catalogo], fila[c.key])}</select></label>`;
        }
        return `<label>${etiqueta}<input class="form-control form-control-sm" data-campo="${c.key}" value="${escImportProv(fila[c.key] ?? '')}" autocomplete="off" /></label>`;
    }).join('');
    form.querySelectorAll('select').forEach(sel => {
        if (window.KyoSelect2?.init) KyoSelect2.init(sel, { allowClear: true, placeholder: 'Seleccionar' });
    });
    document.getElementById('importProvEditError')?.classList.add('d-none');
    focoImportProv(true);
    bootstrap.Modal.getOrCreateInstance(modal).show();
}

function repintarImportProv(data) {
    const wrap = document.getElementById('bloqueTablaProv');
    const top = wrap ? wrap.scrollTop : 0;
    const left = wrap ? wrap.scrollLeft : 0;
    importProvPreview = data;
    pintarVistaImportProv(data);
    filtrarVistaImportProv();
    if (wrap) {
        wrap.scrollTop = top;
        wrap.scrollLeft = left;
    }
}

async function guardarEdicionFilaProv() {
    if (importProvGuardando) return;
    const original = (importProvPreview?.Filas || []).find(f => Number(f.Fila) === Number(importProvEditando));
    if (!original) return;
    const archivo = document.getElementById('archivoProveedores')?.files?.[0];
    if (!archivo) {
        mostrarErrorEditProv('Volvé a elegir el archivo.');
        return;
    }
    const antes = {};
    const campos = camposEditProv();
    campos.forEach(c => { antes[c.key] = original[c.key]; });
    const editadaAntes = !!original.Editada;
    const valores = leerCamposEditProv();
    const editada = Object.assign({}, original, valores, { Editada: true });
    aplicarCamposEditProv(original, valores);
    repintarImportProv(importProvPreview);
    importProvGuardando = true;
    const revertir = () => {
        if (!importProvPreview || !importProvPreview.Filas || importProvPreview.Filas.indexOf(original) < 0) return;
        campos.forEach(c => { original[c.key] = antes[c.key]; });
        original.Editada = editadaAntes;
        repintarImportProv(importProvPreview);
    };
    try {
        await withBusy('#btnGuardarFilaProv', async () => {
            const fd = formDataImportProv(archivo, editada, false);
            const resp = await fetch('/Proveedores/RevalidarImportacion', { method: 'POST', headers: authImportProv(), body: fd });
            const data = await leerJsonImportProv(resp);
            if (!resp.ok || data.Ok === false) {
                revertir();
                mostrarErrorEditProv(data.Error || data.mensaje || 'No se pudo actualizar la fila.');
                return;
            }
            conservarTextosEditadosProv(data, antes, editada);
            repintarImportProv(data);
            const modal = document.getElementById('modalEditarFilaProv');
            if (modal && window.bootstrap) {
                try { bootstrap.Modal.getOrCreateInstance(modal).hide(); } catch (e) { /* la fila ya quedó actualizada */ }
            }
        });
    } catch (err) {
        console.error(err);
        revertir();
        mostrarErrorEditProv(err.message || 'No se pudo actualizar la fila.');
    } finally {
        importProvGuardando = false;
    }
}

async function revalidarImportProv() {
    if (importProvGuardando) return false;
    const archivo = document.getElementById('archivoProveedores')?.files?.[0];
    if (!archivo) {
        mostrarErrorImportProv('Volvé a elegir el archivo.');
        return false;
    }
    importProvGuardando = true;
    document.getElementById('importProvLoader')?.classList.remove('d-none');
    try {
        const fd = formDataImportProv(archivo, null, false);
        const resp = await fetch('/Proveedores/RevalidarImportacion', { method: 'POST', headers: authImportProv(), body: fd });
        const data = await leerJsonImportProv(resp);
        if (!resp.ok || data.Ok === false) {
            mostrarErrorImportProv(data.Error || data.mensaje || 'No se pudo actualizar la vista previa.');
            return false;
        }
        repintarImportProv(data);
        return true;
    } catch (err) {
        console.error(err);
        mostrarErrorImportProv(err.message || 'No se pudo actualizar la vista previa.');
        return false;
    } finally {
        importProvGuardando = false;
        document.getElementById('importProvLoader')?.classList.add('d-none');
    }
}

async function quitarFilaProv(nro) {
    const n = Number(nro);
    if (!n || importProvGuardando) return;
    importProvExcluidas.add(n);
    const ok = await revalidarImportProv();
    if (!ok) importProvExcluidas.delete(n);
}

async function revertirFilaProv(nro) {
    const fila = (importProvPreview?.Filas || []).find(f => Number(f.Fila) === Number(nro));
    if (!fila || !fila.Editada || importProvGuardando) return;
    const previa = fila.Editada;
    fila.Editada = false;
    const ok = await revalidarImportProv();
    if (!ok) fila.Editada = previa;
}

async function confirmarImportacionProveedores(crearRubros) {
    if (importProvGuardando) return;
    if (!importProvPreview || !importProvPreview.PuedeConfirmar) return;
    const archivo = document.getElementById('archivoProveedores')?.files?.[0];
    if (!archivo) {
        mostrarErrorImportProv('Volvé a elegir el archivo.');
        return;
    }
    const faltantes = catalogosFaltantesImportProv(importProvPreview);
    if (!crearRubros && hayCatalogosImportProv(importProvPreview)) {
        const ok = await provModalRubrosFaltantes(faltantes);
        if (!ok) return;
        return confirmarImportacionProveedores(true);
    }
    if (!crearRubros) {
        const nImport = (importProvPreview.Altas || 0) + (importProvPreview.Actualizaciones || 0);
        const aceptar = await confirmarModal(importProvPreview.Confirmacion, {
            title: 'Importar proveedores',
            okText: textoBotonImportProv(nImport),
            cancelText: 'Cancelar'
        });
        if (!aceptar) return;
    }

    const resultado = await withBusy('#btnConfirmarImportProv', async () => {
        const fd = formDataImportProv(archivo, null, !!crearRubros);
        const resp = await fetch('/Proveedores/ImportarExcel', { method: 'POST', headers: authImportProv(), body: fd });
        const data = await leerJsonImportProv(resp);
        const tipo = (data.tipo || data.Tipo || '').toString();
        const pedir = catalogosFaltantesImportProv(data);
        if (!crearRubros && (tipo === 'catalogosFaltantes' || tipo === 'rubrosFaltantes') && hayCatalogosImportProv(data))
            return { pedirCatalogos: pedir };
        if (!resp.ok || data.valor === false) {
            errorModal(data.mensaje || data.Error || 'No se pudo importar.');
            return;
        }
        const modal = document.getElementById('modalImportarProveedores');
        if (modal && window.bootstrap) bootstrap.Modal.getOrCreateInstance(modal).hide();
        else $('#modalImportarProveedores').modal('hide');
        exitoModal(data.mensaje || 'Proveedores importados.');
        listaProveedores();
    });
    if (resultado && resultado.pedirCatalogos) {
        const ok = await provModalRubrosFaltantes(resultado.pedirCatalogos);
        if (!ok) return;
        return confirmarImportacionProveedores(true);
    }
}

