using SistemaKyoGroup.Application.Models.ViewModels;
using SistemaKyoGroup.DAL;
using SistemaKyoGroup.Models;
using System.Text.Json;
using InsumoImportado = SistemaKyoGroup.Models.InsumoImportado;

namespace SistemaKyoGroup.Application.Helpers;

public static class InsumosImportador
{
    public const string Alta = "alta";
    public const string Actualizacion = "actualizacion";
    public const string Error = "error";
    public const string Repetido = "repetido";
    public const string SinCambios = "sincambios";

    public static InsumoImportPlan Analizar(
        InsumosExcelLectura lectura,
        IReadOnlyList<Insumo> existentes,
        IReadOnlyList<InsumosCategoria> categorias,
        IReadOnlyList<UnidadesMedida> unidades,
        IReadOnlyList<InsumosTipo> tipos,
        IReadOnlyDictionary<int, string?> presentaciones)
    {
        var preview = new VMInsumoImportacion
        {
            Hoja = lectura.Hoja,
            Columnas = lectura.Columnas.ToList()
        };

        if (!string.IsNullOrWhiteSpace(lectura.Error))
        {
            preview.Ok = false;
            preview.Error = lectura.Error;
            preview.Confirmacion = lectura.Error;
            return new InsumoImportPlan { Preview = preview };
        }

        var indice = Indice.Crear(existentes);
        var rubros = IndiceCatalogo(categorias.Select(c => (c.Id, c.Nombre)));
        var ums = IndiceCatalogo(unidades.Select(u => (u.Id, u.Nombre)));
        var tiposIdx = IndiceCatalogo(tipos.Select(t => (t.Id, t.Nombre)));
        var nombresCat = categorias.ToDictionary(c => c.Id, c => c.Nombre);
        var nombresUm = unidades.ToDictionary(u => u.Id, u => u.Nombre);
        var destinos = new Dictionary<int, Destino>();
        var altas = new List<Destino>();
        var columnas = new HashSet<string>(lectura.Columnas, StringComparer.Ordinal);

        foreach (var fila in lectura.Filas)
        {
            var vm = CrearVm(fila);
            CompletarFaltantes(vm, fila, columnas);
            preview.Filas.Add(vm);

            if (fila.Errores.Count > 0)
            {
                vm.Estado = Error;
                vm.Bloquea = true;
                continue;
            }

            var match = indice.Resolver(fila);
            if (match.Ambiguo)
            {
                vm.Estado = Error;
                vm.Bloquea = false;
                vm.Errores.Add(match.Mensaje ?? "Coincidencia ambigua");
                continue;
            }

            if (match.Insumo != null && NombreOcupadoPorOtro(existentes, match.Insumo.Id, fila.Descripcion))
            {
                vm.Estado = Error;
                vm.Bloquea = false;
                vm.IdInsumo = match.Insumo.Id;
                vm.NombreSistema = match.Insumo.Descripcion;
                vm.Errores.Add("Ese nombre ya lo usa otro insumo");
                continue;
            }

            if (match.Insumo == null && SkuOcupado(existentes, fila.Sku, 0))
            {
                vm.Estado = Error;
                vm.Bloquea = false;
                vm.Errores.Add("Ese código ya existe en otro insumo");
                continue;
            }

            Destino? destino = null;
            if (match.Insumo != null)
            {
                if (!destinos.TryGetValue(match.Insumo.Id, out destino))
                {
                    presentaciones.TryGetValue(match.Insumo.Id, out var pres);
                    destino = Destino.DesdeExistente(match.Insumo, pres, fila.FilaExcel);
                    destino.Vm = vm;
                    destinos[match.Insumo.Id] = destino;
                }
            }
            else
            {
                destino = BuscarAltaEnCurso(altas, fila);
            }

            if (destino == null)
            {
                var nuevo = new Insumo
                {
                    Descripcion = (fila.Descripcion ?? "").Trim(),
                    Sku = (fila.Sku ?? "").Trim(),
                    Activo = true
                };
                destino = Destino.AltaNueva(nuevo, fila.FilaExcel);
                destino.Vm = vm;
                Aplicar(destino, fila, rubros, ums, tiposIdx, vm);
                if (string.IsNullOrWhiteSpace(fila.Unidad) || string.IsNullOrWhiteSpace(fila.Rubro))
                {
                    vm.Estado = Error;
                    vm.Bloquea = true;
                    vm.Coincidencia = "Nueva";
                    vm.NombreSistema = "Nuevo";
                    if (string.IsNullOrWhiteSpace(fila.Unidad))
                        vm.Errores.Add("Falta la unidad (obligatoria para un alta)");
                    if (string.IsNullOrWhiteSpace(fila.Rubro))
                        vm.Errores.Add("Falta el rubro (obligatorio para un alta)");
                    continue;
                }
                altas.Add(destino);
                vm.Estado = Alta;
                vm.Coincidencia = "Nueva";
                vm.NombreSistema = "Nuevo";
                continue;
            }

            vm.IdInsumo = destino.EsAlta ? null : destino.Original.Id;
            vm.NombreSistema = destino.EsAlta ? "Nuevo (misma fila del archivo)" : destino.Original.Descripcion;
            vm.Coincidencia = destino.EsAlta ? "Archivo" : match.Coincidencia;
            if (destino.Vm == null) destino.Vm = vm;

            var esDuena = destino.FilaDuena == fila.FilaExcel && destino.Campos.Count == 0;
            if (!esDuena && destino.Campos.Count > 0 && Contradice(destino, fila, rubros, ums, tiposIdx))
            {
                vm.Estado = Error;
                vm.Bloquea = false;
                vm.Errores.Add($"Mismo código o nombre que la fila {destino.FilaDuena} ({destino.Entidad.Descripcion}). Los datos no coinciden, así que esta fila no se importa.");
                continue;
            }

            var aporto = Aplicar(destino, fila, rubros, ums, tiposIdx, vm);
            if (esDuena)
            {
                vm.Estado = destino.EsAlta ? Alta : (Cambio(destino) ? Actualizacion : SinCambios);
            }
            else if (aporto)
            {
                vm.Estado = Repetido;
                vm.Observaciones.Add($"Se suma a la fila {destino.FilaDuena}");
                if (destino.Vm != null && destino.Vm.Estado == SinCambios && Cambio(destino))
                    destino.Vm.Estado = Actualizacion;
            }
            else
            {
                vm.Estado = Repetido;
                vm.Observaciones.Add($"Ya está en la fila {destino.FilaDuena}");
            }
        }

        MarcarCatalogos(preview, rubros, ums, tiposIdx, nombresCat, nombresUm);

        var altasOk = altas.Where(a => a.Vm == null || a.Vm.Estado == Alta).Select(a => a.Exportar()).ToList();
        var actualizacionesOk = destinos.Values
            .Where(d => d.Vm != null && d.Vm.Estado == Actualizacion)
            .Select(d => d.Exportar())
            .ToList();

        preview.Total = preview.Filas.Count;
        preview.Altas = preview.Filas.Count(f => f.Estado == Alta);
        preview.Actualizaciones = preview.Filas.Count(f => f.Estado == Actualizacion);
        preview.SinCambios = preview.Filas.Count(f => f.Estado == SinCambios);
        preview.Repetidos = preview.Filas.Count(f => f.Estado == Repetido);
        preview.Errores = preview.Filas.Count(f => f.Estado == Error);
        preview.Omitidas = preview.SinCambios + preview.Repetidos;
        preview.Ok = true;
        preview.PuedeConfirmar = preview.Filas.All(f => !f.Bloquea) && (preview.Altas + preview.Actualizaciones) > 0;
        preview.Mensaje = $"{preview.Total} filas en {preview.Hoja}.";
        preview.Confirmacion = ArmarConfirmacion(preview);

        return new InsumoImportPlan
        {
            Preview = preview,
            Altas = preview.PuedeConfirmar ? altasOk : new List<InsumoImportado>(),
            Actualizaciones = preview.PuedeConfirmar ? actualizacionesOk : new List<InsumoImportado>()
        };
    }

    private static bool NombreOcupadoPorOtro(IReadOnlyList<Insumo> existentes, int id, string? descripcion)
    {
        var nombre = InsumosExcelParser.NormalizarNombre(descripcion);
        if (nombre.Length == 0) return false;
        return existentes.Any(i => i.Id != id && InsumosExcelParser.NormalizarNombre(i.Descripcion) == nombre);
    }

    private static bool SkuOcupado(IReadOnlyList<Insumo> existentes, string? sku, int id)
    {
        var codigo = InsumosExcelParser.NormCodigo(sku);
        if (codigo.Length == 0) return false;
        return existentes.Any(i => i.Id != id && InsumosExcelParser.NormCodigo(i.Sku) == codigo);
    }

    private static Destino? BuscarAltaEnCurso(List<Destino> altas, InsumoExcelFila fila)
    {
        var codigo = InsumosExcelParser.NormCodigo(fila.Sku);
        var nombre = InsumosExcelParser.NormalizarNombre(fila.Descripcion);
        foreach (var alta in altas)
        {
            if (codigo.Length > 0 && codigo == InsumosExcelParser.NormCodigo(alta.Entidad.Sku)) return alta;
            if (nombre.Length > 0 && nombre == InsumosExcelParser.NormalizarNombre(alta.Entidad.Descripcion)) return alta;
        }
        return null;
    }

    private static VMInsumoImportFila CrearVm(InsumoExcelFila fila)
    {
        return new VMInsumoImportFila
        {
            Fila = fila.FilaExcel,
            Descripcion = fila.Descripcion,
            Sku = fila.Sku,
            Presentacion = fila.Presentacion,
            Unidad = fila.Unidad,
            Tipo = fila.Tipo,
            Rubro = fila.Rubro,
            Activo = fila.ActivoTexto,
            CodRubro = fila.CodRubro,
            CodProducto = fila.CodProducto,
            Orden = fila.OrdenTexto ?? (fila.TieneOrden ? fila.Orden?.ToString() : null),
            StockDely = fila.StockDelyTexto,
            StockSalon = fila.StockSalonTexto,
            IvaPorc = fila.IvaTexto,
            Errores = fila.Errores.ToList()
        };
    }

    private static void CompletarFaltantes(VMInsumoImportFila vm, InsumoExcelFila fila, HashSet<string> columnas)
    {
        Falta(vm, columnas, "Descripcion", fila.Descripcion, "Producto");
        Falta(vm, columnas, "Sku", fila.Sku, "Código");
        Falta(vm, columnas, "Presentacion", fila.Presentacion, "Presentación");
        Falta(vm, columnas, "Unidad", fila.Unidad, "Unidad");
        Falta(vm, columnas, "Tipo", fila.Tipo, "Tipo");
        Falta(vm, columnas, "Rubro", fila.Rubro, "Rubro");
        if (columnas.Contains("Activo") && !fila.TieneActivo) vm.Faltantes.Add("Activo");
        Falta(vm, columnas, "CodRubro", fila.CodRubro, "Cód. rubro");
        Falta(vm, columnas, "CodProducto", fila.CodProducto, "Cód. producto");
        if (columnas.Contains("Orden") && !fila.TieneOrden && string.IsNullOrWhiteSpace(fila.OrdenTexto))
            vm.Faltantes.Add("Orden");
        if (columnas.Contains("StockDely") && !fila.TieneStockDely) vm.Faltantes.Add("Stock dely");
        if (columnas.Contains("StockSalon") && !fila.TieneStockSalon) vm.Faltantes.Add("Stock salón");
        if (columnas.Contains("Iva") && !fila.TieneIva && string.IsNullOrWhiteSpace(fila.IvaTexto))
            vm.Faltantes.Add("IVA");
    }

    private static void Falta(VMInsumoImportFila vm, HashSet<string> columnas, string clave, string? valor, string etiqueta)
    {
        if (columnas.Contains(clave) && string.IsNullOrWhiteSpace(valor))
            vm.Faltantes.Add(etiqueta);
    }

    private static bool Aplicar(
        Destino destino,
        InsumoExcelFila fila,
        Dictionary<string, int> rubros,
        Dictionary<string, int> unidades,
        Dictionary<string, int> tipos,
        VMInsumoImportFila vm)
    {
        var e = destino.Entidad;
        var aporto = false;

        void Texto(string campo, string? valor, Action<string> set)
        {
            if (string.IsNullOrWhiteSpace(valor)) return;
            var limpio = valor.Trim();
            if (destino.Campos.Contains(campo)) return;
            set(limpio);
            destino.Campos.Add(campo);
            aporto = true;
        }

        Texto("Descripcion", fila.Descripcion, v => e.Descripcion = v);
        Texto("Sku", fila.Sku, v => e.Sku = v);
        Texto("CodRubro", fila.CodRubro, v => e.CodRubro = v);
        Texto("CodProducto", fila.CodProducto, v => e.CodProducto = v);
        Texto("Presentacion", fila.Presentacion, v =>
        {
            destino.Presentacion = v;
            destino.TocarPresentacion = true;
        });

        if (fila.TieneOrden && fila.Orden.HasValue && !destino.Campos.Contains("Orden"))
        {
            e.Orden = fila.Orden;
            destino.Campos.Add("Orden");
            aporto = true;
        }

        if (fila.TieneActivo && fila.Activo.HasValue && !destino.Campos.Contains("Activo"))
        {
            e.Activo = fila.Activo.Value;
            destino.Campos.Add("Activo");
            aporto = true;
        }

        if (fila.TieneStockDely && fila.StockDely.HasValue && !destino.Campos.Contains("StockDely"))
        {
            e.StockDely = fila.StockDely;
            destino.Campos.Add("StockDely");
            aporto = true;
        }

        if (fila.TieneStockSalon && fila.StockSalon.HasValue && !destino.Campos.Contains("StockSalon"))
        {
            e.StockSalon = fila.StockSalon;
            destino.Campos.Add("StockSalon");
            aporto = true;
        }

        if (fila.TieneIva && fila.IvaPorc.HasValue && !destino.Campos.Contains("Iva"))
        {
            e.IvaPorc = fila.IvaPorc;
            destino.Campos.Add("Iva");
            aporto = true;
        }

        if (!string.IsNullOrWhiteSpace(fila.Tipo) && !destino.Campos.Contains("Tipo"))
        {
            var clave = CatalogoNombre.Normalizar(fila.Tipo);
            destino.TipoTexto = fila.Tipo.Trim();
            destino.TipoClave = clave;
            if (clave.Length > 0 && tipos.TryGetValue(clave, out var id))
                e.IdTipo = id;
            else if (clave.Length > 0)
                destino.TipoPendiente = true;
            destino.Campos.Add("Tipo");
            aporto = true;
            if (destino.TipoPendiente)
                vm.TipoInexistente = true;
        }

        if (!string.IsNullOrWhiteSpace(fila.Rubro) && !destino.Campos.Contains("Rubro"))
        {
            var clave = CatalogoNombre.Normalizar(fila.Rubro);
            destino.RubroTexto = fila.Rubro.Trim();
            destino.RubroClave = clave;
            if (clave.Length > 0 && rubros.TryGetValue(clave, out var id))
                e.IdCategoria = id;
            else if (clave.Length > 0)
                destino.RubroPendiente = true;
            destino.Campos.Add("Rubro");
            aporto = true;
            if (destino.RubroPendiente)
                vm.RubroInexistente = true;
        }

        if (!string.IsNullOrWhiteSpace(fila.Unidad) && !destino.Campos.Contains("Unidad"))
        {
            var clave = CatalogoNombre.Normalizar(fila.Unidad);
            destino.UnidadTexto = fila.Unidad.Trim();
            destino.UnidadClave = clave;
            if (clave.Length > 0 && unidades.TryGetValue(clave, out var id))
                e.IdUnidadMedida = id;
            else if (clave.Length > 0)
                destino.UnidadPendiente = true;
            destino.Campos.Add("Unidad");
            aporto = true;
            if (destino.UnidadPendiente)
                vm.UnidadInexistente = true;
        }

        return aporto;
    }

    private static bool Contradice(
        Destino destino,
        InsumoExcelFila fila,
        Dictionary<string, int> rubros,
        Dictionary<string, int> unidades,
        Dictionary<string, int> tipos)
    {
        bool Distinto(string campo, string? nuevo, string? actual)
        {
            if (string.IsNullOrWhiteSpace(nuevo) || !destino.Campos.Contains(campo)) return false;
            return !string.Equals(nuevo.Trim(), (actual ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }

        if (Distinto("Descripcion", fila.Descripcion, destino.Entidad.Descripcion)) return true;
        if (Distinto("Sku", fila.Sku, destino.Entidad.Sku)) return true;
        if (!string.IsNullOrWhiteSpace(fila.Tipo) && destino.Campos.Contains("Tipo"))
        {
            var clave = CatalogoNombre.Normalizar(fila.Tipo);
            if (!string.Equals(clave, destino.TipoClave, StringComparison.Ordinal)) return true;
            _ = tipos;
        }
        if (Distinto("CodRubro", fila.CodRubro, destino.Entidad.CodRubro)) return true;
        if (Distinto("CodProducto", fila.CodProducto, destino.Entidad.CodProducto)) return true;
        if (Distinto("Presentacion", fila.Presentacion, destino.Presentacion)) return true;
        if (fila.TieneOrden && destino.Campos.Contains("Orden") && fila.Orden != destino.Entidad.Orden) return true;
        if (fila.TieneActivo && destino.Campos.Contains("Activo") && fila.Activo != destino.Entidad.Activo) return true;
        if (fila.TieneStockDely && destino.Campos.Contains("StockDely") && fila.StockDely != destino.Entidad.StockDely) return true;
        if (fila.TieneStockSalon && destino.Campos.Contains("StockSalon") && fila.StockSalon != destino.Entidad.StockSalon) return true;
        if (fila.TieneIva && destino.Campos.Contains("Iva") && fila.IvaPorc != destino.Entidad.IvaPorc) return true;

        if (!string.IsNullOrWhiteSpace(fila.Rubro) && destino.Campos.Contains("Rubro"))
        {
            var clave = CatalogoNombre.Normalizar(fila.Rubro);
            if (!string.Equals(clave, destino.RubroClave, StringComparison.Ordinal)) return true;
            _ = rubros;
        }

        if (!string.IsNullOrWhiteSpace(fila.Unidad) && destino.Campos.Contains("Unidad"))
        {
            var clave = CatalogoNombre.Normalizar(fila.Unidad);
            if (!string.Equals(clave, destino.UnidadClave, StringComparison.Ordinal)) return true;
            _ = unidades;
        }

        return false;
    }

    private static void MarcarCatalogos(
        VMInsumoImportacion preview,
        Dictionary<string, int> rubros,
        Dictionary<string, int> unidades,
        Dictionary<string, int> tipos,
        Dictionary<int, string> nombresCat,
        Dictionary<int, string> nombresUm)
    {
        var vistosR = new HashSet<string>(StringComparer.Ordinal);
        var vistosU = new HashSet<string>(StringComparer.Ordinal);
        var vistosT = new HashSet<string>(StringComparer.Ordinal);
        foreach (var vm in preview.Filas)
        {
            if (vm.Bloquea || vm.Estado == Error) continue;
            if (!string.IsNullOrWhiteSpace(vm.Tipo))
            {
                var texto = vm.Tipo.Trim();
                var clave = CatalogoNombre.Normalizar(texto);
                if (clave.Length > 0 && !tipos.ContainsKey(clave))
                {
                    vm.TipoInexistente = true;
                    vm.Observaciones.Add($"El tipo \"{texto}\" no existe");
                    if (vistosT.Add(clave)) preview.TiposFaltantes.Add(texto);
                }
            }

            if (!string.IsNullOrWhiteSpace(vm.Rubro))
            {
                var texto = vm.Rubro.Trim();
                var clave = CatalogoNombre.Normalizar(texto);
                if (clave.Length > 0 && !rubros.ContainsKey(clave))
                {
                    vm.RubroInexistente = true;
                    vm.Observaciones.Add($"El rubro \"{texto}\" no existe");
                    if (vistosR.Add(clave)) preview.RubrosFaltantes.Add(texto);
                }
            }

            if (!string.IsNullOrWhiteSpace(vm.Unidad))
            {
                var texto = vm.Unidad.Trim();
                var clave = CatalogoNombre.Normalizar(texto);
                if (clave.Length > 0 && !unidades.ContainsKey(clave))
                {
                    vm.UnidadInexistente = true;
                    vm.Observaciones.Add($"La unidad \"{texto}\" no existe");
                    if (vistosU.Add(clave)) preview.UnidadesFaltantes.Add(texto);
                }
            }
        }

        _ = nombresCat;
        _ = nombresUm;
    }

    private static bool Cambio(Destino d)
    {
        var e = d.Entidad;
        var o = d.Original;
        if (d.Campos.Contains("Descripcion") && !Eq(e.Descripcion, o.Descripcion)) return true;
        if (d.Campos.Contains("Sku") && !Eq(e.Sku, o.Sku)) return true;
        if (d.Campos.Contains("Tipo") && (d.TipoPendiente || e.IdTipo != o.IdTipo)) return true;
        if (d.Campos.Contains("CodRubro") && !Eq(e.CodRubro, o.CodRubro)) return true;
        if (d.Campos.Contains("CodProducto") && !Eq(e.CodProducto, o.CodProducto)) return true;
        if (d.Campos.Contains("Orden") && e.Orden != o.Orden) return true;
        if (d.Campos.Contains("Activo") && e.Activo != o.Activo) return true;
        if (d.Campos.Contains("StockDely") && e.StockDely != o.StockDely) return true;
        if (d.Campos.Contains("StockSalon") && e.StockSalon != o.StockSalon) return true;
        if (d.Campos.Contains("Iva") && e.IvaPorc != o.IvaPorc) return true;
        if (d.TocarPresentacion && !Eq(d.Presentacion, d.PresentacionOriginal)) return true;
        if (d.Campos.Contains("Rubro") && (d.RubroPendiente || e.IdCategoria != o.IdCategoria)) return true;
        if (d.Campos.Contains("Unidad") && (d.UnidadPendiente || e.IdUnidadMedida != o.IdUnidadMedida)) return true;
        return false;
    }

    private static bool Eq(string? a, string? b)
        => string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

    private static string ArmarConfirmacion(VMInsumoImportacion p)
    {
        var bloquean = p.Filas.Where(f => f.Bloquea).ToList();
        if (bloquean.Count > 0)
            return TextoBloqueo(bloquean.Select(f => (f.Fila, Nombre: Primero(f.Descripcion, f.Sku), f.Errores, f.Faltantes, f.Observaciones)));

        var n = p.Altas + p.Actualizaciones;
        if (n == 0)
            return "No hay insumos para importar. Revisá los errores, los repetidos y las filas sin cambios.";

        var insumos = n == 1 ? "1 insumo" : $"{n} insumos";
        var nuevos = p.Altas == 1 ? "1 nuevo" : $"{p.Altas} nuevos";
        var actualizaciones = p.Actualizaciones == 1 ? "1 actualización" : $"{p.Actualizaciones} actualizaciones";
        var texto = $"Se importan {insumos}: {nuevos} y {actualizaciones}.";
        texto += TextoCatalogo(p);
        var afuera = new List<string>();
        if (p.Errores > 0) afuera.Add(p.Errores == 1 ? "1 con error" : $"{p.Errores} con error");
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

    private static string TextoCatalogo(VMInsumoImportacion p)
    {
        var partes = new List<string>();
        if (p.RubrosFaltantes.Count == 1)
            partes.Add($"El rubro \"{p.RubrosFaltantes[0]}\" no existe");
        else if (p.RubrosFaltantes.Count > 1)
            partes.Add($"Hay {p.RubrosFaltantes.Count} rubros que no existen");
        if (p.UnidadesFaltantes.Count == 1)
            partes.Add($"La unidad \"{p.UnidadesFaltantes[0]}\" no existe");
        else if (p.UnidadesFaltantes.Count > 1)
            partes.Add($"Hay {p.UnidadesFaltantes.Count} unidades que no existen");
        if (p.TiposFaltantes.Count == 1)
            partes.Add($"El tipo \"{p.TiposFaltantes[0]}\" no existe");
        else if (p.TiposFaltantes.Count > 1)
            partes.Add($"Hay {p.TiposFaltantes.Count} tipos que no existen");
        if (partes.Count == 0) return "";
        return " " + string.Join(". ", partes) + ". Al confirmar te preguntamos si querés crearlos.";
    }

    private static Dictionary<string, int> IndiceCatalogo(IEnumerable<(int Id, string Nombre)> items)
    {
        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var clave = CatalogoNombre.Normalizar(item.Nombre);
            if (clave.Length == 0 || map.ContainsKey(clave)) continue;
            map[clave] = item.Id;
        }
        return map;
    }

    private sealed class Destino
    {
        public Insumo Entidad { get; init; } = null!;
        public Insumo Original { get; init; } = null!;
        public HashSet<string> Campos { get; } = new(StringComparer.Ordinal);
        public string? Presentacion { get; set; }
        public string? PresentacionOriginal { get; init; }
        public bool TocarPresentacion { get; set; }
        public string? RubroTexto { get; set; }
        public string? RubroClave { get; set; }
        public string? RubroClaveOriginal { get; init; }
        public string? UnidadTexto { get; set; }
        public string? UnidadClave { get; set; }
        public string? UnidadClaveOriginal { get; init; }
        public string? TipoTexto { get; set; }
        public string? TipoClave { get; set; }
        public bool TipoPendiente { get; set; }
        public bool RubroPendiente { get; set; }
        public bool UnidadPendiente { get; set; }
        public int FilaDuena { get; init; }
        public bool EsAlta { get; init; }
        public VMInsumoImportFila? Vm { get; set; }

        public static Destino DesdeExistente(Insumo origen, string? presentacion, int fila) => new()
        {
            Entidad = Clonar(origen),
            Original = Clonar(origen),
            Presentacion = presentacion,
            PresentacionOriginal = presentacion,
            RubroClaveOriginal = "",
            UnidadClaveOriginal = "",
            FilaDuena = fila,
            EsAlta = false
        };

        public static Destino AltaNueva(Insumo nuevo, int fila) => new()
        {
            Entidad = nuevo,
            Original = new Insumo { Descripcion = nuevo.Descripcion, Sku = nuevo.Sku, Activo = true },
            FilaDuena = fila,
            EsAlta = true
        };

        public InsumoImportado Exportar() => new()
        {
            Insumo = Entidad,
            Presentacion = Presentacion,
            TocarPresentacion = TocarPresentacion && !string.IsNullOrWhiteSpace(Presentacion)
        };
    }

    private static Insumo Clonar(Insumo p) => new()
    {
        Id = p.Id,
        Sku = p.Sku,
        Descripcion = p.Descripcion,
        IdUnidadMedida = p.IdUnidadMedida,
        IdCategoria = p.IdCategoria,
        Orden = p.Orden,
        IdTipo = p.IdTipo,
        Activo = p.Activo,
        CodRubro = p.CodRubro,
        CodProducto = p.CodProducto,
        StockDely = p.StockDely,
        StockSalon = p.StockSalon,
        IvaPorc = p.IvaPorc,
        FechaActualizacion = p.FechaActualizacion,
        IdUsuarioRegistra = p.IdUsuarioRegistra,
        FechaRegistra = p.FechaRegistra
    };

    private sealed class Match
    {
        public Insumo? Insumo { get; init; }
        public bool Ambiguo { get; init; }
        public string? Mensaje { get; init; }
        public string? Coincidencia { get; init; }
    }

    private sealed class Indice
    {
        private readonly Dictionary<string, List<Insumo>> _porCodigo = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<Insumo>> _porNombre = new(StringComparer.Ordinal);

        public static Indice Crear(IReadOnlyList<Insumo> existentes)
        {
            var indice = new Indice();
            foreach (var p in existentes)
            {
                var codigo = InsumosExcelParser.NormCodigo(p.Sku);
                if (codigo.Length > 0) Add(indice._porCodigo, codigo, p);
                var nombre = InsumosExcelParser.NormalizarNombre(p.Descripcion);
                if (nombre.Length > 0) Add(indice._porNombre, nombre, p);
            }
            return indice;
        }

        public Match Resolver(InsumoExcelFila fila)
        {
            var codigo = InsumosExcelParser.NormCodigo(fila.Sku);
            if (codigo.Length > 0 && _porCodigo.TryGetValue(codigo, out var porCodigo))
            {
                var lista = Distintos(porCodigo);
                if (lista.Count > 1)
                    return new Match { Ambiguo = true, Mensaje = "Hay más de un insumo con el código " + codigo };
                return new Match { Insumo = lista[0], Coincidencia = "Código" };
            }

            var nombre = InsumosExcelParser.NormalizarNombre(fila.Descripcion);
            if (nombre.Length > 0 && _porNombre.TryGetValue(nombre, out var porNombre))
            {
                var lista = Distintos(porNombre);
                if (lista.Count > 1)
                    return new Match { Ambiguo = true, Mensaje = "Hay más de un insumo con el nombre " + (fila.Descripcion ?? "").Trim() };
                return new Match { Insumo = lista[0], Coincidencia = "Nombre" };
            }

            return new Match();
        }

        private static void Add(Dictionary<string, List<Insumo>> map, string clave, Insumo p)
        {
            if (!map.TryGetValue(clave, out var lista))
            {
                lista = new List<Insumo>();
                map[clave] = lista;
            }
            lista.Add(p);
        }

        private static List<Insumo> Distintos(List<Insumo> lista)
        {
            var vistos = new HashSet<int>();
            var r = new List<Insumo>();
            foreach (var p in lista)
            {
                if (vistos.Add(p.Id)) r.Add(p);
            }
            return r;
        }
    }

    public static bool TryLeerEdiciones(string? json, out List<VMInsumoImportFila>? ediciones, out string? error)
    {
        ediciones = null;
        error = null;
        if (string.IsNullOrWhiteSpace(json)) return true;
        try
        {
            ediciones = JsonSerializer.Deserialize<List<VMInsumoImportFila>>(json, JsonOpciones);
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

    public static void AplicarEdiciones(InsumosExcelLectura lectura, IReadOnlyList<VMInsumoImportFila>? ediciones)
    {
        if (ediciones == null || ediciones.Count == 0 || lectura.Filas.Count == 0) return;
        var map = new Dictionary<int, VMInsumoImportFila>();
        foreach (var vm in ediciones)
        {
            if (vm == null || !vm.Editada || vm.Fila <= 0) continue;
            map[vm.Fila] = vm;
        }
        if (map.Count == 0) return;
        for (var i = 0; i < lectura.Filas.Count; i++)
        {
            if (map.TryGetValue(lectura.Filas[i].FilaExcel, out var vm))
                lectura.Filas[i] = InsumosExcelParser.DesdeEdicion(vm);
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

    public static void ExcluirFilas(InsumosExcelLectura lectura, IReadOnlySet<int>? filas)
    {
        if (filas == null || filas.Count == 0 || lectura.Filas.Count == 0) return;
        lectura.Filas.RemoveAll(f => filas.Contains(f.FilaExcel));
    }

    public static void ConservarEditadas(VMInsumoImportacion preview, IReadOnlyList<VMInsumoImportFila>? ediciones)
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

public sealed class InsumoImportPlan
{
    public VMInsumoImportacion Preview { get; init; } = new();
    public List<InsumoImportado> Altas { get; init; } = new();
    public List<InsumoImportado> Actualizaciones { get; init; } = new();
}
