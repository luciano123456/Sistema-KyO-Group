using SistemaKyoGroup.Application.Models.ViewModels;
using SistemaKyoGroup.DAL.Repository;
using SistemaKyoGroup.Models;
using System.Text.Json;

namespace SistemaKyoGroup.Application.Helpers;

public static class ProveedoresImportador
{
    public const string Alta = "alta";
    public const string Actualizacion = "actualizacion";
    public const string Error = "error";
    public const string NoEncontrado = "noencontrado";
    public const string Repetido = "repetido";
    public const string SinCambios = "sincambios";

    public static ProveedorImportPlan Analizar(
        ProveedoresExcelLectura lectura,
        IReadOnlyList<Proveedor> existentes,
        IReadOnlyList<ProveedorRubro>? rubros = null,
        IReadOnlyList<ProveedorSubrubro>? subrubros = null,
        IReadOnlyList<ProveedorFormaPago>? formasPago = null)
    {
        var catalogoRubro = IndiceCatalogo.Crear(rubros?.Select(r => (r.Id, r.Nombre)));
        var catalogoSub = IndiceCatalogo.Crear(subrubros?.Select(r => (r.Id, r.Nombre)));
        var catalogoForma = IndiceCatalogo.Crear(formasPago?.Select(r => (r.Id, r.Nombre)));
        var preview = new VMProveedorImportacion
        {
            Hoja = lectura.Hoja,
            Modo = lectura.Modo,
            IncluyeImpuestos = lectura.IncluyeImpuestos,
            Columnas = lectura.Columnas.ToList()
        };

        if (!string.IsNullOrWhiteSpace(lectura.Error))
        {
            preview.Ok = false;
            preview.Error = lectura.Error;
            preview.Confirmacion = lectura.Error;
            return new ProveedorImportPlan { Preview = preview };
        }

        var indice = Indice.Crear(existentes);
        var destinos = new Dictionary<int, Destino>();
        var altas = new List<Destino>();
        var esParametros = lectura.Modo == ProveedoresExcelParser.ModoParametros;
        var columnas = new HashSet<string>(lectura.Columnas, StringComparer.Ordinal);

        foreach (var fila in lectura.Filas)
        {
            var vm = CrearVm(fila, esParametros);
            CompletarFaltantes(vm, fila, columnas, esParametros, lectura.IncluyeImpuestos);
            preview.Filas.Add(vm);

            if (fila.Errores.Count > 0)
            {
                vm.Estado = Error;
                vm.Bloquea = true;
                continue;
            }

            var match = indice.Resolver(fila, esParametros);
            if (match.Ambiguo)
            {
                vm.Estado = Error;
                vm.Bloquea = false;
                vm.Errores.Add(match.Mensaje ?? "Coincidencia ambigua");
                continue;
            }

            if (match.ConflictoCuit)
            {
                vm.Estado = Error;
                vm.Bloquea = false;
                vm.Errores.Add(match.Mensaje ?? "El CUIT no coincide con el proveedor encontrado");
                if (match.Proveedor != null)
                {
                    vm.IdProveedor = match.Proveedor.Id;
                    vm.NombreSistema = match.Proveedor.Nombre;
                }
                continue;
            }

            if (match.Observacion != null)
                vm.Observaciones.Add(match.Observacion);

            Destino? destino = null;
            if (match.Proveedor != null)
            {
                if (!destinos.TryGetValue(match.Proveedor.Id, out destino))
                {
                    destino = Destino.DesdeExistente(match.Proveedor, fila.FilaExcel);
                    destino.Vm = vm;
                    destinos[match.Proveedor.Id] = destino;
                }
            }
            else if (!esParametros)
            {
                destino = BuscarAltaEnCurso(altas, fila);
            }

            if (destino == null)
            {
                if (esParametros)
                {
                    vm.Estado = NoEncontrado;
                    vm.Faltantes.Add("No está cargado en proveedores");
                    continue;
                }

                var nuevo = new Proveedor { Nombre = (fila.Nombre ?? "").Trim() };
                destino = Destino.AltaNueva(nuevo, fila.FilaExcel);
                destino.Vm = vm;
                Aplicar(destino, fila, esParametros, lectura.IncluyeImpuestos, catalogoRubro, catalogoSub, catalogoForma);
                altas.Add(destino);
                vm.Estado = Alta;
                vm.Coincidencia = "Nueva";
                vm.NombreSistema = "Nuevo";
                continue;
            }

            vm.IdProveedor = destino.EsAlta ? null : destino.Original.Id;
            vm.NombreSistema = destino.EsAlta ? "Nuevo (misma fila del archivo)" : destino.Original.Nombre;
            vm.Coincidencia = destino.EsAlta ? "Archivo" : match.Coincidencia;
            if (destino.Vm == null) destino.Vm = vm;

            var esDuena = destino.FilaDuena == fila.FilaExcel && destino.Campos.Count == 0;
            var contradice = false;
            if (!esDuena && destino.Campos.Count > 0)
            {
                if (Contradice(destino, fila, esParametros, lectura.IncluyeImpuestos))
                {
                    contradice = true;
                }
            }

            if (contradice)
            {
                vm.Estado = Error;
                vm.Bloquea = false;
                vm.Errores.Add($"Mismo CUIT o nombre que la fila {destino.FilaDuena} ({destino.Entidad.Nombre}). Los datos no coinciden, así que esta fila no se importa.");
                continue;
            }

            var aporto = Aplicar(destino, fila, esParametros, lectura.IncluyeImpuestos, catalogoRubro, catalogoSub, catalogoForma);

            if (esDuena)
            {
                var cambio = Firma(destino.Entidad) != Firma(destino.Original);
                vm.Estado = destino.EsAlta ? Alta : (cambio ? Actualizacion : SinCambios);
            }
            else if (aporto)
            {
                vm.Estado = Repetido;
                vm.Observaciones.Add($"Se suma a la fila {destino.FilaDuena}");
                if (destino.Vm != null && destino.Vm.Estado == SinCambios && Firma(destino.Entidad) != Firma(destino.Original))
                    destino.Vm.Estado = Actualizacion;
            }
            else
            {
                vm.Estado = Repetido;
                vm.Observaciones.Add($"Ya está en la fila {destino.FilaDuena}");
            }
        }

        if (!esParametros)
        {
            MarcarCatalogo(preview, catalogoRubro, f => f.Rubro, preview.RubrosFaltantes, "rubro", (f, v) => f.RubroInexistente = v);
            MarcarCatalogo(preview, catalogoSub, f => f.Subrubro, preview.SubrubrosFaltantes, "subrubro", (f, v) => f.SubrubroInexistente = v);
            MarcarCatalogo(preview, catalogoForma, f => f.FormaPago, preview.FormasPagoFaltantes, "forma de pago", (f, v) => f.FormaPagoInexistente = v);
        }

        var hayCatalogos = preview.RubrosFaltantes.Count + preview.SubrubrosFaltantes.Count
            + preview.FormasPagoFaltantes.Count > 0;

        var altasOk = altas.Where(a => !a.Bloqueado).Select(a => a.Entidad).ToList();
        var actualizacionesOk = destinos.Values
            .Where(d => !d.Bloqueado && !d.EsAlta && Firma(d.Entidad) != Firma(d.Original))
            .Select(d => d.Entidad)
            .ToList();

        preview.Total = preview.Filas.Count;
        preview.Altas = preview.Filas.Count(f => f.Estado == Alta);
        preview.Actualizaciones = preview.Filas.Count(f => f.Estado == Actualizacion);
        preview.SinCambios = preview.Filas.Count(f => f.Estado == SinCambios);
        preview.NoEncontrados = preview.Filas.Count(f => f.Estado == NoEncontrado);
        preview.Repetidos = preview.Filas.Count(f => f.Estado == Repetido);
        preview.Errores = preview.Filas.Count(f => f.Estado == Error);
        preview.Omitidas = preview.SinCambios + preview.NoEncontrados + preview.Repetidos;
        preview.Ok = true;
        preview.PuedeConfirmar = preview.Filas.All(f => !f.Bloquea)
            && (preview.Altas + preview.Actualizaciones > 0 || hayCatalogos);
        preview.Mensaje = ArmarMensaje(preview, esParametros);
        preview.Confirmacion = ArmarConfirmacion(preview);

        return new ProveedorImportPlan
        {
            Preview = preview,
            Altas = preview.PuedeConfirmar ? altasOk : new List<Proveedor>(),
            Actualizaciones = preview.PuedeConfirmar ? actualizacionesOk : new List<Proveedor>()
        };
    }

    private static Destino? BuscarAltaEnCurso(List<Destino> altas, ProveedorExcelFila fila)
    {
        var cuit = ProveedoresExcelParser.DigitosCuit(fila.Cuit);
        var nombre = ProveedoresExcelParser.NormalizarNombre(fila.Nombre);
        foreach (var alta in altas)
        {
            if (alta.Bloqueado) continue;
            var cuitAlta = ProveedoresExcelParser.DigitosCuit(alta.Entidad.Cuit);
            var nombreAlta = ProveedoresExcelParser.NormalizarNombre(alta.Entidad.Nombre);
            if (cuit.Length > 0 && cuit == cuitAlta) return alta;
            if (nombre.Length > 0 && nombre == nombreAlta) return alta;
        }
        return null;
    }

    private static VMProveedorImportFila CrearVm(ProveedorExcelFila fila, bool esParametros)
    {
        return new VMProveedorImportFila
        {
            Fila = fila.FilaExcel,
            Nombre = esParametros ? fila.NombreComercial : fila.Nombre,
            Fantasia = fila.Fantasia,
            NombreArchivo = string.IsNullOrWhiteSpace(fila.NombreVisible) ? null : fila.NombreVisible,
            Rubro = fila.Rubro,
            Subrubro = fila.Subrubro,
            Cuit = fila.Cuit,
            FormaPago = fila.FormaPago,
            PlazoDias = fila.PlazoTexto,
            CondicionPago = fila.CondicionPago,
            Ubicacion = fila.Ubicacion,
            Telefono = fila.Telefono,
            Apodo = fila.Apodo,
            Cbu = fila.Cbu,
            PercepcionIibb = fila.PercepcionIibbTexto,
            PercepcionIva = fila.PercepcionIvaTexto,
            OtrosImpuestos = fila.OtrosImpuestosTexto,
            RetencionIibb = fila.RetencionIibbTexto,
            RetencionGanancias = fila.RetencionGananciasTexto,
            RetencionIva = fila.RetencionIvaTexto,
            Errores = fila.Errores.ToList()
        };
    }

    private static void CompletarFaltantes(
        VMProveedorImportFila vm,
        ProveedorExcelFila fila,
        HashSet<string> columnas,
        bool esParametros,
        bool incluyeImpuestos)
    {
        if (esParametros)
        {
            if (columnas.Contains("NombreComercial") && string.IsNullOrWhiteSpace(fila.NombreComercial))
                vm.Faltantes.Add("Proveedor");
            if (columnas.Contains("Cuit") && string.IsNullOrWhiteSpace(fila.Cuit))
                vm.Faltantes.Add("CUIT");
        }
        else
        {
            Falta(vm, columnas, "Nombre", fila.Nombre, "Proveedor");
            Falta(vm, columnas, "Fantasia", fila.Fantasia, "Fantasía");
            Falta(vm, columnas, "Rubro", fila.Rubro, "Rubro");
            Falta(vm, columnas, "Subrubro", fila.Subrubro, "Subrubro");
            Falta(vm, columnas, "Cuit", fila.Cuit, "CUIT");
            Falta(vm, columnas, "FormaPago", fila.FormaPago, "Forma de pago");
            if (columnas.Contains("PlazoDias") && !fila.TienePlazo && string.IsNullOrWhiteSpace(fila.PlazoTexto))
                vm.Faltantes.Add("Plazo días");
            Falta(vm, columnas, "CondicionPago", fila.CondicionPago, "Condición de pago");
            Falta(vm, columnas, "Ubicacion", fila.Ubicacion, "Ubicación");
            Falta(vm, columnas, "Telefono", fila.Telefono, "Teléfono");
            Falta(vm, columnas, "Apodo", fila.Apodo, "Apodo");
            Falta(vm, columnas, "Cbu", fila.Cbu, "CBU");
        }

        if (incluyeImpuestos || esParametros)
        {
            if (columnas.Contains("PercepcionIibb") && !fila.TienePercepcionIibb) vm.Faltantes.Add("Percepción IIBB");
            if (columnas.Contains("PercepcionIva") && !fila.TienePercepcionIva) vm.Faltantes.Add("Percepción IVA");
            if (columnas.Contains("OtrosImpuestos") && !fila.TieneOtrosImpuestos) vm.Faltantes.Add("Otros impuestos");
            if (columnas.Contains("RetencionIibb") && !fila.TieneRetencionIibb) vm.Faltantes.Add("Retención IIBB");
            if (columnas.Contains("RetencionGanancias") && !fila.TieneRetencionGanancias) vm.Faltantes.Add("Retención ganancias");
            if (columnas.Contains("RetencionIva") && !fila.TieneRetencionIva) vm.Faltantes.Add("Retención IVA");
        }

        var digitos = ProveedoresExcelParser.DigitosCuit(fila.Cuit);
        if (digitos.Length > 0 && digitos.Length != 11)
            vm.Observaciones.Add("CUIT no tiene 11 dígitos");
    }

    private static void Falta(VMProveedorImportFila vm, HashSet<string> columnas, string clave, string? valor, string etiqueta)
    {
        if (!columnas.Contains(clave)) return;
        if (string.IsNullOrWhiteSpace(valor)) vm.Faltantes.Add(etiqueta);
    }

    private static bool Contradice(Destino destino, ProveedorExcelFila fila, bool esParametros, bool incluyeImpuestos)
    {
        bool ChocaTexto(string campo, string? nuevo)
        {
            if (string.IsNullOrWhiteSpace(nuevo)) return false;
            if (!destino.Campos.Contains(campo)) return false;
            return !TextoIgual(LeerTexto(destino.Entidad, campo), nuevo);
        }

        if (!esParametros)
        {
            if (ChocaTexto("Nombre", fila.Nombre)) return true;
            if (ChocaTexto("Fantasia", fila.Fantasia)) return true;
            if (ChocaCatalogo(destino, "Rubro", fila.Rubro, destino.RubroClave)) return true;
            if (ChocaCatalogo(destino, "Subrubro", fila.Subrubro, destino.SubrubroClave)) return true;
            if (ChocaTexto("Cuit", fila.Cuit)) return true;
            if (ChocaCatalogo(destino, "FormaPago", fila.FormaPago, destino.FormaPagoClave)) return true;
            if (ChocaTexto("CondicionPago", fila.CondicionPago)) return true;
            if (ChocaTexto("Ubicacion", fila.Ubicacion)) return true;
            if (ChocaTexto("Telefono", fila.Telefono)) return true;
            if (ChocaTexto("Apodo", fila.Apodo)) return true;
            if (ChocaTexto("Cbu", fila.Cbu)) return true;
            if (fila.TienePlazo && destino.Campos.Contains("PlazoDias") && destino.Entidad.PlazoDias != fila.PlazoDias)
                return true;
        }
        else if (!string.IsNullOrWhiteSpace(fila.Cuit)
                 && string.IsNullOrWhiteSpace(destino.Original.Cuit)
                 && destino.Campos.Contains("Cuit")
                 && !TextoIgual(destino.Entidad.Cuit, fila.Cuit))
        {
            return true;
        }

        if (esParametros || incluyeImpuestos)
        {
            if (ChocaPorc("PercepcionIibb", fila.TienePercepcionIibb, fila.PercepcionIibb, destino)) return true;
            if (ChocaPorc("PercepcionIva", fila.TienePercepcionIva, fila.PercepcionIva, destino)) return true;
            if (ChocaPorc("OtrosImpuestos", fila.TieneOtrosImpuestos, fila.OtrosImpuestos, destino)) return true;
            if (ChocaPorc("RetencionIibb", fila.TieneRetencionIibb, fila.RetencionIibb, destino)) return true;
            if (ChocaPorc("RetencionGanancias", fila.TieneRetencionGanancias, fila.RetencionGanancias, destino)) return true;
            if (ChocaPorc("RetencionIva", fila.TieneRetencionIva, fila.RetencionIva, destino)) return true;
        }

        return false;
    }

    private static bool ChocaPorc(string campo, bool tiene, decimal? valor, Destino destino)
    {
        if (!tiene || !destino.Campos.Contains(campo)) return false;
        return LeerPorc(destino.Entidad, campo) != valor;
    }

    private static bool ChocaCatalogo(Destino destino, string campo, string? nuevo, string? claveActual)
    {
        if (string.IsNullOrWhiteSpace(nuevo) || !destino.Campos.Contains(campo)) return false;
        var clave = ProveedoresRubrosRepository.NormalizarNombre(nuevo);
        return clave.Length > 0 && !string.Equals(claveActual, clave, StringComparison.Ordinal);
    }

    private static bool Aplicar(
        Destino destino,
        ProveedorExcelFila fila,
        bool esParametros,
        bool incluyeImpuestos,
        IndiceCatalogo catalogoRubro,
        IndiceCatalogo catalogoSub,
        IndiceCatalogo catalogoForma)
    {
        var aporto = false;
        var e = destino.Entidad;

        void Texto(string campo, string? valor, Action<string?> set)
        {
            if (string.IsNullOrWhiteSpace(valor)) return;
            destino.Campos.Add(campo);
            if (!TextoIgual(LeerTexto(e, campo), valor))
            {
                set(valor.Trim());
                aporto = true;
            }
        }

        void Entero(string campo, bool tiene, int? valor, Action<int?> set, int? actual)
        {
            if (!tiene) return;
            destino.Campos.Add(campo);
            if (actual != valor)
            {
                set(valor);
                aporto = true;
            }
        }

        void Catalogo(string campo, string? texto, IndiceCatalogo cat, int? actual, Action<int?> setId, string? claveActual, Action<string> setClave)
        {
            if (string.IsNullOrWhiteSpace(texto)) return;
            var clave = ProveedoresRubrosRepository.NormalizarNombre(texto);
            if (clave.Length == 0) return;
            destino.Campos.Add(campo);
            if (string.IsNullOrEmpty(claveActual)) setClave(clave);
            if (cat.PorClave.TryGetValue(clave, out var id) && actual != id)
            {
                setId(id);
                aporto = true;
            }
        }

        void Porc(string campo, bool tiene, decimal? valor, Action<decimal?> set, decimal? actual)
        {
            if (!tiene) return;
            destino.Campos.Add(campo);
            if (actual != valor)
            {
                set(valor);
                aporto = true;
            }
        }

        if (!esParametros)
        {
            Texto("Nombre", fila.Nombre, v => e.Nombre = v ?? e.Nombre);
            Texto("Fantasia", fila.Fantasia, v => e.Fantasia = v);
            Catalogo("Rubro", fila.Rubro, catalogoRubro, e.IdRubro, v => e.IdRubro = v, destino.RubroClave, v => destino.RubroClave = v);
            Catalogo("Subrubro", fila.Subrubro, catalogoSub, e.IdSubrubro, v => e.IdSubrubro = v, destino.SubrubroClave, v => destino.SubrubroClave = v);
            Texto("Cuit", fila.Cuit, v => e.Cuit = v);
            Catalogo("FormaPago", fila.FormaPago, catalogoForma, e.IdFormaPago, v => e.IdFormaPago = v, destino.FormaPagoClave, v => destino.FormaPagoClave = v);
            Texto("CondicionPago", fila.CondicionPago, v => e.CondicionPago = v);
            Texto("Ubicacion", fila.Ubicacion, v => e.Ubicacion = v);
            Texto("Telefono", fila.Telefono, v => e.Telefono = v);
            Texto("Apodo", fila.Apodo, v => e.Apodo = v);
            Texto("Cbu", fila.Cbu, v => e.Cbu = v);
            Entero("PlazoDias", fila.TienePlazo, fila.PlazoDias, v => e.PlazoDias = v, e.PlazoDias);
        }
        else if (string.IsNullOrWhiteSpace(e.Cuit) && !string.IsNullOrWhiteSpace(fila.Cuit))
        {
            Texto("Cuit", fila.Cuit, v => e.Cuit = v);
        }

        if (esParametros || incluyeImpuestos)
        {
            Porc("PercepcionIibb", fila.TienePercepcionIibb, fila.PercepcionIibb, v => e.PercepcionIibb = v, e.PercepcionIibb);
            Porc("PercepcionIva", fila.TienePercepcionIva, fila.PercepcionIva, v => e.PercepcionIva = v, e.PercepcionIva);
            Porc("OtrosImpuestos", fila.TieneOtrosImpuestos, fila.OtrosImpuestos, v => e.OtrosImpuestos = v, e.OtrosImpuestos);
            Porc("RetencionIibb", fila.TieneRetencionIibb, fila.RetencionIibb, v => e.RetencionIibb = v, e.RetencionIibb);
            Porc("RetencionGanancias", fila.TieneRetencionGanancias, fila.RetencionGanancias, v => e.RetencionGanancias = v, e.RetencionGanancias);
            Porc("RetencionIva", fila.TieneRetencionIva, fila.RetencionIva, v => e.RetencionIva = v, e.RetencionIva);
        }

        return aporto;
    }

    private static string? LeerTexto(Proveedor p, string campo) => campo switch
    {
        "Nombre" => p.Nombre,
        "Fantasia" => p.Fantasia,
        "Cuit" => p.Cuit,
        "Ubicacion" => p.Ubicacion,
        "Telefono" => p.Telefono,
        "Apodo" => p.Apodo,
        "Cbu" => p.Cbu,
        "CondicionPago" => p.CondicionPago,
        _ => null
    };

    private static decimal? LeerPorc(Proveedor p, string campo) => campo switch
    {
        "PercepcionIibb" => p.PercepcionIibb,
        "PercepcionIva" => p.PercepcionIva,
        "OtrosImpuestos" => p.OtrosImpuestos,
        "RetencionIibb" => p.RetencionIibb,
        "RetencionGanancias" => p.RetencionGanancias,
        "RetencionIva" => p.RetencionIva,
        _ => null
    };

    private static bool TextoIgual(string? a, string? b)
        => string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

    private static string Firma(Proveedor p) => string.Join("|",
        p.Nombre, p.Fantasia, p.Apodo, p.Ubicacion, p.Telefono, p.Cbu, p.Cuit,
        p.IdRubro?.ToString() ?? "", p.IdSubrubro?.ToString() ?? "", p.IdFormaPago?.ToString() ?? "",
        p.PlazoDias?.ToString() ?? "", p.CondicionPago ?? "",
        p.PercepcionIibb?.ToString() ?? "", p.PercepcionIva?.ToString() ?? "", p.OtrosImpuestos?.ToString() ?? "",
        p.RetencionIibb?.ToString() ?? "", p.RetencionGanancias?.ToString() ?? "", p.RetencionIva?.ToString() ?? "");

    private static string ArmarMensaje(VMProveedorImportacion p, bool esParametros)
    {
        if (esParametros)
        {
            return $"Hoja {p.Hoja}. Solo se actualizan percepciones, retenciones y el CUIT si estaba vacío. "
                + "La lista de precios no crea proveedores: las filas sin coincidencia quedan como no encontrado.";
        }

        var extra = p.IncluyeImpuestos
            ? " También se cargan las percepciones y retenciones que vengan con valor."
            : " Esta hoja no trae impuestos: no se borran las percepciones ni las retenciones ya cargadas.";
        return $"Hoja {p.Hoja}. Proveedor es obligatorio. Se dan de alta los nuevos y se actualizan los que coinciden por CUIT o por nombre. "
            + "Los campos vacíos no borran fantasía, ubicación, teléfono, CBU, un apodo ni la condición de pago ya cargada." + extra
            + TextoCatalogosNuevos(p);
    }

        private static string ArmarConfirmacion(VMProveedorImportacion p)
        {
            var bloquean = p.Filas.Where(f => f.Bloquea).ToList();
            if (bloquean.Count > 0)
                return TextoBloqueo(bloquean.Select(f => (f.Fila, Nombre: Primero(f.Nombre, f.Fantasia, f.NombreArchivo, f.Cuit), f.Errores, f.Faltantes, f.Observaciones)));

            var n = p.Altas + p.Actualizaciones;
            var hayCatalogos = p.RubrosFaltantes.Count + p.SubrubrosFaltantes.Count
                + p.FormasPagoFaltantes.Count > 0;
            if (n == 0 && !hayCatalogos)
                return "No hay proveedores para importar. Revisá los no encontrados, los errores y las filas sin cambios.";
            if (n == 0)
                return "Esas filas no cambian otros datos." + TextoCatalogosNuevos(p);

            var proveedores = n == 1 ? "1 proveedor" : $"{n} proveedores";
            var nuevos = p.Altas == 1 ? "1 nuevo" : $"{p.Altas} nuevos";
            var actualizaciones = p.Actualizaciones == 1 ? "1 actualización" : $"{p.Actualizaciones} actualizaciones";
            var texto = $"Vas a importar {proveedores}: {nuevos} y {actualizaciones}.";
            texto += TextoCatalogosNuevos(p);
            var afuera = new List<string>();
            if (p.Errores > 0) afuera.Add(p.Errores == 1 ? "1 con error" : $"{p.Errores} con error");
            if (p.NoEncontrados > 0) afuera.Add(p.NoEncontrados == 1 ? "1 no encontrado" : $"{p.NoEncontrados} no encontrados");
            if (p.Repetidos > 0) afuera.Add(p.Repetidos == 1 ? "1 repetido" : $"{p.Repetidos} repetidos");
            if (p.SinCambios > 0) afuera.Add(p.SinCambios == 1 ? "1 sin cambios" : $"{p.SinCambios} sin cambios");
            if (afuera.Count > 0)
                texto += " Quedan afuera: " + string.Join(", ", afuera) + ".";
            return texto;
        }

    private static string Primero(params string?[] partes)
    {
        foreach (var parte in partes)
        {
            var texto = (parte ?? "").Trim();
            if (texto.Length > 0) return texto;
        }
        return "";
    }

    private static string TextoBloqueo(
        IEnumerable<(int Fila, string Nombre, List<string> Errores, List<string> Faltantes, List<string> Observaciones)> filas)
    {
        var lista = filas.ToList();
        const int max = 12;
        var lineas = new List<string>();
        foreach (var f in lista.Take(max))
        {
            var quien = string.IsNullOrWhiteSpace(f.Nombre) ? $"Fila {f.Fila}" : $"Fila {f.Fila} — {f.Nombre}";
            var motivo = MotivoBloqueo(f.Errores, f.Faltantes, f.Observaciones);
            lineas.Add(string.IsNullOrWhiteSpace(motivo) ? quien : quien + ": " + motivo);
        }
        var resto = lista.Count - lineas.Count;
        var texto = lista.Count == 1
            ? "No se puede confirmar. " + lineas[0]
            : "No se puede confirmar.\n" + string.Join("\n", lineas);
        if (resto > 0)
            texto += "\ny " + resto + (resto == 1 ? " fila más" : " filas más");
        if (texto.Length > 0 && texto[^1] != '.' && texto[^1] != '!' && texto[^1] != '?')
            texto += ".";
        return texto;
    }

    private static string MotivoBloqueo(IEnumerable<string>? errores, IEnumerable<string>? faltantes, IEnumerable<string>? observaciones)
    {
        var err = Limpios(errores).Select(s => s.TrimEnd('.')).ToList();
        if (err.Count > 0) return string.Join(". ", err);
        var falt = Limpios(faltantes);
        if (falt.Count > 0) return "Falta: " + string.Join(", ", falt);
        var obs = Limpios(observaciones).Select(s => s.TrimEnd('.')).ToList();
        if (obs.Count > 0) return string.Join(". ", obs);
        return "";
    }

    private static List<string> Limpios(IEnumerable<string>? items) =>
        (items ?? Array.Empty<string>()).Select(s => (s ?? "").Trim()).Where(s => s.Length > 0).ToList();

    private static string TextoCatalogosNuevos(VMProveedorImportacion p)
    {
        var partes = new List<string>();
        void Add(string singular, string plural, List<string> items)
        {
            if (items.Count == 0) return;
            partes.Add(items.Count == 1
                ? $"El {singular} \"{items[0]}\" no existe"
                : $"Hay {items.Count} {plural} que no existen ({string.Join(", ", items)})");
        }
        Add("rubro", "rubros", p.RubrosFaltantes);
        Add("subrubro", "subrubros", p.SubrubrosFaltantes);
        Add("forma de pago", "formas de pago", p.FormasPagoFaltantes);
        if (partes.Count == 0) return "";
        return " " + string.Join(". ", partes) + ". Al confirmar te preguntamos si querés crearlos.";
    }

    private static void MarcarCatalogo(
        VMProveedorImportacion preview,
        IndiceCatalogo catalogo,
        Func<VMProveedorImportFila, string?> leer,
        List<string> faltantes,
        string etiqueta,
        Action<VMProveedorImportFila, bool> marcar)
    {
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var vm in preview.Filas)
        {
            var texto = (leer(vm) ?? "").Trim();
            if (texto.Length == 0) continue;
            var clave = ProveedoresRubrosRepository.NormalizarNombre(texto);
            if (clave.Length == 0 || catalogo.PorClave.ContainsKey(clave)) continue;
            marcar(vm, true);
            vm.Observaciones.Add($"El {etiqueta} \"{texto}\" no existe");
            if (vm.Bloquea || vm.Estado is Error or NoEncontrado) continue;
            if (vistos.Add(clave)) faltantes.Add(texto);
        }
    }

    private sealed class IndiceCatalogo
    {
        public Dictionary<string, int> PorClave { get; } = new(StringComparer.Ordinal);

        public static IndiceCatalogo Crear(IEnumerable<(int Id, string Nombre)>? items)
        {
            var idx = new IndiceCatalogo();
            foreach (var (id, nombre) in items ?? Array.Empty<(int, string)>())
            {
                var clave = ProveedoresRubrosRepository.NormalizarNombre(nombre);
                if (clave.Length == 0 || idx.PorClave.ContainsKey(clave)) continue;
                idx.PorClave[clave] = id;
            }
            return idx;
        }
    }

    private sealed class Destino
    {
        public Proveedor Entidad { get; init; } = null!;
        public Proveedor Original { get; init; } = null!;
        public HashSet<string> Campos { get; } = new(StringComparer.Ordinal);
        public string? RubroClave { get; set; }
        public string? SubrubroClave { get; set; }
        public string? FormaPagoClave { get; set; }
        public int FilaDuena { get; init; }
        public bool EsAlta { get; init; }
        public bool Bloqueado { get; set; }
        public VMProveedorImportFila? Vm { get; set; }

        public static Destino DesdeExistente(Proveedor origen, int fila) => new()
        {
            Entidad = Clonar(origen),
            Original = Clonar(origen),
            FilaDuena = fila,
            EsAlta = false
        };

        public static Destino AltaNueva(Proveedor nuevo, int fila) => new()
        {
            Entidad = nuevo,
            Original = new Proveedor { Nombre = nuevo.Nombre },
            FilaDuena = fila,
            EsAlta = true
        };
    }

    private static Proveedor Clonar(Proveedor p) => new()
    {
        Id = p.Id,
        Nombre = p.Nombre,
        Fantasia = p.Fantasia,
        Apodo = p.Apodo,
        Ubicacion = p.Ubicacion,
        Telefono = p.Telefono,
        Cbu = p.Cbu,
        Cuit = p.Cuit,
        IdRubro = p.IdRubro,
        IdSubrubro = p.IdSubrubro,
        IdFormaPago = p.IdFormaPago,
        PlazoDias = p.PlazoDias,
        CondicionPago = p.CondicionPago,
        PercepcionIibb = p.PercepcionIibb,
        PercepcionIva = p.PercepcionIva,
        OtrosImpuestos = p.OtrosImpuestos,
        RetencionIibb = p.RetencionIibb,
        RetencionGanancias = p.RetencionGanancias,
        RetencionIva = p.RetencionIva,
        IdUsuarioRegistra = p.IdUsuarioRegistra,
        FechaRegistra = p.FechaRegistra
    };

    private sealed class Match
    {
        public Proveedor? Proveedor { get; init; }
        public bool Ambiguo { get; init; }
        public bool ConflictoCuit { get; init; }
        public string? Mensaje { get; init; }
        public string? Observacion { get; init; }
        public string? Coincidencia { get; init; }
    }

    private sealed class Indice
    {
        private readonly Dictionary<string, List<Proveedor>> _porCuit = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<Proveedor>> _porNombre = new(StringComparer.Ordinal);

        public static Indice Crear(IReadOnlyList<Proveedor> existentes)
        {
            var indice = new Indice();
            foreach (var p in existentes)
            {
                var cuit = ProveedoresExcelParser.DigitosCuit(p.Cuit);
                if (cuit.Length > 0) Add(indice._porCuit, cuit, p);
                var nombre = ProveedoresExcelParser.NormalizarNombre(p.Nombre);
                if (nombre.Length > 0) Add(indice._porNombre, nombre, p);
                var apodo = ProveedoresExcelParser.NormalizarNombre(p.Apodo);
                if (apodo.Length > 0) Add(indice._porNombre, apodo, p);
            }
            return indice;
        }

        public Match Resolver(ProveedorExcelFila fila, bool esParametros)
        {
            var cuit = ProveedoresExcelParser.DigitosCuit(fila.Cuit);
            var nombreBusqueda = esParametros
                ? (string.IsNullOrWhiteSpace(fila.NombreComercial) ? fila.Nombre : fila.NombreComercial)
                : fila.Nombre;
            var nombre = ProveedoresExcelParser.NormalizarNombre(nombreBusqueda);

            List<Proveedor>? porCuit = null;
            if (cuit.Length > 0 && _porCuit.TryGetValue(cuit, out var listaCuit))
                porCuit = Distintos(listaCuit);

            if (porCuit is { Count: > 1 })
            {
                return new Match
                {
                    Ambiguo = true,
                    Mensaje = "Hay más de un proveedor con el CUIT " + cuit + ": " + Nombres(porCuit)
                };
            }

            List<Proveedor>? porNombre = null;
            if (nombre.Length > 0 && _porNombre.TryGetValue(nombre, out var listaNombre))
                porNombre = Distintos(listaNombre);

            if (porCuit is { Count: 1 })
            {
                var elegido = porCuit[0];
                string? observacion = null;
                if (porNombre != null)
                {
                    var otros = porNombre.Where(p => p.Id != elegido.Id).Select(p => p.Nombre).Distinct().ToList();
                    if (otros.Count > 0)
                        observacion = "El nombre también coincide con " + string.Join(", ", otros) + ". Se usa el CUIT.";
                }

                return new Match { Proveedor = elegido, Coincidencia = "CUIT", Observacion = observacion };
            }

            if (porNombre == null || porNombre.Count == 0)
                return new Match();

            if (porNombre.Count > 1)
            {
                return new Match
                {
                    Ambiguo = true,
                    Mensaje = "Hay más de un proveedor con ese nombre o apodo: " + Nombres(porNombre)
                };
            }

            var porNombreUnico = porNombre[0];
            var cuitDb = ProveedoresExcelParser.DigitosCuit(porNombreUnico.Cuit);
            if (cuit.Length > 0 && cuitDb.Length > 0 && cuit != cuitDb)
            {
                return new Match
                {
                    Proveedor = porNombreUnico,
                    ConflictoCuit = true,
                    Mensaje = $"El nombre coincide con \"{porNombreUnico.Nombre}\" pero el CUIT del archivo es otro. No se actualiza."
                };
            }

            var viaApodo = !string.Equals(
                ProveedoresExcelParser.NormalizarNombre(porNombreUnico.Nombre),
                nombre,
                StringComparison.Ordinal);

            return new Match
            {
                Proveedor = porNombreUnico,
                Coincidencia = viaApodo ? "Apodo" : "Nombre"
            };
        }

        private static void Add(Dictionary<string, List<Proveedor>> mapa, string clave, Proveedor p)
        {
            if (!mapa.TryGetValue(clave, out var lista))
            {
                lista = new List<Proveedor>();
                mapa[clave] = lista;
            }
            if (lista.All(x => x.Id != p.Id)) lista.Add(p);
        }

        private static List<Proveedor> Distintos(List<Proveedor> lista)
            => lista.GroupBy(p => p.Id).Select(g => g.First()).ToList();

        private static string Nombres(IEnumerable<Proveedor> lista)
            => string.Join(", ", lista.Select(p => p.Nombre).Distinct().Take(4));
    }

    public static bool TryLeerEdiciones(string? json, out List<VMProveedorImportFila>? ediciones, out string? error)
    {
        ediciones = null;
        error = null;
        if (string.IsNullOrWhiteSpace(json)) return true;
        try
        {
            ediciones = JsonSerializer.Deserialize<List<VMProveedorImportFila>>(json, JsonOpciones);
            if (ediciones != null) return true;
            error = "No se pudieron leer los cambios de la vista previa.";
            return false;
        }
        catch (JsonException)
        {
            error = "No se pudieron leer los cambios de la vista previa.";
            return false;
        }
    }

    public static void AplicarEdiciones(ProveedoresExcelLectura lectura, IReadOnlyList<VMProveedorImportFila>? ediciones)
    {
        if (ediciones == null || ediciones.Count == 0 || lectura.Filas.Count == 0) return;
        var map = new Dictionary<int, VMProveedorImportFila>();
        foreach (var vm in ediciones)
        {
            if (vm == null || !vm.Editada || vm.Fila <= 0) continue;
            map[vm.Fila] = vm;
        }
        if (map.Count == 0) return;
        for (var i = 0; i < lectura.Filas.Count; i++)
        {
            if (map.TryGetValue(lectura.Filas[i].FilaExcel, out var vm))
                lectura.Filas[i] = ProveedoresExcelParser.DesdeEdicion(vm, lectura.Modo);
        }
    }

    public static bool TryLeerExclusiones(string? json, out HashSet<int> filas, out string? error)
    {
        filas = new HashSet<int>();
        error = null;
        if (string.IsNullOrWhiteSpace(json)) return true;
        try
        {
            var lista = JsonSerializer.Deserialize<List<int>>(json, JsonOpciones);
            if (lista == null)
            {
                error = "No se pudieron leer las filas quitadas de la vista previa.";
                return false;
            }
            foreach (var n in lista)
                if (n > 0) filas.Add(n);
            return true;
        }
        catch (JsonException)
        {
            error = "No se pudieron leer las filas quitadas de la vista previa.";
            return false;
        }
    }

    public static void ExcluirFilas(ProveedoresExcelLectura lectura, IReadOnlySet<int>? filas)
    {
        if (filas == null || filas.Count == 0 || lectura.Filas.Count == 0) return;
        lectura.Filas.RemoveAll(f => filas.Contains(f.FilaExcel));
    }

    public static void ConservarEditadas(VMProveedorImportacion preview, IReadOnlyList<VMProveedorImportFila>? ediciones)
    {
        if (ediciones == null || preview.Filas.Count == 0) return;
        var set = new HashSet<int>();
        foreach (var vm in ediciones)
        {
            if (vm != null && vm.Editada && vm.Fila > 0) set.Add(vm.Fila);
        }
        if (set.Count == 0) return;
        foreach (var fila in preview.Filas)
        {
            if (set.Contains(fila.Fila)) fila.Editada = true;
        }
    }

    private static readonly JsonSerializerOptions JsonOpciones = new()
    {
        PropertyNameCaseInsensitive = true
    };
}

public sealed class ProveedorImportPlan
{
    public VMProveedorImportacion Preview { get; init; } = new();
    public List<Proveedor> Altas { get; init; } = new();
    public List<Proveedor> Actualizaciones { get; init; } = new();
}
