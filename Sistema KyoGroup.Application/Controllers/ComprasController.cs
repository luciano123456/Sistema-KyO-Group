using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SistemaKyoGroup.Application.ComprasFactura;
using SistemaKyoGroup.Application.Extensions;
using SistemaKyoGroup.Application.Models.ViewModels;
using SistemaKyoGroup.BLL.Common;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Common;
using System;
using System.Collections.Generic;
using System.IO;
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
        private readonly ComprasAdjuntosService _adjuntos;

        public ComprasController(
            ICompraService svc,
            IOrdenCompraService oc,
            ICostoPropagacionService costoPropagacion,
            IProveedoresCuentaCorrienteService cuentaCorriente,
            ComprasAdjuntosService adjuntos)
        {
            _svc = svc;
            _oc = oc;
            _costoPropagacion = costoPropagacion;
            _cuentaCorriente = cuentaCorriente;
            _adjuntos = adjuntos;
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
                    c.TipoFactura,
                    c.NroFactura,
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
                TipoFactura = c.TipoFactura,
                NroFactura = c.NroFactura,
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
                    TipoFactura = string.IsNullOrWhiteSpace(model.TipoFactura) ? null : model.TipoFactura.Trim(),
                    NroFactura = string.IsNullOrWhiteSpace(model.NroFactura) ? null : model.NroFactura.Trim(),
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
                    TipoFactura = string.IsNullOrWhiteSpace(model.TipoFactura) ? null : model.TipoFactura.Trim(),
                    NroFactura = string.IsNullOrWhiteSpace(model.NroFactura) ? null : model.NroFactura.Trim(),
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
                    await _adjuntos.EliminarTodosDeCompraAsync(id);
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

        // =============================================================
        // ADJUNTOS (PDF / imágenes de factura)
        // =============================================================
        [HttpGet]
        public async Task<IActionResult> ListarAdjuntos(int idCompra = 0, string? tempKey = null)
        {
            if (idCompra > 0)
                return Ok(new { valor = "OK", items = await _adjuntos.ListarAsync(idCompra) });

            return Ok(new { valor = "OK", items = await _adjuntos.ListarTempAsync(tempKey ?? "") });
        }

        [HttpPost]
        [RequestSizeLimit(15_000_000)]
        [RequestFormLimits(MultipartBodyLengthLimit = 15_000_000)]
        public async Task<IActionResult> SubirAdjunto(int idCompra = 0, string? tempKey = null, IFormFile? archivo = null)
        {
            if (archivo == null || archivo.Length == 0)
                return Ok(new { valor = "Validacion", mensaje = "Selecciona un archivo." });

            var userId = User.GetUserId() ?? 0;
            var (ok, mensaje, item) = await _adjuntos.SubirAsync(idCompra, tempKey, archivo, userId);
            if (!ok)
                return Ok(new { valor = "Validacion", mensaje });
            return Ok(new { valor = "OK", item });
        }

        [HttpPost]
        public async Task<IActionResult> ConfirmarAdjuntosTemp(int idCompra, string tempKey)
        {
            var userId = User.GetUserId() ?? 0;
            var (ok, mensaje, count) = await _adjuntos.ConfirmarTempAsync(idCompra, tempKey, userId);
            return Ok(new { valor = ok ? "OK" : "Error", mensaje, count });
        }

        [HttpDelete]
        public async Task<IActionResult> EliminarAdjunto(int id = 0, string? tempKey = null, string? fileName = null)
        {
            var (ok, mensaje) = await _adjuntos.EliminarAsync(id, tempKey, fileName);
            return Ok(new { valor = ok ? "OK" : "Error", mensaje });
        }

        [HttpGet]
        public IActionResult AdjuntoTemp(string tempKey, string file)
        {
            if (string.IsNullOrWhiteSpace(tempKey) || string.IsNullOrWhiteSpace(file))
                return NotFound();
            var safeKey = Path.GetFileName(tempKey);
            var safeFile = Path.GetFileName(file);
            var path = Path.Combine(Path.GetTempPath(), "KyoGroup", "compras-adjuntos", safeKey, safeFile);
            if (!System.IO.File.Exists(path))
                return NotFound();
            var ct = "application/octet-stream";
            var ext = Path.GetExtension(safeFile).ToLowerInvariant();
            ct = ext switch
            {
                ".pdf" => "application/pdf",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                ".bmp" => "image/bmp",
                _ => ct
            };
            return PhysicalFile(path, ct, safeFile);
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
