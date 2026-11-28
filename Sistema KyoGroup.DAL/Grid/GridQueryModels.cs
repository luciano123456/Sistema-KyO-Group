namespace SistemaKyoGroup.DAL.Grid;

public class GridQuery
{
    public int Skip { get; set; }
    public int Take { get; set; } = 10;
    public string? Search { get; set; }
    public int OrderColumn { get; set; }
    public bool OrderDesc { get; set; }
    public Dictionary<int, string> ColumnSearches { get; set; } = new();
}

public class GridResult<T>
{
    public int Total { get; set; }
    public int Filtered { get; set; }
    public List<T> Items { get; set; } = new();
}

/// <summary>Resultado de grilla que además trae un resumen de todo el conjunto (sin filtros de columna).</summary>
public class GridResultConResumen<T, TResumen> : GridResult<T>
{
    public TResumen Resumen { get; set; } = default!;
}

public static class GridQueryExtensions
{
    /// <summary>Take menor o igual a 0 no aplica límite: es la opción "Todos".</summary>
    public static IQueryable<T> Paginar<T>(this IQueryable<T> query, int skip, int take)
    {
        if (skip > 0)
            query = query.Skip(skip);
        if (take > 0)
            query = query.Take(take);
        return query;
    }
}
