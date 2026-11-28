namespace SistemaKyoGroup.Models;

/// <summary>Alta o actualización armada por el importador de insumos. No persiste sola.</summary>
public class InsumoImportado
{
    public Insumo Insumo { get; set; } = null!;
    public string? Presentacion { get; set; }
    public bool TocarPresentacion { get; set; }
}
