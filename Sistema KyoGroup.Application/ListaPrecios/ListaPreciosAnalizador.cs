namespace SistemaKyoGroup.Application.ListaPrecios;

public sealed record ProveedorRef(int Id, string Nombre, string? Apodo, string? Fantasia);

/// <summary>Orquesta lectura + detección + sugerencia de proveedor para un archivo.</summary>
public static class ListaPreciosAnalizador
{
    public static ArchivoAnalizado Analizar(Stream contenido, string nombreArchivo, long bytes, IReadOnlyList<ProveedorRef> proveedores)
    {
        var res = new ArchivoAnalizado
        {
            Archivo = nombreArchivo,
            Tipo = ListaPreciosReader.TipoPorNombre(nombreArchivo),
            Bytes = bytes
        };

        var hojas = ListaPreciosReader.Leer(contenido, nombreArchivo);
        if (hojas.Count == 0)
        {
            res.Avisos.Add("El archivo no tiene datos legibles.");
            return res;
        }

        res.Tablas = ListaPreciosDetector.Detectar(hojas, res.Avisos, res.TextosCabecera);

        if (res.Tipo == "pdf" && res.Tablas.Count == 0)
            res.Avisos.Add("No se pudo reconocer una tabla en el PDF (¿es un escaneo/imagen?). Probá con la versión Excel.");

        foreach (var t in res.Tablas.Where(t => t.Inferida))
            res.Avisos.Add($"«{t.Titulo}»: sin encabezados claros, revisá el mapeo de columnas.");
        foreach (var t in res.Tablas.Where(t => t.RequiereRevision && !t.Inferida))
            res.Avisos.Add($"«{t.Titulo}»: el mapeo de columnas requiere confirmación (nombre del producto y precio).");

        var sug = SugerirProveedores(nombreArchivo, res.TextosCabecera, proveedores);
        res.ProveedorSugerido = sug.Principal;
        res.Sugerencias = sug.Lista;
        return res;
    }

    /// <summary>Compara nombre del archivo y textos de cabecera contra nombre/apodo/fantasía de los proveedores.</summary>
    public static ProveedorSugerido? SugerirProveedor(string nombreArchivo, IEnumerable<string> textosCabecera, IReadOnlyList<ProveedorRef> proveedores)
        => SugerirProveedores(nombreArchivo, textosCabecera, proveedores, 1).Principal;

    /// <summary>
    /// Devuelve la sugerencia principal (regla de siempre: nombre del archivo y, si es débil, encabezados)
    /// y hasta <paramref name="max"/> proveedores distintos ordenados por puntaje para elegir a mano.
    /// </summary>
    public static ResultadoSugerencias SugerirProveedores(string nombreArchivo, IEnumerable<string> textosCabecera, IReadOnlyList<ProveedorRef> proveedores, int max = 5)
    {
        if (proveedores.Count == 0) return new ResultadoSugerencias(null, new List<ProveedorSugerido>());

        // Etapa 1: nombre / apodo del proveedor.
        // Etapa 2: fantasía (cuando la etapa 1 no encuentra una coincidencia sólida).
        var docsProv = new List<DocProducto>();
        var docsFant = new List<DocProducto>();
        foreach (var p in proveedores)
        {
            foreach (var n in new[] { p.Nombre, p.Apodo }.Where(x => !string.IsNullOrWhiteSpace(x)))
                docsProv.Add(new DocProducto { Id = p.Id, Texto = n!, Origen = "proveedor" });
            if (!string.IsNullOrWhiteSpace(p.Fantasia))
                docsFant.Add(new DocProducto { Id = p.Id, Texto = p.Fantasia!, Origen = "fantasia" });
        }
        var indice = new IndiceProductos(docsProv);
        // La rareza de cada palabra se calcula con TODOS los nombres (así "distribuidora" sigue pesando poco);
        // de los resultados solo se usan los proveedores donde la fantasía es el mejor nombre que coincide.
        var indiceTodos = new IndiceProductos(docsProv.Concat(docsFant));
        var porPalabras = new FantasiaPorPalabras(proveedores);
        var textos = textosCabecera.Take(14).ToList();

        var archivo = LimpiarNombreArchivo(nombreArchivo);

        List<CandidatoProducto> BuscarFantasia(string texto, int top, int min)
            => indiceTodos.Buscar(texto, null, top + 8, min).Where(c => c.Origen == "fantasia").Take(top).ToList();

        // Regla de siempre: nombre del archivo y, si la coincidencia es débil, encabezados.
        (CandidatoProducto? C, string Fuente) MejorCoincidencia(bool fantasia)
        {
            List<CandidatoProducto> BuscarEn(string texto, int min)
            {
                if (!fantasia) return indice.Buscar(texto, null, 1, min);
                var l = BuscarFantasia(texto, 1, min);
                l.AddRange(porPalabras.Buscar(texto, min));
                return l.OrderByDescending(x => x.Score).ToList();
            }

            var m = BuscarEn(archivo, 55).FirstOrDefault();
            var f = "nombre del archivo";
            if (m == null || m.Score < 75)
            {
                foreach (var t in textos)
                {
                    var cand = BuscarEn(t, 70).FirstOrDefault();
                    if (cand != null && (m == null || cand.Score > m.Score))
                    {
                        m = cand;
                        f = "encabezado del archivo";
                    }
                }
            }
            return (m, f);
        }

        var (mejor, fuente) = MejorCoincidencia(false);
        if (mejor == null || mejor.Score < 75)
        {
            var porFantasia = MejorCoincidencia(true);
            if (porFantasia.C != null && (mejor == null || porFantasia.C.Score > mejor.Score))
                (mejor, fuente) = porFantasia;
        }

        var principal = mejor != null ? ComoSugerencia(mejor, fuente, proveedores) : null;

        // Todas las opciones: mejor puntaje por proveedor entre nombre del archivo y encabezados.
        var porProveedor = new Dictionary<int, (CandidatoProducto C, string Fuente)>();
        void Sumar(IEnumerable<CandidatoProducto> cs, string origen)
        {
            foreach (var c in cs)
                if (!porProveedor.TryGetValue(c.Id, out var ex) || c.Score > ex.C.Score)
                    porProveedor[c.Id] = (c, origen);
        }
        var topArchivo = Math.Max(max * 2, 6);
        Sumar(indice.Buscar(archivo, null, topArchivo, 40), "nombre del archivo");
        Sumar(BuscarFantasia(archivo, topArchivo, 40), "nombre del archivo");
        Sumar(porPalabras.Buscar(archivo, 60), "nombre del archivo");
        foreach (var t in textos)
        {
            Sumar(indice.Buscar(t, null, 3, 55), "encabezado del archivo");
            Sumar(BuscarFantasia(t, 3, 55), "encabezado del archivo");
            Sumar(porPalabras.Buscar(t, 60), "encabezado del archivo");
        }

        var lista = new List<ProveedorSugerido>();
        if (principal != null) lista.Add(principal);
        foreach (var (_, (c, origen)) in porProveedor.OrderByDescending(kv => kv.Value.C.Score).ThenBy(kv => kv.Value.C.Texto.Length))
        {
            if (lista.Count >= max) break;
            if (lista.Any(s => s.Id == c.Id)) continue;
            var sug = ComoSugerencia(c, origen, proveedores);
            if (sug != null) lista.Add(sug);
        }

        return new ResultadoSugerencias(principal, lista);
    }

    private static ProveedorSugerido? ComoSugerencia(CandidatoProducto c, string fuente, IReadOnlyList<ProveedorRef> proveedores)
    {
        var prov = proveedores.FirstOrDefault(p => p.Id == c.Id);
        if (prov == null) return null;
        return new ProveedorSugerido
        {
            Id = prov.Id,
            Nombre = prov.Nombre,
            Score = c.Score,
            Motivo = c.Origen == "fantasia"
                ? $"Coincide con la fantasía «{c.Texto}» ({fuente})"
                : $"Parecido a «{c.Texto}» ({fuente})"
        };
    }

    /// <summary>
    /// Coincidencia por palabra completa entre un texto y la fantasía de cada proveedor
    /// (ej.: la fantasía "Delico" dentro de "DELICO ON GASTRO SELECCION"). Solo cuenta si la palabra
    /// es distintiva, es decir, no aparece en los nombres de muchos proveedores.
    /// </summary>
    private sealed class FantasiaPorPalabras
    {
        private readonly List<(int Id, string Texto, string[] Tokens)> _fantasias = new();
        private readonly Dictionary<string, int> _df = new(StringComparer.Ordinal);

        public FantasiaPorPalabras(IReadOnlyList<ProveedorRef> proveedores)
        {
            foreach (var p in proveedores)
            {
                var todos = new HashSet<string>(StringComparer.Ordinal);
                foreach (var n in new[] { p.Nombre, p.Apodo, p.Fantasia })
                    foreach (var t in TextoProducto.Tokens(n)) todos.Add(t);
                foreach (var t in todos) _df[t] = _df.TryGetValue(t, out var d) ? d + 1 : 1;

                if (string.IsNullOrWhiteSpace(p.Fantasia)) continue;
                var tokens = TextoProducto.Tokens(p.Fantasia).Distinct().ToArray();
                if (tokens.Length > 0) _fantasias.Add((p.Id, p.Fantasia!, tokens));
            }
        }

        private bool Distintiva(string token, int maxProveedores) => _df.TryGetValue(token, out var d) && d <= maxProveedores;

        public List<CandidatoProducto> Buscar(string texto, int minScore)
        {
            var res = new List<CandidatoProducto>();
            var palabras = new HashSet<string>(TextoProducto.Tokens(texto), StringComparer.Ordinal);
            if (palabras.Count == 0) return res;

            foreach (var (id, fantasia, tokens) in _fantasias)
            {
                var coinciden = tokens.Where(palabras.Contains).ToList();
                if (coinciden.Count == 0) continue;

                var todas = coinciden.Count == tokens.Length;
                var distintiva = coinciden.Any(t => (t.Length >= 4 && Distintiva(t, 3)) || (todas && t.Length >= 3 && Distintiva(t, 2)));
                if (!distintiva) continue;

                var score = todas ? 95 : 60 + (int)Math.Round(30.0 * coinciden.Count / tokens.Length);
                if (score < minScore) continue;

                res.Add(new CandidatoProducto
                {
                    Id = id,
                    Score = score,
                    Texto = fantasia,
                    Origen = "fantasia",
                    Motivo = $"la fantasía «{fantasia}» aparece en el texto"
                });
            }
            return res;
        }
    }

    /// <summary>"LISTA DE PRECIOS 12-05 HORACIO CASTRO (1).xlsx" → "horacio castro".</summary>
    public static string LimpiarNombreArchivo(string nombre)
    {
        var t = Path.GetFileNameWithoutExtension(nombre ?? "");
        t = System.Text.RegularExpressions.Regex.Replace(t, @"\(\d+\)", " ");
        t = System.Text.RegularExpressions.Regex.Replace(t, @"#\s*\d+", " ");
        t = System.Text.RegularExpressions.Regex.Replace(t, @"\b\d{1,4}([-/.]\d{1,4})*\b", " ");
        t = System.Text.RegularExpressions.Regex.Replace(t,
            @"\b(lista|listas|de|precios?|actualizada?|mayorista|oct(ubre)?|nov(iembre)?|dic(iembre)?|ene(ro)?|feb(rero)?|mar(zo)?|abr(il)?|may(o)?|jun(io)?|jul(io)?|ago(sto)?|sep(tiembre)?|copia|nuevo|final|v\d+)\b",
            " ", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return System.Text.RegularExpressions.Regex.Replace(t.Replace('_', ' ').Replace('-', ' '), @"\s+", " ").Trim();
    }
}
