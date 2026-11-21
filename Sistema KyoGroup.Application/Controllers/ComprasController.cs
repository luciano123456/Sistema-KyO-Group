using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaKyoGroup.Application.Extensions;
using SistemaKyoGroup.Application.Models.ViewModels;
using SistemaKyoGroup.BLL.Common;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SistemaKyoGroup.Application.Controllers
{
    [Authorize]
    public class ComprasController : Controller
    {
        private readonly ICompraService _svc;
        private readonly IOrdenCompraService _oc;
        private readonly ICostoPropagacionService _costoPropagacion;
        private readonly IProveedoresCuentaCorrienteService _cuentaCorriente;

        public ComprasController(
            ICompraService svc,
            IOrdenCompraService oc,
            ICostoPropagacionService costoPropagacion,
            IProveedoresCuentaCorrienteService cuentaCorriente)
        {
            _svc = svc;
            _oc = oc;
            _costoPropagacion = costoPropagacion;
            _cuentaCorriente = cuentaCorriente;
        }

        [AllowAnonymous]
        public IActionResult Index() => View();

        [HttpGet]
        public async Task<IActionResult> Lista(
            int? IdUnidadNegocio = null,
            int? IdLocal = null,
            int? IdProveedor = null,
            DateTime? FechaDesde = null,
            DateTime? FechaHasta = null)
        {
            var userId = User.GetUserId();

            var data = await _svc.ObtenerTodosConFiltros(
                IdUnidadNegocio, IdLocal, IdProveedor,
                FechaDesde, FechaHasta, userId);

            var saldos = await _cuentaCorriente.SaldosPorCompra();

            var list = data.Select(c =>
            {
                saldos.TryGetValue(c.Id, out var saldo);
                return new
                {
                    c.Id,
                    c.Fecha,
                    UnidadNegocio = c.IdUnidadNegocioNavigation.Nombre,
                    Local = c.IdLocalNavigation.Nombre,
                    Proveedor = c.IdProveedorNavigation.Nombre,
                    OrdenCompra = c.IdOrdenCompra,
                    c.SubtotalFinal,
                    c.NotaInterna,
                    Pagado = saldo?.Pagado ?? 0m,
                    Pendiente = saldo?.Pendiente ?? 0m,
                    EstadoPago = saldo?.Estado ?? "Sin cargo"
                };
            });

            return Ok(list);
        }

        [HttpGet]
        public async Task<IActionResult> EditarInfo(int id)
        {
            var c = await _svc.Obtener(id);
            if (c == null)
                return NotFound();

            var detallesOc =
                c.IdOrdenCompraNavigation?.OrdenesComprasInsumos?.ToList()
                ?? new List<OrdenesComprasInsumo>();

            var vm = new VMCompra
            {
                Id = c.Id,
                IdUnidadNegocio = c.IdUnidadNegocio,
                IdLocal = c.IdLocal,
                IdProveedor = c.IdProveedor,
                IdOrdenCompra = c.IdOrdenCompra,
                Fecha = c.Fecha,
                Subtotal = c.Subtotal,
                Descuentos = c.Descuentos,
                SubtotalFinal = c.SubtotalFinal,
                NotaInterna = c.NotaInterna,

                ComprasInsumos = c.ComprasInsumos.Select(d =>
                {
                    var ocDet = detallesOc.FirstOrDefault(oc =>
                        oc.IdInsumo == d.IdInsumo &&
                        oc.IdProveedorLista == d.IdProveedorLista);

                    var cantPedida = ocDet?.CantidadPedida ?? d.Cantidad;
                    var cantEntregada = ocDet?.CantidadEntregada ?? 0;
                    var cantPendiente = ocDet?.CantidadRestante ??
                                        (cantPedida - cantEntregada);

                    return new VMCompraInsumo
                    {
                        Id = d.Id,
                        IdInsumo = d.IdInsumo,
                        IdProveedorLista = d.IdProveedorLista,
                        Cantidad = d.Cantidad,

                        Nombre = d.IdInsumoNavigation.Descripcion,
                        Sku = d.IdInsumoNavigation.Sku,

                        PrecioLista = d.PrecioLista,
                        PrecioFactura = d.PrecioFactura,
                        Diferencia = d.Diferencia,
                        PorcDescuento = d.PorcDescuento,
                        DescuentoUnitario = d.DescuentoUnitario,
                        PrecioFinal = d.PrecioFinal,
                        DescuentoTotal = d.DescuentoTotal,
                        SubtotalConDescuento = d.SubtotalConDescuento,
                        SubtotalFinal = d.SubtotalFinal,

                        IdOrdenCompraInsumo = ocDet?.Id,
                        CantidadPedidaOc = cantPedida,
                        CantidadEntregadaOc = cantEntregada,
                        CantidadPendienteOc = cantPendiente,

                        IdEstadoOcInsumo = ocDet?.IdEstado,
                        EstadoOcNombre = ocDet?.IdEstadoNavigation?.Nombre,

                        EstadoManualOC = ocDet?.IdEstado   // ✔ necesario
                    };
                }).ToList()
            };

            return Ok(vm);
        }

        // =============================================================
        // OBTENER ESTADOS MANUALES DE OC DESDE VM
        // =============================================================
        private static IDictionary<int, int> ObtenerEstadosDetalleOcDesdeVm(VMCompra model)
        {
            var dict = new Dictionary<int, int>();

            if (model.ComprasInsumos == null)
                return dict;

            foreach (var x in model.ComprasInsumos)
            {
                if (x.IdOrdenCompraInsumo.HasValue &&
                    x.EstadoManualOC.HasValue)
                {
                    dict[x.IdOrdenCompraInsumo.Value] = x.EstadoManualOC.Value;
                }
            }

            return dict;
        }

        // =============================================================
        // INSERTAR
        // =============================================================
        [HttpPost]
        public async Task<IActionResult> Insertar([FromBody] VMCompra model)
        {
            try
            {
                var userId = User.GetUserId() ?? 0;

                var entity = new Compra
                {
                    IdUnidadNegocio = model.IdUnidadNegocio,
                    IdLocal = model.IdLocal,
                    IdProveedor = model.IdProveedor,
                    IdOrdenCompra = model.IdOrdenCompra,
                    Fecha = model.Fecha,
                    NotaInterna = model.NotaInterna,
                    Subtotal = model.Subtotal,
                    Descuentos = model.Descuentos,
                    SubtotalFinal = model.SubtotalFinal,
                    IdUsuarioRegistra = userId,
                    FechaRegistra = DateTime.Now,

                    ComprasInsumos = model.ComprasInsumos.Select(d => new ComprasInsumo
                    {
                        IdInsumo = d.IdInsumo,
                        IdProveedorLista = d.IdProveedorLista,
                        Cantidad = d.Cantidad,
                        PrecioLista = d.PrecioLista,
                        PrecioFactura = d.PrecioFactura,
                        Diferencia = d.Diferencia,
                        PorcDescuento = d.PorcDescuento,
                        DescuentoUnitario = d.DescuentoUnitario,
                        PrecioFinal = d.PrecioFinal,
                        DescuentoTotal = d.DescuentoTotal,
                        SubtotalConDescuento = d.SubtotalConDescuento,
                        SubtotalFinal = d.SubtotalFinal,
                        IdUsuarioRegistra = userId,
                        FechaRegistra = DateTime.Now
                    }).ToList()
                };

                var estadosDetalle = ObtenerEstadosDetalleOcDesdeVm(model);

                var ok = await _svc.Insertar(entity);

                if (ok && model.IdOrdenCompra > 0 && estadosDetalle.Any())
                    await _oc.ActualizarEstadosDetalle(model.IdOrdenCompra, estadosDetalle);

                return Ok(new { valor = ok, id = ok ? entity.Id : 0 });
            }
            catch
            {
                return StatusCode(500, new { valor = false, mensaje = "Error al insertar compra." });
            }
        }

        // =============================================================
        // ACTUALIZAR
        // =============================================================
        [HttpPut]
        public async Task<IActionResult> Actualizar([FromBody] VMCompra model)
        {
            try
            {
                var userId = User.GetUserId() ?? 0;

                var entity = new Compra
                {
                    Id = model.Id,
                    IdUnidadNegocio = model.IdUnidadNegocio,
                    IdLocal = model.IdLocal,
                    IdProveedor = model.IdProveedor,
                    IdOrdenCompra = model.IdOrdenCompra,
                    Fecha = model.Fecha,
                    NotaInterna = model.NotaInterna,
                    Subtotal = model.Subtotal,
                    Descuentos = model.Descuentos,
                    SubtotalFinal = model.SubtotalFinal,
                    IdUsuarioModifica = userId,

                    ComprasInsumos = model.ComprasInsumos.Select(d => new ComprasInsumo
                    {
                        Id = d.Id,
                        IdCompra = model.Id,
                        IdInsumo = d.IdInsumo,
                        IdProveedorLista = d.IdProveedorLista,
                        Cantidad = d.Cantidad,
                        PrecioLista = d.PrecioLista,
                        PrecioFactura = d.PrecioFactura,
                        Diferencia = d.Diferencia,
                        PorcDescuento = d.PorcDescuento,
                        DescuentoUnitario = d.DescuentoUnitario,
                        PrecioFinal = d.PrecioFinal,
                        DescuentoTotal = d.DescuentoTotal,
                        SubtotalConDescuento = d.SubtotalConDescuento,
                        SubtotalFinal = d.SubtotalFinal,
                        IdUsuarioModifica = userId,
                        FechaModifica = DateTime.Now
                    }).ToList()
                };

                var estadosDetalle = ObtenerEstadosDetalleOcDesdeVm(model);

                var ok = await _svc.Actualizar(entity);

                if (ok && model.IdOrdenCompra > 0 && estadosDetalle.Any())
                    await _oc.ActualizarEstadosDetalle(model.IdOrdenCompra, estadosDetalle);

                return Ok(new { valor = ok });
            }
            catch
            {
                return StatusCode(500, new { valor = false, mensaje = "Error al actualizar compra." });
            }
        }

        [HttpDelete]
        public async Task<IActionResult> Eliminar(int id, bool cascade = false)
        {
            var sr = await DeleteOperationHelper.ExecuteDeleteAsync(
                async _ =>
                {
                    var (ok, msg) = await _svc.Eliminar(id);
                    if (!ok)
                        return DeleteResult.Error(string.IsNullOrWhiteSpace(msg)
                            ? "No se pudo eliminar la compra."
                            : msg);
                    return DeleteResult.Success(string.IsNullOrWhiteSpace(msg)
                        ? "Compra eliminada correctamente."
                        : msg);
                },
                "la compra",
                cascade,
                id);
            return Ok(sr.ToEliminarJson());
        }

        /// <summary>
        /// Precios de lista que se actualizarían al registrar/actualizar la compra.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> ImpactoPreciosGuardar([FromBody] VMCompra model)
        {
            var lineas = (model?.ComprasInsumos ?? new List<VMCompraInsumo>())
                .Where(d => d.Cantidad > 0)
                .Select(d => new ComprasInsumo
                {
                    IdInsumo = d.IdInsumo,
                    IdProveedorLista = d.IdProveedorLista,
                    PrecioFinal = d.PrecioFinal != 0 ? d.PrecioFinal : d.PrecioFactura
                });

            var cambios = await _costoPropagacion.PreviewPropagacionAsync(lineas);
            return Ok(new
            {
                cambios = cambios.Select(c => new
                {
                    c.IdInsumo,
                    c.IdProveedorLista,
                    c.Nombre,
                    c.PrecioActual,
                    c.PrecioNuevo
                })
            });
        }

        /// <summary>
        /// Precios de lista que volverían al valor anterior al eliminar la compra.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> ImpactoPreciosEliminar(int id)
        {
            var cambios = await _costoPropagacion.PreviewReversionAsync(id);
            return Ok(new
            {
                cambios = cambios.Select(c => new
                {
                    c.IdInsumo,
                    c.IdProveedorLista,
                    c.Nombre,
                    c.PrecioActual,
                    c.PrecioNuevo
                })
            });
        }

        [AllowAnonymous]
        public async Task<IActionResult> NuevoModif(int? id)
        {
            if (id != null) ViewBag.Data = id;
            return View();
        }
    }
}
