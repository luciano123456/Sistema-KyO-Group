using SistemaKyoGroup.BLL.Common;
using SistemaKyoGroup.DAL.Contracts;
using SistemaKyoGroup.DAL.Repository;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.BLL.Service
{
    public interface IProveedoresCuentaCorrienteService : IProveedoresCuentaCorrienteCompraSync
    {
        Task<List<(Proveedor proveedor, decimal saldo)>> ListarProveedoresConSaldo(string? buscar, bool soloConSaldo);
        Task<List<ProveedoresCuentaCorriente>> Movimientos(int idProveedor, DateTime? fechaDesde, DateTime? fechaHasta, string? tipoMov, string? texto);
        Task<object> ResumenCompleto(int idProveedor, DateTime? fechaDesde, DateTime? fechaHasta, string? tipoMov, string? texto);
        Task<ServiceResult> RegistrarPago(ProveedoresPago pago, int idUsuario);
        Task<List<ProveedoresPago>> ListarPagos(int idProveedor, DateTime? fechaDesde, DateTime? fechaHasta, string? texto);
        Task<ServiceResult> EliminarPago(int idPago);
        Task<ServiceResult> EliminarMovimiento(int id);
        Task RegistrarMovimientoCompra(int idProveedor, int idCompra, decimal importe, DateTime fecha, string? nroFactura = null, string? tipoFactura = null);
        Task ActualizarMovimientoCompra(int idCompra, decimal importe, DateTime fecha, string? nroFactura = null, string? tipoFactura = null);
        Task EliminarMovimientosCompra(int idCompra);
        Task<List<DeudaProveedorVista>> ListarDeudaCompras();
        Task<Dictionary<int, CompraSaldoPago>> SaldosPorCompra();
        Task<Dictionary<int, (string? TipoFactura, string? NroFactura)>> FacturasDeCompras(IEnumerable<int> idsCompra);
        Task<ServiceResult> RegistrarPagoMasivo(PagoMasivoSolicitud solicitud, int idUsuario);
    }

    public class ProveedoresCuentaCorrienteService : IProveedoresCuentaCorrienteService
    {
        private readonly IProveedoresCuentaCorrienteRepository _repo;

        public ProveedoresCuentaCorrienteService(IProveedoresCuentaCorrienteRepository repo)
        {
            _repo = repo;
        }

        public Task<List<(Proveedor proveedor, decimal saldo)>> ListarProveedoresConSaldo(string? buscar, bool soloConSaldo)
            => _repo.ListarProveedoresConSaldo(buscar, soloConSaldo);

        public Task<List<ProveedoresCuentaCorriente>> Movimientos(int idProveedor, DateTime? fechaDesde, DateTime? fechaHasta, string? tipoMov, string? texto)
            => _repo.Movimientos(idProveedor, fechaDesde, fechaHasta, tipoMov, texto);

        public async Task<object> ResumenCompleto(int idProveedor, DateTime? fechaDesde, DateTime? fechaHasta, string? tipoMov, string? texto)
        {
            var saldoAnterior = fechaDesde.HasValue
                ? await _repo.SaldoAnterior(idProveedor, fechaDesde.Value)
                : 0m;
            var (debe, haber, cantidad) = await _repo.Resumen(idProveedor, fechaDesde, fechaHasta, tipoMov, texto);
            var saldoActual = await _repo.Saldo(idProveedor);
            return new
            {
                SaldoAnterior = saldoAnterior,
                Debe = debe,
                Haber = haber,
                Cantidad = cantidad,
                SaldoActual = saldoActual,
                SaldoPeriodo = saldoAnterior + debe - haber
            };
        }

        public Task<List<ProveedoresPago>> ListarPagos(int idProveedor, DateTime? fechaDesde, DateTime? fechaHasta, string? texto)
            => _repo.ListarPagos(idProveedor, fechaDesde, fechaHasta, texto);

        public async Task<ServiceResult> RegistrarPago(ProveedoresPago pago, int idUsuario)
        {
            if (pago.IdProveedor <= 0)
                return ServiceResult.Error("Seleccione un proveedor.", "validacion");
            if (pago.IdCuenta <= 0)
                return ServiceResult.Error("Seleccione una cuenta.", "validacion");
            if (pago.Importe <= 0)
                return ServiceResult.Error("El importe debe ser mayor a cero.", "validacion");
            if (string.IsNullOrWhiteSpace(pago.Concepto))
                return ServiceResult.Error("Indique un concepto.", "validacion");

            pago.FechaRegistra = DateTime.Now;
            pago.IdUsuarioRegistra = idUsuario;
            pago.NotaInterna ??= "";
            if (pago.Fecha == default) pago.Fecha = DateTime.Today;

            await _repo.RegistrarPago(pago);
            return ServiceResult.Success(
                "Pago registrado. Se descontó de la cuenta corriente y se registró el egreso en caja.");
        }

        public async Task<ServiceResult> EliminarPago(int idPago)
        {
            if (idPago <= 0)
                return ServiceResult.Error("Pago inválido.", "validacion");

            var ok = await _repo.EliminarPago(idPago);
            return ok
                ? ServiceResult.Success("Pago eliminado. Se revirtieron la cuenta corriente y el egreso de caja.")
                : ServiceResult.Error("No se encontró el pago.");
        }

        public async Task<ServiceResult> EliminarMovimiento(int id)
        {
            var ok = await _repo.EliminarMovimiento(id);
            return ok
                ? ServiceResult.Success("Movimiento eliminado.")
                : ServiceResult.Error("No se encontró el movimiento.");
        }

        public Task RegistrarMovimientoCompra(int idProveedor, int idCompra, decimal importe, DateTime fecha, string? nroFactura = null, string? tipoFactura = null)
            => _repo.RegistrarMovimientoCompra(idProveedor, idCompra, importe, fecha, ConceptoCompra(idCompra, nroFactura, tipoFactura));

        public Task ActualizarMovimientoCompra(int idCompra, decimal importe, DateTime fecha, string? nroFactura = null, string? tipoFactura = null)
            => _repo.ActualizarMovimientoCompra(idCompra, importe, fecha, ConceptoCompra(idCompra, nroFactura, tipoFactura));

        public Task EliminarMovimientosCompra(int idCompra)
            => _repo.EliminarMovimientosCompra(idCompra);

        /// <summary>
        /// El nro de factura es la clave visible en CC; IdMov sigue siendo el Id de compra para sync/bajas.
        /// </summary>
        internal static string ConceptoCompra(int idCompra, string? nroFactura, string? tipoFactura = null)
        {
            var nro = (nroFactura ?? "").Trim();
            if (string.IsNullOrEmpty(nro))
                return $"Compra #{idCompra}";

            var tipo = (tipoFactura ?? "").Trim();
            if (!string.IsNullOrEmpty(tipo))
                return $"{tipo} {nro} (Compra #{idCompra})";

            return $"Factura {nro} (Compra #{idCompra})";
        }

        public Task<List<DeudaProveedorVista>> ListarDeudaCompras()
            => _repo.ListarDeudaCompras();

        public Task<Dictionary<int, CompraSaldoPago>> SaldosPorCompra()
            => _repo.SaldosPorCompra();

        public Task<Dictionary<int, (string? TipoFactura, string? NroFactura)>> FacturasDeCompras(IEnumerable<int> idsCompra)
            => _repo.FacturasDeCompras(idsCompra);

        public async Task<ServiceResult> RegistrarPagoMasivo(PagoMasivoSolicitud solicitud, int idUsuario)
        {
            if (solicitud == null)
                return ServiceResult.Error("No llegó el pago.", "validacion");
            if (solicitud.IdCuenta <= 0)
                return ServiceResult.Error("Seleccioná la cuenta de la que sale el dinero.", "validacion");

            var items = (solicitud.Items ?? new List<PagoMasivoItem>())
                .Where(x => x != null && x.IdCompra > 0 && x.Importe > 0)
                .ToList();
            if (items.Count == 0)
                return ServiceResult.Error("Elegí al menos una compra para pagar.", "validacion");

            var (ok, mensaje) = await _repo.RegistrarPagoMasivo(
                solicitud.Fecha, solicitud.IdCuenta, solicitud.Concepto, solicitud.NotaInterna, idUsuario, items);

            return ok
                ? ServiceResult.Success(mensaje)
                : ServiceResult.Error(mensaje, "validacion");
        }
    }
}
