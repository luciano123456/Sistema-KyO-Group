using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.DAL.Grid;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Common;

namespace SistemaKyoGroup.DAL.Repository;

public class ProveedoresRepository : IProveedoresRepository<Proveedor>
{
    private readonly SistemaKyoGroupContext _dbcontext;
    private readonly ICompraRepository<Compra> _compraRepo;
    private readonly IOrdenCompraRepository<OrdenesCompra> _ocRepo;

    public ProveedoresRepository(
        SistemaKyoGroupContext context,
        ICompraRepository<Compra> compraRepo,
        IOrdenCompraRepository<OrdenesCompra> ocRepo)
    {
        _dbcontext = context;
        _compraRepo = compraRepo;
        _ocRepo = ocRepo;
    }

    public async Task<bool> Insertar(Proveedor model)
    {
        try
        {
            _dbcontext.Proveedores.Add(model);
            await _dbcontext.SaveChangesAsync();

            var uid = model.IdUsuarioRegistra ?? 0;
            if (uid > 0)
            {
                var nombre = await EntidadHistorialHelper.NombreUsuarioAsync(_dbcontext, uid);
                EntidadHistorialHelper.Agregar(
                    _dbcontext, EntidadHistorialHelper.Proveedor, model.Id,
                    EntidadHistorialHelper.AccionCreacion,
                    $"Alta de proveedor \"{model.Nombre}\"",
                    $"Nombre: {model.Nombre}. Fantasía: {model.Fantasia}. Rubro: {await NombreRubroAsync(model.IdRubro)}. Subrubro: {await NombreSubrubroAsync(model.IdSubrubro)}. CUIT: {model.Cuit}. Tel: {model.Telefono}.",
                    uid, nombre);
                await _dbcontext.SaveChangesAsync();
            }
            return true;
        }
        catch { return false; }
    }

    public async Task<bool> Actualizar(Proveedor model)
    {
        try
        {
            var existente = await _dbcontext.Proveedores.FirstOrDefaultAsync(p => p.Id == model.Id);
            if (existente == null) return false;

            var idRubroAntes = existente.IdRubro;
            var idSubAntes = existente.IdSubrubro;
            var idFormaAntes = existente.IdFormaPago;
            var rubroAntes = await NombreRubroAsync(idRubroAntes);
            var subAntes = await NombreSubrubroAsync(idSubAntes);
            var formaAntes = await NombreFormaPagoAsync(idFormaAntes);
            var antes = SnapshotProveedor(existente, rubroAntes, subAntes, formaAntes);

            existente.Nombre = model.Nombre;
            existente.Fantasia = model.Fantasia;
            existente.Apodo = model.Apodo;
            existente.Ubicacion = model.Ubicacion;
            existente.Telefono = model.Telefono;
            existente.Cbu = model.Cbu;
            existente.Cuit = model.Cuit;
            existente.IdRubro = model.IdRubro;
            existente.IdSubrubro = model.IdSubrubro;
            existente.IdFormaPago = model.IdFormaPago;
            existente.PlazoDias = model.PlazoDias;
            existente.CondicionPago = model.CondicionPago;
            existente.PercepcionIibb = model.PercepcionIibb;
            existente.PercepcionIva = model.PercepcionIva;
            existente.OtrosImpuestos = model.OtrosImpuestos;
            existente.RetencionIibb = model.RetencionIibb;
            existente.RetencionGanancias = model.RetencionGanancias;
            existente.RetencionIva = model.RetencionIva;
            existente.IdUsuarioModifica = model.IdUsuarioModifica;
            existente.FechaModifica = model.FechaModifica ?? DateTime.Now;

            var rubroDespues = existente.IdRubro == idRubroAntes
                ? rubroAntes
                : await NombreRubroAsync(existente.IdRubro);
            var subDespues = existente.IdSubrubro == idSubAntes
                ? subAntes
                : await NombreSubrubroAsync(existente.IdSubrubro);
            var formaDespues = existente.IdFormaPago == idFormaAntes
                ? formaAntes
                : await NombreFormaPagoAsync(existente.IdFormaPago);
            var despues = SnapshotProveedor(existente, rubroDespues, subDespues, formaDespues);

            var uid = model.IdUsuarioModifica ?? existente.IdUsuarioRegistra ?? 0;
            if (uid > 0)
            {
                var nombre = await EntidadHistorialHelper.NombreUsuarioAsync(_dbcontext, uid);
                EntidadHistorialHelper.AgregarSiCambio(
                    _dbcontext, EntidadHistorialHelper.Proveedor, existente.Id,
                    $"proveedor \"{existente.Nombre}\"", antes, despues, uid, nombre);
            }

            await _dbcontext.SaveChangesAsync();
            return true;
        }
        catch { return false; }
    }

    public async Task<DeleteResult> Eliminar(int id, bool cascade = false)
    {
        var nombreProv = "";
        try
        {
            var model = await _dbcontext.Proveedores.FirstOrDefaultAsync(c => c.Id == id);
            if (model == null) return DeleteResult.NotFound("el proveedor");

            var ocIds = await _dbcontext.OrdenesCompras.AsNoTracking()
                .Where(x => x.IdProveedor == id).Select(x => x.Id).ToListAsync();
            var compraIds = await _dbcontext.Compras.AsNoTracking()
                .Where(x => x.IdProveedor == id).Select(x => x.Id).ToListAsync();
            var listaIds = await _dbcontext.ProveedoresInsumosListas.AsNoTracking()
                .Where(x => x.IdProveedor == id).Select(x => x.Id).ToListAsync();
            var nListas = listaIds.Count;
            var nCc = await _dbcontext.ProveedoresCuentaCorrientes.CountAsync(x => x.IdProveedor == id);
            var nPagos = await _dbcontext.ProveedoresPagos.CountAsync(x => x.IdProveedor == id);
            var nVinc = await _dbcontext.InsumosProveedores.CountAsync(x => x.IdProveedor == id);
            var nGastos = await _dbcontext.Gastos.CountAsync(x => x.IdProveedor == id);
            var nHistLista = await _dbcontext.ProveedoresInsumosListaHistoriales.CountAsync(x => x.IdProveedor == id);
            var nPedLin = await ContarLineasPedidoAsync(id, listaIds);

            var deps = new List<DeleteDependencia>();
            if (ocIds.Count > 0)
                deps.Add(new DeleteDependencia { Entidad = "Órdenes de compra", Cantidad = ocIds.Count, Detalle = "OC #" + string.Join(", #", ocIds.Take(8)) + (ocIds.Count > 8 ? "…" : ""), Cascadeable = true });
            if (compraIds.Count > 0)
                deps.Add(new DeleteDependencia { Entidad = "Compras", Cantidad = compraIds.Count, Detalle = "Compras #" + string.Join(", #", compraIds.Take(8)) + (compraIds.Count > 8 ? "…" : ""), Cascadeable = true });
            if (nListas > 0)
                deps.Add(new DeleteDependencia { Entidad = "Listas de precios", Cantidad = nListas, Detalle = "Ítems de lista de precios del proveedor", Cascadeable = true });
            if (nCc > 0)
                deps.Add(new DeleteDependencia { Entidad = "Cuenta corriente", Cantidad = nCc, Detalle = "Movimientos de cuenta corriente", Cascadeable = true });
            if (nPagos > 0)
                deps.Add(new DeleteDependencia { Entidad = "Pagos", Cantidad = nPagos, Detalle = "Pagos registrados al proveedor", Cascadeable = true });
            if (nVinc > 0)
                deps.Add(new DeleteDependencia { Entidad = "Vínculos de insumos", Cantidad = nVinc, Detalle = "Asignaciones insumo↔proveedor", Cascadeable = true });
            if (nGastos > 0)
                deps.Add(new DeleteDependencia { Entidad = "Gastos", Cantidad = nGastos, Detalle = "Se desvincula el proveedor (el gasto y su caja se conservan)", Cascadeable = true });
            if (nHistLista > 0)
                deps.Add(new DeleteDependencia { Entidad = "Historial de listas", Cantidad = nHistLista, Detalle = "Historial de precios de lista", Cascadeable = true });
            if (nPedLin > 0)
                deps.Add(new DeleteDependencia { Entidad = "Líneas de pedidos", Cantidad = nPedLin, Detalle = "Se desvincula el proveedor y la lista (el pedido se conserva)", Cascadeable = true });

            nombreProv = model.Nombre ?? "";
            if (!cascade && deps.Count > 0)
            {
                return DeleteResult.Relacion(
                    $"No se puede eliminar el proveedor \"{nombreProv}\" (#{id}) porque tiene registros asociados.",
                    deps,
                    cascadeDisponible: true);
            }

            if (cascade)
            {
                var pagos = await _dbcontext.ProveedoresPagos.Where(x => x.IdProveedor == id).ToListAsync();
                if (pagos.Count > 0)
                {
                    var pagoIds = pagos.Select(p => p.Id).ToList();
                    var cheques = await _dbcontext.ChequesEmitidos
                        .Where(c => c.IdPago != null && pagoIds.Contains(c.IdPago.Value))
                        .ToListAsync();
                    foreach (var ch in cheques)
                        ch.IdPago = null;

                    var asientos = await _dbcontext.Cajas
                        .Where(c => c.TipoMov == CajaTipoMov.PagoProveedor
                            && c.IdMov != null
                            && pagoIds.Contains(c.IdMov.Value)
                            && !c.Anulado)
                        .ToListAsync();
                    foreach (var a in asientos)
                    {
                        a.Anulado = true;
                        a.MotivoAnula = "Proveedor eliminado";
                        a.FechaAnula = DateTime.Now;
                    }

                    _dbcontext.ProveedoresPagos.RemoveRange(pagos);
                }

                var cc = await _dbcontext.ProveedoresCuentaCorrientes.Where(x => x.IdProveedor == id).ToListAsync();
                if (cc.Count > 0) _dbcontext.ProveedoresCuentaCorrientes.RemoveRange(cc);

                var gastos = await _dbcontext.Gastos.Where(x => x.IdProveedor == id).ToListAsync();
                foreach (var g in gastos)
                    g.IdProveedor = null;

                var histLista = await _dbcontext.ProveedoresInsumosListaHistoriales
                    .Where(x => x.IdProveedor == id).ToListAsync();
                if (histLista.Count > 0)
                    _dbcontext.ProveedoresInsumosListaHistoriales.RemoveRange(histLista);

                await _dbcontext.SaveChangesAsync();

                foreach (var idCompra in compraIds)
                {
                    var (okC, msgC) = await _compraRepo.Eliminar(idCompra);
                    if (!okC) return DeleteResult.Error(msgC ?? $"No se pudo eliminar la compra #{idCompra}.");
                }

                ocIds = await _dbcontext.OrdenesCompras.AsNoTracking()
                    .Where(x => x.IdProveedor == id).Select(x => x.Id).ToListAsync();
                foreach (var idOc in ocIds)
                {
                    var rOc = await _ocRepo.Eliminar(idOc, cascade: true);
                    if (!rOc.Ok) return DeleteResult.Error(rOc.Mensaje ?? $"No se pudo eliminar la OC #{idOc}.");
                }

                await DesvincularLineasPedidoAsync(id, listaIds);

                var vinc = await _dbcontext.InsumosProveedores.Where(x => x.IdProveedor == id).ToListAsync();
                if (vinc.Count > 0) _dbcontext.InsumosProveedores.RemoveRange(vinc);

                var listas = await _dbcontext.ProveedoresInsumosListas.Where(x => x.IdProveedor == id).ToListAsync();
                if (listas.Count > 0)
                {
                    var idsLista = listas.Select(l => l.Id).ToList();
                    var ocDet = await _dbcontext.OrdenesComprasInsumos
                        .Where(x => x.IdProveedorLista.HasValue && idsLista.Contains(x.IdProveedorLista.Value))
                        .ToListAsync();
                    foreach (var d in ocDet) d.IdProveedorLista = null;

                    var cDet = await _dbcontext.ComprasInsumos
                        .Where(x => idsLista.Contains(x.IdProveedorLista))
                        .ToListAsync();
                    if (cDet.Count > 0) _dbcontext.ComprasInsumos.RemoveRange(cDet);

                    _dbcontext.ProveedoresInsumosListas.RemoveRange(listas);
                }
                await _dbcontext.SaveChangesAsync();
            }

            var uid = model.IdUsuarioModifica ?? model.IdUsuarioRegistra ?? 0;
            _dbcontext.Proveedores.Remove(model);
            if (uid > 0)
            {
                var nombre = await EntidadHistorialHelper.NombreUsuarioAsync(_dbcontext, uid);
                EntidadHistorialHelper.Agregar(
                    _dbcontext, EntidadHistorialHelper.Proveedor, id,
                    EntidadHistorialHelper.AccionEliminacion,
                    cascade
                        ? $"Eliminación en cascada de proveedor \"{nombreProv}\""
                        : $"Eliminación de proveedor \"{nombreProv}\"",
                    null, uid, nombre);
            }
            await _dbcontext.SaveChangesAsync();
            return DeleteResult.Success(
                cascade && deps.Count > 0
                    ? "Proveedor y registros asociados eliminados correctamente."
                    : "Proveedor eliminado correctamente.");
        }
        catch (Exception ex)
        {
            var quien = string.IsNullOrWhiteSpace(nombreProv) ? $"#{id}" : $"\"{nombreProv}\" (#{id})";
            return DeleteResult.Error(
                $"No se pudo eliminar el proveedor {quien}: " + (ex.InnerException?.Message ?? ex.Message));
        }
    }

    public async Task<Proveedor> Obtener(int id)
    {
        try
        {
            return await _dbcontext.Proveedores
                .Include(p => p.IdUsuarioRegistraNavigation)
                .Include(p => p.IdUsuarioModificaNavigation)
                .Include(p => p.IdRubroNavigation)
                .Include(p => p.IdSubrubroNavigation)
                .Include(p => p.IdFormaPagoNavigation)
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == id);
        }
        catch { return null; }
    }

    public async Task<IQueryable<Proveedor>> ObtenerTodos()
    {
        try
        {
            IQueryable<Proveedor> query = _dbcontext.Proveedores
                .AsNoTracking()
                .Include(p => p.IdUsuarioRegistraNavigation)
                .Include(p => p.IdUsuarioModificaNavigation)
                .Include(p => p.IdRubroNavigation)
                .Include(p => p.IdSubrubroNavigation)
                .Include(p => p.IdFormaPagoNavigation);
            return await Task.FromResult(query);
        }
        catch { return null; }
    }

    public async Task<Proveedor?> BuscarDuplicado(string nombre, string? cuit, int idExcluir)
    {
        var n = (nombre ?? "").Trim().ToUpperInvariant();
        var c = (cuit ?? "").Trim();

        return await _dbcontext.Proveedores.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id != idExcluir &&
                (p.Nombre.ToUpper() == n || (!string.IsNullOrEmpty(c) && p.Cuit == c)));
    }

    public async Task<string?> GuardarImportacion(IReadOnlyList<Proveedor> altas, IReadOnlyList<Proveedor> actualizaciones, int? userId)
    {
        altas ??= Array.Empty<Proveedor>();
        actualizaciones ??= Array.Empty<Proveedor>();
        if (altas.Count == 0 && actualizaciones.Count == 0)
            return "No hay proveedores para importar.";

        var txPropia = _dbcontext.Database.CurrentTransaction == null;
        var tx = txPropia ? await _dbcontext.Database.BeginTransactionAsync() : null;
        try
        {
            var uid = userId.GetValueOrDefault();
            var nombreUser = uid > 0 ? await EntidadHistorialHelper.NombreUsuarioAsync(_dbcontext, uid) : null;
            var rubros = await MapaRubrosAsync();
            var subrubros = await MapaSubrubrosAsync();
            var formas = await MapaFormasPagoAsync();

            if (actualizaciones.Count > 0)
            {
                var ids = actualizaciones.Select(p => p.Id).Distinct().ToList();
                var existentes = await _dbcontext.Proveedores.Where(p => ids.Contains(p.Id)).ToListAsync();
                var porId = existentes.ToDictionary(p => p.Id);
                foreach (var model in actualizaciones)
                {
                    if (!porId.TryGetValue(model.Id, out var existente))
                        return $"No se encontró el proveedor #{model.Id} para actualizar.";

                    var antes = SnapshotProveedor(existente,
                        NombreDe(rubros, existente.IdRubro),
                        NombreDe(subrubros, existente.IdSubrubro),
                        NombreDe(formas, existente.IdFormaPago));
                    CopiarDatosImportados(existente, model);
                    var despues = SnapshotProveedor(existente,
                        NombreDe(rubros, existente.IdRubro),
                        NombreDe(subrubros, existente.IdSubrubro),
                        NombreDe(formas, existente.IdFormaPago));
                    if (MismoSnapshot(antes, despues)) continue;

                    existente.FechaModifica = DateTime.Now;
                    if (uid > 0)
                    {
                        existente.IdUsuarioModifica = uid;
                        EntidadHistorialHelper.AgregarSiCambio(
                            _dbcontext, EntidadHistorialHelper.Proveedor, existente.Id,
                            $"proveedor \"{existente.Nombre}\"", antes, despues, uid, nombreUser);
                    }
                }
            }

            foreach (var alta in altas)
            {
                if (string.IsNullOrWhiteSpace(alta.Nombre))
                    return "Hay un alta sin nombre de proveedor.";
                alta.Nombre = alta.Nombre.Trim();
                if (alta.IdUsuarioRegistra is null or <= 0)
                    alta.IdUsuarioRegistra = uid > 0 ? uid : 1;
                alta.FechaRegistra ??= DateTime.Now;
                _dbcontext.Proveedores.Add(alta);
            }

            await _dbcontext.SaveChangesAsync();

            if (uid > 0)
            {
                foreach (var alta in altas)
                {
                    EntidadHistorialHelper.Agregar(
                        _dbcontext, EntidadHistorialHelper.Proveedor, alta.Id,
                        EntidadHistorialHelper.AccionCreacion,
                        $"Alta de proveedor \"{alta.Nombre}\" por importación Excel",
                        $"Nombre: {alta.Nombre}. Fantasía: {alta.Fantasia}. Rubro: {NombreDe(rubros, alta.IdRubro)}. Subrubro: {NombreDe(subrubros, alta.IdSubrubro)}. CUIT: {alta.Cuit}.",
                        uid, nombreUser);
                }
                await _dbcontext.SaveChangesAsync();
            }

            if (txPropia && tx != null)
                await tx.CommitAsync();
            return null;
        }
        catch (Exception ex)
        {
            if (txPropia && tx != null)
                await tx.RollbackAsync();
            return "No se pudo importar los proveedores: " + (ex.InnerException?.Message ?? ex.Message);
        }
        finally
        {
            if (tx != null)
                await tx.DisposeAsync();
        }
    }

    private static void CopiarDatosImportados(Proveedor destino, Proveedor origen)
    {
        destino.Nombre = (origen.Nombre ?? "").Trim();
        destino.Fantasia = origen.Fantasia;
        destino.Apodo = origen.Apodo;
        destino.Ubicacion = origen.Ubicacion;
        destino.Telefono = origen.Telefono;
        destino.Cbu = origen.Cbu;
        destino.Cuit = origen.Cuit;
        destino.IdRubro = origen.IdRubro;
        destino.IdSubrubro = origen.IdSubrubro;
        destino.IdFormaPago = origen.IdFormaPago;
        destino.PlazoDias = origen.PlazoDias;
        destino.CondicionPago = origen.CondicionPago;
        destino.PercepcionIibb = origen.PercepcionIibb;
        destino.PercepcionIva = origen.PercepcionIva;
        destino.OtrosImpuestos = origen.OtrosImpuestos;
        destino.RetencionIibb = origen.RetencionIibb;
        destino.RetencionGanancias = origen.RetencionGanancias;
        destino.RetencionIva = origen.RetencionIva;
    }

    private static bool MismoSnapshot(Dictionary<string, string?> antes, Dictionary<string, string?> despues)
    {
        if (antes.Count != despues.Count) return false;
        foreach (var kv in antes)
        {
            if (!despues.TryGetValue(kv.Key, out var valor) || valor != kv.Value) return false;
        }
        return true;
    }

    public async Task<GridResult<Proveedor>> ListarPaginado(GridQuery q)
    {
        var baseQuery = _dbcontext.Proveedores.AsNoTracking();
        var total = await baseQuery.CountAsync();
        var filteredQuery = ApplyProvFilters(baseQuery, q);
        var filtered = await filteredQuery.CountAsync();
        filteredQuery = ApplyProvSort(filteredQuery, q.OrderColumn, q.OrderDesc);

        var items = await filteredQuery
            .Include(p => p.IdUsuarioRegistraNavigation)
            .Include(p => p.IdUsuarioModificaNavigation)
            .Include(p => p.IdRubroNavigation)
            .Include(p => p.IdSubrubroNavigation)
            .Include(p => p.IdFormaPagoNavigation)
            .Paginar(q.Skip, q.Take)
            .ToListAsync();

        return new GridResult<Proveedor> { Total = total, Filtered = filtered, Items = items };
    }

    private static IQueryable<Proveedor> ApplyProvFilters(IQueryable<Proveedor> query, GridQuery q)
    {
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim().ToLower();
            query = query.Where(p =>
                p.Nombre.ToLower().Contains(s) ||
                (p.Fantasia != null && p.Fantasia.ToLower().Contains(s)) ||
                (p.Apodo != null && p.Apodo.ToLower().Contains(s)) ||
                (p.Cuit != null && p.Cuit.ToLower().Contains(s)) ||
                (p.IdRubroNavigation != null && p.IdRubroNavigation.Nombre.ToLower().Contains(s)) ||
                (p.IdSubrubroNavigation != null && p.IdSubrubroNavigation.Nombre.ToLower().Contains(s)) ||
                (p.IdFormaPagoNavigation != null && p.IdFormaPagoNavigation.Nombre.ToLower().Contains(s)) ||
                (p.CondicionPago != null && p.CondicionPago.ToLower().Contains(s)));
        }

        foreach (var (col, val) in q.ColumnSearches)
        {
            if (string.IsNullOrWhiteSpace(val)) continue;
            var vl = val.Trim().ToLower();
            query = col switch
            {
                2 => query.Where(p => p.Nombre.ToLower().Contains(vl)),
                3 => query.Where(p => p.Fantasia != null && p.Fantasia.ToLower().Contains(vl)),
                4 => query.Where(p => p.IdRubroNavigation != null && p.IdRubroNavigation.Nombre.ToLower().Contains(vl)),
                5 => query.Where(p => p.IdSubrubroNavigation != null && p.IdSubrubroNavigation.Nombre.ToLower().Contains(vl)),
                6 => query.Where(p => p.Cuit != null && p.Cuit.ToLower().Contains(vl)),
                7 => query.Where(p => p.IdFormaPagoNavigation != null && p.IdFormaPagoNavigation.Nombre.ToLower().Contains(vl)),
                8 => FiltrarPlazo(query, vl),
                9 => query.Where(p => p.CondicionPago != null && p.CondicionPago.ToLower().Contains(vl)),
                10 => query.Where(p => p.Ubicacion != null && p.Ubicacion.ToLower().Contains(vl)),
                11 => query.Where(p => p.Telefono != null && p.Telefono.ToLower().Contains(vl)),
                12 => FiltrarPorc(query, vl, p => p.PercepcionIibb),
                13 => FiltrarPorc(query, vl, p => p.PercepcionIva),
                14 => FiltrarPorc(query, vl, p => p.OtrosImpuestos),
                15 => FiltrarPorc(query, vl, p => p.RetencionIibb),
                16 => FiltrarPorc(query, vl, p => p.RetencionGanancias),
                17 => FiltrarPorc(query, vl, p => p.RetencionIva),
                18 => query.Where(p => p.Apodo != null && p.Apodo.ToLower().Contains(vl)),
                19 => query.Where(p => p.Cbu != null && p.Cbu.ToLower().Contains(vl)),
                _ => query
            };
        }

        return query;
    }

    private static IQueryable<Proveedor> FiltrarPlazo(IQueryable<Proveedor> query, string valor)
    {
        if (!int.TryParse(valor, out var dias)) return query;
        return query.Where(p => p.PlazoDias == dias);
    }

    private static IQueryable<Proveedor> FiltrarPorc(
        IQueryable<Proveedor> query,
        string valor,
        System.Linq.Expressions.Expression<Func<Proveedor, decimal?>> selector)
    {
        var limpio = valor.Replace("%", "").Trim().Replace(',', '.');
        if (!decimal.TryParse(limpio, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var numero))
            return query;

        decimal? porcentaje = numero;
        var param = selector.Parameters[0];
        var igual = System.Linq.Expressions.Expression.Equal(
            selector.Body,
            System.Linq.Expressions.Expression.Constant(porcentaje, typeof(decimal?)));
        var lambda = System.Linq.Expressions.Expression.Lambda<Func<Proveedor, bool>>(igual, param);
        return query.Where(lambda);
    }

    private Task<Dictionary<int, string>> MapaRubrosAsync()
        => _dbcontext.ProveedoresRubros.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Nombre);
    private Task<Dictionary<int, string>> MapaSubrubrosAsync()
        => _dbcontext.ProveedoresSubrubros.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Nombre);
    private Task<Dictionary<int, string>> MapaFormasPagoAsync()
        => _dbcontext.ProveedoresFormasPago.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Nombre);

    private Task<string?> NombreRubroAsync(int? id)
        => id is null or <= 0 ? Task.FromResult<string?>(null)
            : _dbcontext.ProveedoresRubros.AsNoTracking().Where(r => r.Id == id.Value).Select(r => r.Nombre).FirstOrDefaultAsync();
    private Task<string?> NombreSubrubroAsync(int? id)
        => id is null or <= 0 ? Task.FromResult<string?>(null)
            : _dbcontext.ProveedoresSubrubros.AsNoTracking().Where(r => r.Id == id.Value).Select(r => r.Nombre).FirstOrDefaultAsync();
    private Task<string?> NombreFormaPagoAsync(int? id)
        => id is null or <= 0 ? Task.FromResult<string?>(null)
            : _dbcontext.ProveedoresFormasPago.AsNoTracking().Where(r => r.Id == id.Value).Select(r => r.Nombre).FirstOrDefaultAsync();

    private static string? NombreDe(IReadOnlyDictionary<int, string> catalogo, int? id)
        => id is > 0 && catalogo.TryGetValue(id.Value, out var nombre) ? nombre : null;

    private static Dictionary<string, string?> SnapshotProveedor(
        Proveedor p, string? rubro, string? subrubro, string? formaPago) =>
        EntidadHistorialHelper.Snapshot(
            ("Nombre", p.Nombre),
            ("Fantasía", p.Fantasia),
            ("Apodo", p.Apodo),
            ("Ubicación", p.Ubicacion),
            ("Teléfono", p.Telefono),
            ("CBU", p.Cbu),
            ("CUIT", p.Cuit),
            ("Rubro", rubro),
            ("Subrubro", subrubro),
            ("Forma de pago", formaPago),
            ("Plazo días", p.PlazoDias),
            ("Condición de pago", p.CondicionPago),
            ("Percepción IIBB", p.PercepcionIibb),
            ("Percepción IVA", p.PercepcionIva),
            ("Otros impuestos", p.OtrosImpuestos),
            ("Retención IIBB", p.RetencionIibb),
            ("Retención ganancias", p.RetencionGanancias),
            ("Retención IVA", p.RetencionIva));

    private static IQueryable<Proveedor> ApplyProvSort(IQueryable<Proveedor> query, int orderColumn, bool desc)
    {
        return orderColumn switch
        {
            1 => desc ? query.OrderByDescending(p => p.Id) : query.OrderBy(p => p.Id),
            2 => desc ? query.OrderByDescending(p => p.Nombre) : query.OrderBy(p => p.Nombre),
            3 => desc ? query.OrderByDescending(p => p.Fantasia) : query.OrderBy(p => p.Fantasia),
            4 => desc ? query.OrderByDescending(p => p.IdRubroNavigation!.Nombre) : query.OrderBy(p => p.IdRubroNavigation!.Nombre),
            5 => desc ? query.OrderByDescending(p => p.IdSubrubroNavigation!.Nombre) : query.OrderBy(p => p.IdSubrubroNavigation!.Nombre),
            6 => desc ? query.OrderByDescending(p => p.Cuit) : query.OrderBy(p => p.Cuit),
            7 => desc ? query.OrderByDescending(p => p.IdFormaPagoNavigation!.Nombre) : query.OrderBy(p => p.IdFormaPagoNavigation!.Nombre),
            8 => desc ? query.OrderByDescending(p => p.PlazoDias) : query.OrderBy(p => p.PlazoDias),
            9 => desc ? query.OrderByDescending(p => p.CondicionPago) : query.OrderBy(p => p.CondicionPago),
            10 => desc ? query.OrderByDescending(p => p.Ubicacion) : query.OrderBy(p => p.Ubicacion),
            11 => desc ? query.OrderByDescending(p => p.Telefono) : query.OrderBy(p => p.Telefono),
            12 => desc ? query.OrderByDescending(p => p.PercepcionIibb) : query.OrderBy(p => p.PercepcionIibb),
            13 => desc ? query.OrderByDescending(p => p.PercepcionIva) : query.OrderBy(p => p.PercepcionIva),
            14 => desc ? query.OrderByDescending(p => p.OtrosImpuestos) : query.OrderBy(p => p.OtrosImpuestos),
            15 => desc ? query.OrderByDescending(p => p.RetencionIibb) : query.OrderBy(p => p.RetencionIibb),
            16 => desc ? query.OrderByDescending(p => p.RetencionGanancias) : query.OrderBy(p => p.RetencionGanancias),
            17 => desc ? query.OrderByDescending(p => p.RetencionIva) : query.OrderBy(p => p.RetencionIva),
            18 => desc ? query.OrderByDescending(p => p.Apodo) : query.OrderBy(p => p.Apodo),
            19 => desc ? query.OrderByDescending(p => p.Cbu) : query.OrderBy(p => p.Cbu),
            _ => desc ? query.OrderByDescending(p => p.Nombre) : query.OrderBy(p => p.Nombre)
        };
    }

    private async Task<int> ContarLineasPedidoAsync(int idProveedor, List<int> listaIds)
    {
        if (listaIds.Count == 0)
            return await _dbcontext.PedidosLineas.CountAsync(x => x.IdProveedor == idProveedor);

        return await _dbcontext.PedidosLineas.CountAsync(x =>
            x.IdProveedor == idProveedor
            || (x.IdListaProveedor != null && listaIds.Contains(x.IdListaProveedor.Value)));
    }

    // Anula las FK de PedidosLineas y guarda antes de borrar las listas:
    // EF no conoce IdListaProveedor, y SQL rechaza el DELETE si se hace en el mismo batch.
    private async Task DesvincularLineasPedidoAsync(int idProveedor, List<int> listaIds)
    {
        var lineas = listaIds.Count == 0
            ? await _dbcontext.PedidosLineas.Where(x => x.IdProveedor == idProveedor).ToListAsync()
            : await _dbcontext.PedidosLineas.Where(x =>
                x.IdProveedor == idProveedor
                || (x.IdListaProveedor != null && listaIds.Contains(x.IdListaProveedor.Value))).ToListAsync();

        if (lineas.Count == 0) return;

        foreach (var linea in lineas)
        {
            if (linea.IdProveedor == idProveedor)
                linea.IdProveedor = null;
            if (linea.IdListaProveedor != null && listaIds.Contains(linea.IdListaProveedor.Value))
                linea.IdListaProveedor = null;
        }

        await _dbcontext.SaveChangesAsync();
    }
}
