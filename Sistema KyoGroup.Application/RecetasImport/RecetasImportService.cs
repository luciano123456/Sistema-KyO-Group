using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.Application.RecetasImport;

public class ImportSolicitud
{
    public IFormFile? Archivo { get; set; }
    public int IdUnidadNegocio { get; set; }
    public bool ActualizarExistentes { get; set; } = true;
}

public class ImportResultado
{
    public bool Ok { get; set; }
    public string Mensaje { get; set; } = "";
    public int Recetas { get; set; }
    public int Subrecetas { get; set; }
}

/// <summary>
/// Importación de subrecetas o recetas desde la plantilla Excel.
/// Previsualizar y confirmar usan exactamente el mismo análisis (<see cref="RecetasImportAnalizador"/>).
/// </summary>
public class RecetasImportService
{
    private const long MaxBytes = 40_000_000;

    private readonly SistemaKyoGroupContext _db;

    public RecetasImportService(SistemaKyoGroupContext db)
    {
        _db = db;
    }

    // ------------------------------------------------------------------
    // Opciones del modal
    // ------------------------------------------------------------------

    public async Task<object> OpcionesAsync(int idUsuario)
    {
        var uns = await (from uu in _db.UsuariosUnidadesNegocios.AsNoTracking()
                         join un in _db.UnidadesNegocios.AsNoTracking() on uu.IdUnidadNegocio equals un.Id
                         where uu.IdUsuario == idUsuario
                         orderby un.Nombre
                         select new { un.Id, un.Nombre }).ToListAsync();
        return new { UnidadesNegocio = uns.Select(u => new { u.Id, Nombre = u.Nombre ?? ("UN " + u.Id) }).ToList() };
    }

    // ------------------------------------------------------------------
    // Previsualizar
    // ------------------------------------------------------------------

    public async Task<ImpPlan> AnalizarAsync(ImportSolicitud solicitud, bool esSubrecetas, int idUsuario)
    {
        var tipo = esSubrecetas ? "subrecetas" : "recetas";
        var falla = await ValidarSolicitudAsync(solicitud, idUsuario);
        if (falla != null) return PlanConError(tipo, solicitud.Archivo?.FileName, falla);

        ImpLectura lectura;
        await using (var stream = solicitud.Archivo!.OpenReadStream())
            lectura = RecetasImportLector.Leer(stream, solicitud.Archivo.FileName, esSubrecetas);
        if (lectura.Error != null) return PlanConError(tipo, lectura.Archivo, lectura.Error);

        var catalogos = await CargarCatalogosAsync(solicitud.IdUnidadNegocio, esSubrecetas);
        return RecetasImportAnalizador.Analizar(lectura, catalogos,
            new ImpOpciones { EsSubrecetas = esSubrecetas, ActualizarExistentes = solicitud.ActualizarExistentes });
    }

    private static ImpPlan PlanConError(string tipo, string? archivo, string error)
        => new()
        {
            Preview = new VMImportacionRecetas { Ok = false, Error = error, Tipo = tipo, Archivo = archivo ?? "" },
        };

    private async Task<string?> ValidarSolicitudAsync(ImportSolicitud solicitud, int idUsuario)
    {
        if (idUsuario <= 0) return "Sesión vencida. Volvé a iniciar sesión.";
        if (solicitud.Archivo == null || solicitud.Archivo.Length == 0) return "Elegí un archivo Excel (.xlsx).";
        if (solicitud.Archivo.Length > MaxBytes) return "El archivo es demasiado grande.";
        if (!solicitud.Archivo.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)
            && !solicitud.Archivo.FileName.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase))
            return "El archivo tiene que ser un Excel .xlsx. Usá la plantilla de importación.";
        if (solicitud.IdUnidadNegocio <= 0) return "Elegí la unidad de negocio.";

        var tieneAcceso = await _db.UsuariosUnidadesNegocios.AsNoTracking()
            .AnyAsync(x => x.IdUsuario == idUsuario && x.IdUnidadNegocio == solicitud.IdUnidadNegocio);
        return tieneAcceso ? null : "No tenés acceso a esa unidad de negocio.";
    }

    private async Task<ImpCatalogos> CargarCatalogosAsync(int idUn, bool esSubrecetas)
    {
        var cat = new ImpCatalogos();

        cat.Unidades = await _db.UnidadesMedida.AsNoTracking()
            .Select(u => new ImpUnidad(u.Id, u.Nombre)).ToListAsync();

        var insumos = await _db.Insumos.AsNoTracking()
            .Where(i => !i.InsumosUnidadesNegocios.Any() || i.InsumosUnidadesNegocios.Any(u => u.IdUnidadNegocio == idUn))
            .Select(i => new
            {
                i.Id,
                i.Sku,
                i.Descripcion,
                Unidad = i.IdUnidadMedidaNavigation.Nombre,
                Costo = i.InsumosProveedores
                    .Where(p => p.IdListaProveedorNavigation.CostoUnitario > 0)
                    .Min(p => (decimal?)p.IdListaProveedorNavigation.CostoUnitario),
            }).ToListAsync();
        cat.Insumos = insumos.Select(i => new ImpInsumo(i.Id, i.Descripcion, i.Sku ?? "", i.Unidad, i.Costo ?? 0m)).ToList();

        var subs = await _db.SubRecetas.AsNoTracking()
            .Where(s => s.IdUnidadNegocio == idUn)
            .Select(s => new
            {
                s.Id,
                s.Sku,
                s.Descripcion,
                s.IdUnidadMedida,
                Unidad = s.IdUnidadMedidaNavigation.Nombre,
                s.Rendimiento,
                s.CostoUnitario,
                Ins = s.SubRecetasInsumos.Select(x => new { x.IdInsumo, x.Cantidad }).ToList(),
                Hijas = s.SubRecetasSubRecetaIdSubRecetaPadreNavigations.Select(x => new { x.IdSubRecetaHija, x.Cantidad }).ToList(),
            }).ToListAsync();
        cat.Subrecetas = subs.Select(s => new ImpExistente(
            s.Id, s.Sku ?? "", s.Descripcion, s.IdUnidadMedida, s.Unidad, s.Rendimiento, s.CostoUnitario ?? 0m,
            s.Ins.Select(x => new ImpLineaExistente('I', x.IdInsumo, x.Cantidad))
                .Concat(s.Hijas.Select(x => new ImpLineaExistente('S', x.IdSubRecetaHija, x.Cantidad))).ToList())).ToList();

        if (esSubrecetas)
        {
            cat.Categorias = await _db.SubRecetasCategorias.AsNoTracking().Select(c => c.Nombre).ToListAsync();
            return cat;
        }

        var recetas = await _db.Recetas.AsNoTracking()
            .Where(r => r.IdUnidadNegocio == idUn)
            .Select(r => new
            {
                r.Id,
                r.Sku,
                r.Descripcion,
                r.IdUnidadMedida,
                Unidad = r.IdUnidadMedidaNavigation.Nombre,
                r.Rendimiento,
                r.CostoUnitario,
                Ins = r.RecetasInsumos.Select(x => new { x.IdInsumo, x.Cantidad }).ToList(),
                Subs = r.RecetasSubReceta.Select(x => new { x.IdSubReceta, x.Cantidad }).ToList(),
            }).ToListAsync();
        cat.Recetas = recetas.Select(r => new ImpExistente(
            r.Id, r.Sku ?? "", r.Descripcion, r.IdUnidadMedida, r.Unidad, r.Rendimiento, r.CostoUnitario ?? 0m,
            r.Ins.Select(x => new ImpLineaExistente('I', x.IdInsumo, x.Cantidad))
                .Concat(r.Subs.Select(x => new ImpLineaExistente('S', x.IdSubReceta, x.Cantidad))).ToList())).ToList();

        cat.Categorias = await _db.RecetasCategorias.AsNoTracking().Select(c => c.Nombre).ToListAsync();
        return cat;
    }

    // ------------------------------------------------------------------
    // Confirmar
    // ------------------------------------------------------------------

    public async Task<ImportResultado> ImportarAsync(ImportSolicitud solicitud, bool esSubrecetas, int idUsuario)
    {
        var plan = await AnalizarAsync(solicitud, esSubrecetas, idUsuario);
        var vm = plan.Preview;
        if (!vm.Ok) return new ImportResultado { Ok = false, Mensaje = vm.Error ?? "No se pudo analizar el archivo." };
        if (!vm.PuedeConfirmar) return new ImportResultado { Ok = false, Mensaje = vm.Confirmacion };

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var usuarioNombre = await _db.Usuarios.AsNoTracking()
                .Where(u => u.Id == idUsuario).Select(u => u.Usuario).FirstOrDefaultAsync();

            if (esSubrecetas) await GuardarSubrecetasAsync(plan, solicitud.IdUnidadNegocio, idUsuario, usuarioNombre);
            else await GuardarRecetasAsync(plan, solicitud.IdUnidadNegocio, idUsuario, usuarioNombre);

            await tx.CommitAsync();
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            _db.ChangeTracker.Clear();
            return new ImportResultado
            {
                Ok = false,
                Mensaje = "No se pudo importar, no se guardó nada: " + (ex.InnerException?.Message ?? ex.Message),
            };
        }

        var nombre = esSubrecetas ? "subrecetas" : "recetas";
        var partes = new List<string>();
        if (vm.Altas > 0) partes.Add($"{vm.Altas} nueva(s)");
        if (vm.Actualizaciones > 0) partes.Add($"{vm.Actualizaciones} actualizada(s)");
        var omitidas = vm.Errores + vm.Bloqueadas;
        var mensaje = $"Se importaron {string.Join(" y ", partes)} {nombre}.";
        if (omitidas > 0) mensaje += $" {omitidas} fila(s) quedaron afuera por errores.";

        return new ImportResultado
        {
            Ok = true,
            Mensaje = mensaje,
            Recetas = esSubrecetas ? 0 : vm.Altas + vm.Actualizaciones,
            Subrecetas = esSubrecetas ? vm.Altas + vm.Actualizaciones : 0,
        };
    }

    private async Task<Dictionary<string, int>> AsegurarCategoriasAsync(ImpPlan plan, bool esSubrecetas)
    {
        var mapa = new Dictionary<string, int>(StringComparer.Ordinal);
        var nombres = plan.Unidades.Where(u => u.IdExistente == null && !string.IsNullOrWhiteSpace(u.Categoria))
            .Select(u => u.Categoria!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        if (esSubrecetas)
        {
            var existentes = await _db.SubRecetasCategorias.ToListAsync();
            foreach (var c in existentes) mapa.TryAdd(ImpTexto.Clave(c.Nombre), c.Id);
            var nuevas = new List<SubRecetasCategoria>();
            foreach (var n in nombres.Where(n => !mapa.ContainsKey(ImpTexto.Clave(n))))
            {
                var c = new SubRecetasCategoria { Nombre = n };
                nuevas.Add(c);
                _db.SubRecetasCategorias.Add(c);
            }

            if (nuevas.Count > 0) await _db.SaveChangesAsync();
            foreach (var c in nuevas) mapa[ImpTexto.Clave(c.Nombre)] = c.Id;
        }
        else
        {
            var existentes = await _db.RecetasCategorias.ToListAsync();
            foreach (var c in existentes) mapa.TryAdd(ImpTexto.Clave(c.Nombre), c.Id);
            var nuevas = new List<RecetasCategoria>();
            foreach (var n in nombres.Where(n => !mapa.ContainsKey(ImpTexto.Clave(n))))
            {
                var c = new RecetasCategoria { Nombre = n };
                nuevas.Add(c);
                _db.RecetasCategorias.Add(c);
            }

            if (nuevas.Count > 0) await _db.SaveChangesAsync();
            foreach (var c in nuevas) mapa[ImpTexto.Clave(c.Nombre)] = c.Id;
        }

        return mapa;
    }

    // ------------------------------------------------------------------
    // Subrecetas: dos pasadas (primero los encabezados, así todas tienen Id; después las líneas)
    // ------------------------------------------------------------------

    private async Task GuardarSubrecetasAsync(ImpPlan plan, int idUn, int idUsuario, string? usuarioNombre)
    {
        var categorias = await AsegurarCategoriasAsync(plan, esSubrecetas: true);
        var ahora = DateTime.Now;

        var idsExistentes = plan.Unidades.Where(u => u.IdExistente != null).Select(u => u.IdExistente!.Value).ToList();
        var existentes = await _db.SubRecetas.Where(s => idsExistentes.Contains(s.Id)).ToDictionaryAsync(s => s.Id);

        var entidades = new Dictionary<string, SubReceta>(StringComparer.Ordinal);

        // Pasada 1: encabezados.
        foreach (var u in plan.Unidades)
        {
            SubReceta s;
            if (u.IdExistente == null)
            {
                s = new SubReceta
                {
                    IdUnidadNegocio = idUn,
                    Sku = u.Sku,
                    IdCategoria = categorias[ImpTexto.Clave(u.Categoria)],
                    IdUsuarioRegistra = idUsuario,
                    FechaRegistra = ahora,
                };
                _db.SubRecetas.Add(s);
            }
            else
            {
                s = existentes[u.IdExistente.Value];
                s.IdUsuarioModifica = idUsuario;
                s.FechaModifica = ahora;
            }

            s.Descripcion = u.Nombre;
            s.IdUnidadMedida = u.IdUnidadMedida;
            s.Rendimiento = u.Rendimiento;
            s.CostoInsumos = u.CostoInsumos;
            s.CostoSubRecetas = u.CostoSubrecetas;
            s.CostoPorcion = u.CostoPorcion;
            s.CostoUnitario = u.CostoUnitario;
            s.FechaActualizacion = ahora;
            entidades[u.Key] = s;
        }

        await _db.SaveChangesAsync();

        // Pasada 2: líneas (ahora todas las subrecetas de la tanda tienen Id).
        var ins = await _db.SubRecetasInsumos.Where(x => idsExistentes.Contains(x.IdSubReceta)).ToListAsync();
        var hijas = await _db.SubRecetasSubRecetas.Where(x => idsExistentes.Contains(x.IdSubRecetaPadre)).ToListAsync();

        foreach (var u in plan.Unidades)
        {
            var s = entidades[u.Key];
            var esAlta = u.IdExistente == null;

            // Insumos
            var insActuales = ins.Where(x => x.IdSubReceta == s.Id).ToDictionary(x => x.IdInsumo);
            var insNuevos = u.Lineas.Where(l => l.Tipo == 'I').ToList();
            foreach (var viejo in insActuales.Values.Where(v => insNuevos.All(n => n.IdDestino != v.IdInsumo)))
                _db.SubRecetasInsumos.Remove(viejo);
            foreach (var n in insNuevos)
            {
                if (insActuales.TryGetValue(n.IdDestino, out var act))
                {
                    if (act.Cantidad == n.Cantidad && act.CostoUnitario == n.CostoUnitario && act.SubTotal == n.Subtotal) continue;
                    act.Cantidad = n.Cantidad;
                    act.CostoUnitario = n.CostoUnitario;
                    act.SubTotal = n.Subtotal;
                    act.IdUsuarioModifica = idUsuario;
                    act.FechaModifica = ahora;
                }
                else
                {
                    _db.SubRecetasInsumos.Add(new SubRecetasInsumo
                    {
                        IdSubReceta = s.Id,
                        IdInsumo = n.IdDestino,
                        Cantidad = n.Cantidad,
                        CostoUnitario = n.CostoUnitario,
                        SubTotal = n.Subtotal,
                        IdUsuarioRegistra = idUsuario,
                        FechaRegistra = ahora,
                    });
                }
            }

            // Subrecetas hijas
            var hijasActuales = hijas.Where(x => x.IdSubRecetaPadre == s.Id).ToDictionary(x => x.IdSubRecetaHija);
            var hijasNuevas = u.Lineas.Where(l => l.Tipo == 'S')
                .Select(l => (Linea: l, IdHija: l.KeySub != null && entidades.TryGetValue(l.KeySub, out var h) ? h.Id : l.IdDestino))
                .ToList();
            foreach (var vieja in hijasActuales.Values.Where(v => hijasNuevas.All(n => n.IdHija != v.IdSubRecetaHija)))
                _db.SubRecetasSubRecetas.Remove(vieja);
            foreach (var (l, idHija) in hijasNuevas)
            {
                if (hijasActuales.TryGetValue(idHija, out var act))
                {
                    if (act.Cantidad == l.Cantidad && act.CostoUnitario == l.CostoUnitario && act.Subtotal == l.Subtotal) continue;
                    act.Cantidad = l.Cantidad;
                    act.CostoUnitario = l.CostoUnitario;
                    act.Subtotal = l.Subtotal;
                    act.IdUsuarioModifica = idUsuario;
                    act.FechaModifica = ahora;
                }
                else
                {
                    _db.SubRecetasSubRecetas.Add(new SubRecetasSubReceta
                    {
                        IdSubRecetaPadre = s.Id,
                        IdSubRecetaHija = idHija,
                        Cantidad = l.Cantidad,
                        CostoUnitario = l.CostoUnitario,
                        Subtotal = l.Subtotal,
                        IdUsuarioRegistra = idUsuario,
                        FechaRegistra = ahora,
                    });
                }
            }

            RecetaHistorialHelper.Agregar(
                _db, RecetaHistorialHelper.TipoSubReceta, s.Id,
                esAlta ? "Creacion" : "Modificacion",
                esAlta ? $"Alta de subreceta \"{u.Nombre}\" (SKU {u.Sku}) por importación desde Excel"
                       : $"Modificación de subreceta \"{u.Nombre}\" (SKU {u.Sku}) por importación desde Excel",
                $"Insumos: {insNuevos.Count}. Subrecetas hijas: {hijasNuevas.Count}. Costo unitario: {RecetaHistorialHelper.FormatearValor(u.CostoUnitario)}. Rendimiento: {RecetaHistorialHelper.FormatearValor(u.Rendimiento)}.",
                idUsuario, usuarioNombre);
        }

        await _db.SaveChangesAsync();

        // Lo que ya existía y usa estas subrecetas (y no vino en el archivo) tiene que reflejar los costos nuevos.
        var costos = plan.Unidades.Where(u => u.IdExistente != null)
            .ToDictionary(u => u.IdExistente!.Value, u => u.CostoUnitario);
        if (costos.Count > 0)
        {
            var propios = entidades.Values.Select(e => e.Id).ToHashSet();
            await PropagarHaciaArribaAsync(costos, propios, idUsuario, usuarioNombre);
            await _db.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Subrecetas y recetas que usan (directa o indirectamente) una subreceta cuyo costo cambió: se recalculan de abajo hacia arriba.
    /// </summary>
    private async Task PropagarHaciaArribaAsync(Dictionary<int, decimal> costosCambiados, HashSet<int> propiosDeLaTanda, int idUsuario, string? usuarioNombre)
    {
        var relaciones = await _db.SubRecetasSubRecetas.AsNoTracking()
            .Select(x => new { x.IdSubRecetaPadre, x.IdSubRecetaHija }).ToListAsync();
        var padresDe = relaciones.GroupBy(r => r.IdSubRecetaHija)
            .ToDictionary(g => g.Key, g => g.Select(r => r.IdSubRecetaPadre).Distinct().ToList());

        // Ancestros de lo que cambió.
        var afectadas = new HashSet<int>();
        var cola = new Queue<int>(costosCambiados.Keys);
        while (cola.Count > 0)
        {
            var id = cola.Dequeue();
            if (!padresDe.TryGetValue(id, out var padres)) continue;
            foreach (var p in padres)
                if (afectadas.Add(p)) cola.Enqueue(p);
        }

        // Las de la tanda ya quedaron bien calculadas.
        afectadas.ExceptWith(propiosDeLaTanda);

        var costosSub = new Dictionary<int, decimal>(costosCambiados);
        var ahora = DateTime.Now;

        // Orden: primero las que no dependen de otras afectadas.
        var pendientes = new HashSet<int>(afectadas);
        var orden = new List<int>();
        while (pendientes.Count > 0)
        {
            var listas = pendientes
                .Where(id => !relaciones.Any(r => r.IdSubRecetaPadre == id && pendientes.Contains(r.IdSubRecetaHija) && r.IdSubRecetaHija != id))
                .ToList();
            if (listas.Count == 0) { orden.AddRange(pendientes); break; }
            foreach (var id in listas) { orden.Add(id); pendientes.Remove(id); }
        }

        foreach (var id in orden)
        {
            var sub = await _db.SubRecetas
                .Include(x => x.SubRecetasInsumos)
                .Include(x => x.SubRecetasSubRecetaIdSubRecetaPadreNavigations)
                .FirstOrDefaultAsync(x => x.Id == id);
            if (sub == null) continue;

            foreach (var l in sub.SubRecetasSubRecetaIdSubRecetaPadreNavigations)
            {
                if (!costosSub.TryGetValue(l.IdSubRecetaHija, out var costo)) continue;
                l.CostoUnitario = Math.Round(costo, 2);
                l.Subtotal = Math.Round(l.Cantidad * costo, 2);
                l.IdUsuarioModifica = idUsuario;
                l.FechaModifica = ahora;
            }

            var costoIns = sub.SubRecetasInsumos.Sum(x => x.SubTotal);
            var costoSubs = sub.SubRecetasSubRecetaIdSubRecetaPadreNavigations.Sum(x => x.Subtotal);
            var porcion = costoIns + costoSubs;
            var rinde = sub.Rendimiento.GetValueOrDefault(1m);
            if (rinde == 0) rinde = 1m;
            var unitario = Math.Round(porcion / rinde, 2);
            costosSub[id] = unitario;

            var antes = sub.CostoUnitario ?? 0m;
            if (sub.CostoInsumos == costoIns && sub.CostoSubRecetas == costoSubs && sub.CostoPorcion == porcion && sub.CostoUnitario == unitario)
                continue;

            sub.CostoInsumos = costoIns;
            sub.CostoSubRecetas = costoSubs;
            sub.CostoPorcion = porcion;
            sub.CostoUnitario = unitario;
            sub.FechaActualizacion = ahora;
            sub.IdUsuarioModifica = idUsuario;
            sub.FechaModifica = ahora;

            RecetaHistorialHelper.Agregar(
                _db, RecetaHistorialHelper.TipoSubReceta, id, "Modificacion",
                $"Costos de subreceta \"{sub.Descripcion}\" actualizados por importación de subrecetas",
                $"Costo unitario: {RecetaHistorialHelper.FormatearValor(antes)} → {RecetaHistorialHelper.FormatearValor(unitario)}",
                idUsuario, usuarioNombre);
        }

        // Recetas que usan alguna subreceta que cambió.
        var idsCambiadas = costosSub.Keys.ToList();
        var idsRecetas = await _db.RecetasSubRecetas.AsNoTracking()
            .Where(x => idsCambiadas.Contains(x.IdSubReceta))
            .Select(x => x.IdReceta).Distinct().ToListAsync();

        foreach (var idReceta in idsRecetas)
        {
            var r = await _db.Recetas
                .Include(x => x.RecetasInsumos)
                .Include(x => x.RecetasSubReceta)
                .FirstOrDefaultAsync(x => x.Id == idReceta);
            if (r == null) continue;

            foreach (var l in r.RecetasSubReceta)
            {
                if (!costosSub.TryGetValue(l.IdSubReceta, out var costo)) continue;
                l.CostoUnitario = Math.Round(costo, 2);
                l.SubTotal = Math.Round(l.Cantidad * costo, 2);
                l.IdUsuarioModifica = idUsuario;
                l.FechaModifica = ahora;
            }

            var costoIns = r.RecetasInsumos.Sum(x => x.SubTotal);
            var costoSubs = r.RecetasSubReceta.Sum(x => x.SubTotal ?? 0m);
            var porcion = costoIns + costoSubs;
            var rinde = r.Rendimiento.GetValueOrDefault(1m);
            if (rinde == 0) rinde = 1m;
            var unitario = Math.Round(porcion / rinde, 2);

            var antes = r.CostoUnitario ?? 0m;
            if (r.CostoInsumos == costoIns && r.CostoSubRecetas == costoSubs && r.CostoPorcion == porcion && r.CostoUnitario == unitario)
                continue;

            r.CostoInsumos = costoIns;
            r.CostoSubRecetas = costoSubs;
            r.CostoPorcion = porcion;
            r.CostoUnitario = unitario;
            r.FechaActualizacion = ahora;
            r.IdUsuarioModifica = idUsuario;
            r.FechaModifica = ahora;

            RecetaHistorialHelper.Agregar(
                _db, RecetaHistorialHelper.TipoReceta, idReceta, "Modificacion",
                $"Costos de receta \"{r.Descripcion}\" actualizados por importación de subrecetas",
                $"Costo unitario: {RecetaHistorialHelper.FormatearValor(antes)} → {RecetaHistorialHelper.FormatearValor(unitario)}",
                idUsuario, usuarioNombre);
        }
    }

    // ------------------------------------------------------------------
    // Recetas (usan subrecetas que ya existen en el sistema)
    // ------------------------------------------------------------------

    private async Task GuardarRecetasAsync(ImpPlan plan, int idUn, int idUsuario, string? usuarioNombre)
    {
        var categorias = await AsegurarCategoriasAsync(plan, esSubrecetas: false);
        var ahora = DateTime.Now;

        var idsExistentes = plan.Unidades.Where(u => u.IdExistente != null).Select(u => u.IdExistente!.Value).ToList();
        var existentes = await _db.Recetas.Where(r => idsExistentes.Contains(r.Id)).ToDictionaryAsync(r => r.Id);
        var entidades = new Dictionary<string, Receta>(StringComparer.Ordinal);

        foreach (var u in plan.Unidades)
        {
            Receta r;
            if (u.IdExistente == null)
            {
                r = new Receta
                {
                    IdUnidadNegocio = idUn,
                    Sku = u.Sku,
                    IdCategoria = categorias[ImpTexto.Clave(u.Categoria)],
                    IdUsuarioRegistra = idUsuario,
                    FechaRegistra = ahora,
                };
                _db.Recetas.Add(r);
            }
            else
            {
                r = existentes[u.IdExistente.Value];
                r.IdUsuarioModifica = idUsuario;
                r.FechaModifica = ahora;
            }

            r.Descripcion = u.Nombre;
            r.IdUnidadMedida = u.IdUnidadMedida;
            r.Rendimiento = u.Rendimiento;
            r.CostoInsumos = u.CostoInsumos;
            r.CostoSubRecetas = u.CostoSubrecetas;
            r.CostoPorcion = u.CostoPorcion;
            r.CostoUnitario = u.CostoUnitario;
            r.FechaActualizacion = ahora;
            entidades[u.Key] = r;
        }

        await _db.SaveChangesAsync();

        var ins = await _db.RecetasInsumos.Where(x => idsExistentes.Contains(x.IdReceta)).ToListAsync();
        var subs = await _db.RecetasSubRecetas.Where(x => idsExistentes.Contains(x.IdReceta)).ToListAsync();

        foreach (var u in plan.Unidades)
        {
            var r = entidades[u.Key];
            var esAlta = u.IdExistente == null;

            var insActuales = ins.Where(x => x.IdReceta == r.Id).ToDictionary(x => x.IdInsumo);
            var insNuevos = u.Lineas.Where(l => l.Tipo == 'I').ToList();
            foreach (var viejo in insActuales.Values.Where(v => insNuevos.All(n => n.IdDestino != v.IdInsumo)))
                _db.RecetasInsumos.Remove(viejo);
            foreach (var n in insNuevos)
            {
                if (insActuales.TryGetValue(n.IdDestino, out var act))
                {
                    if (act.Cantidad == n.Cantidad && act.CostoUnitario == n.CostoUnitario && act.SubTotal == n.Subtotal) continue;
                    act.Cantidad = n.Cantidad;
                    act.CostoUnitario = n.CostoUnitario;
                    act.SubTotal = n.Subtotal;
                    act.IdUsuarioModifica = idUsuario;
                    act.FechaModifica = ahora;
                }
                else
                {
                    _db.RecetasInsumos.Add(new RecetasInsumo
                    {
                        IdReceta = r.Id,
                        IdInsumo = n.IdDestino,
                        Cantidad = n.Cantidad,
                        CostoUnitario = n.CostoUnitario,
                        SubTotal = n.Subtotal,
                        IdUsuarioRegistra = idUsuario,
                        FechaRegistra = ahora,
                    });
                }
            }

            var subsActuales = subs.Where(x => x.IdReceta == r.Id).ToDictionary(x => x.IdSubReceta);
            var subsNuevas = u.Lineas.Where(l => l.Tipo == 'S').ToList();
            foreach (var vieja in subsActuales.Values.Where(v => subsNuevas.All(n => n.IdDestino != v.IdSubReceta)))
                _db.RecetasSubRecetas.Remove(vieja);
            foreach (var n in subsNuevas)
            {
                if (subsActuales.TryGetValue(n.IdDestino, out var act))
                {
                    if (act.Cantidad == n.Cantidad && act.CostoUnitario == n.CostoUnitario && act.SubTotal == n.Subtotal) continue;
                    act.Cantidad = n.Cantidad;
                    act.CostoUnitario = n.CostoUnitario;
                    act.SubTotal = n.Subtotal;
                    act.IdUsuarioModifica = idUsuario;
                    act.FechaModifica = ahora;
                }
                else
                {
                    _db.RecetasSubRecetas.Add(new RecetasSubReceta
                    {
                        IdReceta = r.Id,
                        IdSubReceta = n.IdDestino,
                        Cantidad = n.Cantidad,
                        CostoUnitario = n.CostoUnitario,
                        SubTotal = n.Subtotal,
                        IdUsuarioRegistra = idUsuario,
                        FechaRegistra = ahora,
                    });
                }
            }

            RecetaHistorialHelper.Agregar(
                _db, RecetaHistorialHelper.TipoReceta, r.Id,
                esAlta ? "Creacion" : "Modificacion",
                esAlta ? $"Alta de receta \"{u.Nombre}\" (SKU {u.Sku}) por importación desde Excel"
                       : $"Modificación de receta \"{u.Nombre}\" (SKU {u.Sku}) por importación desde Excel",
                $"Insumos: {insNuevos.Count}. Subrecetas: {subsNuevas.Count}. Costo unitario: {RecetaHistorialHelper.FormatearValor(u.CostoUnitario)}. Rendimiento: {RecetaHistorialHelper.FormatearValor(u.Rendimiento)}.",
                idUsuario, usuarioNombre);
        }

        await _db.SaveChangesAsync();
    }
}
