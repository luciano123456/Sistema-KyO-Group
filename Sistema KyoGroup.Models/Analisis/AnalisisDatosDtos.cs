using System.Collections.Generic;

namespace SistemaKyoGroup.Models.Analisis;

public class AnalisisChartPoint
{
    public string Label { get; set; } = "";
    public decimal Valor { get; set; }
    public int Cantidad { get; set; }
}

public class AnalisisReporteDto
{
    public decimal Total { get; set; }
    public int Cantidad { get; set; }
    public List<AnalisisChartPoint> Serie { get; set; } = new();
    public List<AnalisisChartPoint> Ranking { get; set; } = new();
}

/// <summary>
/// Analisis de merma teorica: consumo neto del ranking ÷ rendimiento del insumo.
/// </summary>
public class AnalisisDesperdiciosDto
{
    public decimal TotalMermaValor { get; set; }
    public decimal TotalMermaCantidad { get; set; }
    public int InsumosConMerma { get; set; }
    public int InsumosConfigurados { get; set; }
    public decimal MermaPctPromedio { get; set; }
    /// <summary>Por categoria: valor de merma estimado.</summary>
    public List<AnalisisChartPoint> Serie { get; set; } = new();
    /// <summary>Top insumos por valor de merma.</summary>
    public List<AnalisisChartPoint> Ranking { get; set; } = new();
    /// <summary>Top por % de merma (catalogo / consumo).</summary>
    public List<AnalisisDesperdicioItemDto> Detalle { get; set; } = new();
}

public class AnalisisDesperdicioItemDto
{
    public string Insumo { get; set; } = "";
    public string Categoria { get; set; } = "";
    public string Sku { get; set; } = "";
    public decimal Rendimiento { get; set; }
    public decimal MermaPct { get; set; }
    public decimal ConsumoNeto { get; set; }
    public decimal ConsumoIdeal { get; set; }
    public decimal MermaCantidad { get; set; }
    public decimal MermaValor { get; set; }
    public string Unidad { get; set; } = "";
}
