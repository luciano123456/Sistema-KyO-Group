/********************  PedidosDetalle.js  ********************
 * Fila desplegable del listado de Pedidos: las líneas del pedido agrupadas por proveedor.
 * Datos: GET /Pedidos/Obtener?id=...  (PedidoDetalleDto con sus Lineas).
 *
 * Uso (Pedidos.js):  KyoRowDetail.columnaAcciones({...})   en la columna de acciones
 *                    PedidoDetalle.enlazar('#grd_Pedidos', () => grid)
 ****************************************************************/
(function () {
    'use strict';

    const { esc, num, fmtQty, fmtMoney, fmtFecha, ui } = window.KyoRowDetail;

    const ICONO_TIPO = { Insumo: 'shopping-basket', Receta: 'cutlery', SubReceta: 'sitemap' };
    const ETIQUETA_TIPO = { Insumo: 'Insumo', Receta: 'Receta', SubReceta: 'Subreceta' };
    const subtotalLinea = (l) => Math.round(num(l.Cantidad) * num(l.PrecioUnitario) * 100) / 100;

    function tablaLineas(lineas) {
        const hayStock = lineas.some((l) => l.Stock !== null && l.Stock !== undefined || l.ConsumoTeorico !== null && l.ConsumoTeorico !== undefined);
        const hayPedidoLocal = lineas.some((l) => l.CantidadPedidoLocal !== null && l.CantidadPedidoLocal !== undefined);
        const cols = [
            {
                t: 'Ítem', celda: (l) => {
                    const detalle = [l.Marca, l.Presentacion].filter(Boolean).map(esc).join(' · ');
                    const motivo = l.MotivoAjuste ? `<span class="rd-sub-txt"><i class="fa fa-commenting-o"></i> ${esc(l.MotivoAjuste)}</span>` : '';
                    return `<span class="rd-tipo" title="${esc(ETIQUETA_TIPO[l.Tipo] || l.Tipo)}"><i class="fa fa-${ICONO_TIPO[l.Tipo] || 'cube'}"></i></span><span class="rd-nombre">${esc(l.Insumo)}</span>${l.Sku ? `<span class="rd-sku">${esc(l.Sku)}</span>` : ''}${detalle ? `<span class="rd-sub-txt">${detalle}</span>` : ''}${l.Observaciones ? `<span class="rd-sub-txt"><i class="fa fa-sticky-note-o"></i> ${esc(l.Observaciones)}</span>` : ''}${motivo}`;
                }
            },
            { t: 'A pedir (Compras)', num: true, celda: (l) => `<span class="rd-qty">${fmtQty(l.Cantidad)}</span>${l.UnidadMedida ? ` <span class="rd-um">${esc(l.UnidadMedida)}</span>` : ''}` },
            { t: 'Precio por presentación', num: true, celda: (l) => num(l.PrecioUnitario) === 0 ? '<span class="rd-pill rd-pill-warn" title="Sin precio"><i class="fa fa-exclamation-triangle"></i> sin precio</span>' : fmtMoney(l.PrecioUnitario) },
            { t: 'Subtotal', num: true, celda: (l) => `<span class="rd-strong">${fmtMoney(subtotalLinea(l))}</span>` },
            { t: 'Entrega', celda: (l) => l.DiaEntrega ? esc(l.DiaEntrega) : '<span class="rd-um">—</span>' }
        ];
        if (hayPedidoLocal) {
            cols.splice(1, 0, {
                t: 'Pedido local', num: true,
                celda: (l) => l.CantidadPedidoLocal === null || l.CantidadPedidoLocal === undefined
                    ? '<span class="rd-um">—</span>'
                    : `<span class="rd-strong">${fmtQty(l.CantidadPedidoLocal)}</span>`
            });
        }
        if (hayStock) {
            cols.push({ t: 'Stock del local', num: true, celda: (l) => l.Stock === null || l.Stock === undefined ? '<span class="rd-um">—</span>' : `<span class="rd-strong">${fmtQty(l.Stock)}</span>` });
            cols.push({ t: 'Consumo teórico', num: true, celda: (l) => l.ConsumoTeorico === null || l.ConsumoTeorico === undefined ? '<span class="rd-um">—</span>' : fmtQty(l.ConsumoTeorico) });
            cols.push({ t: 'Sugerido', num: true, celda: (l) => l.CantidadSugerida === null || l.CantidadSugerida === undefined ? '<span class="rd-um">—</span>' : fmtQty(l.CantidadSugerida) });
        }
        cols.push({ t: 'Estado', celda: (l) => ui.pill(l.EstadoLinea) });
        return ui.tabla(cols, lineas, {
            claseFila: (l) => {
                const clases = [];
                if (num(l.PrecioUnitario) === 0) clases.push('rd-row-warn');
                if (l.CantidadPedidoLocal != null && Math.abs(num(l.Cantidad) - num(l.CantidadPedidoLocal)) > 0.0001)
                    clases.push('rd-row-ajustado');
                return clases.join(' ');
            }
        });
    }

    function html(d) {
        const lineas = d.Lineas || [];
        const neto = num(d.Total);
        const iva = num(d.IvaPorcentaje);
        const montoIva = Math.round(neto * iva) / 100;

        // un bloque por proveedor (los sin proveedor van al final)
        const grupos = new Map();
        lineas.forEach((l) => {
            const k = l.Proveedor || '';
            if (!grupos.has(k)) grupos.set(k, []);
            grupos.get(k).push(l);
        });
        const orden = [...grupos.keys()].sort((a, b) => (a === '' ? 1 : b === '' ? -1 : a.localeCompare(b, 'es')));

        const bloques = orden.map((k) => {
            const ls = grupos.get(k);
            const sub = ls.reduce((a, l) => a + subtotalLinea(l), 0);
            return `<section class="rd-sec">
                <div class="rd-grupo-head">
                    <div class="rd-grupo-name"><i class="fa fa-truck"></i> ${k ? esc(k) : 'Sin proveedor asignado'} <span class="rd-count">${ls.length}</span></div>
                    <div class="rd-grupo-total">${fmtMoney(sub)}</div>
                </div>
                ${tablaLineas(ls)}
            </section>`;
        }).join('');

        const chips = [
            ui.chip('map-marker', d.Local),
            ui.chip('calendar', fmtFecha(d.Fecha)),
            ui.chip('clock-o', d.DiasCubiertos ? 'Cubre ' + d.DiasCubiertos + (num(d.DiasCubiertos) === 1 ? ' día' : ' días') : ''),
            d.Estado ? ui.pill(d.Estado) : ''
        ];

        return `<div class="rd">
            ${ui.cabecera({
                icono: 'clipboard', titulo: 'Pedido', etiqueta: '#' + d.Id, chips,
                acciones: [ui.boton({ texto: 'Abrir pedido', icono: 'pencil-square-o', href: '/Pedidos/Editor/' + d.Id, primario: true })]
            })}
            ${ui.kpis([
                { icono: 'usd', etiqueta: 'Total con IVA', valor: fmtMoney(neto + montoIva), principal: true, pie: `Neto ${fmtMoney(neto)}` },
                { icono: 'percent', etiqueta: 'IVA ' + fmtQty(iva) + '%', valor: fmtMoney(montoIva), tono: 'por' },
                { icono: 'list-ul', etiqueta: 'Líneas', valor: String(lineas.length), tono: 'ins' },
                { icono: 'truck', etiqueta: 'Proveedores', valor: String(orden.filter((k) => k !== '').length), tono: 'sub', pie: grupos.has('') ? 'Hay líneas sin proveedor' : '' }
            ])}
            ${lineas.length ? `<div class="rd-grupos">${bloques}</div>` : ui.vacio('Este pedido no tiene líneas.')}
            ${ui.nota(d.Nota)}
        </div>`;
    }

    window.PedidoDetalle = {
        enlazar(selector, getGrid) {
            window.KyoRowDetail.enlazar({
                tabla: selector,
                grid: getGrid,
                url: (fila) => '/Pedidos/Obtener?id=' + encodeURIComponent(fila.Id),
                render: html,
                cargando: 'Cargando pedido…'
            });
        }
    };
})();
