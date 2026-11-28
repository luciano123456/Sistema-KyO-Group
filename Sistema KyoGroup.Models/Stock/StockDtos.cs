namespace SistemaKyoGroup.Models.Stock;

public class StockSaldoDto
{
    public int IdItem { get; set; }
    public string TipoItem { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string? Sku { get; set; }
    public string? Unidad { get; set; }
    public string? Categoria { get; set; }
    public int IdLocal { get; set; }
    public string? Local { get; set; }
    public decimal Stock { get; set; }
    public decimal Minimo { get; set; }
    public string Alerta { get; set; } = "ok";
    public DateTime? UltimoMovimiento { get; set; }
}

public class StockMovimientoDto
{
    public int Id { get; set; }
    public DateTime Fecha { get; set; }
    public string TipoItem { get; set; } = "";
    public int IdItem { get; set; }
    public string Nombre { get; set; } = "";
    public string? Sku { get; set; }
    public decimal Cantidad { get; set; }
    public decimal StockResultante { get; set; }
    public string TipoMov { get; set; } = "";
    public string? Origen { get; set; }
    public int? IdOrigen { get; set; }
    public string Concepto { get; set; } = "";
    public string? Local { get; set; }
    public string? UnidadNegocio { get; set; }
    public string? Usuario { get; set; }
}

public class StockManualRequest
{
    public string TipoItem { get; set; } = "INSUMO";
    public int IdItem { get; set; }
    public decimal Cantidad { get; set; }
    public string Sentido { get; set; } = "IN";
    public decimal? StockMinimo { get; set; }
    public string? Concepto { get; set; }
    public DateTime? Fecha { get; set; }
    public int? IdLocal { get; set; }
    public int? IdUnidadNegocio { get; set; }
}

public class StockMinimoRequest
{
    public string TipoItem { get; set; } = "INSUMO";
    public int IdItem { get; set; }
    public int IdLocal { get; set; }
    public decimal StockMinimo { get; set; }
}

public class StockTransferenciaRequest
{
    public string TipoItem { get; set; } = "INSUMO";
    public int IdItem { get; set; }
    public decimal Cantidad { get; set; }
    public int IdLocalOrigen { get; set; }
    public int IdLocalDestino { get; set; }
    public string? Concepto { get; set; }
    public DateTime? Fecha { get; set; }
}

public class StockResumenDto
{
    public int ItemsConStock { get; set; }
    public int SinStock { get; set; }
    public int BajoMinimo { get; set; }
    public decimal IngresosMes { get; set; }
    public decimal EgresosMes { get; set; }
    public int MovimientosMes { get; set; }
}

public class StockSeriePunto
{
    public string Periodo { get; set; } = "";
    public decimal Ingresos { get; set; }
    public decimal Egresos { get; set; }
}

public class StockTopItem
{
    public string TipoItem { get; set; } = "";
    public int IdItem { get; set; }
    public string Nombre { get; set; } = "";
    public decimal Cantidad { get; set; }
}

public class StockAnalisisDto
{
    public int Anio { get; set; }
    public List<StockSeriePunto> Mensual { get; set; } = new();
    public List<StockSeriePunto> MensualRango { get; set; } = new();
    public List<StockTopItem> TopIngresos { get; set; } = new();
    public List<StockTopItem> TopEgresos { get; set; } = new();
    public List<StockTopItem> MixTipo { get; set; } = new();
}

public class StockCatalogoItem
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string? Sku { get; set; }
    public string? Unidad { get; set; }
    public string? Categoria { get; set; }
}
