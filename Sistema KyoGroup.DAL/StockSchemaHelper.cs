namespace SistemaKyoGroup.DAL;

/// <summary>
/// Referencia del esquema de Stock. El DDL no se ejecuta en runtime:
/// aplicar <c>DataBaseScripts/Scripts/010_Stock.sql</c> en SSMS.
/// Huérfanos de ítems ya borrados: <c>011_Limpieza_Huerfanos.sql</c>.
/// </summary>
public static class StockSchemaHelper
{
    public const string ScriptRelativo = @"Sistema KyoGroup.DataBaseScripts\Scripts\010_Stock.sql";
}
