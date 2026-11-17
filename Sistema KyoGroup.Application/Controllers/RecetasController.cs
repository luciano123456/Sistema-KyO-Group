using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.Application.Models;
using SistemaKyoGroup.Application.Models.ViewModels;
using SistemaKyoGroup.Application.Extensions;
using SistemaKyoGroup.Application.Helpers;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.DAL;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.DAL.Grid;
using System.Diagnostics;
using System.Text.Json.Serialization;
using System.Text.Json;

namespace SistemaKyoGroup.Application.Controllers
{
    [Authorize]
    public class RecetasController : Controller
    {
        private readonly IRecetaService _RecetasService;
        private readonly SistemaKyoGroupContext _db;
        private readonly IStockService _stock;

        public RecetasController(IRecetaService RecetasService, SistemaKyoGroupContext db, IStockService stock)
        {
            _RecetasService = RecetasService;
            _db = db;
            _stock = stock;
        }

        [AllowAnonymous]
        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> Lista(int IdUnidadNegocio)
        {
            try
            {
                var userId = User.GetUserId();

                var Recetas = await _RecetasService.ObtenerTodosUnidadNegocio(IdUnidadNegocio, (int)userId);

                var lista = await Recetas
                    .Select(c => new VMReceta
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

                var saldos = await _stock.SaldosMapa(StockTipoItem.Receta, lista.Select(x => x.Id));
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
                return StatusCode(500, new { error = "Error al obtener las Recetas." });
            }
        }

        [HttpGet]
        public async Task<IActionResult> ListaPaginada(int IdUnidadNegocio = -1)
        {
            try
            {
                var draw = DataTablesRequestHelper.GetDraw(Request);
                var grid = DataTablesRequestHelper.Parse(Request);
                var userId = User.GetUserId() ?? 0;

                var baseQ = await _RecetasService.ObtenerTodosUnidadNegocio(IdUnidadNegocio, userId);
                var total = await baseQ.CountAsync();
                var filteredQ = AplicarFiltrosReceta(baseQ, grid);
                var filtered = await filteredQ.CountAsync();

                var kpi = filtered == 0
                    ? null
                    : await filteredQ.GroupBy(_ => 1).Select(g => new
                    {
                        Cantidad = g.Count(),
                        CostoSubRecetas = g.Sum(x => x.CostoSubRecetas ?? 0m),
                        CostoInsumos = g.Sum(x => x.CostoInsumos)
                    }).FirstOrDefaultAsync();

                var ordered = OrdenarRecetas(filteredQ, grid.OrderColumn, grid.OrderDesc);
                var page = await ordered.Paginar(grid.Skip, grid.Take)
                    .Select(c => new VMReceta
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

                var saldos = await _stock.SaldosMapa(StockTipoItem.Receta, page.Select(x => x.Id));
                StockListaHelper.Aplicar(page, saldos, x => x.Id, (x, s) =>
                {
                    x.Stock = s.Stock;
                    x.StockMinimo = s.Minimo;
                    x.StockAlerta = s.Alerta;
                });

                return Ok(new
                {
                    draw,
                    recordsTotal = total,
                    recordsFiltered = filtered,
                    data = page,
                    kpis = new
                    {
                        Cantidad = kpi?.Cantidad ?? 0,
                        CostoSubRecetas = kpi?.CostoSubRecetas ?? 0m,
                        CostoInsumos = kpi?.CostoInsumos ?? 0m
                    }
                });
            }
            catch
            {
                return Ok(new
                {
                    draw = 0,
                    recordsTotal = 0,
                    recordsFiltered = 0,
                    data = Array.Empty<VMReceta>(),
                    kpis = new { Cantidad = 0, CostoSubRecetas = 0m, CostoInsumos = 0m }
                });
            }
        }

        private IQueryable<Receta> AplicarFiltrosReceta(IQueryable<Receta> query, SistemaKyoGroup.DAL.Grid.GridQuery grid)
        {
            if (!string.IsNullOrWhiteSpace(grid.Search))
            {
                var s = grid.Search.Trim();
                query = query.Where(c =>
                    c.Descripcion.Contains(s) ||
                    c.Sku.Contains(s) ||
                    (c.IdCategoriaNavigation != null && c.IdCategoriaNavigation.Nombre.Contains(s)) ||
                    (c.IdUnidadMedidaNavigation != null && c.IdUnidadMedidaNavigation.Nombre.Contains(s)) ||
                    (c.IdUnidadNegocioNavigation != null && c.IdUnidadNegocioNavigation.Nombre.Contains(s)));
            }

            foreach (var (col, raw) in grid.ColumnSearches)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                var v = raw.Trim();
                query = col switch
                {
                    1 => query.Where(c => c.Id.ToString().Contains(v)),
                    2 => query.Where(c => c.Descripcion.Contains(v)),
                    3 => query.Where(c => c.Sku.Contains(v)),
                    4 => query.Where(c => c.IdUnidadNegocioNavigation != null && c.IdUnidadNegocioNavigation.Nombre == v),
                    5 => query.Where(c => c.IdUnidadMedidaNavigation != null && c.IdUnidadMedidaNavigation.Nombre == v),
                    6 => query.Where(c => c.IdCategoriaNavigation != null && c.IdCategoriaNavigation.Nombre == v),
                    7 => query.Where(c =>
                        (_db.StockSaldos.Where(s => s.TipoItem == StockTipoItem.Receta && s.IdItem == c.Id)
                            .Sum(s => (decimal?)s.StockActual) ?? 0m).ToString().Contains(v)),
                    8 => query.Where(c => (c.CostoSubRecetas ?? 0m).ToString().Contains(v)),
                    9 => query.Where(c => c.CostoInsumos.ToString().Contains(v)),
                    10 => query.Where(c => (c.Rendimiento ?? 0m).ToString().Contains(v)),
                    11 => query.Where(c => (c.CostoUnitario ?? 0m).ToString().Contains(v)),
                    12 => query.Where(c => c.CostoPorcion.ToString().Contains(v)),
                    _ => query
                };
            }

            return query;
        }

        private IQueryable<Receta> OrdenarRecetas(IQueryable<Receta> query, int col, bool desc)
        {
            return col switch
            {
                1 => desc ? query.OrderByDescending(c => c.Id) : query.OrderBy(c => c.Id),
                3 => desc ? query.OrderByDescending(c => c.Sku) : query.OrderBy(c => c.Sku),
                4 => desc ? query.OrderByDescending(c => c.IdUnidadNegocioNavigation.Nombre) : query.OrderBy(c => c.IdUnidadNegocioNavigation.Nombre),
                5 => desc ? query.OrderByDescending(c => c.IdUnidadMedidaNavigation.Nombre) : query.OrderBy(c => c.IdUnidadMedidaNavigation.Nombre),
                6 => desc ? query.OrderByDescending(c => c.IdCategoriaNavigation.Nombre) : query.OrderBy(c => c.IdCategoriaNavigation.Nombre),
                7 => desc
                    ? query.OrderByDescending(c => _db.StockSaldos.Where(s => s.TipoItem == StockTipoItem.Receta && s.IdItem == c.Id).Sum(s => (decimal?)s.StockActual) ?? 0m)
                    : query.OrderBy(c => _db.StockSaldos.Where(s => s.TipoItem == StockTipoItem.Receta && s.IdItem == c.Id).Sum(s => (decimal?)s.StockActual) ?? 0m),
                8 => desc ? query.OrderByDescending(c => c.CostoSubRecetas) : query.OrderBy(c => c.CostoSubRecetas),
                9 => desc ? query.OrderByDescending(c => c.CostoInsumos) : query.OrderBy(c => c.CostoInsumos),
                10 => desc ? query.OrderByDescending(c => c.Rendimiento) : query.OrderBy(c => c.Rendimiento),
                11 => desc ? query.OrderByDescending(c => c.CostoUnitario) : query.OrderBy(c => c.CostoUnitario),
                12 => desc ? query.OrderByDescending(c => c.CostoPorcion) : query.OrderBy(c => c.CostoPorcion),
                13 => desc ? query.OrderByDescending(c => c.FechaRegistra) : query.OrderBy(c => c.FechaRegistra),
                14 => desc ? query.OrderByDescending(c => c.FechaModifica) : query.OrderBy(c => c.FechaModifica),
                _ => desc ? query.OrderByDescending(c => c.Descripcion) : query.OrderBy(c => c.Descripcion)
            };
        }

        [HttpPost]
        public async Task<IActionResult> Insertar([FromBody] VMReceta model)
        {
            var userId = User.GetUserId() ?? 0;
            if (userId <= 0)
                return Ok(new { valor = false, mensaje = "Sesión inválida. Volvé a iniciar sesión." });

            var Receta = new Receta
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

                RecetasInsumos = model.RecetasInsumos?.Select(i => new RecetasInsumo
                {
                    IdInsumo = i.IdInsumo,
                    Cantidad = i.Cantidad,
                    CostoUnitario = i.CostoUnitario,
                    SubTotal = i.SubTotal,
                    IdUsuarioRegistra = userId,
                    FechaRegistra = DateTime.Now,
                }).ToList(),

                RecetasSubReceta = model.RecetasSubReceta?.Select(s => new RecetasSubReceta
                {
                    IdSubReceta = s.IdSubReceta,
                    Cantidad = s.Cantidad,
                    CostoUnitario = s.CostoUnitario,
                    SubTotal = s.SubTotal,
                    IdUsuarioRegistra = userId,
                    FechaRegistra = DateTime.Now,
                }).ToList()
            };

            var (ok, mensaje) = await _RecetasService.Insertar(Receta);
            return Ok(new { valor = ok, mensaje });
        }

        [HttpPut]
        public async Task<IActionResult> Actualizar([FromBody] VMReceta model)
        {
            var userId = User.GetUserId() ?? 0;
            if (userId <= 0)
                return Ok(new { valor = false, mensaje = "Sesión inválida. Volvé a iniciar sesión." });

            var Receta = new Receta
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

                RecetasInsumos = model.RecetasInsumos?.Select(i => new RecetasInsumo
                {
                    IdInsumo = i.IdInsumo,
                    Cantidad = i.Cantidad,
                    CostoUnitario = i.CostoUnitario,
                    SubTotal = i.SubTotal,
                    IdUsuarioModifica = userId,
                    FechaModifica = DateTime.Now,
                }).ToList(),

                RecetasSubReceta = model.RecetasSubReceta?.Select(s => new RecetasSubReceta
                {
                    IdReceta = model.Id,
                    IdSubReceta = s.IdSubReceta,
                    Cantidad = s.Cantidad,
                    CostoUnitario = s.CostoUnitario,
                    SubTotal = s.SubTotal,
                    IdUsuarioModifica = userId,
                    FechaModifica = DateTime.Now,
                }).ToList()
            };

            var (ok, mensaje) = await _RecetasService.Actualizar(Receta);
            return Ok(new { valor = ok, mensaje });
        }

        [HttpDelete]
        public async Task<IActionResult> Eliminar(int id, bool cascade = false)
        {
            var r = await _RecetasService.Eliminar(id, cascade);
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

            var items = await RecetaHistorialHelper.ListarAsync(_db, RecetaHistorialHelper.TipoReceta, id);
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

            var model = await _RecetasService.Obtener(id);

            var Receta = new VMReceta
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

            var insumos = model.RecetasInsumos.Select(p => new VMRecetasInsumo
            {
                Id = p.Id,
                IdReceta = p.IdReceta,
                IdInsumo = p.IdInsumo,
                Nombre = p.IdInsumoNavigation.Descripcion,
                Cantidad = p.Cantidad,
                CostoUnitario = p.CostoUnitario,
                SubTotal = p.SubTotal
            }).ToList();

            var subRecetas = model.RecetasSubReceta.Select(p => new VMRecetasSubReceta
            {
                Id = p.Id,
                IdReceta = p.IdReceta,
                IdSubReceta = p.IdSubReceta,
                Cantidad = p.Cantidad,
                CostoUnitario = p.CostoUnitario,
                SubTotal = p.SubTotal,
                Nombre = p.IdSubRecetaNavigation?.Descripcion,
                IdSubRecetaNavigation = p.IdSubRecetaNavigation
            }).ToList();

            var result = new Dictionary<string, object>
            {
                ["Receta"] = Receta,
                ["Insumos"] = insumos,
                ["SubRecetas"] = subRecetas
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
