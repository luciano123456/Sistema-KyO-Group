using ClosedXML.Excel;
using SistemaKyoGroup.Application.Models.ViewModels;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace SistemaKyoGroup.Application.Helpers;

/// <summary>
/// Lee la base unificada (columnas A–G de "Proveedores Unificados")
/// y el bloque de proveedores de la hoja PARAMETROS de la lista de precios.
/// También acepta la maqueta, que trae los dos grupos de columnas.
/// </summary>
public static class ProveedoresExcelParser
{
    public const string ModoBase = "base";
    public const string ModoParametros = "parametros";

    private static readonly Dictionary<string, string> Alias = new(StringComparer.Ordinal)
    {
        ["proveedorfinal"] = "Nombre",
        ["razonsocial"] = "Nombre",
        ["nombre"] = "Nombre",
        ["proveedor"] = "Nombre",
        ["proveedores"] = "NombreComercial",
        ["rubro"] = "Rubro",
        ["subrubro"] = "Subrubro",
        ["fantasia"] = "Fantasia",
        ["cuit"] = "Cuit",
        ["formadepago"] = "FormaPago",
        ["formapago"] = "FormaPago",
        ["plazodias"] = "PlazoDias",
        ["plazo"] = "PlazoDias",
        ["condiciondepago"] = "CondicionPago",
        ["condicionpago"] = "CondicionPago",
        ["ubicacion"] = "Ubicacion",
        ["direccion"] = "Ubicacion",
        ["telefono"] = "Telefono",
        ["tel"] = "Telefono",
        ["apodo"] = "Apodo",
        ["cbu"] = "Cbu",
        ["percepcioniibbporc"] = "PercepcionIibb",
        ["percepcioniibb"] = "PercepcionIibb",
        ["perciibb"] = "PercepcionIibb",
        ["percepcionivaporc"] = "PercepcionIva",
        ["percepcioniva"] = "PercepcionIva",
        ["perciva"] = "PercepcionIva",
        ["otrosimpuestosporc"] = "OtrosImpuestos",
        ["otrosimpuestos"] = "OtrosImpuestos",
        ["retencioniibbporc"] = "RetencionIibb",
        ["retencioniibb"] = "RetencionIibb",
        ["retiibb"] = "RetencionIibb",
        ["retenciongananciasporc"] = "RetencionGanancias",
        ["retencionganancias"] = "RetencionGanancias",
        ["retganancias"] = "RetencionGanancias",
        ["retencionivaporc"] = "RetencionIva",
        ["retencioniva"] = "RetencionIva",
        ["retiva"] = "RetencionIva",
    };

    private static readonly HashSet<string> ClavesImpuesto = new(StringComparer.Ordinal)
    {
        "PercepcionIibb", "PercepcionIva", "OtrosImpuestos",
        "RetencionIibb", "RetencionGanancias", "RetencionIva"
    };

    private static readonly Dictionary<string, int> MaxLargo = new(StringComparer.Ordinal)
    {
        ["Nombre"] = 255,
        ["Fantasia"] = 255,
        ["Apodo"] = 255,
        ["Ubicacion"] = 500,
        ["Telefono"] = 50,
        ["Cbu"] = 100,
        ["Cuit"] = 50,
        ["Rubro"] = 80,
        ["Subrubro"] = 80,
        ["FormaPago"] = 80,
        ["CondicionPago"] = 80,
    };

    private static readonly Dictionary<string, string> Etiqueta = new(StringComparer.Ordinal)
    {
        ["Nombre"] = "Proveedor",
        ["NombreComercial"] = "Proveedor",
        ["Fantasia"] = "Fantasía",
        ["Rubro"] = "Rubro",
        ["Subrubro"] = "Subrubro",
        ["Cuit"] = "CUIT",
        ["FormaPago"] = "Forma de pago",
        ["PlazoDias"] = "Plazo días",
        ["CondicionPago"] = "Condición de pago",
        ["Ubicacion"] = "Ubicación",
        ["Telefono"] = "Teléfono",
        ["Apodo"] = "Apodo",
        ["Cbu"] = "CBU",
        ["PercepcionIibb"] = "Percepción IIBB",
        ["PercepcionIva"] = "Percepción IVA",
        ["OtrosImpuestos"] = "Otros impuestos",
        ["RetencionIibb"] = "Retención IIBB",
        ["RetencionGanancias"] = "Retención ganancias",
        ["RetencionIva"] = "Retención IVA",
    };

    public static byte[] CrearMaqueta()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Proveedores");

        ws.Cell(1, 1).Value = "Base unificada — Proveedor es obligatorio";
        ws.Range(1, 1, 1, 12).Merge();
        ws.Cell(1, 13).Value = "Percepciones y retenciones (si la celda está vacía no se pisa el valor actual)";
        ws.Range(1, 13, 1, 18).Merge();

        var headers = new[]
        {
            "Proveedor", "Fantasia", "Rubro", "Subrubro", "CUIT", "Forma de pago", "Plazo dias", "Condicion de pago",
            "Ubicacion", "Telefono", "Apodo", "CBU",
            "Percepcion IIBB %", "Percepcion IVA %", "Otros impuestos %",
            "Retencion IIBB %", "Retencion ganancias %", "Retencion IVA %"
        };

        for (var i = 0; i < headers.Length; i++)
            ws.Cell(2, i + 1).Value = headers[i];

        ws.Range(1, 1, 1, 12).Style.Fill.BackgroundColor = XLColor.FromHtml("#f4c7d4");
        ws.Range(1, 13, 1, 18).Style.Fill.BackgroundColor = XLColor.FromHtml("#d9ead3");
        ws.Range(1, 1, 1, 18).Style.Font.Bold = true;
        ws.Range(2, 1, 2, 18).Style.Font.Bold = true;
        ws.Range(2, 1, 2, 18).Style.Fill.BackgroundColor = XLColor.FromHtml("#fff4e5");
        ws.Cell(2, 1).GetComment().AddText("Obligatorio. Si falta, la importación no se puede confirmar.");
        ws.Cell(2, 8).GetComment().AddText("Texto libre. Si la celda está vacía no se borra la condición ya cargada.");
        ws.SheetView.FreezeRows(2);
        ws.Columns(1, 18).AdjustToContents();
        ws.Column(1).Width = Math.Max(ws.Column(1).Width, 36);
        ws.Row(1).Height = 22;

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public static ProveedoresExcelLectura Leer(Stream stream)
    {
        try
        {
            using var preparado = CopiarSinNombresDefinidos(stream);
            using var wb = new XLWorkbook(preparado);

            var unificada = wb.Worksheets.FirstOrDefault(w => NormClave(w.Name) == "proveedoresunificados");
            if (unificada != null)
                return LeerHoja(unificada, ModoBase, soloColumnasAg: true);

            var parametros = wb.Worksheets.FirstOrDefault(w => NormClave(w.Name) == "parametros");
            if (parametros != null)
                return LeerHoja(parametros, ModoParametros, soloColumnasAg: false);

            ProveedoresExcelLectura? mejor = null;
            ProveedoresExcelLectura? reconocida = null;
            foreach (var ws in wb.Worksheets)
            {
                var intento = LeerHoja(ws, modoForzado: null, soloColumnasAg: false);
                if (string.IsNullOrWhiteSpace(intento.Error))
                {
                    if (mejor == null || intento.Columnas.Count > mejor.Columnas.Count)
                        mejor = intento;
                }
                else if (intento.Columnas.Count >= 2 && (reconocida == null || intento.Columnas.Count > reconocida.Columnas.Count))
                {
                    reconocida = intento;
                }
            }

            return mejor ?? reconocida ?? new ProveedoresExcelLectura
            {
                Error = "No encontré una hoja de proveedores. Usá la base unificada, la hoja PARAMETROS o la maqueta."
            };
        }
        catch (Exception ex)
        {
            return new ProveedoresExcelLectura
            {
                Error = "No se pudo leer el Excel. Guardalo como .xlsx e intentá de nuevo. " + ex.Message
            };
        }
    }

    private static ProveedoresExcelLectura LeerHoja(IXLWorksheet ws, string? modoForzado, bool soloColumnasAg)
    {
        var lectura = new ProveedoresExcelLectura { Hoja = ws.Name };
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
        var lastCol = soloColumnasAg ? 7 : Math.Min(ws.LastColumnUsed()?.ColumnNumber() ?? 1, 40);
        if (lastRow < 2)
        {
            lectura.Error = $"La hoja \"{ws.Name}\" no tiene filas de datos.";
            return lectura;
        }

        var mapa = BuscarEncabezado(ws, lastCol, modoForzado == ModoParametros, out var headerRow);
        if (soloColumnasAg && headerRow > 0 && !mapa.ContainsKey("Fantasia"))
            AgregarFantasia(ws, mapa, headerRow);
        if (headerRow == 0 || mapa.Count == 0)
        {
            lectura.Error = $"No reconocí las columnas de proveedores en \"{ws.Name}\".";
            return lectura;
        }

        var modo = modoForzado ?? ResolverModo(mapa);
        if (modo == null)
        {
            lectura.Error = $"La hoja \"{ws.Name}\" no tiene las columnas de la base ni las de percepciones y retenciones.";
            return lectura;
        }

        if (modo == ModoBase && !mapa.ContainsKey("Nombre"))
        {
            lectura.Error = "Falta la columna Proveedor (obligatoria) en la base unificada.";
            return lectura;
        }

        if (modo == ModoParametros && !mapa.ContainsKey("NombreComercial") && !mapa.ContainsKey("Nombre") && !mapa.ContainsKey("Cuit"))
        {
            lectura.Error = "La hoja PARAMETROS no tiene las columnas Proveedores y CUIT.";
            return lectura;
        }

        if (modo == ModoParametros && mapa.ContainsKey("Nombre") && !mapa.ContainsKey("NombreComercial"))
        {
            mapa["NombreComercial"] = mapa["Nombre"];
            mapa.Remove("Nombre");
        }

        lectura.Modo = modo;
        lectura.Columnas = mapa.Keys.ToList();
        lectura.IncluyeImpuestos = lectura.Columnas.Any(c => ClavesImpuesto.Contains(c));

        for (var r = headerRow + 1; r <= lastRow; r++)
        {
            var fila = LeerFila(ws, r, mapa, lectura);
            if (fila == null) continue;
            lectura.Filas.Add(fila);
        }

        if (lectura.Filas.Count == 0)
            lectura.Error = $"La hoja \"{ws.Name}\" no tiene proveedores para importar.";

        return lectura;
    }

    private static string? ResolverModo(Dictionary<string, int> mapa)
    {
        var tieneNombre = mapa.ContainsKey("Nombre");
        var tieneComercial = mapa.ContainsKey("NombreComercial");
        var tieneBase = mapa.Keys.Any(k => k is "Rubro" or "Subrubro" or "FormaPago" or "PlazoDias" or "CondicionPago" or "Ubicacion" or "Telefono" or "Apodo" or "Cbu");
        var tieneTax = mapa.Keys.Any(k => ClavesImpuesto.Contains(k));

        if (tieneNombre && (tieneBase || !tieneComercial))
            return ModoBase;
        if ((tieneComercial || tieneNombre) && tieneTax)
            return ModoParametros;
        if (tieneNombre)
            return ModoBase;
        return null;
    }

    private static void AgregarFantasia(IXLWorksheet ws, Dictionary<string, int> mapa, int headerRow)
    {
        var hasta = Math.Min(ws.LastColumnUsed()?.ColumnNumber() ?? 12, 40);
        for (var c = 8; c <= hasta; c++)
        {
            if (ClaveDeEncabezado(ws.Cell(headerRow, c).GetString(), false) != "Fantasia") continue;
            mapa["Fantasia"] = c;
            return;
        }
    }

    private static Dictionary<string, int> BuscarEncabezado(IXLWorksheet ws, int lastCol, bool soloParametros, out int headerRow)
    {
        headerRow = 0;
        Dictionary<string, int> mejor = new(StringComparer.Ordinal);
        var hasta = Math.Min(ws.LastRowUsed()?.RowNumber() ?? 1, 25);
        for (var r = 1; r <= hasta; r++)
        {
            var mapa = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var c = 1; c <= lastCol; c++)
            {
                var clave = ClaveDeEncabezado(ws.Cell(r, c).GetString(), soloParametros);
                if (clave == null || mapa.ContainsKey(clave)) continue;
                mapa[clave] = c;
            }

            var puntaje = mapa.Count;
            if (soloParametros)
                puntaje = mapa.Keys.Count(k => k == "NombreComercial" || k == "Nombre" || k == "Cuit" || ClavesImpuesto.Contains(k));

            if (puntaje >= 2 && puntaje > mejor.Count)
            {
                mejor = mapa;
                headerRow = r;
            }
        }

        return mejor;
    }

    private static string? ClaveDeEncabezado(string? texto, bool soloParametros)
    {
        var norm = NormClave(texto);
        if (norm.Length == 0 || !Alias.TryGetValue(norm, out var clave)) return null;
        if (!soloParametros) return clave;
        if (clave is "Nombre" or "NombreComercial" or "Cuit") return clave;
        return ClavesImpuesto.Contains(clave) ? clave : null;
    }

    private static ProveedorExcelFila? LeerFila(IXLWorksheet ws, int row, Dictionary<string, int> mapa, ProveedoresExcelLectura lectura)
    {
        var fila = new ProveedorExcelFila { FilaExcel = row };
        var algo = false;

        foreach (var (clave, col) in mapa)
        {
            var cell = ws.Cell(row, col);
            if (clave == "PlazoDias")
            {
                if (TryPlazo(cell, fila)) algo = true;
                continue;
            }

            if (ClavesImpuesto.Contains(clave))
            {
                if (TryPorcentaje(cell, Etiqueta.GetValueOrDefault(clave, clave), out var porc, out var texto, out var error))
                {
                    if (porc.HasValue)
                    {
                        algo = true;
                        AsignarPorcentaje(fila, clave, porc.Value, texto);
                    }
                }
                else
                {
                    algo = true;
                    fila.Errores.Add(error ?? "Porcentaje inválido");
                    AsignarPorcentajeTexto(fila, clave, texto);
                }
                continue;
            }

            var max = MaxLargo.GetValueOrDefault(clave, 255);
            var valor = LeerTexto(cell, max, Etiqueta.GetValueOrDefault(clave, clave), fila.Errores);
            if (valor == null) continue;
            algo = true;
            AsignarTexto(fila, clave, valor);
        }

        if (!algo && fila.Errores.Count == 0) return null;

        if (lectura.Modo == ModoBase && string.IsNullOrWhiteSpace(fila.Nombre))
            fila.Errores.Add("Falta Proveedor (obligatorio)");

        if (lectura.Modo == ModoParametros
            && string.IsNullOrWhiteSpace(fila.NombreComercial)
            && string.IsNullOrWhiteSpace(fila.Cuit)
            && !fila.TieneAlgunImpuesto)
        {
            return null;
        }

        if (lectura.Modo == ModoParametros
            && string.IsNullOrWhiteSpace(fila.NombreComercial)
            && string.IsNullOrWhiteSpace(fila.Cuit)
            && fila.TieneAlgunImpuesto)
        {
            fila.Errores.Add("Falta el proveedor y el CUIT para poder buscarlo");
        }

        return fila;
    }

    private static void AsignarTexto(ProveedorExcelFila fila, string clave, string valor)
    {
        switch (clave)
        {
            case "Nombre": fila.Nombre = valor; break;
            case "NombreComercial": fila.NombreComercial = valor; break;
            case "Fantasia": fila.Fantasia = valor; break;
            case "Rubro": fila.Rubro = valor; break;
            case "Subrubro": fila.Subrubro = valor; break;
            case "Cuit": fila.Cuit = valor; break;
            case "FormaPago": fila.FormaPago = valor; break;
            case "CondicionPago": fila.CondicionPago = valor; break;
            case "Ubicacion": fila.Ubicacion = valor; break;
            case "Telefono": fila.Telefono = valor; break;
            case "Apodo": fila.Apodo = valor; break;
            case "Cbu": fila.Cbu = valor; break;
        }
    }

    private static void AsignarPorcentaje(ProveedorExcelFila fila, string clave, decimal valor, string? texto)
    {
        switch (clave)
        {
            case "PercepcionIibb": fila.PercepcionIibb = valor; fila.TienePercepcionIibb = true; fila.PercepcionIibbTexto = texto; break;
            case "PercepcionIva": fila.PercepcionIva = valor; fila.TienePercepcionIva = true; fila.PercepcionIvaTexto = texto; break;
            case "OtrosImpuestos": fila.OtrosImpuestos = valor; fila.TieneOtrosImpuestos = true; fila.OtrosImpuestosTexto = texto; break;
            case "RetencionIibb": fila.RetencionIibb = valor; fila.TieneRetencionIibb = true; fila.RetencionIibbTexto = texto; break;
            case "RetencionGanancias": fila.RetencionGanancias = valor; fila.TieneRetencionGanancias = true; fila.RetencionGananciasTexto = texto; break;
            case "RetencionIva": fila.RetencionIva = valor; fila.TieneRetencionIva = true; fila.RetencionIvaTexto = texto; break;
        }
    }

    private static void AsignarPorcentajeTexto(ProveedorExcelFila fila, string clave, string? texto)
    {
        switch (clave)
        {
            case "PercepcionIibb": fila.PercepcionIibbTexto = texto; break;
            case "PercepcionIva": fila.PercepcionIvaTexto = texto; break;
            case "OtrosImpuestos": fila.OtrosImpuestosTexto = texto; break;
            case "RetencionIibb": fila.RetencionIibbTexto = texto; break;
            case "RetencionGanancias": fila.RetencionGananciasTexto = texto; break;
            case "RetencionIva": fila.RetencionIvaTexto = texto; break;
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

    private static bool TryPlazo(IXLCell cell, ProveedorExcelFila fila)
    {
        if (cell.IsEmpty()) return false;
        decimal n;
        try
        {
            if (cell.DataType == XLDataType.Number)
                n = (decimal)cell.GetDouble();
            else if (!TryDecimal(cell.GetString(), out n))
            {
                fila.PlazoTexto = cell.GetString().Trim();
                fila.Errores.Add("Plazo días no es un número entero");
                return true;
            }
        }
        catch
        {
            fila.Errores.Add("No se pudo leer Plazo días");
            return true;
        }

        n = decimal.Round(n, 4, MidpointRounding.AwayFromZero);
        if (n < 0 || n > 3650 || n != decimal.Truncate(n))
        {
            fila.PlazoTexto = n.ToString(CultureInfo.InvariantCulture);
            fila.Errores.Add("Plazo días no es un número entero válido");
            return true;
        }

        fila.TienePlazo = true;
        fila.PlazoDias = (int)n;
        fila.PlazoTexto = fila.PlazoDias.Value.ToString(CultureInfo.InvariantCulture);
        return true;
    }

    /// <summary>
    /// Excel guarda 2% como 0.02 cuando el formato es porcentaje. Se devuelve 2.00.
    /// Un número escrito a mano (2 o 2,00) se toma como el porcentaje, no como fracción.
    /// </summary>
    private static bool TryPorcentaje(IXLCell cell, string etiqueta, out decimal? valor, out string? texto, out string? error)
    {
        valor = null;
        texto = null;
        error = null;
        if (cell.IsEmpty()) return true;

        var fmt = cell.Style.NumberFormat.Format ?? "";
        var fmtId = cell.Style.NumberFormat.NumberFormatId;
        var esFormatoPorcentaje = fmt.Contains('%') || fmtId is 9 or 10;

        decimal n;
        try
        {
            if (cell.DataType == XLDataType.Number)
            {
                n = (decimal)cell.GetDouble();
                if (esFormatoPorcentaje) n *= 100m;
            }
            else
            {
                var crudo = cell.GetString().Trim();
                texto = crudo;
                if (crudo.Length == 0) return true;
                crudo = crudo.Replace("%", "").Trim();
                if (!TryDecimal(crudo, out n))
                {
                    error = $"{etiqueta} no es un porcentaje válido";
                    return false;
                }
            }
        }
        catch
        {
            error = $"No se pudo leer {etiqueta}";
            return false;
        }

        n = decimal.Round(n, 2, MidpointRounding.AwayFromZero);
        if (n < 0 || n > 100)
        {
            texto = n.ToString("0.##", CultureInfo.InvariantCulture);
            error = $"{etiqueta} debe estar entre 0 y 100";
            return false;
        }

        valor = n;
        texto = n.ToString("0.00", CultureInfo.InvariantCulture);
        return true;
    }

    private static bool TryDecimal(string? texto, out decimal valor)
    {
        valor = 0;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        var limpio = texto.Trim().Replace(" ", "").Replace("%", "");
        if (decimal.TryParse(limpio, NumberStyles.Number, CultureInfo.InvariantCulture, out valor))
            return true;
        return decimal.TryParse(limpio, NumberStyles.Number, new CultureInfo("es-AR"), out valor);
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

    public static string NormalizarNombre(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return "";
        var form = texto.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(form.Length);
        foreach (var ch in form)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToUpperInvariant(ch));
        }
        return sb.ToString();
    }

    public static string DigitosCuit(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return "";
        var sb = new StringBuilder(texto.Length);
        foreach (var ch in texto)
        {
            if (char.IsDigit(ch)) sb.Append(ch);
        }
        return sb.ToString();
    }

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
    /// Rearma una fila con los textos editados en la vista previa, con las mismas reglas de la lectura.
    /// </summary>
    public static ProveedorExcelFila DesdeEdicion(VMProveedorImportFila vm, string modo)
    {
        var fila = new ProveedorExcelFila { FilaExcel = vm.Fila };
        var esParametros = modo == ModoParametros;

        void Texto(string clave, string? valor, Action<string> set)
        {
            var t = (valor ?? "").Trim();
            if (t.Length == 0) return;
            var max = MaxLargo.GetValueOrDefault(clave, 255);
            if (t.Length > max)
                fila.Errores.Add($"{Etiqueta.GetValueOrDefault(clave, clave)} supera los {max} caracteres");
            set(t);
        }

        if (esParametros)
            Texto("NombreComercial", vm.Nombre, v => fila.NombreComercial = v);
        else
            Texto("Nombre", vm.Nombre, v => fila.Nombre = v);

        Texto("Cuit", vm.Cuit, v => fila.Cuit = v);
        if (!esParametros)
        {
            Texto("Fantasia", vm.Fantasia, v => fila.Fantasia = v);
            Texto("Rubro", vm.Rubro, v => fila.Rubro = v);
            Texto("Subrubro", vm.Subrubro, v => fila.Subrubro = v);
            Texto("FormaPago", vm.FormaPago, v => fila.FormaPago = v);
            Texto("CondicionPago", vm.CondicionPago, v => fila.CondicionPago = v);
            Texto("Ubicacion", vm.Ubicacion, v => fila.Ubicacion = v);
            Texto("Telefono", vm.Telefono, v => fila.Telefono = v);
            Texto("Apodo", vm.Apodo, v => fila.Apodo = v);
            Texto("Cbu", vm.Cbu, v => fila.Cbu = v);
            AplicarPlazo(fila, vm.PlazoDias);
        }

        AplicarPorcentajeEdit(fila, "PercepcionIibb", vm.PercepcionIibb);
        AplicarPorcentajeEdit(fila, "PercepcionIva", vm.PercepcionIva);
        AplicarPorcentajeEdit(fila, "OtrosImpuestos", vm.OtrosImpuestos);
        AplicarPorcentajeEdit(fila, "RetencionIibb", vm.RetencionIibb);
        AplicarPorcentajeEdit(fila, "RetencionGanancias", vm.RetencionGanancias);
        AplicarPorcentajeEdit(fila, "RetencionIva", vm.RetencionIva);

        if (!esParametros && string.IsNullOrWhiteSpace(fila.Nombre))
            fila.Errores.Add("Falta Proveedor (obligatorio)");

        if (esParametros
            && string.IsNullOrWhiteSpace(fila.NombreComercial)
            && string.IsNullOrWhiteSpace(fila.Cuit))
            fila.Errores.Add("Falta el proveedor y el CUIT para poder buscarlo");

        return fila;
    }

    private static void AplicarPlazo(ProveedorExcelFila fila, string? crudo)
    {
        var texto = (crudo ?? "").Trim();
        if (texto.Length == 0) return;
        if (!TryDecimal(texto, out var n))
        {
            fila.PlazoTexto = texto;
            fila.Errores.Add("Plazo días no es un número entero");
            return;
        }

        n = decimal.Round(n, 4, MidpointRounding.AwayFromZero);
        if (n < 0 || n > 3650 || n != decimal.Truncate(n))
        {
            fila.PlazoTexto = texto;
            fila.Errores.Add("Plazo días no es un número entero válido");
            return;
        }

        fila.TienePlazo = true;
        fila.PlazoDias = (int)n;
        fila.PlazoTexto = fila.PlazoDias.Value.ToString(CultureInfo.InvariantCulture);
    }

    private static void AplicarPorcentajeEdit(ProveedorExcelFila fila, string clave, string? crudo)
    {
        var texto = (crudo ?? "").Trim();
        if (texto.Length == 0) return;
        var etiqueta = Etiqueta.GetValueOrDefault(clave, clave);
        var limpio = texto.Replace("%", "").Trim();
        if (!TryDecimal(limpio, out var n))
        {
            fila.Errores.Add($"{etiqueta} no es un porcentaje válido");
            AsignarPorcentajeTexto(fila, clave, texto);
            return;
        }

        n = decimal.Round(n, 2, MidpointRounding.AwayFromZero);
        if (n < 0 || n > 100)
        {
            fila.Errores.Add($"{etiqueta} debe estar entre 0 y 100");
            AsignarPorcentajeTexto(fila, clave, texto);
            return;
        }

        AsignarPorcentaje(fila, clave, n, n.ToString("0.00", CultureInfo.InvariantCulture));
    }
}

public sealed class ProveedoresExcelLectura
{
    public string? Error { get; set; }
    public string Hoja { get; set; } = "";
    public string Modo { get; set; } = "";
    public bool IncluyeImpuestos { get; set; }
    public List<string> Columnas { get; set; } = new();
    public List<ProveedorExcelFila> Filas { get; set; } = new();
}

public sealed class ProveedorExcelFila
{
    public int FilaExcel { get; set; }
    public string? Nombre { get; set; }
    public string? Fantasia { get; set; }
    public string? NombreComercial { get; set; }
    public string? Rubro { get; set; }
    public string? Subrubro { get; set; }
    public string? Cuit { get; set; }
    public string? FormaPago { get; set; }
    public int? PlazoDias { get; set; }
    public bool TienePlazo { get; set; }
    public string? PlazoTexto { get; set; }
    public string? CondicionPago { get; set; }
    public string? Ubicacion { get; set; }
    public string? Telefono { get; set; }
    public string? Apodo { get; set; }
    public string? Cbu { get; set; }
    public decimal? PercepcionIibb { get; set; }
    public decimal? PercepcionIva { get; set; }
    public decimal? OtrosImpuestos { get; set; }
    public decimal? RetencionIibb { get; set; }
    public decimal? RetencionGanancias { get; set; }
    public decimal? RetencionIva { get; set; }
    public bool TienePercepcionIibb { get; set; }
    public bool TienePercepcionIva { get; set; }
    public bool TieneOtrosImpuestos { get; set; }
    public bool TieneRetencionIibb { get; set; }
    public bool TieneRetencionGanancias { get; set; }
    public bool TieneRetencionIva { get; set; }
    public string? PercepcionIibbTexto { get; set; }
    public string? PercepcionIvaTexto { get; set; }
    public string? OtrosImpuestosTexto { get; set; }
    public string? RetencionIibbTexto { get; set; }
    public string? RetencionGananciasTexto { get; set; }
    public string? RetencionIvaTexto { get; set; }
    public List<string> Errores { get; set; } = new();

    public bool TieneAlgunImpuesto =>
        TienePercepcionIibb || TienePercepcionIva || TieneOtrosImpuestos
        || TieneRetencionIibb || TieneRetencionGanancias || TieneRetencionIva;

    public string NombreVisible =>
        !string.IsNullOrWhiteSpace(Nombre) ? Nombre! : (NombreComercial ?? "");
}
