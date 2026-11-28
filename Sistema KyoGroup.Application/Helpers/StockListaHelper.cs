using SistemaKyoGroup.Models.Stock;

namespace SistemaKyoGroup.Application.Helpers;

public static class StockListaHelper
{
    public static void Aplicar<T>(IList<T> items, Dictionary<int, StockSaldoDto> map, Func<T, int> id, Action<T, StockSaldoDto> set)
    {
        foreach (var item in items)
        {
            if (map.TryGetValue(id(item), out var s))
                set(item, s);
            else
                set(item, new StockSaldoDto { IdItem = id(item), Stock = 0, Minimo = 0, Alerta = "sin" });
        }
    }
}
