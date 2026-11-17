var gridRankingVentas;

function money(n) {
    return Number(n || 0).toLocaleString('es-AR', { style: 'currency', currency: 'ARS', maximumFractionDigits: 0 });
}

function authHeaders() {
    return { Authorization: 'Bearer ' + (window.token || localStorage.getItem('JwtToken') || '') };
}

function rkEl(id) {
    return document.getElementById(id);
}

function verVenta(id) {
    window.location.href = '/RankingVentas/Detalle?id=' + id;
}

function verHistorialVenta(id) {
    if (typeof verHistorialEntidad === 'function') verHistorialEntidad('Importacion', id);
}

async function eliminarVenta(id) {
    const ok = await confirmarModal('¿Eliminar esta importación de ventas?', {
        title: 'Eliminar importación',
        okText: 'Sí, eliminar',
        cancelText: 'Cancelar'
    });
    if (!ok) return;
    try {
        const r = await fetch('/RankingVentas/Eliminar', {
            method: 'POST',
            headers: { ...authHeaders(), 'Content-Type': 'application/json' },
            body: JSON.stringify({ Id: id })
        });
        const d = await r.json();
        if (d.valor) {
            kyoGridReload(gridRankingVentas);
            cargarKpis();
            exitoModal('Importación eliminada correctamente.');
        } else {
            errorModal('No se pudo eliminar la importación.');
        }
    } catch (e) {
        errorModal(e.message || 'No se pudo eliminar la importación.');
    }
}

async function cargarLocalesFiltro() {
    const sel = rkEl('rkFltLocal');
    if (!sel) return;
    sel.innerHTML = '<option value="0">Todos los locales</option>';
    try {
        const r = await fetch('/Locales/Asignados', { headers: authHeaders() });
        if (r.ok) {
            const data = await r.json();
            (data || []).forEach(l => sel.appendChild(new Option(l.Nombre, l.Id)));
        }
    } catch { /* sin lista: queda solo «Todos los locales» */ }
    sel.value = '0';
    if (window.jQuery && $(sel).data('select2')) $(sel).trigger('change.select2');
}

async function cargarKpis() {
    const fltDesde = rkEl('rkFltDesde');
    const fltHasta = rkEl('rkFltHasta');
    const p = new URLSearchParams();
    if (fltDesde?.value) p.set('fechaDesde', fltDesde.value);
    if (fltHasta?.value) p.set('fechaHasta', fltHasta.value);
    const r = await fetch('/RankingVentas/Kpis?' + p.toString(), { headers: authHeaders() });
    if (!r.ok) return;
    const d = await r.json();
    const set = (id, v) => { const el = rkEl(id); if (el) el.textContent = v; };
    set('rkKpiImportaciones', d.Importaciones ?? 0);
    set('rkKpiVenta', money(d.VentaPeriodo));
    set('rkKpiLocales', d.LocalesCargados ?? 0);
    set('rkKpiSinMatch', d.ItemsSinMatch ?? 0);
}

async function initVentasGrid() {
    if (!document.getElementById('grd_RankingVentas')) return;
    gridRankingVentas = $('#grd_RankingVentas').DataTable({
        processing: true,
        serverSide: true,
        searching: true,
        order: [[2, 'desc']],
        pageLength: 25,
        language: window.kyoDtLanguageEs || undefined,
        columnDefs: columnDefsGridLista(),
        kyoColumnFilterSkip: [0],
        ajax: kyoServerGridAjax('/RankingVentas/ListaPaginada', () => ({
            fechaDesde: rkEl('rkFltDesde')?.value || '',
            fechaHasta: rkEl('rkFltHasta')?.value || '',
            idLocal: rkEl('rkFltLocal')?.value || 0
        })),
        columns: [
            columnaGridAcciones({ ver: 'verVenta', historial: 'verHistorialVenta', eliminar: 'eliminarVenta' }),
            columnaGridId(),
            {
                data: 'Fecha', render: v => {
                    if (!v) return '';
                    const d = new Date(v);
                    return isNaN(d) ? v : d.toLocaleDateString('es-AR');
                }
            },
            { data: 'LocalNombre' },
            { data: 'UnidadNegocioNombre' },
            { data: 'TotalVenta', render: money },
            { data: 'TotalCosto', render: money },
            { data: 'UsuarioNombre' }
        ],
        initComplete: function () {
            const api = this.api();
            setTimeout(() => {
                try { api.columns.adjust().draw(false); } catch (e) { /* ignore */ }
            }, 50);
        }
    });
    window.gridRankingVentas = gridRankingVentas;
}

$(document).ready(async () => {
    const fltDesde = rkEl('rkFltDesde');
    const fltHasta = rkEl('rkFltHasta');
    const fltLocal = rkEl('rkFltLocal');
    if (!fltDesde || !fltHasta || !fltLocal) return;

    await cargarLocalesFiltro();

    const hoy = new Date();
    const desde = new Date(hoy.getFullYear(), hoy.getMonth(), 1);
    fltDesde.value = desde.toISOString().slice(0, 10);
    fltHasta.value = hoy.toISOString().slice(0, 10);

    await cargarKpis();
    await initVentasGrid();

    $('#btnFiltrar').on('click', () => {
        cargarKpis();
        kyoGridReload(gridRankingVentas);
    });

    document.addEventListener('ventas:importadas', () => {
        cargarKpis();
        if (gridRankingVentas) kyoGridReload(gridRankingVentas);
    });

    window.addEventListener('rk:section', ev => {
        if (ev.detail?.name === 'historial' && gridRankingVentas) {
            try { gridRankingVentas.columns.adjust().draw(false); } catch { /* ignore */ }
        }
    });
});
