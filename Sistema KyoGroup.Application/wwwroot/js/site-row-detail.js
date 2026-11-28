/********************  site-row-detail.js  ********************
 * Fila desplegable genérica para los grids (DataTables): una flecha en la columna de acciones
 * abre debajo de la fila un panel con el detalle (child row), cargado recién al abrirlo.
 * Lo usan Recetas, Órdenes de compra, Compras y Pedidos.
 *
 * Uso en la pantalla:
 *   columns: [ KyoRowDetail.columnaAcciones({ editar: 'editarX', ... }), columnaGridId(), ... ]
 *   initComplete: () => KyoRowDetail.enlazar({
 *       tabla:  '#grd_X',
 *       grid:   () => gridX,
 *       url:    (fila) => '/X/Detalle?id=' + fila.Id,
 *       render: (datos, fila) => '<div class="rd">…</div>',   // HTML del panel
 *       cargando: 'Cargando…'                                  // opcional
 *   })
 *
 * Dentro del panel (marcado con atributos, sin JS propio):
 *   [data-rd-href="/ruta"]        botón que navega a esa ruta
 *   [data-rd="expandir|contraer"] abre / cierra todos los nodos .rd-sub-click
 *   .rd-sub-click                 nodo del árbol que se abre / cierra al tocarlo (su cuerpo es el siguiente .rd-sub-body)
 *
 * También expone helpers de formato (esc, num, fmtMoney, fmtQty, fmtFecha) y de armado de HTML (ui)
 * para que cada pantalla escriba su panel con el mismo estilo (clases rd-* de site-row-detail.css).
 ****************************************************************/
(function () {
    'use strict';

    /* ---------- helpers de formato ---------- */
    const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    const num = (v) => Number(v ?? 0);
    const fmtQty = (v) => new Intl.NumberFormat('es-AR', { maximumFractionDigits: 4 }).format(num(v));
    const fmtMoney = (v) => {
        const n = num(v);
        const dec = Math.abs(n) > 0 && Math.abs(n) < 1 ? 4 : 2;
        return new Intl.NumberFormat('es-AR', { style: 'currency', currency: 'ARS', minimumFractionDigits: 2, maximumFractionDigits: dec }).format(n);
    };
    const fmtFecha = (v) => {
        if (!v) return '';
        const d = new Date(v);
        return isNaN(d) ? '' : d.toLocaleDateString('es-AR');
    };
    // Siempre el JWT de la sesión: no depender de un authHeaders global (en Pedidos es local a su archivo)
    const headers = () => {
        const t = (typeof token !== 'undefined' && token) ? token : (localStorage.getItem('JwtToken') || '');
        return t ? { Authorization: 'Bearer ' + t } : {};
    };

    /* ---------- helpers de HTML (mismo estilo en todas las pantallas) ---------- */
    // tono de un estado según su nombre: ok | warn | bad | info | neutral
    function tonoEstado(nombre) {
        const n = String(nombre ?? '').toLowerCase();
        if (/anulad|cancelad|rechazad|vencid|pendiente de pago/.test(n)) return 'bad';
        if (/pagad|entregad|complet|recibid|cerrad|emitid|finaliz/.test(n) && !/incomplet|parcial/.test(n)) return 'ok';
        if (/parcial|incomplet|en curso|proceso|revis/.test(n)) return 'warn';
        if (/pendiente|borrador|abierta|abierto|nuev/.test(n)) return 'info';
        if (/confirmad/.test(n)) return 'info';
        return 'neutral';
    }
    const pill = (texto, tono) => `<span class="rd-pill rd-pill-${tono || tonoEstado(texto)}">${esc(texto || '—')}</span>`;
    const chip = (icono, texto) => (texto === null || texto === undefined || texto === '') ? '' : `<span class="rd-chip"><i class="fa fa-${icono}"></i> ${esc(texto)}</span>`;
    const vacio = (txt) => `<div class="rd-empty"><i class="fa fa-info-circle"></i> ${esc(txt)}</div>`;

    // cabecera: icono + título (+ etiqueta) + chips (HTML) + botones (HTML)
    function cabecera({ icono, titulo, etiqueta, chips, acciones }) {
        return `<div class="rd-head">
            <div class="rd-title">
                <span class="rd-title-ico"><i class="fa fa-${icono}"></i></span>
                <div>
                    <div class="rd-title-name">${esc(titulo)}${etiqueta ? ` <span class="rd-sku">${esc(etiqueta)}</span>` : ''}</div>
                    <div class="rd-chips">${(chips || []).join('')}</div>
                </div>
            </div>
            <div class="rd-head-actions">${(acciones || []).join('')}</div>
        </div>`;
    }
    // botón de la cabecera; con href navega, con data-rd dispara una acción del panel
    function boton({ texto, icono, href, primario }) {
        return `<button type="button" class="btn btn-sm rd-btn${primario ? ' rd-btn-primary' : ''}"${href ? ` data-rd-href="${esc(href)}"` : ''}>${icono ? `<i class="fa fa-${icono}"></i> ` : ''}${esc(texto)}</button>`;
    }
    // tarjetas de resumen: [{ icono, etiqueta, valor (HTML), tono: 'ins'|'sub'|'por'|'ok'|'bad', principal }]
    function kpis(items) {
        return `<div class="rd-kpis rd-kpis-auto">${items.map((k) => `
            <div class="rd-kpi${k.principal ? ' rd-kpi-main' : ''}">
                <span class="rd-kpi-ico${k.tono ? ' rd-ico-' + k.tono : ''}"><i class="fa fa-${k.icono}"></i></span>
                <div class="rd-kpi-t"><span class="rd-kpi-l">${esc(k.etiqueta)}</span><span class="rd-kpi-v">${k.valor}</span>${k.pie ? `<span class="rd-kpi-f">${k.pie}</span>` : ''}</div>
            </div>`).join('')}</div>`;
    }
    // sección con título, contador opcional y contenido
    function seccion({ icono, titulo, cantidad, contenido, extra }) {
        return `<section class="rd-sec${extra ? ' ' + extra : ''}">
            <h6 class="rd-sec-title"><i class="fa fa-${icono}"></i> ${esc(titulo)}${cantidad !== undefined && cantidad !== null ? ` <span class="rd-count">${cantidad}</span>` : ''}</h6>
            ${contenido}
        </section>`;
    }
    // tabla: columnas [{ t: 'Título', num: true|false, celda: (fila) => HTML }]; clase: función opcional por fila
    function tabla(columnas, filas, { claseFila, pie } = {}) {
        const th = columnas.map((c) => `<th${c.num ? ' class="rd-num"' : ''}>${esc(c.t)}</th>`).join('');
        const tr = filas.map((f) => `<tr${claseFila && claseFila(f) ? ` class="${claseFila(f)}"` : ''}>${columnas.map((c) => `<td${c.num ? ' class="rd-num"' : ''}>${c.celda(f)}</td>`).join('')}</tr>`).join('');
        return `<div class="rd-table-wrap"><table class="rd-table"><thead><tr>${th}</tr></thead><tbody>${tr}</tbody>${pie ? `<tfoot>${pie}</tfoot>` : ''}</table></div>`;
    }
    // barra de avance 0..100
    function avance(pct) {
        const p = Math.max(0, Math.min(100, num(pct)));
        const tono = p >= 100 ? 'ok' : p > 0 ? 'warn' : 'none';
        return `<span class="rd-avance-cell"><span class="rd-avance rd-avance-${tono}"><span style="width:${p.toFixed(1)}%"></span></span><span class="rd-avance-pct">${p.toFixed(0)}%</span></span>`;
    }
    const nota = (texto) => texto ? `<div class="rd-nota"><i class="fa fa-sticky-note-o"></i><span>${esc(texto)}</span></div>` : '';

    /* ---------- interacción dentro del panel ---------- */
    function alternarSub(row) {
        const body = row.nextElementSibling;
        if (!body || !body.classList.contains('rd-sub-body')) return;
        const abrir = body.hasAttribute('hidden');
        if (abrir) body.removeAttribute('hidden'); else body.setAttribute('hidden', '');
        row.setAttribute('aria-expanded', abrir ? 'true' : 'false');
        row.closest('.rd-sub').classList.toggle('is-open', abrir);
    }

    function conectarPanel(host) {
        host.addEventListener('click', (e) => {
            const href = e.target.closest('[data-rd-href]');
            const btn = e.target.closest('[data-rd]');
            if (href && host.contains(href)) {
                window.location.href = href.getAttribute('data-rd-href');
            } else if (btn && host.contains(btn)) {
                const acc = btn.getAttribute('data-rd');
                if (acc === 'expandir') host.querySelectorAll('.rd-sub-click').forEach((r) => { if (r.getAttribute('aria-expanded') !== 'true') alternarSub(r); });
                if (acc === 'contraer') host.querySelectorAll('.rd-sub-click').forEach((r) => { if (r.getAttribute('aria-expanded') === 'true') alternarSub(r); });
            } else {
                const row = e.target.closest('.rd-sub-click');
                if (row && host.contains(row)) alternarSub(row);
            }
            e.stopPropagation(); // que no dispare la selección de fila del grid
        });
        host.addEventListener('keydown', (e) => {
            if (e.key !== 'Enter' && e.key !== ' ') return;
            const row = e.target.closest('.rd-sub-click');
            if (!row) return;
            e.preventDefault();
            alternarSub(row);
        });
        host.addEventListener('dblclick', (e) => e.stopPropagation());
    }

    /* ---------- ancho: todo lo visible del grid ---------- */
    // La tabla suele ser más ancha que la pantalla y se mueve con scroll horizontal: el panel ocupa
    // el ancho visible del contenedor que scrollea y queda fijo a la izquierda al desplazarse.
    function contenedorScroll(el) {
        for (let p = el.parentElement; p && p !== document.body; p = p.parentElement) {
            const ox = getComputedStyle(p).overflowX;
            if (ox === 'auto' || ox === 'scroll') return p;
        }
        return el.closest('.dt-dark-wrap') || el.parentElement;
    }
    function ajustarAncho(host) {
        const td = host.closest('td');
        const cont = td ? contenedorScroll(td.closest('table')) : null;
        if (!cont) return;
        // clientWidth no incluye la barra de scroll vertical; se descuenta el padding del td (0.75rem a cada lado)
        // Nunca superar el ancho útil del contenedor (notebooks con sidebar).
        const w = Math.max(280, Math.min(cont.clientWidth - 24, cont.clientWidth));
        host.style.width = w + 'px';
        host.style.maxWidth = w + 'px';
    }
    let _t;
    window.addEventListener('resize', () => {
        clearTimeout(_t);
        _t = setTimeout(() => document.querySelectorAll('.rd-host').forEach(ajustarAncho), 80);
    });

    /* ---------- fila del grid ---------- */
    const caches = new Map(); // selector de tabla -> Map(id -> Promise<detalle>)

    function alternarFila(cfg, dt, tr) {
        const row = dt.row(tr);
        const fila = row.data();
        if (!fila) return;
        const $tr = $(tr);
        const sel = '.rd-toggle';

        if (row.child.isShown()) {
            row.child.hide();
            $tr.removeClass('shown');
            $tr.find(sel).attr('aria-expanded', 'false').attr('title', 'Ver detalle');
            return;
        }

        const host = document.createElement('div');
        host.className = 'rd-host';
        host.innerHTML = `<div class="rd-loading"><span class="rd-spin"></span> ${esc(cfg.cargando || 'Cargando detalle…')}</div>`;
        conectarPanel(host);
        row.child($(host), 'rd-child').show();
        ajustarAncho(host);
        $tr.addClass('shown');
        $tr.find(sel).attr('aria-expanded', 'true').attr('title', 'Ocultar detalle');

        const url = cfg.url(fila);
        const cache = caches.get(cfg.tabla);
        if (!cache.has(url)) {
            const p = fetch(url, { headers: headers() }).then((r) => {
                if (r.status === 404) throw new Error('No se encontró el registro o no tenés acceso.');
                if (!r.ok) throw new Error('No se pudo cargar el detalle (' + r.status + ').');
                return r.json();
            });
            p.catch(() => cache.delete(url));
            cache.set(url, p);
        }
        cache.get(url)
            .then((datos) => { host.innerHTML = cfg.render(datos, fila); })
            .catch((err) => {
                host.innerHTML = `<div class="rd-error"><i class="fa fa-exclamation-triangle"></i> ${esc(err.message || 'No se pudo cargar el detalle.')}
                    <button type="button" class="btn btn-sm rd-btn" data-rd-retry>Reintentar</button></div>`;
                host.querySelector('[data-rd-retry]')?.addEventListener('click', (ev) => {
                    ev.stopPropagation();
                    if (row.child.isShown()) { row.child.hide(); $tr.removeClass('shown'); }
                    alternarFila(cfg, dt, tr);
                });
            });
    }

    /* ---------- API pública ---------- */
    const botonFila = () => '<button type="button" class="btn btn-sm rp-act rp-act-view rec-expand rd-toggle" title="Ver detalle" aria-expanded="false" aria-label="Ver detalle"><i class="fa fa-chevron-down"></i></button>';

    window.KyoRowDetail = {
        esc, num, fmtQty, fmtMoney, fmtFecha, tonoEstado,
        ui: { pill, chip, vacio, cabecera, boton, kpis, seccion, tabla, avance, nota },

        /** HTML de la flecha de la fila. */
        botonFila,

        /** Antepone la flecha a los botones de acciones ya armados (renderAccionesGrid). */
        conFlecha(botonesHtml, id) {
            const apertura = '<div class="rp-row-actions" data-id="' + id + '">';
            return String(botonesHtml).replace(apertura, apertura + botonFila());
        },

        /** Columna de acciones estándar con la flecha de detalle como primer botón. */
        columnaAcciones(acciones, modulo) {
            return columnaGridAcciones(acciones, modulo || null, (id) => window.KyoRowDetail.conFlecha(renderAccionesGrid(id, acciones), id));
        },

        /** Engancha la flecha del tbody y deja listo el detalle del grid. Llamar en initComplete. */
        enlazar(cfg) {
            if (!caches.has(cfg.tabla)) caches.set(cfg.tabla, new Map());
            $(cfg.tabla + ' tbody').off('click.rowdet').on('click.rowdet', '.rd-toggle', function (e) {
                e.stopPropagation();
                const dt = cfg.grid();
                if (dt) alternarFila(cfg, dt, $(this).closest('tr')[0]);
            });
            // cada vez que el grid se redibuja (recarga, página, filtro) se descartan los detalles guardados: pudieron cambiar
            $(cfg.tabla).off('draw.dt.rowdet').on('draw.dt.rowdet', () => caches.get(cfg.tabla).clear());
        },

        /** Descarta los detalles guardados de un grid (o de todos). */
        olvidar(tabla) {
            if (tabla) caches.get(tabla)?.clear(); else caches.forEach((c) => c.clear());
        }
    };
})();
