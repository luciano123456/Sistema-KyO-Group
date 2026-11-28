using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.DAL.Grid;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Ventas;
using System.Globalization;
using System.Linq.Expressions;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SistemaKyoGroup.DAL.Repository;

public class VentasRepository : IVentasRepository
{
    private readonly SistemaKyoGroupContext _db;
    private readonly ILogger<VentasRepository>? _logger;

    public VentasRepository(SistemaKyoGroupContext db, ILogger<VentasRepository>? logger = null)
    {
        _db = db;
        _logger = logger;
    }

    public Task<List<Local>> ListarLocalesAsync() =>
        _db.Locales.AsNoTracking().OrderBy(x => x.Nombre).ToListAsync();

    public Task<VentaImportacion?> BuscarImportacionAsync(int idLocal, string hash) =>
        _db.VentasImportaciones.AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdLocal == idLocal &&
                                      x.HashSHA256 == hash &&
                                      x.TipoFuente == VentaTipoFuente.FuenteDetalle);

    public async Task<VentaImportacionResultadoDto> ConfirmarDetalleAsync(
        VentaTransaccionalPreviewDto preview, int idLocal, int idUsuario, bool reemplazar)
    {
        if (preview.Operaciones.Count == 0)
            throw new InvalidOperationException("El archivo no tiene ventas para cargar.");

        await using var tx = await _db.Database.BeginTransactionAsync();
        var idsVenta = preview.Operaciones.Select(x => x.IdVenta).Distinct().ToList();
        var existentes = await _db.VentasOperaciones
            .Where(x => x.IdLocal == idLocal && idsVenta.Contains(x.IdVenta))
            .Select(x => x.IdImportacion).Distinct().ToListAsync();
        var porHash = await _db.VentasImportaciones
            .Where(x => x.IdLocal == idLocal &&
                        x.HashSHA256 == preview.HashSHA256 &&
                        x.TipoFuente == VentaTipoFuente.FuenteDetalle)
            .Select(x => x.Id).ToListAsync();
        var reemplazos = existentes.Concat(porHash).Distinct().ToList();

        if (reemplazos.Count > 0 && !reemplazar)
            throw new InvalidOperationException("Este archivo (o parte de sus ventas) ya estaba cargado para este local. Si querés cargarlo de nuevo, marcá «Reemplazar lo que ya estaba cargado» y confirmá otra vez.");
        if (reemplazos.Count > 0)
            await EliminarImportacionesAsync(reemplazos, VentaTipoFuente.FuenteDetalle);

        var importacion = NuevaImportacion(
            idLocal, preview.NombreArchivo, preview.HashSHA256, preview.Formato,
            VentaTipoFuente.FuenteDetalle, preview.HojaOrigen,
            preview.PeriodoDesde, preview.PeriodoHasta, preview.FechaGeneracion,
            preview.CantidadOperaciones, preview.TotalDeclarado, preview.TotalCalculado, idUsuario);
        _db.VentasImportaciones.Add(importacion);
        await _db.SaveChangesAsync();

        var medios = await ObtenerMediosAsync(preview.Operaciones.SelectMany(x => x.Pagos).Select(x => x.MedioPagoOrigen));
        var operaciones = new List<VentaOperacion>();
        foreach (var item in preview.Operaciones)
        {
            var operacion = new VentaOperacion
            {
                IdImportacion = importacion.Id,
                IdLocal = idLocal,
                IdVenta = item.IdVenta.Trim(),
                NumeroFilaOrigen = item.NumeroFilaOrigen,
                TurnoId = item.TurnoId,
                Turno = item.Turno,
                Fecha = item.Fecha,
                FechaNegocio = item.Fecha.Date,
                FechaFiscal = item.FechaFiscal,
                FechaEntrega = item.FechaEntrega,
                PuntoDeVenta = item.PuntoDeVenta,
                RazonSocial = item.RazonSocial,
                TipoComprobante = item.TipoComprobante,
                NroComp = item.NroComp,
                CAE = item.CAE,
                Anular = item.Anular,
                Identificador = item.Identificador,
                Mesa = item.Mesa,
                Concepto = item.Concepto,
                Cubiertos = item.Cubiertos,
                Canal = item.Canal,
                ClienteNombre = item.Cliente,
                MozoNombre = item.Mozo,
                Mozo = item.Mozo,
                Subtotal = item.Subtotal,
                Descuento = item.Descuento,
                Impuestos = item.Impuestos,
                Total = item.Total,
                TotalOrigen = item.TotalOrigen,
                FormaPagoOriginal = item.FormaPagoOriginal,
                ImporteCobrado = item.ImporteCobrado,
                TarjetaVip = item.TarjetaVip,
                Anulada = item.Anulada
            };
            foreach (var pago in item.Pagos)
            {
                // Los tickets en $0 (invitaciones, cortesías) vienen sin forma de pago.
                var medio = medios.GetValueOrDefault(Normalizar(pago.MedioPagoOrigen));
                if (medio is null && pago.Importe == 0) continue;
                operacion.Pagos.Add(new VentaPago
                {
                    IdPago = pago.IdPago,
                    IdMedioDetectado = medio?.Id,
                    Importe = pago.Importe,
                    Moneda = pago.Moneda,
                    Referencia = string.IsNullOrWhiteSpace(pago.MedioPagoOrigen) ? null : pago.MedioPagoOrigen
                });
            }
            operaciones.Add(operacion);
        }
        _db.VentasOperaciones.AddRange(operaciones);

        foreach (var issue in preview.Incidencias)
            _db.VentasIncidencias.Add(NuevaIncidencia(issue, importacion.Id));

        await _db.SaveChangesAsync();
        var nuevasPorIdVenta = operaciones.ToDictionary(x => x.IdVenta, x => x.Id, StringComparer.OrdinalIgnoreCase);
        var ajustesSinOperacion = await _db.VentasAjustes
            .Where(x => x.IdLocal == idLocal &&
                        x.IdOperacion == null &&
                        x.IdVentaOrigen != null &&
                        idsVenta.Contains(x.IdVentaOrigen))
            .ToListAsync();
        foreach (var ajuste in ajustesSinOperacion)
            if (nuevasPorIdVenta.TryGetValue(ajuste.IdVentaOrigen!, out var idOperacion))
                ajuste.IdOperacion = idOperacion;
        await RecalcularConciliacionesAsync(idLocal, importacion.PeriodoDesde, importacion.PeriodoHasta, idUsuario);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        return new VentaImportacionResultadoDto
        {
            Ok = true,
            Mensaje = reemplazos.Count == 0
                ? "Las ventas se cargaron correctamente."
                : "Las ventas se cargaron y reemplazaron a las que ya estaban cargadas.",
            IdsImportaciones = new() { importacion.Id }
        };
    }

    public async Task<VentaImportacionResultadoDto> ConfirmarConsolidadoAsync(
        VentaConsolidadaPreviewDto preview,
        IReadOnlyDictionary<string, int> locales,
        int idUsuario,
        bool reemplazar)
    {
        if (preview.Snapshots.Count == 0 && preview.Ajustes.Count == 0)
            throw new InvalidOperationException("El resumen diario no tiene datos en las hojas HISTORICO ni CONTROL $1.");

        await using var tx = await _db.Database.BeginTransactionAsync();
        var ids = new List<int>();
        foreach (var grupo in locales.GroupBy(x => x.Value))
        {
            var idLocal = grupo.Key;
            var nombres = grupo.Select(x => Normalizar(x.Key)).ToHashSet();
            var snapshots = preview.Snapshots.Where(x => nombres.Contains(Normalizar(x.LocalOrigen))).ToList();
            var ajustes = preview.Ajustes.Where(x => nombres.Contains(Normalizar(x.LocalOrigen))).ToList();
            if (snapshots.Count == 0 && ajustes.Count == 0) continue;

            var existente = await _db.VentasImportaciones
                .Where(x => x.IdLocal == idLocal &&
                            x.HashSHA256 == preview.HashSHA256 &&
                            x.TipoFuente == VentaTipoFuente.FuenteConsolidada)
                .Select(x => x.Id).ToListAsync();
            var fechas = snapshots.Select(x => x.Fecha.Date).Distinct().ToList();
            var colisionSnapshot = await _db.VentasSnapshotsDiarios
                .Where(x => x.IdLocal == idLocal &&
                            fechas.Contains(x.Fecha) &&
                            x.IdImportacionNavigation!.TipoFuente == VentaTipoFuente.FuenteConsolidada)
                .Select(x => x.IdImportacion).Distinct().ToListAsync();
            var reemplazos = existente.Concat(colisionSnapshot).Distinct().ToList();

            if (reemplazos.Count > 0 && !reemplazar)
                throw new InvalidOperationException($"Algunos días de «{grupo.First().Key}» ya estaban cargados. Si querés cargarlos de nuevo, marcá «Reemplazar lo que ya estaba cargado» y confirmá otra vez.");
            if (reemplazos.Count > 0)
                await EliminarImportacionesAsync(reemplazos, VentaTipoFuente.FuenteConsolidada);

            var desde = snapshots.Select(x => x.Fecha).Concat(ajustes.Select(x => x.Fecha)).Min().Date;
            var hasta = snapshots.Select(x => x.Fecha).Concat(ajustes.Select(x => x.Fecha)).Max().Date;
            var importacion = NuevaImportacion(
                idLocal, preview.NombreArchivo, preview.HashSHA256, preview.Formato,
                VentaTipoFuente.FuenteConsolidada, "HISTORICO|CONTROL $1",
                desde, hasta, null, snapshots.Count + ajustes.Count, null,
                snapshots.Sum(x => x.VentaNeta), idUsuario);
            _db.VentasImportaciones.Add(importacion);
            await _db.SaveChangesAsync();
            ids.Add(importacion.Id);

            foreach (var dto in snapshots)
                _db.VentasSnapshotsDiarios.Add(MapSnapshot(dto, importacion.Id, idLocal));

            var idsOrigen = ajustes.Where(x => !string.IsNullOrWhiteSpace(x.IdVentaOrigen))
                .Select(x => x.IdVentaOrigen!).Distinct().ToList();
            var opMap = await _db.VentasOperaciones
                .Where(x => x.IdLocal == idLocal && idsOrigen.Contains(x.IdVenta))
                .ToDictionaryAsync(x => x.IdVenta, x => x.Id);
            foreach (var dto in ajustes)
            {
                opMap.TryGetValue(dto.IdVentaOrigen ?? "", out var idOperacion);
                _db.VentasAjustes.Add(new VentaAjuste
                {
                    IdImportacion = importacion.Id,
                    IdOperacion = idOperacion == 0 ? null : idOperacion,
                    IdLocal = idLocal,
                    Fecha = dto.Fecha.Date,
                    IdVentaOrigen = dto.IdVentaOrigen,
                    NumeroFilaOrigen = dto.NumeroFilaOrigen,
                    ValorOriginal = dto.ValorOriginal,
                    ValorCobrado = dto.ValorCobrado,
                    Diferencia = dto.Diferencia,
                    Categoria = dto.Categoria,
                    Porcentaje = dto.Porcentaje,
                    Regla = dto.Regla,
                    Estado = string.IsNullOrWhiteSpace(dto.Estado) ? VentaAjusteEstado.Revisar : LimitarEstadoAjuste(dto.Estado),
                    Tipo = "CONTROL $1",
                    Importe = dto.Diferencia ?? ((dto.ValorOriginal ?? 0) - (dto.ValorCobrado ?? 0)),
                    Motivo = dto.MotivoAjuste ?? dto.Categoria ?? "Ajuste importado",
                    IdUsuario = idUsuario,
                    FechaRegistra = DateTime.Now,
                    DatosOrigen = JsonSerializer.Serialize(dto)
                });
            }
            foreach (var issue in preview.Incidencias)
                _db.VentasIncidencias.Add(NuevaIncidencia(issue, importacion.Id));

            await _db.SaveChangesAsync();
            await RecalcularConciliacionesAsync(idLocal, desde, hasta, idUsuario);
            await _db.SaveChangesAsync();
        }
        await tx.CommitAsync();
        return new VentaImportacionResultadoDto
        {
            Ok = true,
            Mensaje = "El resumen diario se cargó correctamente.",
            IdsImportaciones = ids
        };
    }

    /// <summary>
    /// Locales a consultar: el pedido (si está entre los permitidos) o todos los permitidos.
    /// null = sin restricción (no se pidió local y no se pasó la lista de locales del usuario).
    /// </summary>
    private static int[]? Alcance(int? idLocal, IReadOnlyCollection<int>? locales)
    {
        if (idLocal > 0)
            return locales is null || locales.Contains(idLocal.Value) ? new[] { idLocal.Value } : Array.Empty<int>();
        return locales?.ToArray();
    }

    public async Task<VentaPaginaDto<VentaTransaccionalListItemDto>> HistorialAsync(
        int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, IReadOnlyCollection<int>? locales = null)
    {
        var query = _db.VentasImportaciones.AsNoTracking().AsQueryable();
        var ids = Alcance(idLocal, locales);
        if (ids is not null) query = query.Where(x => ids.Contains(x.IdLocal));
        if (desde.HasValue) query = query.Where(x => x.PeriodoHasta >= desde.Value.Date);
        if (hasta.HasValue) query = query.Where(x => x.PeriodoDesde <= hasta.Value.Date);
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(x => x.FechaImportacion)
            .Skip((pagina - 1) * tamano).Take(tamano)
            .Select(x => new VentaTransaccionalListItemDto
            {
                Id = x.Id,
                Lote = x.Lote,
                IdLocal = x.IdLocal,
                LocalNombre = x.IdLocalNavigation.Nombre ?? "",
                NombreArchivo = x.NombreArchivo,
                Formato = x.Formato,
                TipoFuente = x.TipoFuente,
                HojaOrigen = x.HojaOrigen,
                Estado = x.Estado,
                PeriodoDesde = x.PeriodoDesde,
                PeriodoHasta = x.PeriodoHasta,
                CantidadRegistros = x.CantidadRegistros,
                TotalDeclarado = x.TotalDeclarado,
                TotalCalculado = x.TotalCalculado,
                FechaImportacion = x.FechaImportacion,
                IncidenciasAbiertas = x.Incidencias.Count(i => i.Estado != "Resuelta" && i.Severidad != "Info" &&
                                                               i.Codigo != "MEDIOS_CONCATENADOS" && i.Codigo != "BASE_SOLAPADA")
            }).ToListAsync();
        return Pagina(total, items);
    }

    public async Task<VentaPaginaDto<VentaOperacionListItemDto>> OperacionesAsync(
        int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? buscar, IReadOnlyCollection<int>? locales = null)
    {
        var query = _db.VentasOperaciones.AsNoTracking().AsQueryable();
        var ids = Alcance(idLocal, locales);
        if (ids is not null) query = query.Where(x => ids.Contains(x.IdLocal));
        if (desde.HasValue) query = query.Where(x => x.FechaNegocio >= desde.Value.Date);
        if (hasta.HasValue) query = query.Where(x => x.FechaNegocio <= hasta.Value.Date);
        if (!string.IsNullOrWhiteSpace(buscar))
            query = query.Where(x => x.IdVenta.Contains(buscar) ||
                                     (x.NroComp != null && x.NroComp.Contains(buscar)) ||
                                     (x.Canal != null && x.Canal.Contains(buscar)));
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(x => x.Fecha).ThenByDescending(x => x.Id)
            .Skip((pagina - 1) * tamano).Take(tamano)
            .Select(x => new VentaOperacionListItemDto
            {
                Id = x.Id,
                IdImportacion = x.IdImportacion,
                IdLocal = x.IdLocal,
                LocalNombre = x.IdLocalNavigation.Nombre ?? "",
                IdVenta = x.IdVenta,
                Fecha = x.Fecha,
                Turno = x.Turno,
                Canal = x.Canal,
                Mesa = x.Mesa,
                TipoComprobante = x.TipoComprobante,
                Subtotal = x.Subtotal,
                Descuento = x.Descuento,
                Total = x.Total,
                ImporteCobrado = x.ImporteCobrado ?? 0,
                Cubiertos = x.Cubiertos ?? 0,
                Anulada = x.Anulada,
                EsNotaCredito = x.Total < 0
            }).ToListAsync();
        return Pagina(total, items);
    }

    private static IOrderedQueryable<T> Ordenar<T, TClave>(IQueryable<T> query, Expression<Func<T, TClave>> clave, bool descendente) =>
        descendente ? query.OrderByDescending(clave) : query.OrderBy(clave);

    /// <summary>
    /// Archivos cargados para la grilla. Columnas: 1 Id, 2 Cargado el, 3 Fechas (período), 4 Local,
    /// 5 Tipo de archivo, 6 Archivo, 7 Filas, 8 Total, 9 Avisos (la 0 son los botones de acción).
    /// </summary>
    public async Task<GridResult<VentaTransaccionalListItemDto>> HistorialGridAsync(
        GridQuery query, int? idLocal, DateTime? desde, DateTime? hasta, IReadOnlyCollection<int>? locales = null)
    {
        var baseQuery = _db.VentasImportaciones.AsNoTracking().AsQueryable();
        var ids = Alcance(idLocal, locales);
        if (ids is not null) baseQuery = baseQuery.Where(x => ids.Contains(x.IdLocal));
        if (desde.HasValue) baseQuery = baseQuery.Where(x => x.PeriodoHasta >= desde.Value.Date);
        if (hasta.HasValue) baseQuery = baseQuery.Where(x => x.PeriodoDesde <= hasta.Value.Date);
        var total = await baseQuery.CountAsync();

        var lista = baseQuery.Select(x => new VentaTransaccionalListItemDto
        {
            Id = x.Id,
            Lote = x.Lote,
            IdLocal = x.IdLocal,
            LocalNombre = x.IdLocalNavigation.Nombre ?? "",
            NombreArchivo = x.NombreArchivo,
            Formato = x.Formato,
            TipoFuente = x.TipoFuente,
            HojaOrigen = x.HojaOrigen,
            Estado = x.Estado,
            PeriodoDesde = x.PeriodoDesde,
            PeriodoHasta = x.PeriodoHasta,
            CantidadRegistros = x.CantidadRegistros,
            TotalDeclarado = x.TotalDeclarado,
            TotalCalculado = x.TotalCalculado,
            FechaImportacion = x.FechaImportacion,
            IncidenciasAbiertas = x.Incidencias.Count(i => i.Estado != "Resuelta" && i.Severidad != "Info" &&
                                                           i.Codigo != "MEDIOS_CONCATENADOS" && i.Codigo != "BASE_SOLAPADA")
        });

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            lista = lista.Where(x => x.NombreArchivo.Contains(s) || x.LocalNombre.Contains(s));
        }

        foreach (var (columna, texto) in query.ColumnSearches)
        {
            var v = (texto ?? "").Trim();
            if (v.Length == 0) continue;
            lista = columna switch
            {
                1 => lista.Where(x => x.Id.ToString().Contains(v)),
                2 => lista.FiltrarFecha(x => x.FechaImportacion, v),
                // «Fechas» es un período: con un día completo trae los archivos que lo cubren.
                3 => GridFilterExtensions.TryParseFechaCompleta(v, out var dia)
                    ? lista.Where(x => x.PeriodoDesde <= dia && x.PeriodoHasta >= dia)
                    : lista.FiltrarFecha(x => x.PeriodoDesde, v),
                4 => lista.Where(x => x.LocalNombre.Contains(v)),
                5 => FiltrarTipoFuente(lista, v),
                6 => lista.Where(x => x.NombreArchivo.Contains(v)),
                7 => lista.FiltrarNumero(x => (decimal)x.CantidadRegistros, v),
                8 => lista.FiltrarNumero(x => x.TotalCalculado, v),
                9 => FiltrarAvisos(lista, v),
                _ => lista
            };
        }

        var filtrados = await lista.CountAsync();
        var desc = query.OrderDesc;
        var ordenada = query.OrderColumn switch
        {
            1 => Ordenar(lista, x => x.Id, desc),
            2 => Ordenar(lista, x => x.FechaImportacion, desc),
            3 => Ordenar(lista, x => x.PeriodoDesde, desc),
            4 => Ordenar(lista, x => x.LocalNombre, desc),
            5 => Ordenar(lista, x => x.TipoFuente, desc),
            6 => Ordenar(lista, x => x.NombreArchivo, desc),
            7 => Ordenar(lista, x => x.CantidadRegistros, desc),
            8 => Ordenar(lista, x => x.TotalCalculado, desc),
            9 => Ordenar(lista, x => x.IncidenciasAbiertas, desc),
            _ => lista.OrderByDescending(x => x.FechaImportacion)
        };
        var items = await ordenada.ThenByDescending(x => x.Id).Paginar(query.Skip, query.Take).ToListAsync();
        return new GridResult<VentaTransaccionalListItemDto> { Total = total, Filtered = filtrados, Items = items };
    }

    private static IQueryable<VentaTransaccionalListItemDto> FiltrarTipoFuente(IQueryable<VentaTransaccionalListItemDto> lista, string v)
    {
        var t = v.ToLowerInvariant();
        if (t.Contains("ticket") || t.Contains("detalle")) return lista.Where(x => x.TipoFuente == VentaTipoFuente.FuenteDetalle);
        if (t.Contains("resumen") || t.Contains("diario") || t.Contains("consolid")) return lista.Where(x => x.TipoFuente == VentaTipoFuente.FuenteConsolidada);
        return lista;
    }

    private static IQueryable<VentaTransaccionalListItemDto> FiltrarAvisos(IQueryable<VentaTransaccionalListItemDto> lista, string v)
    {
        if (v.Contains("orden", StringComparison.OrdinalIgnoreCase)) return lista.Where(x => x.IncidenciasAbiertas == 0);
        if (v.Contains("revis", StringComparison.OrdinalIgnoreCase)) return lista.Where(x => x.IncidenciasAbiertas > 0);
        return lista.FiltrarNumero(x => (decimal)x.IncidenciasAbiertas, v);
    }

    /// <summary>
    /// Ventas para la grilla. Columnas: 1 Fecha, 2 Local, 3 N° de venta, 4 Canal, 5 Turno, 6 Mesa, 7 Comprobante,
    /// 8 Subtotal, 9 Descuento, 10 Total, 11 Cobrado, 12 Estado (la 0 son los botones de acción).
    /// </summary>
    public async Task<GridResultConResumen<VentaOperacionListItemDto, VentaOperacionesResumenDto>> OperacionesGridAsync(
        GridQuery query, int? idLocal, DateTime? desde, DateTime? hasta, IReadOnlyCollection<int>? locales = null)
    {
        var baseQuery = _db.VentasOperaciones.AsNoTracking().AsQueryable();
        var ids = Alcance(idLocal, locales);
        if (ids is not null) baseQuery = baseQuery.Where(x => ids.Contains(x.IdLocal));
        if (desde.HasValue) baseQuery = baseQuery.Where(x => x.FechaNegocio >= desde.Value.Date);
        if (hasta.HasValue) baseQuery = baseQuery.Where(x => x.FechaNegocio <= hasta.Value.Date);
        var total = await baseQuery.CountAsync();

        // La búsqueda general también mira el N° de comprobante, que no es una columna de la grilla.
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            baseQuery = baseQuery.Where(x => x.IdVenta.Contains(s) ||
                                             (x.NroComp != null && x.NroComp.Contains(s)) ||
                                             (x.Canal != null && x.Canal.Contains(s)) ||
                                             (x.Mesa != null && x.Mesa.Contains(s)) ||
                                             (x.IdLocalNavigation.Nombre != null && x.IdLocalNavigation.Nombre.Contains(s)));
        }

        var lista = baseQuery.Select(x => new VentaOperacionListItemDto
        {
            Id = x.Id,
            IdImportacion = x.IdImportacion,
            IdLocal = x.IdLocal,
            LocalNombre = x.IdLocalNavigation.Nombre ?? "",
            IdVenta = x.IdVenta,
            Fecha = x.Fecha,
            Turno = x.Turno,
            Canal = x.Canal,
            Mesa = x.Mesa,
            TipoComprobante = x.TipoComprobante,
            Subtotal = x.Subtotal,
            Descuento = x.Descuento,
            Total = x.Total,
            ImporteCobrado = x.ImporteCobrado ?? 0,
            Cubiertos = x.Cubiertos ?? 0,
            Anulada = x.Anulada,
            EsNotaCredito = x.Total < 0
        });

        foreach (var (columna, texto) in query.ColumnSearches)
        {
            var v = (texto ?? "").Trim();
            if (v.Length == 0) continue;
            lista = columna switch
            {
                1 => lista.FiltrarFecha(x => x.Fecha, v),
                2 => lista.Where(x => x.LocalNombre.Contains(v)),
                3 => lista.Where(x => x.IdVenta.Contains(v)),
                4 => lista.Where(x => x.Canal != null && x.Canal.Contains(v)),
                5 => lista.Where(x => x.Turno != null && x.Turno.Contains(v)),
                6 => lista.Where(x => x.Mesa != null && x.Mesa.Contains(v)),
                7 => lista.Where(x => x.TipoComprobante != null && x.TipoComprobante.Contains(v)),
                8 => lista.FiltrarNumero(x => x.Subtotal, v),
                9 => lista.FiltrarNumero(x => x.Descuento, v),
                10 => lista.FiltrarNumero(x => x.Total, v),
                11 => lista.FiltrarNumero(x => x.ImporteCobrado, v),
                12 => FiltrarEstadoVenta(lista, v),
                _ => lista
            };
        }

        var filtrados = await lista.CountAsync();
        var resumen = await ResumenOperacionesAsync(lista, filtrados);
        var desc = query.OrderDesc;
        var ordenada = query.OrderColumn switch
        {
            1 => Ordenar(lista, x => x.Fecha, desc),
            2 => Ordenar(lista, x => x.LocalNombre, desc),
            3 => Ordenar(lista, x => x.IdVenta, desc),
            4 => Ordenar(lista, x => x.Canal, desc),
            5 => Ordenar(lista, x => x.Turno, desc),
            6 => Ordenar(lista, x => x.Mesa, desc),
            7 => Ordenar(lista, x => x.TipoComprobante, desc),
            8 => Ordenar(lista, x => x.Subtotal, desc),
            9 => Ordenar(lista, x => x.Descuento, desc),
            10 => Ordenar(lista, x => x.Total, desc),
            11 => Ordenar(lista, x => x.ImporteCobrado, desc),
            12 => Ordenar(lista, x => x.Anulada ? 2 : x.EsNotaCredito ? 1 : 0, desc),
            _ => lista.OrderByDescending(x => x.Fecha)
        };
        var items = await ordenada.ThenByDescending(x => x.Id).Paginar(query.Skip, query.Take).ToListAsync();
        return new GridResultConResumen<VentaOperacionListItemDto, VentaOperacionesResumenDto>
        {
            Total = total,
            Filtered = filtrados,
            Items = items,
            Resumen = resumen
        };
    }

    /// <summary>Agrega importes y cantidades sobre el mismo IQueryable ya filtrado (no sobre la página).</summary>
    private static async Task<VentaOperacionesResumenDto> ResumenOperacionesAsync(
        IQueryable<VentaOperacionListItemDto> lista, int filtrados)
    {
        if (filtrados <= 0) return new VentaOperacionesResumenDto();

        var anuladas = await lista.CountAsync(x => x.Anulada);
        var notas = await lista.CountAsync(x => !x.Anulada && x.EsNotaCredito);
        var activas = filtrados - anuladas;
        var vendibles = lista.Where(x => !x.Anulada);
        var totalVendido = activas == 0 ? 0m : await vendibles.SumAsync(x => x.Total);
        var totalCobrado = activas == 0 ? 0m : await vendibles.SumAsync(x => x.ImporteCobrado);
        var totalDescuentos = activas == 0 ? 0m : await vendibles.SumAsync(x => x.Descuento);
        var cubiertos = activas == 0 ? 0 : await vendibles.SumAsync(x => x.Cubiertos);
        return new VentaOperacionesResumenDto
        {
            Cantidad = filtrados,
            CantidadActivas = activas,
            CantidadAnuladas = anuladas,
            CantidadNotasCredito = notas,
            TotalVendido = totalVendido,
            TotalCobrado = totalCobrado,
            TotalDescuentos = totalDescuentos,
            Cubiertos = cubiertos,
            TicketPromedio = activas == 0 ? 0m : totalVendido / activas
        };
    }

    /// <summary>Estado como se ve en pantalla: Válida, Anulada o Nota de crédito (la anulada tiene prioridad).</summary>
    private static IQueryable<VentaOperacionListItemDto> FiltrarEstadoVenta(IQueryable<VentaOperacionListItemDto> lista, string v)
    {
        var t = v.ToLowerInvariant();
        if (t.StartsWith("anul")) return lista.Where(x => x.Anulada);
        if (t.StartsWith("nota")) return lista.Where(x => !x.Anulada && x.EsNotaCredito);
        if (t.StartsWith("v") || t.StartsWith("act")) return lista.Where(x => !x.Anulada && !x.EsNotaCredito);
        return lista;
    }

    public async Task<VentaOperacionDetalleDto?> ObtenerOperacionAsync(long id, IReadOnlyCollection<int>? locales = null)
    {
        var detalle = await ObtenerOperacionBaseAsync(id);
        if (detalle is null || (locales is not null && !locales.Contains(detalle.IdLocal))) return null;

        detalle.Ajustes = await _db.VentasAjustes.AsNoTracking()
            .Where(a => a.IdOperacion == id)
            .OrderBy(a => a.Id)
            .Select(a => new VentaAjusteOperacionDto
            {
                ValorOriginal = a.ValorOriginal,
                ValorCobrado = a.ValorCobrado,
                Diferencia = a.Diferencia,
                Categoria = a.Categoria,
                Motivo = a.Motivo,
                Estado = a.Estado,
                NumeroFilaOrigen = a.NumeroFilaOrigen
            }).ToListAsync();

        // Avisos de esta venta: los que quedaron ligados a ella y los de la carga que mencionan su fila del Excel.
        var idImportacion = detalle.IdImportacion;
        var textoFila = detalle.NumeroFilaOrigen.HasValue ? "ila " + detalle.NumeroFilaOrigen.Value : null;
        var avisos = await _db.VentasIncidencias.AsNoTracking()
            .Where(i => i.IdOperacion == id ||
                        (textoFila != null && i.IdOperacion == null &&
                         i.IdImportacion == idImportacion &&
                         i.Descripcion.Contains(textoFila)))
            .OrderBy(i => i.Id)
            .Take(200)
            .Select(i => new VentaIncidenciaDto
            {
                Id = i.Id,
                IdImportacion = i.IdImportacion,
                IdOperacion = i.IdOperacion,
                Tipo = i.Tipo,
                Severidad = i.Severidad,
                Estado = i.Estado,
                Codigo = i.Codigo,
                Descripcion = i.Descripcion,
                FechaRegistra = i.FechaRegistra
            }).ToListAsync();

        var fila = detalle.NumeroFilaOrigen;
        detalle.Avisos = avisos.Where(i => i.IdOperacion == id ||
            (fila != null &&
             !i.Descripcion.StartsWith("Hoja ", StringComparison.OrdinalIgnoreCase) &&
             System.Text.RegularExpressions.Regex.IsMatch(i.Descripcion, $@"\bfila\s+{fila}\b",
                 System.Text.RegularExpressions.RegexOptions.IgnoreCase))).ToList();
        return detalle;
    }

    private Task<VentaOperacionDetalleDto?> ObtenerOperacionBaseAsync(long id) =>
        _db.VentasOperaciones.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new VentaOperacionDetalleDto
            {
                FechaNegocio = x.FechaNegocio,
                Recargo = x.Recargo,
                Impuestos = x.Impuestos,
                TotalOrigen = x.TotalOrigen,
                IdCliente = x.IdCliente,
                TarjetaVip = x.TarjetaVip,
                PuntoDeVenta = x.PuntoDeVenta,
                Identificador = x.Identificador,
                NumeroFilaOrigen = x.NumeroFilaOrigen,
                FechaAnulacion = x.FechaAnulacion,
                MotivoAnulacion = x.MotivoAnulacion,
                ImportacionArchivo = x.IdImportacionNavigation.NombreArchivo,
                ImportacionTipoFuente = x.IdImportacionNavigation.TipoFuente,
                ImportacionHoja = x.IdImportacionNavigation.HojaOrigen,
                ImportacionFecha = x.IdImportacionNavigation.FechaImportacion,
                Id = x.Id,
                IdImportacion = x.IdImportacion,
                IdLocal = x.IdLocal,
                LocalNombre = x.IdLocalNavigation.Nombre ?? "",
                IdVenta = x.IdVenta,
                Fecha = x.Fecha,
                Turno = x.Turno,
                Canal = x.Canal,
                Mesa = x.Mesa,
                TipoComprobante = x.TipoComprobante,
                Subtotal = x.Subtotal,
                Descuento = x.Descuento,
                Total = x.Total,
                ImporteCobrado = x.ImporteCobrado ?? 0,
                Cubiertos = x.Cubiertos ?? 0,
                Anulada = x.Anulada,
                EsNotaCredito = x.Total < 0,
                Cliente = x.ClienteNombre,
                Mozo = x.MozoNombre ?? x.Mozo,
                RazonSocial = x.RazonSocial,
                NumeroDocumento = x.NumeroDocumento,
                NroComp = x.NroComp,
                Concepto = x.Concepto,
                FormaPagoOriginal = x.FormaPagoOriginal,
                Pagos = x.Pagos.Select(p => new VentaPagoDetalleDto
                {
                    Medio = p.IdMedioDetectadoNavigation != null ? p.IdMedioDetectadoNavigation.NombreOrigen : (p.Referencia ?? ""),
                    Importe = p.Importe,
                    Moneda = p.Moneda,
                    Referencia = p.Referencia
                }).ToList()
            }).FirstOrDefaultAsync();

    public async Task<VentaDashboardCompletoDto> DashboardAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null)
    {
        var q = FiltrarOperaciones(idLocal, desde, hasta, locales);
        var ops = await q.Select(x => new
        {
            x.Total, x.Subtotal, x.Descuento, x.Impuestos, x.Anulada, x.Cubiertos,
            x.Canal, x.Turno, x.ImporteCobrado
        }).ToListAsync();
        var ajustes = await FiltrarAjustes(idLocal, desde, hasta, locales).SumAsync(x => (decimal?)x.Importe) ?? 0;
        var conciliaciones = await CalcularControlDiarioAsync(idLocal, desde, hasta, locales);
        var snapshots = await SerieDiariaAsync(idLocal, desde, hasta, locales);
        var activas = ops.Where(x => !x.Anulada).ToList();
        var bruta = snapshots.Sum(x => x.VentaBruta);
        var notas = snapshots.Sum(x => x.NotaCredito ?? 0);
        var neta = snapshots.Sum(x => x.VentaNeta);
        var salon = snapshots.Sum(x => x.VentaSalonTotal ?? 0);
        var fueraSalon = snapshots.Sum(x => x.VentaFueraSalonTotal ?? 0);
        var canales = activas.GroupBy(x => x.Canal ?? "Sin canal")
            .Select(x => new VentaDimensionDto { Nombre = x.Key, Importe = x.Sum(y => y.Total), Cantidad = x.Count() })
            .OrderByDescending(x => x.Importe).ToList();
        var turnos = activas.GroupBy(x => x.Turno ?? "Sin turno")
            .Select(x => new VentaDimensionDto { Nombre = x.Key, Importe = x.Sum(y => y.Total), Cantidad = x.Count() })
            .OrderByDescending(x => x.Importe).ToList();
        var diasCalendario = Math.Max(0, (hasta.Date - desde.Date).Days + 1);
        var localesConsultados = Alcance(idLocal, locales)?.Length ?? await _db.Locales.AsNoTracking().CountAsync();
        var diasEsperados = diasCalendario * localesConsultados;
        var detalleDias = await q.Select(x => new { x.IdLocal, x.FechaNegocio }).Distinct().CountAsync();
        var consolidadoDias = snapshots.Count(x => x.IdImportacion.HasValue);
        var completos = conciliaciones.Count(x => x.Estado is "Conciliado" or "Tolerancia");
        var cantidadOperaciones = snapshots.Sum(x => x.CantidadOperaciones);
        return new VentaDashboardCompletoDto
        {
            Desde = desde.Date,
            Hasta = hasta.Date,
            VentaBruta = bruta,
            NotaCredito = notas,
            VentaNotasCredito = notas,
            VentaNeta = neta,
            VentaAnulada = ops.Where(x => x.Anulada).Sum(x => x.Total),
            VentaSalon = salon,
            VentaFueraSalon = fueraSalon,
            TotalCobrado = snapshots.Sum(x => x.TotalCobrado),
            Descuentos = activas.Sum(x => x.Descuento),
            Impuestos = activas.Sum(x => x.Impuestos),
            Ajustes = ajustes,
            DiferenciaConciliacion = conciliaciones.Sum(x => x.Diferencia),
            Operaciones = cantidadOperaciones,
            OperacionesAnuladas = snapshots.Sum(x => x.CantidadAnuladas),
            Pedidos = snapshots.Sum(x => x.PedidosTotal ?? x.CantidadOperaciones),
            Cubiertos = snapshots.Sum(x => x.Cubiertos ?? 0),
            CierreZNeto = snapshots.Sum(x => x.CierreZNeto ?? 0),
            TicketPromedio = cantidadOperaciones == 0 ? 0 : neta / cantidadOperaciones,
            SerieDiaria = snapshots,
            MediosPago = await MediosAsync(idLocal, desde, hasta, locales),
            Canales = canales,
            Turnos = turnos,
            Locales = await LocalesAsync(desde, hasta, locales),
            Completitud = new VentaCompletitudDto
            {
                DiasEsperados = diasEsperados,
                DiasConDetalle = detalleDias,
                DiasConConsolidado = consolidadoDias,
                DiasCompletos = completos,
                Porcentaje = diasEsperados <= 0 ? 0 : Math.Min(100, completos * 100m / diasEsperados)
            }
        };
    }

    public async Task<List<VentaSnapshotDiarioDto>> SerieDiariaAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null)
    {
        var query = _db.VentasSnapshotsDiarios.AsNoTracking()
            .Where(x => x.Fecha >= desde.Date &&
                        x.Fecha <= hasta.Date &&
                        x.IdImportacionNavigation!.TipoFuente == VentaTipoFuente.FuenteConsolidada);
        var ids = Alcance(idLocal, locales);
        if (ids is not null) query = query.Where(x => ids.Contains(x.IdLocal));
        var importados = await query
            .Select(x => new VentaSnapshotDiarioDto
            {
                Id = x.Id,
                IdImportacion = x.IdImportacion,
                Fecha = x.Fecha,
                IdLocal = x.IdLocal,
                LocalNombre = x.IdLocalNavigation.Nombre,
                CantidadOperaciones = x.CantidadOperaciones,
                CantidadAnuladas = x.CantidadAnuladas,
                VentaBruta = x.VentaBruta,
                NotaCredito = x.NotaCredito,
                VentaNeta = x.VentaNeta,
                VentaFueraSalonDia = x.VentaFueraSalonDia,
                VentaFueraSalonNoche = x.VentaFueraSalonNoche,
                VentaFueraSalonTotal = x.VentaFueraSalonTotal,
                VentaSalonDia = x.VentaSalonDia,
                VentaSalonNoche = x.VentaSalonNoche,
                VentaSalonTotal = x.VentaSalonTotal,
                PedidosRetiro = x.PedidosRetiro,
                PedidosDomicilio = x.PedidosDomicilio,
                PedidosYa = x.PedidosYa,
                PedidosTotal = x.PedidosTotal,
                Cubiertos = x.Cubiertos,
                SushiGift = x.SushiGift,
                ValorizacionSushiGift = x.ValorizacionSushiGift,
                CierreZBruto = x.CierreZBruto,
                CierreZNotas = x.CierreZNotas,
                CierreZNeto = x.CierreZNeto,
                PorcentajeZ = x.PorcentajeZ,
                EstadoCompletitud = x.EstadoCompletitud,
                TotalCobrado = x.TotalCobrado
            }).ToListAsync();

        var operaciones = await FiltrarOperaciones(idLocal, desde, hasta, locales)
            .Include(x => x.Pagos)
            .Include(x => x.IdLocalNavigation)
            .ToListAsync();
        var derivados = operaciones
            .GroupBy(x => new { x.IdLocal, x.FechaNegocio })
            .ToDictionary(x => (x.Key.IdLocal, x.Key.FechaNegocio), DerivarSnapshot);
        var importadosPorClave = importados.ToDictionary(x => (x.IdLocal, x.Fecha.Date));

        foreach (var pair in derivados)
        {
            if (importadosPorClave.TryGetValue(pair.Key, out var importado))
            {
                importado.CantidadOperaciones = pair.Value.CantidadOperaciones;
                importado.CantidadAnuladas = pair.Value.CantidadAnuladas;
                importado.TotalCobrado = pair.Value.TotalCobrado;
            }
            else
            {
                importadosPorClave[pair.Key] = pair.Value;
            }
        }
        return importadosPorClave.Values.OrderBy(x => x.Fecha).ThenBy(x => x.IdLocal).ToList();
    }

    public async Task<List<VentaDimensionDto>> CanalesAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null)
    {
        var rows = await FiltrarOperaciones(idLocal, desde, hasta, locales).Where(x => !x.Anulada)
            .GroupBy(x => x.Canal ?? "Sin canal")
            .Select(x => new VentaDimensionDto { Nombre = x.Key, Importe = x.Sum(y => y.Total), Cantidad = x.Count() })
            .ToListAsync();
        return rows.OrderByDescending(x => x.Importe).ToList();
    }

    public async Task<List<VentaMedioPagoResumenDto>> MediosAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null)
    {
        var query = _db.VentasPagos.AsNoTracking()
            .Where(x => x.IdOperacionNavigation.FechaNegocio >= desde.Date &&
                        x.IdOperacionNavigation.FechaNegocio <= hasta.Date &&
                        !x.IdOperacionNavigation.Anulada);
        var ids = Alcance(idLocal, locales);
        if (ids is not null) query = query.Where(x => ids.Contains(x.IdOperacionNavigation.IdLocal));
        return await query.GroupBy(x => new
            {
                x.IdMedioDetectadoNavigation!.IdMedioPago,
                x.IdMedioDetectadoNavigation.NombreOrigen
            })
            .Select(x => new VentaMedioPagoResumenDto
            {
                IdMedioPago = x.Key.IdMedioPago,
                Nombre = x.Key.NombreOrigen ?? "Sin forma de pago",
                Importe = x.Sum(y => y.Importe),
                Cantidad = x.Count(),
                Vinculado = x.Key.IdMedioPago.HasValue
            }).OrderByDescending(x => x.Importe).ToListAsync();
    }

    public async Task<List<VentaDimensionDto>> LocalesAsync(DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null)
    {
        var serie = await SerieDiariaAsync(null, desde, hasta, locales);
        return serie.GroupBy(x => new { x.IdLocal, x.LocalNombre })
            .Select(x => new VentaDimensionDto
            {
                Nombre = x.Key.LocalNombre ?? ("Local " + x.Key.IdLocal),
                Importe = x.Sum(y => y.VentaNeta),
                Cantidad = x.Sum(y => y.CantidadOperaciones)
            }).OrderByDescending(x => x.Importe).ToList();
    }

    public async Task<VentaClienteRankingDto> RankingClientesAsync(
        int pagina, int tamano, int? idLocal, DateTime desde, DateTime hasta,
        string? buscar, string? orden, IReadOnlyCollection<int>? locales = null)
    {
        var baseQuery = FiltrarOperacionesConCliente(idLocal, desde, hasta, locales, buscar);
        var keyed = baseQuery.Select(x => new
        {
            Clave = x.IdCliente != null && x.IdCliente != ""
                ? "id|" + x.IdCliente
                : x.NumeroDocumento != null && x.NumeroDocumento != ""
                    ? "doc|" + x.NumeroDocumento
                    : "nom|" + (x.ClienteNombre ?? x.RazonSocial ?? ""),
            Nombre = x.ClienteNombre ?? x.RazonSocial ?? x.IdCliente ?? x.NumeroDocumento ?? "Sin nombre",
            Documento = x.NumeroDocumento,
            IdCliente = x.IdCliente,
            x.Total,
            Cobrado = x.ImporteCobrado ?? 0m,
            x.FechaNegocio
        });

        var agrupado = keyed.GroupBy(x => x.Clave).Select(g => new
        {
            Clave = g.Key,
            Nombre = g.Max(x => x.Nombre) ?? "Sin nombre",
            Documento = g.Max(x => x.Documento),
            IdCliente = g.Max(x => x.IdCliente),
            CantidadVentas = g.Count(),
            MontoTotal = g.Sum(x => x.Total),
            MontoCobrado = g.Sum(x => x.Cobrado),
            PrimeraCompra = (DateTime?)g.Min(x => x.FechaNegocio),
            UltimaCompra = (DateTime?)g.Max(x => x.FechaNegocio)
        });

        var porCantidad = string.Equals(orden, "cantidad", StringComparison.OrdinalIgnoreCase);
        var ordenado = porCantidad
            ? agrupado.OrderByDescending(x => x.CantidadVentas).ThenByDescending(x => x.MontoTotal).ThenBy(x => x.Nombre)
            : agrupado.OrderByDescending(x => x.MontoTotal).ThenByDescending(x => x.CantidadVentas).ThenBy(x => x.Nombre);

        var clientesDistintos = await agrupado.CountAsync();
        var resumen = await keyed.GroupBy(_ => 1).Select(g => new
        {
            Ventas = g.Count(),
            Monto = g.Sum(x => x.Total)
        }).FirstOrDefaultAsync();

        var page = Math.Max(1, pagina);
        var size = Math.Clamp(tamano <= 0 ? 25 : tamano, 1, 200);
        var rows = await ordenado.Skip((page - 1) * size).Take(size).ToListAsync();
        var offset = (page - 1) * size;
        return new VentaClienteRankingDto
        {
            Total = clientesDistintos,
            ClientesDistintos = clientesDistintos,
            VentasConCliente = resumen?.Ventas ?? 0,
            MontoTotalClientes = resumen?.Monto ?? 0m,
            Items = rows.Select((x, i) => new VentaClienteRankingItemDto
            {
                Clave = x.Clave,
                Nombre = x.Nombre,
                Documento = x.Documento,
                IdCliente = x.IdCliente,
                Posicion = offset + i + 1,
                CantidadVentas = x.CantidadVentas,
                MontoTotal = x.MontoTotal,
                MontoCobrado = x.MontoCobrado,
                TicketPromedio = x.CantidadVentas == 0 ? 0 : x.MontoTotal / x.CantidadVentas,
                PrimeraCompra = x.PrimeraCompra,
                UltimaCompra = x.UltimaCompra
            }).ToList()
        };
    }

    public async Task<VentaPaginaDto<VentaOperacionListItemDto>> RankingClienteVentasAsync(
        string clave, int pagina, int tamano, int? idLocal, DateTime desde, DateTime hasta,
        IReadOnlyCollection<int>? locales = null)
    {
        var page = Math.Max(1, pagina);
        var size = Math.Clamp(tamano <= 0 ? 25 : tamano, 1, 200);
        if (string.IsNullOrWhiteSpace(clave))
            return new VentaPaginaDto<VentaOperacionListItemDto> { Total = 0, Items = Array.Empty<VentaOperacionListItemDto>() };

        var query = FiltrarPorClaveCliente(
            FiltrarOperaciones(idLocal, desde, hasta, locales).Where(x => !x.Anulada),
            clave.Trim());
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(x => x.Fecha).ThenByDescending(x => x.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(x => new VentaOperacionListItemDto
            {
                Id = x.Id,
                IdImportacion = x.IdImportacion,
                IdLocal = x.IdLocal,
                LocalNombre = x.IdLocalNavigation.Nombre ?? "",
                IdVenta = x.IdVenta,
                Fecha = x.Fecha,
                Turno = x.Turno,
                Canal = x.Canal,
                Mesa = x.Mesa,
                TipoComprobante = x.TipoComprobante,
                Subtotal = x.Subtotal,
                Descuento = x.Descuento,
                Total = x.Total,
                ImporteCobrado = x.ImporteCobrado ?? 0,
                Cubiertos = x.Cubiertos ?? 0,
                Anulada = x.Anulada,
                EsNotaCredito = x.Total < 0
            }).ToListAsync();
        return new VentaPaginaDto<VentaOperacionListItemDto> { Total = total, Items = items };
    }

    public async Task<VentaControlDiarioDto> ConciliacionesAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null)
    {
        var items = await CalcularControlDiarioAsync(idLocal, desde.Date, hasta.Date, locales);
        var resumenes = _db.VentasSnapshotsDiarios.AsNoTracking()
            .Where(x => x.IdImportacionNavigation!.TipoFuente == VentaTipoFuente.FuenteConsolidada);
        var ids = Alcance(idLocal, locales);
        if (ids is not null) resumenes = resumenes.Where(x => ids.Contains(x.IdLocal));
        return new VentaControlDiarioDto
        {
            Items = items,
            Total = items.Count,
            HayResumenDiario = await resumenes.AnyAsync(),
            DiasCoinciden = items.Count(x => x.Estado is "Conciliado" or "Tolerancia"),
            DiasConDiferencia = items.Count(x => x.Estado == "DiferenciaMaterial"),
            DiasSinResumen = items.Count(x => x.TotalSnapshot is null),
            DiasSinTickets = items.Count(x => x.TotalDetalle is null)
        };
    }

    /// <summary>
    /// Resultado del control con lo que haya cargado: tickets solos, resumen solos, o los dos + cierre Z.
    /// </summary>
    private static string EstadoControlDiario(
        bool hayTickets, bool hayResumen, decimal? cierreZ, decimal detalle, decimal ventaNeta, decimal diferenciaCobro)
    {
        if (!hayResumen) return hayTickets ? "FaltaConsolidado" : "FaltaDetalle";
        if (!cierreZ.HasValue) return "FaltaZ";

        var diffs = new List<decimal> { Math.Abs(ventaNeta - cierreZ.Value) };
        if (hayTickets)
        {
            diffs.Add(Math.Abs(detalle - ventaNeta));
            diffs.Add(Math.Abs(detalle - cierreZ.Value));
            diffs.Add(Math.Abs(diferenciaCobro));
        }
        var maxDiff = diffs.Max();
        return maxDiff <= 0.01m ? "Conciliado"
            : maxDiff <= 100m ? "Tolerancia"
            : "DiferenciaMaterial";
    }

    /// <summary>
    /// Une las diferencias anotadas en la hoja CONTROL $1 con las que se ven en el Excel por ticket
    /// (total menos descuento distinto de lo cobrado). Si una venta ya tiene su fila en CONTROL $1, no se repite.
    /// </summary>
    public async Task<VentaDiferenciasCobroDto> AjustesAsync(
        int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? estado, IReadOnlyCollection<int>? locales = null)
    {
        var (todos, desdeTickets, desdeResumen) = await CargarAjustesAsync(idLocal, desde, hasta, estado, locales);
        var items = todos
            .OrderByDescending(x => x.Fecha)
            .ThenBy(x => x.LocalNombre)
            .ThenByDescending(x => x.NumeroFilaOrigen)
            .Skip((pagina - 1) * tamano).Take(tamano)
            .ToList();
        var resumen = ResumenAjustes(todos, desdeTickets, desdeResumen);
        resumen.Items = items;
        return resumen;
    }

    private static VentaDiferenciasCobroDto ResumenAjustes(List<VentaAjusteDto> todos, int desdeTickets, int desdeResumen) => new()
    {
        Total = todos.Count,
        CobradoDeMenos = todos.Where(x => x.Diferencia > 0).Sum(x => x.Diferencia ?? 0),
        CobradoDeMas = todos.Where(x => x.Diferencia < 0).Sum(x => -(x.Diferencia ?? 0)),
        DesdeTickets = desdeTickets,
        DesdeResumenDiario = desdeResumen
    };

    private async Task<(List<VentaAjusteDto> Todos, int DesdeTickets, int DesdeResumen)> CargarAjustesAsync(
        int? idLocal, DateTime? desde, DateTime? hasta, string? estado, IReadOnlyCollection<int>? locales)
    {
        var nombresLocales = await _db.Locales.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Nombre ?? "");

        var ids = Alcance(idLocal, locales);
        var q = _db.VentasAjustes.AsNoTracking().AsQueryable();
        if (ids is not null) q = q.Where(x => ids.Contains(x.IdLocal));
        if (desde.HasValue) q = q.Where(x => x.Fecha >= desde.Value.Date);
        if (hasta.HasValue) q = q.Where(x => x.Fecha <= hasta.Value.Date);
        if (!string.IsNullOrWhiteSpace(estado)) q = q.Where(x => x.Estado == estado);
        var delResumen = await q
            .Select(x => new VentaAjusteDto
            {
                Id = x.Id,
                IdImportacion = x.IdImportacion,
                IdOperacion = x.IdOperacion,
                IdLocal = x.IdLocal,
                Fecha = x.Fecha,
                IdVentaOrigen = x.IdVentaOrigen,
                NumeroFilaOrigen = x.NumeroFilaOrigen,
                ValorOriginal = x.ValorOriginal,
                ValorCobrado = x.ValorCobrado,
                Diferencia = x.Diferencia ?? ((x.ValorOriginal ?? 0) - (x.ValorCobrado ?? 0)),
                Categoria = x.Categoria,
                Porcentaje = x.Porcentaje,
                Regla = x.Regla,
                Estado = x.Estado,
                Motivo = x.Motivo,
                Fuente = VentaTipoFuente.FuenteConsolidada,
                TotalVenta = x.IdOperacionNavigation != null ? (x.IdOperacionNavigation.TotalOrigen ?? x.IdOperacionNavigation.Subtotal) : null,
                Descuento = x.IdOperacionNavigation != null ? x.IdOperacionNavigation.Descuento : null
            }).ToListAsync();

        var deTickets = new List<VentaAjusteDto>();
        if (string.IsNullOrWhiteSpace(estado) || estado.Equals(VentaAjusteEstado.Revisar, StringComparison.OrdinalIgnoreCase))
        {
            var ops = _db.VentasOperaciones.AsNoTracking().Where(x => !x.Anulada);
            if (ids is not null) ops = ops.Where(x => ids.Contains(x.IdLocal));
            if (desde.HasValue) ops = ops.Where(x => x.FechaNegocio >= desde.Value.Date);
            if (hasta.HasValue) ops = ops.Where(x => x.FechaNegocio <= hasta.Value.Date);
            var candidatas = await ops
                .Where(x => !_db.VentasAjustes.Any(a => a.IdOperacion == x.Id))
                .Select(x => new
                {
                    x.Id, x.IdImportacion, x.IdLocal, x.FechaNegocio, x.IdVenta, x.NumeroFilaOrigen, x.Descuento,
                    Total = x.TotalOrigen ?? x.Subtotal,
                    Cobrado = x.Pagos.Any() ? x.Pagos.Sum(p => p.Importe) : (x.ImporteCobrado ?? x.Total)
                })
                .Where(x => x.Total - x.Descuento - x.Cobrado > 0.01m || x.Cobrado - (x.Total - x.Descuento) > 0.01m)
                .ToListAsync();
            deTickets = candidatas.Select(x =>
            {
                var original = x.Total - x.Descuento;
                return new VentaAjusteDto
                {
                    IdImportacion = x.IdImportacion,
                    IdOperacion = x.Id,
                    IdLocal = x.IdLocal,
                    Fecha = x.FechaNegocio,
                    IdVentaOrigen = x.IdVenta,
                    NumeroFilaOrigen = x.NumeroFilaOrigen,
                    ValorOriginal = original,
                    ValorCobrado = x.Cobrado,
                    Diferencia = original - x.Cobrado,
                    Estado = VentaAjusteEstado.Revisar,
                    Motivo = MotivoDiferenciaTicket(x.Total, x.Descuento, x.Cobrado),
                    Fuente = VentaTipoFuente.FuenteDetalle,
                    TotalVenta = x.Total,
                    Descuento = x.Descuento
                };
            }).ToList();
        }

        var todos = delResumen.Concat(deTickets).ToList();
        foreach (var x in todos)
        {
            x.LocalNombre = nombresLocales.GetValueOrDefault(x.IdLocal) ?? $"Local {x.IdLocal}";
            x.MotivoTexto = TextoMotivoAjuste(x);
            x.ReglaTexto = EsDeTickets(x) ? "" : TextoReglaAjuste(string.IsNullOrWhiteSpace(x.Motivo) ? x.Regla : x.Motivo);
        }
        return (todos, deTickets.Count, delResumen.Count);
    }

    /* ---- Textos de las diferencias de cobro (los mismos que ve el usuario en pantalla) ---- */
    private static readonly Dictionary<string, string> CategoriasAjuste = new()
    {
        ["normal"] = "Cobrada a $ 1 sin motivo anotado",
        ["direccion"] = "Invitación de la dirección",
        ["familia"] = "Invitación a familia",
        ["sushigift"] = "Pagada con Sushi Gift (tarjeta de regalo)"
    };

    private static bool EsDeTickets(VentaAjusteDto x) =>
        string.Equals(x.Fuente, VentaTipoFuente.FuenteDetalle, StringComparison.OrdinalIgnoreCase);

    private static string ClaveCategoria(string? texto) =>
        new string((texto ?? "").Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => c < 128 && char.IsLetterOrDigit(c)).ToArray()).ToLowerInvariant();

    /// <summary>«MESA IGUAL 1000» → «Mesa igual 1000»: si viene todo en mayúsculas se pasa a minúsculas con la primera en mayúscula.</summary>
    private static string Capitalizar(string? texto)
    {
        var t = (texto ?? "").Trim();
        return t.Length > 0 && t == t.ToUpperInvariant() && t.Any(char.IsLetter) ? char.ToUpperInvariant(t[0]) + t[1..].ToLowerInvariant() : t;
    }

    /// <summary>Las reglas de la hoja CONTROL $1 vienen como «MESA IGUAL 1000» o «RAZONSOCIAL CONTIENE …».</summary>
    private static string TextoReglaAjuste(string? crudo)
    {
        var t = (crudo ?? "").Trim();
        if (t.Length == 0 || Regex.IsMatch(t, @"^(normal|ajuste importado)$", RegexOptions.IgnoreCase)) return "";
        var m = Regex.Match(t, @"^mesa\s+igual\s+(.+)$", RegexOptions.IgnoreCase);
        if (m.Success) return $"Mesa {m.Groups[1].Value.Trim()}";
        m = Regex.Match(t, @"^raz[oó]n\s*social\s+contiene\s+(.+)$", RegexOptions.IgnoreCase);
        if (m.Success)
            return "A nombre de " + CultureInfo.GetCultureInfo("es-AR").TextInfo.ToTitleCase(m.Groups[1].Value.Trim().ToLowerInvariant());
        if (Regex.IsMatch(t, @"^sushi\s*gift\s+es\s+si$", RegexOptions.IgnoreCase)) return "Se usó una Sushi Gift";
        return Capitalizar(t);
    }

    private static string TextoMotivoAjuste(VentaAjusteDto x)
    {
        if (EsDeTickets(x)) return string.IsNullOrWhiteSpace(x.Motivo) ? "Diferencia entre el total con descuento y lo cobrado" : x.Motivo!;
        if (CategoriasAjuste.TryGetValue(ClaveCategoria(x.Categoria), out var conocida)) return conocida;
        var categoria = Capitalizar(x.Categoria);
        if (categoria.Length > 0) return categoria;
        var regla = TextoReglaAjuste(string.IsNullOrWhiteSpace(x.Motivo) ? x.Regla : x.Motivo);
        return regla.Length > 0 ? regla : "Sin motivo anotado";
    }

    private static bool Tiene(string? texto, string buscado) =>
        texto != null && texto.Contains(buscado, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Diferencias de cobro para la grilla. Columnas: 1 Fecha, 2 Local, 3 N° de venta, 4 Motivo, 5 Precio original,
    /// 6 Cobrado, 7 Diferencia (en valor absoluto, como se ve), 8 Estado (la 0 son los botones de acción).
    /// </summary>
    public async Task<GridResultConResumen<VentaAjusteDto, VentaDiferenciasCobroDto>> AjustesGridAsync(
        GridQuery query, int? idLocal, DateTime? desde, DateTime? hasta, IReadOnlyCollection<int>? locales = null)
    {
        var (todos, desdeTickets, desdeResumen) = await CargarAjustesAsync(idLocal, desde, hasta, null, locales);
        IQueryable<VentaAjusteDto> lista = todos.AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            lista = lista.Where(x => Tiene(x.IdVentaOrigen, s) || Tiene(x.LocalNombre, s) || Tiene(x.MotivoTexto, s) || Tiene(x.ReglaTexto, s));
        }

        foreach (var (columna, texto) in query.ColumnSearches)
        {
            var v = (texto ?? "").Trim();
            if (v.Length == 0) continue;
            lista = columna switch
            {
                1 => lista.FiltrarFecha(x => x.Fecha, v),
                2 => lista.Where(x => Tiene(x.LocalNombre, v)),
                3 => lista.Where(x => Tiene(x.IdVentaOrigen, v)),
                4 => lista.Where(x => Tiene(x.MotivoTexto, v) || Tiene(x.ReglaTexto, v)),
                5 => lista.FiltrarNumero(x => x.ValorOriginal, v),
                6 => lista.FiltrarNumero(x => x.ValorCobrado, v),
                7 => lista.FiltrarNumero(x => x.Diferencia.HasValue ? Math.Abs(x.Diferencia.Value) : (decimal?)null, v),
                8 => v.Contains("revis", StringComparison.OrdinalIgnoreCase)
                        ? lista.Where(x => x.Estado == VentaAjusteEstado.Revisar)
                        : v.Contains("motivo", StringComparison.OrdinalIgnoreCase)
                            ? lista.Where(x => x.Estado == VentaAjusteEstado.Clasificado)
                            : lista,
                _ => lista
            };
        }

        var filtrados = lista.Count();
        var desc = query.OrderDesc;
        var ordenada = query.OrderColumn switch
        {
            1 => Ordenar(lista, x => x.Fecha, desc),
            2 => Ordenar(lista, x => x.LocalNombre, desc),
            3 => Ordenar(lista, x => x.IdVentaOrigen, desc),
            4 => Ordenar(lista, x => x.MotivoTexto, desc),
            5 => Ordenar(lista, x => x.ValorOriginal, desc),
            6 => Ordenar(lista, x => x.ValorCobrado, desc),
            7 => Ordenar(lista, x => x.Diferencia.HasValue ? Math.Abs(x.Diferencia.Value) : 0m, desc),
            8 => Ordenar(lista, x => x.Estado, desc),
            _ => lista.OrderByDescending(x => x.Fecha)
        };
        var items = ordenada.ThenBy(x => x.LocalNombre).ThenByDescending(x => x.NumeroFilaOrigen).Paginar(query.Skip, query.Take).ToList();
        return new GridResultConResumen<VentaAjusteDto, VentaDiferenciasCobroDto>
        {
            Total = todos.Count,
            Filtered = filtrados,
            Items = items,
            Resumen = ResumenAjustes(todos, desdeTickets, desdeResumen)
        };
    }

    /// <summary>
    /// Control diario para la grilla. Columnas: 0 Día, 1 Local, 2 Suma de tickets, 3 Resumen diario, 4 Cierre Z,
    /// 5 Diferencia (tickets contra resumen), 6 Resultado (no hay columna de botones).
    /// </summary>
    public async Task<GridResultConResumen<VentaConciliacionDto, VentaControlDiarioDto>> ConciliacionesGridAsync(
        GridQuery query, int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null)
    {
        var control = await ConciliacionesAsync(idLocal, desde, hasta, locales);
        var todos = control.Items;
        IQueryable<VentaConciliacionDto> lista = todos.AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            lista = lista.Where(x => Tiene(x.LocalNombre, s));
        }

        foreach (var (columna, texto) in query.ColumnSearches)
        {
            var v = (texto ?? "").Trim();
            if (v.Length == 0) continue;
            lista = columna switch
            {
                0 => lista.FiltrarFecha(x => x.PeriodoDesde, v),
                1 => lista.Where(x => Tiene(x.LocalNombre, v)),
                2 => lista.FiltrarNumero(x => x.TotalDetalle, v),
                3 => lista.FiltrarNumero(x => x.TotalSnapshot, v),
                4 => lista.FiltrarNumero(x => x.TotalCierreZ, v),
                5 => lista.FiltrarNumero(x => x.DiferenciaDetalleSnapshot, v),
                6 => FiltrarResultadoControl(lista, v),
                _ => lista
            };
        }

        var filtrados = lista.Count();
        var desc = query.OrderDesc;
        var ordenada = query.OrderColumn switch
        {
            0 => Ordenar(lista, x => x.PeriodoDesde, desc),
            1 => Ordenar(lista, x => x.LocalNombre, desc),
            2 => Ordenar(lista, x => x.TotalDetalle, desc),
            3 => Ordenar(lista, x => x.TotalSnapshot, desc),
            4 => Ordenar(lista, x => x.TotalCierreZ, desc),
            5 => Ordenar(lista, x => x.DiferenciaDetalleSnapshot, desc),
            6 => Ordenar(lista, x => x.Estado, desc),
            _ => lista.OrderByDescending(x => x.PeriodoDesde)
        };
        var items = ordenada.ThenBy(x => x.LocalNombre).Paginar(query.Skip, query.Take).ToList();

        control.DiasConResumen = todos.Count(x => x.TotalSnapshot != null);
        control.SumaTickets = todos.Sum(x => x.TotalDetalle ?? 0m);
        control.Items = new List<VentaConciliacionDto>();   // el resumen no repite las filas
        return new GridResultConResumen<VentaConciliacionDto, VentaControlDiarioDto>
        {
            Total = todos.Count,
            Filtered = filtrados,
            Items = items,
            Resumen = control
        };
    }

    /// <summary>Resultado como se lee en pantalla («Coincide», «Diferencia importante»…).</summary>
    private static IQueryable<VentaConciliacionDto> FiltrarResultadoControl(IQueryable<VentaConciliacionDto> lista, string v)
    {
        string? estado = Tiene(v, "coincide") ? "Conciliado"
            : Tiene(v, "chica") ? "Tolerancia"
            : Tiene(v, "importante") ? "DiferenciaMaterial"
            : Tiene(v, "ticket") ? "FaltaDetalle"
            : Tiene(v, "resumen") ? "FaltaConsolidado"
            : Tiene(v, "cierre") ? "FaltaZ"
            : null;
        return estado is null ? lista : lista.Where(x => x.Estado == estado);
    }

    private static string MotivoDiferenciaTicket(decimal total, decimal descuento, decimal cobrado)
    {
        var esperado = total - descuento;
        if (total > 0 && cobrado >= 0 && cobrado <= 1m && (descuento >= total || esperado > cobrado))
            return cobrado == 0
                ? "Invitación: no se cobró nada"
                : descuento >= total
                    ? "Invitación: se descontó todo y se cobró un valor simbólico"
                    : "Invitación o cortesía: se cobró un valor simbólico";
        if (Math.Abs(esperado - cobrado) <= 10m)
            return "Redondeo";
        return cobrado < esperado
            ? "Se cobró menos que el total con descuento"
            : "Se cobró más que el total con descuento (puede ser un recargo o un envío)";
    }

    public async Task<VentaPaginaDto<VentaIncidenciaDto>> IncidenciasAsync(
        int pagina, int tamano, int? idLocal, string? estado, string? severidad, IReadOnlyCollection<int>? locales = null)
    {
        var q = IncidenciasDeLocales(_db.VentasIncidencias.AsNoTracking(), locales, idLocal);
        if (!string.IsNullOrWhiteSpace(estado)) q = q.Where(x => x.Estado == estado);
        if (!string.IsNullOrWhiteSpace(severidad)) q = q.Where(x => x.Severidad == severidad);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(x => x.FechaRegistra)
            .Skip((pagina - 1) * tamano).Take(tamano)
            .Select(x => new VentaIncidenciaDto
            {
                Id = x.Id,
                IdImportacion = x.IdImportacion,
                IdOperacion = x.IdOperacion,
                Tipo = x.Tipo,
                Severidad = x.Severidad,
                Estado = x.Estado,
                Codigo = x.Codigo,
                Descripcion = x.Descripcion,
                FechaRegistra = x.FechaRegistra
            }).ToListAsync();
        return Pagina(total, items);
    }

    public async Task<bool> ResolverIncidenciaAsync(long id, string estado, int idUsuario, IReadOnlyCollection<int>? locales = null)
    {
        var item = await IncidenciasDeLocales(_db.VentasIncidencias, locales).FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return false;
        item.Estado = string.IsNullOrWhiteSpace(estado) ? "Resuelta" : estado.Trim();
        item.FechaResuelve = DateTime.Now;
        item.IdUsuarioResuelve = idUsuario;
        await _db.SaveChangesAsync();
        return true;
    }

    /// <summary>Avisos de las cargas o ventas de esos locales (sin lista = todos).</summary>
    private static IQueryable<VentaIncidencia> IncidenciasDeLocales(
        IQueryable<VentaIncidencia> query, IReadOnlyCollection<int>? locales, int? idLocal = null)
    {
        var ids = Alcance(idLocal, locales);
        return ids is null ? query : query.Where(x =>
            (x.IdImportacion != null && ids.Contains(x.IdImportacionNavigation!.IdLocal)) ||
            (x.IdOperacion != null && ids.Contains(x.IdOperacionNavigation!.IdLocal)));
    }

    private IQueryable<VentaOperacion> FiltrarOperaciones(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null)
    {
        var query = _db.VentasOperaciones.AsNoTracking()
            .Where(x => x.FechaNegocio >= desde.Date && x.FechaNegocio <= hasta.Date);
        var ids = Alcance(idLocal, locales);
        return ids is not null ? query.Where(x => ids.Contains(x.IdLocal)) : query;
    }

    /// <summary>Tickets no anulados con algún dato de cliente (nombre, documento o id).</summary>
    private IQueryable<VentaOperacion> FiltrarOperacionesConCliente(
        int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales, string? buscar)
    {
        var query = FiltrarOperaciones(idLocal, desde, hasta, locales).Where(x => !x.Anulada && (
            (x.IdCliente != null && x.IdCliente != "") ||
            (x.NumeroDocumento != null && x.NumeroDocumento != "") ||
            (x.ClienteNombre != null && x.ClienteNombre != "") ||
            (x.RazonSocial != null && x.RazonSocial != "")));
        if (string.IsNullOrWhiteSpace(buscar)) return query;
        var s = buscar.Trim();
        return query.Where(x =>
            (x.ClienteNombre != null && x.ClienteNombre.Contains(s)) ||
            (x.RazonSocial != null && x.RazonSocial.Contains(s)) ||
            (x.IdCliente != null && x.IdCliente.Contains(s)) ||
            (x.NumeroDocumento != null && x.NumeroDocumento.Contains(s)));
    }

    /// <summary>Misma regla de identidad que el ranking: id → documento → nombre.</summary>
    private static IQueryable<VentaOperacion> FiltrarPorClaveCliente(IQueryable<VentaOperacion> query, string clave)
    {
        var sep = clave.IndexOf('|');
        if (sep <= 0 || sep >= clave.Length - 1) return query.Where(_ => false);
        var tipo = clave[..sep];
        var valor = clave[(sep + 1)..];
        if (string.IsNullOrEmpty(valor)) return query.Where(_ => false);

        return tipo switch
        {
            "id" => query.Where(x => x.IdCliente == valor),
            "doc" => query.Where(x =>
                (x.IdCliente == null || x.IdCliente == "") && x.NumeroDocumento == valor),
            "nom" => query.Where(x =>
                (x.IdCliente == null || x.IdCliente == "") &&
                (x.NumeroDocumento == null || x.NumeroDocumento == "") &&
                (x.ClienteNombre ?? x.RazonSocial) == valor),
            _ => query.Where(_ => false)
        };
    }

    private IQueryable<VentaAjuste> FiltrarAjustes(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null)
    {
        var query = _db.VentasAjustes.AsNoTracking()
            .Where(x => x.Fecha >= desde.Date && x.Fecha <= hasta.Date);
        var ids = Alcance(idLocal, locales);
        return ids is not null ? query.Where(x => ids.Contains(x.IdLocal)) : query;
    }

    private async Task<Dictionary<string, VentaMedioPagoDetectado>> ObtenerMediosAsync(IEnumerable<string> nombres)
    {
        var originales = nombres.Where(x => !string.IsNullOrWhiteSpace(x))
            .GroupBy(Normalizar).ToDictionary(x => x.Key, x => x.First().Trim());
        var keys = originales.Keys.ToList();
        var existentes = await _db.VentasMediosPagoDetectados
            .Where(x => keys.Contains(x.NombreNormalizado)).ToListAsync();
        var result = existentes.GroupBy(x => x.NombreNormalizado).ToDictionary(x => x.Key, x => x.First());
        var catalogo = await _db.MediosPagos.AsNoTracking().ToListAsync();
        foreach (var pair in originales.Where(x => !result.ContainsKey(x.Key)))
        {
            var detectado = new VentaMedioPagoDetectado
            {
                NombreOrigen = pair.Value,
                NombreNormalizado = pair.Key,
                IdMedioPago = catalogo.FirstOrDefault(x => Normalizar(x.Nombre) == pair.Key)?.Id,
                Activo = true,
                FechaDeteccion = DateTime.Now
            };
            _db.VentasMediosPagoDetectados.Add(detectado);
            result[pair.Key] = detectado;
        }
        await _db.SaveChangesAsync();
        return result;
    }

    private static VentaSnapshotDiarioDto DerivarSnapshot(IEnumerable<VentaOperacion> items)
    {
        var grupo = items.ToList();
        var primero = grupo.First();
        var activas = grupo.Where(x => !x.Anulada).ToList();
        var salon = activas.Where(x => EsSalon(x.Canal)).ToList();
        var fuera = activas.Where(x => !EsSalon(x.Canal)).ToList();
        var salonDia = salon.Where(x => !EsNoche(x.Turno)).Sum(x => x.Total);
        var salonNoche = salon.Where(x => EsNoche(x.Turno)).Sum(x => x.Total);
        var fueraDia = fuera.Where(x => !EsNoche(x.Turno)).Sum(x => x.Total);
        var fueraNoche = fuera.Where(x => EsNoche(x.Turno)).Sum(x => x.Total);
        return new VentaSnapshotDiarioDto
        {
            Id = null,
            IdImportacion = null,
            IdLocal = primero.IdLocal,
            LocalNombre = primero.IdLocalNavigation?.Nombre,
            Fecha = primero.FechaNegocio,
            CantidadOperaciones = activas.Count,
            CantidadAnuladas = grupo.Count(x => x.Anulada),
            VentaBruta = activas.Where(x => x.Subtotal >= 0).Sum(x => x.Subtotal),
            NotaCredito = activas.Where(x => x.Subtotal < 0).Sum(x => x.Subtotal),
            VentaNeta = activas.Sum(x => x.Total),
            VentaSalonDia = salonDia,
            VentaSalonNoche = salonNoche,
            VentaSalonTotal = salonDia + salonNoche,
            VentaFueraSalonDia = fueraDia,
            VentaFueraSalonNoche = fueraNoche,
            VentaFueraSalonTotal = fueraDia + fueraNoche,
            PedidosTotal = activas.Count,
            Cubiertos = activas.Sum(x => x.Cubiertos ?? 0),
            SushiGift = activas.Where(x => !string.IsNullOrWhiteSpace(x.TarjetaVip)).Sum(x => x.Total),
            Anio = primero.FechaNegocio.Year,
            Mes = primero.FechaNegocio.Month,
            DiaSemana = primero.FechaNegocio.ToString("dddd", new CultureInfo("es-AR")),
            EstadoCompletitud = "DerivadoConsulta",
            TotalCobrado = activas.Sum(x => x.ImporteCobrado ?? x.Pagos.Sum(p => p.Importe))
        };
    }

    /// <summary>
    /// Control diario calculado en el momento, con pocas consultas agrupadas (no una por día).
    /// Solo devuelve los días que tienen tickets, resumen diario o un Excel por ticket que los cubre.
    /// </summary>
    private async Task<List<VentaConciliacionDto>> CalcularControlDiarioAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null)
    {
        desde = desde.Date;
        hasta = hasta.Date;
        var ids = Alcance(idLocal, locales);
        var tickets = await FiltrarOperaciones(idLocal, desde, hasta, locales).Where(x => !x.Anulada)
            .GroupBy(x => new { x.IdLocal, x.FechaNegocio })
            .Select(g => new
            {
                g.Key.IdLocal,
                Fecha = g.Key.FechaNegocio,
                Total = g.Sum(x => x.Total),
                Cobrado = g.Sum(x => x.ImporteCobrado ?? x.Total),
                Cantidad = g.Count()
            }).ToListAsync();

        var resumenesQuery = _db.VentasSnapshotsDiarios.AsNoTracking()
            .Where(x => x.Fecha >= desde && x.Fecha <= hasta &&
                        x.IdImportacionNavigation!.TipoFuente == VentaTipoFuente.FuenteConsolidada);
        if (ids is not null) resumenesQuery = resumenesQuery.Where(x => ids.Contains(x.IdLocal));
        var resumenes = (await resumenesQuery
                .Select(x => new { x.Id, x.IdLocal, x.Fecha, x.VentaNeta, x.CierreZNeto, x.IdImportacion })
                .ToListAsync())
            .GroupBy(x => (x.IdLocal, x.Fecha.Date))
            .ToDictionary(x => x.Key, x => x.OrderByDescending(y => y.Id).First());

        var ajustes = (await FiltrarAjustes(idLocal, desde, hasta, locales)
                .GroupBy(x => new { x.IdLocal, x.Fecha })
                .Select(g => new { g.Key.IdLocal, g.Key.Fecha, Importe = g.Sum(x => x.Importe) })
                .ToListAsync())
            .GroupBy(x => (x.IdLocal, x.Fecha.Date))
            .ToDictionary(x => x.Key, x => x.Sum(y => y.Importe));

        var importacionesQuery = _db.VentasImportaciones.AsNoTracking()
            .Where(x => x.TipoFuente == VentaTipoFuente.FuenteDetalle && x.PeriodoDesde <= hasta && x.PeriodoHasta >= desde);
        if (ids is not null) importacionesQuery = importacionesQuery.Where(x => ids.Contains(x.IdLocal));
        var importaciones = await importacionesQuery
            .Select(x => new { x.Id, x.IdLocal, x.PeriodoDesde, x.PeriodoHasta, x.FechaImportacion })
            .ToListAsync();
        var importacionPorDia = new Dictionary<(int, DateTime), int>();
        foreach (var imp in importaciones.OrderBy(x => x.FechaImportacion))
            for (var d = (imp.PeriodoDesde.Date < desde ? desde : imp.PeriodoDesde.Date);
                 d <= (imp.PeriodoHasta.Date > hasta ? hasta : imp.PeriodoHasta.Date); d = d.AddDays(1))
                importacionPorDia[(imp.IdLocal, d)] = imp.Id;

        var ticketsPorDia = tickets.ToDictionary(x => (x.IdLocal, x.Fecha.Date));
        var claves = ticketsPorDia.Keys.Concat(resumenes.Keys).Concat(importacionPorDia.Keys).ToHashSet();
        var nombres = await _db.Locales.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Nombre ?? "");

        var result = new List<VentaConciliacionDto>(claves.Count);
        foreach (var (local, fecha) in claves)
        {
            ticketsPorDia.TryGetValue((local, fecha), out var dia);
            resumenes.TryGetValue((local, fecha), out var resumen);
            var ajuste = ajustes.GetValueOrDefault((local, fecha));
            int? idDetalle = importacionPorDia.TryGetValue((local, fecha), out var idImp) ? idImp : null;
            var hayTickets = dia is not null || idDetalle.HasValue;
            var detalle = dia?.Total ?? 0;
            var cobrado = dia?.Cobrado ?? 0;
            var snap = resumen?.VentaNeta;
            var z = resumen?.CierreZNeto;
            var diferenciaCobro = detalle - cobrado - ajuste;
            // Compara con lo que haya: tickets vs resumen vs Z, o solo resumen vs Z si todavía no hay tickets.
            var estado = EstadoControlDiario(hayTickets, resumen is not null, z, detalle, snap ?? 0, diferenciaCobro);
            var difTicketsResumen = snap.HasValue && hayTickets ? detalle - snap.Value : (decimal?)null;
            result.Add(new VentaConciliacionDto
            {
                IdImportacionDetalle = idDetalle,
                IdImportacionSnapshot = resumen?.IdImportacion,
                IdLocal = local,
                LocalNombre = nombres.GetValueOrDefault(local) ?? $"Local {local}",
                PeriodoDesde = fecha,
                PeriodoHasta = fecha,
                Estado = estado,
                TotalOperaciones = detalle,
                TotalPagos = cobrado,
                TotalAjustes = ajuste,
                Diferencia = difTicketsResumen ?? (snap.HasValue && z.HasValue ? snap.Value - z.Value : 0),
                TotalDetalle = hayTickets ? detalle : null,
                TotalSnapshot = snap,
                TotalCierreZ = z,
                DiferenciaDetalleSnapshot = difTicketsResumen,
                DiferenciaSnapshotZ = snap.HasValue && z.HasValue ? snap.Value - z.Value : null,
                DiferenciaDetalleZ = z.HasValue && hayTickets ? detalle - z.Value : null,
                CantidadVentas = dia?.Cantidad ?? 0,
                Observaciones =
                    $"Operaciones={detalle:0.00}; Cobrado={cobrado:0.00}; Snapshot={snap:0.00}; Z={z:0.00}; " +
                    $"Ajustes={ajuste:0.00}; DifCobroAjustada={diferenciaCobro:0.00}"
            });
        }
        return result.OrderByDescending(x => x.PeriodoDesde).ThenBy(x => x.LocalNombre).ToList();
    }

    private async Task RecalcularConciliacionesAsync(int idLocal, DateTime desde, DateTime hasta, int idUsuario)
    {
        desde = desde.Date;
        hasta = hasta.Date;
        var calculados = (await CalcularControlDiarioAsync(idLocal, desde, hasta)).ToDictionary(x => x.PeriodoDesde.Date);
        var existentes = await _db.VentasConciliaciones
            .Where(x => x.IdLocal == idLocal && x.PeriodoDesde >= desde && x.PeriodoDesde <= hasta && x.PeriodoHasta == x.PeriodoDesde)
            .ToListAsync();
        var porFecha = new Dictionary<DateTime, VentaConciliacion>();
        foreach (var item in existentes.OrderBy(x => x.Id))
        {
            var fecha = item.PeriodoDesde.Date;
            if (!calculados.ContainsKey(fecha) || porFecha.ContainsKey(fecha)) _db.VentasConciliaciones.Remove(item);
            else porFecha[fecha] = item;
        }
        foreach (var (fecha, c) in calculados)
        {
            if (!porFecha.TryGetValue(fecha, out var item))
            {
                item = new VentaConciliacion { IdLocal = idLocal, PeriodoDesde = fecha, PeriodoHasta = fecha };
                _db.VentasConciliaciones.Add(item);
            }
            item.IdImportacionDetalle = c.IdImportacionDetalle;
            item.IdImportacionSnapshot = c.IdImportacionSnapshot;
            item.Estado = c.Estado;
            item.TotalOperaciones = c.TotalOperaciones;
            item.TotalPagos = c.TotalPagos;
            item.TotalAjustes = c.TotalAjustes;
            item.Diferencia = c.Diferencia;
            item.TotalDetalle = c.TotalDetalle ?? 0;
            item.TotalSnapshot = c.TotalSnapshot;
            item.TotalCierreZ = c.TotalCierreZ;
            item.DiferenciaDetalleSnapshot = c.DiferenciaDetalleSnapshot;
            item.DiferenciaSnapshotZ = c.DiferenciaSnapshotZ;
            item.DiferenciaDetalleZ = c.DiferenciaDetalleZ;
            item.Observaciones = c.Observaciones;
            item.FechaRegistra = DateTime.Now;
            item.IdUsuario = idUsuario;
            item.FechaCierre = c.Estado is "Conciliado" or "Tolerancia" ? DateTime.Now : null;
        }
    }

    public async Task<bool> EliminarImportacionAsync(int id, int idUsuario, IReadOnlyCollection<int> locales)
    {
        var importacion = await _db.VentasImportaciones.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (importacion is null) return false;
        if (!locales.Contains(importacion.IdLocal))
            throw new UnauthorizedAccessException("No tenés asignado el local de ese archivo.");

        await using var tx = await _db.Database.BeginTransactionAsync();
        await EliminarImportacionesAsync(new List<int> { id }, null);
        // Los días que tenía el archivo vuelven a quedar sin datos (o con los que traiga otro archivo).
        await RecalcularConciliacionesAsync(importacion.IdLocal, importacion.PeriodoDesde, importacion.PeriodoHasta, idUsuario);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return true;
    }

    public async Task<bool> EliminarOperacionAsync(long id, int idUsuario, IReadOnlyCollection<int> locales)
    {
        var operacion = await _db.VentasOperaciones.FirstOrDefaultAsync(x => x.Id == id);
        if (operacion is null) return false;
        if (!locales.Contains(operacion.IdLocal))
            throw new UnauthorizedAccessException("No tenés asignado el local de esa venta.");

        await using var tx = await _db.Database.BeginTransactionAsync();
        var idImportacion = operacion.IdImportacion;
        var idLocal = operacion.IdLocal;
        var fecha = operacion.FechaNegocio.Date;

        // Los ajustes se conservan (son parte del resumen del día); solo dejan de apuntar a esta venta.
        var ajustes = await _db.VentasAjustes.Where(x => x.IdOperacion == id).ToListAsync();
        foreach (var ajuste in ajustes) ajuste.IdOperacion = null;
        _db.VentasPagos.RemoveRange(_db.VentasPagos.Where(x => x.IdOperacion == id));
        _db.VentasIncidencias.RemoveRange(_db.VentasIncidencias.Where(x => x.IdOperacion == id));
        _db.VentasOperaciones.Remove(operacion);
        await _db.SaveChangesAsync();

        // El archivo tiene que seguir reflejando sus ventas: se recalculan la cantidad y el total.
        var importacion = await _db.VentasImportaciones.FirstOrDefaultAsync(x => x.Id == idImportacion);
        if (importacion is not null)
        {
            var restantes = await _db.VentasOperaciones
                .Where(x => x.IdImportacion == idImportacion)
                .Select(x => x.Total).ToListAsync();
            if (restantes.Count == 0)
            {
                // Un archivo sin ventas no tiene sentido: se quita entero, así no bloquea volver a cargar el Excel.
                await EliminarImportacionesAsync(new List<int> { idImportacion }, null);
            }
            else
            {
                importacion.CantidadRegistros = restantes.Count;
                importacion.TotalCalculado = restantes.Sum();
            }
        }

        await RecalcularConciliacionesAsync(idLocal, fecha, fecha, idUsuario);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return true;
    }

    /// <summary>
    /// Borra varios archivos cargados, uno por uno (cada uno en su propia transacción: un archivo grande no se mezcla con
    /// otro y si uno falla los demás igual se borran). Los que no existen, son de otro local o fallan se informan en Fallidos.
    /// </summary>
    public async Task<VentaEliminacionMasivaDto> EliminarImportacionesMasivoAsync(IReadOnlyCollection<int> ids, int idUsuario, IReadOnlyCollection<int> locales)
    {
        var resultado = new VentaEliminacionMasivaDto();
        var pedidos = ids.Distinct().ToList();
        var nombres = new Dictionary<int, string>();
        foreach (var grupo in pedidos.Chunk(500))
            foreach (var x in await _db.VentasImportaciones.AsNoTracking().Where(x => grupo.Contains(x.Id)).Select(x => new { x.Id, x.NombreArchivo }).ToListAsync())
                nombres[x.Id] = x.NombreArchivo;

        foreach (var id in pedidos)
        {
            var etiqueta = nombres.TryGetValue(id, out var nombre) ? nombre : $"Archivo #{id}";
            try
            {
                if (await EliminarImportacionAsync(id, idUsuario, locales)) resultado.Eliminados++;
                else resultado.Fallidos.Add(new VentaEliminacionFallidaDto { Id = id, Etiqueta = etiqueta, Motivo = "Ese archivo ya no existe." });
            }
            catch (UnauthorizedAccessException ex)
            {
                resultado.Fallidos.Add(new VentaEliminacionFallidaDto { Id = id, Etiqueta = etiqueta, Motivo = ex.Message });
            }
            catch (Exception ex)
            {
                // La transacción se deshizo, pero el contexto quedó con cambios a medias: se limpian para no arrastrarlos al siguiente archivo.
                _db.ChangeTracker.Clear();
                _logger?.LogError(ex, "Error al eliminar la importación de ventas {IdImportacion} en un borrado masivo", id);
                resultado.Fallidos.Add(new VentaEliminacionFallidaDto { Id = id, Etiqueta = etiqueta, Motivo = "No se pudo eliminar por un problema del servidor. No se borró nada de este archivo." });
            }
        }
        return resultado;
    }

    /// <summary>
    /// Borra muchas ventas juntas. Todas las que se pueden borrar salen en una sola transacción:
    /// si algo falla no se borra ninguna. Las que no existen o son de un local no asignado se saltean y se informan.
    /// </summary>
    public async Task<VentaEliminacionMasivaDto> EliminarOperacionesMasivoAsync(IReadOnlyCollection<long> ids, int idUsuario, IReadOnlyCollection<int> locales)
    {
        const int Lote = 500;   // evita listas IN enormes en SQL Server
        var resultado = new VentaEliminacionMasivaDto();
        var pedidos = ids.Distinct().ToList();
        if (pedidos.Count == 0) return resultado;

        var existentes = new Dictionary<long, VentaOperacion>();
        foreach (var grupo in pedidos.Chunk(Lote))
            foreach (var op in await _db.VentasOperaciones.Where(x => grupo.Contains(x.Id)).ToListAsync())
                existentes[op.Id] = op;

        var borrables = new List<VentaOperacion>();
        foreach (var id in pedidos)
        {
            if (!existentes.TryGetValue(id, out var op))
                resultado.Fallidos.Add(new VentaEliminacionFallidaDto { Id = id, Etiqueta = $"Venta #{id}", Motivo = "Esa venta ya no existe." });
            else if (!locales.Contains(op.IdLocal))
                resultado.Fallidos.Add(new VentaEliminacionFallidaDto { Id = id, Etiqueta = $"Venta N° {op.IdVenta}", Motivo = "No tenés asignado el local de esa venta." });
            else
                borrables.Add(op);
        }
        if (borrables.Count == 0) return resultado;

        await using var tx = await _db.Database.BeginTransactionAsync();
        foreach (var grupo in borrables.Chunk(Lote))
        {
            var opIds = grupo.Select(x => x.Id).ToList();
            // Los ajustes se conservan (son parte del resumen del día); solo dejan de apuntar a la venta.
            foreach (var ajuste in await _db.VentasAjustes.Where(x => x.IdOperacion.HasValue && opIds.Contains(x.IdOperacion.Value)).ToListAsync())
                ajuste.IdOperacion = null;
            _db.VentasPagos.RemoveRange(_db.VentasPagos.Where(x => opIds.Contains(x.IdOperacion)));
            _db.VentasIncidencias.RemoveRange(_db.VentasIncidencias.Where(x => x.IdOperacion.HasValue && opIds.Contains(x.IdOperacion.Value)));
            _db.VentasOperaciones.RemoveRange(grupo);
            await _db.SaveChangesAsync();
        }

        // Cada archivo tiene que seguir reflejando sus ventas; el que se quedó sin ninguna se quita entero.
        foreach (var idImportacion in borrables.Select(x => x.IdImportacion).Distinct())
        {
            var importacion = await _db.VentasImportaciones.FirstOrDefaultAsync(x => x.Id == idImportacion);
            if (importacion is null) continue;
            var restantes = await _db.VentasOperaciones.Where(x => x.IdImportacion == idImportacion).Select(x => x.Total).ToListAsync();
            if (restantes.Count == 0)
            {
                await EliminarImportacionesAsync(new List<int> { idImportacion }, null);
            }
            else
            {
                importacion.CantidadRegistros = restantes.Count;
                importacion.TotalCalculado = restantes.Sum();
            }
        }
        await _db.SaveChangesAsync();

        foreach (var local in borrables.GroupBy(x => x.IdLocal))
            await RecalcularConciliacionesAsync(local.Key, local.Min(x => x.FechaNegocio), local.Max(x => x.FechaNegocio), idUsuario);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        resultado.Eliminados = borrables.Count;
        return resultado;
    }

    private async Task EliminarImportacionesAsync(List<int> ids, string? tipoFuente)
    {
        var importaciones = await _db.VentasImportaciones.Where(x => ids.Contains(x.Id)).ToListAsync();
        // tipoFuente = null: borrado manual de cualquier archivo. Con valor: el reemplazo solo borra del mismo tipo.
        if (tipoFuente is not null && importaciones.Any(x => x.TipoFuente != tipoFuente))
            throw new InvalidOperationException("No se pudo reemplazar: los datos que ya estaban cargados vienen de otro tipo de archivo.");

        var operaciones = await _db.VentasOperaciones.Where(x => ids.Contains(x.IdImportacion)).ToListAsync();
        var opIds = operaciones.Select(x => x.Id).ToList();
        var ajustesVinculados = await _db.VentasAjustes.Where(x => x.IdOperacion.HasValue && opIds.Contains(x.IdOperacion.Value)).ToListAsync();
        foreach (var ajuste in ajustesVinculados) ajuste.IdOperacion = null;
        _db.VentasPagos.RemoveRange(_db.VentasPagos.Where(x => opIds.Contains(x.IdOperacion)));
        _db.VentasIncidencias.RemoveRange(_db.VentasIncidencias.Where(x => ids.Contains(x.IdImportacion ?? 0) || (x.IdOperacion.HasValue && opIds.Contains(x.IdOperacion.Value))));
        _db.VentasAjustes.RemoveRange(_db.VentasAjustes.Where(x => ids.Contains(x.IdImportacion ?? 0)));
        if (tipoFuente is null or VentaTipoFuente.FuenteConsolidada)
            _db.VentasSnapshotsDiarios.RemoveRange(_db.VentasSnapshotsDiarios.Where(x => ids.Contains(x.IdImportacion)));
        var conciliaciones = await _db.VentasConciliaciones
            .Where(x => ids.Contains(x.IdImportacionDetalle ?? 0) || ids.Contains(x.IdImportacionSnapshot ?? 0)).ToListAsync();
        foreach (var c in conciliaciones)
        {
            if (ids.Contains(c.IdImportacionDetalle ?? 0)) c.IdImportacionDetalle = null;
            if (ids.Contains(c.IdImportacionSnapshot ?? 0)) c.IdImportacionSnapshot = null;
        }
        _db.VentasOperaciones.RemoveRange(operaciones);
        _db.VentasImportaciones.RemoveRange(importaciones);
        await _db.SaveChangesAsync();
    }

    private static VentaImportacion NuevaImportacion(
        int idLocal, string archivo, string hash, string formato, string tipo, string? hoja,
        DateTime? desde, DateTime? hasta, DateTime? generada, int cantidad,
        decimal? declarado, decimal calculado, int idUsuario) => new()
        {
            Lote = Guid.NewGuid(),
            IdLocal = idLocal,
            NombreArchivo = archivo,
            HashSHA256 = hash,
            Formato = formato,
            TipoFuente = tipo,
            HojaOrigen = hoja,
            Estado = "Confirmada",
            PeriodoDesde = desde?.Date ?? DateTime.Today,
            PeriodoHasta = hasta?.Date ?? desde?.Date ?? DateTime.Today,
            Moneda = "ARS",
            FechaGeneracion = generada,
            FechaImportacion = DateTime.Now,
            CantidadRegistros = cantidad,
            TotalDeclarado = declarado,
            TotalCalculado = calculado,
            IdUsuario = idUsuario
        };

    private static VentaSnapshotDiario MapSnapshot(VentaSnapshotDiarioDto x, int importacion, int local) => new()
    {
        IdImportacion = importacion,
        IdLocal = local,
        Fecha = x.Fecha.Date,
        CantidadOperaciones = x.CantidadOperaciones,
        CantidadAnuladas = x.CantidadAnuladas,
        VentaBruta = x.VentaBruta,
        NotaCredito = x.NotaCredito,
        Descuentos = 0,
        Impuestos = 0,
        VentaNeta = x.VentaNeta,
        VentaFueraSalonDia = x.VentaFueraSalonDia,
        VentaFueraSalonNoche = x.VentaFueraSalonNoche,
        VentaFueraSalonTotal = x.VentaFueraSalonTotal,
        VentaSalonDia = x.VentaSalonDia,
        VentaSalonNoche = x.VentaSalonNoche,
        VentaSalonTotal = x.VentaSalonTotal,
        PedidosRetiro = x.PedidosRetiro,
        PedidosDomicilio = x.PedidosDomicilio,
        PedidosYa = x.PedidosYa,
        PedidosTotal = x.PedidosTotal,
        Cubiertos = x.Cubiertos,
        SushiGift = x.SushiGift,
        ValorizacionSushiGift = x.ValorizacionSushiGift,
        CierreZBruto = x.CierreZBruto,
        CierreZNotas = x.CierreZNotas,
        CierreZNeto = x.CierreZNeto,
        PorcentajeZ = x.PorcentajeZ,
        Anio = x.Anio,
        Mes = x.Mes,
        DiaSemana = x.DiaSemana,
        EstadoCompletitud = x.EstadoCompletitud ?? "FuenteConsolidada",
        HojaOrigen = x.HojaOrigen ?? "HISTORICO",
        NumeroFilaOrigen = x.NumeroFilaOrigen,
        TotalCobrado = x.TotalCobrado,
        FechaCalculado = DateTime.Now
    };

    private static VentaIncidencia NuevaIncidencia(VentaIncidenciaDto x, int idImportacion) => new()
    {
        IdImportacion = idImportacion,
        Tipo = x.Tipo,
        Severidad = x.Severidad,
        Estado = string.IsNullOrWhiteSpace(x.Estado) ? "Abierta" : x.Estado,
        Codigo = x.Codigo,
        Descripcion = x.Descripcion,
        FechaRegistra = DateTime.Now
    };

    private static string LimitarEstadoAjuste(string estado) =>
        estado.Equals(VentaAjusteEstado.Clasificado, StringComparison.OrdinalIgnoreCase)
            ? VentaAjusteEstado.Clasificado
            : VentaAjusteEstado.Revisar;

    private static bool EsSalon(string? canal) =>
        string.IsNullOrWhiteSpace(canal) ||
        canal.Contains("salon", StringComparison.OrdinalIgnoreCase) ||
        canal.Contains("mesa", StringComparison.OrdinalIgnoreCase);

    private static bool EsNoche(string? turno) =>
        !string.IsNullOrWhiteSpace(turno) &&
        (turno.Contains("noche", StringComparison.OrdinalIgnoreCase) ||
         turno.Contains("cena", StringComparison.OrdinalIgnoreCase));

    private static string Normalizar(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        return string.Concat(decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .Where(char.IsLetterOrDigit));
    }

    private static VentaPaginaDto<T> Pagina<T>(int total, IReadOnlyList<T> items) =>
        new() { Total = total, Items = items };
}
