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

        /// <summary>
        /// Detalle para la fila desplegable del listado: insumos y subrecetas hijas (árbol).
        /// Misma forma que /Recetas/Detalle para reutilizar el panel (rd-*).
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Detalle(int id)
        {
            if (id <= 0) return NotFound();

            var visibles = await _SubRecetasService.ObtenerTodosUnidadNegocio(-1, User.GetUserId() ?? 0);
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

            var insumos = await _db.SubRecetasInsumos.AsNoTracking()
                .Where(x => x.IdSubReceta == id)
                .Select(x => new SubDetLinea
                {
                    Sku = x.IdInsumoNavigation.Sku,
                    Nombre = x.IdInsumoNavigation.Descripcion,
                    Unidad = x.IdInsumoNavigation.IdUnidadMedidaNavigation.Nombre,
                    Cantidad = x.Cantidad,
                    CostoUnitario = x.CostoUnitario,
                    SubTotal = x.SubTotal
                }).ToListAsync();

            var directas = await _db.SubRecetasSubRecetas.AsNoTracking()
                .Where(x => x.IdSubRecetaPadre == id)
                .Select(x => new { x.IdSubRecetaHija, x.Cantidad, x.CostoUnitario, SubTotal = x.Subtotal })
                .ToListAsync();

            var ids = new HashSet<int>(directas.Select(d => d.IdSubRecetaHija));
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
                ? new Dictionary<int, SubDetSub>()
                : (await _db.SubRecetas.AsNoTracking()
                    .Where(s => idsLista.Contains(s.Id))
                    .Select(s => new SubDetSub
                    {
                        Id = s.Id,
                        Sku = s.Sku,
                        Nombre = s.Descripcion,
                        Unidad = s.IdUnidadMedidaNavigation.Nombre,
                        Rinde = s.Rendimiento,
                        CostoUnitarioSub = s.CostoUnitario
                    }).ToListAsync()).ToDictionary(s => s.Id);

            var insumosSub = idsLista.Count == 0
                ? new Dictionary<int, List<SubDetLinea>>()
                : (await _db.SubRecetasInsumos.AsNoTracking()
                    .Where(x => idsLista.Contains(x.IdSubReceta))
                    .Select(x => new
                    {
                        x.IdSubReceta,
                        L = new SubDetLinea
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

            SubDetSub? Armar(int idSub, decimal cantidad, decimal costo, decimal subTotal, HashSet<int> camino)
            {
                if (!infoSubs.TryGetValue(idSub, out var baseSub)) return null;
                var nodo = new SubDetSub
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
                .Select(d => Armar(d.IdSubRecetaHija, d.Cantidad, d.CostoUnitario, d.SubTotal, new HashSet<int> { id }))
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

        private sealed class SubDetLinea
        {
            public string? Sku { get; set; }
            public string? Nombre { get; set; }
            public string? Unidad { get; set; }
            public decimal Cantidad { get; set; }
            public decimal CostoUnitario { get; set; }
            public decimal SubTotal { get; set; }
        }

        private sealed class SubDetSub
        {
            public int Id { get; set; }
            public string? Sku { get; set; }
            public string? Nombre { get; set; }
            public string? Unidad { get; set; }
            public decimal? Rinde { get; set; }
            public decimal? CostoUnitarioSub { get; set; }
            public decimal Cantidad { get; set; }
            public decimal CostoUnitario { get; set; }
            public decimal SubTotal { get; set; }
            public bool Ciclo { get; set; }
            public List<SubDetLinea> Insumos { get; set; } = new();
            public List<SubDetSub> Subrecetas { get; set; } = new();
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
