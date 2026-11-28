(function () {
    function authHeaders() {
        var headers = { "Content-Type": "application/json;charset=utf-8" };
        try {
            var jwt = (typeof token === "string" && token) ? token : localStorage.getItem("JwtToken");
            if (jwt) headers.Authorization = "Bearer " + jwt;
        } catch (e) { }
        return headers;
    }

    function showModal(id) {
        var el = document.getElementById(id);
        if (!el || !window.bootstrap) return;
        window.bootstrap.Modal.getOrCreateInstance(el).show();
    }

    function hideModal(id) {
        var el = document.getElementById(id);
        if (!el || !window.bootstrap) return;
        window.bootstrap.Modal.getOrCreateInstance(el).hide();
    }

    async function fetchLista(url) {
        var response = await fetch(url, { headers: authHeaders() });
        if (!response.ok) throw new Error("No se pudo cargar " + url);
        var data = await response.json();
        return Array.isArray(data) ? data : [];
    }

    function fillSelect(sel, items) {
        if (!sel) return;
        var $el = window.jQuery ? window.jQuery(sel) : null;
        if ($el && $el.data("select2")) $el.select2("destroy");
        sel.innerHTML = "";
        var ph = document.createElement("option");
        ph.value = "";
        ph.textContent = "Seleccionar";
        ph.disabled = true;
        ph.selected = true;
        sel.appendChild(ph);
        items.forEach(function (item) {
            var id = item.Id != null ? item.Id : item.id;
            var nombre = item.Nombre != null ? item.Nombre : item.nombre;
            if (id == null) return;
            sel.appendChild(new Option(nombre || "", String(id)));
        });
    }

    function numeroOpcional(id) {
        var el = document.getElementById(id);
        var raw = (el && el.value ? el.value : "").trim().replace(",", ".");
        if (!raw) return null;
        var n = Number(raw);
        return Number.isFinite(n) ? n : null;
    }

    function texto(id) {
        var el = document.getElementById(id);
        return (el && el.value ? el.value : "").trim();
    }

    function marcar(el, invalido) {
        if (!el) return;
        el.classList.toggle("is-invalid", !!invalido);
        el.classList.toggle("is-valid", !invalido && el.value);
    }

    var unidades = [];

    function unidadesMarcadas() {
        return Array.from(document.querySelectorAll("#gaInsUnList .ga-un-check:checked"))
            .map(function (cb) { return Number(cb.value); })
            .filter(function (n) { return n > 0; });
    }

    function textoUnidades() {
        var btn = document.getElementById("gaInsUnBtn");
        if (!btn) return;
        var labels = Array.from(document.querySelectorAll("#gaInsUnList .ga-un-check:checked"))
            .map(function (cb) { return (cb.nextElementSibling && cb.nextElementSibling.textContent) || ""; })
            .filter(Boolean);
        btn.textContent = labels.length ? labels.join(", ") : "Seleccionar unidades";
    }

    async function cargarUnidades(marcarTodas) {
        var box = document.getElementById("gaInsUnList");
        if (!box) return;
        if (!unidades.length) unidades = await fetchLista("/UnidadesNegocio/Lista");
        box.innerHTML = "";
        var all = document.createElement("div");
        all.className = "form-check";
        all.innerHTML = '<input class="form-check-input" type="checkbox" id="gaInsUnTodas"><label class="form-check-label" for="gaInsUnTodas">Seleccionar todos</label>';
        box.appendChild(all);
        unidades.forEach(function (u) {
            var id = u.Id != null ? u.Id : u.id;
            var nombre = u.Nombre != null ? u.Nombre : u.nombre;
            var row = document.createElement("div");
            row.className = "form-check";
            row.innerHTML = '<input class="form-check-input ga-un-check" type="checkbox" value="' + id + '" id="gaInsUn' + id + '">' +
                '<label class="form-check-label" for="gaInsUn' + id + '"></label>';
            row.querySelector("label").textContent = nombre || "";
            box.appendChild(row);
        });
        var master = document.getElementById("gaInsUnTodas");
        if (master) {
            master.addEventListener("change", function () {
                box.querySelectorAll(".ga-un-check").forEach(function (cb) { cb.checked = master.checked; });
                textoUnidades();
            });
        }
        box.querySelectorAll(".ga-un-check").forEach(function (cb) {
            cb.addEventListener("change", textoUnidades);
        });
        if (marcarTodas && master) {
            master.checked = true;
            master.dispatchEvent(new Event("change"));
        } else {
            textoUnidades();
        }
    }

    function limpiarInsumo() {
        ["gaInsDescripcion", "gaInsSku", "gaInsPresentacion", "gaInsOrden", "gaInsCodRubro", "gaInsCodProducto", "gaInsIva"]
            .forEach(function (id) {
                var el = document.getElementById(id);
                if (el) {
                    el.value = "";
                    el.classList.remove("is-invalid", "is-valid");
                }
            });
        var activo = document.getElementById("gaInsActivo");
        if (activo) activo.checked = true;
        ["gaInsDely", "gaInsSalon"].forEach(function (id) {
            var el = document.getElementById(id);
            if (el) el.checked = false;
        });
        if (window.KyoSelect2) {
            KyoSelect2.setValue(document.getElementById("gaInsUm"), "");
            KyoSelect2.setValue(document.getElementById("gaInsCat"), "");
            KyoSelect2.setValue(document.getElementById("gaInsTipo"), "");
        }
    }

    async function abrirInsumo() {
        if (document.getElementById("chkStockSalon") && typeof window.nuevoInsumo === "function") {
            window.nuevoInsumo();
            return;
        }
        try {
            limpiarInsumo();
            var listas = await Promise.all([
                fetchLista("/UnidadesMedida/Lista"),
                fetchLista("/InsumosCategoria/Lista"),
                fetchLista("/InsumosTipo/Lista"),
                cargarUnidades(true)
            ]);
            fillSelect(document.getElementById("gaInsUm"), listas[0]);
            fillSelect(document.getElementById("gaInsCat"), listas[1]);
            fillSelect(document.getElementById("gaInsTipo"), listas[2]);
            showModal("gaModalInsumo");
        } catch (err) {
            if (typeof errorModal === "function") errorModal(err.message || "No se pudo abrir el alta de insumo.");
        }
    }

    async function guardarInsumo() {
        var desc = document.getElementById("gaInsDescripcion");
        var sku = document.getElementById("gaInsSku");
        var um = document.getElementById("gaInsUm");
        var cat = document.getElementById("gaInsCat");
        var unBtn = document.getElementById("gaInsUnBtn");
        var idsUn = unidadesMarcadas();
        marcar(desc, !texto("gaInsDescripcion"));
        marcar(sku, !texto("gaInsSku"));
        marcar(um, !um || !um.value);
        marcar(cat, !cat || !cat.value);
        if (unBtn) unBtn.classList.toggle("is-invalid", idsUn.length === 0);
        if (!texto("gaInsDescripcion") || !texto("gaInsSku") || !um.value || !cat.value || !idsUn.length) {
            if (typeof errorModal === "function") errorModal("Completá descripción, SKU, unidad, categoría y al menos una unidad de negocio.");
            return;
        }

        var payload = {
            Id: 0,
            Descripcion: texto("gaInsDescripcion"),
            Sku: texto("gaInsSku"),
            Presentacion: texto("gaInsPresentacion"),
            IdTipo: (function () {
                var el = document.getElementById("gaInsTipo");
                var n = parseInt(el && el.value, 10);
                return Number.isFinite(n) && n > 0 ? n : null;
            })(),
            Orden: numeroOpcional("gaInsOrden"),
            Activo: !!document.getElementById("gaInsActivo").checked,
            CodRubro: texto("gaInsCodRubro"),
            CodProducto: texto("gaInsCodProducto"),
            StockDely: !!document.getElementById("gaInsDely").checked,
            StockSalon: !!document.getElementById("gaInsSalon").checked,
            IvaPorc: numeroOpcional("gaInsIva"),
            IdUnidadMedida: parseInt(um.value, 10),
            IdCategoria: parseInt(cat.value, 10),
            InsumosUnidadesNegocios: idsUn.map(function (id) { return { IdUnidadNegocio: id }; }),
            InsumosProveedores: []
        };

        var response = await fetch("/Insumos/Insertar", {
            method: "POST",
            headers: authHeaders(),
            body: JSON.stringify(payload)
        });
        var data = await response.json();
        if (!data || data.valor === false) {
            if (typeof errorModal === "function") errorModal((data && data.mensaje) || "No se pudo registrar el insumo.");
            return;
        }
        if (typeof exitoModal === "function") exitoModal(data.mensaje || "Insumo registrado correctamente");
        if (document.getElementById("grd_Insumos")) {
            if (typeof window.aplicarFiltrosInsumos === "function") window.aplicarFiltrosInsumos();
            else if (typeof window.aplicarFiltros === "function") window.aplicarFiltros();
        }
        document.dispatchEvent(new CustomEvent("rp-alta-guardada", { detail: { tipo: "insumo" } }));
        limpiarInsumo();
        await cargarUnidades(true);
    }

    function limpiarUsuario() {
        ["gaUsrUsuario", "gaUsrNombre", "gaUsrApellido", "gaUsrDni", "gaUsrTelefono", "gaUsrDireccion", "gaUsrClave"]
            .forEach(function (id) {
                var el = document.getElementById(id);
                if (el) {
                    el.value = "";
                    el.classList.remove("is-invalid", "is-valid");
                }
            });
        var todas = document.getElementById("gaUsrTodas");
        if (todas) todas.checked = true;
    }

    async function abrirUsuario() {
        if (document.getElementById("formEditarUsuario") && typeof window.nuevoUsuario === "function") {
            window.nuevoUsuario();
            return;
        }
        try {
            limpiarUsuario();
            var listas = await Promise.all([
                fetchLista("/Roles/Lista"),
                fetchLista("/EstadosUsuarios/Lista")
            ]);
            fillSelect(document.getElementById("gaUsrRol"), listas[0]);
            fillSelect(document.getElementById("gaUsrEstado"), listas[1]);
            showModal("gaModalUsuario");
        } catch (err) {
            if (typeof errorModal === "function") errorModal(err.message || "No se pudo abrir el alta de usuario.");
        }
    }

    async function guardarUsuario() {
        var usuario = document.getElementById("gaUsrUsuario");
        var nombre = document.getElementById("gaUsrNombre");
        var clave = document.getElementById("gaUsrClave");
        var rol = document.getElementById("gaUsrRol");
        var estado = document.getElementById("gaUsrEstado");
        marcar(usuario, !texto("gaUsrUsuario"));
        marcar(nombre, !texto("gaUsrNombre"));
        marcar(clave, !texto("gaUsrClave"));
        marcar(rol, !rol || !rol.value);
        marcar(estado, !estado || !estado.value);
        if (!texto("gaUsrUsuario") || !texto("gaUsrNombre") || !texto("gaUsrClave") || !rol.value || !estado.value) {
            if (typeof errorModal === "function") errorModal("Completá usuario, nombre, contraseña, rol y estado.");
            return;
        }

        var unidadesPayload = [];
        if (document.getElementById("gaUsrTodas") && document.getElementById("gaUsrTodas").checked) {
            var lista = unidades.length ? unidades : await fetchLista("/UnidadesNegocio/Lista");
            unidades = lista;
            unidadesPayload = lista.map(function (u) {
                return {
                    IdUnidadNegocio: u.Id != null ? u.Id : u.id,
                    Enabled: true,
                    TodosLocales: true,
                    LocalesIds: []
                };
            });
        }

        var payload = {
            Id: 0,
            Usuario: texto("gaUsrUsuario"),
            Nombre: texto("gaUsrNombre"),
            Apellido: texto("gaUsrApellido"),
            Dni: texto("gaUsrDni"),
            Telefono: texto("gaUsrTelefono"),
            Direccion: texto("gaUsrDireccion"),
            IdRol: parseInt(rol.value, 10),
            IdEstado: parseInt(estado.value, 10),
            Contrasena: texto("gaUsrClave"),
            CambioAdmin: 1,
            Unidades: unidadesPayload
        };

        var response = await fetch("/Usuarios/Insertar", {
            method: "POST",
            headers: authHeaders(),
            body: JSON.stringify(payload)
        });
        var data = await response.json();
        if (!data || data.valor === false) {
            if (typeof errorModal === "function") errorModal((data && data.mensaje) || "No se pudo registrar el usuario.");
            return;
        }
        if (typeof exitoModal === "function") exitoModal("Usuario registrado correctamente");
        if (typeof window.listaUsuarios === "function") window.listaUsuarios();
        document.dispatchEvent(new CustomEvent("rp-alta-guardada", { detail: { tipo: "usuario" } }));
        hideModal("gaModalUsuario");
    }

    document.addEventListener("click", function (e) {
        var alta = e.target.closest("[data-rp-alta]");
        if (alta) {
            e.preventDefault();
            var tipo = alta.getAttribute("data-rp-alta");
            if (tipo === "insumo") abrirInsumo();
            else if (tipo === "usuario") abrirUsuario();
        }

        var unBtn = e.target.closest("#gaInsUnBtn");
        var list = document.getElementById("gaInsUnList");
        if (unBtn && list) {
            list.classList.toggle("d-none");
            return;
        }
        if (list && !list.classList.contains("d-none") && !e.target.closest("#gaInsUnList")) {
            list.classList.add("d-none");
        }
    });

    document.addEventListener("DOMContentLoaded", function () {
        var btnIns = document.getElementById("gaInsGuardar");
        var btnUsr = document.getElementById("gaUsrGuardar");
        if (btnIns) btnIns.addEventListener("click", function () {
            if (typeof withBusy === "function") withBusy(btnIns, guardarInsumo);
            else guardarInsumo();
        });
        if (btnUsr) btnUsr.addEventListener("click", function () {
            if (typeof withBusy === "function") withBusy(btnUsr, guardarUsuario);
            else guardarUsuario();
        });
    });

    window.rpAbrirAlta = function (tipo) {
        if (tipo === "insumo") return abrirInsumo();
        if (tipo === "usuario") return abrirUsuario();
    };
})();
