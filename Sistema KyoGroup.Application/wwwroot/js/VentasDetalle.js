(function () {
    'use strict';
    const C = window.VentasCore, root = document.getElementById('vxDetail');
    if (!C || !root) return;
    const state = document.getElementById('vxDetailState'), content = document.getElementById('vxDetailContent');
    const text = (id, value) => { document.getElementById(id).textContent = value; };
    const entries = values => Object.entries(values).map(([label, value]) => `<div><dt>${C.esc(label)}</dt><dd>${C.esc(value ?? '—')}</dd></div>`).join('');
    document.addEventListener('DOMContentLoaded', async () => {
        const id = Number(root.dataset.id || 0);
        if (!id) { C.state(state, 'error', 'No encontramos esta venta.'); return; }
        C.state(state, 'loading', 'Cargando el detalle de la venta…');
        try {
            const d = await C.get('/Ventas/ObtenerOperacion?' + C.query({ id }));
            state.hidden = true; content.classList.remove('d-none');
            text('vxDetailSubtitle', `${d.IdVenta} · ${C.date(d.Fecha)} · ${d.LocalNombre}`);
            text('dTotal', C.money(d.Total)); text('dStatus', d.Anulada ? 'Anulada' : d.EsNotaCredito ? 'Nota de crédito' : 'Activa');
            text('dCobrado', C.money(d.ImporteCobrado)); text('dDifference', `Diferencia ${C.money(Number(d.Total || 0) - Number(d.ImporteCobrado || 0))}`);
            text('dSubtotal', C.money(d.Subtotal)); text('dDiscount', `Descuento ${C.money(d.Descuento)}`);
            text('dCubiertos', Number(d.Cubiertos || 0).toLocaleString('es-AR')); text('dChannel', `${d.Canal || 'Sin canal'} · ${d.Turno || 'Sin turno'}`);
            document.getElementById('dOperation').innerHTML = entries({ 'N° de venta': d.IdVenta, 'Fecha y hora': new Date(d.Fecha).toLocaleString('es-AR'), Local: d.LocalNombre, Canal: d.Canal, Turno: d.Turno, Mesa: d.Mesa, Concepto: d.Concepto, 'Forma de pago (como figura en el Excel)': d.FormaPagoOriginal, 'Archivo de carga': `N° ${d.IdImportacion}` });
            document.getElementById('dFiscal').innerHTML = entries({ Cliente: d.Cliente, Mozo: d.Mozo, 'Razón social': d.RazonSocial, Documento: d.NumeroDocumento, 'Tipo comprobante': d.TipoComprobante, 'Nº comprobante': d.NroComp });
            const payments = d.Pagos || [];
            document.getElementById('dPayments').innerHTML = payments.length ? payments.map(x => `<tr><td>${C.esc(x.Medio)}</td><td>${C.esc(x.Moneda)}</td><td class="text-end">${C.money(x.Importe)}</td></tr>`).join('') : '<tr><td colspan="3"><div class="vx-state-inline">No hay detalle de pagos para esta venta.</div></td></tr>';
            const del = document.getElementById('vxDetailDelete');
            del.hidden = false;
            del.addEventListener('click', async () => {
                const ok = await window.confirmarModal(
                    `¿Eliminar la venta ${d.IdVenta}? Se borran sus pagos y avisos. El archivo sigue cargado con el resto de sus ventas. Si volvés a cargar ese mismo Excel con «Reemplazar», la venta vuelve a aparecer.`,
                    { title: 'Eliminar venta', okText: 'Sí, eliminar' });
                if (!ok) return;
                del.disabled = true;
                try {
                    await C.get('/Ventas/EliminarOperacion?' + C.query({ id }), { method: 'DELETE' });
                    // La venta ya no existe: se vuelve a la lista con un aviso.
                    sessionStorage.setItem('kyo.ventas.aviso', 'La venta se eliminó.');
                    window.location.href = '/Ventas/Operaciones';
                } catch (err) {
                    del.disabled = false;
                    window.KyoToast?.show('error', err.message || 'No se pudo eliminar la venta.');
                }
            });
        } catch (e) { C.state(state, 'error', e.message || 'No se pudo cargar la operación.'); }
    });
})();
