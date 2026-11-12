namespace SistemaKyoGroup.DAL;

/// <summary>
/// Referencia del esquema de presencia de usuarios. El DDL no se ejecuta en runtime:
/// aplicar <c>DataBaseScripts/Scripts/008_UsuariosConexiones.sql</c> en SSMS.
/// </summary>
public static class UsuariosPresenciaSchemaHelper
{
    public const string ScriptRelativo = @"Sistema KyoGroup.DataBaseScripts\Scripts\008_UsuariosConexiones.sql";
}
