using System;
using System.Collections.Generic;

namespace SistemaKyoGroup.Models;

public partial class Proveedor
{
    public int Id { get; set; }

    public string Nombre { get; set; } = null!;

    public string? Apodo { get; set; }

    public string? Ubicacion { get; set; }

    public string? Telefono { get; set; }

    public string? Cbu { get; set; }

    public string? Cuit { get; set; }

    public string? Fantasia { get; set; }

    public int? IdRubro { get; set; }

    public int? IdSubrubro { get; set; }

    public int? IdFormaPago { get; set; }

    public int? PlazoDias { get; set; }

    public string? CondicionPago { get; set; }

    public decimal? PercepcionIibb { get; set; }

    public decimal? PercepcionIva { get; set; }

    public decimal? OtrosImpuestos { get; set; }

    public decimal? RetencionIibb { get; set; }

    public decimal? RetencionGanancias { get; set; }

    public decimal? RetencionIva { get; set; }

    public int? IdUsuarioRegistra { get; set; }

    public DateTime? FechaRegistra { get; set; }

    public int? IdUsuarioModifica { get; set; }

    public DateTime? FechaModifica { get; set; }

    public virtual ICollection<Compra> Compras { get; set; } = new List<Compra>();

    public virtual User? IdUsuarioModificaNavigation { get; set; }

    public virtual User? IdUsuarioRegistraNavigation { get; set; }

    public virtual ICollection<InsumosProveedor> InsumosProveedores { get; set; } = new List<InsumosProveedor>();

    public virtual ICollection<OrdenesCompra> OrdenesCompras { get; set; } = new List<OrdenesCompra>();

    public virtual ICollection<ProveedoresCuentaCorriente> ProveedoresCuentaCorrientes { get; set; } = new List<ProveedoresCuentaCorriente>();

    public virtual ICollection<ProveedoresInsumosLista> ProveedoresInsumosLista { get; set; } = new List<ProveedoresInsumosLista>();

    public virtual ICollection<ProveedoresPago> ProveedoresPagos { get; set; } = new List<ProveedoresPago>();

    public virtual ICollection<Gasto> Gastos { get; set; } = new List<Gasto>();

    public virtual ProveedorRubro? IdRubroNavigation { get; set; }

    public virtual ProveedorSubrubro? IdSubrubroNavigation { get; set; }

    public virtual ProveedorFormaPago? IdFormaPagoNavigation { get; set; }
}
