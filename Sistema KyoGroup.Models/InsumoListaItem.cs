namespace SistemaKyoGroup.Models;

public class InsumoListaItem
{
    public int Id { get; set; }
    public string? Sku { get; set; }
    public string Descripcion { get; set; } = "";
    public int IdCategoria { get; set; }
    public int IdUnidadMedida { get; set; }
    public DateTime FechaActualizacion { get; set; }
    public string Categoria { get; set; } = "";
    public string UnidadMedida { get; set; } = "";
    public int? Orden { get; set; }
    public int? IdTipo { get; set; }
    public string? Tipo { get; set; }
    public bool Activo { get; set; } = true;
    public string? CodRubro { get; set; }
    public string? CodProducto { get; set; }
    public bool? StockDely { get; set; }
    public bool? StockSalon { get; set; }
    public decimal? IvaPorc { get; set; }
    public decimal Rendimiento { get; set; } = 1m;
    public byte TipoRendimiento { get; set; }
    public string? Presentacion { get; set; }
    public List<string> UnidadesNegocio { get; set; } = new();
    public string ProveedorDestacado { get; set; } = "";
    public decimal CostoUnitario { get; set; }
    public int CantidadProveedores { get; set; }
    public int IdProveedorLista { get; set; }
    public int IdUsuarioRegistra { get; set; }
    public DateTime FechaRegistra { get; set; }
    public int? IdUsuarioModifica { get; set; }
    public DateTime? FechaModifica { get; set; }
    public string? UsuarioRegistra { get; set; }
    public string? UsuarioModifica { get; set; }
}
