namespace SistemaKyoGroup.Models;

/// <summary>
/// Aplica una parte de un pago de proveedor a una compra concreta.
/// Así el pago no queda sólo como un haber suelto: se sabe qué compra canceló.
/// </summary>
public class ProveedoresPagoCompra
{
    public int Id { get; set; }

    public int IdPago { get; set; }

    public int IdCompra { get; set; }

    public decimal Importe { get; set; }

    public virtual ProveedoresPago IdPagoNavigation { get; set; } = null!;

    public virtual Compra IdCompraNavigation { get; set; } = null!;
}
