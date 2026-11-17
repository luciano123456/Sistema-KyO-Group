using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Ventas;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace SistemaKyoGroup.DAL.Repository;

public class VentasRepository : IVentasRepository
{
    private readonly SistemaKyoGroupContext _db;

    public VentasRepository(SistemaKyoGroupContext db) => _db = db;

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
            DiasSinResumen = items.Count(x => x.Estado == "FaltaConsolidado"),
            DiasSinTickets = items.Count(x => x.Estado == "FaltaDetalle")
        };
    }

    /// <summary>
    /// Une las diferencias anotadas en la hoja CONTROL $1 con las que se ven en el Excel por ticket
    /// (total menos descuento distinto de lo cobrado). Si una venta ya tiene su fila en CONTROL $1, no se repite.
    /// </summary>
    public async Task<VentaDiferenciasCobroDto> AjustesAsync(
        int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? estado, IReadOnlyCollection<int>? locales = null)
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
            x.LocalNombre = nombresLocales.GetValueOrDefault(x.IdLocal) ?? $"Local {x.IdLocal}";
        var items = todos
            .OrderByDescending(x => x.Fecha)
            .ThenBy(x => x.LocalNombre)
            .ThenByDescending(x => x.NumeroFilaOrigen)
            .Skip((pagina - 1) * tamano).Take(tamano)
            .ToList();
        return new VentaDiferenciasCobroDto
        {
            Total = todos.Count,
            Items = items,
            CobradoDeMenos = todos.Where(x => x.Diferencia > 0).Sum(x => x.Diferencia ?? 0),
            CobradoDeMas = todos.Where(x => x.Diferencia < 0).Sum(x => -(x.Diferencia ?? 0)),
            DesdeTickets = deTickets.Count,
            DesdeResumenDiario = delResumen.Count
        };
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
            var maxDiff = resumen is null || !z.HasValue
                ? 0
                : new[]
                {
                    Math.Abs(detalle - resumen.VentaNeta),
                    Math.Abs(resumen.VentaNeta - z.Value),
                    Math.Abs(detalle - z.Value),
                    Math.Abs(diferenciaCobro)
                }.Max();
            var estado = !hayTickets ? "FaltaDetalle"
                : resumen is null ? "FaltaConsolidado"
                : !z.HasValue ? "FaltaZ"
                : maxDiff <= 0.01m ? "Conciliado"
                : maxDiff <= 100m ? "Tolerancia"
                : "DiferenciaMaterial";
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
                Diferencia = snap.HasValue && hayTickets ? detalle - snap.Value : 0,
                TotalDetalle = hayTickets ? detalle : null,
                TotalSnapshot = snap,
                TotalCierreZ = z,
                DiferenciaDetalleSnapshot = snap.HasValue && hayTickets ? detalle - snap.Value : null,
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

    private async Task EliminarImportacionesAsync(List<int> ids, string tipoFuente)
    {
        var importaciones = await _db.VentasImportaciones.Where(x => ids.Contains(x.Id)).ToListAsync();
        if (importaciones.Any(x => x.TipoFuente != tipoFuente))
            throw new InvalidOperationException("No se pudo reemplazar: los datos que ya estaban cargados vienen de otro tipo de archivo.");

        var operaciones = await _db.VentasOperaciones.Where(x => ids.Contains(x.IdImportacion)).ToListAsync();
        var opIds = operaciones.Select(x => x.Id).ToList();
        var ajustesVinculados = await _db.VentasAjustes.Where(x => x.IdOperacion.HasValue && opIds.Contains(x.IdOperacion.Value)).ToListAsync();
        foreach (var ajuste in ajustesVinculados) ajuste.IdOperacion = null;
        _db.VentasPagos.RemoveRange(_db.VentasPagos.Where(x => opIds.Contains(x.IdOperacion)));
        _db.VentasIncidencias.RemoveRange(_db.VentasIncidencias.Where(x => ids.Contains(x.IdImportacion ?? 0) || (x.IdOperacion.HasValue && opIds.Contains(x.IdOperacion.Value))));
        _db.VentasAjustes.RemoveRange(_db.VentasAjustes.Where(x => ids.Contains(x.IdImportacion ?? 0)));
        if (tipoFuente == VentaTipoFuente.FuenteConsolidada)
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
