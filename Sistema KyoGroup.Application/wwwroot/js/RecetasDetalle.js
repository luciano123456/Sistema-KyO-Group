/********************  RecetasDetalle.js  ********************
 * Fila desplegable del listado de Recetas: al tocar la flecha de la fila se ve la receta
 * por dentro (insumos, subrecetas y, dentro de cada subreceta, sus propios insumos y subrecetas).
 * Datos: GET /Recetas/Detalle?id=...
 * La mecánica de la fila (flecha, carga, ancho, árbol) está en site-row-detail.js; acá solo el armado del panel.
 *
 * Uso (Recetas.js):  RecetaDetalle.boton()  -> HTML de la flecha para la columna de acciones
 *                    RecetaDetalle.enlazar('#grd_Recetas', () => gridRecetas)
 ****************************************************************/
(function () {
    'use strict';

    const { esc, num, fmtQty, fmtMoney } = window.KyoRowDetail;

    /* ---------- HTML ---------- */
    const lineaVacia = (txt) => `<div class="rd-empty"><i class="fa fa-info-circle"></i> ${esc(txt)}</div>`;

    // mini barra con lo que pesa la línea sobre el costo (total = base de la comparación)
    function barraPeso(valor, total) {
        const p = total > 0 ? Math.max(0, Math.min(100, (num(valor) / total) * 100)) : 0;
        return `<span class="rd-peso" title="${p.toFixed(1).replace('.', ',')}% del costo"><span style="width:${p.toFixed(1)}%"></span></span>`;
    }

    function tablaInsumos(lista, compacta, totalBase) {
        if (!lista || !lista.length) return '';
        const total = totalBase ?? lista.reduce((a, l) => a + num(l.SubTotal), 0);
        const filas = lista.map((l) => {
            const sinPrecio = num(l.CostoUnitario) === 0;
            return `<tr class="${sinPrecio ? 'rd-row-warn' : ''}">
                <td class="rd-c-nombre"><span class="rd-nombre">${esc(l.Nombre)}</span>${l.Sku ? `<span class="rd-sku">${esc(l.Sku)}</span>` : ''}</td>
                <td class="rd-num"><span class="rd-qty">${fmtQty(l.Cantidad)}</span> <span class="rd-um">${esc(l.Unidad)}</span></td>
                <td class="rd-num">${sinPrecio ? '<span class="rd-pill rd-pill-warn" title="El insumo todavía no tiene precio cargado"><i class="fa fa-exclamation-triangle"></i> sin precio</span>' : fmtMoney(l.CostoUnitario)}</td>
                <td class="rd-num rd-c-sub"><span class="rd-strong">${fmtMoney(l.SubTotal)}</span>${barraPeso(l.SubTotal, total)}</td>
            </tr>`;
        }).join('');
        return `<table class="rd-table${compacta ? ' rd-table-sm' : ''}">
            <thead><tr><th>Insumo</th><th class="rd-num">Cantidad</th><th class="rd-num">Costo unit.</th><th class="rd-num">Subtotal</th></tr></thead>
            <tbody>${filas}</tbody></table>`;
    }

    function nodoSub(s, nivel, totalBase) {
        const insumos = s.Insumos || [];
        const hijas = s.Subrecetas || [];
        const tieneCuerpo = insumos.length > 0 || hijas.length > 0;
        // lo que pesa cada línea de adentro se mide contra lo que suma esta subreceta
        const base = insumos.reduce((a, l) => a + num(l.SubTotal), 0) + hijas.reduce((a, h) => a + num(h.SubTotal), 0);
        const cuerpo = !tieneCuerpo
            ? ''
            : `<div class="rd-sub-body" hidden>
                    ${s.Ciclo ? lineaVacia('Esta subreceta se contiene a sí misma (ciclo): no se sigue bajando.') : ''}
                    ${tablaInsumos(insumos, true, base)}
                    ${hijas.map((h) => nodoSub(h, nivel + 1, base)).join('')}
               </div>`;
        const meta = [];
        if (s.Rinde) meta.push(`rinde ${fmtQty(s.Rinde)} ${esc(s.Unidad)}`);
        return `<div class="rd-sub" data-nivel="${nivel}">
            <div class="rd-sub-row${tieneCuerpo ? ' rd-sub-click' : ''}" ${tieneCuerpo ? 'role="button" tabindex="0" aria-expanded="false"' : ''}>
                <span class="rd-caret">${tieneCuerpo ? '<i class="fa fa-chevron-right"></i>' : '<i class="fa fa-circle-o"></i>'}</span>
                <span class="rd-sub-name"><span class="rd-nombre">${esc(s.Nombre)}</span>${s.Sku ? `<span class="rd-sku">${esc(s.Sku)}</span>` : ''}
                    ${meta.length ? `<span class="rd-meta">${meta.join(' · ')}</span>` : ''}
                    ${!tieneCuerpo ? '<span class="rd-pill rd-pill-warn" title="Esta subreceta no tiene ingredientes cargados">vacía</span>' : ''}</span>
                <span class="rd-num rd-sub-qty">${fmtQty(s.Cantidad)} <span class="rd-um">${esc(s.Unidad)}</span></span>
                <span class="rd-num rd-sub-cu">${fmtMoney(s.CostoUnitario)}</span>
                <span class="rd-num rd-sub-total"><span class="rd-strong">${fmtMoney(s.SubTotal)}</span>${barraPeso(s.SubTotal, totalBase)}</span>
            </div>
            ${cuerpo}
        </div>`;
    }

    function html(d) {
        const costoIns = num(d.CostoInsumos);
        const costoSub = num(d.CostoSubRecetas);
        const total = costoIns + costoSub;
        const pIns = total > 0 ? Math.round((costoIns / total) * 100) : 0;
        const pSub = total > 0 ? 100 - pIns : 0;
        const ins = d.Insumos || [];
        const subs = d.Subrecetas || [];

        const chips = [];
        if (d.Categoria) chips.push(`<span class="rd-chip"><i class="fa fa-tag"></i> ${esc(d.Categoria)}</span>`);
        if (d.UnidadNegocio) chips.push(`<span class="rd-chip"><i class="fa fa-building-o"></i> ${esc(d.UnidadNegocio)}</span>`);
        chips.push(`<span class="rd-chip"><i class="fa fa-balance-scale"></i> Rinde ${fmtQty(d.Rendimiento ?? 1)} ${esc(d.Unidad)}</span>`);

        return `<div class="rd">
            <div class="rd-head">
                <div class="rd-title">
                    <span class="rd-title-ico"><i class="fa fa-cutlery"></i></span>
                    <div>
                        <div class="rd-title-name">${esc(d.Descripcion)} <span class="rd-sku">${esc(d.Sku)}</span></div>
                        <div class="rd-chips">${chips.join('')}</div>
                    </div>
                </div>
                <div class="rd-head-actions">
                    <button type="button" class="btn btn-sm rd-btn" data-rd="expandir"><i class="fa fa-expand"></i> Abrir todo</button>
                    <button type="button" class="btn btn-sm rd-btn" data-rd="contraer"><i class="fa fa-compress"></i> Cerrar todo</button>
                    <button type="button" class="btn btn-sm rd-btn rd-btn-primary" data-rd-href="/Recetas/NuevoModif/${d.Id}"><i class="fa fa-pencil-square-o"></i> Editar receta</button>
                </div>
            </div>

            <div class="rd-kpis">
                <div class="rd-kpi"><span class="rd-kpi-ico rd-ico-ins"><i class="fa fa-shopping-basket"></i></span><div class="rd-kpi-t"><span class="rd-kpi-l">Costo insumos</span><span class="rd-kpi-v">${fmtMoney(costoIns)}</span></div></div>
                <div class="rd-kpi"><span class="rd-kpi-ico rd-ico-sub"><i class="fa fa-sitemap"></i></span><div class="rd-kpi-t"><span class="rd-kpi-l">Costo subrecetas</span><span class="rd-kpi-v">${fmtMoney(costoSub)}</span></div></div>
                <div class="rd-kpi rd-kpi-main"><span class="rd-kpi-ico"><i class="fa fa-usd"></i></span><div class="rd-kpi-t"><span class="rd-kpi-l">Costo unitario</span><span class="rd-kpi-v">${fmtMoney(d.CostoUnitario)}</span></div></div>
                <div class="rd-kpi"><span class="rd-kpi-ico rd-ico-por"><i class="fa fa-pie-chart"></i></span><div class="rd-kpi-t"><span class="rd-kpi-l">Costo porción</span><span class="rd-kpi-v">${fmtMoney(d.CostoPorcion)}</span></div></div>
                <div class="rd-kpi rd-kpi-bar"><div class="rd-kpi-t">
                    <span class="rd-kpi-l">Composición del costo</span>
                    ${total > 0
                        ? `<div class="rd-bar" title="Insumos ${pIns}% · Subrecetas ${pSub}%">
                               <span class="rd-bar-ins" style="width:${pIns}%"></span><span class="rd-bar-sub" style="width:${pSub}%"></span>
                           </div>
                           <span class="rd-bar-leg"><i class="rd-dot rd-dot-ins"></i> Insumos ${pIns}% <i class="rd-dot rd-dot-sub"></i> Subrecetas ${pSub}%</span>`
                        : '<span class="rd-bar-leg">Sin costos cargados todavía</span>'}
                </div></div>
            </div>

            <div class="rd-cols">
                <section class="rd-sec">
                    <h6 class="rd-sec-title"><i class="fa fa-shopping-basket"></i> Insumos <span class="rd-count">${ins.length}</span></h6>
                    ${ins.length ? tablaInsumos(ins, false, total) : lineaVacia('Esta receta no lleva insumos directos.')}
                </section>
                <section class="rd-sec">
                    <h6 class="rd-sec-title"><i class="fa fa-sitemap"></i> Subrecetas <span class="rd-count">${subs.length}</span></h6>
                    ${subs.length
                        ? `<div class="rd-sub-head"><span></span><span>Subreceta</span><span class="rd-num">Cantidad</span><span class="rd-num">Costo unit.</span><span class="rd-num">Subtotal</span></div>
                           <div class="rd-subs">${subs.map((s) => nodoSub(s, 0, total)).join('')}</div>
                           <div class="rd-hint"><i class="fa fa-hand-pointer-o"></i> Tocá una subreceta para ver qué lleva adentro.</div>`
                        : lineaVacia('Esta receta no lleva subrecetas.')}
                </section>
            </div>
        </div>`;
    }

    window.RecetaDetalle = {
        /** HTML de la flecha (va como primer botón de la columna de acciones). */
        boton: () => window.KyoRowDetail.botonFila(),

        /** Engancha el detalle desplegable al grid de Recetas (llamar en initComplete). */
        enlazar(selector, getGrid) {
            window.KyoRowDetail.enlazar({
                tabla: selector,
                grid: getGrid,
                url: (fila) => '/Recetas/Detalle?id=' + encodeURIComponent(fila.Id),
                render: (d) => html(d),
                cargando: 'Cargando receta…'
            });
        },

        /** Descarta los detalles guardados (por ejemplo después de editar). */
        olvidar() { window.KyoRowDetail.olvidar(); }
    };
})();
