using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.DAL.Repository;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Ventas;

namespace SistemaKyoGroup.Tests;

public class VentasRepositoryTests
{
    [Fact]
    public async Task ConfirmarDetalle_TicketEnCeroSinFormaDePago_NoFalla_YReemplazarNoDuplica()
    {
        await using var db = NuevoContexto();
        db.Locales.Add(new Local { Id = 12, Nombre = "Local de prueba" });
        await db.SaveChangesAsync();
        var repository = new VentasRepository(db);

        var result = await repository.ConfirmarDetalleAsync(Preview(), 12, 1, reemplazar: false);

        Assert.True(result.Ok);
        Assert.Equal(2, await db.VentasOperaciones.CountAsync());
        var pago = Assert.Single(await db.VentasPagos.ToListAsync());
        Assert.Equal(100m, pago.Importe);
        Assert.NotNull(pago.IdMedioDetectado);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repository.ConfirmarDetalleAsync(Preview(), 12, 1, reemplazar: false));

        var again = await repository.ConfirmarDetalleAsync(Preview(), 12, 1, reemplazar: true);

        Assert.True(again.Ok);
        Assert.Equal(1, await db.VentasImportaciones.CountAsync());
        Assert.Equal(2, await db.VentasOperaciones.CountAsync());
        Assert.Equal(1, await db.VentasPagos.CountAsync());
    }

    [Fact]
    public async Task ObtenerOperacion_DevuelveImportacionPagosYAvisosDeSuFila()
    {
        await using var db = NuevoContexto();
        db.Locales.Add(new Local { Id = 12, Nombre = "Local de prueba" });
        await db.SaveChangesAsync();
        var repository = new VentasRepository(db);
        await repository.ConfirmarDetalleAsync(Preview(), 12, 1, reemplazar: false);
        var op = await db.VentasOperaciones.OrderBy(x => x.Id).FirstAsync();
        op.NumeroFilaOrigen = 7;
        var idImportacion = op.IdImportacion;
        db.VentasIncidencias.AddRange(
            new VentaIncidencia { IdImportacion = idImportacion, Tipo = "T", Severidad = "Warning", Estado = "Abierta", Codigo = "X", Descripcion = "Fila 7: algo para revisar." },
            new VentaIncidencia { IdImportacion = idImportacion, Tipo = "T", Severidad = "Warning", Estado = "Abierta", Codigo = "X", Descripcion = "Fila 77: otra venta." },
            new VentaIncidencia { IdImportacion = idImportacion, Tipo = "T", Severidad = "Warning", Estado = "Abierta", Codigo = "X", Descripcion = "Hoja HISTORICO, fila 7: otro dato." });
        await db.SaveChangesAsync();

        var detalle = await repository.ObtenerOperacionAsync(op.Id);

        Assert.NotNull(detalle);
        Assert.Equal("ventas-sinteticas.xlsx", detalle!.ImportacionArchivo);
        Assert.Equal(7, detalle.NumeroFilaOrigen);
        Assert.Single(detalle.Pagos);
        var aviso = Assert.Single(detalle.Avisos);
        Assert.Contains("Fila 7:", aviso.Descripcion);
        Assert.Null(await repository.ObtenerOperacionAsync(999999));
    }

    [Fact]
    public async Task ControlDiario_SinResumenDiario_MuestraSumaDeTickets_YNoGuardaNada()
    {
        await using var db = NuevoContexto();
        db.Locales.AddRange(new Local { Id = 12, Nombre = "Local de prueba" }, new Local { Id = 13, Nombre = "Otro local" });
        await db.SaveChangesAsync();
        var repository = new VentasRepository(db);
        await repository.ConfirmarDetalleAsync(Preview(), 12, 1, reemplazar: false);
        var guardadas = await db.VentasConciliaciones.CountAsync();

        var result = await repository.ConciliacionesAsync(null, new DateTime(2025, 10, 18), new DateTime(2026, 11, 17));

        Assert.False(result.HayResumenDiario);
        var dia = Assert.Single(result.Items);
        Assert.Equal(12, dia.IdLocal);
        Assert.Equal(new DateTime(2026, 7, 1), dia.PeriodoDesde);
        Assert.Equal(100m, dia.TotalDetalle);
        Assert.Null(dia.TotalSnapshot);
        Assert.Null(dia.DiferenciaDetalleSnapshot);
        Assert.Equal("FaltaConsolidado", dia.Estado);
        Assert.Equal(2, dia.CantidadVentas);
        Assert.Equal(1, result.DiasSinResumen);
        Assert.Equal(guardadas, await db.VentasConciliaciones.CountAsync());
        Assert.Equal(1, guardadas);
    }

    [Fact]
    public async Task ControlDiario_ConResumenDiario_Compara()
    {
        await using var db = NuevoContexto();
        db.Locales.Add(new Local { Id = 12, Nombre = "Local de prueba" });
        await db.SaveChangesAsync();
        var repository = new VentasRepository(db);
        await repository.ConfirmarDetalleAsync(Preview(), 12, 1, reemplazar: false);
        var resumen = new VentaImportacion
        {
            IdLocal = 12, NombreArchivo = "resumen.xlsm", HashSHA256 = new string('b', 64), Formato = "KyoDailyConsolidatedV1",
            TipoFuente = VentaTipoFuente.FuenteConsolidada, Estado = "Confirmada",
            PeriodoDesde = new DateTime(2026, 7, 1), PeriodoHasta = new DateTime(2026, 7, 1), FechaImportacion = DateTime.Now
        };
        db.VentasImportaciones.Add(resumen);
        await db.SaveChangesAsync();
        db.VentasSnapshotsDiarios.Add(new VentaSnapshotDiario
        {
            IdImportacion = resumen.Id, IdLocal = 12, Fecha = new DateTime(2026, 7, 1),
            VentaNeta = 100m, CierreZNeto = 100m, EstadoCompletitud = "FuenteConsolidada", HojaOrigen = "HISTORICO"
        });
        await db.SaveChangesAsync();

        var result = await repository.ConciliacionesAsync(12, new DateTime(2026, 7, 1), new DateTime(2026, 7, 31));

        Assert.True(result.HayResumenDiario);
        var dia = Assert.Single(result.Items);
        Assert.Equal("Conciliado", dia.Estado);
        Assert.Equal(0m, dia.DiferenciaDetalleSnapshot);
        Assert.Equal(1, result.DiasCoinciden);
    }

    [Fact]
    public async Task DiferenciasDeCobro_SalenDelExcelPorTicket()
    {
        await using var db = NuevoContexto();
        db.Locales.Add(new Local { Id = 11, Nombre = "Charcas" });
        await db.SaveChangesAsync();
        var repository = new VentasRepository(db);
        var preview = Preview();
        var fecha = preview.Operaciones[0].Fecha;
        preview.Operaciones.Add(new VentaOperacionPreviewDto
        {
            IdVenta = "V-3", Fecha = fecha, NumeroFilaOrigen = 377, Subtotal = 67500m, Descuento = 67500m,
            Total = 1m, TotalOrigen = 67500m, ImporteCobrado = 1m, FormaPagoOriginal = "Efectivo-$",
            Pagos = new() { new VentaPagoPreviewDto { IdPago = "V-3:1", MedioPagoOrigen = "Efectivo-$", Importe = 1m } }
        });
        await repository.ConfirmarDetalleAsync(preview, 11, 1, reemplazar: false);

        var result = await repository.AjustesAsync(1, 25, null, new DateTime(2025, 10, 18), new DateTime(2026, 11, 17), null);

        var item = Assert.Single(result.Items);
        Assert.Equal(1, result.Total);
        Assert.Equal(1, result.DesdeTickets);
        Assert.Equal(VentaTipoFuente.FuenteDetalle, item.Fuente);
        Assert.Equal("Charcas", item.LocalNombre);
        Assert.Equal("V-3", item.IdVentaOrigen);
        Assert.Equal(0m, item.ValorOriginal);
        Assert.Equal(1m, item.ValorCobrado);
        Assert.Equal(-1m, item.Diferencia);
        Assert.Equal(1m, result.CobradoDeMas);
        Assert.StartsWith("Invitación", item.Motivo);
        Assert.NotNull(item.IdOperacion);

        Assert.Empty((await repository.AjustesAsync(1, 25, null, null, null, VentaAjusteEstado.Clasificado)).Items);
        Assert.Empty((await repository.AjustesAsync(1, 25, 99, null, null, null)).Items);
        Assert.Single((await repository.AjustesAsync(1, 25, 11, null, null, VentaAjusteEstado.Revisar)).Items);
    }

    [Fact]
    public async Task LocalesAsignados_TodosEsSoloLosAsignados_YUnLocalAjenoNoDevuelveNada()
    {
        await using var db = NuevoContexto();
        db.Locales.AddRange(new Local { Id = 11, Nombre = "Charcas" }, new Local { Id = 12, Nombre = "Cañitas" });
        await db.SaveChangesAsync();
        var repository = new VentasRepository(db);
        await repository.ConfirmarDetalleAsync(Preview(), 11, 1, reemplazar: false);
        var otro = Preview();
        otro.HashSHA256 = new string('c', 64);
        otro.Operaciones.ForEach(o => { o.IdVenta = "B-" + o.IdVenta; o.Pagos.ForEach(p => p.IdPago = "B-" + p.IdPago); });
        await repository.ConfirmarDetalleAsync(otro, 12, 1, reemplazar: false);
        var opAjena = await db.VentasOperaciones.FirstAsync(x => x.IdLocal == 12);
        db.VentasIncidencias.Add(new VentaIncidencia { IdImportacion = opAjena.IdImportacion, Tipo = "T", Severidad = "Warning", Estado = "Abierta", Codigo = "X", Descripcion = "Aviso de Cañitas." });
        await db.SaveChangesAsync();
        var soloCharcas = new[] { 11 };
        DateTime desde = new(2026, 1, 1), hasta = new(2026, 12, 31);

        var historial = await repository.HistorialAsync(1, 25, null, desde, hasta, soloCharcas);
        Assert.Equal(11, Assert.Single(historial.Items).IdLocal);
        var operaciones = await repository.OperacionesAsync(1, 25, null, desde, hasta, null, soloCharcas);
        Assert.Equal(2, operaciones.Total);
        Assert.All(operaciones.Items, x => Assert.Equal(11, x.IdLocal));
        var control = await repository.ConciliacionesAsync(null, desde, hasta, soloCharcas);
        Assert.Equal(11, Assert.Single(control.Items).IdLocal);
        Assert.Empty((await repository.IncidenciasAsync(1, 25, null, null, null, soloCharcas)).Items);

        Assert.Empty((await repository.OperacionesAsync(1, 25, 12, desde, hasta, null, soloCharcas)).Items);
        Assert.Empty((await repository.ConciliacionesAsync(12, desde, hasta, soloCharcas)).Items);
        Assert.Null(await repository.ObtenerOperacionAsync(opAjena.Id, soloCharcas));
        Assert.False(await repository.ResolverIncidenciaAsync((await db.VentasIncidencias.FirstAsync()).Id, "Resuelta", 1, soloCharcas));

        Assert.Equal(2, (await repository.HistorialAsync(1, 25, null, desde, hasta)).Total);
        Assert.Empty((await repository.HistorialAsync(1, 25, null, desde, hasta, Array.Empty<int>())).Items);
    }

    private static SistemaKyoGroupContext NuevoContexto() =>
        new(new DbContextOptionsBuilder<SistemaKyoGroupContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options);

    private static VentaTransaccionalPreviewDto Preview()
    {
        var fecha = new DateTime(2026, 7, 1, 21, 0, 0);
        return new VentaTransaccionalPreviewDto
        {
            NombreArchivo = "ventas-sinteticas.xlsx",
            HashSHA256 = new string('a', 64),
            Formato = "GedisTransactionalV1",
            PeriodoDesde = fecha.Date,
            PeriodoHasta = fecha.Date,
            CantidadOperaciones = 2,
            TotalCalculado = 100m,
            Operaciones = new()
            {
                Operacion("V-1", fecha, 100m, "Efectivo-$"),
                Operacion("V-2", fecha, 0m, "")
            }
        };
    }

    private static VentaOperacionPreviewDto Operacion(string id, DateTime fecha, decimal total, string forma) => new()
    {
        IdVenta = id,
        Fecha = fecha,
        Subtotal = total,
        Total = total,
        ImporteCobrado = total,
        FormaPagoOriginal = forma,
        Pagos = new() { new VentaPagoPreviewDto { IdPago = id + ":1", MedioPagoOrigen = forma, Importe = total } }
    };
}
