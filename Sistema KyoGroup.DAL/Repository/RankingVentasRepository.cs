using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL.Contracts;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.DAL.Grid;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.RankingVentas;
using System.Globalization;
using System.Text;

namespace SistemaKyoGroup.DAL.Repository;

public class RankingVentasRepository : IRankingVentasRepository
{
    public const string TipoMaxiRest = "MaxiRest RankingVentas";
    private static readonly string[] SkusAuxiliares = { "10405", "6050", "20091", "2460", "2507", "6093" };

    private readonly SistemaKyoGroupContext _db;
    private readonly IStockInventarioSync _stock;

    public RankingVentasRepository(SistemaKyoGroupContext db, IStockInventarioSync stock)
    {
        _db = db;
        _stock = stock;
    }

    public async Task EnsureTipoMaxiRestAsync()
    {
        if (!await _db.ImportacionesTipos.AnyAsync(t => t.Nombre == TipoMaxiRest))
        {
            _db.ImportacionesTipos.Add(new ImportacionesTipo { Nombre = TipoMaxiRest });
            await _db.SaveChangesAsync();
        }
    }

    public async Task<int> ObtenerIdTipoMaxiRestAsync()
    {
        await EnsureTipoMaxiRestAsync();
        return await _db.ImportacionesTipos.Where(t => t.Nombre == TipoMaxiRest).Select(t => t.Id).FirstAsync();
    }

    private IQueryable<Importacion> RankingImportaciones(bool tracking = false)
    {
        var tipoId = _db.ImportacionesTipos
            .Where(t => t.Nombre == TipoMaxiRest)
            .Select(t => t.Id)
            .FirstOrDefault();
        var query = _db.Importaciones.Where(i => i.IdTipo == tipoId);
        return tracking ? query : query.AsNoTracking();
    }

    public Task<Importacion?> ObtenerPorLocalFechaAsync(int idLocal, DateTime fecha)
    {
        var d = fecha.Date;
        return RankingImportaciones().FirstOrDefaultAsync(i => i.IdLocal == idLocal && i.Fecha == d);
    }

    public Task<Importacion?> ObtenerConLineasAsync(int id)
        => RankingImportaciones(true)
            .Include(i => i.ImportacionesReceta)
            .FirstOrDefaultAsync(i => i.Id == id);

    public async Task<List<Local>> ListarLocalesAsync()
        => await _db.Locales.AsNoTracking().OrderBy(l => l.Nombre).ToListAsync();

    public async Task<Dictionary<string, Receta>> MapRecetasPorSkuAsync(int? idUnidadNegocio = null)
    {
        var q = _db.Recetas.AsNoTracking()
            .AsSplitQuery()
            .Include(r => r.RecetasInsumos)
            .Include(r => r.RecetasSubReceta)
            .AsQueryable();
        if (idUnidadNegocio is > 0)
            q = q.Where(r => r.IdUnidadNegocio == idUnidadNegocio.Value
                || r.RecetasUnidadesNegocios.Any(u => u.IdUnidadNegocio == idUnidadNegocio.Value));

        var list = await q.ToListAsync();
        var map = new Dictionary<string, Receta>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in list)
        {
            var sku = NormalizeSku(r.Sku);
            if (sku.Length == 0) continue;
            if (!map.ContainsKey(sku)) map[sku] = r;
        }
        return map;
    }

    public async Task<Dictionary<string, RankingVentaInsumoMatchInfo>> MapInsumosPorSkuAsync(int? idUnidadNegocio = null)
    {
        var q = _db.Insumos.AsNoTracking()
            .AsSplitQuery()
            .Include(i => i.InsumosProveedores)
                .ThenInclude(p => p.IdListaProveedorNavigation)
            .AsQueryable();

        if (idUnidadNegocio is > 0)
        {
            q = q.Where(i =>
                !i.InsumosUnidadesNegocios.Any()
                || i.InsumosUnidadesNegocios.Any(u => u.IdUnidadNegocio == idUnidadNegocio.Value));
        }

        var list = await q.ToListAsync();
        var map = new Dictionary<string, RankingVentaInsumoMatchInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var i in list)
        {
            var sku = NormalizeSku(i.Sku);
            if (sku.Length == 0) continue;
            if (map.ContainsKey(sku)) continue;

            var costo = i.InsumosProveedores
                .Select(p => p.IdListaProveedorNavigation?.CostoUnitario ?? 0m)
                .Where(c => c > 0)
                .DefaultIfEmpty(0m)
                .Min();

            map[sku] = new RankingVentaInsumoMatchInfo { Id = i.Id, CostoUnitario = costo };
        }
        return map;
    }

    public static string NormalizeSku(string? sku)
    {
        if (string.IsNullOrWhiteSpace(sku)) return "";
        var s = sku.Trim();
        if (s.EndsWith(".0", StringComparison.Ordinal)) s = s[..^2];
        return s;
    }

    public async Task<GridResult<RankingVentaImportacionListItem>> ListarPaginado(
        GridQuery query, DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int>? locales = null)
    {
        var baseQ = DeLocales(RankingImportaciones(), idLocal, locales);
        if (desde.HasValue) baseQ = baseQ.Where(i => i.Fecha >= desde.Value.Date);
        if (hasta.HasValue) baseQ = baseQ.Where(i => i.Fecha <= hasta.Value.Date);
        if (idUnidadNegocio > 0) baseQ = baseQ.Where(i => i.IdUnidadNegocio == idUnidadNegocio);

        var total = await baseQ.CountAsync();

        var projected = baseQ.Select(i => new RankingVentaImportacionListItem
        {
            Id = i.Id,
            Fecha = i.Fecha,
            IdLocal = i.IdLocal,
            LocalNombre = i.IdLocalNavigation.Nombre ?? "",
            IdUnidadNegocio = i.IdUnidadNegocio,
            UnidadNegocioNombre = i.IdUnidadNegocioNavigation.Nombre ?? "",
            NombreArchivo = i.NombreArchivo,
            CantidadItems = i.ImportacionesReceta.Count,
            ItemsMatched = i.ImportacionesReceta.Count(r => r.Matched),
            TotalVenta = i.ImportacionesReceta.Sum(r => (decimal?)r.Subtotal) ?? 0,
            TotalCosto = i.ImportacionesReceta.Sum(r => (decimal?)r.SubtotalCosto) ?? 0,
            TotalGanancia = i.ImportacionesReceta.Sum(r => (decimal?)r.Ganancia) ?? 0,
            UsuarioNombre = i.IdUsuarioRegistraNavigation.Usuario,
            FechaRegistra = i.FechaRegistra
        });

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            projected = projected.Where(x =>
                (x.LocalNombre != null && x.LocalNombre.Contains(s)) ||
                (x.UnidadNegocioNombre != null && x.UnidadNegocioNombre.Contains(s)) ||
                (x.NombreArchivo != null && x.NombreArchivo.Contains(s)) ||
                (x.UsuarioNombre != null && x.UsuarioNombre.Contains(s)));
        }

        void ApplyCol(int idx, string? val)
        {
            if (string.IsNullOrWhiteSpace(val)) return;
            var v = val.Trim();
            projected = idx switch
            {
                1 => projected.Where(x => x.Id.ToString().Contains(v)),
                2 => projected.Where(x => x.Fecha.ToString().Contains(v) || x.Fecha.ToString("dd/MM/yyyy").Contains(v)),
                3 => projected.Where(x => x.LocalNombre.Contains(v)),
                4 => projected.Where(x => x.UnidadNegocioNombre.Contains(v)),
                5 => projected.Where(x => x.TotalVenta.ToString().Contains(v)),
                6 => projected.Where(x => x.TotalCosto.ToString().Contains(v)),
                7 => projected.Where(x => x.UsuarioNombre != null && x.UsuarioNombre.Contains(v)),
                _ => projected
            };
        }
        foreach (var kv in query.ColumnSearches) ApplyCol(kv.Key, kv.Value);

        var filtered = await projected.CountAsync();

        projected = query.OrderColumn switch
        {
            1 => query.OrderDesc ? projected.OrderByDescending(x => x.Id) : projected.OrderBy(x => x.Id),
            2 => query.OrderDesc ? projected.OrderByDescending(x => x.Fecha) : projected.OrderBy(x => x.Fecha),
            3 => query.OrderDesc ? projected.OrderByDescending(x => x.LocalNombre) : projected.OrderBy(x => x.LocalNombre),
            4 => query.OrderDesc ? projected.OrderByDescending(x => x.UnidadNegocioNombre) : projected.OrderBy(x => x.UnidadNegocioNombre),
            5 => query.OrderDesc ? projected.OrderByDescending(x => x.TotalVenta) : projected.OrderBy(x => x.TotalVenta),
            6 => query.OrderDesc ? projected.OrderByDescending(x => x.TotalCosto) : projected.OrderBy(x => x.TotalCosto),
            7 => query.OrderDesc ? projected.OrderByDescending(x => x.UsuarioNombre) : projected.OrderBy(x => x.UsuarioNombre),
            _ => query.OrderDesc ? projected.OrderByDescending(x => x.Fecha).ThenByDescending(x => x.Id)
                                 : projected.OrderBy(x => x.Fecha).ThenBy(x => x.Id)
        };

        var items = await projected.Paginar(query.Skip, query.Take).ToListAsync();
        foreach (var it in items)
            it.PorcentajeMatch = it.CantidadItems == 0 ? 0 : Math.Round(100m * it.ItemsMatched / it.CantidadItems, 1);

        return new GridResult<RankingVentaImportacionListItem> { Total = total, Filtered = filtered, Items = items };
    }

    public async Task<RankingVentaKpiIndexDto> ObtenerKpisIndexAsync(DateTime? desde, DateTime? hasta, IReadOnlyCollection<int>? locales = null)
    {
        var q = DeLocales(RankingImportaciones(), 0, locales);
        if (desde.HasValue) q = q.Where(i => i.Fecha >= desde.Value.Date);
        if (hasta.HasValue) q = q.Where(i => i.Fecha <= hasta.Value.Date);

        var importaciones = await q.CountAsync();
        var localesCargados = await q.Select(i => i.IdLocal).Distinct().CountAsync();
        var venta = await q.SelectMany(i => i.ImportacionesReceta).SumAsync(r => (decimal?)r.Subtotal) ?? 0;
        var sinMatch = await q.SelectMany(i => i.ImportacionesReceta).CountAsync(r => !r.Matched);

        return new RankingVentaKpiIndexDto
        {
            Importaciones = importaciones,
            VentaPeriodo = venta,
            LocalesCargados = localesCargados,
            ItemsSinMatch = sinMatch
        };
    }

    public async Task<RankingVentaImportacionDetalleDto?> ObtenerDetalleAsync(int id, IReadOnlyCollection<int>? locales = null)
    {
        var i = await DeLocales(RankingImportaciones(), 0, locales)
            .Include(x => x.IdLocalNavigation)
            .Include(x => x.IdUnidadNegocioNavigation)
            .Include(x => x.IdUsuarioRegistraNavigation)
            .Include(x => x.ImportacionesReceta)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (i == null) return null;

        var lineas = i.ImportacionesReceta
            .OrderByDescending(r => r.Subtotal)
            .Select(r => new RankingVentaLineaDto
            {
                Id = r.Id,
                Codigo = r.Codigo,
                Descripcion = r.Descripcion,
                Rubro = r.Rubro,
                RubroCodigo = r.RubroCodigo,
                Cantidad = r.Cantidad,
                PrecioUnitario = r.PrecioUnitario,
                Subtotal = r.Subtotal,
                CostoUnitario = r.CostoUnitario,
                SubtotalCosto = r.SubtotalCosto,
                Ganancia = r.Ganancia,
                Matched = r.Matched || r.IdReceta is > 0 || r.IdInsumo is > 0,
                IdReceta = r.IdReceta,
                IdInsumo = r.IdInsumo,
                IdRubro = r.IdRubro,
                TipoVinculo = r.ResolverTipoVinculo()
            }).ToList();

        return new RankingVentaImportacionDetalleDto
        {
            Id = i.Id,
            Fecha = i.Fecha,
            IdLocal = i.IdLocal,
            LocalNombre = i.IdLocalNavigation?.Nombre ?? "",
            IdUnidadNegocio = i.IdUnidadNegocio,
            UnidadNegocioNombre = i.IdUnidadNegocioNavigation?.Nombre ?? "",
            NombreArchivo = i.NombreArchivo,
            UsuarioNombre = i.IdUsuarioRegistraNavigation?.Usuario,
            FechaRegistra = i.FechaRegistra,
            TotalVenta = lineas.Sum(l => l.Subtotal),
            TotalCosto = lineas.Sum(l => l.SubtotalCosto),
            TotalGanancia = lineas.Sum(l => l.Ganancia),
            CantidadItems = lineas.Count,
            ItemsMatched = lineas.Count(l => l.Matched),
            Lineas = lineas
        };
    }

    public async Task<(bool Ok, int Id, string? Error, bool Reemplazo)> GuardarImportacionAsync(
        Importacion cabecera,
        List<ImportacionesReceta> lineas,
        bool reemplazarSiExiste,
        int idUsuario)
    {
        cabecera.Fecha = cabecera.Fecha.Date;
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var existente = await RankingImportaciones(true)
                .FirstOrDefaultAsync(i => i.IdLocal == cabecera.IdLocal &&
                    (i.Fecha == cabecera.Fecha ||
                     (cabecera.HashSHA256 != null && i.HashSHA256 == cabecera.HashSHA256)));

            var reemplazo = false;
            if (existente != null)
            {
                if (!reemplazarSiExiste)
                    return (false, existente.Id, "Ya existe una importación de RankingVentas para el local con la fecha o el mismo hash.", false);

                reemplazo = true;
                var idImp = existente.Id;
                await _stock.RevertirVentaImportacionAsync(idImp, idUsuario);
                await _db.ImportacionesInsumos
                    .Where(x => _db.ImportacionesRecetas.Any(r => r.Id == x.IdVentaReceta && r.IdImportacion == idImp))
                    .ExecuteDeleteAsync();
                await _db.ImportacionesSubRecetas
                    .Where(x => _db.ImportacionesRecetas.Any(r => r.Id == x.IdVentaReceta && r.IdImportacion == idImp))
                    .ExecuteDeleteAsync();
                await _db.ImportacionesRecetas.Where(r => r.IdImportacion == idImp).ExecuteDeleteAsync();
                _db.Importaciones.Remove(existente);
                await _db.SaveChangesAsync();
            }

            cabecera.IdUsuarioRegistra = idUsuario;
            cabecera.FechaRegistra = DateTime.Now;
            if (cabecera.NombreArchivo?.Length > 100)
                cabecera.NombreArchivo = cabecera.NombreArchivo[..100];

            _db.Importaciones.Add(cabecera);
            await _db.SaveChangesAsync();

            foreach (var linea in lineas)
            {
                linea.IdImportacion = cabecera.Id;
                linea.IdUsuarioRegistra = idUsuario;
                linea.FechaRegistra = DateTime.Now;
                if (linea.Descripcion?.Length > 250)
                    linea.Descripcion = linea.Descripcion[..250];
                if (linea.Codigo?.Length > 100)
                    linea.Codigo = linea.Codigo[..100];
                if (linea.Rubro?.Length > 100)
                    linea.Rubro = linea.Rubro[..100];
            }
            _db.ImportacionesRecetas.AddRange(lineas);
            await _db.SaveChangesAsync();

            var localNom = await EntidadHistorialHelper.NombreFkAsync(_db, "Local", cabecera.IdLocal);
            var nombreUser = await EntidadHistorialHelper.NombreUsuarioAsync(_db, idUsuario);
            EntidadHistorialHelper.Agregar(
                _db, EntidadHistorialHelper.Importacion, cabecera.Id,
                reemplazo ? EntidadHistorialHelper.AccionModificacion : EntidadHistorialHelper.AccionCreacion,
                reemplazo
                    ? $"Reimportación de ventas {localNom} {cabecera.Fecha:dd/MM/yyyy}"
                    : $"Importación de ventas {localNom} {cabecera.Fecha:dd/MM/yyyy}",
                $"Archivo: {cabecera.NombreArchivo}. Ítems: {lineas.Count}. Venta: {lineas.Sum(l => l.Subtotal):0.##}. Vinculados: {lineas.Count(l => l.Matched)}.",
                idUsuario, nombreUser);
            await _db.SaveChangesAsync();

            await _stock.AplicarVentaImportacionAsync(
                cabecera.Id, lineas, cabecera.IdLocal, cabecera.IdUnidadNegocio, cabecera.Fecha, idUsuario);

            await tx.CommitAsync();
            return (true, cabecera.Id, null, reemplazo);
        }
        catch (Exception)
        {
            try { await tx.RollbackAsync(); } catch { /* ignore */ }
            _db.ChangeTracker.Clear();
            return (false, 0, "No se pudo guardar la importación.", false);
        }
    }

    public async Task<bool> EliminarAsync(int id, int idUsuario, IReadOnlyCollection<int>? locales = null)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();
        var existente = await DeLocales(RankingImportaciones(true), 0, locales)
            .Include(i => i.ImportacionesReceta).ThenInclude(r => r.ImportacionesInsumos)
            .Include(i => i.ImportacionesReceta).ThenInclude(r => r.ImportacionesSubReceta)
            .FirstOrDefaultAsync(i => i.Id == id);
        if (existente == null)
        {
            await tx.RollbackAsync();
            return false;
        }

        try
        {
            await _stock.RevertirVentaImportacionAsync(existente.Id, idUsuario);

        var localNom = await EntidadHistorialHelper.NombreFkAsync(_db, "Local", existente.IdLocal);
        var fecha = existente.Fecha;
        var archivo = existente.NombreArchivo;

        foreach (var r in existente.ImportacionesReceta.ToList())
        {
            _db.ImportacionesInsumos.RemoveRange(r.ImportacionesInsumos);
            _db.ImportacionesSubRecetas.RemoveRange(r.ImportacionesSubReceta);
        }
        _db.ImportacionesRecetas.RemoveRange(existente.ImportacionesReceta);
        _db.Importaciones.Remove(existente);

        var nombreUser = await EntidadHistorialHelper.NombreUsuarioAsync(_db, idUsuario);
        EntidadHistorialHelper.Agregar(
            _db, EntidadHistorialHelper.Importacion, id,
            EntidadHistorialHelper.AccionEliminacion,
            $"Eliminación de ventas {localNom} {fecha:dd/MM/yyyy}",
            $"Archivo: {archivo}",
            idUsuario, nombreUser);

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return true;
        }
        catch
        {
            await tx.RollbackAsync();
            _db.ChangeTracker.Clear();
            throw;
        }
    }

    /// <summary>
    /// Locales a consultar: el pedido (si está entre los permitidos) o todos los permitidos.
    /// null = sin restricción (no se pidió local y no se pasó la lista de locales del usuario).
    /// </summary>
    private static int[]? Alcance(int idLocal, IReadOnlyCollection<int>? locales)
    {
        if (idLocal > 0)
            return locales is null || locales.Contains(idLocal) ? new[] { idLocal } : Array.Empty<int>();
        return locales?.ToArray();
    }

    private static IQueryable<Importacion> DeLocales(IQueryable<Importacion> query, int idLocal, IReadOnlyCollection<int>? locales)
    {
        var ids = Alcance(idLocal, locales);
        return ids is null ? query : query.Where(i => ids.Contains(i.IdLocal));
    }

    private IQueryable<ImportacionesReceta> LineasQuery(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int>? locales)
    {
        var q = _db.ImportacionesRecetas.AsNoTracking()
            .Where(r => r.IdImportacionNavigation.IdTipo == _db.ImportacionesTipos
                .Where(t => t.Nombre == TipoMaxiRest)
                .Select(t => t.Id)
                .FirstOrDefault());
        if (desde.HasValue) q = q.Where(r => r.IdImportacionNavigation.Fecha >= desde.Value.Date);
        if (hasta.HasValue) q = q.Where(r => r.IdImportacionNavigation.Fecha <= hasta.Value.Date);
        var ids = Alcance(idLocal, locales);
        if (ids is not null) q = q.Where(r => ids.Contains(r.IdImportacionNavigation.IdLocal));
        if (idUnidadNegocio > 0) q = q.Where(r => r.IdImportacionNavigation.IdUnidadNegocio == idUnidadNegocio);
        return q;
    }

    /// <summary>Líneas de venta real: excluye comensales, palitos y SKUs auxiliares.</summary>
    private IQueryable<ImportacionesReceta> SoloVenta(IQueryable<ImportacionesReceta> q)
    {
        var skus = SkusAuxiliares;
        return q.Where(r =>
            !skus.Contains((r.Codigo ?? "").Trim())
            && (r.Descripcion ?? "").ToLower() != "comensales"
            && (r.Descripcion ?? "").ToLower() != "palitos");
    }

    public async Task<RankingVentaResumenDto> ObtenerResumenAsync(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int>? locales = null)
    {
        var baseQ = LineasQuery(desde, hasta, idLocal, idUnidadNegocio, locales);
        var items = await baseQ.CountAsync();
        if (items == 0) return new RankingVentaResumenDto();

        var ventaQ = SoloVenta(baseQ);
        var totalVenta = await ventaQ.SumAsync(l => (decimal?)l.Subtotal) ?? 0;
        var totalCosto = await ventaQ.SumAsync(l => (decimal?)l.SubtotalCosto) ?? 0;
        var ganancia = await ventaQ.SumAsync(l => (decimal?)l.Ganancia) ?? 0;
        var dias = await baseQ.Select(l => l.IdImportacionNavigation.Fecha).Distinct().CountAsync();
        var localesConDatos = await baseQ.Select(l => l.IdImportacionNavigation.IdLocal).Distinct().CountAsync();
        var matched = await baseQ.CountAsync(l => l.Matched);
        var cubiertos = await baseQ
            .Where(l => (l.Descripcion ?? "").ToLower() == "comensales" || l.Codigo == "6050")
            .SumAsync(l => (decimal?)l.Cantidad) ?? 0;
        var palitos = await baseQ
            .Where(l => (l.Descripcion ?? "").ToLower() == "palitos" || l.Codigo == "10405")
            .SumAsync(l => (decimal?)l.Cantidad) ?? 0;

        return new RankingVentaResumenDto
        {
            TotalVenta = totalVenta,
            TotalCosto = totalCosto,
            TotalGanancia = ganancia,
            MargenPct = totalVenta == 0 ? 0 : Math.Round(100m * ganancia / totalVenta, 1),
            DiasCargados = dias,
            LocalesConDatos = localesConDatos,
            ItemsTotales = items,
            ItemsMatched = matched,
            PorcentajeMatch = Math.Round(100m * matched / items, 1),
            TicketPromedio = dias == 0 ? 0 : Math.Round(totalVenta / dias, 2),
            Cubiertos = cubiertos,
            PedidosAprox = palitos
        };
    }

    public async Task<List<RankingVentaSeriePunto>> ObtenerSerieDiariaAsync(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int>? locales = null)
    {
        var puntos = await SoloVenta(LineasQuery(desde, hasta, idLocal, idUnidadNegocio, locales))
            .GroupBy(l => new
            {
                Fecha = l.IdImportacionNavigation.Fecha,
                l.IdImportacionNavigation.IdLocal,
                Local = l.IdImportacionNavigation.IdLocalNavigation.Nombre
            })
            .Select(g => new RankingVentaSeriePunto
            {
                Fecha = g.Key.Fecha,
                IdLocal = g.Key.IdLocal,
                LocalNombre = g.Key.Local,
                TotalVenta = g.Sum(x => x.Subtotal),
                TotalCosto = g.Sum(x => x.SubtotalCosto),
                Cantidad = g.Sum(x => x.Cantidad)
            })
            .OrderBy(x => x.Fecha).ThenBy(x => x.LocalNombre)
            .ToListAsync();

        foreach (var p in puntos)
            p.Label = p.Fecha.ToString("dd/MM", CultureInfo.InvariantCulture);
        return puntos;
    }

    public async Task<List<RankingVentaSeriePunto>> ObtenerComparativaLocalesAsync(DateTime? desde, DateTime? hasta, int idUnidadNegocio, IReadOnlyCollection<int>? locales = null)
    {
        return await SoloVenta(LineasQuery(desde, hasta, 0, idUnidadNegocio, locales))
            .GroupBy(l => new
            {
                l.IdImportacionNavigation.IdLocal,
                Nombre = l.IdImportacionNavigation.IdLocalNavigation.Nombre ?? ""
            })
            .Select(g => new RankingVentaSeriePunto
            {
                IdLocal = g.Key.IdLocal,
                LocalNombre = g.Key.Nombre,
                Label = g.Key.Nombre,
                TotalVenta = g.Sum(x => x.Subtotal),
                TotalCosto = g.Sum(x => x.SubtotalCosto),
                Cantidad = g.Sum(x => x.Cantidad)
            })
            .OrderByDescending(x => x.TotalVenta)
            .ToListAsync();
    }

    public async Task<List<RankingVentaRubroPunto>> ObtenerPorRubroAsync(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int>? locales = null)
    {
        var raw = await SoloVenta(LineasQuery(desde, hasta, idLocal, idUnidadNegocio, locales))
            .GroupBy(l => l.Rubro)
            .Select(g => new RankingVentaRubroPunto
            {
                Rubro = g.Key ?? "",
                Cantidad = g.Sum(x => x.Cantidad),
                TotalVenta = g.Sum(x => x.Subtotal),
                TotalCosto = g.Sum(x => x.SubtotalCosto)
            })
            .ToListAsync();

        return raw
            .GroupBy(x => string.IsNullOrWhiteSpace(x.Rubro) ? "(Sin rubro)" : x.Rubro.Trim())
            .Select(g => new RankingVentaRubroPunto
            {
                Rubro = g.Key,
                Cantidad = g.Sum(x => x.Cantidad),
                TotalVenta = g.Sum(x => x.TotalVenta),
                TotalCosto = g.Sum(x => x.TotalCosto)
            })
            .OrderByDescending(x => x.TotalVenta)
            .ToList();
    }

    public async Task<List<RankingVentaTopProducto>> ObtenerTopProductosAsync(
        DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, int top = 25, IReadOnlyCollection<int>? locales = null)
    {
        if (top <= 0) top = 25;
        var raw = await SoloVenta(LineasQuery(desde, hasta, idLocal, idUnidadNegocio, locales))
            .GroupBy(l => new { l.Codigo, l.Descripcion, l.Rubro })
            .Select(g => new RankingVentaTopProducto
            {
                Codigo = g.Key.Codigo,
                Descripcion = g.Key.Descripcion,
                Rubro = g.Key.Rubro,
                Cantidad = g.Sum(x => x.Cantidad),
                TotalVenta = g.Sum(x => x.Subtotal),
                TotalCosto = g.Sum(x => x.SubtotalCosto)
            })
            .ToListAsync();

        return raw
            .GroupBy(x => new { Codigo = (x.Codigo ?? "").Trim(), x.Descripcion, x.Rubro })
            .Select(g => new RankingVentaTopProducto
            {
                Codigo = g.Key.Codigo,
                Descripcion = g.Key.Descripcion,
                Rubro = g.Key.Rubro,
                Cantidad = g.Sum(x => x.Cantidad),
                TotalVenta = g.Sum(x => x.TotalVenta),
                TotalCosto = g.Sum(x => x.TotalCosto)
            })
            .OrderByDescending(x => x.TotalVenta)
            .Take(top)
            .ToList();
    }

    public async Task<RankingVentaMatrizMensualDto> ObtenerMatrizMensualAsync(int anio, int mes, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int>? locales = null)
    {
        var desde = new DateTime(anio, mes, 1);
        var hasta = desde.AddMonths(1).AddDays(-1);
        var diasMes = Enumerable.Range(0, (hasta - desde).Days + 1).Select(i => desde.AddDays(i)).ToList();

        var rows = await SoloVenta(LineasQuery(desde, hasta, idLocal, idUnidadNegocio, locales))
            .GroupBy(l => new
            {
                Fecha = l.IdImportacionNavigation.Fecha,
                l.Codigo,
                l.Descripcion,
                l.Rubro
            })
            .Select(g => new
            {
                g.Key.Fecha,
                g.Key.Codigo,
                g.Key.Descripcion,
                g.Key.Rubro,
                Cantidad = g.Sum(x => x.Cantidad),
                Venta = g.Sum(x => x.Subtotal)
            })
            .ToListAsync();

        var productos = rows
            .GroupBy(r => new { Codigo = (r.Codigo ?? "").Trim(), Desc = r.Descripcion, Rubro = r.Rubro })
            .OrderByDescending(g => g.Sum(x => x.Cantidad))
            .Take(80)
            .ToList();

        var filas = new List<RankingVentaMatrizFila>(productos.Count);
        foreach (var g in productos)
        {
            var porFecha = g.GroupBy(x => x.Fecha.Date).ToDictionary(x => x.Key, x => x.Sum(v => v.Cantidad));
            var porDia = diasMes.Select(d => porFecha.TryGetValue(d, out var c) ? c : 0m).ToList();
            var diasConDato = porDia.Count(c => c > 0);
            var promedio = diasConDato == 0 ? 0 : Math.Round(porDia.Sum() / diasConDato, 2);
            var promSem = new decimal[7];
            for (var dow = 0; dow < 7; dow++)
            {
                var vals = diasMes
                    .Select((d, idx) => new { d, c = porDia[idx] })
                    .Where(x => ((int)x.d.DayOfWeek + 6) % 7 == dow && x.c > 0)
                    .Select(x => x.c)
                    .ToList();
                promSem[dow] = vals.Count == 0 ? 0 : Math.Round(vals.Average(), 2);
            }

            filas.Add(new RankingVentaMatrizFila
            {
                Codigo = g.Key.Codigo,
                Descripcion = g.Key.Desc,
                Rubro = g.Key.Rubro,
                CantidadesPorDia = porDia,
                Promedio = promedio,
                PromedioPorDiaSemana = promSem,
                TotalCantidad = porDia.Sum(),
                TotalVenta = g.Sum(x => x.Venta)
            });
        }

        return new RankingVentaMatrizMensualDto
        {
            Anio = anio,
            Mes = mes,
            Dias = diasMes,
            Filas = filas
        };
    }
}
