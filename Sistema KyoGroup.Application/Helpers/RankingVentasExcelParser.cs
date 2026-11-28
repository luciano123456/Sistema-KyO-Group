using ClosedXML.Excel;
using SistemaKyoGroup.Models.RankingVentas;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace SistemaKyoGroup.Application.Helpers;

/// <summary>
/// Lee el Excel que Maxi Rest exporta del análisis Ranking de ventas.
/// No es una planilla armada para este sistema: el informe se llama RankingVentas en el archivo.
/// Metadata fila 1-2: Informe/Empresa/Usuario/Fecha (D2 = fecha sugerida de venta).
/// Datos desde fila con headers Cantidad/DescripcionP/Total.
/// </summary>
public static class RankingVentasExcelParser
{
    private const int MaxLineas = 10_000;

    public static RankingVentaPreviewArchivoDto Parse(Stream stream, string fileName)
    {
        var preview = new RankingVentaPreviewArchivoDto
        {
            FileKey = Guid.NewGuid().ToString("N"),
            NombreArchivo = fileName,
            Formato = "RankingVentas"
        };

        try
        {
            using var content = new MemoryStream();
            stream.CopyTo(content);
            var bytes = content.ToArray();
            preview.HashSHA256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            content.Position = 0;
            using var wb = new XLWorkbook(content);
            var ws = wb.Worksheets.First();
            var lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
            if (lastRow < 4)
            {
                preview.Error = "El archivo no tiene filas de datos.";
                return preview;
            }

            preview.Informe = CellText(ws.Cell(2, 1));
            preview.Empresa = CellText(ws.Cell(2, 2));
            preview.UsuarioExport = CellText(ws.Cell(2, 3));
            preview.FechaExportacion = CellDate(ws.Cell(2, 4));
            preview.FechaSugerida = preview.FechaExportacion?.Date;

            if (!string.Equals(preview.Informe?.Trim(), "RankingVentas", StringComparison.OrdinalIgnoreCase))
            {
                preview.Error = "El archivo no corresponde al informe RankingVentas.";
                return preview;
            }

            var headerRow = FindHeaderRow(ws, lastRow);
            if (headerRow == 0)
            {
                preview.Error = "No se encontraron columnas Cantidad / DescripcionP / Total.";
                return preview;
            }

            var cols = MapColumns(ws, headerRow);
            if (!cols.ContainsKey("cantidad") || !cols.ContainsKey("descripcion") || !cols.ContainsKey("total"))
            {
                preview.Error = "Faltan columnas obligatorias (Cantidad, DescripcionP, Total).";
                return preview;
            }

            for (var r = headerRow + 1; r <= lastRow; r++)
            {
                if (preview.Lineas.Count >= MaxLineas)
                {
                    preview.Error = $"El archivo supera el límite de {MaxLineas} líneas.";
                    preview.Lineas.Clear();
                    return preview;
                }
                var desc = CellText(ws.Cell(r, cols["descripcion"]));
                var codigo = cols.TryGetValue("producto", out var cProd) ? CellSku(ws.Cell(r, cProd)) : "";
                var cantidadCell = ws.Cell(r, cols["cantidad"]);
                var totalCell = ws.Cell(r, cols["total"]);
                var cantOk = TryCellDecimal(cantidadCell, out var cant);
                var totalOk = TryCellDecimal(totalCell, out var total);
                decimal precio = 0;
                var precioOk = !cols.TryGetValue("precio", out var cPre) || TryCellDecimal(ws.Cell(r, cPre), out precio);
                var costo = cols.TryGetValue("costo", out var cCos) && TryCellDecimal(ws.Cell(r, cCos), out var costoValor)
                    ? costoValor : (decimal?)null;
                var rubro = cols.TryGetValue("rubrop", out var cRub) ? CellText(ws.Cell(r, cRub)) : null;
                var rubroCod = cols.TryGetValue("rubro", out var cRubCod) ? CellInt(ws.Cell(r, cRubCod)) : null;

                var dimensionsEmpty = string.IsNullOrWhiteSpace(desc) && string.IsNullOrWhiteSpace(codigo)
                    && string.IsNullOrWhiteSpace(rubro) && rubroCod is null;
                if (dimensionsEmpty && IsOnlyTotalRow(ws, r, cols["total"]))
                {
                    preview.TotalDeclarado = totalOk ? total : null;
                    continue;
                }
                if (dimensionsEmpty && string.IsNullOrWhiteSpace(CellText(cantidadCell)) && string.IsNullOrWhiteSpace(CellText(totalCell)))
                    continue;

                var linea = new RankingVentaPreviewLineaDto
                {
                    TempId = preview.Lineas.Count + 1,
                    NumeroFilaOrigen = r,
                    Codigo = codigo,
                    Descripcion = desc?.Trim() ?? "",
                    Rubro = string.IsNullOrWhiteSpace(rubro) ? null : rubro.Trim(),
                    RubroCodigo = rubroCod,
                    Cantidad = cant,
                    PrecioUnitario = precio,
                    Subtotal = total,
                    CostoUnitarioExcel = costo,
                    Incluir = false
                };
                preview.Lineas.Add(linea);

                if (!cantOk) AddIssue(preview, r, "CANTIDAD_INVALIDA", "Error", "La cantidad está vacía o no es un número.");
                if (!precioOk) AddIssue(preview, r, "PRECIO_INVALIDO", "Error", "El precio no es un número.");
                if (!totalOk) AddIssue(preview, r, "TOTAL_INVALIDO", "Error", "El total está vacío o no es un número.");
                if (cant < 0 || precio < 0 || total < 0) AddIssue(preview, r, "VALOR_NEGATIVO", "Warning", "El producto tiene una cantidad o un importe negativo (puede ser una devolución).");
                if (precio == 0) AddIssue(preview, r, "PRECIO_CERO", "Warning", "El producto tiene precio $ 0 (puede ser una cortesía o invitación).");
                if (cant != decimal.Truncate(cant)) AddIssue(preview, r, "CANTIDAD_FRACCIONARIA", "Warning", "La cantidad tiene decimales (por ejemplo, medio producto).");
                if (cantOk && precioOk && totalOk && Math.Abs(total - cant * precio) > 0.01m)
                    AddIssue(preview, r, "TOTAL_LINEA_DIFIERE", "Warning",
                        $"Cantidad × precio da {Money(cant * precio)}, pero el total dice {Money(total)}. Revisá si es un descuento o redondeo.");
            }

            if (preview.Lineas.Count == 0)
                preview.Error = "No se encontraron líneas de venta en el archivo.";
            preview.CantidadLineas = preview.Lineas.Count;
            preview.TotalCalculado = preview.Lineas.Sum(x => x.Subtotal);
            preview.TotalVenta = preview.TotalCalculado;
            if (preview.TotalDeclarado.HasValue && Math.Abs(preview.TotalDeclarado.Value - preview.TotalCalculado) > 0.01m)
                AddIssue(preview, null, "TOTAL_ARCHIVO_DIFIERE", "Error",
                    $"El total que figura en el Excel es {Money(preview.TotalDeclarado.Value)}, pero la suma de los productos da {Money(preview.TotalCalculado)}.");
        }
        catch (Exception)
        {
            preview.Error = "No se pudo leer el archivo Excel.";
        }

        return preview;
    }

    /// <summary>Producto de Maxi Rest = SKU del sistema (Receta.Sku).</summary>
    private static string CellSku(IXLCell cell)
    {
        try
        {
            // Los SKU textuales pueden tener ceros significativos a la izquierda.
            if (cell.DataType == XLDataType.Text)
                return CellText(cell);
            if (cell.TryGetValue(out double d))
            {
                if (Math.Abs(d - Math.Truncate(d)) < 0.0000001)
                    return ((long)Math.Truncate(d)).ToString(CultureInfo.InvariantCulture);
                return d.ToString("0.########", CultureInfo.InvariantCulture);
            }
            if (cell.TryGetValue(out decimal m))
            {
                if (m == decimal.Truncate(m))
                    return decimal.Truncate(m).ToString(CultureInfo.InvariantCulture);
                return m.ToString("0.########", CultureInfo.InvariantCulture);
            }
        }
        catch { /* fall through */ }

        var t = CellText(cell);
        if (string.IsNullOrWhiteSpace(t)) return "";
        t = t.Trim();
        if (t.EndsWith(".0", StringComparison.Ordinal)) t = t[..^2];
        return t;
    }

    private static int FindHeaderRow(IXLWorksheet ws, int lastRow)
    {
        var max = Math.Min(lastRow, 20);
        for (var r = 1; r <= max; r++)
        {
            var texts = new List<string>();
            for (var c = 1; c <= 12; c++)
                texts.Add(NormalizeHeader(CellText(ws.Cell(r, c))));
            if (texts.Contains("cantidad") && texts.Contains("descripcion") && texts.Contains("total"))
                return r;
        }
        return 0;
    }

    private static Dictionary<string, int> MapColumns(IXLWorksheet ws, int headerRow)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var c = 1; c <= 15; c++)
        {
            var h = NormalizeHeader(CellText(ws.Cell(headerRow, c)));
            if (string.IsNullOrEmpty(h)) continue;
            if (!map.ContainsKey(h)) map[h] = c;
        }
        return map;
    }

    private static string NormalizeHeader(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        s = RemoveDiacritics(s.Trim().ToLowerInvariant());
        s = Regex.Replace(s, @"[^a-z0-9]", "");
        return s switch
        {
            "descripcionp" or "descripcionproducto" or "detalle" or "nombreproducto" => "descripcion",
            "producto" or "codproducto" or "codigoproducto" or "sku" => "producto",
            "preciop" or "preciounitario" or "precio" => "precio",
            "cant" or "unidades" => "cantidad",
            "importe" or "subtotal" => "total",
            _ => s
        };
    }

    private static string RemoveDiacritics(string value)
    {
        var normalized = value.Normalize(System.Text.NormalizationForm.FormD);
        return string.Concat(normalized.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
    }

    private static bool IsOnlyTotalRow(IXLWorksheet ws, int row, int totalColumn)
    {
        var lastColumn = ws.LastColumnUsed()?.ColumnNumber() ?? totalColumn;
        for (var c = 1; c <= lastColumn; c++)
            if (c != totalColumn && !string.IsNullOrWhiteSpace(CellText(ws.Cell(row, c))))
                return false;
        return !string.IsNullOrWhiteSpace(CellText(ws.Cell(row, totalColumn)));
    }

    private static string Money(decimal value) => value.ToString("C2", CultureInfo.GetCultureInfo("es-AR"));

    private static void AddIssue(RankingVentaPreviewArchivoDto preview, int? row, string code, string severity, string description)
    {
        preview.Incidencias.Add(new RankingVentaIncidenciaDto
        {
            NumeroFilaOrigen = row,
            Codigo = code,
            Severidad = severity,
            Descripcion = description
        });
        if (severity == "Warning") preview.Warnings.Add(row.HasValue ? $"Fila {row}: {description}" : description);
    }

    private static string CellText(IXLCell cell)
    {
        try
        {
            if (cell.IsEmpty()) return "";
            return cell.GetFormattedString()?.Trim() ?? cell.GetString()?.Trim() ?? "";
        }
        catch
        {
            try { return Convert.ToString(cell.Value, CultureInfo.InvariantCulture)?.Trim() ?? ""; }
            catch { return ""; }
        }
    }

    private static DateTime? CellDate(IXLCell cell)
    {
        try
        {
            if (cell.TryGetValue(out DateTime dt)) return dt;
            if (cell.TryGetValue(out double oa)) return DateTime.FromOADate(oa);
            var t = CellText(cell);
            if (DateTime.TryParse(t, new CultureInfo("es-AR"), DateTimeStyles.None, out var parsed))
                return parsed;
            if (DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
                return parsed;
        }
        catch { /* ignore */ }
        return null;
    }

    private static decimal CellDecimal(IXLCell cell)
    {
        return TryCellDecimal(cell, out var value) ? value : 0;
    }

    private static bool TryCellDecimal(IXLCell cell, out decimal value)
    {
        value = 0;
        try
        {
            if (cell.TryGetValue(out double d)) { value = Convert.ToDecimal(d); return true; }
            if (cell.TryGetValue(out decimal m)) { value = m; return true; }
            var t = CellText(cell);
            if (string.IsNullOrWhiteSpace(t)) return false;
            t = t.Replace("$", "").Replace(" ", "").Trim();
            // AR: 1.702.800,00 or 1,702,800.00
            if (t.Contains(',') && t.Contains('.'))
            {
                if (t.LastIndexOf(',') > t.LastIndexOf('.'))
                    t = t.Replace(".", "").Replace(',', '.');
                else
                    t = t.Replace(",", "");
            }
            else if (t.Contains(',') && !t.Contains('.'))
                t = t.Replace(',', '.');

            if (decimal.TryParse(t, NumberStyles.Any, CultureInfo.InvariantCulture, out value))
                return true;
        }
        catch { /* ignore */ }
        value = 0;
        return false;
    }

    private static int? CellInt(IXLCell cell)
    {
        var d = CellDecimal(cell);
        if (d == 0 && string.IsNullOrWhiteSpace(CellText(cell))) return null;
        return (int)Math.Round(d);
    }
}
