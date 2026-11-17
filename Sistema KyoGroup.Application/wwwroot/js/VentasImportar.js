(function () {
    'use strict';
    const C = window.VentasCore;
    const input = document.getElementById('vxFile');
    if (!C || !input) return;
    const state = document.getElementById('vxImportState'), previewHost = document.getElementById('vxPreview');
    const localSelect = document.getElementById('vxImportLocal');
    let preview = null, locales = [];
    const sampleLimit = 20;
    const step = n => document.querySelectorAll('#vxWizard li').forEach((x, i) => x.classList.toggle('is-active', i < n));
    const fmt = n => Number(n || 0).toLocaleString('es-AR');
    function optionList(selected) {
        return '<option value="">Elegir local…</option>' + locales.map(x => `<option value="${Number(x.Id)}" ${Number(selected) === Number(x.Id) ? 'selected' : ''}>${C.esc(x.Nombre)}</option>`).join('');
    }
    function incidents(list) {
        if (!list?.length) return '<div class="vx-state-inline vx-good"><i class="fa fa-check-circle"></i> Todo en orden: no encontramos nada para revisar.</div>';
        const summary = C.issueSummary(list);
        const lead = summary.totals.error
            ? 'Las filas con error no se van a cargar; el resto sí.'
            : summary.totals.review
                ? 'Podés cargar el archivo igual y revisar estos casos después.'
                : 'No hace falta hacer nada; podés cargar el archivo.';
        return `<p class="vx-issue-lead">Encontramos ${C.esc(summary.text)}. ${lead}</p>${C.issuesHtml(list)}`;
    }
    function renderTrans(x) {
        document.getElementById('vxCounts').innerHTML = `<div class="vx-count"><small>Ventas (tickets)</small><strong>${fmt(x.CantidadOperaciones || x.Operaciones?.length)}</strong></div><div class="vx-count"><small>Pagos</small><strong>${fmt(x.CantidadPagos)}</strong></div><div class="vx-count"><small>Total vendido</small><strong>${C.money(x.TotalCalculado)}</strong></div>`;
        document.getElementById('vxMeta').innerHTML = `<div><small>Fechas</small><strong>${C.date(x.PeriodoDesde)} – ${C.date(x.PeriodoHasta)}</strong></div><div><small>Total según el Excel</small><strong>${x.TotalDeclarado == null ? '—' : C.money(x.TotalDeclarado)}</strong></div><div><small>Moneda</small><strong>${C.esc(x.Moneda || 'ARS')}</strong></div><div><small>¿Ya se cargó antes?</small><strong>${x.YaImportado ? 'Sí, este mismo archivo' : 'No, es nuevo'}</strong></div>`;
        document.getElementById('vxMapping').innerHTML = '<h3>Local</h3><p>Este archivo tiene las ventas de un solo local. Elegilo arriba, en «¿De qué local son estas ventas?».</p>';
        document.getElementById('vxIncidents').innerHTML = incidents(x.Incidencias);
        document.getElementById('vxSampleHead').innerHTML = '<tr><th>Fecha</th><th>N° de venta</th><th>Canal</th><th>Turno</th><th>Comprobante</th><th class="text-end">Total</th><th class="text-end">Cobrado</th></tr>';
        document.getElementById('vxSampleRows').innerHTML = (x.Operaciones || []).slice(0, sampleLimit).map(o => `<tr><td>${C.date(o.Fecha)}</td><td>${C.esc(o.IdVenta)}</td><td>${C.esc(o.Canal || '—')}</td><td>${C.esc(o.Turno || '—')}</td><td>${C.esc(o.TipoComprobante || o.NroComp || '—')}</td><td class="text-end">${C.money(o.Total)}</td><td class="text-end">${C.money(o.ImporteCobrado)}</td></tr>`).join('');
    }
    function renderConsolidated(x) {
        const origins = [...new Set([...(x.Snapshots || []).map(v => v.LocalOrigen), ...(x.Ajustes || []).map(v => v.LocalOrigen)].filter(Boolean))];
        document.getElementById('vxCounts').innerHTML = `<div class="vx-count"><small>Días con resumen</small><strong>${fmt(x.CantidadSnapshots || x.Snapshots?.length)}</strong></div><div class="vx-count"><small>Diferencias de cobro</small><strong>${fmt(x.CantidadAjustes || x.Ajustes?.length)}</strong></div><div class="vx-count"><small>Locales en el archivo</small><strong>${origins.length}</strong></div><div class="vx-count"><small>Venta neta total</small><strong>${C.money(x.TotalCalculado)}</strong></div>`;
        document.getElementById('vxMeta').innerHTML = `<div><small>Fechas</small><strong>${C.date(x.PeriodoDesde)} – ${C.date(x.PeriodoHasta)}</strong></div><div><small>Hojas que se cargan</small><strong>HISTORICO y CONTROL $1</strong></div><div><small>Hoja BASE</small><strong>No se carga (repite datos)</strong></div>`;
        document.getElementById('vxMapping').innerHTML = `<h3>¿A qué local del sistema corresponde cada uno?</h3><div class="vx-map-grid">${origins.map((name, i) => `<div><label for="vxMap${i}">${C.esc(name)}</label><select class="form-select vx-map-local" id="vxMap${i}" data-origin="${C.esc(name)}">${optionList()}</select></div>`).join('')}</div>`;
        document.getElementById('vxIncidents').innerHTML = incidents(x.Incidencias);
        const sample = [...(x.Snapshots || []).slice(0, 10).map(v => ({ Type: 'Resumen del día', ...v })), ...(x.Ajustes || []).slice(0, 10).map(v => ({ Type: 'Diferencia de cobro', IsAdjustment: true, ...v }))].slice(0, sampleLimit);
        document.getElementById('vxSampleHead').innerHTML = '<tr><th>Tipo</th><th>Fecha</th><th>Local en el Excel</th><th>N° de venta</th><th class="text-end">Importe</th><th>Estado</th></tr>';
        document.getElementById('vxSampleRows').innerHTML = sample.map(v => `<tr><td>${C.esc(v.Type)}</td><td>${C.date(v.Fecha)}</td><td>${C.esc(v.LocalOrigen || '—')}</td><td>${C.esc(v.IdVentaOrigen || '—')}</td><td class="text-end">${C.money(v.IsAdjustment ? v.Diferencia : v.VentaNeta)}</td><td>${v.Estado || v.EstadoCompletitud ? C.badge(v.Estado || v.EstadoCompletitud) : '—'}</td></tr>`).join('');
    }
    function render() {
        const x = preview.Transaccional || preview.Consolidado;
        previewHost.classList.remove('d-none'); state.innerHTML = ''; step(3);
        document.getElementById('vxFormat').textContent = preview.Transaccional ? 'Ventas por ticket' : 'Resumen diario de locales';
        document.getElementById('vxFileName').textContent = x.NombreArchivo || 'Archivo';
        const repeated = document.getElementById('vxRepeated');
        repeated.hidden = !x.YaImportado;
        preview.Transaccional ? renderTrans(x) : renderConsolidated(x);
    }
    async function upload(file) {
        if (!file) return;
        if (!/\.xls(x|m)$/i.test(file.name)) { C.state(state, 'error', 'Elegí un archivo de Excel (.xlsx o .xlsm).'); return; }
        const fd = new FormData(); fd.append('files', file);
        if (localSelect.value) fd.append('idLocal', localSelect.value);
        previewHost.classList.add('d-none'); C.state(state, 'loading', 'Leyendo el archivo…'); step(1);
        try {
            const response = await fetch('/Ventas/Previsualizar', { method: 'POST', headers: C.headers(false), body: fd });
            const data = await response.json().catch(() => ({}));
            if (!response.ok) throw new Error(data.mensaje || data.Mensaje || `No se pudo leer el archivo (código ${response.status}).`);
            preview = Array.isArray(data) ? data[0] : data;
            if (!preview?.Transaccional && !preview?.Consolidado) throw new Error('No reconocimos este Excel como un archivo de ventas.');
            render();
        } catch (e) { preview = null; C.state(state, 'error', e.message || 'No se pudo leer el archivo.'); }
    }
    async function confirm() {
        if (!preview) return;
        const request = { IdLocal: null, ReemplazarSiExiste: document.getElementById('vxReplace').checked, MapaLocales: {}, Preview: preview };
        if (preview.Transaccional) {
            request.IdLocal = Number(localSelect.value || 0);
            if (!request.IdLocal) { C.state(state, 'error', 'Elegí de qué local son estas ventas.'); return; }
        } else {
            for (const select of document.querySelectorAll('.vx-map-local')) {
                const id = Number(select.value || 0);
                if (!id) { C.state(state, 'error', `Elegí el local del sistema que corresponde a «${select.dataset.origin}».`); return; }
                request.MapaLocales[select.dataset.origin] = id;
            }
        }
        const button = document.getElementById('vxConfirm'); button.disabled = true; C.state(state, 'loading', 'Cargando las ventas…'); step(4);
        try {
            const result = await C.get('/Ventas/ConfirmarImportacion', { method: 'POST', body: JSON.stringify(request) });
            state.innerHTML = `<div class="alert alert-success"><strong>¡Listo!</strong> ${C.esc(result.Mensaje || 'Las ventas se cargaron correctamente.')}</div>`;
            previewHost.classList.add('d-none');
        } catch (e) { C.state(state, 'error', e.message || 'No se pudieron cargar las ventas.'); step(3); }
        finally { button.disabled = false; }
    }
    document.addEventListener('DOMContentLoaded', async () => {
        try { locales = await C.get('/Locales/Lista'); } catch { locales = []; }
        if (!Array.isArray(locales)) locales = locales?.data || [];
        localSelect.innerHTML = optionList();
        document.getElementById('vxChoose').onclick = () => input.click();
        input.onchange = () => upload(input.files[0]);
        const drop = document.getElementById('vxDrop');
        drop.ondragover = e => { e.preventDefault(); drop.classList.add('is-over'); };
        drop.ondragleave = () => drop.classList.remove('is-over');
        drop.ondrop = e => { e.preventDefault(); drop.classList.remove('is-over'); upload(e.dataTransfer.files[0]); };
        document.getElementById('vxConfirm').onclick = confirm;
        document.getElementById('vxReset').onclick = () => { preview = null; input.value = ''; previewHost.classList.add('d-none'); state.innerHTML = ''; step(1); };
    });
})();
