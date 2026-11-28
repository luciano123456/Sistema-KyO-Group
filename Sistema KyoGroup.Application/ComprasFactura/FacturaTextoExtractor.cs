using System.Text;
using System.Text.RegularExpressions;
using Tesseract;
using UglyToad.PdfPig;

namespace SistemaKyoGroup.Application.ComprasFactura;

/// <summary>Extrae texto de PDFs (PdfPig) e imágenes (Tesseract OCR español, con preprocesado).</summary>
public static class FacturaTextoExtractor
{
    private static readonly HashSet<string> ExtImagen = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp", ".tif", ".tiff"
    };

    private static readonly object TessLock = new();
    private static string? _tessDataPath;

    public static async Task<FacturaTextoResultado> ExtraerAsync(Stream origen, string nombreArchivo, CancellationToken ct = default)
    {
        var ext = Path.GetExtension(nombreArchivo ?? "").ToLowerInvariant();
        if (ext == ".pdf")
            return ExtraerPdf(origen, nombreArchivo);

        if (ExtImagen.Contains(ext))
            return await ExtraerImagenAsync(origen, nombreArchivo, ct);

        return new FacturaTextoResultado
        {
            Ok = false,
            Mensaje = "Formato no soportado. Usá PDF, JPG, PNG, WEBP, GIF o BMP."
        };
    }

    private static FacturaTextoResultado ExtraerPdf(Stream origen, string nombre)
    {
        Stream ms = origen;
        if (!origen.CanSeek)
        {
            var tmp = new MemoryStream();
            origen.CopyTo(tmp);
            tmp.Position = 0;
            ms = tmp;
        }
        else
        {
            ms.Position = 0;
        }

        var sb = new StringBuilder();
        using (var doc = PdfDocument.Open(ms))
        {
            foreach (var page in doc.GetPages())
            {
                var words = page.GetWords()
                    .OrderByDescending(w => w.BoundingBox.Top)
                    .ThenBy(w => w.BoundingBox.Left)
                    .ToList();

                double? lastTop = null;
                foreach (var w in words)
                {
                    var top = w.BoundingBox.Top;
                    if (lastTop.HasValue && Math.Abs(lastTop.Value - top) > 3)
                        sb.AppendLine();
                    else if (sb.Length > 0 && !char.IsWhiteSpace(sb[^1]))
                        sb.Append(' ');
                    sb.Append(w.Text);
                    lastTop = top;
                }
                sb.AppendLine();
            }
        }

        var texto = Normalizar(sb.ToString());
        if (texto.Length < 20)
        {
            return new FacturaTextoResultado
            {
                Ok = false,
                Mensaje = "El PDF no tiene texto legible (puede ser un escaneo). Probá subir una foto o un PDF con texto.",
                Texto = texto,
                Origen = "pdf"
            };
        }

        return new FacturaTextoResultado
        {
            Ok = true,
            Texto = texto,
            Lineas = PartirLineas(texto),
            Origen = "pdf",
            NombreArchivo = Path.GetFileName(nombre)
        };
    }

    private static async Task<FacturaTextoResultado> ExtraerImagenAsync(Stream origen, string nombre, CancellationToken ct)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "KyoGroup", "factura-ocr");
        Directory.CreateDirectory(tempDir);
        var ext = Path.GetExtension(nombre).ToLowerInvariant();
        // Tesseract/leptonica lee mejor png/jpg/bmp/tif; webp/gif se normalizan a png
        if (string.IsNullOrWhiteSpace(ext) || ext is ".webp" or ".gif")
            ext = ".png";
        var tempPath = Path.Combine(tempDir, $"{Guid.NewGuid():N}{ext}");

        try
        {
            await using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var origExt = Path.GetExtension(nombre).ToLowerInvariant();
                if (origExt is ".gif")
                {
                    using var img = System.Drawing.Image.FromStream(origen);
                    img.Save(fs, System.Drawing.Imaging.ImageFormat.Png);
                }
                else
                {
                    await origen.CopyToAsync(fs, ct);
                }
            }

            var texto = await Task.Run(() => OcrConTesseract(tempPath), ct);
            texto = Normalizar(texto);

            if (string.IsNullOrWhiteSpace(texto) || texto.Length < 8)
            {
                return new FacturaTextoResultado
                {
                    Ok = false,
                    Mensaje = "No se pudo leer texto de la imagen. Probá con más luz, menos inclinación o un PDF digital.",
                    Texto = texto ?? "",
                    Origen = "ocr"
                };
            }

            return new FacturaTextoResultado
            {
                Ok = true,
                Texto = texto,
                Lineas = PartirLineas(texto),
                Origen = "ocr",
                NombreArchivo = Path.GetFileName(nombre)
            };
        }
        catch (Exception ex)
        {
            return new FacturaTextoResultado
            {
                Ok = false,
                Mensaje = "Error al leer la imagen: " + ex.Message,
                Origen = "ocr"
            };
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { /* ignore */ }
        }
    }

    private static string OcrConTesseract(string imagePath)
    {
        var tessPath = ResolverTessData();
        lock (TessLock)
        {
            using var engine = new TesseractEngine(tessPath, "spa", EngineMode.LstmOnly);
            engine.SetVariable("user_defined_dpi", "300");
            engine.SetVariable("preserve_interword_spaces", "1");

            using var original = Pix.LoadFromFile(imagePath);

            // 1) Grises + deskew (mejor en fotos reales). 2) Binarizado solo como respaldo
            // si la 1ª pasada no trae señales claras de ítems (watermark/pliegue).
            string? mejor = null;
            using (var prepared = PrepararParaOcr(original, PrepMode.GrayScaleDeskew))
            {
                mejor = ElegirMejorTexto(
                    OcrPagina(engine, prepared, PageSegMode.SingleBlock),
                    OcrPagina(engine, prepared, PageSegMode.Auto));
            }

            // Binarizado: a menudo rescata la tabla bajo watermark/pliegue (p.ej. "HUEVOS FRESCOS")
            // cuando el gris solo lee bien el pie (percepciones/totales).
            using (var bin = PrepararParaOcr(original, PrepMode.Binarized))
            {
                mejor = ElegirMejorTexto(mejor, OcrPagina(engine, bin, PageSegMode.SingleBlock));
            }

            return mejor ?? "";
        }
    }

    private enum PrepMode { GrayScaleDeskew, Binarized }

    private static string OcrPagina(TesseractEngine engine, Pix img, PageSegMode psm)
    {
        using var page = engine.Process(img, psm);
        return page.GetText() ?? "";
    }

    /// <summary>
    /// Escala + grises (+ deskew / binarizado opcional) para que Tesseract lea mejor la tabla.
    /// </summary>
    private static Pix PrepararParaOcr(Pix original, PrepMode modo)
    {
        Pix? owned = original.Clone();
        Pix working = owned;

        try
        {
            if (working.Width > 0 && working.Width < 1800)
            {
                var factor = 1800f / working.Width;
                if (factor > 1.05f && factor < 4.5f)
                {
                    var scaled = working.Scale(factor, factor);
                    owned.Dispose();
                    owned = scaled;
                    working = scaled;
                }
            }

            Pix gray = working.Depth == 8 ? working.Clone() : working.ConvertRGBToGray();
            owned.Dispose();
            owned = gray;
            working = gray;

            if (modo is PrepMode.GrayScaleDeskew or PrepMode.Binarized)
            {
                try
                {
                    Scew scew;
                    var deskewed = working.Deskew(out scew);
                    if (deskewed != null)
                    {
                        owned.Dispose();
                        owned = deskewed;
                        working = deskewed;
                    }
                }
                catch { /* deskew opcional */ }
            }

            if (modo == PrepMode.Binarized)
            {
                try
                {
                    var bin = working.BinarizeOtsuAdaptiveThreshold(32, 32, 0, 0, 0.1f);
                    if (bin != null)
                    {
                        owned.Dispose();
                        owned = bin;
                        working = bin;
                    }
                }
                catch { /* binarizado opcional */ }
            }

            var result = working;
            owned = null;
            return result;
        }
        catch
        {
            owned?.Dispose();
            throw;
        }
    }

    /// <summary>Prefiere el texto con más señales de ítems de factura (letras + números en misma línea).</summary>
    public static string ElegirMejorTexto(string a, string b)
    {
        var sa = ScoreTextoFactura(a);
        var sb = ScoreTextoFactura(b);
        if (sb > sa) return b ?? "";
        return a ?? "";
    }

    private static int ScoreTextoFactura(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return 0;
        var lineas = PartirLineas(texto);
        var score = Math.Min(texto.Length, 2500) / 40; // longitud ayuda poco; priorizar ítems
        foreach (var l in lineas)
        {
            var letras = l.Count(char.IsLetter);
            var simbolos = l.Count(c => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c));
            var tieneNum = Regex.IsMatch(l, @"\d");
            var esFiscal = Regex.IsMatch(l, @"\b(sub[\s\-]?total|percep|imp(?:uestos)?\s*rc|cae\b|cuit\b|total\b)\b",
                RegexOptions.IgnoreCase);

            if (esFiscal)
            {
                score += 1; // pie fiscal no debe ganar a la tabla de productos
                continue;
            }

            if (letras >= 6 && tieneNum && letras * 2 >= l.Length) score += 12;
            else if (letras >= 4 && tieneNum) score += 4;

            if (Regex.IsMatch(l, @"\b(KG|UN|U\.?M\.?|LT|LTS|DOC|PZ|PZA|BULT)\b", RegexOptions.IgnoreCase))
                score += 20;
            if (Regex.IsMatch(l, @"\b(codigo|cantidad|descripcion|articulo|detalle)\b", RegexOptions.IgnoreCase))
                score += 6;
            // Palabras de producto reales (bonus fuerte: es lo que el usuario necesita)
            if (Regex.IsMatch(l, @"\b(salmon|huevos|aceite|harina|detergente|toalla|cloro|mani|sesamo|girasol|fresco|ahumado|repasador)\b",
                    RegexOptions.IgnoreCase))
                score += 25;

            if (l.Length > 10 && simbolos > letras) score -= 8;
            if (l.Length > 8 && letras < 2) score -= 4;
        }
        return score;
    }

    private static string ResolverTessData()
    {
        if (_tessDataPath != null && Directory.Exists(_tessDataPath))
            return _tessDataPath;

        var candidatos = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "tessdata"),
            Path.Combine(Directory.GetCurrentDirectory(), "tessdata"),
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "tessdata")
        };

        foreach (var c in candidatos)
        {
            var full = Path.GetFullPath(c);
            if (File.Exists(Path.Combine(full, "spa.traineddata")))
            {
                _tessDataPath = full;
                return full;
            }
        }

        throw new InvalidOperationException(
            "No se encontró tessdata/spa.traineddata. Verificá que la carpeta tessdata se copie al publicar la app.");
    }

    private static string Normalizar(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        s = s.Replace('\u00A0', ' ');
        s = Regex.Replace(s, @"[ \t]+", " ");
        s = Regex.Replace(s, @"\r\n?|\n", "\n");
        s = Regex.Replace(s, @"\n{3,}", "\n\n");
        return s.Trim();
    }

    private static List<string> PartirLineas(string texto) =>
        texto.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => l.Length > 0)
            .ToList();
}

public sealed class FacturaTextoResultado
{
    public bool Ok { get; set; }
    public string Mensaje { get; set; } = "";
    public string Texto { get; set; } = "";
    public List<string> Lineas { get; set; } = new();
    public string Origen { get; set; } = "";
    public string? NombreArchivo { get; set; }
}
