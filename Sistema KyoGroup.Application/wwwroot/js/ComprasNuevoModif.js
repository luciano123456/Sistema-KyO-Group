/********************  ComprasNuevoModif.js — FULL + COMPARATIVOS  ********************/
let detallesCompra = [];
let compraIdInicial = 0;
// modo "varias órdenes": /Compras/NuevoModif?lote=1 (se eligen las órdenes pendientes y se registran juntas)
const modoLoteOc = new URLSearchParams(window.location.search).get("lote") === "1";
let colaOc = [];
let colaIndex = 0;
let colaFiltro = "todas";
let colaCargando = false;

/* ===========================================================
   ID inicial de compra (traído por Razor)
   =========================================================== */
try {
    if (typeof CompraData === "number" || typeof CompraData === "string") {
        compraIdInicial = Number(CompraData) || 0;
    } else if (CompraData && typeof CompraData === "object") {
        compraIdInicial = Number(CompraData.Id ?? CompraData.id ?? 0) || 0;
    }
} catch {
    compraIdInicial = 0;
}

/* ===========================================================
   HELPERS FETCH + FORMATOS
   =========================================================== */
function authHeaders(extra = {}) {
    const t = (typeof token !== "undefined" && token) ? token : "";
    return t ? { "Authorization": "Bearer " + t, ...extra } : { ...extra };
}

async function fetchJson(url, options = {}) {
    const opts = { ...options, headers: authHeaders(options.headers || {}) };
    const r = await fetch(url, opts);

    if ((r.status === 401 || r.status === 403) && typeof advertenciaModal === "function") {
        advertenciaModal("Sesión expirada o sin permisos.");
    }

    if (!r.ok) throw new Error(await r.text().catch(() => "Error HTTP"));
    return await r.json();
}

const _num = v => Number(v ?? 0);

const fmtDec = v =>
    new Intl.NumberFormat("es-AR", { minimumFractionDigits: 0, maximumFractionDigits: 2 })
        .format(_num(v));

const fmtMoney = v =>
    "$" + new Intl.NumberFormat("es-AR", {
        minimumFractionDigits: 2,
        maximumFractionDigits: 2
    }).format(_num(v));

function formatDateShort(value) {
    if (!value) return "";
    try {
        const d = new Date(value);
        return d.toLocaleDateString("es-AR");
    } catch {
        return String(value);
    }
}

function formatearMiles(v) {
    let num = String(v).replace(/\D/g, '');
    if (!num) return "0";
    return num.replace(/\B(?=(\d{3})+(?!\d))/g, ".");
}

// formatearSinMiles → site.js (parseNumeroLoose)

// para evitar falsos positivos por decimales ($0,001)
function esCasiCero(n) {
    return Math.abs(_num(n)) < 0.005;
}

/* ===========================================================
   HELPER: seleccionar combos por ID (por si usás selects)
   =========================================================== */
function seleccionarCombo(selector, value) {
    const $sel = $(selector);
    if (!$sel.length || value == null) return;

    const valStr = String(value);

    if ($sel.data("select2")) {
        if ($sel.find(`option[value='${valStr}']`).length === 0) {
            const opt = new Option("", valStr, false, false);
            $sel.append(opt);
        }
        $sel.val(valStr).trigger("change");
    } else {
        $sel.val(valStr);
    }
}

/* ===========================================================
   DOCUMENT READY
   =========================================================== */
$(document).ready(async () => {
    try {
        initFechaCompra();
        initSelect2OC();
        hookDescuentosBlur();

        const duplicarId = typeof kyoQueryInt === 'function' ? kyoQueryInt('duplicar') : 0;

        if (modoLoteOc && !duplicarId && compraIdInicial === 0) {
            // varias órdenes a la vez
            document.body.classList.add("compras-modo-lote");
            wireColaOrdenes();
            await iniciarColaOrdenes();
        } else if (!duplicarId && typeof IdOrdenCompraInicial === "number" && IdOrdenCompraInicial > 0 && compraIdInicial === 0) {
            await seleccionarOCInicial(IdOrdenCompraInicial);
        }

        // Duplicar compra existente
        if (duplicarId > 0) {
            await cargarCompraExistente(duplicarId);
            aplicarModoDuplicarCompra();
        } else if (compraIdInicial > 0) {
            // Si vengo a EDITAR una compra
            await cargarCompraExistente(compraIdInicial);
        }

        wireDetalleEvents();
        initAdjuntos();
    } catch (e) {
        console.error(e);
    }
});

/* ===========================================================
   FECHA COMPRA
   =========================================================== */
function initFechaCompra() {
    const fc = document.getElementById("FechaCompra");
    if (!fc) return;

    if (!fc.value) {
        const hoy = new Date();
        const yyyy = hoy.getFullYear();
        const mm = String(hoy.getMonth() + 1).padStart(2, "0");
        const dd = String(hoy.getDate()).padStart(2, "0");
        fc.value = `${yyyy}-${mm}-${dd}`;
    }
}

/* ===========================================================
   CABECERA DESDE OC (para NUEVA compra)
   =========================================================== */
function setCabeceraDesdeOC(oc) {
    // IDs
    $("#IdUnidadNegocio").val(oc.IdUnidadNegocio);
    $("#IdLocal").val(oc.IdLocal);
    $("#IdProveedor").val(oc.IdProveedor);

    // Nombres visibles
    $("#UnidadNegocioNombre").val(oc.UnidadNegocio ?? "");
    $("#LocalNombre").val(oc.Local ?? "");
    $("#ProveedorNombre").val(oc.Proveedor ?? "");

    if (oc.NotaInterna && !$("#NotaInterna").val()) $("#NotaInterna").val(oc.NotaInterna);

    if (oc.FechaEmision) $("#FechaCompra").val(String(oc.FechaEmision).substring(0, 10));

    $("#tituloCompra").text(`Nueva Compra basada en OC #${oc.Id}`);
}

/* ===========================================================
   CABECERA DESDE OC (para EDITAR compra, NO tocar detalle)
   =========================================================== */
function setCabeceraDesdeOCEnEdicion(oc, compra) {
    if (!oc) return;

    // IDs (deben coincidir con la compra, pero garantizamos)
    $("#IdUnidadNegocio").val(oc.IdUnidadNegocio);
    $("#IdLocal").val(oc.IdLocal);
    $("#IdProveedor").val(oc.IdProveedor);

    // Nombres visibles
    $("#UnidadNegocioNombre").val(oc.UnidadNegocio ?? "");
    $("#LocalNombre").val(oc.Local ?? "");
    $("#ProveedorNombre").val(oc.Proveedor ?? "");

    // Nota: si la compra ya tiene nota, la respetamos.
    const notaCtrl = $("#NotaInterna");
    if (!notaCtrl.val() && oc.NotaInterna) {
        notaCtrl.val(oc.NotaInterna);
    }

    // NO tocamos FechaCompra ni título acá, esos vienen de la compra
}

/* ===========================================================
   SELECT2 ORDEN COMPRA
   =========================================================== */
function initSelect2OC() {
    const sel = $("#OrdenCompraSelect");

    sel.select2({
        width: "100%",
        placeholder: "Seleccionar una Orden Pendiente...",
        allowClear: true,
        ajax: {
            url: "/OrdenesCompras/ListaPendientes",
            dataType: "json",
            delay: 250,
            headers: authHeaders(),
            data: params => ({ term: params.term || "" }),
            processResults: data => ({
                results: (data || []).map(o => ({
                    id: o.Id,
                    text: `OC #${o.Id} - ${o.Proveedor || ""} - ${formatDateShort(o.FechaEmision)}`
                }))
            })
        }
    });

    sel.on("select2:select", async function (e) {
        const idOC = Number(e.params.data.id || 0);
        if (idOC > 0) await cargarDesdeOrdenCompra(idOC);
    });

    sel.on("select2:clear", function () {
        detallesCompra = [];
        actualizarEtiquetaOC(null);
        renderDetalleCompra();
        recalcularTotales();
        actualizarAcordeonComparativo();
    });
}

/* ===========================================================
   SELECCIONAR OC INICIAL (solo NUEVA compra)
   =========================================================== */
async function seleccionarOCInicial(idOC) {
    const sel = $("#OrdenCompraSelect");
    const resp = await fetchJson(`/OrdenesCompras/EditarInfo?id=${idOC}`, { headers: authHeaders() });

    const oc = resp.OrdenCompra;
    const text = `OC #${oc.Id} - ${oc.Proveedor} - ${formatDateShort(oc.FechaEmision)}`;

    const opt = new Option(text, oc.Id, true, true);
    sel.append(opt).trigger("change");

    await cargarDesdeOCCompleta(oc, resp.OrdenesComprasInsumos);
}

/* ===========================================================
   SOLO PARA EDICIÓN: setear OC + cabecera sin tocar detalle
   =========================================================== */
async function seleccionarOCEnEdicion(idOC, compra) {
    const sel = $("#OrdenCompraSelect");
    const valStr = String(idOC);

    try {
        const resp = await fetchJson(`/OrdenesCompras/EditarInfo?id=${idOC}`, {
            headers: authHeaders()
        });

        const oc = resp.OrdenCompra || {};
        const text = `OC #${oc.Id} - ${oc.Proveedor || ""} - ${formatDateShort(oc.FechaEmision)}`;

        // Agrego opción si no existe
        if (sel.find(`option[value='${valStr}']`).length === 0) {
            const opt = new Option(text, oc.Id, false, false);
            sel.append(opt);
        }

        // Seteo valor en select2 SIN disparar nuestra lógica de "select2:select"
        sel.val(valStr).trigger("change");

        actualizarEtiquetaOC(idOC);
        setCabeceraDesdeOCEnEdicion(oc, compra);
    } catch (e) {
        console.error(e);
        actualizarEtiquetaOC(idOC);
        // Fallback muy simple
        if (sel.find(`option[value='${valStr}']`).length === 0) {
            const opt = new Option(`OC #${idOC}`, idOC, false, false);
            sel.append(opt);
        }
        sel.val(valStr).trigger("change");
    }
}

/* ===========================================================
   CARGAR ORDEN COMPRA COMPLETA (NUEVA)
   =========================================================== */
async function cargarDesdeOrdenCompra(idOC) {
    try {
        const resp = await fetchJson(`/OrdenesCompras/EditarInfo?id=${idOC}`, {
            headers: authHeaders()
        });

        const oc = resp.OrdenCompra || {};
        const detArray = resp.OrdenesComprasInsumos || [];

        await cargarDesdeOCCompleta(oc, detArray);
    } catch (e) {
        console.error(e);
        advertenciaModal?.("Error cargando la Orden de Compra.");
    }
}

/* ===========================================================
   LÍNEAS DE COMPRA A PARTIR DE LAS LÍNEAS DE LA OC
   (recibirPendiente: precarga lo que falta recibir al precio de la orden)
   =========================================================== */
function lineasDesdeOC(detArray, recibirPendiente) {
    return (Array.isArray(detArray) ? detArray : []).map(d => {
        const pedida = _num(d.CantidadPedida ?? d.Cantidad ?? 0);
        const entregada = _num(d.CantidadEntregada ?? 0);
        const pendiente = pedida - entregada;

        const linea = {
            IdOrdenCompraInsumo: d.Id ?? 0,
            IdInsumo: d.IdInsumo,
            NombreInsumo: d.Nombre ?? d.Descripcion ?? ("#" + d.IdInsumo),
            Sku: d.Sku ?? null,

            CantPedida: pedida,
            CantPendienteOC: pendiente,
            CantRecibida: recibirPendiente ? Math.max(0, pendiente) : 0,

            PrecioListaOC: _num(d.PrecioLista),
            PrecioFactura: _num(d.PrecioLista),

            DifCant: 0,
            DifPrecio: 0,
            DifSubtotal: 0,

            Subtotal: 0,

            EstadoId: 1,
            EstadoNombre: "Pendiente",
            EstadoManual: false,

            IdProveedorLista: _num(d.IdProveedorLista ?? 0)
        };

        recalcularLinea(linea);
        autoEstado(linea);

        return linea;
    });
}

/* ===========================================================
   ARMAR DETALLE DESDE OC (para NUEVA compra)
   =========================================================== */
async function cargarDesdeOCCompleta(oc, detArray = []) {
    if (!oc) return;

    setCabeceraDesdeOC(oc);
    actualizarEtiquetaOC(oc.Id);

    detallesCompra = lineasDesdeOC(detArray, false);

    renderDetalleCompra();
    recalcularTotales();
    actualizarAcordeonComparativo();

    const btn = document.getElementById("btnNuevoModificarCompra");
    const titulo = document.getElementById("tituloCompra");

    const hiddenIdEl = document.getElementById("IdCompra");
    const idHidden = hiddenIdEl ? _num(hiddenIdEl.value) : 0;
    const idCompra = compraIdInicial > 0 ? compraIdInicial : idHidden;

    if (idCompra > 0) {
        if (titulo) titulo.textContent = `Editar Compra #${idCompra}`;
        if (btn) btn.innerHTML = `<i class="fa fa-save"></i> Guardar`;
    } else {
        if (titulo) titulo.textContent = `Nueva Compra basada en OC #${oc.Id}`;
        if (btn) btn.innerHTML = `<i class="fa fa-save"></i> Registrar`;
    }
}

/* ===========================================================
   BADGE ORIGEN OC
   =========================================================== */
function actualizarEtiquetaOC(idOC) {
    const badge = document.getElementById("lblOrigenOC");
    const nro = document.getElementById("lblNroOC");
    if (!badge || !nro) return;

    if (idOC) {
        badge.classList.remove("d-none");
        nro.textContent = `#${idOC}`;
    } else {
        badge.classList.add("d-none");
        nro.textContent = "";
    }
}

/* ===========================================================
   AUTO ESTADO (Pendiente / Entregado / Incompleto)
   =========================================================== */
function autoEstado(linea) {
    if (linea.EstadoManual) return;

    const ped = _num(linea.CantPedida);
    const rec = _num(linea.CantRecibida);

    let id = 1, nombre = "Pendiente";

    if (rec >= ped && ped > 0) { id = 2; nombre = "Entregado"; }
    else if (rec > 0 && rec < ped) { id = 3; nombre = "Incompleto"; }

    linea.EstadoId = id;
    linea.EstadoNombre = nombre;
}

/* ===========================================================
   CARGAR COMPRA EXISTENTE (EDICIÓN)
   =========================================================== */
async function cargarCompraExistente(id) {
    try {
        const compra = await fetchJson(`/Compras/EditarInfo?id=${id}`, { headers: authHeaders() });
        if (!compra) return;

        $("#IdCompra").val(compra.Id);
        $("#tituloCompra").text(`Editar Compra #${compra.Id}`);

        // IDs (por si tenés selects normales en alguna variante)
        seleccionarCombo("#IdUnidadNegocio", compra.IdUnidadNegocio);
        seleccionarCombo("#IdLocal", compra.IdLocal);
        seleccionarCombo("#IdProveedor", compra.IdProveedor);

        // Fecha y montos
        if (compra.Fecha) $("#FechaCompra").val(String(compra.Fecha).substring(0, 10));

        $("#NotaInterna").val(compra.NotaInterna ?? "");
        $("#TipoFactura").val(compra.TipoFactura ?? "");
        $("#NroFactura").val(compra.NroFactura ?? "");
        $("#Subtotal").val(fmtMoney(compra.Subtotal));
        $("#Descuentos").val("$" + formatearMiles(Math.round(compra.Descuentos ?? 0)));
        $("#SubtotalFinal").val(fmtMoney(compra.SubtotalFinal));

        // ==== OC asociada: texto + cabecera (como si la hubieras elegido nueva) ====
        if (compra.IdOrdenCompra && compra.IdOrdenCompra > 0) {
            await seleccionarOCEnEdicion(compra.IdOrdenCompra, compra);
        } else {
            actualizarEtiquetaOC(null);
        }

        // ==== Detalle de compra (NO se recalcula desde OC) ====
        const detRaw = compra.ComprasInsumos || [];

        detallesCompra = detRaw.map(ci => {
            const pedida = _num(ci.CantidadPedidaOc ?? ci.CantPedidaOc ?? ci.Cantidad ?? 0);
            const pendiente = _num(ci.CantidadPendienteOc ?? pedida);
            const rec = _num(ci.Cantidad ?? 0);

            const pLista = _num(ci.PrecioLista ?? 0);
            const pFact = _num(ci.PrecioFactura ?? 0);

            const linea = {
                IdCompraInsumo: ci.Id ?? 0,
                IdOrdenCompraInsumo: ci.IdOrdenCompraInsumo ?? null,
                IdInsumo: ci.IdInsumo,
                NombreInsumo: ci.NombreInsumo ?? ci.Nombre ?? ("#" + ci.IdInsumo),
                Sku: ci.Sku ?? null,

                CantPedida: pedida,
                CantPendienteOC: pendiente,
                CantRecibida: rec,

                PrecioListaOC: pLista,
                PrecioFactura: pFact,

                DifCant: 0,
                DifPrecio: ci.Diferencia ?? 0,
                DifSubtotal: 0,

                Subtotal: ci.SubtotalFinal ?? ci.SubtotalConDescuento ?? (rec * pFact),

                EstadoId: ci.IdEstadoOcInsumo ?? 1,
                EstadoNombre: ci.EstadoOcNombre ?? "Pendiente",
                EstadoManual: !!ci.EstadoManualOC,

                IdProveedorLista: _num(ci.IdProveedorLista ?? 0)
            };

            recalcularLinea(linea);
            return linea;
        });

        renderDetalleCompra();
        recalcularTotales();

        const btn = document.getElementById("btnNuevoModificarCompra");
        if (btn) btn.innerHTML = `<i class="fa fa-save"></i> Guardar`;

    } catch (e) {
        console.error(e);
    }
}

function aplicarModoDuplicarCompra() {
    compraIdInicial = 0;
    $("#IdCompra").val("");
    $("#tituloCompra").text("Duplicar Compra");
    $("#NroFactura").val("");
    const btn = document.getElementById("btnNuevoModificarCompra");
    if (btn) btn.innerHTML = `<i class="fa fa-save"></i> Registrar`;

    detallesCompra = detallesCompra.map(d => ({
        ...d,
        IdCompraInsumo: 0
    }));
    renderDetalleCompra();
    recalcularTotales();
}

/********************  BLOQUE 2 — DETALLE Y EDICIÓN INLINE  ********************/

/* ===========================================================
   RENDER DETALLE TABLA
   =========================================================== */
function renderDetalleCompra() {
    const tbody = document.querySelector("#grd_DetalleCompra tbody");
    if (!tbody) return;

    if (!detallesCompra.length) {
        tbody.innerHTML = "";
        actualizarAcordeonComparativo();
        return;
    }

    let html = "";

    detallesCompra.forEach((d, idx) => {

        const claseDifCant = d.DifCant === 0 ? "" : (d.DifCant > 0 ? "badge-dif-pos" : "badge-dif-neg");
        const claseDifPrecio = d.DifPrecio === 0 ? "" : (d.DifPrecio > 0 ? "badge-dif-pos" : "badge-dif-neg");
        const claseDifSubtotal = d.DifSubtotal === 0 ? "" : (d.DifSubtotal > 0 ? "badge-dif-pos" : "badge-dif-neg");

        let estadoClase = "estado-pendiente";
        if (d.EstadoId === 2) estadoClase = "estado-entregado";
        else if (d.EstadoId === 3) estadoClase = "estado-incompleto";

        html += `
<tr data-index="${idx}">
    <td class="col-insumo">
        <div class="compras-insumo-nombre">${d.NombreInsumo}</div>
        <div class="compras-insumo-extra">SKU: ${d.Sku ?? "-"}</div>
    </td>

    <td class="text-center">${fmtDec(d.CantPedida)}</td>
    <td class="text-center">${fmtDec(d.CantPendienteOC)}</td>

    <!-- Cant. Recibida -->
    <td class="text-center">
        <div class="compras-cell-editable">
            <span class="compras-cell-text" data-field="cantidad">${fmtDec(d.CantRecibida)}</span>
            <button type="button" class="compras-edit-btn" data-edit="cantidad">
                <i class="fa fa-pencil"></i>
            </button>
        </div>
    </td>

    <td class="text-center ${claseDifCant}">${fmtDec(d.DifCant)}</td>

    <td class="text-center">${fmtMoney(d.PrecioListaOC)}</td>

    <!-- Precio factura -->
    <td class="text-center">
        <div class="compras-cell-editable">
            <span class="compras-cell-text compras-cell-text-right" data-field="precio">
                ${fmtMoney(d.PrecioFactura)}
            </span>
            <button type="button" class="compras-edit-btn" data-edit="precio">
                <i class="fa fa-pencil"></i>
            </button>
        </div>
    </td>

    <td class="text-center ${claseDifPrecio}">${fmtMoney(d.DifPrecio)}</td>

    <!-- DIFERENCIA SUBTOTAL -->
    <td class="text-center ${claseDifSubtotal}">${fmtMoney(d.DifSubtotal)}</td>

    <!-- Estado -->
    <td class="text-center">
        <div class="compras-cell-editable">
            <span class="badge-estado ${estadoClase}" data-field="estado">
                ${d.EstadoNombre}
            </span>
            <button type="button" class="compras-edit-btn" data-edit="estado">
                <i class="fa fa-pencil"></i>
            </button>
        </div>
    </td>

    <td class="text-center">${fmtMoney(d.Subtotal)}</td>
</tr>`;
    });

    tbody.innerHTML = html;
    actualizarAcordeonComparativo();
}

/* ===========================================================
   EVENTOS INLINE EDIT
   =========================================================== */
function wireDetalleEvents() {
    const tbody = document.querySelector("#grd_DetalleCompra tbody");
    if (!tbody) return;

    tbody.addEventListener("click", function (e) {
        const btn = e.target.closest(".compras-edit-btn");
        if (!btn) return;

        const tr = e.target.closest("tr");
        const idx = Number(tr.dataset.index);
        const field = btn.getAttribute("data-edit");

        switch (field) {
            case "cantidad": startInlineEditCantidad(tr, idx); break;
            case "precio": startInlineEditPrecio(tr, idx); break;
            case "estado": startInlineEditEstado(tr, idx); break;
        }
    });
}

/* ===========================================================
   INLINE EDIT CANTIDAD
   =========================================================== */
function startInlineEditCantidad(tr, idx) {
    const linea = detallesCompra[idx];
    const span = tr.querySelector('span[data-field="cantidad"]');
    const cont = span.parentElement;

    cont.innerHTML = `
        <input type="text" class="compras-edit-input" value="${formatearMiles(linea.CantRecibida)}" />
        <button class="compras-edit-accept"><i class="fa fa-check"></i></button>
        <button class="compras-edit-cancel"><i class="fa fa-times"></i></button>`;

    const input = cont.querySelector("input");
    input.focus(); input.select();

    const finish = apply => {
        if (apply) {
            linea.CantRecibida = formatearSinMiles(input.value);
            recalcularLinea(linea);
            autoEstado(linea);
        }
        renderDetalleCompra();
        recalcularTotales();
    };

    cont.querySelector(".compras-edit-accept").onclick = () => finish(true);
    cont.querySelector(".compras-edit-cancel").onclick = () => finish(false);
}

/* ===========================================================
   INLINE EDIT PRECIO
   =========================================================== */
function startInlineEditPrecio(tr, idx) {
    const linea = detallesCompra[idx];
    const span = tr.querySelector('span[data-field="precio"]');
    const cont = span.parentElement;

    cont.innerHTML = `
        <input type="text" class="compras-edit-input" value="${fmtMoney(linea.PrecioFactura)}" />
        <button class="compras-edit-accept"><i class="fa fa-check"></i></button>
        <button class="compras-edit-cancel"><i class="fa fa-times"></i></button>`;

    const input = cont.querySelector("input");
    input.focus(); input.select();

    const finish = apply => {
        if (apply) {
            const raw = typeof redondearDinero === "function"
                ? redondearDinero(input.value)
                : Math.round(formatearSinMiles(input.value) * 100) / 100;
            linea.PrecioFactura = raw;
            recalcularLinea(linea);
        }
        renderDetalleCompra();
        recalcularTotales();
    };

    cont.querySelector(".compras-edit-accept").onclick = () => finish(true);
    cont.querySelector(".compras-edit-cancel").onclick = () => finish(false);
}

/* ===========================================================
   INLINE EDIT ESTADO (select)
   =========================================================== */
function startInlineEditEstado(tr, idx) {
    const linea = detallesCompra[idx];
    const cont = tr.querySelector('span[data-field="estado"]').parentElement;

    cont.innerHTML = `
<select class="compras-edit-input">
    <option value="1">Pendiente</option>
    <option value="2">Entregado</option>
    <option value="3">Incompleto</option>
</select>
<button class="compras-edit-accept"><i class="fa fa-check"></i></button>
<button class="compras-edit-cancel"><i class="fa fa-times"></i></button>`;

    const sel = cont.querySelector("select");
    sel.value = String(linea.EstadoId);

    cont.querySelector(".compras-edit-accept").onclick = () => {
        linea.EstadoId = Number(sel.value);
        linea.EstadoNombre = sel.options[sel.selectedIndex].text;
        linea.EstadoManual = true;
        renderDetalleCompra();
    };

    cont.querySelector(".compras-edit-cancel").onclick = () => renderDetalleCompra();
}

/* ===========================================================
   RECALCULO FINANCIERO
   =========================================================== */
function recalcularLinea(linea) {

    const cant = _num(linea.CantRecibida);
    const ped = _num(linea.CantPedida);
    const rnd = typeof redondearDinero === "function" ? redondearDinero : (x => Math.round(_num(x) * 100) / 100);
    const pLista = rnd(linea.PrecioListaOC);
    const pFact = rnd(linea.PrecioFactura);
    linea.PrecioFactura = pFact;

    linea.DifCant = cant - ped;

    // DifPrecio: positivo si factura > lista (pagás más); siempre a 2 decimales
    linea.DifPrecio = rnd(pFact - pLista);

    const subtotalOC = ped * pLista;
    const subtotalFact = cant * pFact;

    linea.Subtotal = rnd(subtotalFact);
    linea.DifSubtotal = rnd(subtotalFact - subtotalOC);

    if (esCasiCero(linea.DifPrecio)) linea.DifPrecio = 0;
    if (esCasiCero(linea.DifSubtotal)) linea.DifSubtotal = 0;
}

/* ===========================================================
   RECALCULAR TOTALES CABECERA
   =========================================================== */
function recalcularTotales() {
    let subtotal = 0;
    detallesCompra.forEach(d => subtotal += d.Subtotal);

    $("#Subtotal").val(fmtMoney(subtotal));

    const desc = formatearSinMiles($("#Descuentos").val());
    $("#SubtotalFinal").val(fmtMoney(subtotal - desc));

    actualizarAcordeonComparativo();

    // modo varias órdenes: el borrador de la orden que se está viendo se mantiene al día
    if (modoLoteOc && typeof sincronizarColaDesdeForm === "function") sincronizarColaDesdeForm();
}

/* ===========================================================
   DESCUENTOS
   =========================================================== */
function hookDescuentosBlur() {
    const d = document.getElementById("Descuentos");
    if (!d) return;

    d.addEventListener("blur", () => {
        const num = formatearSinMiles(d.value);
        d.value = "$" + formatearMiles(Math.round(num));
        recalcularTotales();
    });
}

/* ===========================================================
   ACORDEÓN COMPARATIVO
   =========================================================== */
function actualizarAcordeonComparativo() {
    const panel = document.getElementById("panelAcordeonComparativo");
    if (!panel) return;

    if (!detallesCompra.length) {
        panel.classList.add("d-none");
        return;
    }

    let diferencias = [];

    for (let d of detallesCompra) {

        if (d.DifCant !== 0) {
            const msg = d.DifCant > 0
                ? `Se recibieron ${fmtDec(d.CantRecibida)} unidades de ${d.NombreInsumo}, ${fmtDec(d.DifCant)} más de lo pedido.`
                : `Faltan ${fmtDec(Math.abs(d.DifCant))} unidades de ${d.NombreInsumo}.`;
            diferencias.push(msg);
        }

        if (!esCasiCero(d.DifPrecio)) {
            const msg = d.DifPrecio < 0
                ? `El precio factura de ${d.NombreInsumo} es menor al de la OC (${fmtMoney(d.PrecioFactura)} vs ${fmtMoney(d.PrecioListaOC)}).`
                : `El precio factura de ${d.NombreInsumo} es mayor al de la OC (${fmtMoney(d.PrecioFactura)} vs ${fmtMoney(d.PrecioListaOC)}).`;
            diferencias.push(msg);
        }

        if (!esCasiCero(d.DifSubtotal)) {
            const msg = d.DifSubtotal > 0
                ? `El subtotal factura de ${d.NombreInsumo} supera al subtotal OC en ${fmtMoney(d.DifSubtotal)}.`
                : `El subtotal factura de ${d.NombreInsumo} es menor al subtotal OC por ${fmtMoney(Math.abs(d.DifSubtotal))}.`;
            diferencias.push(msg);
        }
    }

    const header = document.getElementById("cmpAcordeonHeader");
    const body = document.getElementById("cmpAcordeonBody");
    const titulo = document.getElementById("cmpAcordeonTitulo");

    panel.classList.remove("d-none");

    if (diferencias.length === 0) {
        header.classList.remove("alerta");
        header.classList.add("ok");
        titulo.innerHTML = `<i class="fa fa-check-circle me-2"></i>Sin diferencias detectadas`;
        body.innerHTML = `<p class="m-0">La compra coincide perfectamente con la Orden de Compra.</p>`;
    } else {
        header.classList.remove("ok");
        header.classList.add("alerta");
        titulo.innerHTML = `<i class="fa fa-warning me-2"></i>Diferencias detectadas (${diferencias.length})`;

        let listHtml = `<ul>`;
        diferencias.forEach(df => listHtml += `<li>${df}</li>`);
        listHtml += `</ul>`;

        body.innerHTML = listHtml;
    }

    // toggle del acordeón
    header.onclick = () => {
        header.classList.toggle("abierto");
        body.style.display = body.style.display === "block" ? "none" : "block";
    };
}

/********************  VALIDACIONES + GUARDAR  ********************/

function validarCabeceraCompra() {
    let ok = true;
    const form = document.getElementById("frmCabeceraCompra");
    if (!form) return true;

    const requeridos = form.querySelectorAll("[data-required='true']");
    requeridos.forEach(ctrl => {
        const val = ctrl.value;
        const invalid = ctrl.parentElement.querySelector(".invalid-feedback");
        const vacio = !val || val === "0" || val === "-1";

        if (vacio) {
            ok = false;
            ctrl.classList.add("is-invalid");
            invalid?.classList.remove("d-none");
        } else {
            ctrl.classList.remove("is-invalid");
            invalid?.classList.add("d-none");
        }
    });

    const alert = document.getElementById("alertRequeridosCompra");
    if (alert) alert.classList.toggle("d-none", ok);

    return ok;
}

function validarDetalleCompra() {
    if (!detallesCompra.length) {
        document.getElementById("alertDetalleCompra")?.classList.remove("d-none");
        return false;
    }

    const ok = detallesCompra.some(d => _num(d.CantRecibida) > 0);
    document.getElementById("alertDetalleCompra")?.classList.toggle("d-none", ok);

    return ok;
}

// líneas de la compra en el formato que espera el backend (las usa el guardado simple y el registro en lote)
function mapearLineasPayload(detalles) {
    return (detalles || []).map(d => ({
        Id: d.IdCompraInsumo || 0,
        IdInsumo: d.IdInsumo,
        IdProveedorLista: d.IdProveedorLista,

        Cantidad: d.CantRecibida,

        PrecioLista: d.PrecioListaOC,
        PrecioFactura: d.PrecioFactura,
        Diferencia: d.DifPrecio,

        PorcDescuento: 0,
        DescuentoUnitario: 0,
        PrecioFinal: d.PrecioFactura,
        DescuentoTotal: 0,

        SubtotalConDescuento: d.Subtotal,
        SubtotalFinal: d.Subtotal,

        IdOrdenCompraInsumo: d.IdOrdenCompraInsumo || null,
        CantidadPedidaOc: d.CantPedida,
        CantidadEntregadaOc: d.CantPedida - d.CantPendienteOC,
        CantidadPendienteOc: d.CantPendienteOC,

        IdEstadoOcInsumo: d.EstadoId,
        EstadoOcNombre: d.EstadoNombre,
        EstadoManualOC: d.EstadoId
    }));
}

async function guardarCompra() {
    // en el modo "varias órdenes" el botón de abajo registra todas las seleccionadas
    if (modoLoteOc && colaOc.length) { await registrarSeleccionadas(); return; }

    if (!validarCabeceraCompra() || !validarDetalleCompra()) return;

    return withBusy("#btnNuevoModificarCompra", async () => {
        try {
            const id = _num($("#IdCompra").val());

            const payload = {
                Id: id,
                IdUnidadNegocio: _num($("#IdUnidadNegocio").val()),
                IdLocal: _num($("#IdLocal").val()),
                IdProveedor: _num($("#IdProveedor").val()),
                IdOrdenCompra: _num($("#OrdenCompraSelect").val()),
                Fecha: $("#FechaCompra").val(),
                TipoFactura: ($("#TipoFactura").val() || "").trim(),
                NroFactura: ($("#NroFactura").val() || "").trim(),
                NotaInterna: $("#NotaInterna").val(),

                Subtotal: formatearSinMiles($("#Subtotal").val()),
                Descuentos: formatearSinMiles($("#Descuentos").val()),
                SubtotalFinal: formatearSinMiles($("#SubtotalFinal").val()),

                ComprasInsumos: mapearLineasPayload(detallesCompra)
            };

            const url = id > 0 ? "/Compras/Actualizar" : "/Compras/Insertar";
            const method = id > 0 ? "PUT" : "POST";

            let cambios = [];
            try {
                const rImpacto = await fetch("/Compras/ImpactoPreciosGuardar", {
                    method: "POST",
                    headers: authHeaders({ "Content-Type": "application/json" }),
                    body: JSON.stringify(payload)
                });
                if (rImpacto.ok) {
                    const impacto = await rImpacto.json();
                    cambios = impacto?.cambios || impacto?.Cambios || [];
                }
            } catch (e) {
                console.warn("No se pudo obtener impacto de precios", e);
            }

            const okPrecios = await confirmarImpactoPreciosCompra("guardar", cambios, {
                mensaje: cambios.length
                    ? "Al aceptar esta compra, estos productos cambiarán de precio en la lista del proveedor:"
                    : (id > 0 ? "¿Guardar los cambios de la compra?" : "¿Registrar esta compra?")
            });
            if (!okPrecios) return;

            const r = await fetch(url, {
                method: method,
                headers: authHeaders({ "Content-Type": "application/json" }),
                body: JSON.stringify(payload)
            });

            if (!r.ok) throw new Error(await r.text());

            const resp = await r.json();

            if (resp.valor) {
                const nuevoId = Number(resp.id || resp.Id || id || 0);
                if (nuevoId > 0 && id === 0) {
                    await confirmarAdjuntosTrasGuardar(nuevoId);
                }
                window.location.href = "/Compras";
            } else {
                advertenciaModal?.(resp.mensaje ?? "No se pudo guardar.");
            }

        } catch (e) {
            console.error(e);
            advertenciaModal?.("Error inesperado al guardar la compra.");
        }
    });
}

/* ===========================================================
   VARIAS ÓRDENES: se eligen las que se quieran, se revisan (o no) y se registran todas juntas.
   - Tocar el cuerpo de un chip abre esa orden en el formulario para revisarla / corregirla.
   - Tildar el chip la incluye en el registro. Nada se registra hasta apretar el botón de abajo.
   - Lo que se edita en cada orden se guarda en un borrador y no se pierde al cambiar de orden.
   =========================================================== */
let colaFormId = null; // id de la OC que está cargada ahora en el formulario

const COLA_ESTADOS = {
    pendiente: { texto: "Sin seleccionar", icono: "circle-o" },
    incluida: { texto: "Lista para registrar", icono: "check-circle" },
    registrada: { texto: "Registrada", icono: "lock" },
    error: { texto: "Con error", icono: "exclamation-triangle" }
};

function estadoCola(item) {
    if (item.registrada) return "registrada";
    if (item.error) return "error";
    return item.sel ? "incluida" : "pendiente";
}

function escCola(s) {
    return String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
}

function hoyISO() {
    const h = new Date();
    return `${h.getFullYear()}-${String(h.getMonth() + 1).padStart(2, "0")}-${String(h.getDate()).padStart(2, "0")}`;
}

/* ---------- borradores ---------- */
function totalDraft(d) {
    const sub = (d.detalles || []).reduce((a, l) => a + _num(l.Subtotal), 0);
    return sub - formatearSinMiles(d.descuentos);
}

function totalItemCola(item) {
    return item.draft ? totalDraft(item.draft) : _num(item.total);
}

// arma (una sola vez) el borrador de una orden: cabecera + lo pendiente de cada línea al precio de la orden
function cargarDraftOC(item) {
    if (item.draft) return Promise.resolve(item.draft);
    if (!item._carga) {
        item._carga = fetchJson(`/OrdenesCompras/EditarInfo?id=${item.id}`, { headers: authHeaders() })
            .then(resp => {
                const oc = resp.OrdenCompra || {};
                item.draft = {
                    cab: {
                        IdUnidadNegocio: oc.IdUnidadNegocio,
                        IdLocal: oc.IdLocal,
                        IdProveedor: oc.IdProveedor,
                        UnidadNegocio: oc.UnidadNegocio ?? "",
                        Local: oc.Local ?? "",
                        Proveedor: oc.Proveedor ?? ""
                    },
                    fecha: oc.FechaEmision ? String(oc.FechaEmision).substring(0, 10) : hoyISO(),
                    nota: oc.NotaInterna || "",
                    tipoFactura: "",
                    nroFactura: "",
                    descuentos: "0",
                    detalles: lineasDesdeOC(resp.OrdenesComprasInsumos, true)
                };
                return item.draft;
            })
            .finally(() => { item._carga = null; });
    }
    return item._carga;
}

// pasa al borrador lo que hay hoy en el formulario
function guardarBorradorActual() {
    if (colaFormId == null) return;
    const it = colaOc.find(o => o.id === colaFormId);
    if (!it || it.registrada || !it.draft) return;
    it.draft.fecha = $("#FechaCompra").val() || it.draft.fecha;
    it.draft.nota = $("#NotaInterna").val() ?? "";
    it.draft.tipoFactura = $("#TipoFactura").val() ?? "";
    it.draft.nroFactura = ($("#NroFactura").val() || "").trim();
    it.draft.descuentos = $("#Descuentos").val() || "0";
    it.draft.detalles = JSON.parse(JSON.stringify(detallesCompra));
}

// lo llama recalcularTotales(): mantiene al día el borrador y los totales de los chips mientras se edita
function sincronizarColaDesdeForm() {
    if (colaFormId == null) return;
    guardarBorradorActual();
    actualizarBarraCola();
}

// vuelca un borrador en el formulario
function aplicarDraft(item) {
    colaFormId = null; // mientras se arma el formulario no se pisa el borrador
    const d = item.draft;

    $("#IdCompra").val("");
    $("#IdUnidadNegocio").val(d.cab.IdUnidadNegocio);
    $("#IdLocal").val(d.cab.IdLocal);
    $("#IdProveedor").val(d.cab.IdProveedor);
    $("#UnidadNegocioNombre").val(d.cab.UnidadNegocio);
    $("#LocalNombre").val(d.cab.Local);
    $("#ProveedorNombre").val(d.cab.Proveedor);
    $("#FechaCompra").val(d.fecha);
    $("#NotaInterna").val(d.nota);
    $("#TipoFactura").val(d.tipoFactura || "");
    $("#NroFactura").val(d.nroFactura || "");
    $("#Descuentos").val(d.descuentos);

    const sel = $("#OrdenCompraSelect");
    sel.prop("disabled", false);
    sel.find("option").filter(function () { return this.value === String(item.id); }).remove();
    sel.append(new Option(`OC #${item.id} - ${d.cab.Proveedor} - ${formatDateShort(item.fecha)}`, item.id, true, true)).trigger("change");
    sel.prop("disabled", true);

    detallesCompra = JSON.parse(JSON.stringify(d.detalles));
    actualizarEtiquetaOC(item.id);
    renderDetalleCompra();
    recalcularTotales();

    colaFormId = item.id;
}

/* ---------- selección ---------- */
function alternarSeleccion(idx, valor) {
    const it = colaOc[idx];
    if (!it || it.registrada) return;
    it.sel = typeof valor === "boolean" ? valor : !it.sel;
    if (it.sel) {
        it.error = "";
        // se deja lista en segundo plano para mostrar su total y para registrarla sin esperas
        cargarDraftOC(it).then(actualizarBarraCola).catch(e => console.error(e));
    }
    actualizarBarraCola();
}

function seleccionarTodas(valor) {
    colaOc.forEach((o, i) => {
        if (o.registrada) return;
        // con un filtro activo solo se afectan las órdenes que se están viendo
        if (colaFiltro !== "todas" && estadoCola(o) !== colaFiltro && i !== colaIndex) return;
        o.sel = valor;
        if (valor) {
            o.error = "";
            cargarDraftOC(o).then(actualizarBarraCola).catch(e => console.error(e));
        }
    });
    actualizarBarraCola();
}

/* ---------- eventos ---------- */
function wireColaOrdenes() {
    document.getElementById("colaComprasChips")?.addEventListener("click", (e) => {
        const chip = e.target.closest(".compras-chip");
        if (!chip) return;
        const idx = Number(chip.dataset.idx);
        const item = colaOc[idx];
        if (!item || item.registrada) return;
        if (e.target.closest("[data-check]")) { alternarSeleccion(idx); return; }
        if (idx !== colaIndex) mostrarOrdenCola(idx);
    });

    document.getElementById("colaComprasFiltros")?.addEventListener("click", (e) => {
        const btn = e.target.closest("[data-filtro]");
        if (!btn) return;
        colaFiltro = btn.dataset.filtro;
        actualizarBarraCola();
    });

    document.getElementById("btnColaTodas")?.addEventListener("click", () => seleccionarTodas(true));
    document.getElementById("btnColaNinguna")?.addEventListener("click", () => seleccionarTodas(false));
    document.getElementById("btnColaIncluirActual")?.addEventListener("click", () => alternarSeleccion(colaIndex));

    // flechas del teclado: pasar a la orden anterior / siguiente (si no se está escribiendo en un campo)
    document.addEventListener("keydown", (e) => {
        if (!colaOc.length || e.ctrlKey || e.altKey || e.metaKey) return;
        if (e.key !== "ArrowLeft" && e.key !== "ArrowRight") return;
        if (e.target.closest?.("input, textarea, select, [contenteditable]")) return;
        if (document.querySelector(".modal.show, .swal2-container")) return;
        const paso = e.key === "ArrowRight" ? 1 : -1;
        for (let i = colaIndex + paso; i >= 0 && i < colaOc.length; i += paso) {
            if (!colaOc[i].registrada) { mostrarOrdenCola(i); break; }
        }
    });
}

/* ---------- arranque ---------- */
async function iniciarColaOrdenes() {
    const panel = document.getElementById("colaComprasOc");
    panel?.classList.remove("d-none");

    const sub = document.querySelector(".cc-kpi-text p");
    if (sub) sub.textContent = "Elegí las órdenes que llegaron, revisalas si hace falta y registralas todas juntas.";

    let lista = [];
    try {
        lista = await fetchJson("/OrdenesCompras/ListaPendientes", { headers: authHeaders() });
    } catch (e) {
        console.error(e);
        advertenciaModal?.("No se pudieron cargar las órdenes pendientes.");
    }

    colaOc = (Array.isArray(lista) ? lista : [])
        .map(o => ({
            id: Number(o.Id || 0),
            proveedor: o.Proveedor || "",
            fecha: o.FechaEmision,
            local: o.Local || "",
            total: Number(o.CostoTotal || 0),
            sel: false,
            registrada: false,
            compraId: 0,
            error: "",
            draft: null,
            _carga: null
        }))
        .filter(o => o.id > 0)
        .sort((a, b) => String(a.fecha || "").localeCompare(String(b.fecha || "")) || a.id - b.id);

    $("#OrdenCompraSelect").prop("disabled", true);

    if (!colaOc.length) {
        document.body.classList.add("compras-cola-vacia");
        actualizarBarraCola();
        return;
    }

    await mostrarOrdenCola(0);
}

/* ---------- pantalla ---------- */
function renderChipsCola() {
    const cont = document.getElementById("colaComprasChips");
    const filtros = document.getElementById("colaComprasFiltros");
    if (!cont) return;

    const cuenta = { pendiente: 0, incluida: 0, registrada: 0, error: 0 };
    colaOc.forEach(o => { cuenta[estadoCola(o)]++; });

    // si el filtro elegido quedó sin órdenes, se vuelve a "todas"
    if (colaFiltro !== "todas" && !cuenta[colaFiltro]) colaFiltro = "todas";

    if (filtros) {
        const def = [
            ["todas", "Todas", colaOc.length],
            ["incluida", "Seleccionadas", cuenta.incluida],
            ["pendiente", "Sin seleccionar", cuenta.pendiente],
            ["registrada", "Registradas", cuenta.registrada],
            ["error", "Con error", cuenta.error]
        ];
        filtros.innerHTML = def
            .filter(([k, , n]) => k === "todas" || n > 0)
            .map(([k, texto, n]) => `<button type="button" class="compras-filtro is-${k}${colaFiltro === k ? " activo" : ""}" data-filtro="${k}">${texto} <b>${n}</b></button>`)
            .join("");
    }

    cont.innerHTML = colaOc.map((o, i) => {
        const est = estadoCola(o);
        const activo = i === colaIndex;
        if (!activo && colaFiltro !== "todas" && est !== colaFiltro) return "";
        const total = totalItemCola(o);
        const meta = [formatDateShort(o.fecha), o.local, total > 0 ? fmtMoney(total) : ""].filter(Boolean).map(escCola).join(" · ");
        const titulo = `OC #${o.id} · ${o.proveedor || "Sin proveedor"} · ${COLA_ESTADOS[est].texto}${o.error ? " — " + o.error : ""}`;
        const check = o.registrada
            ? `<span class="compras-chip-check hecho" title="Ya registrada"><i class="fa fa-lock"></i></span>`
            : `<button type="button" class="compras-chip-check${o.sel ? " on" : ""}" data-check role="checkbox" aria-checked="${o.sel}" title="${o.sel ? "Quitar de la selección" : "Incluir en el registro"}"><i class="fa fa-check"></i></button>`;
        return `<div class="compras-chip is-${est}${activo ? " activo" : ""}" data-idx="${i}" role="option" aria-selected="${activo}" title="${escCola(titulo)}">
            ${check}
            <button type="button" class="compras-chip-main"${o.registrada ? " disabled" : ""}>
                <span class="compras-chip-oc">OC #${o.id}${o.registrada ? ` <em>registrada${o.compraId ? " #" + o.compraId : ""}</em>` : ""}</span>
                <span class="compras-chip-prov">${escCola(o.proveedor || "Sin proveedor")}</span>
                <span class="compras-chip-meta">${meta}</span>
                ${o.error ? `<span class="compras-chip-err"><i class="fa fa-exclamation-triangle"></i> ${escCola(o.error)}</span>` : ""}
            </button>
        </div>`;
    }).join("");

    // la orden que se está viendo siempre a la vista dentro del recuadro de chips
    const act = cont.querySelector(".compras-chip.activo");
    if (act && (act.offsetTop < cont.scrollTop || act.offsetTop + act.offsetHeight > cont.scrollTop + cont.clientHeight)) {
        cont.scrollTop = act.offsetTop - (cont.clientHeight - act.offsetHeight) / 2;
    }

    const barra = document.getElementById("colaComprasProgreso");
    if (barra) barra.style.width = (colaOc.length ? (cuenta.registrada / colaOc.length) * 100 : 0).toFixed(1) + "%";
}

function actualizarBarraCola() {
    const total = colaOc.length;
    const item = colaOc[colaIndex];
    const elegidas = colaOc.filter(o => !o.registrada && o.sel);
    const registradas = colaOc.filter(o => o.registrada).length;
    const suma = elegidas.reduce((a, o) => a + totalItemCola(o), 0);
    const n = elegidas.length;

    const pos = document.getElementById("colaComprasPos");
    const res = document.getElementById("colaComprasResumen");
    if (pos) pos.textContent = !total ? "Sin órdenes pendientes" : `${n} ${n === 1 ? "orden seleccionada" : "órdenes seleccionadas"} de ${total}`;
    if (res) {
        if (!total) {
            res.textContent = "No hay órdenes en estado pendiente para convertir en compra.";
        } else {
            const partes = [`Total a registrar: ${fmtMoney(suma)}`];
            if (item) partes.push(`Viendo OC #${item.id} · ${item.proveedor || "Sin proveedor"}`);
            if (registradas) partes.push(`${registradas} ya ${registradas === 1 ? "registrada" : "registradas"}`);
            res.textContent = partes.join(" · ");
        }
    }

    // botones del panel
    const btnTodas = document.getElementById("btnColaTodas");
    const btnNinguna = document.getElementById("btnColaNinguna");
    const btnActual = document.getElementById("btnColaIncluirActual");
    const libres = colaOc.filter(o => !o.registrada).length;
    if (btnTodas) btnTodas.disabled = !libres || elegidas.length === libres;
    if (btnNinguna) btnNinguna.disabled = !n;
    if (btnActual) {
        btnActual.disabled = !item || item.registrada;
        btnActual.innerHTML = item && item.sel
            ? `<i class="fa fa-minus-circle me-1"></i> Quitar esta orden`
            : `<i class="fa fa-plus-circle me-1"></i> Incluir esta orden`;
        btnActual.classList.toggle("btn-new", !(item && item.sel));
    }

    // barra de abajo: un solo botón que registra todas las seleccionadas
    const btnSave = document.getElementById("btnNuevoModificarCompra");
    const resumenGuardar = document.getElementById("colaGuardarResumen");
    if (btnSave && total && btnSave.dataset.busyActive !== "1") {
        btnSave.innerHTML = `<i class="fa fa-save me-1"></i> ${n ? `Registrar ${n} ${n === 1 ? "compra" : "compras"}` : "Registrar compras"}`;
        btnSave.disabled = !n;
    }
    if (resumenGuardar) {
        resumenGuardar.textContent = n ? `${n} ${n === 1 ? "orden lista" : "órdenes listas"} · ${fmtMoney(suma)}` : "Seleccioná al menos una orden para registrar.";
    }

    if (item && document.getElementById("tituloCompra")) {
        document.getElementById("tituloCompra").textContent = `OC #${item.id} · ${item.proveedor || "Sin proveedor"}`;
    }

    renderChipsCola();
}

/* ---------- abrir una orden en el formulario ---------- */
async function mostrarOrdenCola(index) {
    if (!colaOc.length || index < 0 || index >= colaOc.length) return;
    if (colaCargando) return; // todavía se está abriendo la orden anterior
    const item = colaOc[index];
    if (item.registrada) return;

    colaCargando = true;
    document.getElementById("colaComprasChips")?.classList.add("cargando");
    try {
        guardarBorradorActual(); // lo editado en la orden que se estaba viendo
        colaIndex = index;
        actualizarBarraCola();
        await cargarDraftOC(item);
        aplicarDraft(item);
    } catch (e) {
        console.error(e);
        advertenciaModal?.(`No se pudo abrir la OC #${item.id}.`);
    } finally {
        colaCargando = false;
        document.getElementById("colaComprasChips")?.classList.remove("cargando");
    }

    actualizarBarraCola();
}

/* ---------- registrar todas las seleccionadas ---------- */
function errorDraft(d) {
    if (!d.fecha) return "No tiene fecha de compra.";
    if (!_num(d.cab.IdProveedor) || !_num(d.cab.IdLocal) || !_num(d.cab.IdUnidadNegocio)) return "Falta proveedor, local o unidad de negocio.";
    if (!(d.nroFactura || "").trim()) return "Falta el nro. de factura.";
    if (!(d.detalles || []).some(l => _num(l.CantRecibida) > 0)) return "No tiene cantidades recibidas.";
    return "";
}

function payloadDesdeDraft(item) {
    const d = item.draft;
    const redondear = x => Math.round(x * 100) / 100;
    const subtotal = redondear(d.detalles.reduce((a, l) => a + _num(l.Subtotal), 0));
    const descuentos = redondear(formatearSinMiles(d.descuentos));
    return {
        Id: 0,
        IdUnidadNegocio: _num(d.cab.IdUnidadNegocio),
        IdLocal: _num(d.cab.IdLocal),
        IdProveedor: _num(d.cab.IdProveedor),
        IdOrdenCompra: item.id,
        Fecha: d.fecha,
        TipoFactura: (d.tipoFactura || "").trim(),
        NroFactura: (d.nroFactura || "").trim(),
        NotaInterna: d.nota,
        Subtotal: subtotal,
        Descuentos: descuentos,
        SubtotalFinal: redondear(subtotal - descuentos),
        ComprasInsumos: mapearLineasPayload(d.detalles)
    };
}

async function registrarSeleccionadas() {
    if (colaCargando) return;
    guardarBorradorActual();

    const elegidas = colaOc.filter(o => !o.registrada && o.sel);
    if (!elegidas.length) {
        advertenciaModal?.("Seleccioná al menos una orden para registrar.");
        return;
    }

    await withBusy("#btnNuevoModificarCompra", async () => {
        try {
            // 1) todas con su borrador listo (las que no se abrieron llevan lo pendiente al precio de la orden)
            await Promise.all(elegidas.map(o => cargarDraftOC(o)));

            // 2) se valida todo antes de registrar nada
            let primera = null;
            elegidas.forEach(o => {
                o.error = errorDraft(o.draft);
                if (o.error && !primera) primera = o;
            });
            if (primera) {
                actualizarBarraCola();
                await mostrarOrdenCola(colaOc.indexOf(primera));
                advertenciaModal?.(`OC #${primera.id}: ${primera.error} Corregila o sacala de la selección.`);
                return;
            }

            // 3) un solo aviso con todos los precios de lista que van a cambiar
            const lotes = elegidas.map(o => ({ item: o, payload: payloadDesdeDraft(o) }));
            const cambios = [];
            for (const l of lotes) {
                try {
                    const r = await fetch("/Compras/ImpactoPreciosGuardar", {
                        method: "POST",
                        headers: authHeaders({ "Content-Type": "application/json" }),
                        body: JSON.stringify(l.payload)
                    });
                    if (!r.ok) continue;
                    const imp = await r.json();
                    (imp?.cambios || imp?.Cambios || []).forEach(c => cambios.push({
                        Nombre: `OC #${l.item.id} · ${c.Nombre || c.nombre || "Producto"}`,
                        PrecioActual: c.PrecioActual ?? c.precioActual,
                        PrecioNuevo: c.PrecioNuevo ?? c.precioNuevo
                    }));
                } catch (e) {
                    console.warn("No se pudo obtener impacto de precios", e);
                }
            }

            const cant = lotes.length;
            const suma = lotes.reduce((a, l) => a + l.payload.SubtotalFinal, 0);
            const resumen = `Se ${cant === 1 ? "registra 1 compra" : `registran ${cant} compras`} por ${fmtMoney(suma)}.`;
            const ok = await confirmarImpactoPreciosCompra("guardar", cambios, {
                title: cant === 1 ? "Registrar compra" : `Registrar ${cant} compras`,
                okText: cant === 1 ? "Sí, registrar" : `Sí, registrar las ${cant}`,
                mensaje: cambios.length
                    ? `${resumen} Estos productos cambiarán de precio en la lista del proveedor:`
                    : `${resumen} ¿Continuás?`
            });
            if (!ok) return;

            // 4) se registran una por una; si alguna falla, las demás igual se registran y queda marcada
            let hechas = 0;
            const fallidas = [];
            for (const l of lotes) {
                try {
                    const r = await fetch("/Compras/Insertar", {
                        method: "POST",
                        headers: authHeaders({ "Content-Type": "application/json" }),
                        body: JSON.stringify(l.payload)
                    });
                    if (!r.ok) throw new Error(await r.text());
                    const resp = await r.json();
                    if (resp.valor) {
                        l.item.registrada = true;
                        l.item.sel = false;
                        l.item.error = "";
                        l.item.compraId = Number(resp.id || resp.Id || 0);
                        hechas++;
                    } else {
                        l.item.error = resp.mensaje || "No se pudo registrar.";
                        fallidas.push(l.item);
                    }
                } catch (e) {
                    console.error(e);
                    l.item.error = "Error inesperado al registrar.";
                    fallidas.push(l.item);
                }
            }

            actualizarBarraCola();

            if (!fallidas.length) {
                exitoModal?.(hechas === 1 ? "Se registró 1 compra." : `Se registraron ${hechas} compras.`);
                if (!colaOc.some(o => !o.registrada)) {
                    window.location.href = "/Compras";
                    return;
                }
            } else {
                const detalle = fallidas.map(o => `OC #${o.id}: ${o.error}`).join("\n");
                advertenciaModal?.(`Se registraron ${hechas} de ${lotes.length}. No se pudieron registrar:\n${detalle}`);
            }

            // si la orden que se estaba viendo ya quedó registrada, se pasa a una que siga abierta
            if (colaOc[colaIndex]?.registrada) {
                const sig = colaOc.findIndex(o => !o.registrada);
                if (sig >= 0) await mostrarOrdenCola(sig);
            }
        } catch (e) {
            console.error(e);
            advertenciaModal?.("Error inesperado al registrar las compras.");
        }
    });

    actualizarBarraCola();
}

/* ===========================================================
   ADJUNTOS (fotos / PDF)
   =========================================================== */
let adjuntosTempKey = (typeof crypto !== "undefined" && crypto.randomUUID)
    ? crypto.randomUUID().replace(/-/g, "")
    : ("t" + Date.now().toString(36) + Math.random().toString(36).slice(2, 10));

function idCompraActualAdj() {
    return _num(document.getElementById("IdCompra")?.value || compraIdInicial || 0);
}

function fmtBytes(n) {
    n = _num(n);
    if (n < 1024) return n + " B";
    if (n < 1024 * 1024) return (n / 1024).toFixed(1) + " KB";
    return (n / (1024 * 1024)).toFixed(1) + " MB";
}

function urlAdjunto(item) {
    const ruta = item.rutaRelativa || item.RutaRelativa || "";
    if (ruta.startsWith("/temp/")) {
        const parts = ruta.split("/").filter(Boolean);
        // temp / key / file
        if (parts.length >= 3)
            return `/Compras/AdjuntoTemp?tempKey=${encodeURIComponent(parts[1])}&file=${encodeURIComponent(parts[2])}`;
    }
    return ruta;
}

function mostrarAlertAdjuntos(msg, esError) {
    const el = document.getElementById("alertAdjuntosCompra");
    if (!el) return;
    if (!msg) { el.classList.add("d-none"); el.textContent = ""; return; }
    el.classList.remove("d-none");
    el.innerHTML = `<i class="fa fa-exclamation-triangle"></i> ${escCola(msg)}`;
    el.style.borderColor = esError ? "" : "";
}

async function cargarListaAdjuntos() {
    const id = idCompraActualAdj();
    const qs = id > 0
        ? `idCompra=${id}`
        : `tempKey=${encodeURIComponent(adjuntosTempKey)}`;
    try {
        const resp = await fetchJson(`/Compras/ListarAdjuntos?${qs}`, { headers: authHeaders() });
        renderListaAdjuntos(resp.items || resp.Items || []);
    } catch (e) {
        console.warn(e);
    }
}

function renderListaAdjuntos(items) {
    const box = document.getElementById("listaAdjuntosCompra");
    if (!box) return;
    if (!items.length) {
        box.innerHTML = `<span class="text-muted" style="font-size:0.85rem">Sin archivos adjuntos.</span>`;
        return;
    }
    box.innerHTML = items.map(it => {
        const id = it.id ?? it.Id ?? 0;
        const nombre = it.nombreOriginal || it.NombreOriginal || "archivo";
        const esImg = !!(it.esImagen ?? it.EsImagen);
        const url = urlAdjunto(it);
        const size = fmtBytes(it.tamanoBytes ?? it.TamanoBytes);
        const thumb = esImg
            ? `<img class="compras-adjunto-thumb" src="${escCola(url)}" alt="" />`
            : `<div class="compras-adjunto-icon"><i class="fa fa-file-pdf-o"></i></div>`;
        const delAttrs = id > 0
            ? `data-id="${id}"`
            : `data-temp-file="${escCola((it.rutaRelativa || it.RutaRelativa || "").split("/").pop())}"`;
        return `<div class="compras-adjunto-card">
            ${thumb}
            <div class="compras-adjunto-info">
                <a class="compras-adjunto-nombre" href="${escCola(url)}" target="_blank" rel="noopener">${escCola(nombre)}</a>
                <span class="compras-adjunto-meta">${size}</span>
            </div>
            <button type="button" class="compras-adjunto-del" title="Quitar" ${delAttrs}><i class="fa fa-times"></i></button>
        </div>`;
    }).join("");
}

async function subirAdjuntosFiles(fileList) {
    const files = Array.from(fileList || []);
    if (!files.length) return;
    mostrarAlertAdjuntos("");
    const id = idCompraActualAdj();
    for (const file of files) {
        const fd = new FormData();
        fd.append("archivo", file);
        if (id > 0) fd.append("idCompra", String(id));
        else fd.append("tempKey", adjuntosTempKey);
        try {
            const r = await fetch("/Compras/SubirAdjunto", {
                method: "POST",
                headers: authHeaders(),
                body: fd
            });
            const resp = await r.json();
            if (resp.valor !== "OK") {
                mostrarAlertAdjuntos(resp.mensaje || "No se pudo subir el archivo.", true);
                break;
            }
        } catch (e) {
            console.error(e);
            mostrarAlertAdjuntos("Error al subir el archivo.", true);
            break;
        }
    }
    await cargarListaAdjuntos();
}

async function eliminarAdjuntoClick(btn) {
    const id = _num(btn.getAttribute("data-id"));
    const tempFile = btn.getAttribute("data-temp-file");
    let url = `/Compras/EliminarAdjunto?id=${id}`;
    if (!id && tempFile) {
        url = `/Compras/EliminarAdjunto?id=0&tempKey=${encodeURIComponent(adjuntosTempKey)}&fileName=${encodeURIComponent(tempFile)}`;
    }
    try {
        const r = await fetch(url, { method: "DELETE", headers: authHeaders() });
        const resp = await r.json();
        if (resp.valor !== "OK") {
            mostrarAlertAdjuntos(resp.mensaje || "No se pudo eliminar.", true);
            return;
        }
        await cargarListaAdjuntos();
    } catch (e) {
        console.error(e);
        mostrarAlertAdjuntos("Error al eliminar el adjunto.", true);
    }
}

async function confirmarAdjuntosTrasGuardar(idCompra) {
    try {
        const fd = new FormData();
        fd.append("idCompra", String(idCompra));
        fd.append("tempKey", adjuntosTempKey);
        await fetch("/Compras/ConfirmarAdjuntosTemp", {
            method: "POST",
            headers: authHeaders(),
            body: fd
        });
    } catch (e) {
        console.warn("No se pudieron asociar adjuntos temporales", e);
    }
}

function initAdjuntos() {
    const inputAdj = document.getElementById("inputAdjuntosCompra");
    const lista = document.getElementById("listaAdjuntosCompra");

    inputAdj?.addEventListener("change", async () => {
        await subirAdjuntosFiles(inputAdj.files);
        inputAdj.value = "";
    });

    lista?.addEventListener("click", e => {
        const btn = e.target.closest(".compras-adjunto-del");
        if (btn) eliminarAdjuntoClick(btn);
    });

    cargarListaAdjuntos();
}

/********************  FIN COMPLETO  ********************/
