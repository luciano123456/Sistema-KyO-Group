
using SistemaKyoGroup.Models;

namespace KyoGroup.Application.Models.ViewModels
{
    public class VMProveedoresInsumos
    {
        public int Id { get; set; }

        public int IdProveedor { get; set; }

        public string? Codigo { get; set; }

        public string Descripcion { get; set; } = null!;
        public string Proveedor { get; set; } = null!;

        public decimal CostoUnitario { get; set; }
        public decimal? Cantidad { get; set; }
        public decimal? Costo { get; set; }
        public decimal? PorcDesc { get; set; }

        /// <summary>Insumo de catálogo vinculado (si existe).</summary>
        public int IdInsumo { get; set; }

        /// <summary>True cuando el ítem de lista tiene al menos un insumo de catálogo asignado.</summary>
        public bool Vinculado { get; set; }

        /// <summary>Nombre del insumo (o insumos) de catálogo vinculado.</summary>
        public string? InsumoVinculado { get; set; }

        public int IdUsuarioRegistra { get; set; }
        public DateTime FechaRegistra { get; set; }
        public int? IdUsuarioModifica { get; set; }
        public DateTime? FechaModifica { get; set; }

        public string? UsuarioRegistra { get; set; }
        public string? UsuarioModifica { get; set; }

        public DateTime FechaActualizacion { get; set; }

        public virtual Proveedor IdProveedorNavigation { get; set; } = null!;

        public virtual ICollection<InsumosProveedor> InsumosProveedores { get; set; } = new List<InsumosProveedor>();

    }

    public class VMProveedoresInsumosMasivo
    {
        public List<int> ids { get; set; } = new();
        /// <summary>true = también elimina las líneas de compras que usan esos ítems.</summary>
        public bool cascade { get; set; }
    }

    /// <summary>
    /// Ajuste masivo sobre ítems seleccionados de lista de proveedor.
    /// Modo "descuento": cambia PorcDesc (fijar / sumar / restar).
    /// Modo "precio": sube o baja el Costo por monto fijo o porcentaje.
    /// </summary>
    public class VMAjusteMasivoProveedoresInsumos
    {
        public List<int> Ids { get; set; } = new();

        /// <summary>"descuento" | "precio"</summary>
        public string Modo { get; set; } = "descuento";

        /// <summary>
        /// Descuento: "fijar" | "sumar" | "restar".
        /// Precio: "subir" | "bajar".
        /// </summary>
        public string Accion { get; set; } = "fijar";

        /// <summary>Para precio: "monto" | "porcentaje". Para descuento se ignora (siempre %).</summary>
        public string TipoValor { get; set; } = "porcentaje";

        public decimal Valor { get; set; }
    }

    public class VMCrearProveedorRapido
    {
        public string? Nombre { get; set; }
    }

    public class VMAsegurarInsumoCatalogo
    {
        public int IdListaProveedor { get; set; }
        public int IdUnidadNegocio { get; set; }
    }

}

