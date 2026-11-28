using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SistemaKyoGroup.Application.ListaPrecios;

/// <summary>Medida extraída de un texto ("x 5 lt" → 5000 ml). Dim: "ml", "g", "un", "cm".</summary>
public readonly record struct Medida(string Dim, decimal Valor);

/// <summary>Normalización de textos de producto: sin tildes, unidades canónicas, tokens sin ruido.</summary>
public static class TextoProducto
{
    private static readonly HashSet<string> Stop = new(StringComparer.Ordinal)
    {
        "de","del","la","el","los","las","y","e","o","con","sin","para","por","en","a","al","x","un","una","uno",
        "apto","aptos","celiaco","celiacos","celiaca","celiacas","env","envase","frasco","lata","latas","sachet","sachets",
        "bolsa","bolsas","caja","cajas","pack","packs","bidon","bag","box","doypack","blister","blisters","bt","bot",
        "botella","botellas","pet","bulto","bultos","unidad","unidades","unid","un","u","kg","kgs","gr","grs","lt","lts",
        "ml","cc","art","cod","pvc","tipo","marca","s","iva"
    };

    private static readonly Regex RxMedida = new(
        @"(?<![\w.])(\d+(?:\.\d+)?)\s*(kilos?|kgs?|k|gramos?|grs?|g|litros?|lts?|l|ml|cc|cm3|cm|mts?|mt|un|u|unid|unidades|unidad)(?![a-z])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex RxNoAlfaNum = new(@"[^a-z0-9\s.]", RegexOptions.Compiled);
    private static readonly Regex RxPuntoSuelto = new(@"(?<!\d)\.|\.(?!\d)", RegexOptions.Compiled);
    private static readonly Regex RxEspacios = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex RxDecimalComa = new(@"(?<=\d),(?=\d)", RegexOptions.Compiled);
    private static readonly Regex RxPegado = new(@"(?<=\d)(?=[a-z])|(?<=[a-z])(?=\d)", RegexOptions.Compiled);

    public static string SinTildes(string? s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        var d = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var c in d)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Minúsculas, sin tildes ni puntuación, un espacio entre palabras. Conserva el punto decimal.</summary>
    public static string Limpiar(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return string.Empty;
        var t = SinTildes(s).ToLowerInvariant().Replace('\u00A0', ' ');
        t = RxDecimalComa.Replace(t, ".");
        t = t.Replace("%", " pct ");
        t = RxNoAlfaNum.Replace(t, " ");
        t = RxPuntoSuelto.Replace(t, " ");
        t = RxPegado.Replace(t, " ");
        return RxEspacios.Replace(t, " ").Trim();
    }

    /// <summary>Clave para comparar códigos/SKU: solo letras y dígitos en minúscula.</summary>
    public static string ClaveCodigo(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return string.Empty;
        var sb = new StringBuilder();
        foreach (var c in SinTildes(s).ToLowerInvariant())
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString();
    }

    /// <summary>Clave para detectar "la misma" descripción aunque cambie el orden de espacios/mayúsculas.</summary>
    public static string ClaveDescripcion(string? s) => Limpiar(s);

    /// <summary>
    /// Junta descripción + presentación para buscar/vincular, sin duplicar si la presentación
    /// ya está escrita en el nombre (p. ej. "Aceite 5 lt" + "5 lt").
    /// </summary>
    public static string Combinar(string? descripcion, string? presentacion)
    {
        var d = (descripcion ?? "").Replace('\u00A0', ' ').Trim();
        d = Regex.Replace(d, @"\s+", " ");
        var p = (presentacion ?? "").Replace('\u00A0', ' ').Trim();
        p = Regex.Replace(p, @"\s+", " ");
        if (p.Length == 0) return d;
        if (d.Length == 0) return p;
        if (d.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0) return d;
        return (d + " " + p).Trim();
    }

    /// <summary>
    /// Arma la descripción a persistir (máx. <paramref name="max"/>): si hay presentación, se prioriza
    /// conservarla al recortar (el nombre puede acortarse antes que el formato/envase).
    /// </summary>
    public static string ComponerParaGuardar(string? descripcion, string? presentacion, int max = 150)
    {
        if (max < 1) return string.Empty;
        var d = (descripcion ?? "").Replace('\u00A0', ' ').Trim();
        d = Regex.Replace(d, @"\s+", " ");
        var p = (presentacion ?? "").Replace('\u00A0', ' ').Trim();
        p = Regex.Replace(p, @"\s+", " ");
        if (p.Length == 0) return d.Length <= max ? d : d[..max].TrimEnd();
        if (p.Length > max) p = p[..max].TrimEnd();
        if (d.Length == 0) return p;
        if (d.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0)
            return d.Length <= max ? d : d[..max].TrimEnd();

        var sep = " ";
        var room = max - p.Length - sep.Length;
        if (room < 1) return p;
        if (d.Length > room) d = d[..room].TrimEnd();
        return (d + sep + p).Trim();
    }

    public static List<Medida> ExtraerMedidas(string? s)
    {
        var res = new List<Medida>();
        var t = Limpiar(s);
        if (t.Length == 0) return res;
        foreach (Match m in RxMedida.Matches(t))
        {
            if (!decimal.TryParse(m.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) || v <= 0)
                continue;
            var u = m.Groups[2].Value;
            switch (u)
            {
                case "kg": case "kgs": case "k": case "kilo": case "kilos":
                    res.Add(new Medida("g", v * 1000m)); break;
                case "g": case "gr": case "grs": case "gramo": case "gramos":
                    res.Add(new Medida("g", v)); break;
                case "l": case "lt": case "lts": case "litro": case "litros":
                    res.Add(new Medida("ml", v * 1000m)); break;
                case "ml": case "cc": case "cm3":
                    res.Add(new Medida("ml", v)); break;
                case "cm":
                    res.Add(new Medida("cm", v)); break;
                case "mt": case "mts":
                    res.Add(new Medida("cm", v * 100m)); break;
                default:
                    res.Add(new Medida("un", v)); break;
            }
        }
        return res;
    }

    /// <summary>Palabras relevantes (sin medidas, sin ruido, singularizadas).</summary>
    public static List<string> Tokens(string? s)
    {
        var t = Limpiar(s);
        var res = new List<string>();
        if (t.Length == 0) return res;
        t = RxMedida.Replace(t, " ");
        t = RxEspacios.Replace(t, " ").Trim();
        foreach (var raw in t.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var w = raw.Trim('.');
            if (w.Length == 0) continue;
            if (Stop.Contains(w)) continue;
            // números sueltos (000, 0000) se conservan: distinguen harinas, etc.
            if (w.Length > 3 && w.EndsWith('s') && !w.EndsWith("ss")) w = w[..^1];
            if (w.Length == 1 && !char.IsDigit(w[0])) continue;
            res.Add(w);
        }
        return res;
    }
}

/// <summary>Documento indexable: un texto asociado a un Id (insumo, proveedor, ...).</summary>
public sealed class DocProducto
{
    public int Id { get; set; }
    public string? Codigo { get; set; }
    public string Texto { get; set; } = "";
    /// <summary>"catalogo" o "alias" (descripción de un ítem de lista ya vinculado).</summary>
    public string Origen { get; set; } = "catalogo";
    public string? OrigenDetalle { get; set; }

    internal string[] Tokens = Array.Empty<string>();
    internal List<Medida> Medidas = new();
    internal string ClaveCodigo = "";
}

public sealed class CandidatoProducto
{
    public int Id { get; set; }
    public int Score { get; set; }
    public string Texto { get; set; } = "";
    public string? Codigo { get; set; }
    public string Motivo { get; set; } = "";
    public string Origen { get; set; } = "catalogo";
    public string? OrigenDetalle { get; set; }
}

/// <summary>
/// Índice invertido + puntaje de similitud (Dice ponderado por rareza + contención + factor de medidas).
/// </summary>
public sealed class IndiceProductos
{
    private readonly List<DocProducto> _docs = new();
    private readonly Dictionary<string, List<int>> _porToken = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<int>> _porPrefijo = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<int>> _porCodigo = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _df = new(StringComparer.Ordinal);

    public int Cantidad => _docs.Count;

    public IndiceProductos(IEnumerable<DocProducto> docs)
    {
        foreach (var d in docs)
        {
            d.Tokens = TextoProducto.Tokens(d.Texto).Distinct().ToArray();
            d.Medidas = TextoProducto.ExtraerMedidas(d.Texto);
            d.ClaveCodigo = TextoProducto.ClaveCodigo(d.Codigo);
            if (d.Tokens.Length == 0 && d.ClaveCodigo.Length == 0) continue;

            var idx = _docs.Count;
            _docs.Add(d);

            foreach (var t in d.Tokens)
            {
                Agregar(_porToken, t, idx);
                if (t.Length >= 4) Agregar(_porPrefijo, t[..4], idx);
                _df[t] = _df.TryGetValue(t, out var c) ? c + 1 : 1;
            }
            if (d.ClaveCodigo.Length >= 3) Agregar(_porCodigo, d.ClaveCodigo, idx);
        }
    }

    private static void Agregar(Dictionary<string, List<int>> map, string key, int idx)
    {
        if (!map.TryGetValue(key, out var l)) map[key] = l = new List<int>();
        l.Add(idx);
    }

    private double Peso(string token)
    {
        var df = _df.TryGetValue(token, out var c) ? c : 0;
        return Math.Log(1.0 + (_docs.Count + 1.0) / (1.0 + df)) + 0.15;
    }

    private static int Levenshtein(string a, string b, int max)
    {
        if (Math.Abs(a.Length - b.Length) > max) return max + 1;
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) prev[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            var minRow = cur[0];
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                if (cur[j] < minRow) minRow = cur[j];
            }
            if (minRow > max) return max + 1;
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }

    /// <summary>Similitud 0..1 entre dos tokens.</summary>
    private static double SimToken(string a, string b)
    {
        if (a == b) return 1.0;
        var min = Math.Min(a.Length, b.Length);
        var max = Math.Max(a.Length, b.Length);
        if (min >= 4 && (a.StartsWith(b, StringComparison.Ordinal) || b.StartsWith(a, StringComparison.Ordinal)) && (double)min / max >= 0.55)
            return 0.82;
        // números: deben coincidir exactamente
        if (char.IsDigit(a[0]) || char.IsDigit(b[0])) return 0;
        if (min >= 5)
        {
            var d = Levenshtein(a, b, 2);
            if (d == 1) return 0.88;
            if (d == 2 && min >= 8) return 0.74;
        }
        return 0;
    }

    private double Puntuar(string[] tokQ, List<Medida> medQ, DocProducto doc, out string motivo)
    {
        motivo = "";
        if (tokQ.Length == 0 || doc.Tokens.Length == 0) return 0;

        var usados = new bool[doc.Tokens.Length];
        double sumaQ = 0, sumaD = 0, matchQ = 0, matchD = 0;
        var coinciden = new List<string>();

        foreach (var t in doc.Tokens) sumaD += Peso(t);

        foreach (var q in tokQ)
        {
            var wq = Peso(q);
            sumaQ += wq;
            var best = 0.0; var bestIdx = -1;
            for (var i = 0; i < doc.Tokens.Length; i++)
            {
                if (usados[i]) continue;
                var s = SimToken(q, doc.Tokens[i]);
                if (s > best) { best = s; bestIdx = i; if (s >= 1) break; }
            }
            if (bestIdx >= 0 && best > 0)
            {
                usados[bestIdx] = true;
                matchQ += wq * best;
                matchD += Peso(doc.Tokens[bestIdx]) * best;
                if (coinciden.Count < 4) coinciden.Add(q);
            }
        }

        if (matchQ <= 0) return 0;

        var dice = (matchQ + matchD) / (sumaQ + sumaD);
        // El catálogo suele ser más genérico que la lista del proveedor (que agrega marca/formato):
        // premiamos que las palabras del insumo estén contenidas en el texto del proveedor.
        var contenido = matchD / sumaD;
        var score = 0.62 * dice + 0.38 * contenido;

        // Medidas (tamaño): 5 lt ≠ 1 lt
        var mq = medQ.Where(m => m.Dim != "un").ToList();
        var md = doc.Medidas.Where(m => m.Dim != "un").ToList();
        if (mq.Count > 0 && md.Count > 0)
        {
            var coincide = mq.Any(a => md.Any(b => a.Dim == b.Dim &&
                Math.Abs(a.Valor - b.Valor) <= Math.Max(0.5m, a.Valor * 0.01m)));
            if (coincide) { score = Math.Min(1.0, score + 0.05); motivo = "mismo tamaño"; }
            else
            {
                var mismaDim = mq.Any(a => md.Any(b => a.Dim == b.Dim));
                score *= mismaDim ? 0.55 : 0.85;
                motivo = mismaDim ? "tamaño distinto" : "";
            }
        }
        else if (mq.Count > 0 || md.Count > 0)
        {
            score *= 0.93;
        }

        if (string.IsNullOrEmpty(motivo))
            motivo = "palabras en común: " + string.Join(", ", coinciden);
        else
            motivo = "palabras en común: " + string.Join(", ", coinciden) + " · " + motivo;

        return Math.Clamp(score, 0, 1);
    }

    /// <summary>Busca los mejores documentos (agrupados por Id) para un texto y un código opcional.</summary>
    public List<CandidatoProducto> Buscar(string texto, string? codigo, int top = 3, int minScore = 40)
    {
        var tokQ = TextoProducto.Tokens(texto).Distinct().ToArray();
        var medQ = TextoProducto.ExtraerMedidas(texto);
        var claveCod = TextoProducto.ClaveCodigo(codigo);

        var porId = new Dictionary<int, CandidatoProducto>();

        void Registrar(DocProducto d, double score01, string motivo)
        {
            var sc = (int)Math.Round(score01 * 100);
            if (sc < minScore) return;
            if (porId.TryGetValue(d.Id, out var ex) && ex.Score >= sc) return;
            porId[d.Id] = new CandidatoProducto
            {
                Id = d.Id,
                Score = sc,
                Texto = d.Texto,
                Codigo = d.Codigo,
                Motivo = motivo,
                Origen = d.Origen,
                OrigenDetalle = d.OrigenDetalle
            };
        }

        if (claveCod.Length >= 3 && _porCodigo.TryGetValue(claveCod, out var porCod))
            foreach (var i in porCod)
                Registrar(_docs[i], 1.0, "el código coincide");

        if (tokQ.Length > 0)
        {
            var hits = new Dictionary<int, int>();
            var tope = Math.Max(400, _docs.Count / 8);
            foreach (var t in tokQ)
            {
                if (_porToken.TryGetValue(t, out var l) && l.Count <= tope)
                    foreach (var i in l) hits[i] = hits.TryGetValue(i, out var h) ? h + 2 : 2;
                if (t.Length >= 4 && _porPrefijo.TryGetValue(t[..4], out var lp) && lp.Count <= tope)
                    foreach (var i in lp) hits[i] = hits.TryGetValue(i, out var h) ? h + 1 : 1;
            }

            foreach (var kv in hits.OrderByDescending(k => k.Value).Take(500))
            {
                var d = _docs[kv.Key];
                var s = Puntuar(tokQ, medQ, d, out var motivo);
                if (s > 0) Registrar(d, s, motivo);
            }
        }

        return porId.Values
            .OrderByDescending(c => c.Score)
            .ThenBy(c => c.Texto.Length)
            .Take(top)
            .ToList();
    }
}
