/********************  ComprasDetalle.js  ********************
 * Fila desplegable del listado de Compras: qué se recibió, a qué precio y con qué descuentos.
 * Datos: GET /Compras/EditarInfo?id=...  (VMCompra con sus ComprasInsumos).
 * Proveedor, local, pagos y estado salen de la propia fila del grid.
 *
 * Uso (Compras.js):  KyoRowDetail.columnaAcciones({...})   en la columna de acciones
 *                    CompraDetalle.enlazar('#grd_Compras', () => gridCompras)
 ****************************************************************/
(function () {
    'use strict';

    const { esc, num, fmtQty, fmtMoney, fmtFecha, ui } = window.KyoRowDetail;

    const TONO_PAGO = { Pagada: 'ok', Parcial: 'warn', Pendiente: 'bad', 'Sin cargo': 'neutral' };

    // diferencia entre lo facturado y el precio de lista: más caro = rojo, más barato = verde
    function celdaDiferencia(l) {
        const dif = num(l.Diferencia);
        if (Math.abs(dif) < 0.005) return '<span class="rd-dif-cero">—</span>';
        return `<span class="${dif > 0 ? 'rd-dif-mas' : 'rd-dif-menos'}">${dif > 0 ? '+' : ''}${fmtMoney(dif)}</span>`;
    }

    // opts.sinEditar: oculta el botón "Editar compra" (lo usa el visor de Cuenta Corriente, que trae su propio botón)
    function html(d, fila, opts) {
        const f = fila || {};
        const o = opts || {};
        const lineas = d.ComprasInsumos || [];
        const subtotal = num(d.Subtotal);
        const descuentos = num(d.Descuentos);
        const final = num(d.SubtotalFinal);
        const pagado = num(f.Pagado);
        const pendiente = num(f.Pendiente);
        const hayDesc = lineas.some((l) => num(l.PorcDescuento) > 0 || num(l.DescuentoTotal) > 0);
        const hayOc = lineas.some((l) => num(l.CantidadPedidaOc) > 0);

        const acciones = o.sinEditar ? [] : [ui.boton({ texto: 'Editar compra', icono: 'pencil-square-o', href: '/Compras/NuevoModif/' + d.Id, primario: true })];
        const idOc = num(d.IdOrdenCompra) || num(f.OrdenCompra);
        if (idOc > 0) acciones.unshift(ui.boton({ texto: 'Ver orden #' + idOc, icono: 'file-text-o', href: '/OrdenesCompras/NuevoModif/' + idOc }));

        const nroFac = (d.NroFactura || f.NroFactura || '').toString().trim();
        const tipoFac = (d.TipoFactura || f.TipoFactura || '').toString().trim();
        const labelFac = nroFac
            ? (tipoFac ? `${tipoFac} ${nroFac}` : nroFac)
            : '';

        const chips = [
            ui.chip('truck', f.Proveedor),
            ui.chip('map-marker', f.Local),
            ui.chip('building-o', f.UnidadNegocio),
            ui.chip('calendar', fmtFecha(d.Fecha || f.Fecha)),
            labelFac ? ui.chip('file-text-o', labelFac) : '',
            f.EstadoPago ? ui.pill(f.EstadoPago, TONO_PAGO[f.EstadoPago] || 'neutral') : ''
        ];

        const tituloCompra = nroFac ? 'Factura' : 'Compra';
        const etiquetaCompra = nroFac || ('#' + d.Id);

        const cols = [
            {
                t: 'Insumo', celda: (l) => `<span class="rd-nombre">${esc(l.Nombre)}</span>${l.Sku ? `<span class="rd-sku">${esc(l.Sku)}</span>` : ''}`
            },
            {
                t: 'Recibido', num: true, celda: (l) => {
                    const ped = num(l.CantidadPedidaOc);
                    return `<span class="rd-qty">${fmtQty(l.Cantidad)}</span>${hayOc && ped > 0 ? `<span class="rd-sub-txt">de ${fmtQty(ped)} pedidos</span>` : ''}`;
                }
            },
            { t: 'Precio lista', num: true, celda: (l) => fmtMoney(l.PrecioLista) },
            { t: 'Precio factura', num: true, celda: (l) => num(l.PrecioFactura) ? fmtMoney(l.PrecioFactura) : '<span class="rd-um">—</span>' },
            { t: 'Diferencia', num: true, celda: celdaDiferencia }
        ];
        if (hayDesc) {
            cols.push({
                t: 'Descuento', num: true, celda: (l) => {
                    const p = num(l.PorcDescuento);
                    const t = num(l.DescuentoTotal);
                    if (!p && !t) return '<span class="rd-um">—</span>';
                    return `${p ? `<span class="rd-strong">${fmtQty(p)}%</span>` : ''}${t ? `<span class="rd-sub-txt">${fmtMoney(t)}</span>` : ''}`;
                }
            });
        }
        cols.push({ t: 'Precio final', num: true, celda: (l) => fmtMoney(l.PrecioFinal) });
        cols.push({ t: 'Subtotal', num: true, celda: (l) => `<span class="rd-strong">${fmtMoney(l.SubtotalFinal)}</span>` });
        if (hayOc) cols.push({ t: 'Línea en la orden', celda: (l) => l.EstadoOcNombre ? ui.pill(l.EstadoOcNombre) : '<span class="rd-um">—</span>' });

        return `<div class="rd">
            ${ui.cabecera({ icono: 'shopping-cart', titulo: tituloCompra, etiqueta: etiquetaCompra, chips, acciones })}
            ${ui.kpis([
                { icono: 'usd', etiqueta: 'Subtotal final', valor: fmtMoney(final), principal: true },
                { icono: 'list-alt', etiqueta: 'Subtotal', valor: fmtMoney(subtotal), tono: 'ins' },
                { icono: 'percent', etiqueta: 'Descuentos', valor: fmtMoney(descuentos), tono: 'por' },
                { icono: 'check-circle', etiqueta: 'Pagado', valor: `<span class="rd-ok">${fmtMoney(pagado)}</span>`, tono: 'ok' },
                { icono: 'clock-o', etiqueta: 'Pendiente', valor: `<span class="${pendiente > 0 ? 'rd-bad' : ''}">${fmtMoney(pendiente)}</span>`, tono: pendiente > 0 ? 'bad' : 'ok' }
            ])}
            ${ui.seccion({
                icono: 'list-ul', titulo: 'Insumos recibidos', cantidad: lineas.length,
                contenido: lineas.length ? ui.tabla(cols, lineas) : ui.vacio('Esta compra no tiene insumos cargados.')
            })}
            ${ui.nota(d.NotaInterna)}
        </div>`;
    }

    window.CompraDetalle = {
        /** HTML del panel de una compra: render(datos de /Compras/EditarInfo, fila de /Compras/Lista, opciones). */
        render: html,
        enlazar(selector, getGrid) {
            window.KyoRowDetail.enlazar({
                tabla: selector,
                grid: getGrid,
                url: (fila) => '/Compras/EditarInfo?id=' + encodeURIComponent(fila.Id),
                render: html,
                cargando: 'Cargando compra…'
            });
        }
    };
})();
