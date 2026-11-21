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
        private readonly SistemaKyoGroup.Application.RecetasImport.RecetasImportService _import;

        public RecetasController(IRecetaService RecetasService, SistemaKyoGroupContext db, IStockService stock, SistemaKyoGroup.Application.RecetasImport.RecetasImportService import)
        {
            _RecetasService = RecetasService;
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
            var plan = await _import.AnalizarAsync(solicitud, false, User.GetUserId() ?? 0);
            return Ok(plan.Preview);
        }

        [HttpPost]
        [RequestSizeLimit(40_000_000)]
        public async Task<IActionResult> ImportarExcel([FromForm] SistemaKyoGroup.Application.RecetasImport.ImportSolicitud solicitud)
        {
            var r = await _import.ImportarAsync(solicitud, false, User.GetUserId() ?? 0);
            return Ok(new { valor = r.Ok, mensaje = r.Mensaje, recetas = r.Recetas, subrecetas = r.Subrecetas });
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
        public async Task<IActionResult> Detalle(int id)
        {
            if (id <= 0) return NotFound();

            // Solo recetas de las unidades de negocio a las que el usuario tiene acceso (igual que el listado)
            var visibles = await _RecetasService.ObtenerTodosUnidadNegocio(-1, User.GetUserId() ?? 0);
            var cab = await visibles.Where(x => x.Id == id).Select(x => new
            {
                x.Id,
                x.Sku,
                x.Descripcion,
                Categoria = x.IdCategoriaNavigation != null ? x.IdCategoriaNavigation.Nombre : null,
                Unidad = x.IdUnidadMedidaNavigation != null ? x.IdUnidadMedidaNavigation.Nombre : null,
                UnidadNegocio = x.IdUnidadNegocioNavigation != null ? x.IdUnidadNegocioNavigation.Nombre : null,
                x.Rendimiento,
                x.CostoInsumos,
                x.CostoSubRecetas,
                x.CostoUnitario,
                x.CostoPorcion
            }).FirstOrDefaultAsync();
            if (cab == null) return NotFound();

            var insumos = await _db.RecetasInsumos.AsNoTracking()
                .Where(x => x.IdReceta == id)
                .Select(x => new RecDetLinea
                {
                    Sku = x.IdInsumoNavigation.Sku,
                    Nombre = x.IdInsumoNavigation.Descripcion,
                    Unidad = x.IdInsumoNavigation.IdUnidadMedidaNavigation.Nombre,
                    Cantidad = x.Cantidad,
                    CostoUnitario = x.CostoUnitario,
                    SubTotal = x.SubTotal
                }).ToListAsync();

            var directas = await _db.RecetasSubRecetas.AsNoTracking()
                .Where(x => x.IdReceta == id)
                .Select(x => new { x.IdSubReceta, x.Cantidad, x.CostoUnitario, SubTotal = x.SubTotal ?? 0m })
                .ToListAsync();

            // Árbol de subrecetas (una subreceta puede llevar otras): se baja por niveles, con tope por si hubiera un ciclo
            var ids = new HashSet<int>(directas.Select(d => d.IdSubReceta));
            var enlaces = new List<(int Padre, int Hija, decimal Cantidad, decimal Costo, decimal SubTotal)>();
            var frontera = ids.ToList();
            for (var nivel = 0; nivel < 10 && frontera.Count > 0; nivel++)
            {
                var actuales = frontera;
                var hijos = await _db.SubRecetasSubRecetas.AsNoTracking()
                    .Where(x => actuales.Contains(x.IdSubRecetaPadre))
                    .Select(x => new { x.IdSubRecetaPadre, x.IdSubRecetaHija, x.Cantidad, x.CostoUnitario, x.Subtotal })
                    .ToListAsync();
                enlaces.AddRange(hijos.Select(h => (h.IdSubRecetaPadre, h.IdSubRecetaHija, h.Cantidad, h.CostoUnitario, h.Subtotal)));
                frontera = hijos.Select(h => h.IdSubRecetaHija).Where(ids.Add).ToList();
            }

            var idsLista = ids.ToList();
            var infoSubs = idsLista.Count == 0
                ? new Dictionary<int, RecDetSub>()
                : (await _db.SubRecetas.AsNoTracking()
                    .Where(s => idsLista.Contains(s.Id))
                    .Select(s => new RecDetSub
                    {
                        Id = s.Id,
                        Sku = s.Sku,
                        Nombre = s.Descripcion,
                        Unidad = s.IdUnidadMedidaNavigation.Nombre,
                        Rinde = s.Rendimiento,
                        CostoUnitarioSub = s.CostoUnitario
                    }).ToListAsync()).ToDictionary(s => s.Id);

            var insumosSub = idsLista.Count == 0
                ? new Dictionary<int, List<RecDetLinea>>()
                : (await _db.SubRecetasInsumos.AsNoTracking()
                    .Where(x => idsLista.Contains(x.IdSubReceta))
                    .Select(x => new
                    {
                        x.IdSubReceta,
                        L = new RecDetLinea
                        {
                            Sku = x.IdInsumoNavigation.Sku,
                            Nombre = x.IdInsumoNavigation.Descripcion,
                            Unidad = x.IdInsumoNavigation.IdUnidadMedidaNavigation.Nombre,
                            Cantidad = x.Cantidad,
                            CostoUnitario = x.CostoUnitario,
                            SubTotal = x.SubTotal
                        }
                    }).ToListAsync())
                    .GroupBy(x => x.IdSubReceta)
                    .ToDictionary(g => g.Key, g => g.Select(x => x.L).ToList());

            var hijosPorPadre = enlaces.ToLookup(e => e.Padre);

            RecDetSub? Armar(int idSub, decimal cantidad, decimal costo, decimal subTotal, HashSet<int> camino)
            {
                if (!infoSubs.TryGetValue(idSub, out var baseSub)) return null;
                var nodo = new RecDetSub
                {
                    Id = baseSub.Id,
                    Sku = baseSub.Sku,
                    Nombre = baseSub.Nombre,
                    Unidad = baseSub.Unidad,
                    Rinde = baseSub.Rinde,
                    CostoUnitarioSub = baseSub.CostoUnitarioSub,
                    Cantidad = cantidad,
                    CostoUnitario = costo,
                    SubTotal = subTotal,
                    Insumos = insumosSub.TryGetValue(idSub, out var li) ? li.OrderBy(l => l.Nombre).ToList() : new()
                };
                if (!camino.Add(idSub)) { nodo.Ciclo = true; return nodo; }
                foreach (var e in hijosPorPadre[idSub].OrderBy(lk => infoSubs.TryGetValue(lk.Hija, out var hs) ? hs.Nombre : ""))
                {
                    var hijo = Armar(e.Hija, e.Cantidad, e.Costo, e.SubTotal, camino);
                    if (hijo != null) nodo.Subrecetas.Add(hijo);
                }
                camino.Remove(idSub);
                return nodo;
            }

            var subrecetas = directas
                .Select(d => Armar(d.IdSubReceta, d.Cantidad, d.CostoUnitario, d.SubTotal, new HashSet<int>()))
                .Where(n => n != null)
                .OrderBy(n => n!.Nombre)
                .ToList();

            return Ok(new
            {
                cab.Id,
                cab.Sku,
                cab.Descripcion,
                cab.Categoria,
                cab.Unidad,
                cab.UnidadNegocio,
                cab.Rendimiento,
                cab.CostoInsumos,
                cab.CostoSubRecetas,
                cab.CostoUnitario,
                cab.CostoPorcion,
                Insumos = insumos.OrderBy(i => i.Nombre).ToList(),
                Subrecetas = subrecetas
            });
        }

        private sealed class RecDetLinea
        {
            public string? Sku { get; set; }
            public string? Nombre { get; set; }
            public string? Unidad { get; set; }
            public decimal Cantidad { get; set; }
            public decimal CostoUnitario { get; set; }
            public decimal SubTotal { get; set; }
        }

        private sealed class RecDetSub
        {
            public int Id { get; set; }
            public string? Sku { get; set; }
            public string? Nombre { get; set; }
            public string? Unidad { get; set; }
            public decimal? Rinde { get; set; }
            /// <summary>Costo unitario actual de la subreceta (no el que quedó en la línea).</summary>
            public decimal? CostoUnitarioSub { get; set; }
            public decimal Cantidad { get; set; }
            public decimal CostoUnitario { get; set; }
            public decimal SubTotal { get; set; }
            public bool Ciclo { get; set; }
            public List<RecDetLinea> Insumos { get; set; } = new();
            public List<RecDetSub> Subrecetas { get; set; } = new();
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
