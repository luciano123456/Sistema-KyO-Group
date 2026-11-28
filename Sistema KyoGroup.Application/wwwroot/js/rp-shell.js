/* Menú lateral dinámico (completo / íconos / oculto) y modo claro-oscuro. */
(function () {
    var PREF_THEME = "rp_theme";
    var PREF_SIDE = "rp-side";
    var PREF_NAV = "rp_nav_place";
    var MIN_W = 180;
    var MAX_W = 360;
    var ICON_AT = 118;
    var ICON_W = 76;
    var DEFAULT_W = 268;

    function isPhone() { return window.innerWidth < 768; }
    function isTablet() { return window.innerWidth >= 768 && window.innerWidth <= 1024; }

    function readSide() {
        var state = { mode: "full", open: "full", w: DEFAULT_W };
        try {
            var saved = JSON.parse(localStorage.getItem(PREF_SIDE) || "null");
            if (saved && (saved.mode === "full" || saved.mode === "icons" || saved.mode === "hidden")) {
                state.mode = saved.mode;
                state.open = saved.open === "icons" ? "icons" : "full";
                var ww = parseInt(saved.w, 10);
                if (ww >= MIN_W && ww <= MAX_W) state.w = ww;
            }
        } catch (e) { }
        return state;
    }

    function writeSide(state) {
        try { localStorage.setItem(PREF_SIDE, JSON.stringify(state)); } catch (e) { }
    }

    function readNav() {
        try {
            var n = localStorage.getItem(PREF_NAV);
            if (n === "right" || n === "top") return n;
        } catch (e) { }
        return "left";
    }

    function setNav(place) {
        var n = place === "right" || place === "top" ? place : "left";
        try { localStorage.setItem(PREF_NAV, n); } catch (e) { }
        document.body.dataset.nav = n;
        var cur = readSide();
        if (cur.mode === "hidden") {
            cur.mode = cur.open === "icons" ? "icons" : "full";
            writeSide(cur);
        }
        document.body.classList.remove("rp-nav-open");
        applySide();
    }

    function clampWidth(w) {
        w = Math.round(w);
        if (w < MIN_W) return MIN_W;
        if (w > MAX_W) return MAX_W;
        return w;
    }

    function applyTheme(theme) {
        var t = theme === "dark" ? "dark" : "light";
        document.documentElement.dataset.theme = t;
        document.body.dataset.theme = t;
        try { localStorage.setItem(PREF_THEME, t); } catch (e) { }
        document.querySelectorAll("[data-rp-theme]").forEach(function (btn) {
            var on = btn.getAttribute("data-rp-theme") === t;
            btn.classList.toggle("is-on", on);
            btn.setAttribute("aria-pressed", on ? "true" : "false");
        });
    }

    function writePanel(px) {
        document.body.style.setProperty("--rp-side", px + "px");
        document.body.style.setProperty("--rp-panel-w", px + "px");
    }

    function applySide() {
        var cur = readSide();
        var nav = readNav();
        document.body.dataset.nav = nav;
        document.body.dataset.pref = cur.mode;
        var backdrop = document.getElementById("rpBackdrop");
        closeNavMenus();
        if (nav !== "top") document.body.classList.remove("rp-nav-filtering");
        if (nav === "top") {
            document.body.classList.remove("rp-nav-open");
            document.body.style.setProperty("--rp-side", "0px");
            document.body.style.setProperty("--rp-panel-w", "100%");
            document.body.dataset.side = cur.mode === "hidden" ? "hidden" : "full";
            if (backdrop) backdrop.hidden = true;
            document.querySelectorAll("[data-rp-mode]").forEach(function (btn) {
                var on = btn.getAttribute("data-rp-mode") === cur.mode;
                btn.classList.toggle("is-on", on);
                btn.setAttribute("aria-pressed", on ? "true" : "false");
            });
            markTabs();
            syncTop();
            watchNavHeight();
            placeOpenMenus();
            return;
        }
        if (isPhone()) {
            document.body.dataset.side = document.body.classList.contains("rp-nav-open") ? "overlay" : "hidden";
            document.body.style.setProperty("--rp-side", "0px");
            document.body.style.setProperty("--rp-panel-w", "min(340px, 88vw)");
        } else if (isTablet()) {
            document.body.classList.remove("rp-nav-open");
            if (cur.mode === "hidden") {
                document.body.dataset.side = "hidden";
                document.body.style.setProperty("--rp-side", "0px");
            } else if (cur.mode === "full") {
                document.body.dataset.side = "tablet-open";
                document.body.style.setProperty("--rp-side", "76px");
                document.body.style.setProperty("--rp-panel-w", "300px");
            } else {
                document.body.dataset.side = "icons";
                document.body.style.setProperty("--rp-side", ICON_W + "px");
                document.body.style.setProperty("--rp-panel-w", ICON_W + "px");
            }
        } else {
            document.body.classList.remove("rp-nav-open");
            if (cur.mode === "hidden") {
                document.body.dataset.side = "hidden";
                document.body.style.setProperty("--rp-side", "0px");
                document.body.style.setProperty("--rp-panel-w", cur.w + "px");
            } else if (cur.mode === "icons") {
                document.body.dataset.side = "icons";
                writePanel(ICON_W);
            } else {
                document.body.dataset.side = "full";
                writePanel(cur.w);
            }
        }
        if (backdrop) backdrop.hidden = document.body.dataset.side !== "overlay" && document.body.dataset.side !== "tablet-open";
        document.querySelectorAll("[data-rp-mode]").forEach(function (btn) {
            var on = btn.getAttribute("data-rp-mode") === cur.mode;
            btn.classList.toggle("is-on", on);
            btn.setAttribute("aria-pressed", on ? "true" : "false");
        });
        markTabs();
        syncTop();
        watchNavHeight();
        placeOpenMenus();
    }

    function setSide(mode) {
        var cur = readSide();
        if (mode === "hidden") cur.mode = "hidden";
        else if (mode === "icons") {
            cur.mode = "icons";
            cur.open = "icons";
        } else {
            cur.mode = "full";
            cur.open = "full";
            cur.w = clampWidth(cur.w);
        }
        writeSide(cur);
        if (isPhone()) {
            if (mode === "hidden") document.body.classList.remove("rp-nav-open");
            else document.body.classList.add("rp-nav-open");
        }
        applySide();
    }

    var navObserver = null;
    function syncTop() {
        var top = document.getElementById("rpTop");
        if (document.body.dataset.nav !== "top") {
            document.body.style.setProperty("--rp-nav-h", "0px");
            if (top) document.body.style.setProperty("--rp-top", top.offsetHeight + "px");
            return;
        }
        var side = document.getElementById("rpSidebar");
        var hidden = document.body.dataset.side === "hidden";
        if (!hidden && top) document.body.style.setProperty("--rp-top-cluster", (top.offsetWidth || 0) + "px");
        var h = hidden ? (top ? top.offsetHeight : 56) : (side && side.offsetHeight ? side.offsetHeight : 64);
        document.body.style.setProperty("--rp-top", h + "px");
        document.body.style.setProperty("--rp-nav-h", "0px");
    }

    function watchNavHeight() {
        if (typeof ResizeObserver === "undefined") return;
        if (!navObserver) navObserver = new ResizeObserver(function () { syncTop(); });
        navObserver.disconnect();
        if (document.body.dataset.nav !== "top") return;
        var side = document.getElementById("rpSidebar");
        var top = document.getElementById("rpTop");
        if (side) navObserver.observe(side);
        if (top) navObserver.observe(top);
    }

    function closeNavMenus() {
        document.querySelectorAll("#rpSidebar .rp-side-group.is-open").forEach(function (group) {
            group.classList.remove("is-open");
        });
    }

    function placeOpenMenus() {
        var topMode = document.body.dataset.nav === "top";
        document.querySelectorAll("#rpSidebar .rp-side-group > .rp-side-links").forEach(function (panel) {
            if (!topMode || !panel.parentElement || !panel.parentElement.querySelector(":scope > .rp-side-label")) {
                panel.style.top = "";
                panel.style.left = "";
                panel.style.right = "";
                return;
            }
            var label = panel.parentElement.querySelector(":scope > .rp-side-label");
            var rect = label.getBoundingClientRect();
            panel.style.top = Math.round(rect.bottom - 1) + "px";
            if (window.innerWidth - rect.left < 260) {
                panel.style.left = "auto";
                panel.style.right = Math.max(8, Math.round(window.innerWidth - rect.right)) + "px";
            } else {
                panel.style.right = "auto";
                panel.style.left = Math.round(rect.left) + "px";
            }
        });
    }

    function norm(text) {
        return (text || "").toLowerCase().normalize("NFD").replace(/[\u0300-\u036f]/g, "");
    }

    function filterNav() {
        var input = document.getElementById("rpNavSearch");
        var empty = document.getElementById("rpNavEmpty");
        var q = norm(input ? input.value : "");
        var visible = 0;
        document.querySelectorAll("#rpSideNav .rp-side-link").forEach(function (link) {
            var group = link.closest(".rp-side-group");
            if (group && group.hasAttribute("hidden")) {
                link.classList.remove("rp-filter-hide");
                return;
            }
            var match = !q || norm(link.textContent).indexOf(q) !== -1;
            link.classList.toggle("rp-filter-hide", !match);
            if (match) visible++;
        });
        document.querySelectorAll("#rpSideNav .rp-side-group").forEach(function (group) {
            if (group.hasAttribute("hidden")) return;
            var links = group.querySelectorAll(".rp-side-link");
            var any = false;
            links.forEach(function (link) {
                if (!link.classList.contains("rp-filter-hide")) any = true;
            });
            group.classList.toggle("rp-group-empty", links.length > 0 && !any);
        });
        if (empty) empty.hidden = !q || visible > 0;
        document.body.classList.toggle("rp-nav-filtering", !!q && document.body.dataset.nav === "top");
    }

    function tabDeLaPagina() {
        var path = (location.pathname || "").toLowerCase();
        if (path.indexOf("/recetas") === 0 || path.indexOf("/subrecetas") === 0) return "recetas";
        if (path.indexOf("/insumos") === 0 || path.indexOf("/stock") === 0) return "insumos";
        if (path.indexOf("/ventas") === 0 || path.indexOf("/rankingventas") === 0) return "ventas";
        if (path.indexOf("/finanzas") === 0 || path.indexOf("/tesoreria") === 0 || path.indexOf("/cajas") === 0 || path.indexOf("/gastos") === 0 || path.indexOf("/analisis") === 0) return "finanzas";
        if (path.indexOf("/proveedores") === 0 || path.indexOf("/compras") === 0 || path.indexOf("/ordenes") === 0 || path.indexOf("/pedidos") === 0) return "proveedores";
        return "";
    }

    function markTabs() {
        var open = document.body.dataset.side === "overlay";
        var current = tabDeLaPagina();
        document.querySelectorAll("#rpTabbar [data-tab]").forEach(function (el) {
            var tab = el.getAttribute("data-tab");
            var on = tab === "mas" ? open : (tab === current && !open);
            el.classList.toggle("is-on", on);
            if (tab === "mas") el.setAttribute("aria-expanded", open ? "true" : "false");
        });
    }

    function bootResize() {
        var handle = document.getElementById("rpResize");
        if (!handle || handle.dataset.bound) return;
        handle.dataset.bound = "1";
        handle.addEventListener("pointerdown", function (e) {
            if (e.button !== 0 || window.innerWidth <= 1024 || document.body.dataset.nav === "top") return;
            e.preventDefault();
            handle.setPointerCapture(e.pointerId);
            document.body.classList.add("rp-resizing");
            function widthFrom(ev) {
                var sidebar = document.getElementById("rpSidebar");
                var rect = sidebar ? sidebar.getBoundingClientRect() : { left: 0, right: 0 };
                var size = document.body.dataset.nav === "right" ? rect.right - ev.clientX : ev.clientX - rect.left;
                return Math.max(64, Math.min(MAX_W, size));
            }
            function move(ev) {
                var w = widthFrom(ev);
                var icons = w < ICON_AT;
                document.body.dataset.side = icons ? "icons" : "full";
                document.body.dataset.pref = icons ? "icons" : "full";
                writePanel(icons ? ICON_W : w);
            }
            function end(ev) {
                handle.removeEventListener("pointermove", move);
                handle.removeEventListener("pointerup", end);
                handle.removeEventListener("pointercancel", end);
                document.body.classList.remove("rp-resizing");
                var w = Math.round(widthFrom(ev));
                var cur = readSide();
                if (w < ICON_AT) {
                    cur.mode = "icons";
                    cur.open = "icons";
                } else {
                    cur.mode = "full";
                    cur.open = "full";
                    cur.w = clampWidth(w);
                }
                writeSide(cur);
                applySide();
            }
            handle.addEventListener("pointermove", move);
            handle.addEventListener("pointerup", end);
            handle.addEventListener("pointercancel", end);
        });
    }

    function toggleMenu(e) {
        if (e) { e.preventDefault(); e.stopPropagation(); }
        if (readNav() === "top") {
            var topNow = readSide();
            if (topNow.mode === "hidden") setSide(topNow.open || "full");
            else setSide("hidden");
            return;
        }
        if (isPhone()) {
            var open = document.body.classList.toggle("rp-nav-open");
            if (open) document.body.dataset.rpNavAt = String(Date.now());
            applySide();
            return;
        }
        if (isTablet()) {
            var tabletNow = readSide();
            if (tabletNow.mode === "hidden") setSide(tabletNow.open || "full");
            else if (document.body.dataset.side === "icons") setSide("full");
            else setSide("icons");
            return;
        }
        var cur = readSide();
        if (cur.mode === "hidden") setSide(cur.open || "full");
        else setSide("hidden");
    }

    function closeOverlay() {
        var abiertoEn = Number(document.body.dataset.rpNavAt || 0);
        if (abiertoEn && Date.now() - abiertoEn < 450) return;
        document.body.classList.remove("rp-nav-open");
        if (isTablet()) setSide("hidden");
        else applySide();
    }

    function bootNavPersonal() {
        var nav = document.getElementById("rpSideNav");
        var arrangeBtn = document.getElementById("rpArrangeBtn");
        var styleBtn = document.getElementById("rpStyleBtn");
        var hint = document.getElementById("rpNavHint");
        var hintText = document.getElementById("rpNavHintText");
        var hintReset = document.getElementById("rpNavHintReset");
        var pop = document.getElementById("rpStylePop");
        var popName = document.getElementById("rpStylePopName");
        var customInput = document.getElementById("rpStyleCustom");
        if (!nav || !arrangeBtn || !styleBtn || nav.dataset.rpPersonal) return;
        nav.dataset.rpPersonal = "1";

        var ORDER_KEY = "rp_nav_order";
        var STYLE_KEY = "rp_nav_styles";
        var arrangeOn = false;
        var styleOn = false;
        var styleTarget = null;
        var styleTargetPart = "title";
        var styleMap = {};
        var dragY = 0;
        var scrollTimer = 0;

        function slug(value) {
            return String(value || "").trim().toLowerCase()
                .normalize("NFD").replace(/[\u0300-\u036f]/g, "")
                .replace(/[^a-z0-9]+/g, "-").replace(/^-+|-+$/g, "");
        }

        function styleKey(link, index) {
            var existing = link.getAttribute("data-rp-style-key");
            if (existing) return existing;
            var href = link.getAttribute("href");
            var key = "";
            if (href && href !== "#") {
                try { key = "url-" + slug(new URL(href, window.location.origin).pathname); } catch (e) { }
            }
            if (!key && link.getAttribute("data-rp-alta")) key = "alta-" + slug(link.getAttribute("data-rp-alta"));
            if (!key) key = "item-" + slug(link.getAttribute("title") || link.textContent) + "-" + index;
            link.setAttribute("data-rp-style-key", key);
            return key;
        }

        Array.prototype.forEach.call(nav.querySelectorAll(".rp-side-link"), function (link, index) {
            styleKey(link, index);
            link.setAttribute("draggable", "false");
            link.setAttribute("data-rp-home", link.closest(".rp-side-group")?.id || "");
            link.setAttribute("data-rp-order", String(index));
        });

        function readJson(key) {
            try {
                var raw = JSON.parse(localStorage.getItem(key) || "null");
                return raw && typeof raw === "object" ? raw : null;
            } catch (e) { return null; }
        }

        function normHex(color) {
            var c = String(color || "").trim().toLowerCase();
            if (/^#[0-9a-f]{3}$/.test(c)) return "#" + c[1] + c[1] + c[2] + c[2] + c[3] + c[3];
            return /^#[0-9a-f]{6}$/.test(c) ? c : "";
        }

        function readStyle(raw) {
            if (typeof raw === "string") return { color: normHex(raw), bold: false, underline: false };
            if (!raw || typeof raw !== "object") return { color: "", bold: false, underline: false };
            return {
                color: normHex(raw.color),
                bold: raw.bold === true,
                underline: raw.underline === true
            };
        }

        function partStorageKey(link, part) {
            var key = link && link.getAttribute("data-rp-style-key");
            return part === "subtitle" ? key + "::subtitle" : key;
        }

        function paintStyle(link, style, part) {
            if (!link) return;
            var suffix = part === "subtitle" ? "subtitle" : "title";
            var variable = part === "subtitle" ? "--rp-subtitle-letter" : "--rp-title-letter";
            link.classList.toggle("has-rp-" + suffix + "-color", !!style.color);
            link.classList.toggle("has-rp-" + suffix + "-bold", !!style.bold);
            link.classList.toggle("has-rp-" + suffix + "-underline", !!style.underline);
            if (style.color) link.style.setProperty(variable, style.color);
            else link.style.removeProperty(variable);
        }

        function styleFromLink(link, part) {
            var key = partStorageKey(link, part);
            if (key && Object.prototype.hasOwnProperty.call(styleMap, key)) return readStyle(styleMap[key]);
            var suffix = part === "subtitle" ? "subtitle" : "title";
            var variable = part === "subtitle" ? "--rp-subtitle-letter" : "--rp-title-letter";
            return {
                color: link && link.classList.contains("has-rp-" + suffix + "-color") ? normHex(link.style.getPropertyValue(variable)) : "",
                bold: !!(link && link.classList.contains("has-rp-" + suffix + "-bold")),
                underline: !!(link && link.classList.contains("has-rp-" + suffix + "-underline"))
            };
        }

        function applyOrder() {
            var order = readJson(ORDER_KEY);
            if (!order || Array.isArray(order)) return;
            var links = {};
            nav.querySelectorAll(".rp-side-link[data-rp-style-key]").forEach(function (link) {
                links[link.getAttribute("data-rp-style-key")] = link;
            });
            Object.keys(order).forEach(function (groupId) {
                var container = nav.querySelector("#" + CSS.escape(groupId) + " > .rp-side-links");
                if (!container || !Array.isArray(order[groupId])) return;
                order[groupId].forEach(function (key) {
                    if (links[key]) container.appendChild(links[key]);
                });
            });
        }

        function saveOrder() {
            var order = {};
            nav.querySelectorAll(":scope > .rp-side-group[id]").forEach(function (group) {
                var container = group.querySelector(":scope > .rp-side-links");
                if (!container) return;
                order[group.id] = Array.prototype.map.call(container.querySelectorAll(":scope > .rp-side-link"), function (link) {
                    return link.getAttribute("data-rp-style-key");
                }).filter(Boolean);
            });
            try { localStorage.setItem(ORDER_KEY, JSON.stringify(order)); } catch (e) { }
        }

        function resetOrder() {
            try { localStorage.removeItem(ORDER_KEY); } catch (e) { }
            var links = Array.prototype.slice.call(nav.querySelectorAll(".rp-side-link[data-rp-home]"));
            links.sort(function (a, b) {
                return Number(a.getAttribute("data-rp-order")) - Number(b.getAttribute("data-rp-order"));
            });
            links.forEach(function (link) {
                var groupId = link.getAttribute("data-rp-home");
                var container = groupId ? nav.querySelector("#" + CSS.escape(groupId) + " > .rp-side-links") : null;
                if (container) container.appendChild(link);
            });
        }

        function applyStyles() {
            styleMap = readJson(STYLE_KEY) || {};
            nav.querySelectorAll(".rp-side-link[data-rp-style-key]").forEach(function (link) {
                var titleStyle = readStyle(styleMap[partStorageKey(link, "title")]);
                var subtitleStyle = readStyle(styleMap[partStorageKey(link, "subtitle")]);
                if (titleStyle.color || titleStyle.bold || titleStyle.underline) paintStyle(link, titleStyle, "title");
                if (subtitleStyle.color || subtitleStyle.bold || subtitleStyle.underline) paintStyle(link, subtitleStyle, "subtitle");
            });
        }

        function saveStyles() {
            try { localStorage.setItem(STYLE_KEY, JSON.stringify(styleMap)); } catch (e) { }
        }

        function markControls(style) {
            if (!pop) return;
            var color = normHex(style.color);
            pop.querySelectorAll("[data-rp-swatch]").forEach(function (btn) {
                var value = btn.getAttribute("data-rp-swatch");
                var on = value === "reset" ? !color : normHex(value) === color;
                btn.classList.toggle("is-on", on);
                btn.setAttribute("aria-pressed", on ? "true" : "false");
            });
            pop.querySelectorAll("[data-rp-style]").forEach(function (btn) {
                var kind = btn.getAttribute("data-rp-style");
                var on = kind === "bold" ? !!style.bold : !!style.underline;
                btn.classList.toggle("is-on", on);
                btn.setAttribute("aria-pressed", on ? "true" : "false");
            });
            if (customInput && color) customInput.value = color;
        }

        function setLinkStyle(link, part, patch) {
            var style = styleFromLink(link, part);
            if (Object.prototype.hasOwnProperty.call(patch, "color")) style.color = normHex(patch.color);
            if (Object.prototype.hasOwnProperty.call(patch, "bold")) style.bold = !!patch.bold;
            if (Object.prototype.hasOwnProperty.call(patch, "underline")) style.underline = !!patch.underline;
            paintStyle(link, style, part);
            var key = partStorageKey(link, part);
            if (style.color || style.bold || style.underline) styleMap[key] = style;
            else delete styleMap[key];
            saveStyles();
            markControls(style);
        }

        function resetStyles() {
            styleMap = {};
            try { localStorage.removeItem(STYLE_KEY); } catch (e) { }
            nav.querySelectorAll(".rp-side-link").forEach(function (link) {
                link.classList.remove(
                    "has-rp-color", "has-rp-bold", "has-rp-underline",
                    "has-rp-title-color", "has-rp-title-bold", "has-rp-title-underline",
                    "has-rp-subtitle-color", "has-rp-subtitle-bold", "has-rp-subtitle-underline"
                );
                link.style.removeProperty("--rp-letter");
                link.style.removeProperty("--rp-title-letter");
                link.style.removeProperty("--rp-subtitle-letter");
            });
            markControls({ color: "", bold: false, underline: false });
        }

        function closeStylePop() {
            styleTarget = null;
            styleTargetPart = "title";
            nav.querySelectorAll(".is-style-target").forEach(function (link) { link.classList.remove("is-style-target"); });
            if (pop) pop.hidden = true;
        }

        function placeStylePop() {
            if (!pop || !styleTarget || pop.hidden) return;
            var rect = styleTarget.getBoundingClientRect();
            var width = pop.offsetWidth || 236;
            var height = pop.offsetHeight || 210;
            var left = rect.right + 10;
            if (left + width > window.innerWidth - 8) left = Math.max(8, rect.left - width - 10);
            var top = Math.max(8, rect.top);
            if (top + height > window.innerHeight - 8) top = Math.max(8, window.innerHeight - height - 8);
            pop.style.left = left + "px";
            pop.style.top = top + "px";
        }

        function selectStyleTarget(link, clickedElement) {
            nav.querySelectorAll(".is-style-target").forEach(function (item) { item.classList.remove("is-style-target"); });
            styleTarget = link;
            styleTargetPart = clickedElement && clickedElement.closest(".rp-side-text small") ? "subtitle" : "title";
            link.classList.add("is-style-target");
            var text = link.querySelector(styleTargetPart === "subtitle" ? ".rp-side-text small" : ".rp-side-text strong");
            if (popName) popName.textContent = text ? text.textContent.trim() : "Estilo";
            var style = styleFromLink(link, styleTargetPart);
            if (customInput) customInput.value = style.color || "#d32f2f";
            markControls(style);
            pop.hidden = false;
            placeStylePop();
        }

        function lockSearch() {
            var input = document.getElementById("rpNavSearch");
            if (!input) return;
            var lock = arrangeOn || styleOn;
            if (lock && input.value) {
                input.value = "";
                input.dispatchEvent(new Event("input", { bubbles: true }));
            }
            input.disabled = lock;
        }

        function syncHint() {
            if (arrangeOn) {
                hint.hidden = false;
                hintText.textContent = "Arrastrá las categorías al orden que quieras.";
                hintReset.textContent = "Orden original";
            } else if (styleOn) {
                hint.hidden = false;
                hintText.textContent = "Tocá un título o subtítulo y elegí su estilo.";
                hintReset.textContent = "Quitar estilos";
            } else {
                hint.hidden = true;
            }
        }

        function setArrange(on) {
            if (on && styleOn) setStyle(false);
            arrangeOn = !!on;
            document.body.classList.toggle("rp-arranging", arrangeOn);
            arrangeBtn.classList.toggle("is-on", arrangeOn);
            arrangeBtn.setAttribute("aria-pressed", arrangeOn ? "true" : "false");
            arrangeBtn.title = arrangeOn ? "Terminar de ordenar" : "Ordenar las categorías";
            lockSearch();
            syncHint();
        }

        function setStyle(on) {
            if (on && arrangeOn) setArrange(false);
            styleOn = !!on;
            document.body.classList.toggle("rp-styling", styleOn);
            styleBtn.classList.toggle("is-on", styleOn);
            styleBtn.setAttribute("aria-pressed", styleOn ? "true" : "false");
            styleBtn.title = styleOn ? "Terminar los estilos" : "Cambiar el estilo de los títulos";
            if (!styleOn) closeStylePop();
            lockSearch();
            syncHint();
        }

        function beginAutoScroll() {
            if (scrollTimer) return;
            scrollTimer = window.setInterval(function () {
                var rect = nav.getBoundingClientRect();
                if (dragY < rect.top + 42) nav.scrollTop -= 16;
                else if (dragY > rect.bottom - 42) nav.scrollTop += 16;
            }, 32);
        }

        function endAutoScroll() {
            if (scrollTimer) window.clearInterval(scrollTimer);
            scrollTimer = 0;
        }

        applyOrder();
        applyStyles();
        if (pop && pop.parentElement !== document.body) document.body.appendChild(pop);

        arrangeBtn.addEventListener("click", function () { setArrange(!arrangeOn); });
        styleBtn.addEventListener("click", function () { setStyle(!styleOn); });
        hintReset.addEventListener("click", function () {
            if (arrangeOn) resetOrder();
            else if (styleOn) resetStyles();
        });
        pop.addEventListener("click", function (e) {
            if (!styleTarget) return;
            var swatch = e.target.closest("[data-rp-swatch]");
            if (swatch) {
                var value = swatch.getAttribute("data-rp-swatch");
                setLinkStyle(styleTarget, styleTargetPart, { color: value === "reset" ? "" : value });
                return;
            }
            var type = e.target.closest("[data-rp-style]");
            if (!type) return;
            var current = styleFromLink(styleTarget, styleTargetPart);
            if (type.getAttribute("data-rp-style") === "bold") setLinkStyle(styleTarget, styleTargetPart, { bold: !current.bold });
            else setLinkStyle(styleTarget, styleTargetPart, { underline: !current.underline });
        });
        customInput.addEventListener("input", function () {
            if (styleTarget) setLinkStyle(styleTarget, styleTargetPart, { color: customInput.value });
        });

        nav.addEventListener("pointerdown", function (e) {
            if (!arrangeOn || e.button !== 0) return;
            var item = e.target.closest(".rp-side-link");
            if (!item || !nav.contains(item)) return;
            e.preventDefault();
            try { nav.setPointerCapture(e.pointerId); } catch (err) { }
            var startX = e.clientX;
            var startY = e.clientY;
            var pointerId = e.pointerId;
            var moved = false;
            function move(ev) {
                if (!moved && Math.abs(ev.clientX - startX) < 4 && Math.abs(ev.clientY - startY) < 4) return;
                if (!moved) {
                    moved = true;
                    item.classList.add("is-dragging");
                    document.body.classList.add("rp-nav-dragging");
                    beginAutoScroll();
                }
                dragY = ev.clientY;
                var hit = document.elementFromPoint(ev.clientX, ev.clientY);
                if (!hit || !nav.contains(hit)) return;
                var over = hit.closest(".rp-side-link");
                if (over && over !== item) {
                    var rect = over.getBoundingClientRect();
                    var container = over.parentElement;
                    if (ev.clientY < rect.top + rect.height / 2) container.insertBefore(item, over);
                    else container.insertBefore(item, over.nextElementSibling);
                    return;
                }
                var targetGroup = hit.closest(".rp-side-group");
                var targetContainer = targetGroup && targetGroup.querySelector(":scope > .rp-side-links");
                if (!targetContainer || over) return;
                var currentGroup = item.closest(".rp-side-group");
                if (targetGroup !== currentGroup) {
                    targetContainer.appendChild(item);
                    return;
                }
                var siblings = Array.prototype.filter.call(targetContainer.querySelectorAll(":scope > .rp-side-link"), function (link) {
                    return link !== item && !link.classList.contains("rp-filter-hide");
                });
                if (!siblings.length) return;
                var firstRect = siblings[0].getBoundingClientRect();
                var lastRect = siblings[siblings.length - 1].getBoundingClientRect();
                if (ev.clientY < firstRect.top) targetContainer.insertBefore(item, siblings[0]);
                else if (ev.clientY > lastRect.bottom) targetContainer.appendChild(item);
            }
            function end() {
                document.removeEventListener("pointermove", move);
                document.removeEventListener("pointerup", end);
                document.removeEventListener("pointercancel", end);
                item.classList.remove("is-dragging");
                document.body.classList.remove("rp-nav-dragging");
                try { nav.releasePointerCapture(pointerId); } catch (err) { }
                endAutoScroll();
                if (moved) saveOrder();
            }
            document.addEventListener("pointermove", move);
            document.addEventListener("pointerup", end);
            document.addEventListener("pointercancel", end);
        });

        nav.addEventListener("scroll", function () { if (styleTarget) placeStylePop(); }, { passive: true });
        window.addEventListener("resize", function () { if (styleTarget) placeStylePop(); });
        document.addEventListener("click", function (e) {
            if (e.target.closest("#rpArrangeBtn, #rpStyleBtn, #rpNavHintReset, #rpStylePop")) return;
            if (!arrangeOn && !styleOn) return;
            var link = e.target.closest("#rpSideNav .rp-side-link");
            if (!link) {
                if (styleOn) closeStylePop();
                return;
            }
            e.preventDefault();
            e.stopPropagation();
            if (styleOn) selectStyleTarget(link, e.target);
        }, true);
        document.addEventListener("keydown", function (e) {
            if (e.key === "Escape" && (arrangeOn || styleOn) && !document.querySelector(".modal.show")) {
                setArrange(false);
                setStyle(false);
                return;
            }
            if (e.key !== "Enter" || !styleOn) return;
            var link = e.target.closest && e.target.closest("#rpSideNav .rp-side-link");
            if (!link) return;
            e.preventDefault();
            selectStyleTarget(link, e.target);
        }, true);
    }

    document.addEventListener("DOMContentLoaded", function () {
        if (!document.body.classList.contains("rp-app")) return;
        applyTheme(localStorage.getItem(PREF_THEME) === "dark" ? "dark" : "light");
        applySide();
        bootResize();
        filterNav();
        bootNavPersonal();

        var search = document.getElementById("rpNavSearch");
        if (search) search.addEventListener("input", filterNav);

        var sideNav = document.getElementById("rpSidebar");
        if (sideNav) sideNav.addEventListener("mouseover", placeOpenMenus);

        var searchOpen = document.getElementById("rpSearchOpen");
        if (searchOpen) searchOpen.addEventListener("click", function () {
            setSide("full");
            var input = document.getElementById("rpNavSearch");
            if (input) setTimeout(function () { input.focus(); }, 180);
        });

        document.addEventListener("click", function (e) {
            if (document.body.dataset.nav === "top") {
                var label = e.target.closest("#rpSidebar .rp-side-label");
                if (label) {
                    var group = label.closest(".rp-side-group");
                    var wasOpen = group && group.classList.contains("is-open");
                    closeNavMenus();
                    if (group && !wasOpen) group.classList.add("is-open");
                    placeOpenMenus();
                    return;
                }
                if (e.target.closest("#rpSidebar .rp-side-link")) closeNavMenus();
                else if (!e.target.closest("#rpSidebar .rp-side-links")) closeNavMenus();
            }
            var themeBtn = e.target.closest("[data-rp-theme]");
            if (themeBtn) {
                applyTheme(themeBtn.getAttribute("data-rp-theme"));
                return;
            }
            var modeBtn = e.target.closest("[data-rp-mode]");
            if (modeBtn) {
                setSide(modeBtn.getAttribute("data-rp-mode"));
                return;
            }
            if (e.target.closest("#rpMenuBtn") || e.target.closest("#rpTabMore")) {
                toggleMenu(e);
                return;
            }
            if (e.target.closest("#rpBackdrop")) {
                closeOverlay();
                return;
            }
            var link = e.target.closest(".rp-sidebar .rp-side-link");
            if (link && (isPhone() || document.body.dataset.side === "tablet-open" || document.body.dataset.side === "overlay")) {
                document.body.classList.remove("rp-nav-open");
                if (isTablet() && document.body.dataset.side === "tablet-open") {
                    /* el panel flotante se cierra al navegar, el modo elegido se conserva */
                }
                applySide();
            }
        });

        document.addEventListener("keydown", function (e) {
            if (e.key === "Escape" && document.body.dataset.nav === "top") closeNavMenus();
            if (e.key === "Escape" && (document.body.dataset.side === "overlay" || document.body.dataset.side === "tablet-open")) {
                document.body.classList.remove("rp-nav-open");
                if (isTablet()) setSide("hidden");
                else applySide();
            }
        });

        window.addEventListener("resize", function () { applySide(); });
    });

    window.RpNavPlace = {
        get: readNav,
        set: setNav
    };
})();
