using System;
using System.Collections.Generic;

namespace SistemaKyoGroup.Models;

public partial class Insumo
{
    public int Id { get; set; }

    public string Sku { get; set; } = null!;

    public string Descripcion { get; set; } = null!;

    public int IdUnidadMedida { get; set; }

    public int IdCategoria { get; set; }

    public int? Orden { get; set; }

    public int? IdTipo { get; set; }

    public bool Activo { get; set; } = true;

    public string? CodRubro { get; set; }

    public string? CodProducto { get; set; }

    public bool? StockDely { get; set; }

    public bool? StockSalon { get; set; }

    public decimal? IvaPorc { get; set; }

    /// <summary>
    /// Factor numerico. Ideal a comprar = neto ÷ Rendimiento.
    /// El significado lo da <see cref="TipoRendimiento"/>.
    /// </summary>
    public decimal Rendimiento { get; set; } = 1m;

    /// <summary>
    /// 0 Ninguno, 1 Aprovechamiento/merma, 2 Conversion de unidad.
    /// </summary>
    public byte TipoRendimiento { get; set; }

    public DateTime FechaActualizacion { get; set; }

    public int? IdUsuarioRegistra { get; set; }

    public DateTime? FechaRegistra { get; set; }

    public int? IdUsuarioModifica { get; set; }

    public DateTime? FechaModifica { get; set; }

    public virtual ICollection<ComprasInsumo> ComprasInsumos { get; set; } = new List<ComprasInsumo>();

    public virtual InsumosCategoria IdCategoriaNavigation { get; set; } = null!;

    public virtual InsumosTipo? IdTipoNavigation { get; set; }

    public virtual InsumoFicha? Ficha { get; set; }

    /// <summary>No es columna. La presentación vive en Insumos_Ficha.</summary>
    public string? Presentacion { get; set; }

    /// <summary>El ABM manual pisa la presentación. El import solo la toca si la celda tiene valor.</summary>
    public bool ActualizarPresentacion { get; set; }

    public virtual UnidadesMedida IdUnidadMedidaNavigation { get; set; } = null!;

    public virtual User? IdUsuarioModificaNavigation { get; set; }

    public virtual User? IdUsuarioRegistraNavigation { get; set; }

    public virtual ICollection<InsumosProveedor> InsumosProveedores { get; set; } = new List<InsumosProveedor>();

    public virtual ICollection<InsumosUnidadesNegocio> InsumosUnidadesNegocios { get; set; } = new List<InsumosUnidadesNegocio>();

    public virtual ICollection<OrdenesComprasInsumo> OrdenesComprasInsumos { get; set; } = new List<OrdenesComprasInsumo>();

    public virtual ICollection<RecetasInsumo> RecetasInsumos { get; set; } = new List<RecetasInsumo>();

    public virtual ICollection<SubRecetasInsumo> SubrecetasInsumos { get; set; } = new List<SubRecetasInsumo>();
}
