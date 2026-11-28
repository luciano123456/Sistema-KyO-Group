namespace SistemaKyoGroup.DAL.Contracts;

public interface IProveedoresCuentaCorrienteCompraSync
{
    Task RegistrarMovimientoCompra(int idProveedor, int idCompra, decimal importe, DateTime fecha, string? nroFactura = null, string? tipoFactura = null);
    Task ActualizarMovimientoCompra(int idCompra, decimal importe, DateTime fecha, string? nroFactura = null, string? tipoFactura = null);
    Task EliminarMovimientosCompra(int idCompra);
}
