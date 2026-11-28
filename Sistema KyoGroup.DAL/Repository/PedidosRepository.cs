using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL.Contracts;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Pedidos;

namespace SistemaKyoGroup.DAL.Repository;

public class PedidosRepository : IPedidosRepository
{
    private readonly SistemaKyoGroupContext _db;
    private readonly IOrdenCompraRepository<OrdenesCompra> _ordenes;
    private readonly IProveedoresCuentaCorrienteCompraSync _cuentaCorriente;
    private readonly ICostoPropagacionService _costoPropagacion;
    private readonly IStockInventarioSync _stock;

    public PedidosRepository(
        SistemaKyoGroupContext db,
        IOrdenCompraRepository<OrdenesCompra> ordenes,
        IProveedoresCuentaCorrienteCompraSync cuentaCorriente,
        ICostoPropagacionService costoPropagacion,
        IStockInventarioSync stock)
    {
        _db = db;
        _ordenes = ordenes;
        _cuentaCorriente = cuentaCorriente;
        _costoPropagacion = costoPropagacion;
        _stock = stock;
    }

    public async Task<List<PedidoListItemDto>> Listar(int idLocal, string? estado)
    {
        var q = _db.Pedidos.AsNoTracking().AsQueryable();
        if (idLocal > 0) q = q.Where(p => p.IdLocal == idLocal);
        if (!string.IsNullOrWhiteSpace(estado) && estado != "-1")
            q = q.Where(p => p.Estado == estado);

        return await q
            .OrderByDescending(p => p.Fecha)
            .ThenByDescending(p => p.Id)
            .Select(p => new PedidoListItemDto
            {
                Id = p.Id,
                Fecha = p.Fecha,
                IdLocal = p.IdLocal,
                Local = p.IdLocalNavigation != null ? (p.IdLocalNavigation.Nombre ?? "") : "",
                Estado = p.Estado,
                DiasCubiertos = p.DiasCubiertos,
                Total = p.Total,
                Lineas = p.Lineas.Count,
                Nota = p.Nota
            })
            .ToListAsync();
    }

    public async Task<PedidoDetalleDto?> Obtener(int id)
    {
        return await _db.Pedidos.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new PedidoDetalleDto
            {
                Id = p.Id,
                IdLocal = p.IdLocal,
                Local = p.IdLocalNavigation != null ? (p.IdLocalNavigation.Nombre ?? "") : "",
                IdUnidadNegocio = p.IdUnidadNegocio,
                Fecha = p.Fecha,
                DiasCubiertos = p.DiasCubiertos,
                Estado = p.Estado,
                Nota = p.Nota,
                Total = p.Total,
                IvaPorcentaje = p.IvaPorcentaje,
                Lineas = p.Lineas
                    .OrderBy(l => l.Orden)
                    .Select(l => new PedidoLineaDto
                    {
                        Id = l.Id,
                        Tipo = l.TipoItem,
                        IdInsumo = l.IdInsumo ?? 0,
                        IdReceta = l.IdReceta,
                        IdSubReceta = l.IdSubReceta,
                        Sku = l.Insumo != null ? l.Insumo.Sku
                            : l.Receta != null ? l.Receta.Sku
                            : l.SubReceta != null ? (l.SubReceta.Sku ?? "")
                            : "",
                        Insumo = l.Insumo != null ? l.Insumo.Descripcion
                            : l.Receta != null ? l.Receta.Descripcion
                            : l.SubReceta != null ? l.SubReceta.Descripcion
                            : "",
                        IdProveedor = l.IdProveedor,
                        Proveedor = l.Proveedor != null ? l.Proveedor.Nombre : "",
                        IdListaProveedor = l.IdListaProveedor,
                        Marca = l.Marca,
                        Presentacion = l.Presentacion,
                        UnidadMedida = l.UnidadMedida,
                        PrecioUnitario = l.PrecioUnitario,
                        Cantidad = l.Cantidad,
                        CantidadPedidoLocal = l.CantidadPedidoLocal,
                        DiaEntrega = l.DiaEntrega,
                        EstadoLinea = l.EstadoLinea,
                        Stock = l.Stock,
                        ConsumoTeorico = l.ConsumoTeorico,
                        Observaciones = l.Observaciones,
                        MotivoAjuste = l.MotivoAjuste,
                        Orden = l.Orden
                    }).ToList()
            })
            .FirstOrDefaultAsync();
    }

    public async Task<PedidoDetalleDto?> ObtenerAbiertoLocal(int idLocal)
    {
        if (idLocal <= 0) return null;
        var abiertos = new[]
        {
            PedidoEstado.Borrador,
            PedidoEstado.SolicitudLocal,
            PedidoEstado.RevisionCompras,
            PedidoEstado.Confirmado
        };
        var id = await _db.Pedidos.AsNoTracking()
            .Where(p => p.IdLocal == idLocal && abiertos.Contains(p.Estado))
            .OrderByDescending(p => p.Fecha)
            .ThenByDescending(p => p.Id)
            .Select(p => p.Id)
            .FirstOrDefaultAsync();
        return id > 0 ? await Obtener(id) : null;
    }

    public async Task<List<PedidoComparativaLineaDto>> Comparativa(int idLocal, bool soloAbiertos)
    {
        var q = _db.Pedidos.AsNoTracking().AsQueryable();
        if (idLocal > 0) q = q.Where(p => p.IdLocal == idLocal);
        if (soloAbiertos)
        {
            var abiertos = new[]
            {
                PedidoEstado.Borrador,
                PedidoEstado.SolicitudLocal,
                PedidoEstado.RevisionCompras,
                PedidoEstado.Confirmado
            };
            q = q.Where(p => abiertos.Contains(p.Estado));
        }
        else
        {
            q = q.Where(p => p.Estado != PedidoEstado.Anulado);
        }

        var lineas = await q
            .SelectMany(p => p.Lineas.Select(l => new PedidoComparativaLineaDto
            {
                IdPedido = p.Id,
                IdLinea = l.Id,
                IdLocal = p.IdLocal,
                Local = p.IdLocalNavigation != null ? (p.IdLocalNavigation.Nombre ?? "") : "",
                EstadoPedido = p.Estado,
                Fecha = p.Fecha,
                Tipo = l.TipoItem,
                IdInsumo = l.IdInsumo ?? 0,
                IdReceta = l.IdReceta,
                IdSubReceta = l.IdSubReceta,
                Sku = l.Insumo != null ? l.Insumo.Sku
                    : l.Receta != null ? l.Receta.Sku
                    : l.SubReceta != null ? (l.SubReceta.Sku ?? "")
                    : "",
                Insumo = l.Insumo != null ? l.Insumo.Descripcion
                    : l.Receta != null ? l.Receta.Descripcion
                    : l.SubReceta != null ? l.SubReceta.Descripcion
                    : "",
                Proveedor = l.Proveedor != null ? l.Proveedor.Nombre : "",
                Presentacion = l.Presentacion,
                UnidadMedida = l.UnidadMedida,
                Stock = l.Stock,
                ConsumoTeorico = l.ConsumoTeorico,
                CantidadPedidoLocal = l.CantidadPedidoLocal,
                Cantidad = l.Cantidad,
                MotivoAjuste = l.MotivoAjuste
            }))
            .ToListAsync();

        foreach (var l in lineas)
        {
            if (l.ConsumoTeorico.HasValue && l.Stock.HasValue)
            {
                var sug = l.ConsumoTeorico.Value - l.Stock.Value;
                l.CantidadSugerida = sug < 0 ? 0 : sug;
            }
        }

        return lineas
            .OrderBy(l => l.Insumo)
            .ThenBy(l => l.Local)
            .ThenByDescending(l => l.Fecha)
            .ToList();
    }

    public async Task<PedidoResult> GuardarAjustes(PedidoAjustesDto dto, int idUsuario)
    {
        dto.Lineas ??= new List<PedidoAjusteLineaDto>();
        if (dto.Lineas.Count == 0) return PedidoResult.Fail("No hay ajustes para guardar.");

        var idsLineas = dto.Lineas.Select(x => x.IdLinea).Where(x => x > 0).Distinct().ToList();
        var lineas = await _db.PedidosLineas
            .Include(l => l.Pedido)
            .Where(l => idsLineas.Contains(l.Id))
            .ToListAsync();
        if (lineas.Count == 0) return PedidoResult.Fail("No se encontraron las líneas a ajustar.");

        var pedidosTocados = new HashSet<Pedido>();
        foreach (var ajuste in dto.Lineas)
        {
            var linea = lineas.FirstOrDefault(l => l.Id == ajuste.IdLinea && l.IdPedido == ajuste.IdPedido);
            if (linea?.Pedido == null) continue;
            if (linea.Pedido.Estado is PedidoEstado.Emitido or PedidoEstado.Anulado)
                return PedidoResult.Fail($"El pedido #{linea.IdPedido} ya no se puede editar.");

            var cant = ajuste.Cantidad < 0 ? 0 : ajuste.Cantidad;
            linea.Cantidad = cant;
            linea.MotivoAjuste = Recortar(ajuste.MotivoAjuste, 300);
            pedidosTocados.Add(linea.Pedido);
        }

        foreach (var pedido in pedidosTocados)
        {
            if (dto.MarcarRevisionCompras
                && pedido.Estado is not (PedidoEstado.Emitido or PedidoEstado.Anulado or PedidoEstado.Confirmado))
                pedido.Estado = PedidoEstado.RevisionCompras;
            pedido.IdUsuarioModifica = idUsuario;
            pedido.FechaModifica = DateTime.Now;
        }

        await _db.SaveChangesAsync();

        foreach (var pedido in pedidosTocados)
        {
            var totalDb = await _db.PedidosLineas.AsNoTracking()
                .Where(l => l.IdPedido == pedido.Id)
                .Select(l => new { l.Cantidad, l.PrecioUnitario })
                .ToListAsync();
            pedido.Total = totalDb.Sum(x => Math.Round(x.Cantidad * x.PrecioUnitario, 2, MidpointRounding.AwayFromZero));
        }
        await _db.SaveChangesAsync();

        return PedidoResult.Success($"Se guardaron ajustes en {pedidosTocados.Count} pedido(s).", pedidosTocados.FirstOrDefault()?.Id ?? 0);
    }

    public async Task<PedidoResult> Guardar(PedidoGuardarDto dto, int idUsuario)
    {
        if (dto.IdLocal <= 0) return PedidoResult.Fail("Elegí el local.");
        var local = await _db.Locales.AsNoTracking().FirstOrDefaultAsync(l => l.Id == dto.IdLocal);
        if (local == null) return PedidoResult.Fail("El local no existe.");

        var idUn = local.IdUnidadNegocio ?? 0;
        if (idUn <= 0)
            idUn = await _db.UnidadesNegocios.OrderBy(u => u.Id).Select(u => u.Id).FirstOrDefaultAsync();
        if (idUn <= 0) return PedidoResult.Fail("No hay unidad de negocio para el local.");

        dto.Lineas ??= new List<PedidoLineaDto>();
        await using var tx = await _db.Database.BeginTransactionAsync();
        Pedido pedido;
        var estadoPrevio = "";
        if (dto.Id > 0)
        {
            var existente = await _db.Pedidos.Include(p => p.Lineas).FirstOrDefaultAsync(p => p.Id == dto.Id);
            if (existente == null) return PedidoResult.Fail("El pedido no existe.");
            pedido = existente;
            if (pedido.Estado is PedidoEstado.Emitido or PedidoEstado.Anulado)
                return PedidoResult.Fail("Este pedido ya no se puede editar.");
            estadoPrevio = pedido.Estado;
            _db.PedidosLineas.RemoveRange(pedido.Lineas);
        }
        else
        {
            pedido = new Pedido
            {
                FechaRegistra = DateTime.Now,
                IdUsuarioRegistra = idUsuario
            };
            _db.Pedidos.Add(pedido);
        }

        pedido.IdLocal = dto.IdLocal;
        pedido.IdUnidadNegocio = idUn;
        pedido.Fecha = dto.Fecha == default ? DateTime.Today : dto.Fecha.Date;
        pedido.DiasCubiertos = dto.DiasCubiertos is < 1 or > 31 ? 7 : dto.DiasCubiertos;
        pedido.Nota = string.IsNullOrWhiteSpace(dto.Nota) ? null : dto.Nota.Trim();
        pedido.IvaPorcentaje = dto.IvaPorcentaje < 0 ? 21 : dto.IvaPorcentaje;
        var estado = await ResolverEstado(dto.Estado);
        if (dto.ModoCargaLocal && string.IsNullOrWhiteSpace(dto.Estado))
            estado = PedidoEstado.SolicitudLocal;
        // El local no pisa RevisionCompras/Confirmado si ya estaba en revisión.
        if (dto.ModoCargaLocal
            && estadoPrevio is PedidoEstado.RevisionCompras or PedidoEstado.Confirmado
            && estado is PedidoEstado.SolicitudLocal or PedidoEstado.Borrador)
            estado = estadoPrevio;
        pedido.Estado = estado;
        pedido.IdUsuarioModifica = idUsuario;
        pedido.FechaModifica = DateTime.Now;

        var comprasYaReviso = estadoPrevio is PedidoEstado.RevisionCompras or PedidoEstado.Confirmado
            || pedido.Estado is PedidoEstado.RevisionCompras or PedidoEstado.Confirmado;

        decimal total = 0;
        var orden = 1;
        foreach (var l in dto.Lineas)
        {
            var tipo = NormalizarTipo(l.Tipo);
            int? idInsumo = tipo == "Insumo" && l.IdInsumo > 0 ? l.IdInsumo : null;
            int? idReceta = tipo == "Receta" && l.IdReceta is > 0 ? l.IdReceta : null;
            int? idSub = tipo == "SubReceta" && l.IdSubReceta is > 0 ? l.IdSubReceta : null;
            if (idInsumo == null && idReceta == null && idSub == null) continue;

            var cantLocal = l.CantidadPedidoLocal is < 0 ? 0 : l.CantidadPedidoLocal;
            var cant = l.Cantidad < 0 ? 0 : l.Cantidad;
            if (dto.ModoCargaLocal)
            {
                cantLocal ??= cant;
                // Si Compras todavía no revisó, la cantidad a pedir sigue al pedido del local.
                if (!comprasYaReviso) cant = cantLocal ?? 0;
            }
            else if (cantLocal == null && cant > 0 && dto.Id == 0)
            {
                // Alta desde Compras sin pedido local explícito: no fuerza CantidadPedidoLocal.
            }

            var precio = l.PrecioUnitario < 0 ? 0 : l.PrecioUnitario;
            total += Math.Round(cant * precio, 2, MidpointRounding.AwayFromZero);
            pedido.Lineas.Add(new PedidoLinea
            {
                TipoItem = tipo,
                IdInsumo = idInsumo,
                IdReceta = idReceta,
                IdSubReceta = idSub,
                IdProveedor = l.IdProveedor is > 0 ? l.IdProveedor : null,
                IdListaProveedor = l.IdListaProveedor is > 0 ? l.IdListaProveedor : null,
                Marca = Recortar(l.Marca, 80),
                Presentacion = Recortar(l.Presentacion, 150),
                UnidadMedida = Recortar(l.UnidadMedida, 30),
                PrecioUnitario = precio,
                Cantidad = cant,
                CantidadPedidoLocal = cantLocal,
                DiaEntrega = Recortar(l.DiaEntrega, 40),
                EstadoLinea = string.IsNullOrWhiteSpace(l.EstadoLinea) ? "Pendiente" : l.EstadoLinea.Trim(),
                Stock = l.Stock,
                ConsumoTeorico = l.ConsumoTeorico,
                Observaciones = Recortar(l.Observaciones, 300),
                MotivoAjuste = Recortar(l.MotivoAjuste, 300),
                Orden = orden++
            });
        }

        pedido.Total = total;
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return PedidoResult.Success("Pedido guardado.", pedido.Id);
    }

    public async Task<PedidoResult> Anular(int id, int idUsuario)
    {
        var pedido = await _db.Pedidos.FirstOrDefaultAsync(p => p.Id == id);
        if (pedido == null) return PedidoResult.Fail("El pedido no existe.");
        if (pedido.Estado == PedidoEstado.Emitido)
            return PedidoResult.Fail("Ya se emitieron órdenes de compra. Anulalas desde Órdenes de compra.");
        if (pedido.Estado == PedidoEstado.Anulado)
            return PedidoResult.Success("El pedido ya estaba anulado.", pedido.Id);

        pedido.Estado = PedidoEstado.Anulado;
        pedido.IdUsuarioModifica = idUsuario;
        pedido.FechaModifica = DateTime.Now;
        await _db.SaveChangesAsync();
        return PedidoResult.Success("Pedido anulado.", pedido.Id);
    }

    public async Task<PedidoResult> Eliminar(int id, int idUsuario)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var pedido = await _db.Pedidos.Include(p => p.Lineas).FirstOrDefaultAsync(p => p.Id == id);
            if (pedido == null) return PedidoResult.Fail("El pedido no existe.");

            var marca = "Pedido #" + pedido.Id;
            var ordenes = await _db.OrdenesCompras.Where(o => o.NotaInterna == marca).ToListAsync();
            var ocIds = ordenes.Select(o => o.Id).ToList();
            var compras = ocIds.Count == 0
                ? new List<Compra>()
                : await _db.Compras.Where(c => ocIds.Contains(c.IdOrdenCompra)).ToListAsync();

            foreach (var compra in compras)
            {
                var pagosAplicados = await _db.ProveedoresPagosCompras
                    .CountAsync(a => a.IdCompra == compra.Id && !a.IdPagoNavigation.Anulado);
                if (pagosAplicados > 0)
                    return PedidoResult.Fail(
                        $"La compra #{compra.Id} tiene {pagosAplicados} pago(s) aplicado(s). Eliminá o anulá esos pagos antes de borrar el pedido.");

                var aplicaciones = await _db.ProveedoresPagosCompras
                    .Where(a => a.IdCompra == compra.Id)
                    .ToListAsync();
                if (aplicaciones.Count > 0)
                    _db.ProveedoresPagosCompras.RemoveRange(aplicaciones);

                var uid = idUsuario > 0 ? idUsuario : (compra.IdUsuarioModifica ?? compra.IdUsuarioRegistra);
                await _costoPropagacion.RevertirDesdeCompra(compra.Id, uid);
                await _cuentaCorriente.EliminarMovimientosCompra(compra.Id);
                await _stock.RevertirCompraAsync(compra.Id, uid);

                var adjuntos = await _db.ComprasAdjuntos.Where(x => x.IdCompra == compra.Id).ToListAsync();
                if (adjuntos.Count > 0) _db.ComprasAdjuntos.RemoveRange(adjuntos);

                var detalle = await _db.ComprasInsumos.Where(x => x.IdCompra == compra.Id).ToListAsync();
                if (detalle.Count > 0) _db.ComprasInsumos.RemoveRange(detalle);
                _db.Compras.Remove(compra);
            }

            if (ocIds.Count > 0)
            {
                var insumos = await _db.OrdenesComprasInsumos.Where(d => ocIds.Contains(d.IdOrdenCompra)).ToListAsync();
                if (insumos.Count > 0) _db.OrdenesComprasInsumos.RemoveRange(insumos);
                _db.OrdenesCompras.RemoveRange(ordenes);
            }

            if (pedido.Lineas.Count > 0) _db.PedidosLineas.RemoveRange(pedido.Lineas);
            _db.Pedidos.Remove(pedido);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            var msg = compras.Count > 0
                ? $"Se eliminó el pedido #{pedido.Id}, {ordenes.Count} órdenes de compra y {compras.Count} compras. Se revirtieron stock y cuenta corriente."
                : ordenes.Count > 0
                    ? $"Se eliminó el pedido #{pedido.Id} y {ordenes.Count} órdenes de compra."
                    : $"Se eliminó el pedido #{pedido.Id}.";
            return PedidoResult.Success(msg, pedido.Id);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return PedidoResult.Fail("No se eliminó nada. " + ex.GetBaseException().Message);
        }
    }

    public async Task<PedidoResult> EmitirOrdenes(int idPedido, int idUsuario)
    {
        var pedido = await _db.Pedidos.Include(p => p.Lineas).FirstOrDefaultAsync(p => p.Id == idPedido);
        if (pedido == null) return PedidoResult.Fail("El pedido no existe.");
        if (pedido.Estado == PedidoEstado.Anulado) return PedidoResult.Fail("El pedido está anulado.");
        if (pedido.Estado == PedidoEstado.Emitido) return PedidoResult.Fail("Las órdenes de este pedido ya se emitieron.");

        var marca = "Pedido #" + pedido.Id;
        var ya = await _db.OrdenesCompras.AsNoTracking()
            .Where(o => o.NotaInterna == marca)
            .Select(o => o.IdProveedor)
            .ToListAsync();

        var grupos = pedido.Lineas
            .Where(l => l.Cantidad > 0 && l.IdProveedor is > 0 && l.IdInsumo is > 0 && !ya.Contains(l.IdProveedor.Value))
            .GroupBy(l => l.IdProveedor!.Value)
            .ToList();

        if (grupos.Count == 0 && ya.Count == 0)
            return PedidoResult.Fail("No hay líneas con cantidad y proveedor para emitir.");

        var ahora = DateTime.Now;
        foreach (var g in grupos)
        {
            var oc = new OrdenesCompra
            {
                IdUnidadNegocio = pedido.IdUnidadNegocio,
                IdLocal = pedido.IdLocal,
                FechaEmision = ahora,
                IdProveedor = g.Key,
                IdEstado = 1,
                NotaInterna = marca,
                IdUsuarioRegistra = idUsuario,
                FechaRegistra = ahora,
                OrdenesComprasInsumos = g.Select(l => new OrdenesComprasInsumo
                {
                    IdInsumo = l.IdInsumo ?? 0,
                    IdProveedorLista = l.IdListaProveedor,
                    CantidadPedida = l.Cantidad,
                    CantidadEntregada = 0,
                    PrecioLista = l.PrecioUnitario,
                    IdEstado = 1,
                    NotaInterna = l.Observaciones,
                    IdUsuarioRegistra = idUsuario,
                    FechaRegistra = ahora
                }).ToList()
            };

            var ok = await _ordenes.Insertar(oc);
            if (!ok) return PedidoResult.Fail("No se pudo crear la orden de un proveedor. Revisá las órdenes ya generadas.");
            foreach (var l in g) l.EstadoLinea = "Pedido";
        }

        pedido.Estado = PedidoEstado.Emitido;
        pedido.IdUsuarioModifica = idUsuario;
        pedido.FechaModifica = DateTime.Now;
        await _db.SaveChangesAsync();

        var sinProv = pedido.Lineas.Count(l => l.Cantidad > 0 && (l.IdProveedor is null or <= 0 || l.IdInsumo is null or <= 0));
        var msg = "Se emitieron las órdenes de compra de los insumos.";
        if (sinProv > 0) msg += $" {sinProv} líneas quedaron en el pedido: no son insumos de un proveedor.";
        return PedidoResult.Success(msg, pedido.Id);
    }

    public async Task<List<InsumoCompraDto>> BuscarInsumos(string texto)
    {
        texto = (texto ?? "").Trim();
        if (texto.Length < 2) return new List<InsumoCompraDto>();

        var insumos = await _db.Insumos.AsNoTracking()
            .Where(i => i.Descripcion.Contains(texto) || i.Sku.Contains(texto))
            .PorOrden()
            .Take(25)
            .Select(i => new
            {
                i.Id,
                i.Sku,
                i.Descripcion,
                Unidad = i.IdUnidadMedidaNavigation.Nombre,
                Categoria = i.IdCategoriaNavigation.Nombre
            })
            .ToListAsync();

        if (insumos.Count == 0) return new List<InsumoCompraDto>();
        var ids = insumos.Select(i => i.Id).ToList();
        var ficha = await Fichas(ids);
        var precios = await Precios(ids);

        return insumos.Select(i =>
        {
            ficha.TryGetValue(i.Id, out var f);
            precios.TryGetValue(i.Id, out var p);
            return new InsumoCompraDto
            {
                IdInsumo = i.Id,
                Sku = i.Sku,
                Descripcion = i.Descripcion,
                Unidad = f?.UnidadCompra ?? i.Unidad,
                Categoria = i.Categoria,
                IdProveedor = p?.IdProveedor,
                Proveedor = p?.Proveedor ?? "",
                IdListaProveedor = p?.IdLista,
                Marca = f?.Marca,
                Presentacion = f?.Presentacion,
                DiaEntrega = f?.DiaEntrega,
                PrecioUnitario = p?.Precio ?? 0
            };
        }).ToList();
    }

    public async Task<List<PedidoItemBusquedaDto>> Buscar(string texto, string? tipo)
    {
        texto = (texto ?? "").Trim();
        if (texto.Length < 2) return new List<PedidoItemBusquedaDto>();

        var filtro = (tipo ?? "").Trim().ToLowerInvariant();
        var lista = new List<PedidoItemBusquedaDto>();

        if (filtro is "" or "todos" or "insumo")
        {
            var insumos = await BuscarInsumos(texto);
            lista.AddRange(insumos.Select(i => new PedidoItemBusquedaDto
            {
                Tipo = "Insumo",
                Id = i.IdInsumo,
                Sku = i.Sku,
                Descripcion = i.Descripcion,
                Categoria = i.Categoria,
                Unidad = i.Unidad,
                IdProveedor = i.IdProveedor,
                Proveedor = i.Proveedor,
                IdListaProveedor = i.IdListaProveedor,
                Marca = i.Marca,
                Presentacion = i.Presentacion,
                DiaEntrega = i.DiaEntrega,
                PrecioUnitario = i.PrecioUnitario
            }));
        }

        if (filtro is "" or "todos" or "receta")
            lista.AddRange(await BuscarRecetas(texto));

        if (filtro is "" or "todos" or "subreceta")
            lista.AddRange(await BuscarSubRecetas(texto));

        return lista.Take(30).ToList();
    }

    public async Task<List<PedidoItemBusquedaDto>> ListarCatalogo()
    {
        var insumos = await _db.Insumos.AsNoTracking()
            .PorOrden()
            .Select(i => new
            {
                i.Id,
                i.Sku,
                i.Descripcion,
                Unidad = i.IdUnidadMedidaNavigation.Nombre,
                Categoria = i.IdCategoriaNavigation.Nombre
            })
            .ToListAsync();

        var ids = insumos.Select(i => i.Id).ToList();
        var ficha = await Fichas(ids);
        var precios = ids.Count == 0
            ? new Dictionary<int, PrecioPref>()
            : await Precios(ids);

        var lista = insumos.Select(i =>
        {
            ficha.TryGetValue(i.Id, out var f);
            precios.TryGetValue(i.Id, out var p);
            return new PedidoItemBusquedaDto
            {
                Tipo = "Insumo",
                Id = i.Id,
                Sku = i.Sku ?? "",
                Descripcion = i.Descripcion,
                Unidad = f?.UnidadCompra ?? i.Unidad,
                Categoria = i.Categoria,
                IdProveedor = p?.IdProveedor,
                Proveedor = p?.Proveedor ?? "",
                IdListaProveedor = p?.IdLista,
                Marca = f?.Marca,
                Presentacion = f?.Presentacion,
                DiaEntrega = f?.DiaEntrega,
                PrecioUnitario = p?.Precio ?? 0
            };
        }).ToList();

        lista.AddRange(await _db.Recetas.AsNoTracking()
            .OrderBy(r => r.Descripcion)
            .Select(r => new PedidoItemBusquedaDto
            {
                Tipo = "Receta",
                Id = r.Id,
                Sku = r.Sku,
                Descripcion = r.Descripcion,
                Unidad = r.IdUnidadMedidaNavigation.Nombre,
                Categoria = r.IdCategoriaNavigation.Nombre,
                PrecioUnitario = r.CostoUnitario ?? r.CostoPorcion
            })
            .ToListAsync());

        lista.AddRange(await _db.SubRecetas.AsNoTracking()
            .OrderBy(r => r.Descripcion)
            .Select(r => new PedidoItemBusquedaDto
            {
                Tipo = "SubReceta",
                Id = r.Id,
                Sku = r.Sku ?? "",
                Descripcion = r.Descripcion,
                Unidad = r.IdUnidadMedidaNavigation.Nombre,
                Categoria = r.IdCategoriaNavigation.Nombre,
                PrecioUnitario = r.CostoUnitario ?? r.CostoPorcion
            })
            .ToListAsync());

        return lista
            .OrderBy(x => x.Tipo)
            .ThenBy(x => x.Descripcion)
            .ToList();
    }

    public async Task<List<PedidoEstadoCatalogo>> ListarEstados()
    {
        if (!await _db.PedidosEstados.AnyAsync())
        {
            _db.PedidosEstados.AddRange(
                new PedidoEstadoCatalogo { Nombre = PedidoEstado.Borrador },
                new PedidoEstadoCatalogo { Nombre = PedidoEstado.Confirmado });
            await _db.SaveChangesAsync();
        }

        return await _db.PedidosEstados.AsNoTracking()
            .OrderBy(e => e.Nombre)
            .ToListAsync();
    }

    public Task<PedidoEstadoCatalogo?> ObtenerEstado(int id)
        => _db.PedidosEstados.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id);

    public async Task<bool> InsertarEstado(string nombre)
    {
        nombre = (nombre ?? "").Trim();
        if (nombre.Length == 0 || nombre.Length > 80) return false;
        if (EsEstadoSistema(nombre)) return false;
        if (await _db.PedidosEstados.AnyAsync(e => e.Nombre.ToLower() == nombre.ToLower())) return false;

        _db.PedidosEstados.Add(new PedidoEstadoCatalogo { Nombre = nombre });
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ActualizarEstado(int id, string nombre)
    {
        nombre = (nombre ?? "").Trim();
        if (id <= 0 || nombre.Length == 0 || nombre.Length > 80) return false;
        if (EsEstadoSistema(nombre)) return false;

        var actual = await _db.PedidosEstados.FirstOrDefaultAsync(e => e.Id == id);
        if (actual == null) return false;
        if (await _db.PedidosEstados.AnyAsync(e => e.Id != id && e.Nombre.ToLower() == nombre.ToLower()))
            return false;

        var antes = actual.Nombre;
        actual.Nombre = nombre;
        if (!string.Equals(antes, nombre, StringComparison.Ordinal))
        {
            var pedidos = await _db.Pedidos.Where(p => p.Estado == antes).ToListAsync();
            foreach (var p in pedidos) p.Estado = nombre;
        }

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> EliminarEstado(int id)
    {
        var actual = await _db.PedidosEstados.FirstOrDefaultAsync(e => e.Id == id);
        if (actual == null) return false;
        if (await _db.Pedidos.AnyAsync(p => p.Estado == actual.Nombre))
            throw new InvalidOperationException("No se puede eliminar el estado porque hay pedidos que lo usan.");

        _db.PedidosEstados.Remove(actual);
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<PedidoSugeridoDto> Sugerir(int idLocal, DateTime desde, DateTime hasta, int diasCubiertos)
    {
        var r = new PedidoSugeridoDto();
        if (idLocal <= 0)
        {
            r.Avisos.Add("Elegí un local.");
            return r;
        }

        if (diasCubiertos is < 1 or > 31) diasCubiertos = 7;
        var d0 = desde.Date;
        var d1 = hasta.Date.AddDays(1);
        if (d1 <= d0)
        {
            r.Avisos.Add("La fecha hasta tiene que ser posterior a la desde.");
            return r;
        }

        var idTipoRanking = await _db.ImportacionesTipos.AsNoTracking()
            .Where(t => t.Nombre == RankingVentasRepository.TipoMaxiRest)
            .Select(t => t.Id)
            .FirstOrDefaultAsync();
        if (idTipoRanking <= 0)
        {
            r.Avisos.Add("No está configurado el tipo de importación RankingVentas.");
            return r;
        }

        r.DiasConVenta = await _db.Importaciones.AsNoTracking()
            .Where(i => i.IdTipo == idTipoRanking && i.IdLocal == idLocal && i.Fecha >= d0 && i.Fecha < d1)
            .Select(i => i.Fecha.Date)
            .Distinct()
            .CountAsync();

        r.VentaTotal = await (
            from linea in _db.ImportacionesRecetas.AsNoTracking()
            join imp in _db.Importaciones.AsNoTracking() on linea.IdImportacion equals imp.Id
            where imp.IdTipo == idTipoRanking && imp.IdLocal == idLocal && imp.Fecha >= d0 && imp.Fecha < d1
            select linea.Subtotal
        ).SumAsync();

        if (r.DiasConVenta == 0)
        {
            r.Avisos.Add("No hay RankingVentas importado para ese local y período.");
            return r;
        }

        // Fuente principal: insumos ya explotados en el ranking (recetas + insumos vendidos matcheados).
        var consumoRanking = await (
            from ii in _db.ImportacionesInsumos.AsNoTracking()
            join ir in _db.ImportacionesRecetas.AsNoTracking() on ii.IdVentaReceta equals ir.Id
            join imp in _db.Importaciones.AsNoTracking() on ir.IdImportacion equals imp.Id
            where imp.IdTipo == idTipoRanking && imp.IdLocal == idLocal
                && imp.Fecha >= d0 && imp.Fecha < d1
            group ii by ii.IdInsumo into g
            select new { IdInsumo = g.Key, Cantidad = g.Sum(x => x.Cantidad) }
        ).ToListAsync();

        var consumo = consumoRanking.ToDictionary(x => x.IdInsumo, x => x.Cantidad);
        var fuente = "ranking";

        r.RecetasVendidas = await (
            from linea in _db.ImportacionesRecetas.AsNoTracking()
            join imp in _db.Importaciones.AsNoTracking() on linea.IdImportacion equals imp.Id
            where imp.IdTipo == idTipoRanking && imp.IdLocal == idLocal
                && imp.Fecha >= d0 && imp.Fecha < d1 && linea.Matched
            select linea.Id
        ).CountAsync();

        var sinMatch = await (
            from linea in _db.ImportacionesRecetas.AsNoTracking()
            join imp in _db.Importaciones.AsNoTracking() on linea.IdImportacion equals imp.Id
            where imp.IdTipo == idTipoRanking && imp.IdLocal == idLocal
                && imp.Fecha >= d0 && imp.Fecha < d1 && !linea.Matched
            select linea.Id
        ).CountAsync();
        if (sinMatch > 0)
            r.Avisos.Add($"{sinMatch} ítems del ranking sin match a receta/insumo: no entran al pedido hasta vincularlos en Ranking de ventas.");

        // Fallback: si el ranking no trae insumos explotados, se arma por fórmula de recetas (lógica previa).
        if (consumo.Count == 0)
        {
            fuente = "recetas";
            await CompletarConsumoDesdeRecetas(r, idTipoRanking, idLocal, d0, d1, consumo);
            if (consumo.Count == 0)
            {
                if (r.Avisos.Count == 0)
                    r.Avisos.Add("Hay RankingVentas en el período, pero sin insumos explotados ni fórmulas utilizables.");
                return r;
            }
        }

        var diario = r.DiasConVenta;
        var idsIns = consumo.Keys.ToList();
        var insumos = await _db.Insumos.AsNoTracking()
            .Where(i => idsIns.Contains(i.Id))
            .Select(i => new { i.Id, i.Sku, i.Descripcion, i.Rendimiento, i.TipoRendimiento, Unidad = i.IdUnidadMedidaNavigation.Nombre })
            .ToDictionaryAsync(i => i.Id);

        // Neto de receta → cantidad a comprar (ideal) segun factor del insumo.
        var conMerma = 0;
        var conConv = 0;
        foreach (var id in idsIns)
        {
            if (!insumos.TryGetValue(id, out var insMeta)) continue;
            if (insMeta.TipoRendimiento == (byte)TipoRendimientoInsumo.Ninguno) continue;
            var factor = InsumoRendimiento.Factor(insMeta.Rendimiento);
            if (factor == 1m && insMeta.TipoRendimiento != (byte)TipoRendimientoInsumo.Conversion) continue;
            consumo[id] = InsumoRendimiento.ACompra(consumo[id], factor);
            if (InsumoRendimiento.EsAprovechamiento(insMeta.TipoRendimiento, factor)) conMerma++;
            else if (insMeta.TipoRendimiento == (byte)TipoRendimientoInsumo.Conversion) conConv++;
        }
        if (conMerma > 0)
            r.Avisos.Add($"Se aplicó aprovechamiento/merma en {conMerma} insumos (neto ÷ factor).");
        if (conConv > 0)
            r.Avisos.Add($"Se aplicó factor de conversión en {conConv} insumos.");
        var fichas = await Fichas(idsIns);
        var precios = await Precios(idsIns);
        var stockRows = await _db.StockSaldos.AsNoTracking()
            .Where(s => s.IdLocal == idLocal && s.TipoItem == StockTipoItem.Insumo && idsIns.Contains(s.IdItem))
            .Select(s => new { s.IdItem, s.StockActual })
            .ToListAsync();
        var stock = stockRows.GroupBy(s => s.IdItem).ToDictionary(g => g.Key, g => g.Sum(x => x.StockActual));

        var orden = 1;
        foreach (var kv in consumo.Where(x => x.Value > 0).OrderByDescending(x => x.Value))
        {
            if (!insumos.TryGetValue(kv.Key, out var ins)) continue;
            var porDia = kv.Value / diario;
            var teorico = porDia * diasCubiertos;
            stock.TryGetValue(kv.Key, out var stk);
            var pedir = teorico - stk;
            if (pedir < 0) pedir = 0;
            fichas.TryGetValue(kv.Key, out var f);
            precios.TryGetValue(kv.Key, out var p);
            var cantSugerida = Math.Round(pedir, 4, MidpointRounding.AwayFromZero);

            r.Lineas.Add(new PedidoLineaDto
            {
                Tipo = "Insumo",
                IdInsumo = ins.Id,
                Sku = ins.Sku,
                Insumo = ins.Descripcion,
                IdProveedor = p?.IdProveedor,
                Proveedor = p?.Proveedor ?? "",
                IdListaProveedor = p?.IdLista,
                Marca = f?.Marca,
                Presentacion = f?.Presentacion,
                UnidadMedida = f?.UnidadCompra ?? ins.Unidad,
                PrecioUnitario = p?.Precio ?? 0,
                Cantidad = cantSugerida,
                CantidadSugerida = cantSugerida,
                DiaEntrega = f?.DiaEntrega,
                EstadoLinea = "Pendiente",
                Stock = stk,
                ConsumoTeorico = Math.Round(teorico, 6, MidpointRounding.AwayFromZero),
                Orden = orden++
            });
        }

        r.Lineas = r.Lineas
            .OrderBy(l => l.Proveedor)
            .ThenBy(l => l.Insumo)
            .ToList();

        var origenTxt = fuente == "ranking"
            ? "insumos del Ranking de ventas (productos vendidos matcheados)"
            : "fórmulas de recetas a partir del Ranking de ventas";
        r.Avisos.Insert(0,
            $"Sugerido desde {origenTxt}: consumo de {r.DiasConVenta} días con venta, proyectado a {diasCubiertos} días, menos el stock del local.");
        return r;
    }

    /// <summary>
    /// Fallback cuando ImportacionesInsumos está vacío: explode recetas/subrecetas
    /// desde las líneas RankingVentas matcheadas a receta.
    /// </summary>
    private async Task CompletarConsumoDesdeRecetas(
        PedidoSugeridoDto r, int idTipoRanking, int idLocal, DateTime d0, DateTime d1,
        Dictionary<int, decimal> consumo)
    {
        var ventas = await (
            from linea in _db.ImportacionesRecetas.AsNoTracking()
            join imp in _db.Importaciones.AsNoTracking() on linea.IdImportacion equals imp.Id
            where imp.IdTipo == idTipoRanking && imp.IdLocal == idLocal
                && imp.Fecha >= d0 && imp.Fecha < d1 && linea.IdReceta != null
            group linea by linea.IdReceta into g
            select new { IdReceta = g.Key!.Value, Cantidad = g.Sum(x => x.Cantidad) }
        ).ToListAsync();

        if (ventas.Count == 0) return;

        r.RecetasVendidas = ventas.Count;
        var idsReceta = ventas.Select(v => v.IdReceta).ToList();
        var rend = await _db.Recetas.AsNoTracking()
            .Where(x => idsReceta.Contains(x.Id))
            .Select(x => new { x.Id, x.Rendimiento })
            .ToDictionaryAsync(x => x.Id, x => x.Rendimiento is > 0 ? x.Rendimiento.Value : 1m);

        var directos = await _db.RecetasInsumos.AsNoTracking()
            .Where(x => idsReceta.Contains(x.IdReceta))
            .Select(x => new { x.IdReceta, x.IdInsumo, x.Cantidad })
            .ToListAsync();
        var conFormula = directos.Select(x => x.IdReceta).ToHashSet();

        var subs = await _db.RecetasSubRecetas.AsNoTracking()
            .Where(x => idsReceta.Contains(x.IdReceta))
            .Select(x => new { x.IdReceta, x.IdSubReceta, x.Cantidad })
            .ToListAsync();
        foreach (var s in subs) conFormula.Add(s.IdReceta);

        r.RecetasSinFormula = ventas.Count(v => !conFormula.Contains(v.IdReceta));
        if (r.RecetasSinFormula > 0)
            r.Avisos.Add($"{r.RecetasSinFormula} platos vendidos no tienen insumos en la receta: no entran al pedido hasta cargar la fórmula.");

        var recetasConDirecto = directos.Select(d => d.IdReceta).ToHashSet();
        var subIds = subs.Where(s => !recetasConDirecto.Contains(s.IdReceta)).Select(s => s.IdSubReceta).Distinct().ToList();
        var subRend = subIds.Count == 0
            ? new Dictionary<int, decimal>()
            : await _db.SubRecetas.AsNoTracking()
                .Where(s => subIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.Rendimiento is > 0 ? s.Rendimiento.Value : 1m);
        var subIns = subIds.Count == 0
            ? new List<SubInsRow>()
            : await _db.SubRecetasInsumos.AsNoTracking()
                .Where(x => subIds.Contains(x.IdSubReceta))
                .Select(x => new SubInsRow { IdSub = x.IdSubReceta, IdInsumo = x.IdInsumo, Cantidad = x.Cantidad })
                .ToListAsync();

        void Sumar(int idInsumo, decimal cant)
        {
            if (cant == 0) return;
            consumo[idInsumo] = consumo.GetValueOrDefault(idInsumo) + cant;
        }

        var ventaPorReceta = ventas.ToDictionary(v => v.IdReceta, v => v.Cantidad);
        var subInsPorSub = subIns.GroupBy(x => x.IdSub).ToDictionary(g => g.Key, g => g.ToList());

        foreach (var d in directos)
        {
            var vendido = ventaPorReceta.GetValueOrDefault(d.IdReceta);
            var factor = vendido / rend.GetValueOrDefault(d.IdReceta, 1m);
            Sumar(d.IdInsumo, factor * d.Cantidad);
        }

        foreach (var s in subs.Where(s => !recetasConDirecto.Contains(s.IdReceta)))
        {
            var vendido = ventaPorReceta.GetValueOrDefault(s.IdReceta);
            var factorReceta = vendido / rend.GetValueOrDefault(s.IdReceta, 1m);
            var factorSub = factorReceta * s.Cantidad / subRend.GetValueOrDefault(s.IdSubReceta, 1m);
            if (!subInsPorSub.TryGetValue(s.IdSubReceta, out var insumosSub)) continue;
            foreach (var ins in insumosSub)
                Sumar(ins.IdInsumo, factorSub * ins.Cantidad);
        }
    }

    private async Task<List<PedidoItemBusquedaDto>> BuscarRecetas(string texto)
    {
        return await _db.Recetas.AsNoTracking()
            .Where(r => r.Descripcion.Contains(texto) || r.Sku.Contains(texto))
            .OrderBy(r => r.Descripcion)
            .Take(12)
            .Select(r => new PedidoItemBusquedaDto
            {
                Tipo = "Receta",
                Id = r.Id,
                Sku = r.Sku,
                Descripcion = r.Descripcion,
                Unidad = r.IdUnidadMedidaNavigation.Nombre,
                Categoria = r.IdCategoriaNavigation.Nombre,
                PrecioUnitario = r.CostoUnitario ?? r.CostoPorcion
            })
            .ToListAsync();
    }

    private async Task<List<PedidoItemBusquedaDto>> BuscarSubRecetas(string texto)
    {
        return await _db.SubRecetas.AsNoTracking()
            .Where(r => r.Descripcion.Contains(texto) || (r.Sku != null && r.Sku.Contains(texto)))
            .OrderBy(r => r.Descripcion)
            .Take(12)
            .Select(r => new PedidoItemBusquedaDto
            {
                Tipo = "SubReceta",
                Id = r.Id,
                Sku = r.Sku ?? "",
                Descripcion = r.Descripcion,
                Unidad = r.IdUnidadMedidaNavigation.Nombre,
                Categoria = r.IdCategoriaNavigation.Nombre,
                PrecioUnitario = r.CostoUnitario ?? r.CostoPorcion
            })
            .ToListAsync();
    }

    private async Task<string> ResolverEstado(string? raw)
    {
        var texto = (raw ?? "").Trim();
        if (texto.Length == 0) return PedidoEstado.Borrador;

        if (int.TryParse(texto, out var id) && id > 0)
        {
            var nombre = await _db.PedidosEstados.AsNoTracking()
                .Where(e => e.Id == id)
                .Select(e => e.Nombre)
                .FirstOrDefaultAsync();
            if (!string.IsNullOrWhiteSpace(nombre)) texto = nombre;
        }

        return texto.Length <= 80 ? texto : texto[..80];
    }

    private static string NormalizarTipo(string? tipo)
    {
        var t = (tipo ?? "").Trim();
        if (t.Equals("Receta", StringComparison.OrdinalIgnoreCase)) return "Receta";
        if (t.Equals("SubReceta", StringComparison.OrdinalIgnoreCase) || t.Equals("Subreceta", StringComparison.OrdinalIgnoreCase))
            return "SubReceta";
        return "Insumo";
    }

    private static bool EsEstadoSistema(string nombre)
        => nombre.Equals(PedidoEstado.Emitido, StringComparison.OrdinalIgnoreCase)
           || nombre.Equals(PedidoEstado.Anulado, StringComparison.OrdinalIgnoreCase);

    private async Task<Dictionary<int, InsumoFicha>> Fichas(List<int> ids)
    {
        if (ids.Count == 0) return new Dictionary<int, InsumoFicha>();
        var rows = await _db.InsumosFichas.AsNoTracking()
            .Where(f => ids.Contains(f.IdInsumo))
            .Select(f => new InsumoFicha
            {
                IdInsumo = f.IdInsumo,
                Marca = f.Marca,
                Presentacion = f.Presentacion,
                DiaEntrega = f.DiaEntrega,
                UnidadCompra = f.UnidadCompra
            })
            .ToListAsync();
        return rows.ToDictionary(f => f.IdInsumo);
    }

    private async Task<Dictionary<int, PrecioPref>> Precios(List<int> ids)
    {
        var rows = await _db.InsumosProveedores.AsNoTracking()
            .Where(p => ids.Contains(p.IdInsumo))
            .Select(p => new PrecioPref
            {
                IdInsumo = p.IdInsumo,
                IdProveedor = p.IdProveedor,
                Proveedor = p.IdProveedorNavigation.Nombre,
                IdLista = p.IdListaProveedor,
                Precio = p.IdListaProveedorNavigation.CostoUnitario
            })
            .ToListAsync();

        return rows
            .GroupBy(p => p.IdInsumo)
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.Precio <= 0 ? decimal.MaxValue : x.Precio).First());
    }

    private static string? Recortar(string? valor, int max)
    {
        if (string.IsNullOrWhiteSpace(valor)) return null;
        var t = valor.Trim();
        return t.Length <= max ? t : t[..max];
    }

    private sealed class SubInsRow
    {
        public int IdSub { get; set; }
        public int IdInsumo { get; set; }
        public decimal Cantidad { get; set; }
    }

    private sealed class PrecioPref
    {
        public int IdInsumo { get; set; }
        public int IdProveedor { get; set; }
        public string Proveedor { get; set; } = "";
        public int IdLista { get; set; }
        public decimal Precio { get; set; }
    }
}
