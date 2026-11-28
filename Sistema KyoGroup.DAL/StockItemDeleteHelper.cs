using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL.DataContext;

namespace SistemaKyoGroup.DAL;

/// <summary>
/// Baja de saldos y movimientos de Stock de un ítem de catálogo.
/// Debe llamarse en la misma transacción que el DELETE del padre.
/// </summary>
public static class StockItemDeleteHelper
{
    public static async Task QuitarItemAsync(SistemaKyoGroupContext db, string tipoItem, int idItem)
    {
        if (db == null || string.IsNullOrWhiteSpace(tipoItem) || idItem <= 0)
            return;

        var tipo = tipoItem.Trim().ToUpperInvariant();
        var movs = await db.StockMovimientos
            .Where(m => m.TipoItem == tipo && m.IdItem == idItem)
            .ToListAsync();
        if (movs.Count > 0)
            db.StockMovimientos.RemoveRange(movs);

        var saldos = await db.StockSaldos
            .Where(s => s.TipoItem == tipo && s.IdItem == idItem)
            .ToListAsync();
        if (saldos.Count > 0)
            db.StockSaldos.RemoveRange(saldos);
    }
}
