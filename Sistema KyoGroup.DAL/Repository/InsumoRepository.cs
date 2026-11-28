using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Common;
using SistemaKyoGroup.DAL.Grid;
using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.DAL;

namespace SistemaKyoGroup.DAL.Repository
{
    public class InsumoRepository : IInsumoRepository<Insumo>
    {

        private readonly SistemaKyoGroupContext _dbcontext;

        public InsumoRepository(SistemaKyoGroupContext context)
        {
            _dbcontext = context;
        }

        public async Task<bool> Insertar(Insumo model)
        {
            await using var tx = await _dbcontext.Database.BeginTransactionAsync();
            try
            {
                // Normalización básica
                model.Id = 0;
                model.Descripcion = model.Descripcion?.Trim();
                model.Sku = model.Sku?.Trim();

                // En INSERT: NO tocar "modifica"
                model.IdUsuarioModifica = null;
                model.FechaModifica = null;

                // --- 1) Copiamos y normalizamos hijos EN MEMORIA (aún fuera del contexto) ---
                // Unidades de negocio (puede venir duplicado desde UI)
                var unidadesNegocio = (model.InsumosUnidadesNegocios ?? new List<InsumosUnidadesNegocio>())
                    .GroupBy(x => x.IdUnidadNegocio)
                    .Select(g => new InsumosUnidadesNegocio
                    {
                        Id = 0,
                        IdUnidadNegocio = g.Key
                        // si tenés más campos opcionales, mapéalos aquí
                    })
                    .ToList();

                // Proveedores (puede asociarse varias veces en distintos lados: deduplicamos por par clave)
                var Proveedores = (model.InsumosProveedores ?? new List<InsumosProveedor>())
                    .GroupBy(p => new { p.IdProveedor, p.IdListaProveedor })
                    .Select(g =>
                    {
                        var p = g.First();
                        return new InsumosProveedor
                        {
                            Id = 0,
                            IdProveedor = p.IdProveedor,
                            IdListaProveedor = p.IdListaProveedor,
                            // mapear otros campos NO clave si aplican (ej.: Precio, Moneda, etc.)
                            // Precio = p.Precio
                        };
                    })
                    .ToList();

                // MUY IMPORTANTE: quitar las colecciones antes de adjuntar el padre,
                // para que EF NO intente trackear el grafo y luego "severe" relaciones.
                model.InsumosUnidadesNegocios = null;
                model.InsumosProveedores = null;

                // --- 2) Insert del principal ---
                _dbcontext.Insumos.Add(model);

                // Aseguramos que "modifica" siga nulo
                var e = _dbcontext.Entry(model);
                e.Property(nameof(Insumo.IdUsuarioModifica)).CurrentValue = null;
                e.Property(nameof(Insumo.FechaModifica)).CurrentValue = null;

                await _dbcontext.SaveChangesAsync(); // ← ya tenemos model.Id

                // --- 3) Insert de hijos (ya con Id del padre) ---
                if (unidadesNegocio.Count > 0)
                {
                    foreach (var un in unidadesNegocio)
                    {
                        un.Id = 0;
                        un.IdInsumo = model.Id;
                    }
                    _dbcontext.InsumosUnidadesNegocios.AddRange(unidadesNegocio);
                }

                if (Proveedores.Count > 0)
                {
                    foreach (var pr in Proveedores)
                    {
                        pr.Id = 0;
                        pr.IdInsumo = model.Id;
                    }
                    _dbcontext.InsumosProveedores.AddRange(Proveedores);
                }

                if (model.ActualizarPresentacion)
                    await UpsertPresentacion(model.Id, model.Presentacion);

                var uid = model.IdUsuarioRegistra ?? 0;
                if (uid > 0)
                {
                    var nombre = await EntidadHistorialHelper.NombreUsuarioAsync(_dbcontext, uid);
                    var catNom = await EntidadHistorialHelper.NombreFkAsync(_dbcontext, "CategoriaInsumo", model.IdCategoria);
                    var umNom = await EntidadHistorialHelper.NombreFkAsync(_dbcontext, "UnidadMedida", model.IdUnidadMedida);
                    EntidadHistorialHelper.Agregar(
                        _dbcontext, EntidadHistorialHelper.Insumo, model.Id,
                        EntidadHistorialHelper.AccionCreacion,
                        $"Alta de insumo \"{model.Descripcion}\"",
                        $"SKU: {model.Sku}. Categoría: {catNom}. UM: {umNom}. Proveedores: {Proveedores.Count}. UN: {unidadesNegocio.Count}.",
                        uid, nombre);
                }

                await _dbcontext.SaveChangesAsync();
                await tx.CommitAsync();
                return true;
            }
            catch
            {
                await tx.RollbackAsync();
                throw; // que el Controller traduzca con tu DbErrorHelper
            }
        }



        public async Task<bool> Actualizar(Insumo model)
        {
            await using var tx = await _dbcontext.Database.BeginTransactionAsync();
            try
            {
                var insumoExistente = await _dbcontext.Insumos
                    .Include(i => i.InsumosUnidadesNegocios)
                    .Include(i => i.InsumosProveedores)
                    .FirstOrDefaultAsync(i => i.Id == model.Id);

                if (insumoExistente == null) return false;

                var catAntes = await EntidadHistorialHelper.NombreFkAsync(_dbcontext, "CategoriaInsumo", insumoExistente.IdCategoria);
                var tipoAntes = await EntidadHistorialHelper.NombreFkAsync(_dbcontext, "TipoInsumo", insumoExistente.IdTipo);
                var umAntes = await EntidadHistorialHelper.NombreFkAsync(_dbcontext, "UnidadMedida", insumoExistente.IdUnidadMedida);
                var unAntes = await EntidadHistorialHelper.NombresFkListaAsync(
                    _dbcontext, "UnidadNegocio", insumoExistente.InsumosUnidadesNegocios.Select(u => u.IdUnidadNegocio));

                var presAntes = await _dbcontext.InsumosFichas.AsNoTracking()
                    .Where(f => f.IdInsumo == model.Id)
                    .Select(f => f.Presentacion)
                    .FirstOrDefaultAsync();

                var antes = EntidadHistorialHelper.Snapshot(
                    ("Descripción", insumoExistente.Descripcion),
                    ("SKU", insumoExistente.Sku),
                    ("Categoría", catAntes),
                    ("UM", umAntes),
                    ("Orden", insumoExistente.Orden?.ToString()),
                    ("Tipo", tipoAntes),
                    ("Activo", insumoExistente.Activo ? "Sí" : "No"),
                    ("Tipo rendimiento", InsumoRendimiento.Etiqueta((TipoRendimientoInsumo)insumoExistente.TipoRendimiento)),
                    ("Rendimiento", insumoExistente.Rendimiento.ToString("0.####")),
                    ("Presentación", presAntes),
                    ("Proveedores", insumoExistente.InsumosProveedores.Count),
                    ("UN", unAntes));

                var entry = _dbcontext.Entry(insumoExistente);
                entry.CurrentValues.SetValues(model);

                var pUsr = entry.Property(nameof(Insumo.IdUsuarioRegistra));
                var pUsrFecha = entry.Property(nameof(Insumo.FechaRegistra));
                pUsr.CurrentValue = pUsr.OriginalValue; pUsr.IsModified = false;
                pUsrFecha.CurrentValue = pUsrFecha.OriginalValue; pUsrFecha.IsModified = false;

                // Unidades
                var nuevosUn = model.InsumosUnidadesNegocios ?? new List<InsumosUnidadesNegocio>();
                var setUn = nuevosUn.Select(x => x.IdUnidadNegocio).ToHashSet();
                var aEliminarUn = insumoExistente.InsumosUnidadesNegocios.Where(x => !setUn.Contains(x.IdUnidadNegocio)).ToList();
                _dbcontext.InsumosUnidadesNegocios.RemoveRange(aEliminarUn);
                foreach (var un in nuevosUn)
                    if (!insumoExistente.InsumosUnidadesNegocios.Any(x => x.IdUnidadNegocio == un.IdUnidadNegocio))
                    { un.Id = 0; un.IdInsumo = model.Id; _dbcontext.InsumosUnidadesNegocios.Add(un); }

                // Proveedores
                var nuevosProv = model.InsumosProveedores ?? new List<InsumosProveedor>();
                var setLp = nuevosProv.Select(x => x.IdListaProveedor).ToHashSet();
                var aEliminarProv = insumoExistente.InsumosProveedores.Where(x => !setLp.Contains(x.IdListaProveedor)).ToList();
                _dbcontext.InsumosProveedores.RemoveRange(aEliminarProv);
                foreach (var pr in nuevosProv)
                    if (!insumoExistente.InsumosProveedores.Any(x => x.IdListaProveedor == pr.IdListaProveedor))
                    { pr.Id = 0; pr.IdInsumo = model.Id; _dbcontext.InsumosProveedores.Add(pr); }

                var catDespues = await EntidadHistorialHelper.NombreFkAsync(_dbcontext, "CategoriaInsumo", insumoExistente.IdCategoria);
                var tipoDespues = await EntidadHistorialHelper.NombreFkAsync(_dbcontext, "TipoInsumo", insumoExistente.IdTipo);
                var umDespues = await EntidadHistorialHelper.NombreFkAsync(_dbcontext, "UnidadMedida", insumoExistente.IdUnidadMedida);
                var unDespues = await EntidadHistorialHelper.NombresFkListaAsync(_dbcontext, "UnidadNegocio", setUn);

                if (model.ActualizarPresentacion)
                    await UpsertPresentacion(model.Id, model.Presentacion);

                var despues = EntidadHistorialHelper.Snapshot(
                    ("Descripción", insumoExistente.Descripcion),
                    ("SKU", insumoExistente.Sku),
                    ("Categoría", catDespues),
                    ("UM", umDespues),
                    ("Orden", insumoExistente.Orden?.ToString()),
                    ("Tipo", tipoDespues),
                    ("Activo", insumoExistente.Activo ? "Sí" : "No"),
                    ("Tipo rendimiento", InsumoRendimiento.Etiqueta((TipoRendimientoInsumo)insumoExistente.TipoRendimiento)),
                    ("Rendimiento", insumoExistente.Rendimiento.ToString("0.####")),
                    ("Presentación", model.ActualizarPresentacion ? model.Presentacion : presAntes),
                    ("Proveedores", setLp.Count),
                    ("UN", unDespues));

                var uid = model.IdUsuarioModifica ?? insumoExistente.IdUsuarioRegistra ?? 0;
                if (uid > 0)
                {
                    var nombre = await EntidadHistorialHelper.NombreUsuarioAsync(_dbcontext, uid);
                    EntidadHistorialHelper.AgregarSiCambio(
                        _dbcontext, EntidadHistorialHelper.Insumo, model.Id,
                        $"insumo \"{insumoExistente.Descripcion}\"", antes, despues, uid, nombre);
                }

                await _dbcontext.SaveChangesAsync();
                await tx.CommitAsync();
                return true;
            }
            catch
            {
                await tx.RollbackAsync();
                throw; // <-- dejamos que lo maneje el controller
            }
        }

        public async Task<DeleteResult> Eliminar(int id, bool cascade = false)
        {
            await using var tx = await _dbcontext.Database.BeginTransactionAsync();
            try
            {
                var model = await _dbcontext.Insumos.FirstOrDefaultAsync(c => c.Id == id);
                if (model == null) return DeleteResult.NotFound("el insumo");

                var nRecetas = await _dbcontext.RecetasInsumos.CountAsync(x => x.IdInsumo == id);
                var nSub = await _dbcontext.SubRecetasInsumos.CountAsync(x => x.IdInsumo == id);
                var nCompras = await _dbcontext.ComprasInsumos.CountAsync(x => x.IdInsumo == id);
                var nOc = await _dbcontext.OrdenesComprasInsumos.CountAsync(x => x.IdInsumo == id);
                var nProv = await _dbcontext.InsumosProveedores.CountAsync(x => x.IdInsumo == id);
                var nHist = await _dbcontext.InsumosCostoHistoriales.CountAsync(x => x.IdInsumo == id);
                var nUn = await _dbcontext.InsumosUnidadesNegocios.CountAsync(x => x.IdInsumo == id);

                var deps = new List<DeleteDependencia>();
                if (nRecetas > 0) deps.Add(new DeleteDependencia { Entidad = "Recetas", Cantidad = nRecetas, Detalle = "Líneas de insumos en recetas", Cascadeable = true });
                if (nSub > 0) deps.Add(new DeleteDependencia { Entidad = "SubRecetas", Cantidad = nSub, Detalle = "Líneas de insumos en subrecetas", Cascadeable = true });
                if (nCompras > 0) deps.Add(new DeleteDependencia { Entidad = "Compras", Cantidad = nCompras, Detalle = "Líneas de detalle en compras", Cascadeable = true });
                if (nOc > 0) deps.Add(new DeleteDependencia { Entidad = "Órdenes de compra", Cantidad = nOc, Detalle = "Líneas de detalle en OC", Cascadeable = true });
                if (nProv > 0) deps.Add(new DeleteDependencia { Entidad = "Listas de proveedores", Cantidad = nProv, Detalle = "Vínculos con listas de precios", Cascadeable = true });
                if (nHist > 0) deps.Add(new DeleteDependencia { Entidad = "Historial de costos", Cantidad = nHist, Detalle = "Registros de historial de costo", Cascadeable = true });

                // UN propias se borran siempre; no hace falta listarlas como bloqueo
                var bloqueantes = deps.Where(d => d.Cascadeable).ToList();
                if (!cascade && bloqueantes.Count > 0)
                {
                    return DeleteResult.Relacion(
                        "No se puede eliminar el insumo porque está asociado a otros registros.",
                        bloqueantes,
                        cascadeDisponible: true);
                }

                if (cascade || nUn > 0 || nProv > 0 || nHist > 0 || nRecetas > 0 || nSub > 0 || nCompras > 0 || nOc > 0)
                {
                    if (nRecetas > 0) _dbcontext.RecetasInsumos.RemoveRange(await _dbcontext.RecetasInsumos.Where(x => x.IdInsumo == id).ToListAsync());
                    if (nSub > 0) _dbcontext.SubRecetasInsumos.RemoveRange(await _dbcontext.SubRecetasInsumos.Where(x => x.IdInsumo == id).ToListAsync());
                    if (nCompras > 0) _dbcontext.ComprasInsumos.RemoveRange(await _dbcontext.ComprasInsumos.Where(x => x.IdInsumo == id).ToListAsync());
                    if (nOc > 0) _dbcontext.OrdenesComprasInsumos.RemoveRange(await _dbcontext.OrdenesComprasInsumos.Where(x => x.IdInsumo == id).ToListAsync());
                    if (nProv > 0) _dbcontext.InsumosProveedores.RemoveRange(await _dbcontext.InsumosProveedores.Where(x => x.IdInsumo == id).ToListAsync());
                    if (nHist > 0) _dbcontext.InsumosCostoHistoriales.RemoveRange(await _dbcontext.InsumosCostoHistoriales.Where(x => x.IdInsumo == id).ToListAsync());
                    if (nUn > 0) _dbcontext.InsumosUnidadesNegocios.RemoveRange(await _dbcontext.InsumosUnidadesNegocios.Where(x => x.IdInsumo == id).ToListAsync());
                }

                var fichas = await _dbcontext.InsumosFichas.Where(f => f.IdInsumo == id).ToListAsync();
                if (fichas.Count > 0) _dbcontext.InsumosFichas.RemoveRange(fichas);

                await StockItemDeleteHelper.QuitarItemAsync(_dbcontext, StockTipoItem.Insumo, id);

                var uid = model.IdUsuarioModifica ?? model.IdUsuarioRegistra ?? 0;
                var desc = model.Descripcion;
                _dbcontext.Insumos.Remove(model);
                if (uid > 0)
                {
                    var nombre = await EntidadHistorialHelper.NombreUsuarioAsync(_dbcontext, uid);
                    EntidadHistorialHelper.Agregar(
                        _dbcontext, EntidadHistorialHelper.Insumo, id,
                        EntidadHistorialHelper.AccionEliminacion,
                        cascade
                            ? $"Eliminación en cascada de insumo \"{desc}\""
                            : $"Eliminación de insumo \"{desc}\"",
                        null, uid, nombre);
                }
                await _dbcontext.SaveChangesAsync();
                await tx.CommitAsync();
                return DeleteResult.Success(
                    cascade && bloqueantes.Count > 0
                        ? "Insumo y vínculos asociados eliminados correctamente."
                        : "Insumo eliminado correctamente.");
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return DeleteResult.Error(
                    "Error al eliminar el insumo: " + (ex.InnerException?.Message ?? ex.Message));
            }
        }


        public async Task<Insumo> Obtener(int id)
        {
            return await _dbcontext.Insumos
                .Include(x => x.InsumosProveedores)
                    .ThenInclude(p => p.IdListaProveedorNavigation) // <-- FALTABA ESTO
                        .ThenInclude(lp => lp.IdProveedorNavigation) // <-- OPCIONAL si querés también el nombre del proveedor
                .Include(x => x.InsumosUnidadesNegocios)
                    .ThenInclude(x => x.IdUnidadNegocioNavigation)
                .Include(x => x.IdCategoriaNavigation)
                .Include(x => x.IdTipoNavigation)
                .Include(x => x.IdUnidadMedidaNavigation)
                .Include(p => p.IdUsuarioRegistraNavigation)
                        .Include(p => p.IdUsuarioModificaNavigation)
                .FirstOrDefaultAsync(x => x.Id == id);
        }


        public async Task<IQueryable<Insumo>> ObtenerTodos()
        {
            IQueryable<Insumo> query = _dbcontext.Insumos
                .AsNoTracking()
                .AsSplitQuery()
                .Include(x => x.InsumosProveedores)
                    .ThenInclude(p => p.IdListaProveedorNavigation)
                        .ThenInclude(lp => lp.IdProveedorNavigation)
                .Include(x => x.InsumosUnidadesNegocios)
                    .ThenInclude(x => x.IdUnidadNegocioNavigation)
                .Include(x => x.IdCategoriaNavigation)
                .Include(p => p.IdUsuarioRegistraNavigation)
                .Include(p => p.IdUsuarioModificaNavigation)
                .Include(x => x.IdUnidadMedidaNavigation);

            return await Task.FromResult(query.PorOrden());
        }

        public async Task<Insumo?> BuscarDuplicado(string sku, string descripcion, int idExcluir)
        {
            var s = (sku ?? "").Trim().ToUpperInvariant();
            var d = (descripcion ?? "").Trim().ToUpperInvariant();

            return await _dbcontext.Insumos.AsNoTracking()
                .FirstOrDefaultAsync(i => i.Id != idExcluir &&
                    (i.Sku.ToUpper() == s || i.Descripcion.ToUpper() == d));
        }

        public async Task<IQueryable<Insumo>> ObtenerPorProveedor(int idProveedor)
        {
            var query = _dbcontext.Insumos
                .Include(x => x.InsumosProveedores)
                    .ThenInclude(p => p.IdListaProveedorNavigation)
                        .ThenInclude(lp => lp.IdProveedorNavigation)
                .Include(x => x.IdCategoriaNavigation)
                .Include(x => x.IdUnidadMedidaNavigation)
                .Include(p => p.IdUsuarioRegistraNavigation)
                        .Include(p => p.IdUsuarioModificaNavigation)
                .Where(c => c.InsumosProveedores.Any(p =>
                    p.IdProveedor == idProveedor ||
                    (p.IdListaProveedorNavigation != null &&
                     p.IdListaProveedorNavigation.IdProveedor == idProveedor)));

            return await Task.FromResult(query.PorOrden());
        }

        public async Task<IQueryable<Insumo>> ObtenerPorUnidadNegocio(int idUnidadNegocio)
        {
            IQueryable<Insumo> query = _dbcontext.Insumos
                .AsNoTracking()
                .AsSplitQuery()
                .Include(x => x.InsumosProveedores)
                    .ThenInclude(p => p.IdListaProveedorNavigation)
                        .ThenInclude(lp => lp.IdProveedorNavigation)
                .Include(x => x.InsumosUnidadesNegocios)
                    .ThenInclude(un => un.IdUnidadNegocioNavigation)
                .Include(x => x.IdCategoriaNavigation)
                .Include(x => x.IdUnidadMedidaNavigation)
                .Include(p => p.IdUsuarioRegistraNavigation)
                        .Include(p => p.IdUsuarioModificaNavigation);

            return await Task.FromResult(FiltrarPorUnidadNegocio(query, idUnidadNegocio).PorOrden());
        }

        public async Task<IQueryable<Insumo>> ObtenerPorUnidadYProveedor(int idUnidadNegocio, int idProveedor)
        {
            var query =
                _dbcontext.Insumos
                .AsNoTracking()
                .AsSplitQuery()
                .Include(x => x.InsumosUnidadesNegocios)
                    .ThenInclude(un => un.IdUnidadNegocioNavigation)
                .Include(x => x.InsumosProveedores)
                    .ThenInclude(p => p.IdListaProveedorNavigation)
                        .ThenInclude(lp => lp.IdProveedorNavigation)
                .Include(x => x.IdCategoriaNavigation)
                .Include(x => x.IdUnidadMedidaNavigation)
                .Include(x => x.IdUsuarioRegistraNavigation)
                .Include(x => x.IdUsuarioModificaNavigation)
                .Where(ins =>
                    // condición 1: pertenece a la UN seleccionada
                    ins.InsumosUnidadesNegocios.Any(un => un.IdUnidadNegocio == idUnidadNegocio)
                    &&
                    // condición 2: vinculado al proveedor (con o sin precio en lista)
                    ins.InsumosProveedores.Any(p =>
                        p.IdProveedor == idProveedor ||
                        (p.IdListaProveedorNavigation != null &&
                         p.IdListaProveedorNavigation.IdProveedor == idProveedor)
                    )
                );

            return await Task.FromResult(query.PorOrden());
        }

        public async Task<(int Total, int SinProveedor)> ObtenerKpis(int idUnidadNegocio)
        {
            var baseQuery = FiltrarPorUnidadNegocio(_dbcontext.Insumos.AsNoTracking(), idUnidadNegocio);

            var total = await baseQuery.CountAsync();
            var sinProveedor = await baseQuery.CountAsync(i => !i.InsumosProveedores.Any());
            return (total, sinProveedor);
        }

        public async Task<GridResult<InsumoListaItem>> ListarPaginado(int idUnidadNegocio, GridQuery q)
        {
            var baseQuery = FiltrarPorUnidadNegocio(_dbcontext.Insumos.AsNoTracking(), idUnidadNegocio);

            var total = await baseQuery.CountAsync();
            var filteredQuery = ApplyInsumoFilters(baseQuery, q);
            var filtered = await filteredQuery.CountAsync();
            filteredQuery = ApplyInsumoSort(filteredQuery, q.OrderColumn, q.OrderDesc);

            var pageIds = await filteredQuery.Paginar(q.Skip, q.Take).Select(i => i.Id).ToListAsync();
            if (pageIds.Count == 0)
                return new GridResult<InsumoListaItem> { Total = total, Filtered = filtered };

            var raw = await _dbcontext.Insumos.AsNoTracking()
                .Where(x => pageIds.Contains(x.Id))
                .Select(x => new InsumoListaItem
                {
                    Id = x.Id,
                    Descripcion = x.Descripcion,
                    Sku = x.Sku,
                    IdCategoria = x.IdCategoria,
                    IdUnidadMedida = x.IdUnidadMedida,
                    FechaActualizacion = x.FechaActualizacion,
                    Categoria = x.IdCategoriaNavigation != null ? x.IdCategoriaNavigation.Nombre : "",
                    UnidadMedida = x.IdUnidadMedidaNavigation != null ? x.IdUnidadMedidaNavigation.Nombre : "",
                    Orden = x.Orden,
                    IdTipo = x.IdTipo,
                    Tipo = x.IdTipoNavigation != null ? x.IdTipoNavigation.Nombre : null,
                    Activo = x.Activo,
                    CodRubro = x.CodRubro,
                    CodProducto = x.CodProducto,
                    StockDely = x.StockDely,
                    StockSalon = x.StockSalon,
                    IvaPorc = x.IvaPorc,
                    Rendimiento = x.Rendimiento,
                    TipoRendimiento = x.TipoRendimiento,
                    Presentacion = x.Ficha != null ? x.Ficha.Presentacion : null,
                    UnidadesNegocio = x.InsumosUnidadesNegocios
                        .Select(u => u.IdUnidadNegocioNavigation != null ? u.IdUnidadNegocioNavigation.Nombre ?? "" : "")
                        .ToList(),
                    CantidadProveedores = x.InsumosProveedores.Count(),
                    ProveedorDestacado = x.InsumosProveedores
                        .Where(p => p.IdListaProveedorNavigation != null && p.IdListaProveedorNavigation.IdProveedorNavigation != null)
                        .OrderBy(p => p.IdListaProveedorNavigation!.CostoUnitario)
                        .Select(p => p.IdListaProveedorNavigation!.IdProveedorNavigation!.Nombre ?? "")
                        .FirstOrDefault() ?? "",
                    CostoUnitario = x.InsumosProveedores
                        .Where(p => p.IdListaProveedorNavigation != null && p.IdListaProveedorNavigation.IdProveedorNavigation != null)
                        .OrderBy(p => p.IdListaProveedorNavigation!.CostoUnitario)
                        .Select(p => p.IdListaProveedorNavigation!.CostoUnitario)
                        .FirstOrDefault(),
                    IdProveedorLista = x.InsumosProveedores
                        .Where(p => p.IdListaProveedorNavigation != null && p.IdListaProveedorNavigation.IdProveedorNavigation != null)
                        .OrderBy(p => p.IdListaProveedorNavigation!.CostoUnitario)
                        .Select(p => p.IdListaProveedorNavigation!.Id)
                        .FirstOrDefault(),
                    IdUsuarioRegistra = x.IdUsuarioRegistra ?? 0,
                    FechaRegistra = x.FechaRegistra ?? default,
                    IdUsuarioModifica = x.IdUsuarioModifica,
                    FechaModifica = x.FechaModifica,
                    UsuarioRegistra = x.IdUsuarioRegistraNavigation != null ? x.IdUsuarioRegistraNavigation.Usuario : null,
                    UsuarioModifica = x.IdUsuarioModificaNavigation != null ? x.IdUsuarioModificaNavigation.Usuario : null
                })
                .ToListAsync();

            var byId = raw.ToDictionary(x => x.Id);
            var items = pageIds.Where(id => byId.ContainsKey(id)).Select(id => byId[id]).ToList();
            return new GridResult<InsumoListaItem> { Total = total, Filtered = filtered, Items = items };
        }

        /// <summary>-1 es Todos: no exige fila en Insumos_UnidadesNegocio.</summary>
        private static IQueryable<Insumo> FiltrarPorUnidadNegocio(IQueryable<Insumo> query, int idUnidadNegocio)
        {
            if (idUnidadNegocio == -1)
                return query;

            return query.Where(c => c.InsumosUnidadesNegocios.Any(un => un.IdUnidadNegocio == idUnidadNegocio));
        }

        private static IQueryable<Insumo> ApplyInsumoFilters(IQueryable<Insumo> query, GridQuery q)
        {
            if (!string.IsNullOrWhiteSpace(q.Search))
            {
                var s = q.Search.Trim().ToLower();
                query = query.Where(i =>
                    i.Descripcion.ToLower().Contains(s) ||
                    i.Sku.ToLower().Contains(s) ||
                    (i.IdTipoNavigation != null && i.IdTipoNavigation.Nombre.ToLower().Contains(s)) ||
                    (i.CodRubro != null && i.CodRubro.ToLower().Contains(s)) ||
                    (i.CodProducto != null && i.CodProducto.ToLower().Contains(s)) ||
                    (i.Ficha != null && i.Ficha.Presentacion != null && i.Ficha.Presentacion.ToLower().Contains(s)) ||
                    (i.IdCategoriaNavigation != null && i.IdCategoriaNavigation.Nombre.ToLower().Contains(s)) ||
                    (i.IdUnidadMedidaNavigation != null && i.IdUnidadMedidaNavigation.Nombre.ToLower().Contains(s)));
            }

            foreach (var (col, val) in q.ColumnSearches)
            {
                if (string.IsNullOrWhiteSpace(val)) continue;
                var v = val.Trim();
                var vl = v.ToLower();
                switch (col)
                {
                    case 2:
                        if (int.TryParse(v, out var orden))
                            query = query.Where(i => i.Orden == orden);
                        break;
                    case 3:
                        query = query.Where(i => i.Descripcion.ToLower().Contains(vl));
                        break;
                    case 4:
                        query = query.Where(i => i.Sku.ToLower().Contains(vl));
                        break;
                    case 5:
                        query = query.Where(i => i.Ficha != null && i.Ficha.Presentacion != null &&
                            i.Ficha.Presentacion.ToLower().Contains(vl));
                        break;
                    case 6:
                        query = query.Where(i => i.IdUnidadMedidaNavigation != null &&
                            i.IdUnidadMedidaNavigation.Nombre.ToLower().Contains(vl));
                        break;
                    case 7:
                        query = query.Where(i => i.IdTipoNavigation != null && i.IdTipoNavigation.Nombre.ToLower().Contains(vl));
                        break;
                    case 8:
                        query = query.Where(i => i.IdCategoriaNavigation != null &&
                            i.IdCategoriaNavigation.Nombre.ToLower().Contains(vl));
                        break;
                    case 9:
                        query = FiltrarSiNo(query, vl, true);
                        break;
                    case 10:
                        query = query.Where(i => i.CodRubro != null && i.CodRubro.ToLower().Contains(vl));
                        break;
                    case 11:
                        query = query.Where(i => i.CodProducto != null && i.CodProducto.ToLower().Contains(vl));
                        break;
                    case 12:
                        query = FiltrarSiNo(query, vl, false);
                        break;
                    case 13:
                        query = FiltrarSiNoSalon(query, vl);
                        break;
                    case 15:
                        if (decimal.TryParse(v.Replace(',', '.'), System.Globalization.NumberStyles.Any,
                                System.Globalization.CultureInfo.InvariantCulture, out var rendFiltro))
                            query = query.Where(i => i.Rendimiento == rendFiltro);
                        break;
                    case 18:
                        query = query.Where(i => i.InsumosProveedores.Any(p =>
                            p.IdListaProveedorNavigation != null &&
                            p.IdListaProveedorNavigation.IdProveedorNavigation != null &&
                            p.IdListaProveedorNavigation.IdProveedorNavigation.Nombre.ToLower().Contains(vl)));
                        break;
                    case 20:
                        // Asociado: "1" = con proveedores, "0" = sin proveedores
                        if (vl is "1" or "si" or "sí" or "s" or "true")
                            query = query.Where(i => i.InsumosProveedores.Any());
                        else if (vl is "0" or "no" or "n" or "false")
                            query = query.Where(i => !i.InsumosProveedores.Any());
                        break;
                }
            }

            return query;
        }

        private static IQueryable<Insumo> FiltrarSiNo(IQueryable<Insumo> query, string vl, bool activo)
        {
            var si = vl is "si" or "sí" or "s" or "1" or "true";
            var no = vl is "no" or "n" or "0" or "false";
            if (!si && !no) return query;
            if (activo)
                return si ? query.Where(i => i.Activo) : query.Where(i => !i.Activo);
            return si ? query.Where(i => i.StockDely == true) : query.Where(i => i.StockDely == false);
        }

        private static IQueryable<Insumo> FiltrarSiNoSalon(IQueryable<Insumo> query, string vl)
        {
            var si = vl is "si" or "sí" or "s" or "1" or "true";
            var no = vl is "no" or "n" or "0" or "false";
            if (si) return query.Where(i => i.StockSalon == true);
            if (no) return query.Where(i => i.StockSalon == false);
            return query;
        }

        private static IOrderedQueryable<Insumo> OrdenNullsLast(IQueryable<Insumo> query, bool desc)
        {
            var keyed = query.OrderBy(i => i.Orden.HasValue ? 0 : 1);
            return desc
                ? keyed.ThenByDescending(i => i.Orden).ThenBy(i => i.Descripcion)
                : keyed.ThenBy(i => i.Orden).ThenBy(i => i.Descripcion);
        }

        private static IQueryable<Insumo> ApplyInsumoSort(IQueryable<Insumo> query, int orderColumn, bool desc)
        {
            return orderColumn switch
            {
                1 => desc ? query.OrderByDescending(i => i.Id) : query.OrderBy(i => i.Id),
                2 => OrdenNullsLast(query, desc),
                3 => desc ? query.OrderByDescending(i => i.Descripcion) : query.OrderBy(i => i.Descripcion),
                4 => desc ? query.OrderByDescending(i => i.Sku) : query.OrderBy(i => i.Sku),
                5 => desc
                    ? query.OrderByDescending(i => i.Ficha != null ? i.Ficha.Presentacion : "")
                    : query.OrderBy(i => i.Ficha != null ? i.Ficha.Presentacion : ""),
                6 => desc ? query.OrderByDescending(i => i.IdUnidadMedidaNavigation!.Nombre) : query.OrderBy(i => i.IdUnidadMedidaNavigation!.Nombre),
                7 => desc
                    ? query.OrderByDescending(i => i.IdTipoNavigation != null ? i.IdTipoNavigation.Nombre : "")
                    : query.OrderBy(i => i.IdTipoNavigation != null ? i.IdTipoNavigation.Nombre : ""),
                8 => desc ? query.OrderByDescending(i => i.IdCategoriaNavigation!.Nombre) : query.OrderBy(i => i.IdCategoriaNavigation!.Nombre),
                9 => desc ? query.OrderByDescending(i => i.Activo) : query.OrderBy(i => i.Activo),
                10 => desc ? query.OrderByDescending(i => i.CodRubro) : query.OrderBy(i => i.CodRubro),
                11 => desc ? query.OrderByDescending(i => i.CodProducto) : query.OrderBy(i => i.CodProducto),
                12 => desc ? query.OrderByDescending(i => i.StockDely) : query.OrderBy(i => i.StockDely),
                13 => desc ? query.OrderByDescending(i => i.StockSalon) : query.OrderBy(i => i.StockSalon),
                14 => desc ? query.OrderByDescending(i => i.IvaPorc) : query.OrderBy(i => i.IvaPorc),
                15 => desc ? query.OrderByDescending(i => i.Rendimiento) : query.OrderBy(i => i.Rendimiento),
                17 => desc ? query.OrderByDescending(i => i.FechaActualizacion) : query.OrderBy(i => i.FechaActualizacion),
                _ => OrdenNullsLast(query, false)
            };
        }

        public async Task<string?> GuardarImportacion(IReadOnlyList<InsumoImportado> altas, IReadOnlyList<InsumoImportado> actualizaciones, int? userId)
        {
            altas ??= Array.Empty<InsumoImportado>();
            actualizaciones ??= Array.Empty<InsumoImportado>();
            if (altas.Count == 0 && actualizaciones.Count == 0)
                return "No hay insumos para importar.";

            await using var tx = await _dbcontext.Database.BeginTransactionAsync();
            try
            {
                var uid = userId.GetValueOrDefault();
                var nombreUser = uid > 0 ? await EntidadHistorialHelper.NombreUsuarioAsync(_dbcontext, uid) : null;
                var ahora = DateTime.Now;

                if (actualizaciones.Count > 0)
                {
                    var ids = actualizaciones.Select(p => p.Insumo.Id).Distinct().ToList();
                    var existentes = await _dbcontext.Insumos.Where(p => ids.Contains(p.Id)).ToListAsync();
                    var porId = existentes.ToDictionary(p => p.Id);
                    foreach (var item in actualizaciones)
                    {
                        var model = item.Insumo;
                        if (model.IdCategoria <= 0 || model.IdUnidadMedida <= 0)
                            return "Hay una actualización sin rubro o sin unidad.";
                        if (!porId.TryGetValue(model.Id, out var existente))
                            return $"No se encontró el insumo #{model.Id} para actualizar.";

                        CopiarImportado(existente, model);
                        existente.FechaActualizacion = ahora;
                        existente.FechaModifica = ahora;
                        if (uid > 0) existente.IdUsuarioModifica = uid;
                        if (item.TocarPresentacion)
                            await UpsertPresentacion(existente.Id, item.Presentacion);
                    }
                }

                foreach (var item in altas)
                {
                    var alta = item.Insumo;
                    if (string.IsNullOrWhiteSpace(alta.Descripcion) || string.IsNullOrWhiteSpace(alta.Sku))
                        return "Hay un alta sin producto o sin código.";
                    if (alta.IdCategoria <= 0 || alta.IdUnidadMedida <= 0)
                        return "Hay un alta sin rubro o sin unidad.";
                    alta.Id = 0;
                    alta.Descripcion = alta.Descripcion.Trim();
                    alta.Sku = alta.Sku.Trim();
                    alta.FechaActualizacion = ahora;
                    alta.FechaRegistra = ahora;
                    alta.IdUsuarioRegistra = uid > 0 ? uid : 1;
                    alta.IdUsuarioModifica = null;
                    alta.FechaModifica = null;
                    alta.Ficha = null;
                    alta.InsumosProveedores = new List<InsumosProveedor>();
                    alta.InsumosUnidadesNegocios = new List<InsumosUnidadesNegocio>();
                    _dbcontext.Insumos.Add(alta);
                }

                await _dbcontext.SaveChangesAsync();

                foreach (var item in altas)
                {
                    if (item.TocarPresentacion)
                        await UpsertPresentacion(item.Insumo.Id, item.Presentacion);
                    if (uid > 0)
                    {
                        EntidadHistorialHelper.Agregar(
                            _dbcontext, EntidadHistorialHelper.Insumo, item.Insumo.Id,
                            EntidadHistorialHelper.AccionCreacion,
                            $"Alta de insumo \"{item.Insumo.Descripcion}\" por importación Excel",
                            $"SKU: {item.Insumo.Sku}.",
                            uid, nombreUser);
                    }
                }

                if (uid > 0 && actualizaciones.Count > 0)
                {
                    foreach (var item in actualizaciones)
                    {
                        EntidadHistorialHelper.Agregar(
                            _dbcontext, EntidadHistorialHelper.Insumo, item.Insumo.Id,
                            EntidadHistorialHelper.AccionModificacion,
                            $"Actualización de insumo \"{item.Insumo.Descripcion}\" por importación Excel",
                            $"SKU: {item.Insumo.Sku}.",
                            uid, nombreUser);
                    }
                }

                await _dbcontext.SaveChangesAsync();
                await tx.CommitAsync();
                return null;
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return "No se pudo importar los insumos: " + (ex.InnerException?.Message ?? ex.Message);
            }
        }

        private static void CopiarImportado(Insumo destino, Insumo origen)
        {
            destino.Descripcion = origen.Descripcion?.Trim() ?? destino.Descripcion;
            destino.Sku = origen.Sku?.Trim() ?? destino.Sku;
            destino.IdCategoria = origen.IdCategoria;
            destino.IdUnidadMedida = origen.IdUnidadMedida;
            destino.Orden = origen.Orden;
            destino.IdTipo = origen.IdTipo;
            destino.Activo = origen.Activo;
            destino.CodRubro = origen.CodRubro;
            destino.CodProducto = origen.CodProducto;
            destino.StockDely = origen.StockDely;
            destino.StockSalon = origen.StockSalon;
            destino.IvaPorc = origen.IvaPorc;
            if (origen.Rendimiento > 0)
                destino.Rendimiento = origen.Rendimiento;
            destino.TipoRendimiento = origen.TipoRendimiento;
        }

        private async Task UpsertPresentacion(int idInsumo, string? presentacion)
        {
            var texto = string.IsNullOrWhiteSpace(presentacion) ? null : presentacion.Trim();
            var ficha = await _dbcontext.InsumosFichas.FirstOrDefaultAsync(f => f.IdInsumo == idInsumo);
            if (ficha == null)
            {
                if (texto == null) return;
                _dbcontext.InsumosFichas.Add(new InsumoFicha { IdInsumo = idInsumo, Presentacion = texto });
                return;
            }
            ficha.Presentacion = texto;
        }

    }
}
