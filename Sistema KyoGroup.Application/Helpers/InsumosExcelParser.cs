using ClosedXML.Excel;
using SistemaKyoGroup.Application.Models.ViewModels;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace SistemaKyoGroup.Application.Helpers;

/// <summary>
/// Lee el bloque de productos de la hoja PARAMETROS (columnas hasta IVA).
/// El bloque de proveedores (Proveedores, CUIT, percepciones) no es de insumos.
/// </summary>
public static class InsumosExcelParser
{
    private static readonly Dictionary<string, string> Alias = new(StringComparer.Ordinal)
    {
        ["productos"] = "Descripcion",
        ["producto"] = "Descripcion",
        ["descripcion"] = "Descripcion",
        ["idproducto"] = "Sku",
        ["sku"] = "Sku",
        ["codigo"] = "Sku",
        ["presentacion"] = "Presentacion",
        ["unidad"] = "Unidad",
        ["unidaddemedida"] = "Unidad",
        ["tipo"] = "Tipo",
        ["rubro"] = "Rubro",
        ["categoria"] = "Rubro",
        ["activo"] = "Activo",
        ["codrubro"] = "CodRubro",
        ["codigorubro"] = "CodRubro",
        ["codproducto"] = "CodProducto",
        ["codigoproducto"] = "CodProducto",
        ["orden"] = "Orden",
        ["stockdely"] = "StockDely",
        ["stockdelivery"] = "StockDely",
        ["stocksalon"] = "StockSalon",
        ["ivaporc"] = "Iva",
        ["iva"] = "Iva",
    };

    private static readonly Dictionary<string, int> MaxLargo = new(StringComparer.Ordinal)
    {
        ["Descripcion"] = 150,
        ["Sku"] = 100,
        ["Presentacion"] = 150,
        ["Unidad"] = 255,
        ["Tipo"] = 30,
        ["Rubro"] = 255,
        ["CodRubro"] = 20,
        ["CodProducto"] = 40,
    };

    private static readonly Dictionary<string, string> Etiqueta = new(StringComparer.Ordinal)
    {
        ["Descripcion"] = "Producto",
        ["Sku"] = "Código",
        ["Presentacion"] = "Presentación",
        ["Unidad"] = "Unidad",
        ["Tipo"] = "Tipo",
        ["Rubro"] = "Rubro",
        ["Activo"] = "Activo",
        ["CodRubro"] = "Cód. rubro",
        ["CodProducto"] = "Cód. producto",
        ["Orden"] = "Orden",
        ["StockDely"] = "Stock dely",
        ["StockSalon"] = "Stock salón",
        ["Iva"] = "IVA",
    };

    public static byte[] CrearMaqueta()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Insumos");
        var headers = new[]
        {
            "Productos", "ID_Producto", "Presentacion", "Unidad", "Tipo", "Rubro", "Activo",
            "Cod_Rubro", "Cod_Producto", "Orden", "StockDely", "StockSalon", "IVA_Porc"
        };
        for (var i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];

        ws.Range(1, 1, 1, headers.Length).Style.Font.Bold = true;
        ws.Range(1, 1, 1, headers.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#fff4e5");
        ws.Cell(1, 1).GetComment().AddText("Obligatorio. Si falta, la importación no se puede confirmar.");
        ws.Cell(1, 2).GetComment().AddText("Obligatorio. Es el código del insumo (SKU).");
        ws.SheetView.FreezeRows(1);
        ws.Columns(1, headers.Length).AdjustToContents();
        ws.Column(1).Width = Math.Max(ws.Column(1).Width, 36);

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public static InsumosExcelLectura Leer(Stream stream)
    {
        try
        {
            using var preparado = CopiarSinNombresDefinidos(stream);
            using var wb = new XLWorkbook(preparado);

            var parametros = wb.Worksheets.FirstOrDefault(w => NormClave(w.Name) == "parametros");
            if (parametros != null)
                return LeerHoja(parametros);

            var maqueta = wb.Worksheets.FirstOrDefault(w => NormClave(w.Name) == "insumos");
            if (maqueta != null)
                return LeerHoja(maqueta);

            InsumosExcelLectura? mejor = null;
            foreach (var ws in wb.Worksheets)
            {
                var intento = LeerHoja(ws);
                if (string.IsNullOrWhiteSpace(intento.Error) &&
                    (mejor == null || intento.Columnas.Count > mejor.Columnas.Count))
                    mejor = intento;
            }

            return mejor ?? new InsumosExcelLectura
            {
                Error = "No encontré la hoja PARAMETROS ni una hoja de insumos. Usá la lista de precios o la maqueta."
            };
        }
        catch (Exception ex)
        {
            return new InsumosExcelLectura
            {
                Error = "No se pudo leer el Excel. Guardalo como .xlsx e intentá de nuevo. " + ex.Message
            };
        }
    }

    private static InsumosExcelLectura LeerHoja(IXLWorksheet ws)
    {
        var lectura = new InsumosExcelLectura { Hoja = ws.Name };
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
        var lastCol = Math.Min(ws.LastColumnUsed()?.ColumnNumber() ?? 1, 20);
        if (lastRow < 2)
        {
            lectura.Error = $"La hoja \"{ws.Name}\" no tiene filas de datos.";
            return lectura;
        }

        var mapa = BuscarEncabezado(ws, lastCol, out var headerRow);
        if (headerRow == 0 || !mapa.ContainsKey("Descripcion"))
        {
            lectura.Error = $"No reconocí las columnas de insumos en \"{ws.Name}\".";
            return lectura;
        }

        lectura.Columnas = mapa.Keys.ToList();
        for (var r = headerRow + 1; r <= lastRow; r++)
        {
            var fila = LeerFila(ws, r, mapa);
            if (fila == null) continue;
            lectura.Filas.Add(fila);
        }

        if (lectura.Filas.Count == 0)
            lectura.Error = $"La hoja \"{ws.Name}\" no tiene insumos para importar.";

        return lectura;
    }

    private static Dictionary<string, int> BuscarEncabezado(IXLWorksheet ws, int lastCol, out int headerRow)
    {
        headerRow = 0;
        Dictionary<string, int> mejor = new(StringComparer.Ordinal);
        var hasta = Math.Min(ws.LastRowUsed()?.RowNumber() ?? 1, 15);
        for (var r = 1; r <= hasta; r++)
        {
            var mapa = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var c = 1; c <= lastCol; c++)
            {
                var clave = ClaveDeEncabezado(ws.Cell(r, c).GetString());
                if (clave == null || mapa.ContainsKey(clave)) continue;
                mapa[clave] = c;
            }

            if (mapa.ContainsKey("Descripcion") && mapa.Count > mejor.Count)
            {
                mejor = mapa;
                headerRow = r;
            }
        }

        return mejor;
    }

    private static string? ClaveDeEncabezado(string? texto)
    {
        var norm = NormClave(texto);
        if (norm.Length == 0 || !Alias.TryGetValue(norm, out var clave)) return null;
        return clave;
    }

    private static InsumoExcelFila? LeerFila(IXLWorksheet ws, int row, Dictionary<string, int> mapa)
    {
        var fila = new InsumoExcelFila { FilaExcel = row };
        var algo = false;

        foreach (var (clave, col) in mapa)
        {
            var cell = ws.Cell(row, col);
            if (clave is "Orden")
            {
                if (TryEntero(cell, "Orden", fila, out var n, out var texto))
                {
                    if (n.HasValue) { fila.Orden = n; fila.TieneOrden = true; algo = true; }
                    fila.OrdenTexto = texto;
                }
                continue;
            }

            if (clave is "Iva")
            {
                if (TryIva(cell, fila, out var n, out var texto))
                {
                    if (n.HasValue) { fila.IvaPorc = n; fila.TieneIva = true; algo = true; }
                    fila.IvaTexto = texto;
                }
                continue;
            }

            if (clave is "Activo" or "StockDely" or "StockSalon")
            {
                if (TryBool(cell, Etiqueta[clave], fila, out var valor, out var texto, out var presente))
                {
                    if (presente) algo = true;
                    AsignarBool(fila, clave, valor, texto, presente);
                }
                continue;
            }

            var max = MaxLargo.GetValueOrDefault(clave, 255);
            var leido = LeerTexto(cell, max, Etiqueta.GetValueOrDefault(clave, clave), fila.Errores);
            if (leido == null) continue;
            if (clave == "Sku" && EsCodigoVacio(leido)) continue;
            algo = true;
            AsignarTexto(fila, clave, leido);
        }

        if (!algo && fila.Errores.Count == 0) return null;

        if (string.IsNullOrWhiteSpace(fila.Descripcion))
            fila.Errores.Add("Falta el producto (obligatorio)");
        if (string.IsNullOrWhiteSpace(fila.Sku))
            fila.Errores.Add("Falta el código (obligatorio)");

        return fila;
    }

    private static void AsignarTexto(InsumoExcelFila fila, string clave, string valor)
    {
        switch (clave)
        {
            case "Descripcion": fila.Descripcion = valor; break;
            case "Sku": fila.Sku = valor; break;
            case "Presentacion": fila.Presentacion = valor; break;
            case "Unidad": fila.Unidad = valor; break;
            case "Tipo": fila.Tipo = valor; break;
            case "Rubro": fila.Rubro = valor; break;
            case "CodRubro": fila.CodRubro = valor; break;
            case "CodProducto": fila.CodProducto = valor; break;
        }
    }

    private static void AsignarBool(InsumoExcelFila fila, string clave, bool? valor, string? texto, bool presente)
    {
        switch (clave)
        {
            case "Activo":
                fila.Activo = valor; fila.TieneActivo = presente; fila.ActivoTexto = texto; break;
            case "StockDely":
                fila.StockDely = valor; fila.TieneStockDely = presente; fila.StockDelyTexto = texto; break;
            case "StockSalon":
                fila.StockSalon = valor; fila.TieneStockSalon = presente; fila.StockSalonTexto = texto; break;
        }
    }

    private static string? LeerTexto(IXLCell cell, int max, string etiqueta, List<string> errores)
    {
        if (cell.IsEmpty()) return null;
        string texto;
        try
        {
            if (cell.DataType == XLDataType.Number)
            {
                var n = cell.GetDouble();
                if (double.IsFinite(n) && Math.Abs(n - Math.Round(n)) < 1e-6 && Math.Abs(n) < 1e15)
                    texto = Math.Round(n).ToString("0", CultureInfo.InvariantCulture);
                else
                    texto = n.ToString("0.########", CultureInfo.InvariantCulture);
            }
            else if (cell.DataType == XLDataType.Boolean)
            {
                texto = cell.GetBoolean() ? "SI" : "NO";
            }
            else
            {
                texto = cell.GetString();
            }
        }
        catch
        {
            errores.Add($"No se pudo leer {etiqueta}");
            return null;
        }

        texto = (texto ?? "").Trim();
        if (texto.Length == 0) return null;
        if (texto.Length > max)
            errores.Add($"{etiqueta} supera los {max} caracteres");
        return texto;
    }

    private static bool TryEntero(IXLCell cell, string etiqueta, InsumoExcelFila fila, out int? valor, out string? texto)
    {
        valor = null;
        texto = null;
        if (cell.IsEmpty()) return true;
        decimal n;
        try
        {
            if (cell.DataType == XLDataType.Number)
                n = (decimal)cell.GetDouble();
            else
            {
                texto = cell.GetString().Trim();
                if (texto.Length == 0) return true;
                if (!TryDecimal(texto, out n))
                {
                    fila.Errores.Add($"{etiqueta} no es un número entero");
                    return true;
                }
            }
        }
        catch
        {
            fila.Errores.Add($"No se pudo leer {etiqueta}");
            return true;
        }

        if (n != decimal.Truncate(n) || n < int.MinValue || n > int.MaxValue)
        {
            texto ??= n.ToString(CultureInfo.InvariantCulture);
            fila.Errores.Add($"{etiqueta} no es un número entero");
            return true;
        }

        valor = (int)n;
        texto ??= valor.Value.ToString(CultureInfo.InvariantCulture);
        return true;
    }

    private static bool TryIva(IXLCell cell, InsumoExcelFila fila, out decimal? valor, out string? texto)
    {
        valor = null;
        texto = null;
        if (cell.IsEmpty()) return true;

        var fmt = cell.Style.NumberFormat.Format ?? "";
        var fmtId = cell.Style.NumberFormat.NumberFormatId;
        var esPorcentaje = fmt.Contains('%') || fmtId is 9 or 10;
        decimal n;
        try
        {
            if (cell.DataType == XLDataType.Number)
            {
                n = (decimal)cell.GetDouble();
                if (esPorcentaje) n *= 100m;
            }
            else
            {
                var crudo = cell.GetString().Trim();
                texto = crudo;
                if (crudo.Length == 0) return true;
                crudo = crudo.Replace("%", "").Trim();
                if (!TryDecimal(crudo, out n))
                {
                    fila.Errores.Add("IVA no es un número válido");
                    return true;
                }
            }
        }
        catch
        {
            fila.Errores.Add("No se pudo leer IVA");
            return true;
        }

        if (!esPorcentaje && n > 0m && n <= 1m)
            n *= 100m;
        n = decimal.Round(n, 4, MidpointRounding.AwayFromZero);
        texto ??= n.ToString("0.####", CultureInfo.InvariantCulture);
        if (n < 0m || n > 100m)
        {
            fila.Errores.Add("IVA tiene que estar entre 0 y 100");
            return true;
        }

        valor = n;
        return true;
    }

    private static bool TryBool(IXLCell cell, string etiqueta, InsumoExcelFila fila, out bool? valor, out string? texto, out bool presente)
    {
        valor = null;
        texto = null;
        presente = false;
        if (cell.IsEmpty()) return true;
        try
        {
            if (cell.DataType == XLDataType.Boolean)
            {
                valor = cell.GetBoolean();
                texto = valor.Value ? "SI" : "NO";
                presente = true;
                return true;
            }

            if (cell.DataType == XLDataType.Number)
            {
                var n = cell.GetDouble();
                texto = n.ToString(CultureInfo.InvariantCulture);
                if (Math.Abs(n) < 1e-9) { valor = false; presente = true; return true; }
                if (Math.Abs(n - 1d) < 1e-9) { valor = true; presente = true; return true; }
                fila.Errores.Add($"{etiqueta} tiene que ser SI o NO");
                presente = true;
                return true;
            }

            texto = cell.GetString().Trim();
        }
        catch
        {
            fila.Errores.Add($"No se pudo leer {etiqueta}");
            presente = true;
            return true;
        }

        if (string.IsNullOrWhiteSpace(texto)) return true;
        var norm = NormClave(texto);
        if (norm is "si" or "s" or "yes" or "true" or "1" or "verdadero")
        {
            valor = true; presente = true; return true;
        }
        if (norm is "no" or "n" or "false" or "0" or "falso")
        {
            valor = false; presente = true; return true;
        }

        fila.Errores.Add($"{etiqueta} tiene que ser SI o NO");
        presente = true;
        return true;
    }

    private static bool TryDecimal(string texto, out decimal n)
    {
        texto = (texto ?? "").Trim().Replace(" ", "");
        if (decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out n)) return true;
        return decimal.TryParse(texto, NumberStyles.Number, new CultureInfo("es-AR"), out n);
    }

    public static bool EsCodigoVacio(string? texto)
    {
        var t = (texto ?? "").Trim();
        return t.Length == 0 || t is "-" or "—" or "–" or "." or "s/c" or "s/n";
    }

    public static string NormCodigo(string? texto)
    {
        if (EsCodigoVacio(texto)) return "";
        return texto!.Trim().ToUpperInvariant();
    }

    public static string NormClave(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return "";
        var form = texto.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(form.Length);
        foreach (var ch in form)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
        }
        return sb.ToString();
    }

    public static string NormalizarNombre(string? texto) => ProveedoresExcelParser.NormalizarNombre(texto);

    private static MemoryStream CopiarSinNombresDefinidos(Stream input)
    {
        var ms = new MemoryStream();
        input.CopyTo(ms);
        ms.Position = 0;
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = zip.GetEntry("xl/workbook.xml");
            if (entry == null)
            {
                ms.Position = 0;
                return ms;
            }

            string xml;
            using (var reader = new StreamReader(entry.Open()))
                xml = reader.ReadToEnd();

            var limpio = Regex.Replace(xml, "<definedNames\\b[^>]*>.*?</definedNames>", "", RegexOptions.Singleline);
            if (!string.Equals(limpio, xml, StringComparison.Ordinal))
            {
                entry.Delete();
                var nuevo = zip.CreateEntry("xl/workbook.xml");
                using var writer = new StreamWriter(nuevo.Open());
                writer.Write(limpio);
            }
        }

        ms.Position = 0;
        return ms;
    }

    /// <summary>
    /// Rearma una fila del Excel con los textos que el usuario editó en la vista previa.
    /// Usa las mismas reglas que la lectura (obligatorios, enteros, IVA, SI/NO).
    /// </summary>
    public static InsumoExcelFila DesdeEdicion(VMInsumoImportFila vm)
    {
        var fila = new InsumoExcelFila { FilaExcel = vm.Fila };

        void Texto(string clave, string? valor, Action<string> set)
        {
            var t = (valor ?? "").Trim();
            if (t.Length == 0) return;
            if (clave == "Sku" && EsCodigoVacio(t)) return;
            var max = MaxLargo.GetValueOrDefault(clave, 255);
            if (t.Length > max)
                fila.Errores.Add($"{Etiqueta.GetValueOrDefault(clave, clave)} supera los {max} caracteres");
            set(t);
        }

        Texto("Descripcion", vm.Descripcion, v => fila.Descripcion = v);
        Texto("Sku", vm.Sku, v => fila.Sku = v);
        Texto("Presentacion", vm.Presentacion, v => fila.Presentacion = v);
        Texto("Unidad", vm.Unidad, v => fila.Unidad = v);
        Texto("Tipo", vm.Tipo, v => fila.Tipo = v);
        Texto("Rubro", vm.Rubro, v => fila.Rubro = v);
        Texto("CodRubro", vm.CodRubro, v => fila.CodRubro = v);
        Texto("CodProducto", vm.CodProducto, v => fila.CodProducto = v);
        AplicarEntero(fila, vm.Orden);
        AplicarBool(fila, "Activo", vm.Activo);
        AplicarBool(fila, "StockDely", vm.StockDely);
        AplicarBool(fila, "StockSalon", vm.StockSalon);
        AplicarIva(fila, vm.IvaPorc);

        if (string.IsNullOrWhiteSpace(fila.Descripcion))
            fila.Errores.Add("Falta el producto (obligatorio)");
        if (string.IsNullOrWhiteSpace(fila.Sku))
            fila.Errores.Add("Falta el código (obligatorio)");

        return fila;
    }

    private static void AplicarEntero(InsumoExcelFila fila, string? crudo)
    {
        var texto = (crudo ?? "").Trim();
        if (texto.Length == 0) return;
        if (!TryDecimal(texto, out var n) || n != decimal.Truncate(n) || n < int.MinValue || n > int.MaxValue)
        {
            fila.OrdenTexto = texto;
            fila.Errores.Add("Orden no es un número entero");
            return;
        }

        fila.TieneOrden = true;
        fila.Orden = (int)n;
        fila.OrdenTexto = fila.Orden.Value.ToString(CultureInfo.InvariantCulture);
    }

    private static void AplicarBool(InsumoExcelFila fila, string clave, string? crudo)
    {
        var texto = (crudo ?? "").Trim();
        if (texto.Length == 0) return;
        var etiqueta = Etiqueta.GetValueOrDefault(clave, clave);
        var norm = NormClave(texto);
        bool? valor = null;
        if (norm is "si" or "s" or "yes" or "true" or "1" or "verdadero") valor = true;
        else if (norm is "no" or "n" or "false" or "0" or "falso") valor = false;
        else fila.Errores.Add($"{etiqueta} tiene que ser SI o NO");
        var mostrado = valor == true ? "SI" : valor == false ? "NO" : texto;
        AsignarBool(fila, clave, valor, mostrado, true);
    }

    private static void AplicarIva(InsumoExcelFila fila, string? crudo)
    {
        var texto = (crudo ?? "").Trim();
        if (texto.Length == 0) return;
        var limpio = texto.Replace("%", "").Trim();
        if (!TryDecimal(limpio, out var n))
        {
            fila.IvaTexto = texto;
            fila.Errores.Add("IVA no es un número válido");
            return;
        }

        if (!texto.Contains('%') && n > 0m && n <= 1m)
            n *= 100m;
        n = decimal.Round(n, 4, MidpointRounding.AwayFromZero);
        if (n < 0m || n > 100m)
        {
            fila.IvaTexto = texto;
            fila.Errores.Add("IVA tiene que estar entre 0 y 100");
            return;
        }

        fila.TieneIva = true;
        fila.IvaPorc = n;
        fila.IvaTexto = n.ToString("0.####", CultureInfo.InvariantCulture);
    }
}

public sealed class InsumosExcelLectura
{
    public string? Error { get; set; }
    public string Hoja { get; set; } = "";
    public List<string> Columnas { get; set; } = new();
    public List<InsumoExcelFila> Filas { get; set; } = new();
}

public sealed class InsumoExcelFila
{
    public int FilaExcel { get; set; }
    public string? Descripcion { get; set; }
    public string? Sku { get; set; }
    public string? Presentacion { get; set; }
    public string? Unidad { get; set; }
    public string? Tipo { get; set; }
    public string? Rubro { get; set; }
    public string? CodRubro { get; set; }
    public string? CodProducto { get; set; }
    public int? Orden { get; set; }
    public bool TieneOrden { get; set; }
    public string? OrdenTexto { get; set; }
    public bool? Activo { get; set; }
    public bool TieneActivo { get; set; }
    public string? ActivoTexto { get; set; }
    public bool? StockDely { get; set; }
    public bool TieneStockDely { get; set; }
    public string? StockDelyTexto { get; set; }
    public bool? StockSalon { get; set; }
    public bool TieneStockSalon { get; set; }
    public string? StockSalonTexto { get; set; }
    public decimal? IvaPorc { get; set; }
    public bool TieneIva { get; set; }
    public string? IvaTexto { get; set; }
    public List<string> Errores { get; } = new();
}
