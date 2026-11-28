namespace SistemaKyoGroup.Models;

/// <summary>Lo que se le debe a un proveedor, abierto por compra.</summary>
public class DeudaProveedorVista
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string? Cuit { get; set; }
    public decimal Saldo { get; set; }
    public decimal DeudaCompras { get; set; }

    /// <summary>Saldo de la cuenta que no corresponde a compras pendientes (gastos, ajustes).</summary>
    public decimal Otros { get; set; }
    public List<DeudaCompraVista> Compras { get; set; } = new();
}

public class DeudaCompraVista
{
    public int IdCompra { get; set; }
    public DateTime Fecha { get; set; }
    public string? Local { get; set; }
    public string? TipoFactura { get; set; }
    public string? NroFactura { get; set; }
    public decimal Importe { get; set; }
    public decimal Pagado { get; set; }
    public decimal Pendiente { get; set; }
    public List<DeudaCompraItemVista> Items { get; set; } = new();
}

public class DeudaCompraItemVista
{
    public string Nombre { get; set; } = "";
    public string? Unidad { get; set; }
    public decimal Cantidad { get; set; }
    public decimal Precio { get; set; }
    public decimal Subtotal { get; set; }
}

/// <summary>Cuánto de una compra ya está cubierta y cuánto sigue pendiente.</summary>
public class CompraSaldoPago
{
    public decimal Importe { get; set; }
    public decimal Pagado { get; set; }
    public decimal Pendiente { get; set; }
    public string Estado { get; set; } = "Sin cargo";
}

public class PagoMasivoSolicitud
{
    public DateTime Fecha { get; set; }
    public int IdCuenta { get; set; }
    public string? Concepto { get; set; }
    public string? NotaInterna { get; set; }
    public List<PagoMasivoItem> Items { get; set; } = new();
}

public class PagoMasivoItem
{
    public int IdCompra { get; set; }
    public decimal Importe { get; set; }
}
