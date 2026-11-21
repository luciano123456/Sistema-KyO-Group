/********************  OrdenesCompraDetalle.js  ********************
 * Fila desplegable del listado de Órdenes de compra: qué se pidió, cuánto llegó y a qué precio.
 * Datos: GET /OrdenesCompras/EditarInfo?id=...  (OrdenCompra + OrdenesComprasInsumos + ResumenCompras)
 *
 * Uso (OrdenesCompra.js):  KyoRowDetail.columnaAcciones({...})   en la columna de acciones
 *                          OrdenCompraDetalle.enlazar('#grd_OrdenesCompra', () => gridOrdenes)
 ****************************************************************/
(function () {
    'use strict';

    const { esc, num, fmtQty, fmtMoney, fmtFecha, ui } = window.KyoRowDetail;

    function html(d) {
        const oc = d.OrdenCompra || {};
        const lineas = d.ResumenCompras && d.ResumenCompras.length ? d.ResumenCompras : (d.OrdenesComprasInsumos || []);
        const notasLinea = new Map((d.OrdenesComprasInsumos || []).map((l) => [l.Id, l.NotaInterna]));
        const hayCompras = num(oc.CantCompras) > 0 || lineas.some((l) => num(l.CantidadRecibidaCompras) > 0);

        // avance de la entrega: promedio del avance de cada línea (cada una topeada en 100%)
        const avanceDe = (l) => {
            const ped = num(l.CantidadPedidaOc ?? l.CantidadPedida);
            const ent = num(l.CantidadEntregadaOc ?? l.CantidadEntregada);
            return ped > 0 ? Math.min(100, (ent / ped) * 100) : 0;
        };
        const avanceTotal = lineas.length ? lineas.reduce((a, l) => a + avanceDe(l), 0) / lineas.length : 0;
        const sinCosto = lineas.filter((l) => num(l.PrecioLista) === 0).length;

        const acciones = [ui.boton({ texto: 'Editar orden', icono: 'pencil-square-o', href: '/OrdenesCompras/NuevoModif/' + oc.Id, primario: true })];
        if (oc.IdCompraPrimera) acciones.unshift(ui.boton({ texto: 'Ver compra', icono: 'shopping-cart', href: '/Compras/NuevoModif/' + oc.IdCompraPrimera }));

        const chips = [
            ui.chip('truck', oc.Proveedor),
            ui.chip('map-marker', oc.Local),
            ui.chip('building-o', oc.UnidadNegocio),
            ui.chip('calendar', oc.FechaEmision ? 'Emitida ' + fmtFecha(oc.FechaEmision) : ''),
            ui.chip('calendar-check-o', oc.FechaEntrega ? 'Entrega ' + fmtFecha(oc.FechaEntrega) : ''),
            oc.Estado ? ui.pill(oc.Estado) : ''
        ];

        const cols = [
            { t: 'Insumo', celda: (l) => `<span class="rd-nombre">${esc(l.Nombre)}</span>${l.Sku ? `<span class="rd-sku">${esc(l.Sku)}</span>` : ''}${notasLinea.get(l.Id) ? `<span class="rd-sub-txt"><i class="fa fa-sticky-note-o"></i> ${esc(notasLinea.get(l.Id))}</span>` : ''}` },
            { t: 'Pedido', num: true, celda: (l) => fmtQty(l.CantidadPedidaOc ?? l.CantidadPedida) },
            { t: 'Entregado', num: true, celda: (l) => fmtQty(l.CantidadEntregadaOc ?? l.CantidadEntregada) },
            { t: 'Pendiente', num: true, celda: (l) => { const p = num(l.CantidadPendienteOc ?? l.CantidadRestante); return p > 0 ? `<span class="rd-strong">${fmtQty(p)}</span>` : '<span class="rd-um">—</span>'; } },
            { t: 'Avance', celda: (l) => ui.avance(avanceDe(l)) },
            { t: 'Precio lista', num: true, celda: (l) => num(l.PrecioLista) === 0 ? '<span class="rd-pill rd-pill-warn" title="Sin precio de lista"><i class="fa fa-exclamation-triangle"></i> sin precio</span>' : fmtMoney(l.PrecioLista) }
        ];
        if (hayCompras) {
            cols.push({
                t: 'Precio compra', num: true, celda: (l) => {
                    const pc = num(l.PrecioCompra);
                    if (!pc) return '<span class="rd-um">—</span>';
                    const dif = pc - num(l.PrecioLista);
                    const cls = Math.abs(dif) < 0.005 ? 'rd-dif-cero' : dif > 0 ? 'rd-dif-mas' : 'rd-dif-menos';
                    const signo = dif > 0 ? '+' : '';
                    return `${fmtMoney(pc)}<span class="rd-sub-txt ${cls}">${Math.abs(dif) < 0.005 ? 'igual a la lista' : signo + fmtMoney(dif) + ' vs lista'}</span>`;
                }
            });
        }
        cols.push({ t: 'Subtotal', num: true, celda: (l) => `<span class="rd-strong">${fmtMoney(l.SubTotalOrden ?? l.SubTotal)}</span>` });
        cols.push({ t: 'Estado', celda: (l) => ui.pill(l.EstadoOcNombre || l.Estado) });

        return `<div class="rd">
            ${ui.cabecera({ icono: 'file-text-o', titulo: 'Orden de compra', etiqueta: '#' + oc.Id, chips, acciones })}
            ${ui.kpis([
                { icono: 'usd', etiqueta: 'Costo total', valor: fmtMoney(oc.CostoTotal), principal: true },
                { icono: 'shopping-basket', etiqueta: 'Insumos', valor: String(lineas.length), tono: 'ins', pie: sinCosto ? `${sinCosto} sin precio de lista` : '' },
                { icono: 'truck', etiqueta: 'Entrega', valor: avanceTotal.toFixed(0) + '%', tono: avanceTotal >= 100 ? 'ok' : 'por', pie: avanceTotal >= 100 ? 'Completa' : avanceTotal > 0 ? 'Parcial' : 'Sin entregas' },
                { icono: 'shopping-cart', etiqueta: 'Compras asociadas', valor: String(num(oc.CantCompras)), tono: 'sub' }
            ])}
            ${ui.seccion({
                icono: 'list-ul', titulo: 'Insumos de la orden', cantidad: lineas.length,
                contenido: lineas.length ? ui.tabla(cols, lineas) : ui.vacio('Esta orden no tiene insumos cargados.')
            })}
            ${ui.nota(oc.NotaInterna)}
        </div>`;
    }

    window.OrdenCompraDetalle = {
        enlazar(selector, getGrid) {
            window.KyoRowDetail.enlazar({
                tabla: selector,
                grid: getGrid,
                url: (fila) => '/OrdenesCompras/EditarInfo?id=' + encodeURIComponent(fila.Id),
                render: html,
                cargando: 'Cargando orden de compra…'
            });
        }
    };
})();
