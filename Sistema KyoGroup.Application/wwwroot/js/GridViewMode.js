/**
 * Vista global de listados: auto / tabla / cards.
 * Preferencia en localStorage (rpGridViewPref).
 */
(function (window, $) {
    "use strict";

    if (!$) return;

    const STORAGE_KEY = "rpGridViewPref";
    const LEGACY_KEY = "cgViewPref";
    const BREAKPOINT = 992;
    const VALID_PREFS = ["auto", "table", "cards"];
    const PAGE_ROOTS = ".cg-page, .cl-page, .page-99, .ld-index, .ts-page, .stk-page, .fg-section, .vt-page, .ax-dashboard, [class*='-page']";

    const schemas = {};
    const grids = {};
    let resizeTimer;
    let idSeq = 0;

    function normalizePref(pref) {
        return VALID_PREFS.includes(pref) ? pref : "auto";
    }

    function migrateLegacyPref() {
        if (localStorage.getItem(STORAGE_KEY)) return;
        const legacy = localStorage.getItem(LEGACY_KEY);
        if (legacy) {
            localStorage.setItem(STORAGE_KEY, normalizePref(legacy));
        }
    }

    function getPref() {
        migrateLegacyPref();
        return normalizePref(localStorage.getItem(STORAGE_KEY) || "auto");
    }

    function setPref(pref, options = {}) {
        const value = normalizePref(pref);
        localStorage.setItem(STORAGE_KEY, value);
        if (!options.silent) {
            localStorage.setItem(LEGACY_KEY, value);
        }
        syncSwitchUi(value);
        applyGlobalMode(value);
        if (!options.skipAdjust) {
            programarAjuste();
        }
        $(document).trigger("rpGridViewChanged", [value]);
        return value;
    }

    function debeMostrarTabla(pref) {
        const mode = normalizePref(pref ?? getPref());
        if (mode === "cards") return false;
        if (mode === "table") return true;
        return window.innerWidth > BREAKPOINT;
    }

    function findPageRoot($el) {
        const $page = $el.closest(PAGE_ROOTS);
        if ($page.length) return $page.first();
        return $el.closest(".container-fluid, .container, main, body");
    }

    function syncSwitchUi(pref) {
        const value = normalizePref(pref ?? getPref());
        $(".rp-view-switch, .cg-view-switch").each(function () {
            $(this).find(".rp-view-btn, .cg-view-btn").removeClass("is-active");
            $(this).find(`.rp-view-btn[data-rp-view="${value}"], .cg-view-btn[data-cg-view="${value}"]`).addClass("is-active");
        });
        $(".rp-config-view-opt").removeClass("is-active");
        $(`.rp-config-view-card[data-rp-view="${value}"], .rp-config-view-opt[data-rp-view="${value}"]`).addClass("is-active");
        const $select = $("#rpConfigViewMode");
        if ($select.length) $select.val(value);
    }

    function applyModeToRoot($root, pref) {
        if (!$root?.length) return;
        const mode = normalizePref(pref ?? getPref());
        $root.removeClass("rp-view-mode-auto rp-view-mode-table rp-view-mode-cards cg-mode-auto cg-mode-table cg-mode-cards");
        $root.addClass(`rp-view-mode-${mode} cg-mode-${mode}`);
    }

    function applyGlobalMode(pref) {
        const mode = normalizePref(pref ?? getPref());
        applyModeToRoot($(document.body), mode);
        $(PAGE_ROOTS).each(function () {
            applyModeToRoot($(this), mode);
        });

        if (debeMostrarTabla(mode)) {
            Object.keys(grids).forEach(key => lazyInitGrid(key));
            programarAjuste();
        } else {
            Object.keys(grids).forEach(key => renderCards(key));
        }
    }

    function viewSwitchHtml(id) {
        return `
<div class="rp-view-switch" id="${id}" title="Modo de visualizacion de listados">
    <span class="rp-view-switch-label">Vista</span>
    <button type="button" class="rp-view-btn is-active" data-rp-view="auto" title="Automatico"><i class="fa fa-magic"></i><span>Auto</span></button>
    <button type="button" class="rp-view-btn" data-rp-view="table" title="Tabla"><i class="fa fa-table"></i><span>Tabla</span></button>
    <button type="button" class="rp-view-btn" data-rp-view="cards" title="Tarjetas"><i class="fa fa-th-large"></i><span>Cards</span></button>
</div>`;
    }

    function ensureViewSwitch() {
        /* Vista de listados: solo en Configuraciones del navbar */
    }

    function deriveGridKey(tableId) {
        return String(tableId || "")
            .replace(/^grd[_-]?/i, "")
            .replace(/Cg$/i, "")
            .replace(/([A-Z])/g, "_$1")
            .toLowerCase()
            .replace(/^_/, "")
            .replace(/_/g, "") || "grid";
    }

    function findOrCreateWrap($table) {
        let $wrap = $table.closest(".dt-dark-wrap, .cg-table-wrap, .ld-table-wrap, .rp-table-wrap");
        if ($wrap.length) return $wrap.first();

        const $dtw = $table.closest(".dataTables_wrapper");
        const $target = $dtw.length ? $dtw : $table;
        $target.wrap('<div class="rp-table-wrap cg-table-wrap"></div>');
        return $target.parent();
    }

    function ensureCardsContainer($wrap, key) {
        const legacyId = `#cgCards_${key}`;
        let $cards = $(legacyId);
        if (!$cards.length) {
            $cards = $(`#rpCards_${key}`);
        }
        if (!$cards.length) {
            $cards = $(`<div class="rp-cards-grid cg-cards-grid" id="rpCards_${key}"></div>`);
            $wrap.before($cards);
        }

        let $pager = $(`#rpCardsPager_${key}`);
        if (!$pager.length) {
            $pager = $(`<nav class="rp-cards-pager" id="rpCardsPager_${key}" aria-label="Paginación de tarjetas"></nav>`);
            $cards.after($pager);
        }

        let $panel = $wrap.closest(".rp-grid-panel");
        if (!$panel.length) {
            $wrap.add($cards).add($pager).wrapAll('<div class="rp-grid-panel"></div>');
            $panel = $wrap.closest(".rp-grid-panel");
        } else if (!$pager.closest($panel).length) {
            $cards.after($pager);
        }

        $wrap.addClass("rp-table-wrap cg-table-wrap");
        return { $cards, $pager, $panel };
    }

    function escapeHtml(text) {
        return String(text ?? "")
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;");
    }

    function stripTags(html) {
        return String(html ?? "").replace(/<[^>]*>/g, " ").replace(/\s+/g, " ").trim();
    }

    function collectVisibleCols(api, rowIdx) {
        const cols = api.settings()[0].aoColumns || [];
        const visibleCols = [];
        api.columns().every(function (i) {
            if (!api.column(i).visible()) return;
            visibleCols.push({
                index: i,
                title: stripTags(cols[i].sTitle || ""),
                className: cols[i].sClass || "",
                display: api.cell(rowIdx, i).render("display")
            });
        });
        visibleCols.forEach((c, idx) => {
            c.isLast = idx === visibleCols.length - 1;
        });
        return visibleCols;
    }

    function isActionsColumn(col) {
        const title = (col.title || "").trim();
        const cls = col.className || "";
        if (/rp-col-acciones|\bacciones?\b/i.test(`${cls} ${title}`)) return true;
        if (/^acciones?$/i.test(title)) return true;
        const html = String(col.display || "");
        const hasBtn = /<(button|a)\b/i.test(html) && /(btn|rp-act|ts-btn)/i.test(html);
        if (!hasBtn) return false;
        const text = stripTags(html);
        if (text.length > 48) return false;
        if (!title || title.length < 2) return true;
        return !!col.isLast;
    }

    function isIdColumn(col) {
        const title = (col.title || "").trim();
        const cls = col.className || "";
        const html = String(col.display || "");
        if (/^id$/i.test(title) || title === "#" || /rp-col-id|rp-grid-id/.test(`${cls} ${html}`)) return true;
        return /^#\d+$/.test(stripTags(html));
    }

    function isTitleLike(col) {
        return /nombre|descrip|ítem|item|concepto|titulo|título|producto/i.test(col.title || "");
    }

    function bulkSelectControl(grid, rowId) {
        const table = grid?.tableId ? document.getElementById(grid.tableId) : null;
        if (!table || !rowId || window.KyoBulkSelect?.getMode(table) !== "multi") return "";
        return `
            <label class="rp-card-select" title="Agregar a la selección múltiple" aria-label="Seleccionar tarjeta">
                <input type="checkbox" class="rp-card-select-input" data-row-id="${escapeHtml(rowId)}">
                <span class="rp-card-select-mark"><i class="fa fa-check" aria-hidden="true"></i></span>
            </label>`;
    }

    function buildGenericCard(api, rowIdx, schema, grid) {
        const row = api.row(rowIdx).data();
        if (!row) return "";

        if (schema && !schema.manual) {
            return buildSchemaCard(row, schema, grid);
        }

        const visibleCols = collectVisibleCols(api, rowIdx);
        const actionCols = visibleCols.filter(isActionsColumn);
        const dataCols = visibleCols.filter(c => !isActionsColumn(c));
        const actionsHtml = actionCols.map(c => c.display).join(" ");

        const idCol = dataCols.find(isIdColumn);
        const rest = dataCols.filter(c => c !== idCol);
        const titleCol = rest.find(isTitleLike) || rest[0];
        const afterTitle = rest.filter(c => c !== titleCol);
        const subCol = afterTitle[0];
        const fieldCols = afterTitle.slice(1);
        const fields = fieldCols.map(c => `
            <div class="rp-card-field ${fieldCols.length <= 2 ? "rp-card-field--full" : ""}">
                <span>${escapeHtml(c.title)}</span>
                <strong>${c.display || "-"}</strong>
            </div>`).join("");

        const rowId = row.Id ?? row.id ?? row.IdItem ?? "";
        const idDisplay = idCol?.display || "";
        const bulkControl = bulkSelectControl(grid, rowId);

        return `
<article class="rp-data-card cg-data-card rp-data-card--blue cg-data-card--blue rp-card-selectable" data-row-id="${escapeHtml(rowId)}" tabindex="0" role="button">
    <div class="rp-data-card-head cg-data-card-head">
        <div>
            <div class="rp-data-card-title cg-data-card-title">${titleCol?.display || "-"}</div>
            ${subCol ? `<div class="rp-data-card-sub cg-data-card-sub">${subCol.display || ""}</div>` : ""}
        </div>
        <div class="rp-data-card-tools">
            ${idDisplay ? `<span class="rp-data-card-badge cg-data-card-badge">${idDisplay}</span>` : ""}
            ${bulkControl}
        </div>
    </div>
    ${fields ? `<div class="rp-data-card-body cg-data-card-body">${fields}</div>` : ""}
    ${actionsHtml ? `<div class="rp-data-card-foot cg-data-card-foot">${actionsHtml}</div>` : ""}
</article>`;
    }

    function buildSchemaCard(row, schema, grid) {
        const fields = (schema.fields || []).map(f => `
            <div class="rp-card-field cg-card-field ${f.full ? "rp-card-field--full cg-card-field--full" : ""}">
                <span>${escapeHtml(f.label)}</span>
                <strong class="${f.cls || ""}">${escapeHtml(f.value ? f.value(row) : "")}</strong>
            </div>`).join("");

        const tone = schema.tone ? schema.tone(row) : "rp-data-card--blue cg-data-card--blue";
        const badge = schema.badge ? schema.badge(row) : (row.Id ? `#${row.Id}` : "");
        const actions = schema.actions ? schema.actions(row) : "";

        const rowId = row.Id ?? row.id ?? "";
        const bulkControl = bulkSelectControl(grid, rowId);
        return `
<article class="rp-data-card cg-data-card ${tone} rp-card-selectable" data-row-id="${escapeHtml(rowId)}" tabindex="0" role="button">
    <div class="rp-data-card-head cg-data-card-head">
        <div>
            <div class="rp-data-card-title cg-data-card-title">${escapeHtml(schema.title ? schema.title(row) : "")}</div>
            ${schema.subtitle ? `<div class="rp-data-card-sub cg-data-card-sub">${escapeHtml(schema.subtitle(row) || "")}</div>` : ""}
        </div>
        <div class="rp-data-card-tools">
            ${badge ? `<span class="rp-data-card-badge cg-data-card-badge">${escapeHtml(badge)}</span>` : ""}
            ${bulkControl}
        </div>
    </div>
    ${fields ? `<div class="rp-data-card-body cg-data-card-body">${fields}</div>` : ""}
    ${actions ? `<div class="rp-data-card-foot cg-data-card-foot">${actions}</div>` : ""}
</article>`;
    }

    function pageButton(page, current) {
        const isCurrent = page === current;
        return `<button type="button" class="rp-cards-page${isCurrent ? " is-active" : ""}" data-rp-page="${page}"${isCurrent ? ' aria-current="page"' : ""}>${page + 1}</button>`;
    }

    function renderCardsPager(grid) {
        if (!grid?.api || !grid.$pager?.length) return;

        const info = grid.api.page.info();
        if (!info || info.recordsDisplay <= 0 || info.pages <= 1) {
            grid.$pager.empty().toggleClass("is-empty", true);
            return;
        }

        const firstShown = info.start + 1;
        const lastShown = info.end;
        const current = info.page;
        const lastPage = info.pages - 1;
        const from = Math.max(0, current - 2);
        const to = Math.min(lastPage, current + 2);
        const pages = [];

        if (from > 0) {
            pages.push(pageButton(0, current));
            if (from > 1) pages.push('<span class="rp-cards-page-gap" aria-hidden="true">…</span>');
        }
        for (let page = from; page <= to; page++) {
            pages.push(pageButton(page, current));
        }
        if (to < lastPage) {
            if (to < lastPage - 1) pages.push('<span class="rp-cards-page-gap" aria-hidden="true">…</span>');
            pages.push(pageButton(lastPage, current));
        }

        grid.$pager
            .toggleClass("is-empty", false)
            .html(`
                <div class="rp-cards-pager-info">
                    <strong>${firstShown.toLocaleString("es-AR")}–${lastShown.toLocaleString("es-AR")}</strong>
                    de ${info.recordsDisplay.toLocaleString("es-AR")} registros
                </div>
                <div class="rp-cards-pager-controls">
                    <button type="button" class="rp-cards-page rp-cards-page--nav" data-rp-page="${current - 1}" ${current <= 0 ? "disabled" : ""} aria-label="Página anterior">
                        <i class="fa fa-chevron-left" aria-hidden="true"></i><span>Anterior</span>
                    </button>
                    <div class="rp-cards-page-numbers">${pages.join("")}</div>
                    <button type="button" class="rp-cards-page rp-cards-page--nav" data-rp-page="${current + 1}" ${current >= lastPage ? "disabled" : ""} aria-label="Página siguiente">
                        <span>Siguiente</span><i class="fa fa-chevron-right" aria-hidden="true"></i>
                    </button>
                </div>
                <label class="rp-cards-page-size">
                    <span>Mostrar</span>
                    <select class="rp-cards-page-length" aria-label="Tarjetas por página">
                        ${[10, 25, 50, 100].map(size => `<option value="${size}"${info.length === size ? " selected" : ""}>${size}</option>`).join("")}
                    </select>
                </label>`);
    }

    function renderCards(key) {
        const grid = grids[key];
        if (!grid) return;

        if (debeMostrarTabla()) return;

        const schema = schemas[key];
        if (grid.manualRender || schema?.manualRender) {
            if (typeof grid.renderManual === "function") {
                const data = typeof grid.getData === "function" ? grid.getData() : [];
                grid.renderManual(data);
            }
            return;
        }

        if (!grid?.api) return;

        const $cards = grid.$cards;
        if (!$cards?.length) return;

        const api = grid.api;
        const indexes = api.rows({ page: 'current', search: 'applied' }).indexes();
        renderCardsPager(grid);
        if (!indexes.length) {
            $cards.html('<div class="rp-cards-empty cg-cards-empty"><i class="fa fa-inbox" aria-hidden="true"></i><span class="kyo-empty-text">Sin registros para mostrar.</span></div>');
            return;
        }

        const html = [];
        indexes.each(idx => {
            html.push(buildGenericCard(api, idx, schema, grid));
        });
        $cards.html(html.join(""));
        restoreCardSelection($cards);
        syncBulkCardSelection(grid);
    }

    function isInteractiveCardTarget(e) {
        return $(e.target).closest("a, button, .btn, .cg-card-btn, .rp-card-btn, input, select, label, .rp-switch, .dropdown-menu").length > 0;
    }

    function cardSelectionKey($card) {
        const rowId = $card.data("rowId");
        if (rowId !== undefined && rowId !== "") return `id:${rowId}`;
        if ($card.data("anio") !== undefined && $card.data("mes") !== undefined) {
            return `cm:${$card.data("anio")}-${$card.data("mes")}`;
        }
        return `idx:${$card.index()}`;
    }

    function tableForGrid(grid) {
        return grid?.tableId ? document.getElementById(grid.tableId) : null;
    }

    function syncBulkCardSelection(grid) {
        const table = tableForGrid(grid);
        if (!table || !window.KyoBulkSelect) return;
        const selected = new Set(window.KyoBulkSelect.getSelected(table).map(String));
        grid.$cards?.find(".rp-data-card, .cg-data-card").each(function () {
            const $card = $(this);
            const isSelected = selected.has(String($card.data("rowId")));
            $card.toggleClass("is-selected", isSelected);
            $card.find(".rp-card-select-input").prop("checked", isSelected);
        });
    }

    function seleccionarCard($card, event) {
        const $grid = $card.closest(".rp-cards-grid, .cg-cards-grid");
        if (!$grid.length) return;

        const gridKey = gridKeyFromCardsContainer($grid);
        const grid = grids[gridKey];
        const table = tableForGrid(grid);
        const rowId = $card.data("rowId");
        if (table && window.KyoBulkSelect?.getMode(table) === "multi" && rowId !== undefined && rowId !== "") {
            const $visibleCards = $grid.find(".rp-data-card, .cg-data-card");
            const currentIndex = $visibleCards.index($card);
            if (event?.shiftKey && Number.isInteger(grid.lastCardIndex) && grid.lastCardIndex >= 0) {
                const start = Math.min(grid.lastCardIndex, currentIndex);
                const end = Math.max(grid.lastCardIndex, currentIndex);
                const items = $visibleCards.slice(start, end + 1).map(function () {
                    const id = $(this).data("rowId");
                    return { id, data: findRowForCard(gridKey, id) };
                }).get();
                window.KyoBulkSelect.setItems(table, items, { replace: true });
                return;
            }

            const selected = window.KyoBulkSelect.getSelected(table).map(String);
            const additive = !!(event?.ctrlKey || event?.metaKey);
            const isSelected = selected.includes(String(rowId));
            const row = findRowForCard(gridKey, rowId);
            window.KyoBulkSelect.setSelected(table, rowId, row, additive ? !isSelected : true, {
                replace: !additive
            });
            grid.lastCardIndex = currentIndex;
            return;
        }

        const key = cardSelectionKey($card);
        const wasSelected = $card.hasClass("is-selected");

        $grid.find(".rp-data-card.is-selected, .cg-data-card.is-selected").removeClass("is-selected");
        $grid.data("rpSelectedKey", "");

        if (!wasSelected) {
            $card.addClass("is-selected");
            $grid.data("rpSelectedKey", key);
        }
    }

    function restoreCardSelection($grid) {
        const key = $grid.data("rpSelectedKey");
        if (!key) return;

        const $match = $grid.find(".rp-data-card, .cg-data-card").filter(function () {
            return cardSelectionKey($(this)) === key;
        }).first();

        if ($match.length) $match.addClass("is-selected");
    }

    function findGridTable($grid) {
        const $panel = $grid.closest(".rp-grid-panel, .cg-list-panel, .card-glass, .cl-grid-card, .cl-page, .page-99, .ts-page, .stk-page, .fg-section, .ts-panel");
        return $panel.find("table.dataTable, table[id^='grd']").first();
    }

    function findRowForCard(gridKey, rowId) {
        const grid = grids[gridKey];
        if (grid?.api) {
            const rows = grid.api.rows().data().toArray();
            return rows.find(r => String(r.Id ?? r.id ?? "") === String(rowId));
        }
        if (window.CG?.listMeta?.[gridKey]?.data) {
            return window.CG.listMeta[gridKey].data.find(r => String(r.Id ?? r.id ?? "") === String(rowId));
        }
        return null;
    }

    function gridKeyFromCardsContainer($grid) {
        const id = $grid.attr("id") || "";
        return id.replace(/^cgCards_/i, "").replace(/^rpCards_/i, "");
    }

    function ejecutarDobleClickCard($card) {
        const rowId = $card.data("rowId");
        const $grid = $card.closest(".rp-cards-grid, .cg-cards-grid");
        const gridKey = gridKeyFromCardsContainer($grid);

        if ($card.hasClass("cg-data-card--cm")) {
            if (typeof window.abrirModalControlMensual === "function") {
                window.abrirModalControlMensual(Number($card.data("anio")), Number($card.data("mes")));
            }
            return;
        }

        const $table = findGridTable($grid);
        if ($table.length && rowId) {
            const urlTpl = $table.attr("data-dt-dblclick-url") || $table.data("dtDblclickUrl");
            if (urlTpl) {
                window.location.href = String(urlTpl).replace("{id}", rowId);
                return;
            }
        }

        const schema = schemas[gridKey];
        if (schema?.dblClick && rowId) {
            const row = findRowForCard(gridKey, rowId);
            if (row) {
                schema.dblClick(row);
                return;
            }
        }
    }

    function initCardInteractions() {
        $(document)
            .off("click.rpCardSelect")
            .on("click.rpCardSelect", ".rp-cards-grid .rp-data-card, .rp-cards-grid .cg-data-card, .cg-cards-grid .rp-data-card, .cg-cards-grid .cg-data-card", function (e) {
                if (isInteractiveCardTarget(e)) return;
                seleccionarCard($(this), e);
            });

        $(document)
            .off("dblclick.rpCardNav")
            .on("dblclick.rpCardNav", ".rp-cards-grid .rp-data-card, .rp-cards-grid .cg-data-card, .cg-cards-grid .rp-data-card, .cg-cards-grid .cg-data-card", function (e) {
                if (isInteractiveCardTarget(e)) return;
                e.preventDefault();
                seleccionarCard($(this), e);
                ejecutarDobleClickCard($(this));
            });

        $(document)
            .off("change.rpCardBulkSelect")
            .on("change.rpCardBulkSelect", ".rp-card-select-input", function () {
                const $card = $(this).closest(".rp-data-card, .cg-data-card");
                const $cards = $card.closest(".rp-cards-grid, .cg-cards-grid");
                const gridKey = gridKeyFromCardsContainer($cards);
                const grid = grids[gridKey];
                const table = tableForGrid(grid);
                const rowId = $card.data("rowId");
                if (!table || rowId === undefined || rowId === "" || !window.KyoBulkSelect) return;
                const row = findRowForCard(gridKey, rowId);
                window.KyoBulkSelect.setSelected(table, rowId, row, this.checked, { replace: false });
            });

        $(document)
            .off("click.rpCardsPager")
            .on("click.rpCardsPager", ".rp-cards-pager [data-rp-page]", function () {
                if (this.disabled) return;
                const $pager = $(this).closest(".rp-cards-pager");
                const key = String($pager.attr("id") || "").replace(/^rpCardsPager_/, "");
                const grid = grids[key];
                const page = Number($(this).data("rpPage"));
                if (!grid?.api || !Number.isInteger(page)) return;
                grid.api.page(page).draw("page");
            })
            .off("change.rpCardsPager")
            .on("change.rpCardsPager", ".rp-cards-page-length", function () {
                const $pager = $(this).closest(".rp-cards-pager");
                const key = String($pager.attr("id") || "").replace(/^rpCardsPager_/, "");
                const grid = grids[key];
                const length = Number(this.value);
                if (!grid?.api || !Number.isInteger(length)) return;
                grid.api.page.len(length).draw();
            });
    }

    function ajustarGrilla(key) {
        const grid = grids[key];
        if (!grid?.api?.columns) return;
        try {
            const settings = grid.api.settings()[0];
            const scrollBody = settings?.nScrollBody;
            if (settings?.oScroll?.sX && scrollBody && !scrollBody.style) return;
            grid.api.columns.adjust();
            if (grid.api.fixedHeader?.adjust) {
                grid.api.fixedHeader.adjust();
            }
        } catch { /* noop */ }
    }

    function programarAjuste() {
        requestAnimationFrame(() => {
            ajustarTodas();
            setTimeout(ajustarTodas, 80);
        });
    }

    function ajustarTodas() {
        if (!debeMostrarTabla()) return;
        Object.keys(grids).forEach(ajustarGrilla);
        try {
            if ($.fn.dataTable?.tables) {
                $.fn.dataTable.tables({ visible: true, api: true }).columns.adjust();
            }
        } catch { /* noop */ }
    }

    function lazyInitGrid(key) {
        const grid = grids[key];
        if (!grid || grid.api || !grid.pendingInit) return;
        if (!debeMostrarTabla()) return;

        const meta = grid.meta;
        if (!meta?.selector) return;

        grid.api = $(meta.selector).DataTable(meta.options);
        grid.pendingInit = false;
        programarAjuste();
    }

    function registerGrid(key, info) {
        grids[key] = Object.assign(grids[key] || {}, info);
    }

    function shouldSkipTable($table) {
        if (!$table?.length) return true;
        if ($table.is("[data-rp-no-cards]")) return true;
        if ($table.closest(".modal, .offcanvas, [role='dialog']").length) return true;
        if ($table.closest(".rm-table-wrap").length || $table.hasClass("compras-detalle-table")) return true;
        return false;
    }

    function attachFromSettings(settings) {
        const table = settings?.nTable;
        if (!table) return;

        const $table = $(table);
        if (shouldSkipTable($table)) return;

        let tableId = table.id;
        if (!tableId) {
            tableId = `rpDt_${++idSeq}`;
            table.id = tableId;
        }

        let key = deriveGridKey(tableId) || tableId;
        if (grids[key]?.tableId && grids[key].tableId !== tableId) {
            key = String(tableId).replace(/[^a-z0-9]/gi, "").toLowerCase() || key;
        }
        const api = new $.fn.dataTable.Api(settings);
        const existing = grids[key];
        if (existing?.tableId === tableId && existing.$cards?.length) {
            existing.api = api;
            applyModeToRoot(existing.pageRoot);
            applyModeToRoot($(document.body));
            renderCards(key);
            if (debeMostrarTabla()) programarAjuste();
            return;
        }

        const $wrap = findOrCreateWrap($table);
        if (!$wrap.length) return;

        const pageRoot = findPageRoot($table);
        const { $cards, $pager } = ensureCardsContainer($wrap, key);

        registerGrid(key, {
            key,
            tableId,
            selector: `#${tableId}`,
            api,
            $cards,
            $pager,
            $wrap,
            pageRoot
        });

        applyModeToRoot(pageRoot);
        applyModeToRoot($(document.body));
        renderCards(key);

        if (debeMostrarTabla()) {
            programarAjuste();
        }
    }

    function attachExistingTables() {
        if (!$.fn.dataTable?.tables) return;
        try {
            $($.fn.dataTable.tables()).each(function () {
                if (!$.fn.DataTable.isDataTable(this)) return;
                attachFromSettings($(this).DataTable().settings()[0]);
            });
        } catch { /* noop */ }
    }

    function registerSchema(key, schema) {
        schemas[key] = schema || {};
    }

    function initSwitch(containerSelector, pageSelector) {
        const $container = containerSelector ? $(containerSelector) : $(document);
        $container.on("click", ".rp-view-btn, .cg-view-btn, .rp-config-view-opt, .rp-config-view-card", function () {
            const pref = $(this).data("rpView") || $(this).data("cgView") || "auto";
            setPref(pref);
        });
        syncSwitchUi(getPref());
        if (pageSelector) {
            applyModeToRoot($(pageSelector), getPref());
        }
    }

    function initConfigPanel() {
        syncSwitchUi(getPref());
    }

    function configurarGrillaLista(key, selector, data, columns, opts = {}) {
        const cardsSelector = opts.cardsSelector || `#cgCards_${key}`;
        let $cards = $(cardsSelector);
        if (!$cards.length) {
            $cards = $(`#rpCards_${key}`);
        }

        registerGrid(key, {
            key,
            selector,
            meta: { selector, options: buildDtOptions(data, columns, opts) },
            pendingInit: false,
            $cards,
            manualRender: !!schemas[key]?.manualRender,
            getData: () => data
        });

        if (grids[key].api) {
            grids[key].api.clear().rows.add(data).draw(false);
            if (debeMostrarTabla()) programarAjuste();
        } else if (debeMostrarTabla()) {
            grids[key].api = $(selector).DataTable(grids[key].meta.options);
        } else {
            grids[key].pendingInit = true;
        }

        if (schemas[key]?.manualRender && typeof opts.renderCards === "function") {
            opts.renderCards(data);
        } else if (!schemas[key]?.manualRender) {
            renderCards(key);
        }

        return grids[key].api;
    }

    function buildDtOptions(data, columns, opts) {
        return {
            data,
            columns,
            language: window.kyoDtLanguageEs,
            autoWidth: false,
            scrollX: false,
            pageLength: opts.pageLength ?? 10,
            paging: opts.paging !== false,
            searching: opts.searching !== false,
            info: opts.info !== false,
            dom: opts.dom || "frtip",
            order: opts.order || [[1, "desc"]]
        };
    }

    function registerManualList(key, options = {}) {
        const $wrap = $(options.wrap);
        if (!$wrap.length) return null;

        const $page = options.pageRoot ? $(options.pageRoot) : findPageRoot($wrap);
        let $cards = options.cards ? $(options.cards) : $(`#rpCards_${key}`);
        if (!$cards.length) {
            $cards = $(`<div class="rp-cards-grid cg-cards-grid" id="rpCards_${key}"></div>`);
            $wrap.before($cards);
        }

        if (!$wrap.parent(".rp-grid-panel").length) {
            $wrap.add($cards).wrapAll('<div class="rp-grid-panel"></div>');
        }

        $wrap.addClass("rp-table-wrap cg-table-wrap");

        registerSchema(key, { manualRender: true });
        registerGrid(key, {
            key,
            manualRender: true,
            $cards,
            $wrap,
            pageRoot: $page,
            getData: options.getData,
            renderManual: options.renderCards
        });

        applyModeToRoot($page.length ? $page : findPageRoot($wrap));
        renderCards(key);
        return grids[key];
    }

    const RpGridView = {
        STORAGE_KEY,
        BREAKPOINT,
        getPref,
        setPref,
        debeMostrarTabla,
        applyGlobalMode,
        applyModeToRoot,
        syncSwitchUi,
        initSwitch,
        initConfigPanel,
        registerSchema,
        registerGrid,
        renderCards,
        restoreCardSelection,
        programarAjuste,
        ajustarTodas,
        configurarGrillaLista,
        registerManualList,
        ensureViewSwitch,
        viewSwitchHtml
    };

    window.RpGridView = RpGridView;

    $(document).on("init.dt.rpGridView", function (e, settings) {
        attachFromSettings(settings);
    });

    $(document).on("draw.dt.rpGridView", function (e, settings) {
        const table = settings?.nTable;
        if (!table) return;
        if (shouldSkipTable($(table))) return;
        if (!table.id) {
            attachFromSettings(settings);
            return;
        }
        const key = Object.keys(grids).find(k => grids[k].tableId === table.id) || deriveGridKey(table.id);
        if (!grids[key] || grids[key].tableId !== table.id) {
            attachFromSettings(settings);
            return;
        }
        renderCards(key);
    });

    $(function () {
        migrateLegacyPref();
        initSwitch(document);
        initConfigPanel();
        initCardInteractions();
        attachExistingTables();
        applyGlobalMode(getPref());

        $(window).on("resize", function () {
            clearTimeout(resizeTimer);
            resizeTimer = setTimeout(function () {
                if (getPref() === "auto") {
                    applyGlobalMode("auto");
                    programarAjuste();
                }
            }, 120);
        });

        $(document).on("rpGridViewChanged", function () {
            applyGlobalMode(getPref());
        });

        document.addEventListener("kyoBulkSelectionChanged", function (event) {
            const tableId = event.detail?.tableId;
            if (!tableId) return;
            Object.keys(grids).forEach(key => {
                if (grids[key].tableId === tableId) syncBulkCardSelection(grids[key]);
            });
        });
    });
})(window, window.jQuery);
