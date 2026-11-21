using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.Application.Models;
using SistemaKyoGroup.Application.Models.ViewModels;
using SistemaKyoGroup.Application.Extensions;
using SistemaKyoGroup.Application.Helpers;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.DAL;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.Models;
using System.Diagnostics;
using System.Text.Json.Serialization;
using System.Text.Json;

namespace SistemaKyoGroup.Application.Controllers
{
    [Authorize]
    public class SubRecetasController : Controller
    {
        private readonly ISubRecetaService _SubRecetasService;
        private readonly SistemaKyoGroupContext _db;
        private readonly IStockService _stock;
        private readonly SistemaKyoGroup.Application.RecetasImport.RecetasImportService _import;

        public SubRecetasController(ISubRecetaService SubRecetasService, SistemaKyoGroupContext db, IStockService stock, SistemaKyoGroup.Application.RecetasImport.RecetasImportService import)
        {
            _SubRecetasService = SubRecetasService;
            _db = db;
            _stock = stock;
            _import = import;
        }

        [AllowAnonymous]
        public IActionResult Index()
        {
            return View();
        }

        // ===== Importación inteligente desde Excel =====

        [HttpGet]
        public async Task<IActionResult> OpcionesImportacion()
            => Ok(await _import.OpcionesAsync(User.GetUserId() ?? 0));

        [HttpPost]
        [RequestSizeLimit(40_000_000)]
        public async Task<IActionResult> PrevisualizarImportacion([FromForm] SistemaKyoGroup.Application.RecetasImport.ImportSolicitud solicitud)
        {
            var plan = await _import.AnalizarAsync(solicitud, true, User.GetUserId() ?? 0);
            return Ok(plan.Preview);
        }

        [HttpPost]
        [RequestSizeLimit(40_000_000)]
        public async Task<IActionResult> ImportarExcel([FromForm] SistemaKyoGroup.Application.RecetasImport.ImportSolicitud solicitud)
        {
            var r = await _import.ImportarAsync(solicitud, true, User.GetUserId() ?? 0);
            return Ok(new { valor = r.Ok, mensaje = r.Mensaje, recetas = r.Recetas, subrecetas = r.Subrecetas });
        }

        [HttpGet]
        public async Task<IActionResult> Lista(int IdUnidadNegocio)
        {
            try
            {
                var userId = User.GetUserId();

                var SubRecetas = await _SubRecetasService.ObtenerTodosUnidadNegocio(IdUnidadNegocio, (int)userId);

                var lista = await SubRecetas
                    .Select(c => new VMSubReceta
                    {
                        Id = c.Id,
                        FechaActualizacion = c.FechaActualizacion,
                        IdCategoria = c.IdCategoria,
                        IdUnidadMedida = c.IdUnidadMedida,
                        IdUnidadNegocio = c.IdUnidadNegocio,
                        Sku = c.Sku,
                        Categoria = c.IdCategoriaNavigation != null ? c.IdCategoriaNavigation.Nombre : null,
                        UnidadMedida = c.IdUnidadMedidaNavigation != null ? c.IdUnidadMedidaNavigation.Nombre : null,
                        UnidadNegocio = c.IdUnidadNegocioNavigation != null ? c.IdUnidadNegocioNavigation.Nombre : null,
                        Descripcion = c.Descripcion,
                        CostoSubRecetas = c.CostoSubRecetas,
                        CostoInsumos = c.CostoInsumos,
                        CostoPorcion = c.CostoPorcion,
                        Rendimiento = c.Rendimiento,
                        CostoUnitario = c.CostoUnitario,
                        FechaRegistra = c.FechaRegistra,
                        UsuarioRegistra = c.IdUsuarioRegistraNavigation != null ? c.IdUsuarioRegistraNavigation.Usuario : null,
                        FechaModifica = c.FechaModifica,
                        UsuarioModifica = c.IdUsuarioModificaNavigation != null ? c.IdUsuarioModificaNavigation.Usuario : null
                    })
                    .ToListAsync();

                var saldos = await _stock.SaldosMapa(StockTipoItem.SubReceta, lista.Select(x => x.Id));
                StockListaHelper.Aplicar(lista, saldos, x => x.Id, (x, s) =>
                {
                    x.Stock = s.Stock;
                    x.StockMinimo = s.Minimo;
                    x.StockAlerta = s.Alerta;
                });

                return Ok(lista);
            }
            catch (Exception)
            {
                return StatusCode(500, new { error = "Error al obtener las SubRecetas." });
            }
        }

        [HttpPost]
        public async Task<IActionResult> Insertar([FromBody] VMSubReceta model)
        {
            var userId = User.GetUserId() ?? 0;
            if (userId <= 0)
                return Ok(new { valor = false, mensaje = "Sesión inválida. Volvé a iniciar sesión." });

            var SubReceta = new SubReceta
            {
                IdUnidadNegocio = model.IdUnidadNegocio,
                Sku = model.Sku,
                Descripcion = model.Descripcion,
                IdUnidadMedida = model.IdUnidadMedida,
                IdCategoria = model.IdCategoria,
                CostoSubRecetas = model.CostoSubRecetas,
                CostoInsumos = model.CostoInsumos,
                CostoPorcion = (decimal)model.CostoPorcion,
                CostoUnitario = model.CostoUnitario,
                Rendimiento = model.Rendimiento,
                FechaActualizacion = DateTime.Now,
                IdUsuarioRegistra = userId,
                FechaRegistra = DateTime.Now,

                SubRecetasInsumos = model.SubRecetasInsumos?.Select(i => new SubRecetasInsumo
                {
                    IdInsumo = i.IdInsumo,
                    Cantidad = i.Cantidad,
                    CostoUnitario = i.CostoUnitario,
                    SubTotal = i.SubTotal,
                    IdUsuarioRegistra = userId,
                    FechaRegistra = DateTime.Now,
                }).ToList(),

                SubRecetasSubRecetaIdSubRecetaHijaNavigations = model.SubRecetasSubRecetaIdSubRecetaPadreNavigations?.Select(s => new SubRecetasSubReceta
                {
                    IdSubRecetaHija = s.IdSubRecetaHija,
                    Cantidad = s.Cantidad,
                    CostoUnitario = s.CostoUnitario,
                    Subtotal = s.Subtotal != 0 ? s.Subtotal : (s.Cantidad * s.CostoUnitario),
                    IdUsuarioRegistra = userId,
                    FechaRegistra = DateTime.Now,
                }).ToList()
            };

            var (ok, mensaje) = await _SubRecetasService.Insertar(SubReceta);
            return Ok(new { valor = ok, mensaje });
        }

        [HttpPut]
        public async Task<IActionResult> Actualizar([FromBody] VMSubReceta model)
        {
            var userId = User.GetUserId() ?? 0;
            if (userId <= 0)
                return Ok(new { valor = false, mensaje = "Sesión inválida. Volvé a iniciar sesión." });

            var SubReceta = new SubReceta
            {
                Id = model.Id,
                IdUnidadNegocio = model.IdUnidadNegocio,
                Sku = model.Sku,
                Descripcion = model.Descripcion,
                IdUnidadMedida = model.IdUnidadMedida,
                IdCategoria = model.IdCategoria,
                CostoSubRecetas = model.CostoSubRecetas,
                CostoInsumos = model.CostoInsumos,
                CostoPorcion = (decimal)model.CostoPorcion,
                CostoUnitario = model.CostoUnitario,
                Rendimiento = model.Rendimiento,
                FechaActualizacion = DateTime.Now,
                IdUsuarioModifica = userId,
                FechaModifica = DateTime.Now,

                SubRecetasInsumos = model.SubRecetasInsumos?.Select(i => new SubRecetasInsumo
                {
                    IdInsumo = i.IdInsumo,
                    Cantidad = i.Cantidad,
                    CostoUnitario = i.CostoUnitario,
                    SubTotal = i.SubTotal,
                    IdUsuarioModifica = userId,
                    FechaModifica = DateTime.Now,
                }).ToList(),

                SubRecetasSubRecetaIdSubRecetaPadreNavigations = model.SubRecetasSubRecetaIdSubRecetaPadreNavigations?.Select(s => new SubRecetasSubReceta
                {
                    IdSubRecetaPadre = model.Id,
                    IdSubRecetaHija = s.IdSubRecetaHija,
                    Cantidad = s.Cantidad,
                    CostoUnitario = s.CostoUnitario,
                    Subtotal = s.Subtotal != 0 ? s.Subtotal : (s.Cantidad * s.CostoUnitario),
                    IdUsuarioModifica = userId,
                    FechaModifica = DateTime.Now,
                }).ToList()
            };

            var (ok, mensaje) = await _SubRecetasService.Actualizar(SubReceta);
            return Ok(new { valor = ok, mensaje });
        }

        [HttpDelete]
        public async Task<IActionResult> Eliminar(int id, bool cascade = false)
        {
            var r = await _SubRecetasService.Eliminar(id, cascade);
            return Ok(new
            {
                valor = r.Ok,
                mensaje = r.Mensaje,
                tipo = r.Tipo,
                cascadeDisponible = r.CascadeDisponible,
                dependencias = r.Dependencias.Select(d => new
                {
                    entidad = d.Entidad,
                    cantidad = d.Cantidad,
                    detalle = d.Detalle,
                    cascadeable = d.Cascadeable
                })
            });
        }

        [HttpGet]
        public async Task<IActionResult> Historial(int id)
        {
            if (id <= 0)
                return Ok(Array.Empty<object>());

            var items = await RecetaHistorialHelper.ListarAsync(_db, RecetaHistorialHelper.TipoSubReceta, id);
            return Ok(items.Select(h => new
            {
                h.Id,
                h.Accion,
                h.Resumen,
                h.Detalle,
                h.IdUsuario,
                h.UsuarioNombre,
                h.Fecha
            }));
        }

        [HttpGet]
        public async Task<IActionResult> EditarInfo(int id)
        {
            if (id <= 0)
                return Ok(new { });

            var model = await _SubRecetasService.Obtener(id);

            var SubReceta = new VMSubReceta
            {
                Id = model.Id,
                IdUnidadMedida = model.IdUnidadMedida,
                Sku = model.Sku,
                IdUnidadNegocio = model.IdUnidadNegocio,
                FechaActualizacion = model.FechaActualizacion,
                IdCategoria = model.IdCategoria,
                Descripcion = model.Descripcion,
                CostoUnitario = model.CostoUnitario,
                CostoInsumos = model.CostoInsumos,
                CostoSubRecetas = model.CostoSubRecetas,
                Rendimiento = model.Rendimiento,
            };

            var insumos = model.SubRecetasInsumos.Select(p => new VMSubRecetasInsumo
            {
                Id = p.Id,
                IdSubReceta = p.IdSubReceta,
                IdInsumo = p.IdInsumo,
                Nombre = p.IdInsumoNavigation.Descripcion,
                Cantidad = p.Cantidad,
                CostoUnitario = p.CostoUnitario,
                SubTotal = p.SubTotal
            }).ToList();

            var SubRecetas = model.SubRecetasSubRecetaIdSubRecetaPadreNavigations.Select(p => new VMSubRecetasSubReceta
            {
                Id = p.Id,
                IdSubRecetaPadre = p.IdSubRecetaPadre,
                IdSubRecetaHija = p.IdSubRecetaHija,
                Cantidad = p.Cantidad,
                CostoUnitario = p.CostoUnitario,
                SubTotal = p.Subtotal,
                Nombre = p.IdSubRecetaHijaNavigation?.Descripcion,
                IdSubRecetaHijaNavigation = p.IdSubRecetaHijaNavigation,
                IdSubRecetaPadreNavigation = p.IdSubRecetaPadreNavigation
            }).ToList();

            var result = new Dictionary<string, object>
            {
                ["SubReceta"] = SubReceta,
                ["Insumos"] = insumos,
                ["SubRecetas"] = SubRecetas
            };

            var jsonOptions = new JsonSerializerOptions
            {
                ReferenceHandler = ReferenceHandler.Preserve
            };

            return Ok(System.Text.Json.JsonSerializer.Serialize(result, jsonOptions));
        }

        [AllowAnonymous]
        public async Task<IActionResult> NuevoModif(int? id)
        {
            if (id != null)
            {
                ViewBag.data = id;
            }
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
            });
        }
    }
}
