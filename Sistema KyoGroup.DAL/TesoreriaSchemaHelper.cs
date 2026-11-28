namespace SistemaKyoGroup.DAL;

/// <summary>
/// Referencia del esquema de Tesorería (cuentas, caja, gastos). El DDL no se ejecuta
/// en runtime: aplicar <c>DataBaseScripts/Scripts/009_Tesoreria_Cajas_Gastos.sql</c> en SSMS.
/// </summary>
public static class TesoreriaSchemaHelper
{
    public const string ScriptRelativo = @"Sistema KyoGroup.DataBaseScripts\Scripts\009_Tesoreria_Cajas_Gastos.sql";
}
