/* Importador de recetas / subrecetas desde la plantilla Excel.
   Un solo script para las dos pantallas: el modal declara data-tipo="recetas" | "subrecetas".
   Todo lo que se ve sale del análisis del servidor (/PrevisualizarImportacion); al confirmar se manda el mismo archivo. */
(function () {
    'use strict';

    const modalEl = document.getElementById('modalImportarRecetas');
    if (!modalEl) return;

    const TIPO = modalEl.dataset.tipo === 'subrecetas' ? 'subrecetas' : 'recetas';
    const BASE = TIPO === 'recetas' ? '/Recetas' : '/SubRecetas';
    const ES_RECETA = TIPO === 'recetas';
    const $ = id => document.getElementById(id);

    const ESTADOS = {
        alta: { texto: 'Nueva', clase: 'alta' },
        actualizacion: { texto: 'Actualiza', clase: 'act' },
        sinCambios: { texto: 'Sin cambios', clase: 'muted' },
        omitida: { texto: 'Ya existe', clase: 'muted' },
        error: { texto: 'Error', clase: 'err' },
        bloqueada: { texto: 'Bloqueada', clase: 'pend' }
    };

    const st = {
        preview: null,
        filtro: 'todas',
        texto: '',
        abiertas: new Set(),
        opcionesCargadas: false,
        timer: null,
        seq: 0,
        guardando: false
    };

    // ------------------------------------------------------------------
    // Utilidades
    // ------------------------------------------------------------------

    function auth() {
        return { Authorization: 'Bearer ' + (window.token || localStorage.getItem('JwtToken') || '') };
    }

    function esc(v) {
        return String(v ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    }

    function num(v, dec) {
        const n = Number(v);
        if (!isFinite(n)) return '';
        return n.toLocaleString('es-AR', { minimumFractionDigits: dec ?? 2, maximumFractionDigits: dec ?? 2 });
    }

    function cantidad(v) {
        const n = Number(v);
        if (!isFinite(n)) return '';
        return n.toLocaleString('es-AR', { minimumFractionDigits: 0, maximumFractionDigits: 6 });
    }

    function plural(n, uno, varios) { return n === 1 ? `1 ${uno}` : `${n} ${varios}`; }

    async function leerJson(resp) {
        const text = await resp.text();
        if (!text) throw new Error('El servidor no respondió.');
        try { return JSON.parse(text); }
        catch { throw new Error(resp.status === 401 ? 'Tenés que iniciar sesión.' : 'No se pudo leer la respuesta del servidor.'); }
    }

    function archivo() { return $('rimpArchivo')?.files?.[0] || null; }

    function mostrarError(texto) {
        const el = $('rimpError');
        if (!el) return;
        el.textContent = texto || '';
        el.classList.toggle('d-none', !texto);
    }

    function cargando(visible, texto) {
        $('rimpLoader')?.classList.toggle('d-none', !visible);
        if (texto && $('rimpLoaderTexto')) $('rimpLoaderTexto').textContent = texto;
    }

    // ------------------------------------------------------------------
    // Opciones (unidades de negocio)
    // ------------------------------------------------------------------

    async function cargarOpciones() {
        if (st.opcionesCargadas) return;
        try {
            const resp = await fetch(`${BASE}/OpcionesImportacion`, { headers: auth() });
            const data = await leerJson(resp);
            const un = $('rimpUnidadNegocio');
            const preferida = Number(document.getElementById('UnidadNegocioFiltro')?.value) || 0;
            const unidades = data.unidadesNegocio || data.UnidadesNegocio || [];
            if (!unidades.length) {
                un.innerHTML = '<option value="">Sin unidades de negocio asignadas</option>';
            } else {
                un.innerHTML = unidades.map(u => `<option value="${u.id ?? u.Id}">${esc(u.nombre ?? u.Nombre)}</option>`).join('');
                if (preferida && unidades.some(u => (u.id ?? u.Id) === preferida)) un.value = String(preferida);
            }
            st.opcionesCargadas = true;
        } catch (e) {
            mostrarError(e.message || 'No se pudieron cargar las opciones.');
        }
    }

    // ------------------------------------------------------------------
    // Análisis (vista previa)
    // ------------------------------------------------------------------

    function armarFormData() {
        const fd = new FormData();
        fd.append('Archivo', archivo());
        fd.append('IdUnidadNegocio', $('rimpUnidadNegocio')?.value || '0');
        fd.append('ActualizarExistentes', $('rimpActualizar')?.checked ? 'true' : 'false');
        return fd;
    }

    function programarAnalisis(demora) {
        clearTimeout(st.timer);
        st.timer = setTimeout(analizar, demora ?? 300);
    }

    async function analizar() {
        if (!archivo()) return;
        if (!Number($('rimpUnidadNegocio')?.value)) { mostrarError('Elegí la unidad de negocio.'); return; }
        const seq = ++st.seq;
        mostrarError('');
        cargando(true, 'Leyendo el Excel y comparando con lo cargado…');
        $('rimpConfirmar').disabled = true;
        try {
            const resp = await fetch(`${BASE}/PrevisualizarImportacion`, { method: 'POST', headers: auth(), body: armarFormData() });
            const data = await leerJson(resp);
            if (seq !== st.seq) return; // llegó una respuesta más nueva
            if (!resp.ok) throw new Error(data.Error || data.mensaje || data.title || 'No se pudo analizar el archivo.');
            if (!data.Ok) {
                st.preview = null;
                renderTodo();
                mostrarError(data.Error || 'No se pudo leer el archivo.');
                return;
            }
            st.preview = data;
            renderTodo();
        } catch (e) {
            if (seq !== st.seq) return;
            st.preview = null;
            renderTodo();
            mostrarError(e.message || 'No se pudo analizar el archivo.');
        } finally {
            if (seq === st.seq) cargando(false);
        }
    }

    // ------------------------------------------------------------------
    // Render
    // ------------------------------------------------------------------

    function renderTodo() {
        const p = st.preview;
        const hay = !!p;
        $('rimpStats').classList.toggle('d-none', !hay);
        $('rimpPanelPreview').classList.toggle('d-none', !hay);
        if (!hay) {
            $('rimpAvisos').classList.add('d-none');
            $('rimpConfirmar').disabled = true;
            $('rimpConfirmar').textContent = 'Importar';
            $('rimpNota').textContent = '';
            return;
        }
        renderAvisos();
        renderStats();
        renderTabla();
        renderPie();
    }

    function renderAvisos() {
        const p = st.preview;
        const lineas = [...(p.Avisos || [])];
        if ((p.CategoriasNuevas || []).length)
            lineas.push(`Se van a crear estas categorías: ${p.CategoriasNuevas.join(', ')}.`);
        const el = $('rimpAvisos');
        el.textContent = lineas.join('\n');
        el.classList.toggle('d-none', !lineas.length);
    }

    function renderStats() {
        const p = st.preview;
        const items = [
            ['todas', 'Total', p.Total, 'total'],
            ['alta', 'Nuevas', p.Altas, 'alta'],
            ['actualizacion', 'Actualizan', p.Actualizaciones, 'act'],
            ['sinCambios', 'Sin cambios', p.SinCambios, ''],
            ['error', 'Con errores', p.Errores, 'err'],
            ['bloqueada', 'Bloqueadas', p.Bloqueadas, 'pend'],
            ['omitida', 'Omitidas', p.Omitidas, '']
        ];
        $('rimpStats').innerHTML = items.map(([key, k, v, cls]) =>
            `<button type="button" class="rimp-stat ${cls ? 'is-' + cls : ''} ${st.filtro === key ? 'is-on' : ''}" data-filtro="${key}">
                <span class="k">${k}</span><span class="v">${v ?? 0}</span></button>`).join('');
    }

    function renderPie() {
        const p = st.preview;
        const btn = $('rimpConfirmar');
        btn.disabled = !p.PuedeConfirmar || st.guardando;
        const n = (p.Altas || 0) + (p.Actualizaciones || 0);
        btn.innerHTML = n > 0
            ? `<i class="fa fa-upload me-1"></i> Importar ${plural(n, ES_RECETA ? 'receta' : 'subreceta', TIPO)}`
            : 'Importar';
        let nota = '';
        if (!p.PuedeConfirmar) nota = p.Confirmacion || '';
        else if ((p.Errores || 0) + (p.Bloqueadas || 0) > 0)
            nota = `${plural(p.Errores + p.Bloqueadas, 'fila queda afuera', 'filas quedan afuera')} por errores: se importa el resto.`;
        $('rimpNota').textContent = nota;
    }

    function pasaFiltro(f) {
        if (st.filtro !== 'todas' && f.Estado !== st.filtro) return false;
        if (st.texto) {
            const t = `${f.Sku} ${f.Nombre} ${f.Categoria || ''}`.toLowerCase();
            if (!t.includes(st.texto)) return false;
        }
        return true;
    }

    function pill(estado) {
        const e = ESTADOS[estado] || { texto: estado, clase: 'muted' };
        return `<span class="rimp-pill rimp-pill--${e.clase}">${e.texto}</span>`;
    }

    function renderTabla() {
        const p = st.preview;
        const tabla = $('rimpTabla');
        tabla.querySelector('thead').innerHTML = `<tr>
            <th>SKU</th><th>Nombre</th><th>Categoría</th><th class="num">Rinde</th><th class="num">Ingred.</th>
            <th class="num">Costo unit.</th><th>Estado</th></tr>`;

        const filas = (p.Filas || []).filter(pasaFiltro);
        if (!filas.length) {
            tabla.querySelector('tbody').innerHTML = '<tr><td colspan="7" class="rimp-vacio">No hay filas con ese filtro.</td></tr>';
            return;
        }

        const html = [];
        for (const f of filas) {
            const abierta = st.abiertas.has(f.Clave);
            const ing = (f.CantidadInsumos || 0) + (f.CantidadSubrecetas || 0);
            const tieneDetalle = (f.Lineas || []).length || (f.Errores || []).length || (f.Advertencias || []).length;
            const usa = (f.UsaDeEstaTanda || []).length
                ? `<div class="rimp-sub">Usa de esta importación: ${esc(f.UsaDeEstaTanda.join(' · '))}</div>` : '';
            const orden = f.Orden ? ` <span class="rimp-orden" title="Orden en que se guarda: las que otras usan van primero">#${f.Orden}</span>` : '';
            html.push(`<tr data-clave="${esc(f.Clave)}" class="${f.Estado === 'error' ? 'is-error' : ''}">
                <td class="rimp-sku">${esc(f.Sku)}${orden}<div class="rimp-sub">fila ${f.FilaExcel}</div></td>
                <td><div class="rimp-nombre" data-abrir="${esc(f.Clave)}">${tieneDetalle ? `<i class="fa fa-chevron-${abierta ? 'down' : 'right'}"></i>` : '<i></i>'}${esc(f.Nombre)}</div>
                    ${f.NombreExistente && f.NombreExistente !== f.Nombre ? `<div class="rimp-sub">En el sistema: ${esc(f.NombreExistente)}</div>` : ''}${usa}</td>
                <td>${esc(f.Categoria || '')}</td>
                <td class="num">${cantidad(f.Rinde)} ${esc(f.Unidad || '')}</td>
                <td class="num">${ing}</td>
                <td class="num">${f.Estado === 'error' || f.Estado === 'bloqueada' ? '' : num(f.CostoUnitario)}</td>
                <td>${pill(f.Estado)}${(f.Errores || []).length ? ` <i class="fa fa-exclamation-circle text-danger" title="${esc(f.Errores.join(' | '))}"></i>` : ''}</td>
            </tr>`);
            if (abierta) html.push(`<tr class="rimp-detalle"><td colspan="7">${detalleHtml(f)}</td></tr>`);
        }
        tabla.querySelector('tbody').innerHTML = html.join('');
    }

    function detalleHtml(f) {
        const msgs = [];
        (f.Errores || []).forEach(m => msgs.push(`<div class="rimp-msg rimp-msg--err">${esc(m)}</div>`));
        (f.Advertencias || []).forEach(m => msgs.push(`<div class="rimp-msg rimp-msg--warn">${esc(m)}</div>`));
        const lineas = (f.Lineas || []).map(l => {
            const icono = l.Tipo === 'subreceta' ? 'fa-cubes' : 'fa-leaf';
            const origen = l.Origen === 'tanda' ? ' <span class="rimp-pill rimp-pill--info">de esta importación</span>' : '';
            const msg = l.Error ? `<span class="rimp-aviso rimp-aviso--err">${esc(l.Error)}</span>`
                : (l.Aviso ? `<span class="rimp-aviso">${esc(l.Aviso)}</span>` : '');
            return `<tr class="${l.Error ? 'rimp-linea-err' : ''}">
                <td>${l.Tipo ? `<i class="fa ${icono} me-1"></i>` : ''}${esc(l.Sku)}</td>
                <td>${esc(l.Nombre || '')}${origen}${msg}</td>
                <td class="text-end">${cantidad(l.Cantidad)} ${esc(l.Unidad || '')}</td>
                <td class="text-end">${l.Error ? '' : num(l.Costo)}</td><td class="text-end">${l.Error ? '' : num(l.Subtotal)}</td></tr>`;
        }).join('');
        return `${msgs.length ? `<div class="rimp-msgs">${msgs.join('')}</div>` : ''}
            ${lineas ? `<table class="rimp-lineas"><thead><tr><th>SKU componente</th><th>Componente</th><th class="text-end">Cantidad</th>
            <th class="text-end">Costo unit.</th><th class="text-end">Subtotal</th></tr></thead><tbody>${lineas}</tbody>
            <tfoot><tr><td colspan="4" class="text-end fw-bold">Costo por porción</td><td class="text-end fw-bold">${num(f.CostoPorcion)}</td></tr></tfoot></table>` : ''}`;
    }

    // ------------------------------------------------------------------
    // Confirmar
    // ------------------------------------------------------------------

    function textoConfirmacion(p) {
        const partes = [];
        const nombre = ES_RECETA ? ['receta', 'recetas'] : ['subreceta', 'subrecetas'];
        if (p.Altas) partes.push(plural(p.Altas, nombre[0] + ' nueva', nombre[1] + ' nuevas'));
        if (p.Actualizaciones) partes.push(plural(p.Actualizaciones, 'actualización', 'actualizaciones'));
        let t = `Se van a importar: ${partes.join(' y ') || 'nada'}.`;
        const afuera = (p.Errores || 0) + (p.Bloqueadas || 0);
        if (afuera) t += `\n${plural(afuera, 'fila queda afuera', 'filas quedan afuera')} por errores.`;
        if (p.SinPrecio) t += '\nHay insumos sin precio cargado: esos costos quedan en cero hasta que tengan precio.';
        if (!ES_RECETA && p.Actualizaciones) t += '\nLas subrecetas y recetas que usan las actualizadas se recalculan.';
        return t;
    }

    async function confirmar() {
        const p = st.preview;
        if (!p || !p.PuedeConfirmar || st.guardando) return;
        if (!archivo()) { mostrarError('Volvé a elegir el archivo.'); return; }
        mostrarError('');

        const ok = await confirmarModal(textoConfirmacion(p), {
            title: ES_RECETA ? 'Importar recetas' : 'Importar subrecetas',
            okText: 'Importar',
            cancelText: 'Cancelar'
        });
        if (!ok) return;

        st.guardando = true;
        $('rimpConfirmar').disabled = true;
        cargando(true, 'Importando… no cierres la ventana.');
        try {
            const resp = await fetch(`${BASE}/ImportarExcel`, { method: 'POST', headers: auth(), body: armarFormData() });
            const data = await leerJson(resp);
            if (!resp.ok || data.valor === false) {
                errorModal(data.mensaje || data.Error || 'No se pudo importar.');
                return;
            }
            bootstrap.Modal.getOrCreateInstance(modalEl).hide();
            exitoModal(data.mensaje || 'Importación finalizada.');
            if (typeof aplicarFiltros === 'function') aplicarFiltros();
        } catch (e) {
            errorModal(e.message || 'No se pudo importar.');
        } finally {
            st.guardando = false;
            cargando(false);
            if (st.preview) renderPie();
        }
    }

    // ------------------------------------------------------------------
    // Eventos
    // ------------------------------------------------------------------

    function reiniciar() {
        clearTimeout(st.timer);
        st.seq++;
        st.preview = null;
        st.abiertas = new Set();
        st.filtro = 'todas';
        st.texto = '';
        $('rimpBuscar').value = '';
        $('rimpFiltroEstado').value = 'todas';
        mostrarError('');
        cargando(false);
        renderTodo();
    }

    modalEl.addEventListener('show.bs.modal', cargarOpciones);
    modalEl.addEventListener('hidden.bs.modal', () => { if (!st.guardando) { $('rimpArchivo').value = ''; reiniciar(); } });

    $('rimpArchivo').addEventListener('change', () => {
        reiniciar();
        if (archivo()) analizar();
    });
    ['rimpUnidadNegocio', 'rimpActualizar'].forEach(id => {
        $(id)?.addEventListener('change', () => { if (archivo()) programarAnalisis(250); });
    });
    $('rimpConfirmar').addEventListener('click', confirmar);

    $('rimpStats').addEventListener('click', ev => {
        const b = ev.target.closest('[data-filtro]');
        if (!b) return;
        st.filtro = st.filtro === b.dataset.filtro ? 'todas' : b.dataset.filtro;
        $('rimpFiltroEstado').value = st.filtro;
        renderStats(); renderTabla();
    });
    $('rimpFiltroEstado').addEventListener('change', e => { st.filtro = e.target.value; renderStats(); renderTabla(); });
    $('rimpBuscar').addEventListener('input', e => { st.texto = e.target.value.trim().toLowerCase(); renderTabla(); });

    $('rimpTabla').addEventListener('click', ev => {
        const abrir = ev.target.closest('[data-abrir]');
        if (!abrir) return;
        const k = abrir.dataset.abrir;
        if (st.abiertas.has(k)) st.abiertas.delete(k); else st.abiertas.add(k);
        renderTabla();
    });
})();
