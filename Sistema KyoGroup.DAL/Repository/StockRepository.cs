using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Stock;

namespace SistemaKyoGroup.DAL.Repository;

public interface IStockRepository
{
    Task<StockSaldo> ObtenerOCrearSaldo(string tipoItem, int idItem, int idLocal);
    Task<Dictionary<int, StockSaldo>> SaldosPorItems(string tipoItem, IEnumerable<int> ids);
    Task<List<StockMovimiento>> MovimientosDeOrigen(string origen, int idOrigen);
    Task AgregarMovimiento(StockMovimiento mov);
    Task SaveChanges();
    IQueryable<StockSaldo> Saldos();
    IQueryable<StockMovimiento> Movimientos();
}

public class StockRepository : IStockRepository
{
    private readonly SistemaKyoGroupContext _db;

    public StockRepository(SistemaKyoGroupContext db) => _db = db;

    public IQueryable<StockSaldo> Saldos() => _db.StockSaldos.AsNoTracking();
    public IQueryable<StockMovimiento> Movimientos() => _db.StockMovimientos.AsNoTracking();

    public async Task<StockSaldo> ObtenerOCrearSaldo(string tipoItem, int idItem, int idLocal)
    {
        var s = await _db.StockSaldos.FirstOrDefaultAsync(x =>
            x.TipoItem == tipoItem && x.IdItem == idItem && x.IdLocal == idLocal);
        if (s != null) return s;
        s = new StockSaldo
        {
            TipoItem = tipoItem,
            IdItem = idItem,
            IdLocal = idLocal,
            StockActual = 0,
            StockMinimo = 0,
            FechaActualiza = DateTime.Now
        };
        _db.StockSaldos.Add(s);
        await _db.SaveChangesAsync();
        return s;
    }

    public async Task<Dictionary<int, StockSaldo>> SaldosPorItems(string tipoItem, IEnumerable<int> ids)
    {
        var list = ids.Distinct().ToList();
        if (list.Count == 0) return new Dictionary<int, StockSaldo>();
        var rows = await _db.StockSaldos.AsNoTracking()
            .Where(x => x.TipoItem == tipoItem && list.Contains(x.IdItem))
            .ToListAsync();
        return rows
            .GroupBy(x => x.IdItem)
            .ToDictionary(g => g.Key, g => new StockSaldo
            {
                IdItem = g.Key,
                TipoItem = tipoItem,
                StockActual = g.Sum(x => x.StockActual),
                StockMinimo = g.Max(x => x.StockMinimo),
                FechaActualiza = g.Max(x => x.FechaActualiza)
            });
    }

    public Task<List<StockMovimiento>> MovimientosDeOrigen(string origen, int idOrigen)
        => _db.StockMovimientos.Where(m => m.Origen == origen && m.IdOrigen == idOrigen && !m.Anulado).ToListAsync();

    public Task AgregarMovimiento(StockMovimiento mov)
    {
        _db.StockMovimientos.Add(mov);
        return Task.CompletedTask;
    }

    public Task SaveChanges() => _db.SaveChangesAsync();
}
