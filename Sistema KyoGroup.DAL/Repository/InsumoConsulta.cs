using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.DAL.Repository;

public static class InsumoConsulta
{
    public static IOrderedQueryable<Insumo> PorOrden(this IQueryable<Insumo> query)
        => query.OrderBy(i => i.Orden.HasValue ? 0 : 1)
            .ThenBy(i => i.Orden)
            .ThenBy(i => i.Descripcion);
}
