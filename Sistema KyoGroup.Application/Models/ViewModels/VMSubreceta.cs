using SistemaKyoGroup.Models;
using System.Text.Json.Serialization;

namespace SistemaKyoGroup.Application.Models.ViewModels
{
    public class VMSubReceta

    {

        public int Id { get; set; }

        public int IdUnidadNegocio { get; set; }

        public string? Sku { get; set; }

        public string Descripcion { get; set; } = null!;

        public int IdUnidadMedida { get; set; }

        public int IdCategoria { get; set; }

        public decimal CostoPorcion { get; set; }

        public decimal? CostoSubRecetas { get; set; }

        public decimal? CostoInsumos { get; set; }

        public decimal? Rendimiento { get; set; }

        public decimal? CostoUnitario { get; set; }

        public DateTime FechaActualizacion { get; set; }

        public int IdUsuarioRegistra { get; set; }

        public DateTime FechaRegistra { get; set; }

        public int? IdUsuarioModifica { get; set; }

        public DateTime? FechaModifica { get; set; }

        public string? UsuarioRegistra { get; set; }
        public string? UsuarioModifica { get; set; }

        [JsonIgnore]
        public virtual SubRecetasCategoria IdCategoriaNavigation { get; set; } = null!;

        [JsonIgnore]
        public virtual UnidadesMedida IdUnidadMedidaNavigation { get; set; } = null!;

        [JsonIgnore]
        public virtual UnidadesNegocio IdUnidadNegocioNavigation { get; set; } = null!;

        [JsonIgnore]
        public virtual User? IdUsuarioModificaNavigation { get; set; }

        [JsonIgnore]
        public virtual User IdUsuarioRegistraNavigation { get; set; } = null!;

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public virtual ICollection<RecetasSubReceta>? RecetasSubReceta { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public virtual ICollection<SubRecetasInsumo>? SubRecetasInsumos { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public virtual ICollection<SubRecetasSubReceta>? SubRecetasSubRecetaIdSubRecetaHijaNavigations { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public virtual ICollection<SubRecetasSubReceta>? SubRecetasSubRecetaIdSubRecetaPadreNavigations { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public virtual ICollection<SubRecetasUnidadesNegocio>? SubRecetasUnidadesNegocios { get; set; }

        public string Categoria { get; set; }
            public string UnidadMedida { get; set; }
            public string UnidadNegocio { get; set; }

        public decimal Stock { get; set; }
        public decimal StockMinimo { get; set; }
        public string StockAlerta { get; set; } = "sin";
    }
}
