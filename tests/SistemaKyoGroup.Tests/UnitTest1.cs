using ClosedXML.Excel;
using SistemaKyoGroup.Application.Helpers;
using System.Security.Cryptography;

namespace SistemaKyoGroup.Tests;

public class SalesExcelParserTests
{
    [Fact]
    public void RankingVentas_DetectaMetadataYHeader_YConservaValoresEspeciales()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Ranking");
        sheet.Cell("A1").Value = "Informe";
        sheet.Cell("B1").Value = "Empresa";
        sheet.Cell("C1").Value = "Usuario";
        sheet.Cell("D1").Value = "Fecha";
        sheet.Cell("A2").Value = "RankingVentas";
        sheet.Cell("B2").Value = "Empresa sintética";
        sheet.Cell("C2").Value = "usuario-prueba";
        sheet.Cell("D2").Value = new DateTime(2026, 11, 16);
        SetRow(sheet, 4, "Producto", "Cantidad", "Descripción P", "Precio P", "Costo", "Rubro P", "Rubro", "Total");
        SetRow(sheet, 5, "0007", 1.5m, "Producto sintético", 0m, null, "Pruebas", 8, 10m);
        sheet.Cell(6, 8).Value = 10m; // pie: total declarado, no una venta

        var bytes = Save(workbook);
        using var stream = new MemoryStream(bytes);

        var result = RankingVentasExcelParser.Parse(stream, "ranking-sintetico.xlsx");

        Assert.Null(result.Error);
        Assert.Equal("RankingVentas", result.Informe);
        Assert.Equal("Empresa sintética", result.Empresa);
        Assert.Equal(new DateTime(2026, 11, 16), result.FechaSugerida);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), result.HashSHA256);
        Assert.Equal(1, result.CantidadLineas);
        Assert.Equal(10m, result.TotalCalculado);
        Assert.Equal(10m, result.TotalDeclarado);

        var line = Assert.Single(result.Lineas);
        Assert.Equal("0007", line.Codigo);
        Assert.Equal(1.5m, line.Cantidad);
        Assert.Equal(0m, line.PrecioUnitario);
        Assert.Null(line.CostoUnitarioExcel);
        Assert.Contains(result.Incidencias, x => x.Codigo == "PRECIO_CERO");
        Assert.Contains(result.Incidencias, x => x.Codigo == "CANTIDAD_FRACCIONARIA");
        Assert.Contains(result.Incidencias, x => x.Codigo == "TOTAL_LINEA_DIFIERE");
    }

    [Fact]
    public void GedisTransactionalV1_HeaderFila4_ConservaTextoYSignos_YExcluyeFooter()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Ventas");
        sheet.Cell("D2").Value = new DateTime(2026, 11, 16, 18, 30, 0);
        SetRow(sheet, 4,
            "Id Vent", "Fecha", "Total", "Descuento", "Forma de pago", "Importe",
            "CAE", "Mesa", "Anular", "Tipo comprobante");
        SetRow(sheet, 5,
            "V-001", new DateTime(2026, 11, 15), -100m, 0m, "Efectivo", -90m,
            "00123456789012", "0004", "Sí", "Nota Crédito A");
        SetRow(sheet, 6, null, null, null, null, "TOTAL", -90m, null, null, null, null);

        using var stream = new MemoryStream(Save(workbook));
        var envelope = VentasExcelParser.Parse(stream, "gedis-sintetico.xlsx");

        Assert.Equal("GedisTransactionalV1", envelope.Formato);
        var result = Assert.IsType<SistemaKyoGroup.Models.Ventas.VentaTransaccionalPreviewDto>(envelope.Transaccional);
        Assert.Equal(1, result.CantidadOperaciones);
        Assert.Equal(1, result.CantidadPagos);
        Assert.Equal(new DateTime(2026, 11, 16, 18, 30, 0), result.FechaGeneracion);

        var operation = Assert.Single(result.Operaciones);
        Assert.Equal("00123456789012", operation.CAE);
        Assert.Equal("0004", operation.Mesa);
        Assert.True(operation.Anulada);
        Assert.True(operation.EsNotaCredito);
        Assert.Equal(-90m, Assert.Single(operation.Pagos).Importe);
        Assert.Contains(result.Incidencias, x => x.Codigo == "TOTAL_DESCUENTO_IMPORTE");
    }

    [Fact]
    public void KyoDailyConsolidatedV1_ImportaHistoricoYControl_IgnoraBaseYValidaEcuaciones()
    {
        using var workbook = new XLWorkbook();
        var historical = workbook.AddWorksheet("HISTÓRICO");
        SetRow(historical, 3,
            "Local", "Fecha Turno", "Venta Bruta", "Nota Crédito", "Venta Neta",
            "Venta Fuera Salon Dia", "Venta Fuera Salon Noche", "Venta Fuera Salon",
            "Venta Salon Dia", "Venta Salon Noche", "Venta Salon",
            "Retiro Total", "Domicilio Total", "Peya Total", "Pedidos Total",
            "Z Bruto", "Z Nota Crédito", "Z Neto");
        SetRow(historical, 4,
            "LOCAL-TEST", new DateTime(2026, 11, 15), 100m, -10m, 95m,
            10m, 5m, 20m, 30m, 20m, 60m, 1, 2, 3, 7, 100m, -5m, 96m);

        var control = workbook.AddWorksheet("CONTROL $1");
        SetRow(control, 2,
            "Local", "Fecha Turno", "Id Vent", "Importe Cobrado", "Valor Original", "Diferencia", "Mesa");
        SetRow(control, 3,
            "LOCAL-TEST", new DateTime(2026, 11, 15), "V-001", 80m, 100m, 10m, "0004");

        var baseSheet = workbook.AddWorksheet("BASE");
        SetRow(baseSheet, 1, "Local", "Fecha Turno", "Venta Bruta", "Venta Neta", "Pedidos Total");
        SetRow(baseSheet, 2, "LOCAL-TEST", new DateTime(2026, 11, 15), 9999m, 9999m, 999);

        using var stream = new MemoryStream(Save(workbook));
        var envelope = VentasExcelParser.Parse(stream, "consolidado-sintetico.xlsm");

        Assert.Equal("KyoDailyConsolidatedV1", envelope.Formato);
        var result = Assert.IsType<SistemaKyoGroup.Models.Ventas.VentaConsolidadaPreviewDto>(envelope.Consolidado);
        Assert.Equal(1, result.CantidadSnapshots);
        Assert.Equal(1, result.CantidadAjustes);
        Assert.Equal(95m, result.TotalCalculado);
        Assert.Equal("HISTÓRICO", Assert.Single(result.Snapshots).HojaOrigen);
        Assert.Equal("0004", Assert.Single(result.Ajustes).Mesa);

        var codes = result.Incidencias.Select(x => x.Codigo).ToHashSet();
        Assert.Contains("VENTA_NETA", codes);
        Assert.Contains("FUERA_SALON", codes);
        Assert.Contains("VENTA_SALON", codes);
        Assert.Contains("PEDIDOS", codes);
        Assert.Contains("CIERRE_Z", codes);
        Assert.Contains("AJUSTE_DIFERENCIA", codes);
        Assert.Contains("BASE_SOLAPADA", codes);
    }

    private static byte[] Save(XLWorkbook workbook)
    {
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void SetRow(IXLWorksheet sheet, int row, params object?[] values)
    {
        for (var index = 0; index < values.Length; index++)
        {
            var value = values[index];
            if (value is not null)
                sheet.Cell(row, index + 1).Value = XLCellValue.FromObject(value);
        }
    }
}