using SistemaKyoGroup.Models;
using System.Text.Json.Serialization;

namespace SistemaKyoGroup.Application.Models.ViewModels
{
    public class VMInsumo
    {
    public int Id { get; set; }

        public string? Sku { get; set; }

        public string Descripcion { get; set; } = null!;

        public int IdUnidadMedida { get; set; }

        public int IdCategoria { get; set; }
        public string Categoria { get; set; }
        public string UnidadMedida { get; set; }
        public int? Orden { get; set; }
        public int? IdTipo { get; set; }
        public string? Tipo { get; set; }
        public bool Activo { get; set; } = true;
        public string? CodRubro { get; set; }
        public string? CodProducto { get; set; }
        public bool? StockDely { get; set; }
        public bool? StockSalon { get; set; }
        public decimal? IvaPorc { get; set; }
        /// <summary>Factor. Ideal = neto ÷ Rendimiento. Ver TipoRendimiento.</summary>
        public decimal Rendimiento { get; set; } = 1m;
        /// <summary>0 Ninguno, 1 Aprovechamiento/merma, 2 Conversion.</summary>
        public byte TipoRendimiento { get; set; }
        public string? Presentacion { get; set; }

        public string ProveedorDestacado { get; set; }
        public int IdProveedorLista { get; set; }
        public decimal CostoUnitario { get; set; }
        public decimal CantidadProveedores { get; set; }
        public decimal PrecioLista { get; set; }


        public List<string> UnidadesNegocio { get; set; } = new();
        public List<string> Proveedores { get; set; } = new();

     
        public DateTime FechaActualizacion { get; set; }

        public int IdUsuarioRegistra { get; set; }
        public DateTime FechaRegistra { get; set; }
        public int? IdUsuarioModifica { get; set; }
        public DateTime? FechaModifica { get; set; }

        public string? UsuarioRegistra { get; set; }
        public string? UsuarioModifica { get; set; }

        public decimal Stock { get; set; }
        public decimal StockMinimo { get; set; }
        public string StockAlerta { get; set; } = "sin";

        [JsonIgnore]
        public virtual InsumosCategoria IdCategoriaNavigation { get; set; } = null!;

        [JsonIgnore]
        public virtual UnidadesMedida IdUnidadMedidaNavigation { get; set; } = null!;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public virtual ICollection<InsumosProveedor>? InsumosProveedores { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public virtual ICollection<InsumosUnidadesNegocio>? InsumosUnidadesNegocios { get; set; }

        [JsonIgnore]
        public virtual ICollection<RecetasInsumo> RecetasInsumos { get; set; } = new List<RecetasInsumo>();

        [JsonIgnore]
        public virtual ICollection<SubRecetasInsumo> SubRecetasInsumos { get; set; } = new List<SubRecetasInsumo>();

    }
}
