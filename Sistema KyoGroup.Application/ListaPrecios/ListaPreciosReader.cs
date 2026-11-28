using System.Text;
using System.Text.RegularExpressions;
using ExcelDataReader;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace SistemaKyoGroup.Application.ListaPrecios;

/// <summary>Lee xlsx / xls / csv / pdf y lo deja como una grilla de celdas por hoja.</summary>
public static class ListaPreciosReader
{
    private const int MaxFilasVaciasSeguidas = 3000;
    private const int MaxFilas = 300_000;

    static ListaPreciosReader()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static string TipoPorNombre(string nombre)
    {
        var ext = Path.GetExtension(nombre ?? "").ToLowerInvariant();
        return ext switch
        {
            ".xlsx" or ".xlsm" => "xlsx",
            ".xls" => "xls",
            ".csv" or ".txt" => "csv",
            ".pdf" => "pdf",
            _ => ""
        };
    }

    public static List<HojaCruda> Leer(Stream origen, string nombreArchivo)
    {
        var tipo = TipoPorNombre(nombreArchivo);
        if (tipo == "")
            throw new InvalidOperationException("Formato no soportado. UsÃ¡ .xlsx, .xls, .csv o .pdf.");

        // ExcelDataReader/PdfPig necesitan stream con bÃºsqueda.
        Stream ms = origen;
        if (!origen.CanSeek)
        {
            var tmp = new MemoryStream();
            origen.CopyTo(tmp);
            tmp.Position = 0;
            ms = tmp;
        }

        return tipo switch
        {
            "pdf" => new List<HojaCruda> { LeerPdf(ms, Path.GetFileNameWithoutExtension(nombreArchivo)) },
            "csv" => LeerExcel(ms, csv: true),
            _ => LeerExcel(ms, csv: false)
        };
    }

    // ------------------------------------------------------------------ Excel / CSV

    private static List<HojaCruda> LeerExcel(Stream s, bool csv)
    {
        var cfg = new ExcelReaderConfiguration
        {
            FallbackEncoding = Encoding.GetEncoding(1252),
            AutodetectSeparators = new[] { ',', ';', '\t', '|' }
        };

        using var reader = csv
            ? ExcelReaderFactory.CreateCsvReader(s, cfg)
            : ExcelReaderFactory.CreateReader(s, cfg);

        var hojas = new List<HojaCruda>();
        do
        {
            var hoja = new HojaCruda { Nombre = string.IsNullOrWhiteSpace(reader.Name) ? "Hoja" : reader.Name };
            var vaciasSeguidas = 0;
            var total = 0;

            while (reader.Read())
            {
                if (++total > MaxFilas) break;
                var n = reader.FieldCount;
                var fila = new object?[n];
                var algo = false;
                for (var i = 0; i < n; i++)
                {
                    var v = reader.GetValue(i);
                    switch (v)
                    {
                        case null: break;
                        case string str:
                            var t = NumeroLista.Texto(str);
                            if (t != null) { fila[i] = t; algo = true; }
                            break;
                        case double d: fila[i] = d; algo = true; break;
                        case int iv: fila[i] = (double)iv; algo = true; break;
                        case long lv: fila[i] = (double)lv; algo = true; break;
                        case decimal mv: fila[i] = (double)mv; algo = true; break;
                        case bool b: fila[i] = b ? "SI" : "NO"; algo = true; break;
                        case DateTime dt: fila[i] = dt.ToString("yyyy-MM-dd"); algo = true; break;
                        default:
                            var tx = NumeroLista.Texto(v);
                            if (tx != null) { fila[i] = tx; algo = true; }
                            break;
                    }
                }

                if (!algo)
                {
                    // Conservamos la fila vacÃ­a (los tÃ­tulos suelen estar separados por vacÃ­as) pero
                    // cortamos si hay miles de vacÃ­as seguidas (hojas con formato hasta la fila 1.048.576).
                    vaciasSeguidas++;
                    if (vaciasSeguidas > MaxFilasVaciasSeguidas) break;
                    if (vaciasSeguidas <= 3) hoja.Filas.Add(fila);
                    continue;
                }
                vaciasSeguidas = 0;
                hoja.Filas.Add(fila);
            }

            if (hoja.Filas.Any(f => f.Any(c => c != null)))
                hojas.Add(hoja);
        } while (reader.NextResult());

        return hojas;
    }

    // ------------------------------------------------------------------ PDF

    private sealed class CeldaPdf
    {
        public double X0, X1, Y;
        public string Texto = "";
        public double Alto;
    }

    private static HojaCruda LeerPdf(Stream s, string nombre)
    {
        var hoja = new HojaCruda { Nombre = string.IsNullOrWhiteSpace(nombre) ? "PDF" : nombre, EsPdf = true };

        using var doc = PdfDocument.Open(s);
        var paginas = new List<(double ancho, List<List<CeldaPdf>> lineas)>();

        foreach (var page in doc.GetPages())
        {
            var palabras = page.GetWords()
                .Where(w => !string.IsNullOrWhiteSpace(w.Text))
                .Where(w => w.Text.Trim() != "$")
                .ToList();
            if (palabras.Count == 0) continue;

            var ordenadas = palabras.OrderByDescending(w => w.BoundingBox.Centroid.Y).ToList();
            var lineasPalabras = new List<List<Word>>();
            double yLinea = double.NaN;
            foreach (var w in ordenadas)
            {
                var y = w.BoundingBox.Centroid.Y;
                var tol = Math.Max(2.0, 0.55 * w.BoundingBox.Height);
                if (lineasPalabras.Count > 0 && Math.Abs(yLinea - y) <= tol)
                    lineasPalabras[^1].Add(w);
                else
                {
                    lineasPalabras.Add(new List<Word> { w });
                    yLinea = y;
                }
            }

            var lineas = new List<List<CeldaPdf>>();
            foreach (var lp in lineasPalabras)
            {
                var ord = lp.OrderBy(w => w.BoundingBox.Left).ToList();
                var celdas = new List<CeldaPdf>();
                CeldaPdf? cur = null;
                Word? prev = null;
                foreach (var w in ord)
                {
                    var altura = Math.Max(prev?.BoundingBox.Height ?? 0, w.BoundingBox.Height);
                    var umbral = Math.Max(3.0, 0.8 * altura);
                    if (cur != null && prev != null && (w.BoundingBox.Left - prev.BoundingBox.Right) <= umbral)
                    {
                        cur.Texto += " " + w.Text;
                        cur.X1 = Math.Max(cur.X1, w.BoundingBox.Right);
                        cur.Alto = Math.Max(cur.Alto, w.BoundingBox.Height);
                    }
                    else
                    {
                        cur = new CeldaPdf
                        {
                            X0 = w.BoundingBox.Left,
                            X1 = w.BoundingBox.Right,
                            Y = w.BoundingBox.Centroid.Y,
                            Texto = w.Text,
                            Alto = w.BoundingBox.Height
                        };
                        celdas.Add(cur);
                    }
                    prev = w;
                }
                lineas.Add(celdas);
            }
            paginas.Add((page.Width, lineas));
        }

        if (paginas.Count == 0) return hoja;

        QuitarRepetidosDePagina(paginas);

        // ---- Bandas de columnas: proyecciÃ³n horizontal de todas las celdas del documento ----
        var bandas = CalcularBandas(paginas.SelectMany(p => p.lineas)
            .Select(l => l.Select(c => (c.X0, c.X1)).ToList()).ToList(), paginas.Max(p => p.ancho));
        if (bandas.Count == 0) bandas.Add((0, paginas.Max(p => p.ancho)));

        int BandaDe(CeldaPdf c)
        {
            var best = -1; var bestOv = 0.0;
            for (var i = 0; i < bandas.Count; i++)
            {
                var ov = Math.Min(c.X1, bandas[i].b) - Math.Max(c.X0, bandas[i].a);
                if (ov > bestOv) { bestOv = ov; best = i; }
            }
            if (best >= 0) return best;
            var cx = c.X0;
            for (var i = bandas.Count - 1; i >= 0; i--)
                if (bandas[i].a <= cx) return i;
            return 0;
        }

        foreach (var (_, lineas) in paginas)
            foreach (var l in lineas)
            {
                if (l.Count == 0) continue;
                var fila = new object?[bandas.Count];
                foreach (var c in l)
                {
                    var b = BandaDe(c);
                    var texto = c.Texto.Trim();
                    if (texto.Length == 0) continue;
                    var yaHay = fila[b] as string;
                    var valor = yaHay == null ? texto : yaHay + " " + texto;
                    fila[b] = valor;
                }
                if (fila.Any(x => x != null)) hoja.Filas.Add(fila);
            }

        // El cÃ³digo pegado a la descripciÃ³n ("430036001 AVENA GRUESA X 25 KG") se separa en su propia columna.
        SepararCodigoDeDescripcion(hoja);

        // Los textos numÃ©ricos del PDF ("$1.200,00") quedan como nÃºmero para que el detector los reconozca.
        foreach (var fila in hoja.Filas)
            for (var i = 0; i < fila.Length; i++)
                if (fila[i] is string tx && LooksPrecio(tx) && NumeroLista.TryParseTexto(tx, out var n))
                    fila[i] = (double)n;

        return hoja;
    }

    private static readonly Regex RxCodigoPegado = new(@"^(\d{4,}|[A-Z]{1,4}[-]?\d{3,})\s+(\S.*)$", RegexOptions.Compiled);
    private static readonly Regex RxEncCodigoPegado = new(@"^(c[oÃ³]d(?:igo|\.)?|sku|art[iÃ­]culo|art\.?)\s+([A-Za-zÃ-Ãº].*)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// Muchos PDFs imprimen "CÃ“DIGO DESCRIPCIÃ“N" con un solo espacio entre ambos y no se distinguen columnas.
    /// Si la mayorÃ­a de las celdas de una columna empiezan con un cÃ³digo numÃ©rico seguido de texto,
    /// se parte esa columna en dos (cÃ³digo | descripciÃ³n).
    /// </summary>
    private static void SepararCodigoDeDescripcion(HojaCruda hoja)
    {
        var filas = hoja.Filas;
        if (filas.Count == 0) return;
        var cols = filas.Max(f => f.Length);

        for (var c = cols - 1; c >= 0; c--)
        {
            int total = 0, conCodigo = 0;
            foreach (var f in filas)
            {
                if (c >= f.Length || f[c] is not string s || !s.Any(char.IsLetter)) continue;
                total++;
                if (RxCodigoPegado.IsMatch(s.Trim())) conCodigo++;
            }
            if (total < 3 || conCodigo < total * 0.5 || conCodigo < 3) continue;

            // La columna ya tiene otra a la izquierda solo con cÃ³digos: no hace falta partir.
            for (var i = 0; i < filas.Count; i++)
            {
                var f = filas[i];
                var nueva = new object?[f.Length + 1];
                for (var k = 0; k < c; k++) nueva[k] = f[k];
                for (var k = c + 1; k < f.Length; k++) nueva[k + 1] = f[k];

                var orig = c < f.Length ? f[c] as string : null;
                if (orig != null)
                {
                    var t = orig.Trim();
                    var m = RxCodigoPegado.Match(t);
                    var h = RxEncCodigoPegado.Match(t);
                    if (m.Success) { nueva[c] = m.Groups[1].Value; nueva[c + 1] = m.Groups[2].Value; }
                    else if (h.Success && !t.Any(char.IsDigit)) { nueva[c] = h.Groups[1].Value; nueva[c + 1] = h.Groups[2].Value; }
                    else nueva[c + 1] = orig;
                }
                else if (c < f.Length) nueva[c + 1] = f[c];
                filas[i] = nueva;
            }
        }
    }

    /// <summary>Quita encabezados/pies que se repiten en cada pÃ¡gina (fecha, "Lista de precios", "file:///...", "1/5").</summary>
    private static void QuitarRepetidosDePagina(List<(double ancho, List<List<CeldaPdf>> lineas)> paginas)
    {
        static string Clave(List<CeldaPdf> l) =>
            Regex.Replace(string.Join(" ", l.Select(c => c.Texto)).ToLowerInvariant(), @"\d+", "#").Trim();

        static bool Basura(string t) =>
            t.Contains("file:///") || t.StartsWith("http") || Regex.IsMatch(t, @"^#\s*/\s*#$|^p[aÃ¡]g(ina)?\.?\s*#(\s*(de|/)\s*#)?$");

        var cuentas = new Dictionary<string, int>();
        foreach (var (_, lineas) in paginas)
        {
            var claves = new HashSet<string>();
            foreach (var l in lineas.Take(2).Concat(lineas.Skip(Math.Max(2, lineas.Count - 3))))
                claves.Add(Clave(l));
            foreach (var k in claves) cuentas[k] = cuentas.TryGetValue(k, out var n) ? n + 1 : 1;
        }

        foreach (var (_, lineas) in paginas)
        {
            var borde = new HashSet<List<CeldaPdf>>(lineas.Take(2).Concat(lineas.Skip(Math.Max(2, lineas.Count - 3))));
            lineas.RemoveAll(l =>
            {
                var k = Clave(l);
                if (Basura(k)) return true;
                // Solo líneas de 1-2 celdas (título/fecha/pie de página): los encabezados de columnas y las
                // filas de datos (3+ celdas) nunca se tocan, aunque se parezcan entre páginas.
                var conPrecio = l.Any(c => Regex.IsMatch(c.Texto, @"\d[.,]\d{2}\s*$"));
                return paginas.Count >= 2 && l.Count <= 2 && !conPrecio && borde.Contains(l) && k.Length > 0
                    && cuentas.TryGetValue(k, out var n) && n >= 2;
            });
        }
    }

    /// <summary>Evita convertir cÃ³digos con ceros a la izquierda ("0012") y textos mixtos.</summary>
    private static bool LooksPrecio(string tx)
    {
        var t = tx.Trim();
        if (t.Length > 1 && t[0] == '0' && t.All(char.IsDigit)) return false;
        return true;
    }

    /// <summary>
    /// Columnas por "carriles libres": franjas verticales donde (casi) ninguna lÃ­nea tiene texto.
    /// Tolera tÃ­tulos y pies que cruzan varias columnas (cubren un % bajo de las lÃ­neas).
    /// </summary>
    private static List<(double a, double b)> CalcularBandas(List<List<(double x0, double x1)>> lineas, double anchoMax)
    {
        const double res = 1.0;                       // pt por bin
        var bins = (int)Math.Ceiling(anchoMax / res) + 2;
        var cobertura = new int[bins];
        var total = 0;

        foreach (var l in lineas)
        {
            if (l.Count == 0) continue;
            total++;
            var marca = new bool[bins];
            foreach (var (x0, x1) in l)
            {
                var a = Math.Max(0, (int)Math.Floor(x0 / res));
                var b = Math.Min(bins - 1, (int)Math.Ceiling(x1 / res));
                for (var i = a; i <= b; i++) marca[i] = true;
            }
            for (var i = 0; i < bins; i++) if (marca[i]) cobertura[i]++;
        }
        if (total == 0) return new List<(double, double)>();

        var umbral = Math.Max(1, (int)Math.Floor(total * 0.04));
        var resultado = new List<(double a, double b)>();
        var inicio = -1;
        for (var i = 0; i <= bins; i++)
        {
            var ocupado = i < bins && cobertura[i] > umbral;
            if (ocupado && inicio < 0) inicio = i;
            if (!ocupado && inicio >= 0)
            {
                // Un carril libre de menos de 3 pt no separa columnas (es un espacio entre palabras).
                var finBand = i - 1;
                var j = i;
                while (j < bins && cobertura[j] <= umbral) j++;
                var anchoCarril = j - i;
                if (j < bins && anchoCarril < 3)
                {
                    i = j - 1;
                    continue;
                }
                resultado.Add((inicio * res, (finBand + 1) * res));
                inicio = -1;
            }
        }
        return resultado;
    }
}
