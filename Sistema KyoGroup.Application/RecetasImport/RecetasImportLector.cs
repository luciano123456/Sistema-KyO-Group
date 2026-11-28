using ClosedXML.Excel;
using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace SistemaKyoGroup.Application.RecetasImport;

/// <summary>
/// Lee la plantilla de recetas / subrecetas. No interpreta nada: devuelve las filas tal cual están.
/// Al importar subrecetas lee SUBRECETAS + COMP_SUBRECETAS; al importar recetas, RECETAS + COMP_RECETAS.
/// Las columnas se ubican por el texto del encabezado, no por posición.
/// </summary>
public static class RecetasImportLector
{
    private const int MaxFilas = 20000;
    private const int BuscarEncabezadoHasta = 15;

    public static ImpLectura Leer(Stream stream, string nombreArchivo, bool esSubrecetas)
    {
        var lectura = new ImpLectura { Archivo = nombreArchivo, EsSubrecetas = esSubrecetas };
        try
        {
            using var wb = Abrir(stream);
            LeerLibro(wb, lectura);
        }
        catch (Exception ex)
        {
            lectura.Error = "No se pudo leer el Excel. Guardalo como .xlsx e intentá de nuevo. " + ex.Message;
        }

        return lectura;
    }

    // ------------------------------------------------------------------
    // Libro
    // ------------------------------------------------------------------

    private static XLWorkbook Abrir(Stream stream)
    {
        var ms = new MemoryStream();
        stream.CopyTo(ms);
        ms.Position = 0;
        try
        {
            return new XLWorkbook(ms);
        }
        catch
        {
            // Algunos libros traen nombres definidos rotos que impiden abrirlos: se los saca y se reintenta.
            ms.Position = 0;
            return new XLWorkbook(SinNombresDefinidos(ms));
        }
    }

    private static MemoryStream SinNombresDefinidos(MemoryStream ms)
    {
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = zip.GetEntry("xl/workbook.xml");
            if (entry != null)
            {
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
        }

        ms.Position = 0;
        return ms;
    }

    private static void LeerLibro(XLWorkbook wb, ImpLectura lec)
    {
        var nombreCab = lec.EsSubrecetas ? "SUBRECETAS" : "RECETAS";
        var nombreComp = lec.EsSubrecetas ? "COMP_SUBRECETAS" : "COMP_RECETAS";
        var clavesCab = new[] { ImpTexto.Clave(nombreCab) };
        var clavesComp = lec.EsSubrecetas
            ? new[] { "compsubrecetas", "composicionsubrecetas" }
            : new[] { "comprecetas", "composicionrecetas" };

        var wsCab = BuscarHoja(wb, clavesCab);
        var wsComp = BuscarHoja(wb, clavesComp);
        lec.HojaCabecera = nombreCab;
        lec.HojaComposicion = nombreComp;

        if (wsCab == null || wsComp == null)
        {
            var faltan = new List<string>();
            if (wsCab == null) faltan.Add(nombreCab);
            if (wsComp == null) faltan.Add(nombreComp);
            lec.Error = $"No encontré la hoja {string.Join(" ni la hoja ", faltan)} en el libro. " +
                        "Usá la plantilla de importación (botón «Descargar plantilla»): tiene las hojas SUBRECETAS, COMP_SUBRECETAS, RECETAS y COMP_RECETAS.";
            return;
        }

        var cab = LeerCabeceras(wsCab, lec, nombreCab);
        if (cab == null) return;
        lec.Cabeceras = cab;

        var lineas = LeerLineas(wsComp, lec, nombreComp);
        if (lineas == null) return;
        lec.Lineas = lineas;

        if (!lec.EsSubrecetas)
        {
            // Solo para poder avisar "esa subreceta está en la hoja pero todavía no se importó".
            var wsSub = BuscarHoja(wb, new[] { "subrecetas" });
            if (wsSub != null)
            {
                var avisosDescartados = new ImpLectura();
                var subs = LeerCabeceras(wsSub, avisosDescartados, "SUBRECETAS");
                if (subs != null)
                    foreach (var s in subs)
                        if (s.Sku.Length > 0) lec.SkusSubrecetasHoja.Add(ImpTexto.KeySku(s.Sku));
            }
        }

        if (lec.Cabeceras.Count == 0)
            lec.Error = $"La hoja {nombreCab} no tiene filas cargadas (SKU, nombre, unidad y rinde).";
    }

    private static IXLWorksheet? BuscarHoja(XLWorkbook wb, string[] claves)
        => wb.Worksheets.FirstOrDefault(w => claves.Contains(ImpTexto.Clave(w.Name)));

    // ------------------------------------------------------------------
    // Hoja de cabeceras (SUBRECETAS / RECETAS)
    // ------------------------------------------------------------------

    private static List<ImpCabecera>? LeerCabeceras(IXLWorksheet ws, ImpLectura lec, string nombreHoja)
    {
        var enc = BuscarEncabezado(ws, d => d.ContainsKey("sku") && d.ContainsKey("nombre") && d.ContainsKey("unidad") && d.ContainsKey("rinde"));
        if (enc == null)
        {
            lec.Error = $"En la hoja {nombreHoja} no encontré los encabezados SKU, Nombre, Unidad y Rinde. ¿Es la plantilla correcta?";
            return null;
        }

        var (filaEnc, cols) = enc.Value;
        cols.TryGetValue("categoria", out var colCat);
        var res = new List<ImpCabecera>();
        var ultima = Math.Min(ws.LastRowUsed()?.RowNumber() ?? 0, filaEnc + MaxFilas);
        for (var r = filaEnc + 1; r <= ultima; r++)
        {
            var sku = ImpTexto.Sku(Texto(ws.Cell(r, cols["sku"])));
            var nombre = ImpTexto.Limpiar(Texto(ws.Cell(r, cols["nombre"])));
            var unidad = ImpTexto.Limpiar(Texto(ws.Cell(r, cols["unidad"])));
            var rindeTexto = Texto(ws.Cell(r, cols["rinde"]));
            var cat = colCat > 0 ? ImpTexto.Limpiar(Texto(ws.Cell(r, colCat))) : "";

            if (sku.Length == 0 && nombre.Length == 0 && unidad.Length == 0 && rindeTexto.Length == 0 && cat.Length == 0) continue;

            decimal? rinde = TryNumero(ws.Cell(r, cols["rinde"]), out var rd) ? rd : null;
            res.Add(new ImpCabecera
            {
                Fila = r,
                Sku = sku,
                Nombre = nombre,
                Categoria = cat.Length == 0 ? null : cat,
                Unidad = unidad,
                Rinde = rinde,
                RindeTexto = rindeTexto,
            });
        }

        return res;
    }

    // ------------------------------------------------------------------
    // Hoja de composición (COMP_SUBRECETAS / COMP_RECETAS)
    // ------------------------------------------------------------------

    private static List<ImpLineaLeida>? LeerLineas(IXLWorksheet ws, ImpLectura lec, string nombreHoja)
    {
        var enc = BuscarEncabezado(ws, d => ColumnaPadre(d) > 0 && ColumnaPor(d, "tipocomponente") > 0
                                              && ColumnaPor(d, "skucomponente") > 0 && ColumnaPor(d, "cantidad") > 0);
        if (enc == null)
        {
            lec.Error = $"En la hoja {nombreHoja} no encontré los encabezados SKU {(lec.EsSubrecetas ? "subreceta" : "receta")}, Tipo componente, SKU componente y Cantidad. ¿Es la plantilla correcta?";
            return null;
        }

        var (filaEnc, cols) = enc.Value;
        var colPadre = ColumnaPadre(cols);
        var colTipo = ColumnaPor(cols, "tipocomponente");
        var colSku = ColumnaPor(cols, "skucomponente");
        var colCant = ColumnaPor(cols, "cantidad");

        var res = new List<ImpLineaLeida>();
        var ultima = Math.Min(ws.LastRowUsed()?.RowNumber() ?? 0, filaEnc + MaxFilas);
        for (var r = filaEnc + 1; r <= ultima; r++)
        {
            var padre = ImpTexto.Sku(Texto(ws.Cell(r, colPadre)));
            var tipoTexto = ImpTexto.Limpiar(Texto(ws.Cell(r, colTipo)));
            var skuComp = ImpTexto.Sku(Texto(ws.Cell(r, colSku)));
            var cantTexto = Texto(ws.Cell(r, colCant));
            if (padre.Length == 0 && tipoTexto.Length == 0 && skuComp.Length == 0 && cantTexto.Length == 0) continue;

            decimal? cant = TryNumero(ws.Cell(r, colCant), out var c) ? c : null;
            res.Add(new ImpLineaLeida
            {
                Fila = r,
                SkuPadre = padre,
                TipoTexto = tipoTexto,
                Tipo = ParsearTipo(tipoTexto),
                SkuComponente = skuComp,
                Cantidad = cant,
                CantidadTexto = cantTexto,
            });
        }

        return res;
    }

    private static int ColumnaPadre(Dictionary<string, int> d)
    {
        foreach (var (clave, col) in d)
            if (clave.StartsWith("sku", StringComparison.Ordinal) && clave.Contains("receta", StringComparison.Ordinal)
                && !clave.StartsWith("skucomponente", StringComparison.Ordinal))
                return col;
        return 0;
    }

    private static int ColumnaPor(Dictionary<string, int> d, string prefijo)
    {
        foreach (var (clave, col) in d)
            if (clave.StartsWith(prefijo, StringComparison.Ordinal)) return col;
        return 0;
    }

    private static string ParsearTipo(string texto)
    {
        return ImpTexto.Clave(texto) switch
        {
            "insumo" or "insumos" or "ins" or "i" => "I",
            "subreceta" or "subrecetas" or "subrec" or "sub" or "s" => "S",
            _ => "",
        };
    }

    // ------------------------------------------------------------------
    // Utilidades de celdas
    // ------------------------------------------------------------------

    /// <summary>Busca la fila de encabezados en las primeras filas: devuelve la fila y clave de encabezado → columna.</summary>
    private static (int Fila, Dictionary<string, int> Columnas)? BuscarEncabezado(IXLWorksheet ws, Func<Dictionary<string, int>, bool> valido)
    {
        var ultimaCol = Math.Min(ws.LastColumnUsed()?.ColumnNumber() ?? 0, 60);
        for (var r = 1; r <= BuscarEncabezadoHasta; r++)
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var c = 1; c <= ultimaCol; c++)
            {
                var clave = ImpTexto.Clave(Texto(ws.Cell(r, c)));
                if (clave.Length > 0 && clave.Length <= 40 && !d.ContainsKey(clave)) d[clave] = c;
            }

            if (valido(d)) return (r, d);
        }

        return null;
    }

    private static string Texto(IXLCell cell)
    {
        try
        {
            if (cell.IsEmpty()) return "";
            if (cell.DataType == XLDataType.Number)
            {
                var n = cell.GetDouble();
                return n.ToString("0.########", CultureInfo.InvariantCulture);
            }

            return (cell.GetString() ?? "").Trim();
        }
        catch
        {
            return "";
        }
    }

    private static bool TryNumero(IXLCell cell, out decimal valor)
    {
        valor = 0;
        try
        {
            if (cell.IsEmpty()) return false;
            if (cell.DataType == XLDataType.Number)
            {
                var d = cell.GetDouble();
                if (!double.IsFinite(d)) return false;
                valor = (decimal)d;
                return true;
            }

            var t = (cell.GetString() ?? "").Trim().Replace(',', '.');
            return decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out valor);
        }
        catch
        {
            return false;
        }
    }
}
