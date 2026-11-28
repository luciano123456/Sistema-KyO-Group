using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.DAL.Grid;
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
    public async Task ControlDiario_SoloResumen_ComparaContraCierreZ()
    {
        await using var db = NuevoContexto();
        db.Locales.Add(new Local { Id = 12, Nombre = "Local de prueba" });
        await db.SaveChangesAsync();
        var repository = new VentasRepository(db);
        var resumen = new VentaImportacion
        {
            IdLocal = 12, NombreArchivo = "resumen.xlsm", HashSHA256 = new string('c', 64), Formato = "KyoDailyConsolidatedV1",
            TipoFuente = VentaTipoFuente.FuenteConsolidada, Estado = "Confirmada",
            PeriodoDesde = new DateTime(2026, 8, 1), PeriodoHasta = new DateTime(2026, 8, 1), FechaImportacion = DateTime.Now
        };
        db.VentasImportaciones.Add(resumen);
        await db.SaveChangesAsync();
        db.VentasSnapshotsDiarios.Add(new VentaSnapshotDiario
        {
            IdImportacion = resumen.Id, IdLocal = 12, Fecha = new DateTime(2026, 8, 1),
            VentaNeta = 500m, CierreZNeto = 500m, EstadoCompletitud = "FuenteConsolidada", HojaOrigen = "HISTORICO"
        });
        await db.SaveChangesAsync();

        var result = await repository.ConciliacionesAsync(12, new DateTime(2026, 8, 1), new DateTime(2026, 8, 31));

        Assert.True(result.HayResumenDiario);
        var dia = Assert.Single(result.Items);
        Assert.Null(dia.TotalDetalle);
        Assert.Equal(500m, dia.TotalSnapshot);
        Assert.Equal(500m, dia.TotalCierreZ);
        Assert.Equal("Conciliado", dia.Estado);
        Assert.Equal(1, result.DiasCoinciden);
        Assert.Equal(1, result.DiasSinTickets);
        Assert.Equal(0, result.DiasSinResumen);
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
    public async Task AjustesGrid_FiltraOrdenaYRedactaElMotivo_ConResumenDeTodoElPeriodo()
    {
        await using var db = NuevoContexto();
        db.Locales.AddRange(new Local { Id = 11, Nombre = "Charcas" }, new Local { Id = 12, Nombre = "Cañitas" });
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
        // Una diferencia de la hoja CONTROL $1 del resumen diario, con su regla en crudo.
        db.VentasAjustes.Add(new VentaAjuste
        {
            IdLocal = 12, Fecha = new DateTime(2026, 7, 2), IdVentaOrigen = "R-9", NumeroFilaOrigen = 5, ValorOriginal = 5000m, ValorCobrado = 1m,
            Diferencia = 4999m, Categoria = "DIRECCION", Estado = VentaAjusteEstado.Clasificado, Tipo = "X", Importe = 4999m,
            Motivo = "RAZONSOCIAL CONTIENE JUAN PEREZ", FechaRegistra = DateTime.Now
        });
        await db.SaveChangesAsync();

        GridQuery Pedido(Action<GridQuery>? ajustar = null)
        {
            var q = new GridQuery { Take = 25 };
            ajustar?.Invoke(q);
            return q;
        }

        var todo = await repository.AjustesGridAsync(Pedido(), null, null, null);
        Assert.Equal(2, todo.Total);
        Assert.Equal(2, todo.Filtered);
        Assert.Equal(1, todo.Resumen.DesdeTickets);
        Assert.Equal(1, todo.Resumen.DesdeResumenDiario);
        Assert.Equal(4999m, todo.Resumen.CobradoDeMenos);
        Assert.Equal(1m, todo.Resumen.CobradoDeMas);
        var resumenDiario = todo.Items.Single(x => x.IdVentaOrigen == "R-9");
        Assert.Equal("Invitación de la dirección", resumenDiario.MotivoTexto);
        Assert.Equal("A nombre de Juan Perez", resumenDiario.ReglaTexto);
        Assert.StartsWith("Invitación", todo.Items.Single(x => x.IdVentaOrigen == "V-3").MotivoTexto);

        // Más reciente primero; y por diferencia (en valor absoluto, como se ve en pantalla).
        Assert.Equal("R-9", todo.Items[0].IdVentaOrigen);
        var porDiferencia = await repository.AjustesGridAsync(Pedido(q => { q.OrderColumn = 7; q.OrderDesc = false; }), null, null, null);
        Assert.Equal("V-3", porDiferencia.Items[0].IdVentaOrigen);

        Assert.Equal("R-9", Assert.Single((await repository.AjustesGridAsync(Pedido(q => q.ColumnSearches[7] = ">100"), null, null, null)).Items).IdVentaOrigen);
        Assert.Equal("V-3", Assert.Single((await repository.AjustesGridAsync(Pedido(q => q.ColumnSearches[7] = "<=1"), null, null, null)).Items).IdVentaOrigen);
        Assert.Equal("R-9", Assert.Single((await repository.AjustesGridAsync(Pedido(q => q.ColumnSearches[5] = ">=5000"), null, null, null)).Items).IdVentaOrigen);
        Assert.Equal("R-9", Assert.Single((await repository.AjustesGridAsync(Pedido(q => q.ColumnSearches[4] = "dirección"), null, null, null)).Items).IdVentaOrigen);
        Assert.Equal("R-9", Assert.Single((await repository.AjustesGridAsync(Pedido(q => q.ColumnSearches[4] = "juan"), null, null, null)).Items).IdVentaOrigen);
        Assert.Equal("V-3", Assert.Single((await repository.AjustesGridAsync(Pedido(q => q.ColumnSearches[8] = "Para revisar"), null, null, null)).Items).IdVentaOrigen);
        Assert.Equal("R-9", Assert.Single((await repository.AjustesGridAsync(Pedido(q => q.ColumnSearches[8] = "Con motivo"), null, null, null)).Items).IdVentaOrigen);
        Assert.Equal("R-9", Assert.Single((await repository.AjustesGridAsync(Pedido(q => q.ColumnSearches[2] = "cañitas"), null, null, null)).Items).IdVentaOrigen);
        Assert.Equal("R-9", Assert.Single((await repository.AjustesGridAsync(Pedido(q => q.ColumnSearches[1] = "02/07"), null, null, null)).Items).IdVentaOrigen);
        Assert.Equal("V-3", Assert.Single((await repository.AjustesGridAsync(Pedido(q => q.Search = "v-3"), null, null, null)).Items).IdVentaOrigen);

        // El resumen no cambia con los filtros de columna; el paginado sí recorta las filas.
        var filtrada = await repository.AjustesGridAsync(Pedido(q => q.ColumnSearches[7] = ">100"), null, null, null);
        Assert.Equal(1m, filtrada.Resumen.CobradoDeMas);
        var pagina = await repository.AjustesGridAsync(Pedido(q => { q.Skip = 1; q.Take = 1; }), null, null, null);
        Assert.Equal(2, pagina.Filtered);
        Assert.Equal("V-3", Assert.Single(pagina.Items).IdVentaOrigen);

        // Solo ve lo de sus locales.
        var soloCharcas = await repository.AjustesGridAsync(Pedido(), null, null, null, new[] { 11 });
        Assert.Equal("V-3", Assert.Single(soloCharcas.Items).IdVentaOrigen);
        Assert.Empty((await repository.AjustesGridAsync(Pedido(), 12, null, null, new[] { 11 })).Items);
    }

    [Fact]
    public async Task ControlDiarioGrid_FiltraOrdenaYPagina_ConResumenDelPeriodo()
    {
        await using var db = NuevoContexto();
        db.Locales.Add(new Local { Id = 12, Nombre = "Local de prueba" });
        await db.SaveChangesAsync();
        var repository = new VentasRepository(db);
        await repository.ConfirmarDetalleAsync(Preview(), 12, 1, reemplazar: false);
        var desde = new DateTime(2026, 7, 1);
        var hasta = new DateTime(2026, 7, 31);

        GridQuery Pedido(Action<GridQuery>? ajustar = null)
        {
            var q = new GridQuery { Take = 25 };
            ajustar?.Invoke(q);
            return q;
        }

        var todo = await repository.ConciliacionesGridAsync(Pedido(), 12, desde, hasta);
        Assert.Equal(1, todo.Total);
        Assert.Equal(1, todo.Filtered);
        Assert.Equal(1, todo.Resumen.Total);
        Assert.Empty(todo.Resumen.Items);                  // el resumen no repite las filas
        Assert.Equal(1, todo.Resumen.DiasSinResumen);
        Assert.False(todo.Resumen.HayResumenDiario);
        Assert.Equal(0, todo.Resumen.DiasConResumen);
        Assert.Equal(100m, todo.Resumen.SumaTickets);
        var dia = Assert.Single(todo.Items);
        Assert.Equal(100m, dia.TotalDetalle);

        Assert.Single((await repository.ConciliacionesGridAsync(Pedido(q => q.ColumnSearches[0] = "1/7"), 12, desde, hasta)).Items);
        Assert.Empty((await repository.ConciliacionesGridAsync(Pedido(q => q.ColumnSearches[0] = "2/7"), 12, desde, hasta)).Items);
        Assert.Single((await repository.ConciliacionesGridAsync(Pedido(q => q.ColumnSearches[1] = "prueba"), 12, desde, hasta)).Items);
        Assert.Single((await repository.ConciliacionesGridAsync(Pedido(q => q.ColumnSearches[2] = ">=100"), 12, desde, hasta)).Items);
        Assert.Empty((await repository.ConciliacionesGridAsync(Pedido(q => q.ColumnSearches[2] = ">100"), 12, desde, hasta)).Items);
        // Sin resumen diario no hay valor en esa columna: nunca cumple un filtro numérico.
        Assert.Empty((await repository.ConciliacionesGridAsync(Pedido(q => q.ColumnSearches[3] = ">=0"), 12, desde, hasta)).Items);
        Assert.Single((await repository.ConciliacionesGridAsync(Pedido(q => q.ColumnSearches[6] = "Sin resumen para comparar"), 12, desde, hasta)).Items);
        Assert.Empty((await repository.ConciliacionesGridAsync(Pedido(q => q.ColumnSearches[6] = "Coincide"), 12, desde, hasta)).Items);
        Assert.Single((await repository.ConciliacionesGridAsync(Pedido(q => { q.OrderColumn = 3; q.OrderDesc = true; }), 12, desde, hasta)).Items);

        // Un local que no es suyo no devuelve nada.
        Assert.Empty((await repository.ConciliacionesGridAsync(Pedido(), 12, desde, hasta, new[] { 99 })).Items);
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

    [Fact]
    public async Task OperacionesGrid_FiltraPorColumna_Ordena_Busca_YPagina()
    {
        await using var db = NuevoContexto();
        db.Locales.Add(new Local { Id = 11, Nombre = "Charcas" });
        await db.SaveChangesAsync();
        var repository = new VentasRepository(db);
        var preview = Preview();
        preview.Operaciones.Add(Operacion("V-3", new DateTime(2026, 7, 1, 22, 0, 0), 250m, "Efectivo-$"));
        await repository.ConfirmarDetalleAsync(preview, 11, 1, reemplazar: false);
        var locales = new[] { 11 };

        GridQuery Pedido(Action<GridQuery>? ajustar = null)
        {
            var q = new GridQuery { Take = 25 };
            ajustar?.Invoke(q);
            return q;
        }

        var porTotal = await repository.OperacionesGridAsync(Pedido(q => { q.OrderColumn = 10; q.OrderDesc = true; }), null, null, null, locales);
        Assert.Equal(3, porTotal.Total);
        Assert.Equal(new[] { "V-3", "V-1", "V-2" }, porTotal.Items.Select(x => x.IdVenta));
        Assert.Equal(3, porTotal.Resumen.Cantidad);
        Assert.Equal(350m, porTotal.Resumen.TotalVendido);
        Assert.Equal(350m, porTotal.Resumen.TotalCobrado);
        Assert.Equal(Math.Round(350m / 3m, 10), Math.Round(porTotal.Resumen.TicketPromedio, 10));

        var mayores = await repository.OperacionesGridAsync(Pedido(q => q.ColumnSearches[10] = ">=100"), null, null, null, locales);
        Assert.Equal(3, mayores.Total);
        Assert.Equal(2, mayores.Filtered);
        Assert.Equal(2, mayores.Resumen.Cantidad);
        Assert.Equal(350m, mayores.Resumen.TotalVendido); // V-1 (100) + V-3 (250); el resumen sigue el filtro de columna
        var exacto = await repository.OperacionesGridAsync(Pedido(q => q.ColumnSearches[10] = "250,00"), null, null, null, locales);
        Assert.Equal("V-3", Assert.Single(exacto.Items).IdVenta);
        Assert.Equal(250m, exacto.Resumen.TotalVendido);
        Assert.Equal(1, exacto.Resumen.CantidadActivas);

        var porVenta = await repository.OperacionesGridAsync(Pedido(q => q.ColumnSearches[3] = "V-2"), null, null, null, locales);
        Assert.Equal("V-2", Assert.Single(porVenta.Items).IdVenta);

        Assert.Equal(3, (await repository.OperacionesGridAsync(Pedido(q => q.ColumnSearches[1] = "01/07/2026"), null, null, null, locales)).Filtered);
        Assert.Equal(3, (await repository.OperacionesGridAsync(Pedido(q => q.ColumnSearches[1] = "1/7"), null, null, null, locales)).Filtered);
        Assert.Equal(0, (await repository.OperacionesGridAsync(Pedido(q => q.ColumnSearches[1] = "02/07"), null, null, null, locales)).Filtered);
        Assert.Equal(3, (await repository.OperacionesGridAsync(Pedido(q => q.ColumnSearches[12] = "Válida"), null, null, null, locales)).Filtered);
        Assert.Equal(0, (await repository.OperacionesGridAsync(Pedido(q => q.ColumnSearches[12] = "Anulada"), null, null, null, locales)).Filtered);

        var busqueda = await repository.OperacionesGridAsync(Pedido(q => q.Search = "V-1"), null, null, null, locales);
        Assert.Equal("V-1", Assert.Single(busqueda.Items).IdVenta);
        Assert.Equal(3, busqueda.Total);   // el total no cambia con la búsqueda: es el de los filtros de arriba

        var segundaPagina = await repository.OperacionesGridAsync(Pedido(q => { q.Take = 2; q.Skip = 2; q.OrderColumn = 10; q.OrderDesc = true; }), null, null, null, locales);
        Assert.Equal("V-2", Assert.Single(segundaPagina.Items).IdVenta);

        Assert.Empty((await repository.OperacionesGridAsync(Pedido(), null, null, null, Array.Empty<int>())).Items);
    }

    [Fact]
    public async Task HistorialGrid_FiltraPorTipoYPeriodo_YRespetaLosLocales()
    {
        await using var db = NuevoContexto();
        db.Locales.AddRange(new Local { Id = 11, Nombre = "Charcas" }, new Local { Id = 12, Nombre = "Cañitas" });
        await db.SaveChangesAsync();
        var repository = new VentasRepository(db);
        await repository.ConfirmarDetalleAsync(Preview(), 11, 1, reemplazar: false);
        db.VentasImportaciones.Add(new VentaImportacion
        {
            IdLocal = 12, NombreArchivo = "resumen.xlsm", HashSHA256 = new string('b', 64), Formato = "KyoDailyConsolidatedV1",
            TipoFuente = VentaTipoFuente.FuenteConsolidada, Estado = "Confirmada",
            PeriodoDesde = new DateTime(2026, 6, 1), PeriodoHasta = new DateTime(2026, 6, 30), FechaImportacion = DateTime.Now
        });
        await db.SaveChangesAsync();
        var ambos = new[] { 11, 12 };

        GridQuery Pedido(Action<GridQuery> ajustar)
        {
            var q = new GridQuery { Take = 25 };
            ajustar(q);
            return q;
        }

        Assert.Equal(2, (await repository.HistorialGridAsync(Pedido(_ => { }), null, null, null, ambos)).Total);
        Assert.Equal(11, Assert.Single((await repository.HistorialGridAsync(Pedido(q => q.ColumnSearches[5] = "Ventas por ticket"), null, null, null, ambos)).Items).IdLocal);
        Assert.Equal(12, Assert.Single((await repository.HistorialGridAsync(Pedido(q => q.ColumnSearches[5] = "Resumen diario"), null, null, null, ambos)).Items).IdLocal);
        // Un día completo trae los archivos cuyo período lo cubre.
        Assert.Equal(12, Assert.Single((await repository.HistorialGridAsync(Pedido(q => q.ColumnSearches[3] = "15/06/2026"), null, null, null, ambos)).Items).IdLocal);
        Assert.Equal(11, Assert.Single((await repository.HistorialGridAsync(Pedido(q => q.ColumnSearches[3] = "01/07/2026"), null, null, null, ambos)).Items).IdLocal);
        Assert.Equal(11, Assert.Single((await repository.HistorialGridAsync(Pedido(q => q.ColumnSearches[4] = "Charcas"), null, null, null, ambos)).Items).IdLocal);
        Assert.Equal(11, Assert.Single((await repository.HistorialGridAsync(Pedido(_ => { }), null, null, null, new[] { 11 })).Items).IdLocal);
    }

    [Fact]
    public async Task EliminarOperacionesMasivo_BorraLasPermitidas_ActualizaElArchivo_YInformaLasQueNo()
    {
        await using var db = NuevoContexto();
        db.Locales.AddRange(new Local { Id = 11, Nombre = "Charcas" }, new Local { Id = 12, Nombre = "Cañitas" });
        await db.SaveChangesAsync();
        var repository = new VentasRepository(db);
        var propio = Preview();
        propio.Operaciones.Add(Operacion("V-3", new DateTime(2026, 7, 1, 22, 0, 0), 250m, "Efectivo-$"));
        await repository.ConfirmarDetalleAsync(propio, 11, 1, reemplazar: false);
        var ajeno = Preview();
        ajeno.HashSHA256 = new string('c', 64);
        ajeno.Operaciones.ForEach(o => { o.IdVenta = "B-" + o.IdVenta; o.Pagos.ForEach(p => p.IdPago = "B-" + p.IdPago); });
        await repository.ConfirmarDetalleAsync(ajeno, 12, 1, reemplazar: false);
        var mias = await db.VentasOperaciones.Where(x => x.IdLocal == 11).OrderBy(x => x.Id).ToListAsync();
        var deOtroLocal = await db.VentasOperaciones.FirstAsync(x => x.IdLocal == 12);

        var resultado = await repository.EliminarOperacionesMasivoAsync(
            new long[] { mias[0].Id, mias[1].Id, deOtroLocal.Id, 999999 }, 1, new[] { 11 });

        Assert.Equal(2, resultado.Eliminados);
        Assert.Equal(2, resultado.Fallidos.Count);
        Assert.Contains(resultado.Fallidos, f => f.Id == deOtroLocal.Id && f.Motivo.Contains("local"));
        Assert.Contains(resultado.Fallidos, f => f.Id == 999999 && f.Motivo.Contains("no existe"));
        Assert.Equal(1, await db.VentasOperaciones.CountAsync(x => x.IdLocal == 11));
        Assert.Equal(2, await db.VentasOperaciones.CountAsync(x => x.IdLocal == 12));
        var archivo = await db.VentasImportaciones.SingleAsync(x => x.IdLocal == 11);
        Assert.Equal(1, archivo.CantidadRegistros);
        Assert.Equal(250m, archivo.TotalCalculado);
        Assert.Equal(1, await db.VentasPagos.CountAsync(x => x.IdOperacion == mias[2].Id));
        Assert.Equal(0, await db.VentasPagos.CountAsync(x => x.IdOperacion == mias[0].Id || x.IdOperacion == mias[1].Id));

        // Al borrar la última venta, el archivo también se quita (así no bloquea volver a cargar el Excel).
        var ultima = await repository.EliminarOperacionesMasivoAsync(new long[] { mias[2].Id }, 1, new[] { 11 });
        Assert.Equal(1, ultima.Eliminados);
        Assert.False(await db.VentasImportaciones.AnyAsync(x => x.IdLocal == 11));
        Assert.True(await db.VentasImportaciones.AnyAsync(x => x.IdLocal == 12));
    }

    [Fact]
    public async Task EliminarImportacionesMasivo_BorraLasPermitidas_YInformaLasQueNo()
    {
        await using var db = NuevoContexto();
        db.Locales.AddRange(new Local { Id = 11, Nombre = "Charcas" }, new Local { Id = 12, Nombre = "Cañitas" });
        await db.SaveChangesAsync();
        var repository = new VentasRepository(db);
        await repository.ConfirmarDetalleAsync(Preview(), 11, 1, reemplazar: false);
        var ajeno = Preview();
        ajeno.HashSHA256 = new string('c', 64);
        ajeno.Operaciones.ForEach(o => { o.IdVenta = "B-" + o.IdVenta; o.Pagos.ForEach(p => p.IdPago = "B-" + p.IdPago); });
        await repository.ConfirmarDetalleAsync(ajeno, 12, 1, reemplazar: false);
        var mio = await db.VentasImportaciones.SingleAsync(x => x.IdLocal == 11);
        var deOtroLocal = await db.VentasImportaciones.SingleAsync(x => x.IdLocal == 12);

        var resultado = await repository.EliminarImportacionesMasivoAsync(new[] { mio.Id, deOtroLocal.Id, 999999 }, 1, new[] { 11 });

        Assert.Equal(1, resultado.Eliminados);
        Assert.Equal(2, resultado.Fallidos.Count);
        Assert.Contains(resultado.Fallidos, f => f.Id == deOtroLocal.Id && f.Etiqueta == deOtroLocal.NombreArchivo);
        Assert.False(await db.VentasImportaciones.AnyAsync(x => x.IdLocal == 11));
        Assert.Equal(0, await db.VentasOperaciones.CountAsync(x => x.IdLocal == 11));
        Assert.Equal(2, await db.VentasOperaciones.CountAsync(x => x.IdLocal == 12));
    }

    [Fact]
    public async Task RankingClientes_AgrupaPorCliente_OrdenaPorMonto_YPermiteDrillDown()
    {
        await using var db = NuevoContexto();
        db.Locales.Add(new Local { Id = 11, Nombre = "Charcas" });
        await db.SaveChangesAsync();
        var repository = new VentasRepository(db);
        var preview = Preview();
        preview.Operaciones = new()
        {
            Operacion("A-1", new DateTime(2026, 7, 1, 20, 0, 0), 400m, "Efectivo-$"),
            Operacion("A-2", new DateTime(2026, 7, 2, 21, 0, 0), 100m, "Efectivo-$"),
            Operacion("B-1", new DateTime(2026, 7, 1, 22, 0, 0), 250m, "Tarjeta-$"),
            Operacion("C-1", new DateTime(2026, 7, 3, 12, 0, 0), 50m, "Efectivo-$")
        };
        preview.Operaciones[0].Cliente = "Cliente Top";
        preview.Operaciones[0].RazonSocial = "Cliente Top";
        preview.Operaciones[1].Cliente = "Cliente Top";
        preview.Operaciones[1].RazonSocial = "Cliente Top";
        preview.Operaciones[2].Cliente = "Cliente Medio";
        preview.Operaciones[2].RazonSocial = "Cliente Medio";
        // C-1 queda sin cliente: no debe entrar al ranking.
        preview.CantidadOperaciones = 4;
        preview.TotalCalculado = 800m;
        preview.PeriodoDesde = new DateTime(2026, 7, 1);
        preview.PeriodoHasta = new DateTime(2026, 7, 3);
        await repository.ConfirmarDetalleAsync(preview, 11, 1, reemplazar: false);

        var ranking = await repository.RankingClientesAsync(
            1, 25, 11, new DateTime(2026, 7, 1), new DateTime(2026, 7, 3), null, "monto", new[] { 11 });

        Assert.Equal(2, ranking.ClientesDistintos);
        Assert.Equal(3, ranking.VentasConCliente);
        Assert.Equal(750m, ranking.MontoTotalClientes);
        Assert.Equal(2, ranking.Items.Count);
        Assert.Equal("Cliente Top", ranking.Items[0].Nombre);
        Assert.Equal(2, ranking.Items[0].CantidadVentas);
        Assert.Equal(500m, ranking.Items[0].MontoTotal);
        Assert.Equal(1, ranking.Items[0].Posicion);
        Assert.StartsWith("nom|", ranking.Items[0].Clave);

        var ventas = await repository.RankingClienteVentasAsync(
            ranking.Items[0].Clave, 1, 25, 11, new DateTime(2026, 7, 1), new DateTime(2026, 7, 3), new[] { 11 });
        Assert.Equal(2, ventas.Total);
        Assert.Equal(2, ventas.Items.Count);
        Assert.All(ventas.Items, x => Assert.Equal(11, x.IdLocal));

        var porCantidad = await repository.RankingClientesAsync(
            1, 25, 11, new DateTime(2026, 7, 1), new DateTime(2026, 7, 3), "Top", "cantidad", new[] { 11 });
        Assert.Equal(1, porCantidad.ClientesDistintos);
        Assert.Equal("Cliente Top", Assert.Single(porCantidad.Items).Nombre);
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
