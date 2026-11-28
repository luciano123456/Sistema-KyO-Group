using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.Application.Extensions;
using SistemaKyoGroup.Application.Helpers;
using SistemaKyoGroup.Application.Models;
using SistemaKyoGroup.Application.Models.ViewModels;
using SistemaKyoGroup.BLL.Common;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.DAL.Grid;
using SistemaKyoGroup.Models;
using System.Diagnostics;
using System.Linq;

namespace SistemaKyoGroup.Application.Controllers
{
    [Authorize]
    public class InsumosController : Controller
    {
        private readonly IInsumoService _InsumosService;
        private readonly IStockService _stock;
        private readonly IInsumosCategoriaService _categorias;
        private readonly IInsumosTipoService _tipos;
        private readonly IUnidadesMedidaService _unidades;
        private readonly SistemaKyoGroupContext _db;

        public InsumosController(
            IInsumoService InsumosService,
            IStockService stock,
            IInsumosCategoriaService categorias,
            IInsumosTipoService tipos,
            IUnidadesMedidaService unidades,
            SistemaKyoGroupContext db)
        {
            _InsumosService = InsumosService;
            _stock = stock;
            _categorias = categorias;
            _tipos = tipos;
            _unidades = unidades;
            _db = db;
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
                var insumos = await _InsumosService.ObtenerPorUnidadNegocio(IdUnidadNegocio);

                var lista = insumos
                    .ToList()
                    .Select(c =>
                    {
                        var proveedoresConPrecio = c.InsumosProveedores
                            .Where(p => p.IdListaProveedorNavigation != null
                                        && p.IdListaProveedorNavigation.IdProveedorNavigation != null
                                        && p.IdListaProveedorNavigation.CostoUnitario > 0)
                            .OrderBy(p => p.IdListaProveedorNavigation.CostoUnitario)
                            .ToList();

                        var proveedorMasBarato = proveedoresConPrecio.FirstOrDefault();

                        return new VMInsumo
                        {
                            Id = c.Id,
                            Descripcion = c.Descripcion,
                            Sku = c.Sku,
                            IdCategoria = c.IdCategoria,
                            IdUnidadMedida = c.IdUnidadMedida,
                            FechaActualizacion = c.FechaActualizacion,
                            Categoria = c.IdCategoriaNavigation?.Nombre ?? "",
                            UnidadMedida = c.IdUnidadMedidaNavigation?.Nombre ?? "",
                            UnidadesNegocio = c.InsumosUnidadesNegocios
                                .Select(u => u.IdUnidadNegocioNavigation?.Nombre ?? "")
                                .ToList(),
                            ProveedorDestacado = proveedorMasBarato?.IdListaProveedorNavigation?.IdProveedorNavigation?.Nombre ?? "",
                            CostoUnitario = proveedorMasBarato?.IdListaProveedorNavigation?.CostoUnitario ?? 0,
                            PrecioLista = proveedorMasBarato?.IdListaProveedorNavigation?.CostoUnitario ?? 0,
                            CantidadProveedores = proveedoresConPrecio.Count,
                            IdProveedorLista = proveedorMasBarato?.IdListaProveedorNavigation?.Id ?? 0,
                            IdUsuarioRegistra = (int)c.IdUsuarioRegistra,
                            FechaRegistra = (DateTime)c.FechaRegistra,
                            IdUsuarioModifica = c.IdUsuarioModifica,
                            FechaModifica = c.FechaModifica,
                            UsuarioRegistra = c.IdUsuarioRegistraNavigation != null ? c.IdUsuarioRegistraNavigation.Usuario : null,
                            UsuarioModifica = c.IdUsuarioModificaNavigation != null ? c.IdUsuarioModificaNavigation.Usuario : null
                        };
                    })
                    // Recetas/SubRecetas: solo insumos con proveedor y precio > 0
                    .Where(x => x.CostoUnitario > 0 && x.IdProveedorLista > 0)
                    .ToList();

                return Ok(lista);
            }
            catch (Exception ex)
            {
                return Ok(null);
            }
        }

        [HttpGet]
        public async Task<IActionResult> ListaPaginada(int IdUnidadNegocio = -1)
        {
            try
            {
                var draw = DataTablesRequestHelper.GetDraw(Request);
                var grid = DataTablesRequestHelper.Parse(Request);
                var result = await _InsumosService.ListarPaginado(IdUnidadNegocio, grid);
                var data = result.Items.Select(c => new VMInsumo
                {
                    Id = c.Id,
                    Descripcion = c.Descripcion,
                    Sku = c.Sku,
                    IdCategoria = c.IdCategoria,
                    IdUnidadMedida = c.IdUnidadMedida,
                    FechaActualizacion = c.FechaActualizacion,
                    Categoria = c.Categoria,
                    UnidadMedida = c.UnidadMedida,
                    Orden = c.Orden,
                    Tipo = c.Tipo,
                    Activo = c.Activo,
                    CodRubro = c.CodRubro,
                    CodProducto = c.CodProducto,
                    StockDely = c.StockDely,
                    StockSalon = c.StockSalon,
                    IvaPorc = c.IvaPorc,
                    Rendimiento = c.Rendimiento <= 0 ? 1m : c.Rendimiento,
                    TipoRendimiento = c.TipoRendimiento,
                    Presentacion = c.Presentacion,
                    UnidadesNegocio = c.UnidadesNegocio,
                    ProveedorDestacado = c.ProveedorDestacado,
                    CostoUnitario = c.CostoUnitario,
                    PrecioLista = c.CostoUnitario,
                    CantidadProveedores = c.CantidadProveedores,
                    IdProveedorLista = c.IdProveedorLista,
                    IdUsuarioRegistra = c.IdUsuarioRegistra,
                    FechaRegistra = c.FechaRegistra,
                    IdUsuarioModifica = c.IdUsuarioModifica,
                    FechaModifica = c.FechaModifica,
                    UsuarioRegistra = c.UsuarioRegistra,
                    UsuarioModifica = c.UsuarioModifica
                }).ToList();
                var saldos = await _stock.SaldosMapa(StockTipoItem.Insumo, data.Select(x => x.Id));
                StockListaHelper.Aplicar(data, saldos, x => x.Id, (x, s) =>
                {
                    x.Stock = s.Stock;
                    x.StockMinimo = s.Minimo;
                    x.StockAlerta = s.Alerta;
                });
                return Ok(new
                {
                    draw,
                    recordsTotal = result.Total,
                    recordsFiltered = result.Filtered,
                    data
                });
            }
            catch
            {
                return Ok(new { draw = 0, recordsTotal = 0, recordsFiltered = 0, data = Array.Empty<VMInsumo>() });
            }
        }

        [HttpGet]
        public async Task<IActionResult> Kpis(int IdUnidadNegocio = -1)
        {
            var (total, sinProveedor) = await _InsumosService.ObtenerKpis(IdUnidadNegocio);
            return Ok(new { total, sinProveedor });
        }

        [HttpGet]
        public async Task<IActionResult> ListaPorUnidadNegocio(int IdUnidadNegocio)
        {
            try
            {
                var insumos = await _InsumosService.ObtenerPorUnidadNegocio(IdUnidadNegocio);

                var lista = insumos
                    .ToList()
                    .Select(c =>
                    {
                        // proveedor más barato disponible para el insumo
                        var proveedorMasBarato = c.InsumosProveedores
                            .Where(p => p.IdListaProveedorNavigation != null &&
                                        p.IdListaProveedorNavigation.IdProveedorNavigation != null)
                            .OrderBy(p => p.IdListaProveedorNavigation.CostoUnitario)
                            .FirstOrDefault();

                        return new VMInsumo
                        {
                            Id = c.Id,
                            Descripcion = c.Descripcion,
                            Sku = c.Sku,
                            IdCategoria = c.IdCategoria,
                            IdUnidadMedida = c.IdUnidadMedida,
                            FechaActualizacion = c.FechaActualizacion,
                            Categoria = c.IdCategoriaNavigation?.Nombre ?? "",
                            UnidadMedida = c.IdUnidadMedidaNavigation?.Nombre ?? "",
                            UnidadesNegocio = c.InsumosUnidadesNegocios
                                .Select(un => un.IdUnidadNegocioNavigation?.Nombre ?? "")
                                .ToList(),
                            ProveedorDestacado = proveedorMasBarato?.IdListaProveedorNavigation?.IdProveedorNavigation?.Nombre ?? "",
                            CostoUnitario = proveedorMasBarato?.IdListaProveedorNavigation?.CostoUnitario ?? 0,
                            PrecioLista = proveedorMasBarato?.IdListaProveedorNavigation?.CostoUnitario ?? 0,
                            CantidadProveedores = c.InsumosProveedores?.Count ?? 0,
                            IdProveedorLista = proveedorMasBarato?.IdListaProveedorNavigation?.Id ?? 0
                        };
                    })
                    .ToList();

                return Ok(lista);
            }
            catch (Exception ex)
            {
                return Ok(null);
            }
        }

        [HttpGet]
        public async Task<IActionResult> ListaPorProveedor(int IdProveedor)
        {
            try
            {
                var insumos = await _InsumosService.ObtenerPorProveedor(IdProveedor);

                var lista = insumos
                                 .ToList() // <-- importante
                                 .Select(c =>
                                 {
                                     var proveedorActual = c.InsumosProveedores
                                         .Where(p =>
                                             p.IdProveedor == IdProveedor ||
                                             (p.IdListaProveedorNavigation != null &&
                                              p.IdListaProveedorNavigation.IdProveedor == IdProveedor))
                                         .OrderBy(p => p.IdListaProveedorNavigation?.CostoUnitario ?? 0)
                                         .FirstOrDefault();

                                     return new VMInsumo
                                     {
                                         Id = c.Id,
                                         Descripcion = c.Descripcion,
                                         Sku = c.Sku,
                                         IdCategoria = c.IdCategoria,
                                         IdUnidadMedida = c.IdUnidadMedida,
                                         FechaActualizacion = c.FechaActualizacion,
                                         Categoria = c.IdCategoriaNavigation?.Nombre ?? "",
                                         UnidadMedida = c.IdUnidadMedidaNavigation?.Nombre ?? "",
                                         ProveedorDestacado = proveedorActual?.IdListaProveedorNavigation?.IdProveedorNavigation?.Nombre ?? "",
                                         CostoUnitario = proveedorActual?.IdListaProveedorNavigation?.CostoUnitario ?? 0,
                                         PrecioLista = proveedorActual?.IdListaProveedorNavigation?.CostoUnitario ?? 0,
                                         CantidadProveedores = c.InsumosProveedores?.Count ?? 0,
                                         IdProveedorLista = proveedorActual?.IdListaProveedorNavigation?.Id ?? proveedorActual?.IdListaProveedor ?? 0
                                     };
                                 })
                                 .ToList();
                return Ok(lista);
            }
            catch (Exception ex)
            {
                return Ok(null);
            }
        }


        [HttpGet]
        public async Task<IActionResult> ListaPorUnidadYProveedor(int IdUnidadNegocio, int IdProveedor)
        {
            try
            {
                var insumos = await _InsumosService.ObtenerPorUnidadYProveedor(IdUnidadNegocio, IdProveedor);

                // OC / compras: todos los vinculados al proveedor, con o sin precio (> 0)
                var lista = insumos
                    .ToList()
                    .Select(c =>
                    {
                        var proveedorActual = c.InsumosProveedores
                            .Where(p =>
                                p.IdProveedor == IdProveedor ||
                                (p.IdListaProveedorNavigation != null &&
                                 p.IdListaProveedorNavigation.IdProveedor == IdProveedor)
                            )
                            .OrderByDescending(p => p.IdListaProveedorNavigation?.CostoUnitario ?? 0)
                            .FirstOrDefault();

                        return new VMInsumo
                        {
                            Id = c.Id,
                            Descripcion = c.Descripcion,
                            Sku = c.Sku,
                            Categoria = c.IdCategoriaNavigation?.Nombre ?? "",
                            UnidadMedida = c.IdUnidadMedidaNavigation?.Nombre ?? "",
                            CostoUnitario = proveedorActual?.IdListaProveedorNavigation?.CostoUnitario ?? 0,
                            PrecioLista = proveedorActual?.IdListaProveedorNavigation?.CostoUnitario ?? 0,
                            CantidadProveedores = 1,
                            IdProveedorLista = proveedorActual?.IdListaProveedorNavigation?.Id ?? proveedorActual?.IdListaProveedor ?? 0
                        };
                    })
                    .ToList();

                return Ok(lista);
            }
            catch
            {
                return Ok(null);
            }
        }



        [HttpPost]
        public async Task<IActionResult> Insertar([FromBody] VMInsumo model)
        {
            try
            {
                var userId = User.GetUserId();

                var dup = await _InsumosService.BuscarDuplicado(model.Sku ?? "", model.Descripcion ?? "", 0);
                if (dup != null)
                {
                    return Ok(new
                    {
                        valor = false,
                        tipo = "duplicado",
                        idReferencia = dup.Id,
                        mensaje = $"Ya existe un insumo con el mismo SKU o descripción: {dup.Descripcion}."
                    });
                }

                var entidad = new Insumo
                {
                    Descripcion = model.Descripcion?.Trim(),
                    Sku = model.Sku?.Trim(),
                    IdUnidadMedida = model.IdUnidadMedida,
                    IdCategoria = model.IdCategoria,
                    Orden = model.Orden,
                    IdTipo = model.IdTipo > 0 ? model.IdTipo : null,
                    Activo = model.Activo,
                    CodRubro = Limpiar(model.CodRubro),
                    CodProducto = Limpiar(model.CodProducto),
                    StockDely = model.StockDely,
                    StockSalon = model.StockSalon,
                    IvaPorc = model.IvaPorc,
                    Presentacion = model.Presentacion,
                    ActualizarPresentacion = true,
                    IdUsuarioRegistra = userId ?? model.IdUsuarioRegistra,
                    FechaRegistra = DateTime.Now,
                    FechaActualizacion = DateTime.Now,
                    InsumosUnidadesNegocios = model.InsumosUnidadesNegocios?.Select(x => new InsumosUnidadesNegocio { IdUnidadNegocio = x.IdUnidadNegocio }).ToList(),
                    InsumosProveedores = model.InsumosProveedores?.Select(x => new InsumosProveedor { IdProveedor = x.IdProveedor, IdListaProveedor = x.IdListaProveedor }).ToList()
                };
                AsignarRendimiento(entidad, model.TipoRendimiento, model.Rendimiento);

                var ok = await _InsumosService.Insertar(entidad);
                return Ok(new { valor = ok, mensaje = ok ? "Insumo registrado correctamente" : "No se pudo registrar el insumo" });
            }
            catch (Exception ex)
            {
                var msg = DbErrorHelper.FriendlyMessage(ex, "insumo");
                return Ok(new { valor = false, mensaje = msg });
            }
        }

        [HttpPut]
        public async Task<IActionResult> Actualizar([FromBody] VMInsumo model)
        {
            try
            {
                var userId = User.GetUserId();

                var dup = await _InsumosService.BuscarDuplicado(model.Sku ?? "", model.Descripcion ?? "", model.Id);
                if (dup != null)
                {
                    return Ok(new
                    {
                        valor = false,
                        tipo = "duplicado",
                        idReferencia = dup.Id,
                        mensaje = $"Ya existe otro insumo con el mismo SKU o descripción: {dup.Descripcion}."
                    });
                }

                var entidad = new Insumo
                {
                    Id = model.Id,
                    Descripcion = model.Descripcion?.Trim(),
                    Sku = model.Sku?.Trim(),
                    IdUnidadMedida = model.IdUnidadMedida,
                    IdCategoria = model.IdCategoria,
                    Orden = model.Orden,
                    IdTipo = model.IdTipo > 0 ? model.IdTipo : null,
                    Activo = model.Activo,
                    CodRubro = Limpiar(model.CodRubro),
                    CodProducto = Limpiar(model.CodProducto),
                    StockDely = model.StockDely,
                    StockSalon = model.StockSalon,
                    IvaPorc = model.IvaPorc,
                    Presentacion = model.Presentacion,
                    ActualizarPresentacion = true,
                    IdUsuarioModifica = userId,
                    FechaModifica = DateTime.Now,
                    FechaActualizacion = DateTime.Now,
                    InsumosUnidadesNegocios = model.InsumosUnidadesNegocios?.Select(x => new InsumosUnidadesNegocio { IdUnidadNegocio = x.IdUnidadNegocio }).ToList(),
                    InsumosProveedores = model.InsumosProveedores?.Select(x => new InsumosProveedor { IdProveedor = x.IdProveedor, IdListaProveedor = x.IdListaProveedor }).ToList()
                };
                AsignarRendimiento(entidad, model.TipoRendimiento, model.Rendimiento);

                var ok = await _InsumosService.Actualizar(entidad);
                return Ok(new { valor = ok, mensaje = ok ? "Insumo modificado correctamente" : "No se pudo modificar el insumo" });
            }
            catch (Exception ex)
            {
                var msg = DbErrorHelper.FriendlyMessage(ex, "insumo");
                return Ok(new { valor = false, mensaje = msg });
            }
        }

        [HttpDelete]
        public async Task<IActionResult> Eliminar(int id, bool cascade = false)
        {
            var sr = await DeleteOperationHelper.ExecuteDeleteAsync(
                c => _InsumosService.Eliminar(id, c),
                "el insumo",
                cascade,
                id);
            return Ok(sr.ToEliminarJson());
        }


        [HttpGet]
        public async Task<IActionResult> EditarInfo(int id)
        {
            try
            {
                var insumo = await _InsumosService.Obtener(id);
                if (insumo == null) return NotFound();
                var presentacion = await _db.InsumosFichas.AsNoTracking()
                    .Where(f => f.IdInsumo == id)
                    .Select(f => f.Presentacion)
                    .FirstOrDefaultAsync();

                return Ok(new
                {
                    Id = insumo.Id,
                    Sku = insumo.Sku,
                    Descripcion = insumo.Descripcion,
                    IdCategoria = insumo.IdCategoria,
                    IdUnidadMedida = insumo.IdUnidadMedida,
                    Orden = insumo.Orden,
                    IdTipo = insumo.IdTipo,
                    Tipo = insumo.IdTipoNavigation?.Nombre,
                    Activo = insumo.Activo,
                    CodRubro = insumo.CodRubro,
                    CodProducto = insumo.CodProducto,
                    StockDely = insumo.StockDely,
                    StockSalon = insumo.StockSalon,
                    IvaPorc = insumo.IvaPorc,
                    Rendimiento = insumo.Rendimiento <= 0 ? 1m : insumo.Rendimiento,
                    TipoRendimiento = insumo.TipoRendimiento,
                    Presentacion = presentacion,
                    FechaActualizacion = insumo.FechaActualizacion,
                    IdUsuarioRegistra = insumo.IdUsuarioRegistra,
                    FechaRegistra = insumo.FechaRegistra,
                    IdUsuarioModifica = insumo.IdUsuarioModifica,
                    FechaModifica = insumo.FechaModifica,
                    UsuarioRegistra = insumo.IdUsuarioRegistraNavigation?.Usuario,
                    UsuarioModifica = insumo.IdUsuarioModificaNavigation?.Usuario,
                    InsumosProveedores = (insumo.InsumosProveedores ?? Enumerable.Empty<InsumosProveedor>())
                        .Select(p => new
                        {
                            p.Id,
                            p.IdProveedor,
                            p.IdInsumo,
                            p.IdListaProveedor
                        }).ToList(),
                    InsumosUnidadesNegocios = (insumo.InsumosUnidadesNegocios ?? Enumerable.Empty<InsumosUnidadesNegocio>())
                        .Select(u => new { u.IdUnidadNegocio })
                        .ToList()
                });
            }
            catch (Exception ex)
            {
                return Ok(new { valor = false, mensaje = DbErrorHelper.FriendlyMessage(ex, "insumo") });
            }
        }

        [HttpGet]
        public IActionResult DescargarMaqueta()
        {
            var bytes = InsumosExcelParser.CrearMaqueta();
            return File(
                bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "maqueta-insumos.xlsx");
        }

        [HttpPost]
        [RequestSizeLimit(30_000_000)]
        public async Task<IActionResult> PrevisualizarImportacion(IFormFile? archivo)
        {
            var plan = await AnalizarImportacion(archivo, null, null);
            return Ok(plan.Preview);
        }

        [HttpPost]
        [RequestSizeLimit(30_000_000)]
        public async Task<IActionResult> RevalidarImportacion([FromForm] IFormFile? archivo, [FromForm] string? filas, [FromForm] string? excluir)
        {
            filas = CampoForm(filas, "filas");
            excluir = CampoForm(excluir, "excluir");
            if (!InsumosImportador.TryLeerEdiciones(filas, out var ediciones, out var errorEdicion))
            {
                return Ok(new VMInsumoImportacion
                {
                    Ok = false,
                    Error = errorEdicion,
                    Confirmacion = errorEdicion ?? ""
                });
            }
            if (!InsumosImportador.TryLeerExclusiones(excluir, out var excluidas, out var errorExcluir))
            {
                return Ok(new VMInsumoImportacion
                {
                    Ok = false,
                    Error = errorExcluir,
                    Confirmacion = errorExcluir ?? ""
                });
            }

            var plan = await AnalizarImportacion(archivo, ediciones, excluidas);
            return Ok(plan.Preview);
        }

        [HttpPost]
        [RequestSizeLimit(30_000_000)]
        public async Task<IActionResult> ImportarExcel([FromForm] IFormFile? archivo, [FromForm] bool crearCatalogosFaltantes = false, [FromForm] string? filas = null, [FromForm] string? excluir = null)
        {
            filas = CampoForm(filas, "filas");
            excluir = CampoForm(excluir, "excluir");
            if (!InsumosImportador.TryLeerEdiciones(filas, out var ediciones, out var errorEdicion))
                return Ok(new { valor = false, mensaje = errorEdicion });
            if (!InsumosImportador.TryLeerExclusiones(excluir, out var excluidas, out var errorExcluir))
                return Ok(new { valor = false, mensaje = errorExcluir });

            var plan = await AnalizarImportacion(archivo, ediciones, excluidas);
            if (!plan.Preview.Ok)
                return Ok(new { valor = false, mensaje = plan.Preview.Error ?? "No se pudo leer el archivo." });

            var faltanRubros = plan.Preview.RubrosFaltantes.Count > 0;
            var faltanUnidades = plan.Preview.UnidadesFaltantes.Count > 0;
            var faltanTipos = plan.Preview.TiposFaltantes.Count > 0;
            if ((faltanRubros || faltanUnidades || faltanTipos) && !crearCatalogosFaltantes)
            {
                return Ok(new
                {
                    valor = false,
                    tipo = "catalogosFaltantes",
                    mensaje = TextoCatalogos(plan.Preview),
                    rubrosFaltantes = plan.Preview.RubrosFaltantes,
                    unidadesFaltantes = plan.Preview.UnidadesFaltantes,
                    tiposFaltantes = plan.Preview.TiposFaltantes
                });
            }

            if ((faltanRubros || faltanUnidades || faltanTipos) && crearCatalogosFaltantes)
            {
                if (faltanRubros)
                    await _categorias.CrearSiNoExisten(plan.Preview.RubrosFaltantes);
                if (faltanUnidades)
                    await _unidades.CrearSiNoExisten(plan.Preview.UnidadesFaltantes);
                if (faltanTipos)
                    await _tipos.CrearSiNoExisten(plan.Preview.TiposFaltantes);
                plan = await AnalizarImportacion(archivo, ediciones, excluidas);
                if (!plan.Preview.Ok)
                    return Ok(new { valor = false, mensaje = plan.Preview.Error ?? "No se pudo leer el archivo." });
                if (plan.Preview.RubrosFaltantes.Count > 0 || plan.Preview.UnidadesFaltantes.Count > 0 || plan.Preview.TiposFaltantes.Count > 0)
                {
                    return Ok(new
                    {
                        valor = false,
                        mensaje = "No se pudieron crear estos datos: " + TextoCatalogos(plan.Preview)
                    });
                }
            }

            if (!plan.Preview.PuedeConfirmar)
                return Ok(new { valor = false, mensaje = plan.Preview.Confirmacion });

            var error = await _InsumosService.GuardarImportacion(plan.Altas, plan.Actualizaciones, User.GetUserId());
            if (error != null)
                return Ok(new { valor = false, mensaje = error });

            var n = plan.Preview.Altas + plan.Preview.Actualizaciones;
            var insumos = n == 1 ? "1 insumo" : $"{n} insumos";
            return Ok(new
            {
                valor = true,
                mensaje = $"Se importaron {insumos}: {plan.Preview.Altas} nuevos y {plan.Preview.Actualizaciones} actualizaciones.",
                altas = plan.Preview.Altas,
                actualizaciones = plan.Preview.Actualizaciones
            });
        }

        private string? CampoForm(string? bound, string key)
        {
            if (!string.IsNullOrWhiteSpace(bound)) return bound;
            if (!Request.HasFormContentType) return bound;
            if (!Request.Form.TryGetValue(key, out var valor)) return bound;
            var texto = valor.ToString();
            return string.IsNullOrWhiteSpace(texto) ? bound : texto;
        }

        private async Task<InsumoImportPlan> AnalizarImportacion(
            IFormFile? archivo,
            IReadOnlyList<VMInsumoImportFila>? ediciones,
            IReadOnlySet<int>? excluir)
        {
            if (archivo == null || archivo.Length == 0)
            {
                return new InsumoImportPlan
                {
                    Preview = new VMInsumoImportacion
                    {
                        Ok = false,
                        Error = "Seleccioná un archivo Excel.",
                        Confirmacion = "Seleccioná un archivo Excel."
                    }
                };
            }

            var nombre = archivo.FileName ?? "";
            if (!nombre.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)
                && !nombre.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase))
            {
                return new InsumoImportPlan
                {
                    Preview = new VMInsumoImportacion
                    {
                        Ok = false,
                        Error = "El archivo tiene que ser .xlsx. Si está en .xls, guardalo como Libro de Excel.",
                        Confirmacion = "El archivo tiene que ser .xlsx."
                    }
                };
            }

            await using var stream = archivo.OpenReadStream();
            var lectura = InsumosExcelParser.Leer(stream);
            InsumosImportador.AplicarEdiciones(lectura, ediciones);
            InsumosImportador.ExcluirFilas(lectura, excluir);
            var existentes = await _db.Insumos.AsNoTracking().ToListAsync();
            var categorias = await _db.InsumosCategorias.AsNoTracking().ToListAsync();
            var unidades = await _db.UnidadesMedida.AsNoTracking().ToListAsync();
            var tipos = await _db.InsumosTipos.AsNoTracking().ToListAsync();
            var presentaciones = await _db.InsumosFichas.AsNoTracking()
                .ToDictionaryAsync(f => f.IdInsumo, f => f.Presentacion);
            var plan = InsumosImportador.Analizar(lectura, existentes, categorias, unidades, tipos, presentaciones);
            InsumosImportador.ConservarEditadas(plan.Preview, ediciones);
            return plan;
        }

        private static string? Limpiar(string? texto)
            => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

        private static void AsignarRendimiento(Insumo entidad, byte tipoRaw, decimal factorRaw)
        {
            var tipo = Enum.IsDefined(typeof(TipoRendimientoInsumo), tipoRaw)
                ? (TipoRendimientoInsumo)tipoRaw
                : TipoRendimientoInsumo.Ninguno;
            var (t, f) = InsumoRendimiento.Normalizar(tipo, factorRaw);
            entidad.TipoRendimiento = (byte)t;
            entidad.Rendimiento = f;
        }

        private static string TextoCatalogos(VMInsumoImportacion p)
        {
            var partes = new List<string>();
            if (p.RubrosFaltantes.Count == 1)
                partes.Add($"El rubro \"{p.RubrosFaltantes[0]}\" no existe");
            else if (p.RubrosFaltantes.Count > 1)
                partes.Add($"Hay {p.RubrosFaltantes.Count} rubros que no existen");
            if (p.UnidadesFaltantes.Count == 1)
                partes.Add($"La unidad \"{p.UnidadesFaltantes[0]}\" no existe");
            else if (p.UnidadesFaltantes.Count > 1)
                partes.Add($"Hay {p.UnidadesFaltantes.Count} unidades que no existen");
            if (p.TiposFaltantes.Count == 1)
                partes.Add($"El tipo \"{p.TiposFaltantes[0]}\" no existe");
            else if (p.TiposFaltantes.Count > 1)
                partes.Add($"Hay {p.TiposFaltantes.Count} tipos que no existen");
            return partes.Count == 0 ? "Faltan datos de catálogo." : string.Join(". ", partes) + ".";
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