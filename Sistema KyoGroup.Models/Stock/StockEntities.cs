namespace SistemaKyoGroup.Models;

public static class StockTipoItem
{
    public const string Insumo = "INSUMO";
    public const string Receta = "RECETA";
    public const string SubReceta = "SUBRECETA";
}

public static class StockOrigen
{
    public const string Manual = "MANUAL";
    public const string Compra = "COMPRA";
    public const string Venta = "VENTA";
    public const string Transferencia = "TRANSFERENCIA";
    public const string Reversion = "REVERSION";
}

public class StockSaldo
{
    public int Id { get; set; }
    public string TipoItem { get; set; } = StockTipoItem.Insumo;
    public int IdItem { get; set; }
    /// <summary>0 = depósito general / sin local.</summary>
    public int IdLocal { get; set; }
    public decimal StockActual { get; set; }
    public decimal StockMinimo { get; set; }
    public DateTime FechaActualiza { get; set; }
}

public class StockMovimiento
{
    public int Id { get; set; }
    public string TipoItem { get; set; } = StockTipoItem.Insumo;
    public int IdItem { get; set; }
    public DateTime Fecha { get; set; }
    public decimal Cantidad { get; set; }
    public decimal StockResultante { get; set; }
    public string TipoMov { get; set; } = StockOrigen.Manual;
    public string? Origen { get; set; }
    public int? IdOrigen { get; set; }
    public int? IdLocal { get; set; }
    public int? IdUnidadNegocio { get; set; }
    public string Concepto { get; set; } = "";
    public bool Anulado { get; set; }
    public int IdUsuarioRegistra { get; set; }
    public DateTime FechaRegistra { get; set; }
}
