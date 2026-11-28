namespace SistemaKyoGroup.Models.RankingVentas;

public class RankingVentaImportacionMetadataDto
{
    public DateTime? PeriodoDesde { get; set; }
    public DateTime? PeriodoHasta { get; set; }
    public string? TipoPeriodo { get; set; }
    public string? Moneda { get; set; }
    public string? HashSHA256 { get; set; }
    public string? Estado { get; set; }
    public DateTime? FechaGeneracion { get; set; }
    public decimal? TotalDeclarado { get; set; }
    public decimal? TotalCalculado { get; set; }
}

public class RankingVentaDashboardDto
{
    public DateTime Desde { get; set; }
    public DateTime Hasta { get; set; }
    public decimal TotalVenta { get; set; }
    public decimal TotalCosto { get; set; }
    public decimal TotalGanancia { get; set; }
    public decimal MargenPorcentaje { get; set; }
    public decimal TotalDeclarado { get; set; }
    public decimal DiferenciaDeclarada { get; set; }
    public int Importaciones { get; set; }
    public int Productos { get; set; }
    public int ProductosVinculados { get; set; }
    public List<RankingVentaSeriePunto> Serie { get; set; } = new();
    public List<RankingVentaRubroPunto> Rubros { get; set; } = new();
    public List<RankingVentaTopProducto> ProductosTop { get; set; } = new();
}
