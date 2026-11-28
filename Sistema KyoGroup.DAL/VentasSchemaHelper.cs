namespace SistemaKyoGroup.DAL;

/// <summary>
/// Referencia del esquema de Ventas / Importaciones. El DDL no se ejecuta en runtime:
/// aplicar <c>DataBaseScripts/Scripts/004_Ventas_Importaciones.sql</c> y
/// <c>005_Rubros.sql</c> en SSMS.
/// </summary>
public static class VentasSchemaHelper
{
    public const string ScriptRelativo = @"Sistema KyoGroup.DataBaseScripts\Scripts\004_Ventas_Importaciones.sql";
}
