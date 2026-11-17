using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.BLL.Common;
using SistemaKyoGroup.DAL.Contracts;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.DAL.Repository;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Stock;
using SistemaKyoGroup.Models.Ventas;

namespace SistemaKyoGroup.BLL.Service;

public interface IStockService
{
    Task<Dictionary<int, StockSaldoDto>> SaldosMapa(string tipoItem, IEnumerable<int> ids);
    Task<List<StockSaldoDto>> Inventario(string? tipoItem, string? alerta, string? texto, int? idLocal);
    Task<List<StockMovimientoDto>> Historial(string? tipoItem, int? idItem, string? origen, DateTime? desde, DateTime? hasta, int? idLocal, int take = 400);
    Task<List<StockSaldoDto>> Alertas();
    Task<StockResumenDto> Resumen();
    Task<StockAnalisisDto> Analisis(DateTime? desde, DateTime? hasta, int? idLocal, int anio = 0);
    Task<List<StockCatalogoItem>> Catalogo(string tipoItem);
    Task<ServiceResult> MovimientoManual(StockManualRequest req, int idUsuario);
    Task<ServiceResult> ActualizarMinimo(StockMinimoRequest req);
    Task<ServiceResult> Transferir(StockTransferenciaRequest req, int idUsuario);
    Task<ServiceResult> AnularMovimientoManual(int id);
}

public class StockService : IStockService, IStockInventarioSync
{
    private readonly IStockRepository _repo;
    private readonly SistemaKyoGroupContext _db;

    public StockService(IStockRepository repo, SistemaKyoGroupContext db)
    {
        _repo = repo;
        _db = db;
    }

    public static string AlertaDe(decimal stock, decimal minimo)
    {
        if (stock <= 0) return "sin";
        if (minimo > 0 && stock <= minimo) return "bajo";
        return "ok";
    }

    public async Task<Dictionary<int, StockSaldoDto>> SaldosMapa(string tipoItem, IEnumerable<int> ids)
    {
        var map = await _repo.SaldosPorItems(tipoItem, ids);
        return map.ToDictionary(kv => kv.Key, kv => new StockSaldoDto
        {
            IdItem = kv.Key,
            TipoItem = tipoItem,
            Stock = kv.Value.StockActual,
            Minimo = kv.Value.StockMinimo,
            Alerta = AlertaDe(kv.Value.StockActual, kv.Value.StockMinimo)
        });
    }

    public async Task<List<StockSaldoDto>> Inventario(string? tipoItem, string? alerta, string? texto, int? idLocal)
    {
        var tipos = TiposFiltro(tipoItem);
        var saldosQ = _repo.Saldos().Where(s => tipos.Contains(s.TipoItem));
        if (idLocal.HasValue)
        {
            var locFiltro = NormalizarLocal(idLocal);
            saldosQ = saldosQ.Where(s => s.IdLocal == locFiltro);
        }
        var saldos = await saldosQ.ToListAsync();
        var locales = await DicLocales();
        List<StockSaldoDto> list;
        if (idLocal.HasValue)
            list = await InventarioConCatalogoLocal(tipos, NormalizarLocal(idLocal), saldos, locales);
        else
            list = await MapearSaldos(saldos, locales, soloCatalogo: true);

        IEnumerable<StockSaldoDto> q = list;
        if (!string.IsNullOrWhiteSpace(alerta) && alerta != "todos")
            q = q.Where(x => x.Alerta == alerta);
        if (!string.IsNullOrWhiteSpace(texto))
        {
            var t = texto.Trim();
            q = q.Where(x =>
                (x.Nombre ?? "").Contains(t, StringComparison.OrdinalIgnoreCase) ||
                (x.Sku ?? "").Contains(t, StringComparison.OrdinalIgnoreCase) ||
                (x.Local ?? "").Contains(t, StringComparison.OrdinalIgnoreCase));
        }
        return q.OrderBy(x => x.Alerta == "sin" ? 0 : x.Alerta == "bajo" ? 1 : 2)
            .ThenBy(x => x.Nombre).ThenBy(x => x.Local).ToList();
    }

    public async Task<List<StockMovimientoDto>> Historial(string? tipoItem, int? idItem, string? origen, DateTime? desde, DateTime? hasta, int? idLocal, int take = 400)
    {
        var q = _repo.Movimientos().Where(m => !m.Anulado);
        if (!string.IsNullOrWhiteSpace(tipoItem) && tipoItem != "TODOS")
            q = q.Where(m => m.TipoItem == tipoItem);
        if (idItem is > 0) q = q.Where(m => m.IdItem == idItem);
        if (!string.IsNullOrWhiteSpace(origen) && origen != "TODOS")
            q = q.Where(m => m.Origen == origen);
        if (idLocal.HasValue)
        {
            var loc = NormalizarLocal(idLocal);
            q = loc == 0
                ? q.Where(m => m.IdLocal == null || m.IdLocal == 0)
                : q.Where(m => m.IdLocal == loc);
        }
        desde = NormalizarFechaFiltro(desde);
        hasta = NormalizarFechaFiltro(hasta);
        if (desde.HasValue) q = q.Where(m => m.Fecha >= desde.Value);
        if (hasta.HasValue) q = q.Where(m => m.Fecha < hasta.Value.AddDays(1));

        var rows = await q.OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id).Take(take).ToListAsync();
        var nombres = await NombresItems(rows.Select(r => (r.TipoItem, r.IdItem)).Distinct().ToList());
        var locales = await DicLocales();
        var unIds = rows.Select(m => m.IdUnidadNegocio).Where(id => id is > 0).Select(id => id!.Value).Distinct().ToList();
        var userIds = rows.Select(m => m.IdUsuarioRegistra).Where(id => id > 0).Distinct().ToList();
        var uns = new Dictionary<int, string>();
        if (unIds.Count > 0)
        {
            var unsRows = await _db.UnidadesNegocios.AsNoTracking()
                .Where(u => unIds.Contains(u.Id))
                .Select(u => new { u.Id, u.Nombre }).ToListAsync();
            uns = unsRows.GroupBy(u => u.Id).ToDictionary(g => g.Key, g => g.First().Nombre ?? "");
        }
        var users = new Dictionary<int, string>();
        if (userIds.Count > 0)
        {
            var userRows = await _db.Usuarios.AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.Usuario }).ToListAsync();
            users = userRows.GroupBy(u => u.Id).ToDictionary(g => g.Key, g => g.First().Usuario ?? "");
        }

        return rows.Where(m => nombres.ContainsKey((m.TipoItem, m.IdItem))).Select(m =>
        {
            nombres.TryGetValue((m.TipoItem, m.IdItem), out var nom);
            return new StockMovimientoDto
            {
                Id = m.Id,
                Fecha = m.Fecha,
                TipoItem = m.TipoItem,
                IdItem = m.IdItem,
                Nombre = nom?.Nombre ?? $"#{m.IdItem}",
                Sku = nom?.Sku,
                Cantidad = m.Cantidad,
                StockResultante = m.StockResultante,
                TipoMov = m.TipoMov,
                Origen = m.Origen,
                IdOrigen = m.IdOrigen,
                Concepto = m.Concepto,
                Local = NombreLocal(m.IdLocal ?? 0, locales),
                UnidadNegocio = m.IdUnidadNegocio is int un && uns.TryGetValue(un, out var unn) ? unn : null,
                Usuario = users.TryGetValue(m.IdUsuarioRegistra, out var usr) ? usr : null
            };
        }).ToList();
    }

    public async Task<List<StockSaldoDto>> Alertas()
    {
        var saldos = await _repo.Saldos()
            .Where(s => s.StockActual <= 0 || (s.StockMinimo > 0 && s.StockActual <= s.StockMinimo))
            .ToListAsync();
        var locales = await DicLocales();
        return (await MapearSaldos(saldos, locales, soloCatalogo: true))
            .Where(x => x.Alerta != "ok" && (x.Minimo > 0 || x.UltimoMovimiento != null))
            .OrderBy(x => x.Alerta == "sin" ? 0 : x.Alerta == "bajo" ? 1 : 2)
            .ThenBy(x => x.Nombre).ThenBy(x => x.Local)
            .ToList();
    }

    public async Task<StockResumenDto> Resumen()
    {
        var saldosRaw = await _repo.Saldos()
            .Select(x => new { x.TipoItem, x.IdItem, x.StockActual, x.StockMinimo })
            .ToListAsync();
        var cat = await NombresItems(saldosRaw.Select(s => (s.TipoItem, s.IdItem)).Distinct().ToList());
        var saldos = saldosRaw.Where(s => cat.ContainsKey((s.TipoItem, s.IdItem))).ToList();
        var iniMes = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        var movAgg = await _repo.Movimientos()
            .Where(m => !m.Anulado && m.Fecha >= iniMes && m.Origen != StockOrigen.Transferencia)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Ingresos = g.Where(m => m.Cantidad > 0).Sum(m => m.Cantidad),
                Egresos = g.Where(m => m.Cantidad < 0).Sum(m => m.Cantidad),
                Cant = g.Count()
            })
            .FirstOrDefaultAsync();
        return new StockResumenDto
        {
            ItemsConStock = saldos.Count(x => x.StockActual > 0),
            SinStock = saldos.Count(x => AlertaDe(x.StockActual, x.StockMinimo) == "sin"),
            BajoMinimo = saldos.Count(x => AlertaDe(x.StockActual, x.StockMinimo) == "bajo"),
            IngresosMes = movAgg?.Ingresos ?? 0,
            EgresosMes = Math.Abs(movAgg?.Egresos ?? 0),
            MovimientosMes = movAgg?.Cant ?? 0
        };
    }

    public async Task<StockAnalisisDto> Analisis(DateTime? desde, DateTime? hasta, int? idLocal, int anio = 0)
    {
        var hoy = DateTime.Today;
        desde = NormalizarFechaFiltro(desde);
        hasta = NormalizarFechaFiltro(hasta);
        DateTime d;
        DateTime h;
        if (desde == null && hasta == null)
        {
            var y = anio >= 2000 ? anio : hoy.Year;
            d = new DateTime(y, 1, 1);
            h = new DateTime(y, 12, 31);
        }
        else
        {
            h = (hasta ?? hoy).Date;
            d = (desde ?? new DateTime(h.Year, 1, 1)).Date;
            if (d > h) (d, h) = (h, d);
        }

        var hastaExcl = h.AddDays(1);
        var anioHeat = h.Year;
        var yearStart = new DateTime(anioHeat, 1, 1);
        var yearEndExcl = yearStart.AddYears(1);
        var loadStart = d < yearStart ? d : yearStart;
        var loadEnd = hastaExcl > yearEndExcl ? hastaExcl : yearEndExcl;

        var q = _repo.Movimientos()
            .Where(m => !m.Anulado && m.Origen != StockOrigen.Transferencia
                && m.Fecha >= loadStart && m.Fecha < loadEnd);
        if (idLocal.HasValue)
        {
            var loc = NormalizarLocal(idLocal);
            q = loc == 0
                ? q.Where(m => m.IdLocal == null || m.IdLocal == 0)
                : q.Where(m => m.IdLocal == loc);
        }

        var movs = (await q.Select(m => new { m.Fecha, m.Cantidad, m.TipoItem, m.IdItem }).ToListAsync())
            .Select(m => new MovLite(m.Fecha, m.Cantidad, m.TipoItem, m.IdItem)).ToList();
        var movsYear = movs.Where(m => m.Fecha >= yearStart && m.Fecha < yearEndExcl).ToList();
        var movsRango = movs.Where(m => m.Fecha >= d && m.Fecha < hastaExcl).ToList();

        static List<StockSeriePunto> SerieMensual(IEnumerable<MovLite> src, int year)
        {
            var cult = new System.Globalization.CultureInfo("es-AR");
            return Enumerable.Range(1, 12).Select(mes =>
            {
                var slice = src.Where(m => m.Fecha.Year == year && m.Fecha.Month == mes);
                return new StockSeriePunto
                {
                    Periodo = new DateTime(year, mes, 1).ToString("MMM", cult),
                    Ingresos = slice.Where(m => m.Cantidad > 0).Sum(m => m.Cantidad),
                    Egresos = slice.Where(m => m.Cantidad < 0).Sum(m => Math.Abs(m.Cantidad))
                };
            }).ToList();
        }

        async Task<List<StockTopItem>> Top(IEnumerable<MovLite> src, bool ingresos)
        {
            var grp = src.Where(m => ingresos ? m.Cantidad > 0 : m.Cantidad < 0)
                .GroupBy(m => (m.TipoItem, m.IdItem))
                .Select(g => (Tipo: g.Key.TipoItem, g.Key.IdItem, Cant: g.Sum(x => Math.Abs(x.Cantidad))))
                .OrderByDescending(x => x.Cant)
                .Take(8)
                .ToList();
            var noms = await NombresItems(grp.Select(x => (x.Tipo, x.IdItem)).ToList());
            return grp.Where(x => noms.ContainsKey((x.Tipo, x.IdItem))).Select(x =>
            {
                noms.TryGetValue((x.Tipo, x.IdItem), out var n);
                return new StockTopItem
                {
                    TipoItem = x.Tipo,
                    IdItem = x.IdItem,
                    Nombre = n?.Nombre ?? $"#{x.IdItem}",
                    Cantidad = x.Cant
                };
            }).ToList();
        }

        return new StockAnalisisDto
        {
            Anio = anioHeat,
            Mensual = SerieMensual(movsYear, anioHeat),
            MensualRango = SerieMensual(movsRango, anioHeat),
            TopIngresos = await Top(movsRango, true),
            TopEgresos = await Top(movsRango, false),
            MixTipo = movsRango.GroupBy(m => m.TipoItem).Select(g => new StockTopItem
            {
                TipoItem = g.Key,
                Nombre = EtiquetaTipo(g.Key),
                Cantidad = g.Sum(x => Math.Abs(x.Cantidad))
            }).OrderByDescending(x => x.Cantidad).ToList()
        };
    }

    public async Task<List<StockCatalogoItem>> Catalogo(string tipoItem)
    {
        tipoItem = (tipoItem ?? StockTipoItem.Insumo).ToUpperInvariant();
        if (tipoItem == StockTipoItem.Receta)
            return await QueryCatalogoRecetas().OrderBy(x => x.Nombre).ToListAsync();
        if (tipoItem == StockTipoItem.SubReceta)
            return await QueryCatalogoSubRecetas().OrderBy(x => x.Nombre).ToListAsync();
        return await QueryCatalogoInsumos().OrderBy(x => x.Nombre).ToListAsync();
    }

    public async Task<ServiceResult> MovimientoManual(StockManualRequest req, int idUsuario)
    {
        var tipo = (req.TipoItem ?? "").ToUpperInvariant();
        if (tipo is not (StockTipoItem.Insumo or StockTipoItem.Receta or StockTipoItem.SubReceta))
            return ServiceResult.Error("Tipo de ítem inválido.", "validacion");
        if (req.IdItem <= 0) return ServiceResult.Error("Elegí el ítem.", "validacion");
        var loc = NormalizarLocal(req.IdLocal);
        var cant = Math.Abs(req.Cantidad);
        if (cant <= 0) return ServiceResult.Error("La cantidad debe ser mayor a cero.", "validacion");
        var sentido = (req.Sentido ?? "IN").ToUpperInvariant();
        var delta = sentido is "OUT" or "EGRESO" ? -cant : cant;
        if (sentido is "AJUSTE")
        {
            var saldo = await _repo.ObtenerOCrearSaldo(tipo, req.IdItem, loc);
            delta = cant - saldo.StockActual;
            if (delta == 0 && req.StockMinimo == null)
                return ServiceResult.Error("El stock ya está en ese valor.", "validacion");
        }

        if (req.StockMinimo is decimal min)
        {
            var s = await _repo.ObtenerOCrearSaldo(tipo, req.IdItem, loc);
            s.StockMinimo = Math.Max(0, min);
        }

        if (delta != 0)
        {
            await Registrar(tipo, req.IdItem, delta, req.Fecha ?? DateTime.Now,
                StockOrigen.Manual, StockOrigen.Manual, null,
                loc, req.IdUnidadNegocio,
                string.IsNullOrWhiteSpace(req.Concepto) ? "Ajuste manual de stock" : req.Concepto.Trim(),
                idUsuario);
        }
        else await _repo.SaveChanges();

        return new ServiceResult { Ok = true, Tipo = "success", Mensaje = "Stock actualizado." };
    }

    public async Task<ServiceResult> ActualizarMinimo(StockMinimoRequest req)
    {
        if (req.IdItem <= 0) return ServiceResult.Error("Ítem inválido.", "validacion");
        var tipo = (req.TipoItem ?? StockTipoItem.Insumo).ToUpperInvariant();
        var s = await _repo.ObtenerOCrearSaldo(tipo, req.IdItem, NormalizarLocal(req.IdLocal));
        s.StockMinimo = Math.Max(0, req.StockMinimo);
        s.FechaActualiza = DateTime.Now;
        await _repo.SaveChanges();
        return new ServiceResult { Ok = true, Tipo = "success", Mensaje = "Mínimo actualizado." };
    }

    public async Task<ServiceResult> Transferir(StockTransferenciaRequest req, int idUsuario)
    {
        var tipo = (req.TipoItem ?? "").ToUpperInvariant();
        if (tipo is not (StockTipoItem.Insumo or StockTipoItem.Receta or StockTipoItem.SubReceta))
            return ServiceResult.Error("Tipo de ítem inválido.", "validacion");
        if (req.IdItem <= 0) return ServiceResult.Error("Elegí el ítem.", "validacion");
        var cant = Math.Abs(req.Cantidad);
        if (cant <= 0) return ServiceResult.Error("La cantidad debe ser mayor a cero.", "validacion");
        var ori = NormalizarLocal(req.IdLocalOrigen);
        var dest = NormalizarLocal(req.IdLocalDestino);
        if (ori == dest) return ServiceResult.Error("El local de origen y el de destino tienen que ser distintos.", "validacion");

        var saldoOri = await _repo.ObtenerOCrearSaldo(tipo, req.IdItem, ori);
        if (saldoOri.StockActual < cant)
            return ServiceResult.Error($"No hay stock suficiente en origen ({saldoOri.StockActual:0.##}).", "validacion");

        var locales = await DicLocales();
        var nomOri = NombreLocal(ori, locales);
        var nomDest = NombreLocal(dest, locales);
        var extra = string.IsNullOrWhiteSpace(req.Concepto) ? "" : " · " + req.Concepto.Trim();
        var fecha = req.Fecha ?? DateTime.Now;

        var idOut = await Registrar(tipo, req.IdItem, -cant, fecha,
            StockOrigen.Transferencia, StockOrigen.Transferencia, null,
            ori, null, $"Transferencia a {nomDest}{extra}", idUsuario);

        var movOut = await _db.StockMovimientos.FindAsync(idOut);
        if (movOut != null)
        {
            movOut.IdOrigen = idOut;
            await _repo.SaveChanges();
        }

        await Registrar(tipo, req.IdItem, cant, fecha,
            StockOrigen.Transferencia, StockOrigen.Transferencia, idOut,
            dest, null, $"Transferencia desde {nomOri}{extra}", idUsuario);

        return new ServiceResult { Ok = true, Tipo = "success", Mensaje = $"Se transfirieron {cant:0.##} de {nomOri} a {nomDest}." };
    }

    public async Task<ServiceResult> AnularMovimientoManual(int id)
    {
        if (id <= 0) return ServiceResult.Error("Movimiento inválido.", "validacion");
        var mov = await _db.StockMovimientos.FirstOrDefaultAsync(m => m.Id == id);
        if (mov == null) return ServiceResult.Error("No se encontró el movimiento.", "validacion");
        if (mov.Anulado)
            return ServiceResult.Error("Ese movimiento ya está anulado.", "validacion");
        var origen = (mov.Origen ?? mov.TipoMov ?? "").Trim().ToUpperInvariant();
        if (origen != StockOrigen.Manual)
            return ServiceResult.Error("Sólo se pueden eliminar ajustes manuales.", "validacion");

        var saldo = await _repo.ObtenerOCrearSaldo(mov.TipoItem, mov.IdItem, NormalizarLocal(mov.IdLocal));
        saldo.StockActual -= mov.Cantidad;
        saldo.FechaActualiza = DateTime.Now;
        mov.Anulado = true;
        await _repo.SaveChanges();
        return ServiceResult.Success("Movimiento eliminado. El stock se revirtió.");
    }

    public async Task AplicarCompraAsync(Compra compra, int idUsuario)
    {
        if (compra?.Id <= 0) return;
        await RevertirCompraAsync(compra.Id, idUsuario);
        var lineas = compra.ComprasInsumos ?? await _db.ComprasInsumos.Where(x => x.IdCompra == compra.Id).ToListAsync();
        foreach (var l in lineas.Where(x => x.IdInsumo > 0 && x.Cantidad != 0))
        {
            await Registrar(StockTipoItem.Insumo, l.IdInsumo, l.Cantidad, compra.Fecha,
                StockOrigen.Compra, StockOrigen.Compra, compra.Id,
                compra.IdLocal, compra.IdUnidadNegocio,
                $"Compra #{compra.Id}", idUsuario);
        }
    }

    public async Task RevertirCompraAsync(int idCompra, int idUsuario)
        => await RevertirOrigen(StockOrigen.Compra, idCompra, idUsuario);

    public async Task AplicarVentaImportacionAsync(
        int idImportacion,
        IEnumerable<ImportacionesReceta> lineas,
        int idLocal,
        int idUnidadNegocio,
        DateTime fecha,
        int idUsuario)
    {
        if (idImportacion <= 0) return;
        await RevertirVentaImportacionAsync(idImportacion, idUsuario);

        var items = new List<(string Tipo, int Id, decimal Cantidad, string Concepto)>();
        foreach (var l in lineas ?? Array.Empty<ImportacionesReceta>())
        {
            if (l.Cantidad == 0) continue;
            var cant = -Math.Abs(decimal.Round(l.Cantidad, 4, MidpointRounding.AwayFromZero));
            if (cant == 0) continue;
            var concepto = $"Venta #{idImportacion} · {l.Descripcion}";
            if (concepto.Length > 250) concepto = concepto[..250];
            if (l.IdReceta is int idR && idR > 0)
                items.Add((StockTipoItem.Receta, idR, cant, concepto));
            else if (l.IdInsumo is int idI && idI > 0)
                items.Add((StockTipoItem.Insumo, idI, cant, concepto));
        }
        if (items.Count == 0) return;

        var loc = NormalizarLocal(idLocal);
        var ahora = DateTime.Now;
        var user = idUsuario > 0 ? idUsuario : 1;
        var un = idUnidadNegocio > 0 ? (int?)idUnidadNegocio : null;
        var recetaIds = items.Where(i => i.Tipo == StockTipoItem.Receta).Select(i => i.Id).Distinct().ToList();
        var insumoIds = items.Where(i => i.Tipo == StockTipoItem.Insumo).Select(i => i.Id).Distinct().ToList();

        var saldosQuery = _db.StockSaldos.Where(s => s.IdLocal == loc);
        if (recetaIds.Count > 0 && insumoIds.Count > 0)
            saldosQuery = saldosQuery.Where(s =>
                (s.TipoItem == StockTipoItem.Receta && recetaIds.Contains(s.IdItem))
                || (s.TipoItem == StockTipoItem.Insumo && insumoIds.Contains(s.IdItem)));
        else if (recetaIds.Count > 0)
            saldosQuery = saldosQuery.Where(s => s.TipoItem == StockTipoItem.Receta && recetaIds.Contains(s.IdItem));
        else
            saldosQuery = saldosQuery.Where(s => s.TipoItem == StockTipoItem.Insumo && insumoIds.Contains(s.IdItem));

        var map = new Dictionary<(string Tipo, int Id), StockSaldo>();
        foreach (var s in await saldosQuery.ToListAsync())
            map[(s.TipoItem, s.IdItem)] = s;

        var movimientos = new List<StockMovimiento>(items.Count);
        foreach (var it in items)
        {
            if (!map.TryGetValue((it.Tipo, it.Id), out var saldo))
            {
                saldo = new StockSaldo
                {
                    TipoItem = it.Tipo,
                    IdItem = it.Id,
                    IdLocal = loc,
                    StockActual = 0,
                    StockMinimo = 0,
                    FechaActualiza = ahora
                };
                _db.StockSaldos.Add(saldo);
                map[(it.Tipo, it.Id)] = saldo;
            }

            saldo.StockActual = decimal.Round(saldo.StockActual + it.Cantidad, 4, MidpointRounding.AwayFromZero);
            saldo.FechaActualiza = ahora;
            movimientos.Add(new StockMovimiento
            {
                TipoItem = it.Tipo,
                IdItem = it.Id,
                Fecha = fecha,
                Cantidad = it.Cantidad,
                StockResultante = saldo.StockActual,
                TipoMov = StockOrigen.Venta,
                Origen = StockOrigen.Venta,
                IdOrigen = idImportacion,
                IdLocal = loc,
                IdUnidadNegocio = un,
                Concepto = it.Concepto,
                Anulado = false,
                IdUsuarioRegistra = user,
                FechaRegistra = ahora
            });
        }

        _db.StockMovimientos.AddRange(movimientos);
        await _db.SaveChangesAsync();
    }

    public Task RevertirVentaImportacionAsync(int idImportacion, int idUsuario)
        => RevertirOrigen(StockOrigen.Venta, idImportacion, idUsuario);

    private async Task RevertirOrigen(string origen, int idOrigen, int idUsuario)
    {
        var prev = await _repo.MovimientosDeOrigen(origen, idOrigen);
        foreach (var m in prev)
        {
            var saldo = await _repo.ObtenerOCrearSaldo(m.TipoItem, m.IdItem, NormalizarLocal(m.IdLocal));
            saldo.StockActual -= m.Cantidad;
            saldo.FechaActualiza = DateTime.Now;
            m.Anulado = true;
        }
        if (prev.Count > 0) await _repo.SaveChanges();
    }

    private async Task<int> Registrar(
        string tipoItem, int idItem, decimal cantidad, DateTime fecha,
        string tipoMov, string? origen, int? idOrigen,
        int? idLocal, int? idUn, string concepto, int idUsuario)
    {
        if (cantidad == 0) return 0;
        var loc = NormalizarLocal(idLocal);
        var saldo = await _repo.ObtenerOCrearSaldo(tipoItem, idItem, loc);
        saldo.StockActual += cantidad;
        saldo.FechaActualiza = DateTime.Now;
        var mov = new StockMovimiento
        {
            TipoItem = tipoItem,
            IdItem = idItem,
            Fecha = fecha,
            Cantidad = cantidad,
            StockResultante = saldo.StockActual,
            TipoMov = tipoMov,
            Origen = origen,
            IdOrigen = idOrigen,
            IdLocal = loc,
            IdUnidadNegocio = idUn is > 0 ? idUn : null,
            Concepto = concepto.Length > 250 ? concepto[..250] : concepto,
            Anulado = false,
            IdUsuarioRegistra = idUsuario > 0 ? idUsuario : 1,
            FechaRegistra = DateTime.Now
        };
        await _repo.AgregarMovimiento(mov);
        await _repo.SaveChanges();
        return mov.Id;
    }

    private readonly record struct MovLite(DateTime Fecha, decimal Cantidad, string TipoItem, int IdItem);

    private static int NormalizarLocal(int? id) => id is > 0 ? id.Value : 0;

    /// <summary>
    /// SQL <c>datetime</c> no acepta &lt; 1753. El binder (cultura es-AR) o un
    /// DateTime no nullable pueden mandar <see cref="DateTime.MinValue"/>.
    /// </summary>
    public static DateTime? ParseFechaFiltro(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var t = raw.Trim();
        var formatos = new[]
        {
            "yyyy-MM-dd",
            "yyyy-MM-ddTHH:mm:ss",
            "yyyy-MM-ddTHH:mm:ss.FFF",
            "yyyy-MM-ddTHH:mm:ss.FFFFFF",
            "dd/MM/yyyy",
            "d/M/yyyy"
        };
        var esAr = CultureInfo.GetCultureInfo("es-AR");
        if (DateTime.TryParseExact(t, formatos, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeLocal, out var exact)
            || DateTime.TryParseExact(t, formatos, esAr, DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeLocal, out exact))
            return NormalizarFechaFiltro(exact);
        if (DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var parsed)
            || DateTime.TryParse(t, esAr, DateTimeStyles.AllowWhiteSpaces, out parsed))
            return NormalizarFechaFiltro(parsed);
        return null;
    }

    private static DateTime? NormalizarFechaFiltro(DateTime? v)
    {
        if (v is not { } d) return null;
        if (d.Year < 1900 || d < new DateTime(1753, 1, 1)) return null;
        return d.Date;
    }

    private async Task<Dictionary<int, string>> DicLocales()
    {
        var rows = await _db.Locales.AsNoTracking().Select(l => new { l.Id, l.Nombre }).ToListAsync();
        return rows.GroupBy(l => l.Id).ToDictionary(g => g.Key, g => g.First().Nombre ?? "");
    }

    private static string NombreLocal(int idLocal, Dictionary<int, string> locales)
        => idLocal > 0 && locales.TryGetValue(idLocal, out var n) && !string.IsNullOrWhiteSpace(n)
            ? n
            : "Depósito general";

    private async Task<List<StockSaldoDto>> InventarioConCatalogoLocal(
        string[] tipos, int loc, List<StockSaldo> saldos, Dictionary<int, string> locales)
    {
        var saldoMap = saldos
            .GroupBy(s => (s.TipoItem, s.IdItem))
            .ToDictionary(g => g.Key, g => g.First());
        var list = new List<StockSaldoDto>();
        foreach (var tipo in tipos)
        {
            foreach (var c in await Catalogo(tipo))
            {
                saldoMap.TryGetValue((tipo, c.Id), out var s);
                list.Add(ADto(c, tipo, loc, s, locales));
            }
        }
        return list;
    }

    private async Task<List<StockSaldoDto>> MapearSaldos(List<StockSaldo> saldos, Dictionary<int, string> locales, bool soloCatalogo = false)
    {
        var nombres = await NombresItems(saldos.Select(s => (s.TipoItem, s.IdItem)).Distinct().ToList());
        var list = new List<StockSaldoDto>(saldos.Count);
        foreach (var s in saldos)
        {
            nombres.TryGetValue((s.TipoItem, s.IdItem), out var c);
            if (soloCatalogo && c == null)
                continue;
            list.Add(ADto(c, s.TipoItem, s.IdLocal, s, locales));
        }
        return list;
    }

    private static StockSaldoDto ADto(StockCatalogoItem? c, string tipo, int idLocal, StockSaldo? s, Dictionary<int, string> locales)
    {
        var stock = s?.StockActual ?? 0;
        var min = s?.StockMinimo ?? 0;
        return new StockSaldoDto
        {
            IdItem = c?.Id ?? s?.IdItem ?? 0,
            TipoItem = tipo,
            Nombre = c?.Nombre ?? $"#{(s?.IdItem ?? 0)}",
            Sku = c?.Sku,
            Unidad = c?.Unidad,
            Categoria = c?.Categoria,
            IdLocal = idLocal,
            Local = NombreLocal(idLocal, locales),
            Stock = stock,
            Minimo = min,
            Alerta = AlertaDe(stock, min),
            UltimoMovimiento = s?.FechaActualiza
        };
    }

    private static string[] TiposFiltro(string? tipo)
    {
        var t = (tipo ?? "").ToUpperInvariant();
        if (t is StockTipoItem.Insumo or StockTipoItem.Receta or StockTipoItem.SubReceta)
            return new[] { t };
        return new[] { StockTipoItem.Insumo, StockTipoItem.Receta, StockTipoItem.SubReceta };
    }

    private static string EtiquetaTipo(string t) => t switch
    {
        StockTipoItem.Receta => "Recetas",
        StockTipoItem.SubReceta => "Subrecetas",
        _ => "Insumos"
    };

    private IQueryable<StockCatalogoItem> QueryCatalogoInsumos()
        => from x in _db.Insumos.AsNoTracking()
           join u in _db.UnidadesMedida on x.IdUnidadMedida equals u.Id into uj
           from u in uj.DefaultIfEmpty()
           join c in _db.InsumosCategorias on x.IdCategoria equals c.Id into cj
           from c in cj.DefaultIfEmpty()
           select new StockCatalogoItem
           {
               Id = x.Id,
               Nombre = x.Descripcion,
               Sku = x.Sku,
               Unidad = u.Nombre,
               Categoria = c.Nombre
           };

    private IQueryable<StockCatalogoItem> QueryCatalogoRecetas()
        => from x in _db.Recetas.AsNoTracking()
           join u in _db.UnidadesMedida on x.IdUnidadMedida equals u.Id into uj
           from u in uj.DefaultIfEmpty()
           join c in _db.RecetasCategorias on x.IdCategoria equals c.Id into cj
           from c in cj.DefaultIfEmpty()
           select new StockCatalogoItem
           {
               Id = x.Id,
               Nombre = x.Descripcion,
               Sku = x.Sku,
               Unidad = u.Nombre,
               Categoria = c.Nombre
           };

    private IQueryable<StockCatalogoItem> QueryCatalogoSubRecetas()
        => from x in _db.SubRecetas.AsNoTracking()
           join u in _db.UnidadesMedida on x.IdUnidadMedida equals u.Id into uj
           from u in uj.DefaultIfEmpty()
           join c in _db.SubRecetasCategorias on x.IdCategoria equals c.Id into cj
           from c in cj.DefaultIfEmpty()
           select new StockCatalogoItem
           {
               Id = x.Id,
               Nombre = x.Descripcion,
               Sku = x.Sku,
               Unidad = u.Nombre,
               Categoria = c.Nombre
           };

    private async Task<Dictionary<(string Tipo, int Id), StockCatalogoItem>> NombresItems(List<(string Tipo, int Id)> keys)
    {
        var result = new Dictionary<(string, int), StockCatalogoItem>();
        var ins = keys.Where(k => k.Tipo == StockTipoItem.Insumo).Select(k => k.Id).Distinct().ToList();
        var rec = keys.Where(k => k.Tipo == StockTipoItem.Receta).Select(k => k.Id).Distinct().ToList();
        var sub = keys.Where(k => k.Tipo == StockTipoItem.SubReceta).Select(k => k.Id).Distinct().ToList();
        if (ins.Count > 0)
        {
            foreach (var x in await QueryCatalogoInsumos().Where(x => ins.Contains(x.Id)).ToListAsync())
                result[(StockTipoItem.Insumo, x.Id)] = x;
        }
        if (rec.Count > 0)
        {
            foreach (var x in await QueryCatalogoRecetas().Where(x => rec.Contains(x.Id)).ToListAsync())
                result[(StockTipoItem.Receta, x.Id)] = x;
        }
        if (sub.Count > 0)
        {
            foreach (var x in await QueryCatalogoSubRecetas().Where(x => sub.Contains(x.Id)).ToListAsync())
                result[(StockTipoItem.SubReceta, x.Id)] = x;
        }
        return result;
    }
}
