using ClosedXML.Excel;
using SistemaKyoGroup.Models.Ventas;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SistemaKyoGroup.Application.Helpers;

/// <summary>
/// Detecta y lee exportaciones de ventas sin persistirlas. El hash es la clave de
/// idempotencia que deberá usar posteriormente el servicio de importación.
/// </summary>
public static class VentasExcelParser
{
    private static readonly IVentasExcelAdapter[] Adapters =
    {
        new GedisTransactionalV1Adapter(),
        new KyoDailyConsolidatedV1Adapter()
    };

    public static VentasExcelPreviewDto Parse(Stream stream, string fileName)
    {
        using var content = new MemoryStream();
        stream.CopyTo(content);
        var bytes = content.ToArray();
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        content.Position = 0;
        using var workbook = new XLWorkbook(content);

        var adapter = Adapters.FirstOrDefault(x => x.CanParse(workbook))
            ?? throw new InvalidDataException("Este Excel no tiene el formato de ventas que conocemos. Revisá que sea la exportación de ventas de la caja o el resumen diario de locales.");
        return adapter.Parse(workbook, fileName, hash);
    }
}

internal interface IVentasExcelAdapter
{
    bool CanParse(XLWorkbook workbook);
    VentasExcelPreviewDto Parse(XLWorkbook workbook, string fileName, string hash);
}

internal sealed class GedisTransactionalV1Adapter : IVentasExcelAdapter
{
    private static readonly string[] Required = { "idvent", "fecha", "total", "formadepago", "importe" };

    public bool CanParse(XLWorkbook workbook) => FindTable(workbook) is not null;

    public VentasExcelPreviewDto Parse(XLWorkbook workbook, string fileName, string hash)
    {
        var table = FindTable(workbook) ?? throw new InvalidDataException("No se encontró la tabla de ventas dentro del Excel.");
        var (ws, headerRow, columns) = table;
        var preview = new VentaTransaccionalPreviewDto
        {
            NombreArchivo = fileName,
            HashSHA256 = hash,
            Formato = "GedisTransactionalV1",
            TipoFuente = VentaTipoFuente.FuenteDetalle,
            HojaOrigen = ws.Name,
            FechaGeneracion = ExcelImport.CellDate(ws.Cell(2, 4))
        };

        var operations = new Dictionary<string, VentaOperacionPreviewDto>(StringComparer.OrdinalIgnoreCase);
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? headerRow;
        for (var row = headerRow + 1; row <= lastRow; row++)
        {
            var idVenta = ExcelImport.Text(ws.Cell(row, columns["idvent"]));
            if (string.IsNullOrWhiteSpace(idVenta))
                continue; // pie de informe o fila vacía

            var fecha = ExcelImport.CellDate(ws.Cell(row, columns["fecha"]));
            if (!fecha.HasValue)
            {
                Issue(preview, "FECHA_INVALIDA", "Error", $"Fila {row}: la fecha está vacía o no se entiende. Esta fila no se cargó; corregila en el Excel.");
                continue;
            }

            var total = ExcelImport.Decimal(ws.Cell(row, columns["total"]), out var totalOk);
            var descuento = ExcelImport.Decimal(ws.Cell(row, columns["descuento"]), out var descuentoOk);
            var importe = ExcelImport.Decimal(ws.Cell(row, columns["importe"]), out var importeOk);
            if (!totalOk || !descuentoOk || !importeOk)
                Issue(preview, "NUMERO_INVALIDO", "Error", $"Fila {row}: el total, el descuento o el importe cobrado no es un número. Revisá esa fila en el Excel.");

            if (!operations.TryGetValue(idVenta, out var operation))
            {
                operation = new VentaOperacionPreviewDto
                {
                    IdVenta = idVenta,
                    NumeroFilaOrigen = row,
                    TurnoId = Value(ws, row, columns, "turnoid"),
                    Turno = Value(ws, row, columns, "turno"),
                    Fecha = fecha.Value,
                    FechaFiscal = Date(ws, row, columns, "fechafiscal"),
                    FechaEntrega = Date(ws, row, columns, "fechaentrega"),
                    PuntoDeVenta = Value(ws, row, columns, "puntodeventa"),
                    RazonSocial = Value(ws, row, columns, "razonsocial"),
                    TipoComprobante = Value(ws, row, columns, "tipocomprobante"),
                    NroComp = Value(ws, row, columns, "nrocomp"),
                    Anular = Value(ws, row, columns, "anular"),
                    Identificador = Value(ws, row, columns, "identificador"),
                    Mesa = Value(ws, row, columns, "mesa"),
                    Concepto = Value(ws, row, columns, "concepto"),
                    CAE = Value(ws, row, columns, "cae"),
                    Cubiertos = Int(ws, row, columns, "cubiertos"),
                    Mozo = Value(ws, row, columns, "mozo"),
                    Canal = Value(ws, row, columns, "concepto"),
                    Cliente = Value(ws, row, columns, "razonsocial"),
                    Subtotal = total,
                    Descuento = descuento,
                    Total = importe,
                    TotalOrigen = total,
                    FormaPagoOriginal = Value(ws, row, columns, "formadepago"),
                    ImporteCobrado = importe,
                    TarjetaVip = Value(ws, row, columns, "tarjetavip"),
                    Anulada = ExcelImport.IsTrue(Value(ws, row, columns, "anular")),
                    EsNotaCredito = total < 0 || (Value(ws, row, columns, "tipocomprobante")?.Contains("credito", StringComparison.OrdinalIgnoreCase) ?? false)
                };
                foreach (var pair in columns)
                    operation.CamposOrigen[pair.Key] = ExcelImport.Text(ws.Cell(row, pair.Value));
                operations.Add(idVenta, operation);
            }

            var forma = Value(ws, row, columns, "formadepago") ?? "";
            operation.Pagos.Add(new VentaPagoPreviewDto
            {
                IdPago = $"{idVenta}:{row}",
                MedioPagoOrigen = forma,
                Importe = importe
            });

            if (LooksConcatenated(forma))
                Issue(preview, "MEDIOS_CONCATENADOS", "Info",
                    $"Fila {row}: el pago combina varios medios (por ejemplo, efectivo + tarjeta) en una sola celda. Se guardó tal cual; no hace falta hacer nada.");
            if (Math.Abs((total - descuento) - importe) > 0.01m)
                Issue(preview, "TOTAL_DESCUENTO_IMPORTE", "Warning",
                    $"Fila {row}: el total menos el descuento da {ExcelImport.Money(total - descuento)}, pero lo cobrado fue {ExcelImport.Money(importe)} (diferencia de {ExcelImport.Money(Math.Abs(total - descuento - importe))}). Revisá si es un redondeo.");
        }

        preview.Operaciones = operations.Values.OrderBy(x => x.NumeroFilaOrigen).ToList();
        preview.CantidadOperaciones = preview.Operaciones.Count;
        preview.CantidadPagos = preview.Operaciones.Sum(x => x.Pagos.Count);
        preview.PeriodoDesde = preview.Operaciones.Count == 0 ? null : preview.Operaciones.Min(x => x.Fecha).Date;
        preview.PeriodoHasta = preview.Operaciones.Count == 0 ? null : preview.Operaciones.Max(x => x.Fecha).Date;
        preview.TotalCalculado = preview.Operaciones.Sum(x => x.Total);
        return new VentasExcelPreviewDto { HashSHA256 = hash, Formato = preview.Formato, Transaccional = preview };
    }

    private static (IXLWorksheet Sheet, int Header, Dictionary<string, int> Columns)? FindTable(XLWorkbook workbook)
    {
        foreach (var ws in workbook.Worksheets)
        {
            var maxRow = Math.Min(20, ws.LastRowUsed()?.RowNumber() ?? 0);
            for (var row = 1; row <= maxRow; row++)
            {
                var map = ExcelImport.Columns(ws, row);
                if (Required.All(map.ContainsKey)) return (ws, row, map);
            }
        }
        return null;
    }

    private static string? Value(IXLWorksheet ws, int row, Dictionary<string, int> map, string name) =>
        map.TryGetValue(name, out var col) ? ExcelImport.NullText(ws.Cell(row, col)) : null;

    private static DateTime? Date(IXLWorksheet ws, int row, Dictionary<string, int> map, string name) =>
        map.TryGetValue(name, out var col) ? ExcelImport.CellDate(ws.Cell(row, col)) : null;

    private static int? Int(IXLWorksheet ws, int row, Dictionary<string, int> map, string name)
    {
        if (!map.TryGetValue(name, out var col)) return null;
        var value = ExcelImport.Decimal(ws.Cell(row, col), out var ok);
        return ok ? (int)Math.Round(value) : null;
    }

    private static bool LooksConcatenated(string value) =>
        Regex.IsMatch(value, @"(\+|;|\||,\s*(?=[A-Za-z]))") ||
        Regex.Matches(value, @"(?:Efectivo|Tarjeta|Transferencia|MercadoPago)", RegexOptions.IgnoreCase).Count > 1;

    private static void Issue(VentaTransaccionalPreviewDto preview, string code, string severity, string description) =>
        preview.Incidencias.Add(ExcelImport.Issue(code, severity, description));
}

internal sealed class KyoDailyConsolidatedV1Adapter : IVentasExcelAdapter
{
    private static readonly string[] HistoricRequired = { "local", "fechaturno", "ventabruta", "ventaneta", "pedidostotal" };
    private static readonly string[] AdjustmentRequired = { "local", "fechaturno", "idvent", "importecobrado", "valororiginal" };

    public bool CanParse(XLWorkbook workbook) =>
        workbook.Worksheets.Any(x => ExcelImport.Normalize(x.Name) == "historico") &&
        workbook.Worksheets.Any(x => ExcelImport.Normalize(x.Name) == "control1");

    public VentasExcelPreviewDto Parse(XLWorkbook workbook, string fileName, string hash)
    {
        var preview = new VentaConsolidadaPreviewDto
        {
            NombreArchivo = fileName,
            HashSHA256 = hash,
            Formato = "KyoDailyConsolidatedV1"
        };
        var historic = workbook.Worksheets.First(x => ExcelImport.Normalize(x.Name) == "historico");
        var historyMap = FindHeader(historic, HistoricRequired);
        ParseHistory(historic, historyMap, preview);

        var control = workbook.Worksheets.First(x => ExcelImport.Normalize(x.Name) == "control1");
        var controlMap = FindHeader(control, AdjustmentRequired);
        ParseAdjustments(control, controlMap, preview);
        WarnBaseOverlap(workbook, preview);

        preview.CantidadSnapshots = preview.Snapshots.Count;
        preview.CantidadAjustes = preview.Ajustes.Count;
        preview.PeriodoDesde = preview.Snapshots.Select(x => (DateTime?)x.Fecha)
            .Concat(preview.Ajustes.Select(x => (DateTime?)x.Fecha)).Min();
        preview.PeriodoHasta = preview.Snapshots.Select(x => (DateTime?)x.Fecha)
            .Concat(preview.Ajustes.Select(x => (DateTime?)x.Fecha)).Max();
        preview.TotalCalculado = preview.Snapshots.Sum(x => x.VentaNeta);
        return new VentasExcelPreviewDto { HashSHA256 = hash, Formato = preview.Formato, Consolidado = preview };
    }

    private static void ParseHistory(IXLWorksheet ws, (int Row, Dictionary<string, int> Map) header, VentaConsolidadaPreviewDto preview)
    {
        var (headerRow, map) = header;
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? headerRow;
        for (var row = headerRow + 1; row <= lastRow; row++)
        {
            var local = Get(ws, row, map, "local");
            var date = Date(ws, row, map, "fechaturno");
            if (string.IsNullOrWhiteSpace(local) || !date.HasValue) continue;

            var snapshot = new VentaSnapshotDiarioDto
            {
                Fecha = date.Value.Date,
                LocalOrigen = local,
                LocalNombre = local,
                VentaBruta = Number(ws, row, map, "ventabruta"),
                NotaCredito = NumberN(ws, row, map, "notacredito"),
                VentaNeta = Number(ws, row, map, "ventaneta"),
                VentaFueraSalonDia = NumberN(ws, row, map, "ventafuerasalondia"),
                VentaFueraSalonNoche = NumberN(ws, row, map, "ventafuerasalonnoche"),
                VentaFueraSalonTotal = NumberN(ws, row, map, "ventafuerasalon"),
                VentaSalonDia = NumberN(ws, row, map, "ventasalondia"),
                VentaSalonNoche = NumberN(ws, row, map, "ventasalonnoche"),
                VentaSalonTotal = NumberN(ws, row, map, "ventasalon"),
                PedidosRetiro = IntN(ws, row, map, "retirototal"),
                PedidosDomicilio = IntN(ws, row, map, "domiciliototal"),
                PedidosYa = IntN(ws, row, map, "peyatotal"),
                PedidosTotal = IntN(ws, row, map, "pedidostotal"),
                Cubiertos = IntN(ws, row, map, "cubiertostotal"),
                SushiGift = NumberN(ws, row, map, "sushigifttotal"),
                ValorizacionSushiGift = NumberN(ws, row, map, "gift"),
                CierreZBruto = NumberN(ws, row, map, "zbruto"),
                CierreZNotas = NumberN(ws, row, map, "znotacredito"),
                CierreZNeto = NumberN(ws, row, map, "zneto"),
                PorcentajeZ = NumberN(ws, row, map, "porcentajez"),
                Anio = IntN(ws, row, map, "ano"),
                Mes = IntN(ws, row, map, "mesnro"),
                DiaSemana = Get(ws, row, map, "diasemana"),
                HojaOrigen = ws.Name,
                NumeroFilaOrigen = row
            };
            foreach (var pair in map)
                snapshot.MetricasOrigen[pair.Key] = ExcelImport.DecimalNullable(ws.Cell(row, pair.Value));
            preview.Snapshots.Add(snapshot);

            Equation(preview, row, "VENTA_NETA", "la venta neta", "la venta bruta menos las notas de crédito",
                snapshot.VentaBruta + (snapshot.NotaCredito ?? 0), snapshot.VentaNeta);
            Equation(preview, row, "FUERA_SALON", "la venta fuera del salón", "la suma de día + noche",
                (snapshot.VentaFueraSalonDia ?? 0) + (snapshot.VentaFueraSalonNoche ?? 0), snapshot.VentaFueraSalonTotal);
            Equation(preview, row, "VENTA_SALON", "la venta en el salón", "la suma de día + noche",
                (snapshot.VentaSalonDia ?? 0) + (snapshot.VentaSalonNoche ?? 0), snapshot.VentaSalonTotal);
            Equation(preview, row, "PEDIDOS", "el total de pedidos", "retiro + domicilio + PedidosYa",
                (snapshot.PedidosRetiro ?? 0) + (snapshot.PedidosDomicilio ?? 0) + (snapshot.PedidosYa ?? 0), snapshot.PedidosTotal, esCantidad: true);
            Equation(preview, row, "CIERRE_Z", "el cierre Z neto", "el cierre Z bruto menos las notas de crédito",
                (snapshot.CierreZBruto ?? 0) + (snapshot.CierreZNotas ?? 0), snapshot.CierreZNeto);
        }
    }

    private static void ParseAdjustments(IXLWorksheet ws, (int Row, Dictionary<string, int> Map) header, VentaConsolidadaPreviewDto preview)
    {
        var (headerRow, map) = header;
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? headerRow;
        for (var row = headerRow + 1; row <= lastRow; row++)
        {
            var local = Get(ws, row, map, "local");
            var date = Date(ws, row, map, "fechaturno");
            var id = Get(ws, row, map, "idvent");
            if (string.IsNullOrWhiteSpace(local) || !date.HasValue || string.IsNullOrWhiteSpace(id)) continue;
            var original = NumberN(ws, row, map, "valororiginal");
            var charged = NumberN(ws, row, map, "importecobrado");
            var difference = NumberN(ws, row, map, "diferencia");
            var adjustment = new VentaAjusteDto
            {
                LocalOrigen = local,
                Fecha = date.Value.Date,
                IdVentaOrigen = id,
                NumeroFilaOrigen = row,
                ValorOriginal = original,
                ValorCobrado = charged,
                Diferencia = difference,
                Categoria = Get(ws, row, map, "categoriaajuste"),
                Porcentaje = NumberN(ws, row, map, "porcentajeventaajuste"),
                Estado = Get(ws, row, map, "estadocontrol"),
                TurnoTipo = Get(ws, row, map, "turnotipo"),
                Mesa = Get(ws, row, map, "mesa"),
                RazonSocial = Get(ws, row, map, "razonsocial"),
                Concepto = Get(ws, row, map, "concepto"),
                Canal = Get(ws, row, map, "canal"),
                Cubiertos = IntN(ws, row, map, "cubiertos"),
                EsSushiGift = ExcelImport.BoolNullable(Get(ws, row, map, "essushigift")),
                MotivoAjuste = Get(ws, row, map, "motivoajuste"),
                PrioridadAjuste = IntN(ws, row, map, "prioridadajuste"),
                ObservacionAjuste = Get(ws, row, map, "observacionajuste"),
                ArchivoOrigen = Get(ws, row, map, "archivoorigen")
            };
            foreach (var pair in map)
                adjustment.CamposOrigen[pair.Key] = ExcelImport.NullText(ws.Cell(row, pair.Value));
            preview.Ajustes.Add(adjustment);
            if (original.HasValue && charged.HasValue && difference.HasValue &&
                Math.Abs((original.Value - charged.Value) - difference.Value) > 0.01m)
                preview.Incidencias.Add(ExcelImport.Issue("AJUSTE_DIFERENCIA", "Warning",
                    $"Hoja CONTROL $1, fila {row}: el precio original ({ExcelImport.Money(original.Value)}) menos lo cobrado ({ExcelImport.Money(charged.Value)}) da {ExcelImport.Money(original.Value - charged.Value)}, pero la diferencia anotada es {ExcelImport.Money(difference.Value)}. Revisá esa fila."));
        }
    }

    private static void WarnBaseOverlap(XLWorkbook workbook, VentaConsolidadaPreviewDto preview)
    {
        var baseSheet = workbook.Worksheets.FirstOrDefault(x => ExcelImport.Normalize(x.Name) == "base");
        if (baseSheet is null) return;
        var header = FindHeader(baseSheet, HistoricRequired);
        var keys = preview.Snapshots.Select(x => $"{ExcelImport.Normalize(x.LocalOrigen)}|{x.Fecha:yyyyMMdd}").ToHashSet();
        var overlap = 0;
        var lastRow = baseSheet.LastRowUsed()?.RowNumber() ?? header.Row;
        for (var row = header.Row + 1; row <= lastRow; row++)
        {
            var local = Get(baseSheet, row, header.Map, "local");
            var date = Date(baseSheet, row, header.Map, "fechaturno");
            if (date.HasValue && keys.Contains($"{ExcelImport.Normalize(local)}|{date:yyyyMMdd}")) overlap++;
        }
        if (overlap > 0)
            preview.Incidencias.Add(ExcelImport.Issue("BASE_SOLAPADA", "Info",
                $"La hoja BASE repite {overlap} {(overlap == 1 ? "día que ya está" : "días que ya están")} en HISTORICO. No se sumaron dos veces; no hace falta hacer nada."));
    }

    private static (int Row, Dictionary<string, int> Map) FindHeader(IXLWorksheet ws, string[] required)
    {
        var max = Math.Min(20, ws.LastRowUsed()?.RowNumber() ?? 0);
        for (var row = 1; row <= max; row++)
        {
            var map = ExcelImport.Columns(ws, row);
            if (required.All(map.ContainsKey)) return (row, map);
        }
        throw new InvalidDataException($"A la hoja {ws.Name} le faltan columnas necesarias ({string.Join(", ", required)}).");
    }

    private static string? Get(IXLWorksheet ws, int row, Dictionary<string, int> map, string key) =>
        map.TryGetValue(key, out var col) ? ExcelImport.NullText(ws.Cell(row, col)) : null;
    private static DateTime? Date(IXLWorksheet ws, int row, Dictionary<string, int> map, string key) =>
        map.TryGetValue(key, out var col) ? ExcelImport.CellDate(ws.Cell(row, col)) : null;
    private static decimal Number(IXLWorksheet ws, int row, Dictionary<string, int> map, string key) => NumberN(ws, row, map, key) ?? 0;
    private static decimal? NumberN(IXLWorksheet ws, int row, Dictionary<string, int> map, string key) =>
        map.TryGetValue(key, out var col) ? ExcelImport.DecimalNullable(ws.Cell(row, col)) : null;
    private static int? IntN(IXLWorksheet ws, int row, Dictionary<string, int> map, string key)
    {
        var value = NumberN(ws, row, map, key);
        return value.HasValue ? (int)Math.Round(value.Value) : null;
    }

    private static void Equation(VentaConsolidadaPreviewDto preview, int row, string code, string campo, string cuenta,
        decimal calculated, decimal? declared, bool esCantidad = false)
    {
        if (!declared.HasValue || Math.Abs(calculated - declared.Value) <= 0.01m) return;
        string F(decimal v) => esCantidad ? v.ToString("N0", ExcelImport.Ar) : ExcelImport.Money(v);
        preview.Incidencias.Add(ExcelImport.Issue(code, "Warning",
            $"Hoja HISTORICO, fila {row}: {campo} dice {F(declared.Value)}, pero {cuenta} da {F(calculated)} (diferencia de {F(Math.Abs(declared.Value - calculated))}). Revisá esa fila."));
    }
}

internal static class ExcelImport
{
    public static readonly CultureInfo Ar = CultureInfo.GetCultureInfo("es-AR");

    public static string Money(decimal value) => value.ToString("C2", Ar);

    public static Dictionary<string, int> Columns(IXLWorksheet ws, int row)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var last = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
        for (var col = 1; col <= last; col++)
        {
            var key = Normalize(Text(ws.Cell(row, col)));
            if (!string.IsNullOrEmpty(key) && !result.ContainsKey(key)) result[key] = col;
        }
        return result;
    }

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var clean = string.Concat(decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
        clean = Regex.Replace(clean, @"[^a-z0-9]", "");
        return clean switch
        {
            "fecha" or "fechanegocio" => "fecha",
            "formapago" or "mediopago" => "formadepago",
            "diferencia1" or "diferencia" => "diferencia",
            "gift" or "giftpesos" => "gift",
            _ => clean
        };
    }

    public static string Text(IXLCell cell)
    {
        try { return cell.IsEmpty() ? "" : cell.GetFormattedString().Trim(); }
        catch { return Convert.ToString(cell.Value, CultureInfo.InvariantCulture)?.Trim() ?? ""; }
    }

    public static string? NullText(IXLCell cell)
    {
        var value = Text(cell);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    public static DateTime? CellDate(IXLCell cell)
    {
        try
        {
            if (cell.TryGetValue(out DateTime date)) return date;
            if (cell.TryGetValue(out double oa) && oa > 0) return DateTime.FromOADate(oa);
            var text = Text(cell);
            if (DateTime.TryParse(text, new CultureInfo("es-AR"), DateTimeStyles.AllowWhiteSpaces, out date)) return date;
            if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out date)) return date;
        }
        catch { }
        return null;
    }

    public static decimal Decimal(IXLCell cell, out bool ok)
    {
        var value = DecimalNullable(cell);
        ok = value.HasValue;
        return value ?? 0;
    }

    public static decimal? DecimalNullable(IXLCell cell)
    {
        try
        {
            if (cell.IsEmpty()) return null;
            if (cell.TryGetValue(out decimal value)) return value;
            if (cell.TryGetValue(out double number)) return Convert.ToDecimal(number);
            var text = Text(cell).Replace("$", "").Replace(" ", "").Trim();
            if (text is "" or "-") return 0;
            var negative = text.StartsWith("(") && text.EndsWith(")");
            text = text.Trim('(', ')');
            if (text.Contains(',') && text.Contains('.'))
                text = text.LastIndexOf(',') > text.LastIndexOf('.')
                    ? text.Replace(".", "").Replace(',', '.')
                    : text.Replace(",", "");
            else if (text.Contains(','))
                text = text.Replace(',', '.');
            if (decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value))
                return negative ? -value : value;
        }
        catch { }
        return null;
    }

    public static bool IsTrue(string? value) =>
        value is not null && Normalize(value) is "true" or "verdadero" or "si" or "1";
    public static bool? BoolNullable(string? value) => string.IsNullOrWhiteSpace(value) ? null : IsTrue(value);

    public static VentaIncidenciaDto Issue(string code, string severity, string description) => new()
    {
        Codigo = code,
        Tipo = "ValidacionImportacion",
        Severidad = severity,
        Estado = "Abierta",
        Descripcion = description
    };
}
