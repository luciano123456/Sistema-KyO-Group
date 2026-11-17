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
                operacion.Pagos.Add(new VentaPago
                {
                    IdPago = pago.IdPago,
                    IdMedioDetectado = medios[Normalizar(pago.MedioPagoOrigen)].Id,
                    Importe = pago.Importe,
                    Moneda = pago.Moneda,
                    Referencia = pago.MedioPagoOrigen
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

    public async Task<VentaPaginaDto<VentaTransaccionalListItemDto>> HistorialAsync(
        int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta)
    {
        var query = _db.VentasImportaciones.AsNoTracking().AsQueryable();
        if (idLocal > 0) query = query.Where(x => x.IdLocal == idLocal);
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
        int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? buscar)
    {
        var query = _db.VentasOperaciones.AsNoTracking().AsQueryable();
        if (idLocal > 0) query = query.Where(x => x.IdLocal == idLocal);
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

    public Task<VentaOperacionDetalleDto?> ObtenerOperacionAsync(long id) =>
        _db.VentasOperaciones.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new VentaOperacionDetalleDto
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
                    Moneda = p.Moneda
                }).ToList()
            }).FirstOrDefaultAsync();

    public async Task<VentaDashboardCompletoDto> DashboardAsync(int? idLocal, DateTime desde, DateTime hasta)
    {
        var q = FiltrarOperaciones(idLocal, desde, hasta);
        var ops = await q.Select(x => new
        {
            x.Total, x.Subtotal, x.Descuento, x.Impuestos, x.Anulada, x.Cubiertos,
            x.Canal, x.Turno, x.ImporteCobrado
        }).ToListAsync();
        var ajustes = await FiltrarAjustes(idLocal, desde, hasta).SumAsync(x => (decimal?)x.Importe) ?? 0;
        var conciliaciones = await _db.VentasConciliaciones.AsNoTracking()
            .Where(x => (!idLocal.HasValue || idLocal <= 0 || x.IdLocal == idLocal) &&
                        x.PeriodoDesde >= desde.Date && x.PeriodoHasta <= hasta.Date).ToListAsync();
        var snapshots = await SerieDiariaAsync(idLocal, desde, hasta);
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
        var localesConsultados = idLocal > 0 ? 1 : await _db.Locales.AsNoTracking().CountAsync();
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
            MediosPago = await MediosAsync(idLocal, desde, hasta),
            Canales = canales,
            Turnos = turnos,
            Locales = await LocalesAsync(desde, hasta),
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

    public async Task<List<VentaSnapshotDiarioDto>> SerieDiariaAsync(int? idLocal, DateTime desde, DateTime hasta)
    {
        var query = _db.VentasSnapshotsDiarios.AsNoTracking()
            .Where(x => x.Fecha >= desde.Date &&
                        x.Fecha <= hasta.Date &&
                        x.IdImportacionNavigation!.TipoFuente == VentaTipoFuente.FuenteConsolidada);
        if (idLocal > 0) query = query.Where(x => x.IdLocal == idLocal);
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

        var operaciones = await FiltrarOperaciones(idLocal, desde, hasta)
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

    public async Task<List<VentaDimensionDto>> CanalesAsync(int? idLocal, DateTime desde, DateTime hasta)
    {
        var rows = await FiltrarOperaciones(idLocal, desde, hasta).Where(x => !x.Anulada)
            .GroupBy(x => x.Canal ?? "Sin canal")
            .Select(x => new VentaDimensionDto { Nombre = x.Key, Importe = x.Sum(y => y.Total), Cantidad = x.Count() })
            .ToListAsync();
        return rows.OrderByDescending(x => x.Importe).ToList();
    }

    public async Task<List<VentaMedioPagoResumenDto>> MediosAsync(int? idLocal, DateTime desde, DateTime hasta)
    {
        var query = _db.VentasPagos.AsNoTracking()
            .Where(x => x.IdOperacionNavigation.FechaNegocio >= desde.Date &&
                        x.IdOperacionNavigation.FechaNegocio <= hasta.Date &&
                        !x.IdOperacionNavigation.Anulada);
        if (idLocal > 0) query = query.Where(x => x.IdOperacionNavigation.IdLocal == idLocal);
        return await query.GroupBy(x => new
            {
                x.IdMedioDetectadoNavigation!.IdMedioPago,
                x.IdMedioDetectadoNavigation.NombreOrigen
            })
            .Select(x => new VentaMedioPagoResumenDto
            {
                IdMedioPago = x.Key.IdMedioPago,
                Nombre = x.Key.NombreOrigen,
                Importe = x.Sum(y => y.Importe),
                Cantidad = x.Count(),
                Vinculado = x.Key.IdMedioPago.HasValue
            }).OrderByDescending(x => x.Importe).ToListAsync();
    }

    public async Task<List<VentaDimensionDto>> LocalesAsync(DateTime desde, DateTime hasta)
    {
        var serie = await SerieDiariaAsync(null, desde, hasta);
        return serie.GroupBy(x => new { x.IdLocal, x.LocalNombre })
            .Select(x => new VentaDimensionDto
            {
                Nombre = x.Key.LocalNombre ?? ("Local " + x.Key.IdLocal),
                Importe = x.Sum(y => y.VentaNeta),
                Cantidad = x.Sum(y => y.CantidadOperaciones)
            }).OrderByDescending(x => x.Importe).ToList();
    }

    public async Task<List<VentaConciliacionDto>> ConciliacionesAsync(
        int? idLocal, DateTime desde, DateTime hasta, int idUsuario)
    {
        var locales = idLocal > 0
            ? new List<int> { idLocal.Value }
            : await _db.Locales.Select(x => x.Id).ToListAsync();
        foreach (var local in locales)
            await RecalcularConciliacionesAsync(local, desde.Date, hasta.Date, idUsuario);
        await _db.SaveChangesAsync();
        return await _db.VentasConciliaciones.AsNoTracking()
            .Where(x => (!idLocal.HasValue || idLocal <= 0 || x.IdLocal == idLocal) &&
                        x.PeriodoDesde >= desde.Date && x.PeriodoHasta <= hasta.Date)
            .OrderByDescending(x => x.PeriodoDesde)
            .Select(x => new VentaConciliacionDto
            {
                Id = x.Id,
                IdImportacionDetalle = x.IdImportacionDetalle,
                IdImportacionSnapshot = x.IdImportacionSnapshot,
                IdLocal = x.IdLocal,
                LocalNombre = x.IdLocalNavigation.Nombre ?? "",
                PeriodoDesde = x.PeriodoDesde,
                PeriodoHasta = x.PeriodoHasta,
                Estado = x.Estado,
                TotalOperaciones = x.TotalOperaciones,
                TotalPagos = x.TotalPagos,
                TotalAjustes = x.TotalAjustes,
                Diferencia = x.Diferencia,
                TotalDetalle = x.TotalDetalle,
                TotalSnapshot = x.TotalSnapshot,
                TotalCierreZ = x.TotalCierreZ,
                DiferenciaDetalleSnapshot = x.DiferenciaDetalleSnapshot,
                DiferenciaSnapshotZ = x.DiferenciaSnapshotZ,
                DiferenciaDetalleZ = x.DiferenciaDetalleZ,
                Observaciones = x.Observaciones
            }).ToListAsync();
    }

    public async Task<VentaPaginaDto<VentaAjusteDto>> AjustesAsync(
        int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? estado)
    {
        var q = _db.VentasAjustes.AsNoTracking().AsQueryable();
        if (idLocal > 0) q = q.Where(x => x.IdLocal == idLocal);
        if (desde.HasValue) q = q.Where(x => x.Fecha >= desde.Value.Date);
        if (hasta.HasValue) q = q.Where(x => x.Fecha <= hasta.Value.Date);
        if (!string.IsNullOrWhiteSpace(estado)) q = q.Where(x => x.Estado == estado);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(x => x.Fecha).ThenByDescending(x => x.Id)
            .Skip((pagina - 1) * tamano).Take(tamano)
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
                Diferencia = x.Diferencia,
                Categoria = x.Categoria,
                Porcentaje = x.Porcentaje,
                Regla = x.Regla,
                Estado = x.Estado
            }).ToListAsync();
        return Pagina(total, items);
    }

    public async Task<VentaPaginaDto<VentaIncidenciaDto>> IncidenciasAsync(
        int pagina, int tamano, string? estado, string? severidad)
    {
        var q = _db.VentasIncidencias.AsNoTracking().AsQueryable();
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

    public async Task<bool> ResolverIncidenciaAsync(long id, string estado, int idUsuario)
    {
        var item = await _db.VentasIncidencias.FirstOrDefaultAsync(x => x.Id == id);
        if (item is null) return false;
        item.Estado = string.IsNullOrWhiteSpace(estado) ? "Resuelta" : estado.Trim();
        item.FechaResuelve = DateTime.Now;
        item.IdUsuarioResuelve = idUsuario;
        await _db.SaveChangesAsync();
        return true;
    }

    private IQueryable<VentaOperacion> FiltrarOperaciones(int? idLocal, DateTime desde, DateTime hasta)
    {
        var query = _db.VentasOperaciones.AsNoTracking()
            .Where(x => x.FechaNegocio >= desde.Date && x.FechaNegocio <= hasta.Date);
        return idLocal > 0 ? query.Where(x => x.IdLocal == idLocal) : query;
    }

    private IQueryable<VentaAjuste> FiltrarAjustes(int? idLocal, DateTime desde, DateTime hasta)
    {
        var query = _db.VentasAjustes.AsNoTracking()
            .Where(x => x.Fecha >= desde.Date && x.Fecha <= hasta.Date);
        return idLocal > 0 ? query.Where(x => x.IdLocal == idLocal) : query;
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

    private async Task RecalcularConciliacionesAsync(int idLocal, DateTime desde, DateTime hasta, int idUsuario)
    {
        for (var fecha = desde.Date; fecha <= hasta.Date; fecha = fecha.AddDays(1))
        {
            var detalleImportacion = await _db.VentasImportaciones
                .Where(x => x.IdLocal == idLocal &&
                            x.TipoFuente == VentaTipoFuente.FuenteDetalle &&
                            x.PeriodoDesde <= fecha &&
                            x.PeriodoHasta >= fecha)
                .OrderByDescending(x => x.FechaImportacion)
                .FirstOrDefaultAsync();
            var operaciones = await _db.VentasOperaciones
                .Include(x => x.Pagos)
                .Where(x => x.IdLocal == idLocal && x.FechaNegocio == fecha && !x.Anulada)
                .ToListAsync();
            var cobrado = operaciones.Sum(x => x.ImporteCobrado ?? x.Pagos.Sum(p => p.Importe));
            var snapshot = await _db.VentasSnapshotsDiarios
                .FirstOrDefaultAsync(x => x.IdLocal == idLocal &&
                                          x.Fecha == fecha &&
                                          x.IdImportacionNavigation!.TipoFuente == VentaTipoFuente.FuenteConsolidada);
            var ajustes = await _db.VentasAjustes.Where(x => x.IdLocal == idLocal && x.Fecha == fecha).SumAsync(x => (decimal?)x.Importe) ?? 0;
            var detalle = operaciones.Sum(x => x.Total);
            var snap = snapshot?.VentaNeta;
            var z = snapshot?.CierreZNeto;
            var diff = snap.HasValue ? detalle - snap.Value : 0;
            var diferenciaCobro = detalle - cobrado - ajustes;
            var maxDiff = snapshot is null || !z.HasValue
                ? 0
                : new[]
                {
                    Math.Abs(diff),
                    Math.Abs(snapshot.VentaNeta - z.Value),
                    Math.Abs(detalle - z.Value),
                    Math.Abs(diferenciaCobro)
                }.Max();
            var estado = detalleImportacion is null ? "FaltaDetalle"
                : snapshot is null ? "FaltaConsolidado"
                : !z.HasValue ? "FaltaZ"
                : maxDiff <= 0.01m ? "Conciliado"
                : maxDiff <= 100m ? "Tolerancia"
                : "DiferenciaMaterial";
            var item = await _db.VentasConciliaciones
                .FirstOrDefaultAsync(x => x.IdLocal == idLocal && x.PeriodoDesde == fecha && x.PeriodoHasta == fecha);
            item ??= new VentaConciliacion { IdLocal = idLocal, PeriodoDesde = fecha, PeriodoHasta = fecha };
            if (item.Id == 0) _db.VentasConciliaciones.Add(item);
            item.IdImportacionDetalle = detalleImportacion?.Id;
            item.IdImportacionSnapshot = snapshot?.IdImportacion;
            item.Estado = estado;
            item.TotalOperaciones = detalle;
            item.TotalPagos = cobrado;
            item.TotalAjustes = ajustes;
            item.Diferencia = diff;
            item.TotalDetalle = detalle;
            item.TotalSnapshot = snap;
            item.TotalCierreZ = z;
            item.DiferenciaDetalleSnapshot = snap.HasValue ? detalle - snap.Value : null;
            item.DiferenciaSnapshotZ = snap.HasValue && z.HasValue ? snap.Value - z.Value : null;
            item.DiferenciaDetalleZ = z.HasValue ? detalle - z.Value : null;
            item.Observaciones =
                $"Operaciones={detalle:0.00}; Cobrado={cobrado:0.00}; Snapshot={snap:0.00}; Z={z:0.00}; " +
                $"Ajustes={ajustes:0.00}; DifCobroAjustada={diferenciaCobro:0.00}";
            item.FechaRegistra = DateTime.Now;
            item.IdUsuario = idUsuario;
            item.FechaCierre = estado is "Conciliado" or "Tolerancia" ? DateTime.Now : null;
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
