using System.Globalization;
using System.Text.RegularExpressions;

namespace SistemaKyoGroup.Application.ListaPrecios;

/// <summary>
/// Encuentra tablas de productos/precios dentro de una grilla cualquiera: encabezados en cualquier fila,
/// bloques lado a lado, secciones intercaladas, columnas de precio múltiples, descuentos en el título, etc.
/// </summary>
public static class ListaPreciosDetector
{
    // ------------------------------------------------------------------ vocabulario de encabezados

    private enum Cand { Ninguno, Ignorar, Codigo, Descripcion, Presentacion, Categoria, Precio, PrecioUnitario, Cantidad, Descuento, PrecioDescontado, AmbiguoCodDesc, AmbiguoUnidad }

    private sealed class Enc
    {
        public Cand Cand;
        public decimal? Pct;
        public string Norm = "";
    }

    private static readonly Dictionary<string, Enc> CacheEnc = new(StringComparer.Ordinal);
    private static readonly object LockEnc = new();

    private static readonly Regex RxDescFijo = new(@"(?:descuento|desc|dto|bonif\w*)\s*(?:del\s*)?(\d+(?:\.\d+)?)\s*pct", RegexOptions.Compiled);
    private static readonly Regex RxPctDesc = new(@"^(?:pct\s*)?(?:desc|descuento|dto|bonif\w*|descuentos?)(?:\s*pct)?$", RegexOptions.Compiled);
    private static readonly Regex RxCantidad = new(@"^(?:cant|cantidad|uxb|u x b|ux b|un x b\w*|unid\w* x b\w*|und x b\w*|unidades por \w+|u por \w+|pack|x caja|un x caja|x bulto|cant bulto|cantidad bulto|cantidad por bulto)$", RegexOptions.Compiled);
    private static readonly Regex RxCodigo = new(@"^(?:cod|codigo|cod art\w*|cod prod\w*|codigo art\w*|codigo prod\w*|cod interno|codigo interno|sku|ref|referencia|id|nro|numero|n|n°|art|cod\.?)$", RegexOptions.Compiled);
    private static readonly Regex RxAmbiguoCodDesc = new(@"^(?:articulo|articulos|item|items)$", RegexOptions.Compiled);
    private static readonly Regex RxDesc = new(@"^(?:descripcion|descripcion \w+|detalle|nombre|nombre \w+|producto|productos|denominacion|insumo|insumos|mercaderia|concepto|detalle producto|descripcion del producto|descripcion de articulo)$", RegexOptions.Compiled);
    private static readonly Regex RxPres = new(@"^(?:presentacion|presentac\w*|pres|formato|envase|contenido|medida|u m|um|unidad de medida|unidad medida|u medida|und medida|tamano|peso|cont|embalaje)$", RegexOptions.Compiled);
    private static readonly Regex RxCat = new(@"^(?:categoria|categorias|rubro|familia|linea|grupo|bodega|bodegas|seccion|tipo|clase|subrubro|sub rubro|marca|subfamilia|sub categoria|subcategoria)$", RegexOptions.Compiled);
    // Frase corta (hasta 5 palabras) que contiene una palabra típica de precio: evita confundir descripciones largas con encabezados.
    private static readonly Regex RxPrecio = new(@"^(?:\w+\s+){0,2}(?:precio|precios|prec|s iva|c iva|sin iva|con iva|neto|importe|costo|pvp|lista|valor|mayorista|final|total|bulto|caja|cajon)(?:\s+\w+){0,3}$", RegexOptions.Compiled);
    private static readonly Regex RxPrecioUnit = new(@"^(?:unidad|unidades|unitario|unit|precio unitario|precio unit|p unit|p unitario|punit|precio x unidad|precio por unidad|x unidad|por unidad|precio x u|pu)$", RegexOptions.Compiled);
    private static readonly Regex RxIgn = new(@"^(?:stock|fecha|obs\w*|vencimiento|ean|ean13|codigo de barras|cod barras|origen|disponible|comentarios?|iva|pct iva|alicuota|iva pct|variacion|var|pct var|diferencia|imagen|foto|marca)$", RegexOptions.Compiled);

    private static Enc ClasificarEncabezado(string? texto)
    {
        var key = texto ?? "";
        lock (LockEnc)
            if (CacheEnc.TryGetValue(key, out var hit)) return hit;

        var e = new Enc { Cand = Cand.Ninguno };
        var n = TextoProducto.Limpiar(texto);
        e.Norm = n;

        if (n.Length > 0 && n.Length <= 45 && n.Any(char.IsLetter))
        {
            if (n.Contains("anterior") || n.Contains("viejo") || n.Contains("previo")) e.Cand = Cand.Ignorar;
            else if (RxDescFijo.Match(n) is { Success: true } m &&
                     decimal.TryParse(m.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var pct))
            {
                e.Cand = Cand.PrecioDescontado; e.Pct = pct;
            }
            else if (RxPctDesc.IsMatch(n)) e.Cand = Cand.Descuento;
            else if (RxCantidad.IsMatch(n)) e.Cand = Cand.Cantidad;
            else if (RxCodigo.IsMatch(n)) e.Cand = Cand.Codigo;
            else if (RxAmbiguoCodDesc.IsMatch(n)) e.Cand = Cand.AmbiguoCodDesc;
            else if (RxDesc.IsMatch(n)) e.Cand = Cand.Descripcion;
            else if (RxPres.IsMatch(n)) e.Cand = Cand.Presentacion;
            else if (RxCat.IsMatch(n)) e.Cand = Cand.Categoria;
            else if (n is "unidad" or "un" or "uni" or "und" or "unid") e.Cand = Cand.AmbiguoUnidad;
            else if (RxPrecioUnit.IsMatch(n)) e.Cand = Cand.PrecioUnitario;
            else if (RxIgn.IsMatch(n)) e.Cand = Cand.Ignorar;
            else if (RxPrecio.IsMatch(n)) e.Cand = Cand.Precio;
            else if (n.StartsWith("descripcion") || n.StartsWith("nombre")) e.Cand = Cand.Descripcion;
        }

        lock (LockEnc)
        {
            if (CacheEnc.Count > 5000) CacheEnc.Clear();
            CacheEnc[key] = e;
        }
        return e;
    }

    // ------------------------------------------------------------------ helpers de celdas

    private static object? Celda(object?[] fila, int c) => c >= 0 && c < fila.Length ? fila[c] : null;

    private static bool EsTextoConLetras(object? v) =>
        v is string s && s.Any(char.IsLetter);

    private static bool EsNumero(object? v) => v switch
    {
        double => true,
        string s => NumeroLista.TryParseTexto(s, out _),
        _ => false
    };

    private static bool EsPrecioPositivo(object? v) => NumeroLista.TryParse(v, out var n) && n > 0;

    // ------------------------------------------------------------------ modelo interno

    private sealed class ColInfo
    {
        public int Col;
        public Cand Cand;
        public string Header = "";
        public decimal? Pct;
        public string Rol = RolColumna.Ignorar;
        public string? Seccion;
        public bool EsSeccionDesc;
    }

    private sealed class Grupo
    {
        public int FilaHeader;
        public List<ColInfo> Cols = new();
        public int Min, Max;
        public int FilaFin;   // exclusiva
        public string? SeccionInicial;
        public decimal? DescuentoFijo;
        public int LimiteDerecho = int.MaxValue;
    }

    // ------------------------------------------------------------------ API

    public static List<TablaDetectada> Detectar(IReadOnlyList<HojaCruda> hojas, List<string> avisos, List<string>? textosCabecera = null)
    {
        var salida = new List<TablaDetectada>();
        var contador = 0;

        foreach (var hoja in hojas)
        {
            var grupos = EncontrarGrupos(hoja);
            var tablasHoja = new List<TablaDetectada>();

            if (grupos.Count > 0)
            {
                // Cabecera para sugerir proveedor: textos antes del primer encabezado
                if (textosCabecera != null && textosCabecera.Count == 0)
                {
                    var primera = grupos.Min(g => g.FilaHeader);
                    for (var r = 0; r < primera && textosCabecera.Count < 14; r++)
                        foreach (var c in hoja.Filas[r])
                            if (EsTextoConLetras(c) && ((string)c!).Length is >= 4 and <= 80)
                                textosCabecera.Add((string)c!);
                }

                var porFirma = new Dictionary<string, TablaDetectada>(StringComparer.Ordinal);
                foreach (var g in grupos.OrderBy(g => g.FilaHeader).ThenBy(g => g.Min))
                {
                    var firma = Firma(g);
                    if (!porFirma.TryGetValue(firma, out var tabla))
                    {
                        tabla = NuevaTabla(hoja, g, ++contador);
                        porFirma[firma] = tabla;
                        tablasHoja.Add(tabla);
                    }
                    CargarFilas(hoja, g, tabla);
                }
            }
            else if (hoja.Filas.Count >= 3)
            {
                var t = Inferir(hoja, ++contador);
                if (t != null) tablasHoja.Add(t);
            }

            foreach (var t in tablasHoja)
            {
                if (t.Filas.Count == 0) continue;
                salida.Add(t);
            }
        }

        // Si una hoja tiene varias tablas, las distinguimos en el título.
        foreach (var grp in salida.GroupBy(t => t.Hoja).Where(g => g.Count() > 1))
        {
            var i = 1;
            foreach (var t in grp) t.Titulo = $"{t.Hoja} · tabla {i++}";
        }

        if (salida.Count == 0)
            avisos.Add("No se encontró ninguna tabla de precios en el archivo.");

        return salida;
    }

    // ------------------------------------------------------------------ búsqueda de encabezados

    private static List<Grupo> EncontrarGrupos(HojaCruda hoja)
    {
        var filas = hoja.Filas;
        var candidatos = new List<Grupo>();

        for (var r = 0; r < filas.Count; r++)
        {
            var fila = filas[r];
            var textos = 0;
            var numericas = new List<int>();
            for (var c = 0; c < fila.Length; c++)
            {
                if (EsTextoConLetras(fila[c])) textos++;
                else if (fila[c] != null && EsNumero(fila[c])) numericas.Add(c);
            }
            if (textos < 2) continue;

            var info = new List<ColInfo>();
            for (var c = 0; c < fila.Length; c++)
            {
                if (!EsTextoConLetras(fila[c])) continue;
                var texto = (string)fila[c]!;
                var enc = ClasificarEncabezado(texto);
                info.Add(new ColInfo { Col = c, Cand = enc.Cand, Header = texto, Pct = enc.Pct });
            }
            // Una fila de encabezados no tiene más de ~16 textos
            if (info.Count > 16) continue;

            // Si el renglón tiene números (ej.: datos de un bloque a la izquierda y encabezado de otro a la derecha),
            // los números actúan de separadores y cada tramo debe ser un encabezado "puro" (todo con rol).
            var tramos = new List<List<ColInfo>>();
            if (numericas.Count == 0) tramos.Add(info);
            else
            {
                var cur = new List<ColInfo>();
                foreach (var ci in info)
                {
                    var hayBarrera = cur.Count > 0 && numericas.Any(n => n > cur[^1].Col && n < ci.Col);
                    if (hayBarrera) { tramos.Add(cur); cur = new List<ColInfo>(); }
                    cur.Add(ci);
                }
                if (cur.Count > 0) tramos.Add(cur);
                tramos = tramos.Where(t =>
                    t.Count >= 2 &&
                    t.All(x => x.Cand != Cand.Ninguno) &&
                    t.Count(x => x.Cand is not Cand.Ignorar) >= 2).ToList();
            }

            var deLaFila = new List<Grupo>();
            foreach (var tramo in tramos)
            {
                var conRol = tramo.Count(i => i.Cand is not (Cand.Ninguno or Cand.Ignorar));
                if (conRol < 1) continue;
                var hayPrecio = tramo.Any(i => i.Cand is Cand.Precio or Cand.PrecioUnitario or Cand.PrecioDescontado or Cand.AmbiguoUnidad);
                if (!hayPrecio) continue;
                if (conRol < 2 && tramo.Count(i => i.Cand == Cand.Ninguno) < 1) continue;

                // Partimos en grupos si se repite codigo/descripcion (bloques lado a lado)
                foreach (var g in PartirEnGrupos(tramo))
                {
                    var gr = ArmarGrupo(hoja, r, g);
                    if (gr != null) deLaFila.Add(gr);
                }
            }
            deLaFila = deLaFila.OrderBy(x => x.Min).ToList();
            for (var i = 0; i < deLaFila.Count - 1; i++)
                deLaFila[i].LimiteDerecho = deLaFila[i + 1].Min - 1;
            candidatos.AddRange(deLaFila);
        }

        // Fase 1: fin provisorio (próximo candidato que pise las columnas) y validación con datos.
        AsignarFilaFin(candidatos, filas.Count);
        var validos = candidatos.Where(g => ValidarConDatos(hoja, g)).ToList();

        // Fase 2: fin definitivo considerando solo los encabezados válidos.
        AsignarFilaFin(validos, filas.Count);

        // Fase 3: bloques "hermanos" sin encabezado propio (la 2ª columna de una lista a doble columna
        // que repite el encabezado recién más abajo).
        validos.AddRange(ExtenderHaciaArriba(hoja, validos));
        return validos;
    }

    private static List<Grupo> ExtenderHaciaArriba(HojaCruda hoja, List<Grupo> validos)
    {
        var extra = new List<Grupo>();
        var filas = hoja.Filas;

        foreach (var g in validos)
        {
            var iDesc = g.Cols.FindIndex(c => c.Rol == RolColumna.Descripcion);
            var iPrecios = g.Cols.Select((c, i) => (c, i))
                .Where(x => x.c.Rol is RolColumna.Precio or RolColumna.PrecioUnitario).Select(x => x.i).ToList();
            if (iDesc < 0 || iPrecios.Count == 0) continue;

            bool Cubierta(int r) => validos.Any(o => !ReferenceEquals(o, g) &&
                o.Min <= g.Max && o.Max >= g.Min && o.FilaHeader <= r && r < o.FilaFin);

            var primera = -1; var cantidad = 0;
            for (var r = g.FilaHeader - 1; r >= 0; r--)
            {
                if (Cubierta(r)) break;
                var fila = filas[r];
                var vacia = true;
                foreach (var c in g.Cols) if (Celda(fila, c.Col) != null) { vacia = false; break; }
                if (vacia) continue;

                var desc = Celda(fila, g.Cols[iDesc].Col);
                var hayPrecio = iPrecios.Any(i => EsNumero(Celda(fila, g.Cols[i].Col)));
                if (EsTextoConLetras(desc) && hayPrecio) { primera = r; cantidad++; continue; }

                // Títulos de sección sueltos o filas sin precio: se toleran dentro del bloque
                var noVacias = g.Cols.Count(c => Celda(fila, c.Col) != null);
                if (noVacias <= 2 && primera >= 0) continue;
                if (primera < 0 && noVacias == 1) continue;
                break;
            }

            if (primera < 0 || cantidad < 3) continue;

            // Debe haber otro grupo "hermano" (misma estructura) para heredar la sección
            var hermano = validos
                .Where(o => !ReferenceEquals(o, g) && Firma(o) == Firma(g))
                .OrderBy(o => o.FilaHeader).FirstOrDefault();
            if (hermano == null) continue;

            var nuevo = new Grupo
            {
                FilaHeader = primera - 1,
                FilaFin = g.FilaHeader,
                Min = g.Min,
                Max = g.Max,
                Cols = g.Cols.Select(c => new ColInfo
                {
                    Col = c.Col, Cand = c.Cand, Header = c.Header, Pct = c.Pct, Rol = c.Rol,
                    EsSeccionDesc = c.EsSeccionDesc, Seccion = c.Seccion
                }).ToList(),
                DescuentoFijo = g.DescuentoFijo,
                SeccionInicial = hermano.SeccionInicial
            };
            if (nuevo.FilaHeader < -1) nuevo.FilaHeader = -1;
            extra.Add(nuevo);
        }
        return extra;
    }

    private static void AsignarFilaFin(List<Grupo> grupos, int totalFilas)
    {
        foreach (var g in grupos)
        {
            g.FilaFin = totalFilas;
            foreach (var o in grupos)
            {
                if (ReferenceEquals(o, g) || o.FilaHeader <= g.FilaHeader) continue;
                if (o.Min <= g.Max && o.Max >= g.Min && o.FilaHeader < g.FilaFin)
                    g.FilaFin = o.FilaHeader;
            }
        }
    }

    private static List<List<ColInfo>> PartirEnGrupos(List<ColInfo> info)
    {
        var res = new List<List<ColInfo>>();
        var cur = new List<ColInfo>();
        var tieneCod = false;
        var tieneDesc = false;

        foreach (var ci in info.OrderBy(i => i.Col))
        {
            var esCod = ci.Cand is Cand.Codigo or Cand.AmbiguoCodDesc;
            var esDesc = ci.Cand == Cand.Descripcion;
            // Un código o descripción que se repite empieza otro bloque
            var repite = (ci.Cand == Cand.Codigo && tieneCod) || (esDesc && tieneDesc);
            if (repite && cur.Count > 0)
            {
                res.Add(cur);
                cur = new List<ColInfo>();
                tieneCod = false; tieneDesc = false;
            }
            cur.Add(ci);
            if (esCod && ci.Cand == Cand.Codigo) tieneCod = true;
            if (esDesc) tieneDesc = true;
        }
        if (cur.Count > 0) res.Add(cur);
        return res;
    }

    private static Grupo? ArmarGrupo(HojaCruda hoja, int filaHeader, List<ColInfo> cols)
    {
        var g = new Grupo { FilaHeader = filaHeader };
        var roles = cols.Where(c => c.Cand is not (Cand.Ninguno or Cand.Ignorar)).ToList();
        if (roles.Count == 0) return null;
        if (!roles.Any(c => c.Cand is Cand.Precio or Cand.PrecioUnitario or Cand.PrecioDescontado or Cand.AmbiguoUnidad)) return null;

        g.Min = roles.Min(c => c.Col);
        g.Max = roles.Max(c => c.Col);

        // Texto "suelto" (sin rol) dentro o pegado al grupo → puede ser el nombre de la sección (= columna descripción)
        var tieneDescExplicita = roles.Any(c => c.Cand == Cand.Descripcion);
        var tieneAmbiguo = roles.Any(c => c.Cand == Cand.AmbiguoCodDesc);
        if (!tieneDescExplicita)
        {
            var sueltos = cols.Where(c => c.Cand == Cand.Ninguno && c.Col >= g.Min - 1 && c.Col <= g.Max).ToList();
            if (sueltos.Count > 0)
            {
                var s = sueltos.OrderBy(c => c.Col).First();
                s.Cand = Cand.Descripcion;
                s.EsSeccionDesc = true;
                s.Seccion = s.Header;
                g.SeccionInicial = s.Header;
                roles.Add(s);
                g.Min = Math.Min(g.Min, s.Col);
                g.Max = Math.Max(g.Max, s.Col);
            }
            else if (!tieneAmbiguo)
            {
                // sin descripción reconocible; se intentará resolver con datos (columna de texto más larga)
            }
        }

        // Resto de textos dentro del rango sin rol: columnas sin significado
        foreach (var c in cols.Where(c => c.Cand is Cand.Ninguno or Cand.Ignorar && c.Col >= g.Min && c.Col <= g.Max))
            if (!roles.Contains(c)) roles.Add(c);

        g.Cols = roles.OrderBy(c => c.Col).ToList();
        g.Min = g.Cols.Min(c => c.Col);
        g.Max = g.Cols.Max(c => c.Col);

        var fijo = g.Cols.FirstOrDefault(c => c.Cand == Cand.PrecioDescontado);
        if (fijo?.Pct != null) g.DescuentoFijo = fijo.Pct;

        // Título justo arriba (máx. 3 filas) dentro de las columnas del grupo
        if (g.SeccionInicial == null)
        {
            for (var rr = filaHeader - 1; rr >= Math.Max(0, filaHeader - 3); rr--)
            {
                var fila = hoja.Filas[rr];
                var enRango = new List<string>();
                var hayNumeros = false;
                for (var c = g.Min - 1; c <= g.Max + 1; c++)
                {
                    var v = Celda(fila, c);
                    if (v == null) continue;
                    if (EsNumero(v)) hayNumeros = true;
                    else if (v is string s && s.Length is >= 3 and <= 70) enRango.Add(s);
                }
                if (!hayNumeros && enRango.Count == 1)
                {
                    g.SeccionInicial = enRango[0].TrimEnd(':').Trim();
                    break;
                }
            }
        }

        return g;
    }

    private static bool ValidarConDatos(HojaCruda hoja, Grupo g)
    {
        // Resolver ambiguos con datos antes de validar
        ResolverRoles(hoja, g);

        var colDesc = g.Cols.FirstOrDefault(c => c.Rol == RolColumna.Descripcion);
        var colsPrecio = g.Cols.Where(c => c.Rol is RolColumna.Precio or RolColumna.PrecioUnitario).ToList();
        if (colDesc == null || colsPrecio.Count == 0) return false;

        var filas = hoja.Filas;
        var ok = 0; var vistas = 0;
        for (var r = g.FilaHeader + 1; r < g.FilaFin && vistas < 40; r++)
        {
            var fila = filas[r];
            var d = Celda(fila, colDesc.Col);
            if (!EsTextoConLetras(d)) continue;
            vistas++;
            if (colsPrecio.Any(c => EsPrecioPositivo(Celda(fila, c.Col)))) ok++;
        }
        return ok >= 2 || (ok >= 1 && vistas <= 3);
    }

    /// <summary>Convierte candidatos en roles definitivos, resolviendo ambigüedades con los datos de abajo.</summary>
    private static void ResolverRoles(HojaCruda hoja, Grupo g)
    {
        var filas = hoja.Filas;
        var tope = Math.Min(g.FilaFin, g.FilaHeader + 40);

        double RatioNumerico(int col)
        {
            int tot = 0, num = 0;
            for (var r = g.FilaHeader + 1; r < tope; r++)
            {
                var v = Celda(filas[r], col);
                if (v == null) continue;
                tot++;
                if (EsNumero(v)) num++;
            }
            return tot == 0 ? 0 : (double)num / tot;
        }

        bool PareceCodigo(int col)
        {
            int tot = 0, cod = 0;
            for (var r = g.FilaHeader + 1; r < tope; r++)
            {
                var v = NumeroLista.Texto(Celda(filas[r], col));
                if (v == null) continue;
                tot++;
                if (v.Length <= 16 && !v.Contains(' ') && v.Any(char.IsDigit)) cod++;
            }
            return tot >= 2 && (double)cod / tot >= 0.7;
        }

        var hayDescExplicita = g.Cols.Any(c => c.Cand == Cand.Descripcion);

        foreach (var c in g.Cols)
        {
            switch (c.Cand)
            {
                case Cand.AmbiguoCodDesc:
                    if (hayDescExplicita || PareceCodigo(c.Col)) c.Rol = RolColumna.Codigo;
                    else { c.Rol = RolColumna.Descripcion; hayDescExplicita = true; }
                    break;
                case Cand.AmbiguoUnidad:
                    c.Rol = RatioNumerico(c.Col) >= 0.6 ? RolColumna.PrecioUnitario : RolColumna.Presentacion;
                    break;
                case Cand.Codigo: c.Rol = RolColumna.Codigo; break;
                case Cand.Descripcion: c.Rol = RolColumna.Descripcion; break;
                case Cand.Presentacion: c.Rol = RolColumna.Presentacion; break;
                case Cand.Categoria: c.Rol = RolColumna.Categoria; break;
                case Cand.Precio: c.Rol = RolColumna.Precio; break;
                case Cand.PrecioUnitario: c.Rol = RatioNumerico(c.Col) >= 0.5 ? RolColumna.PrecioUnitario : RolColumna.Presentacion; break;
                case Cand.Cantidad: c.Rol = RolColumna.Cantidad; break;
                case Cand.Descuento: c.Rol = RolColumna.Descuento; break;
                default: c.Rol = RolColumna.Ignorar; break;   // Ninguno / Ignorar / PrecioDescontado
            }
        }

        // Si no hay descripción: la columna de texto más "larga" sin rol
        if (!g.Cols.Any(c => c.Rol == RolColumna.Descripcion))
        {
            ColInfo? mejor = null; double mejorLen = 0;
            foreach (var c in g.Cols.Where(c => c.Rol == RolColumna.Ignorar && c.Cand != Cand.PrecioDescontado))
            {
                double suma = 0; int n = 0;
                for (var r = g.FilaHeader + 1; r < tope; r++)
                {
                    var v = Celda(filas[r], c.Col);
                    if (v is string s && s.Any(char.IsLetter)) { suma += s.Length; n++; }
                }
                if (n >= 2 && suma / n > mejorLen) { mejorLen = suma / n; mejor = c; }
            }
            if (mejor != null) mejor.Rol = RolColumna.Descripcion;
        }

        // Precios: elegimos uno principal
        var precios = g.Cols.Where(c => c.Rol == RolColumna.Precio).ToList();
        if (precios.Count > 1)
        {
            var elegido = precios.OrderByDescending(c => PuntajePrecio(c.Header)).ThenBy(c => c.Col).First();
            foreach (var p in precios.Where(p => p != elegido)) p.Rol = RolColumna.Ignorar;
        }
        // Si solo hay precio descontado ("Descuento 10%") y no hay precio base, usamos esa columna como precio.
        if (!g.Cols.Any(c => c.Rol is RolColumna.Precio or RolColumna.PrecioUnitario))
        {
            var pd = g.Cols.FirstOrDefault(c => c.Cand == Cand.PrecioDescontado);
            if (pd != null) { pd.Rol = RolColumna.Precio; g.DescuentoFijo = null; }
        }

        // Una sola descripción / categoría / código
        foreach (var rol in new[] { RolColumna.Descripcion, RolColumna.Categoria, RolColumna.Codigo, RolColumna.Cantidad, RolColumna.Descuento, RolColumna.PrecioUnitario })
        {
            var l = g.Cols.Where(c => c.Rol == rol).ToList();
            foreach (var extra in l.Skip(1)) extra.Rol = RolColumna.Ignorar;
        }

        // Extensión a la derecha: columnas numéricas sin título (ej.: precio con IVA)
        var maxActual = g.Cols.Max(c => c.Col);
        for (var col = maxActual + 1; col <= maxActual + 2 && col <= g.LimiteDerecho; col++)
        {
            if (g.Cols.Any(c => c.Col == col)) continue;
            if (RatioNumerico(col) >= 0.5)
            {
                var ht = NumeroLista.Texto(Celda(filas[g.FilaHeader], col));
                g.Cols.Add(new ColInfo { Col = col, Cand = Cand.Ninguno, Header = ht ?? "(sin título)", Rol = RolColumna.Ignorar });
            }
            else break;
        }
        g.Cols = g.Cols.OrderBy(c => c.Col).ToList();
        g.Max = g.Cols.Max(c => c.Col);
    }

    private static int PuntajePrecio(string header)
    {
        var n = TextoProducto.Limpiar(header);
        var p = 1;
        if (Regex.IsMatch(n, @"\b(actual|nuevo|vigente|lista|neto|s iva|sin iva)\b")) p += 2;
        if (Regex.IsMatch(n, @"\b(c iva|con iva|final|publico|venta)\b")) p -= 3;
        if (Regex.IsMatch(n, @"\b(pvp)\b")) p -= 1;
        return p;
    }

    /// <summary>Dos bloques con la misma estructura (roles y descuento fijo) son la misma tabla aunque cambien los títulos.</summary>
    private static string Firma(Grupo g) =>
        string.Join("|", g.Cols.Select(c => c.Rol)) + "#" + (g.DescuentoFijo?.ToString("0.##", CultureInfo.InvariantCulture) ?? "");

    // ------------------------------------------------------------------ armado de tablas

    private static TablaDetectada NuevaTabla(HojaCruda hoja, Grupo g, int n)
    {
        var t = new TablaDetectada
        {
            Id = "t" + n,
            Hoja = hoja.Nombre,
            Titulo = hoja.Nombre,
            DescuentoFijo = g.DescuentoFijo
        };
        foreach (var c in g.Cols)
        {
            t.Encabezados.Add(c.EsSeccionDesc ? "Descripción" : c.Header);
            t.Roles.Add(c.Rol);
        }
        if (g.DescuentoFijo is > 0)
            t.Nota = $"El encabezado indica un descuento fijo de {g.DescuentoFijo.Value.ToString("0.##", CultureInfo.InvariantCulture)}%: se carga como % Desc sobre el precio base.";
        return t;
    }

    private static void CargarFilas(HojaCruda hoja, Grupo g, TablaDetectada tabla)
    {
        var filas = hoja.Filas;
        var iDesc = g.Cols.FindIndex(c => c.Rol == RolColumna.Descripcion);
        var iPrecios = g.Cols.Select((c, i) => (c, i))
            .Where(x => x.c.Rol is RolColumna.Precio or RolColumna.PrecioUnitario)
            .Select(x => x.i).ToList();
        var iCodigo = g.Cols.FindIndex(c => c.Rol == RolColumna.Codigo);

        string? seccionActual = g.SeccionInicial;

        int IdxSeccion(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return -1;
            var i = tabla.Secciones.IndexOf(s);
            if (i >= 0) return i;
            tabla.Secciones.Add(s);
            return tabla.Secciones.Count - 1;
        }

        for (var r = g.FilaHeader + 1; r < g.FilaFin; r++)
        {
            var src = filas[r];
            var slice = new object?[g.Cols.Count];
            var noVacias = 0;
            for (var i = 0; i < g.Cols.Count; i++)
            {
                var v = Celda(src, g.Cols[i].Col);
                slice[i] = v;
                if (v != null) noVacias++;
            }
            if (noVacias == 0) continue;

            var desc = iDesc >= 0 ? NumeroLista.Texto(slice[iDesc]) : null;
            var codigo = iCodigo >= 0 ? NumeroLista.Texto(slice[iCodigo]) : null;
            var tienePrecio = iPrecios.Any(i => EsNumero(slice[i]));

            // Fila de sección: un único texto, sin precio
            if (!tienePrecio && noVacias == 1)
            {
                var unico = slice.First(v => v != null);
                if (unico is string s && s.Any(char.IsLetter) && s.Length <= 80)
                {
                    seccionActual = s.Trim().TrimEnd(':').Trim();
                    continue;
                }
            }

            if (string.IsNullOrWhiteSpace(desc) && string.IsNullOrWhiteSpace(codigo)) continue;

            tabla.Filas.Add(slice);
            tabla.FilaSeccion.Add(IdxSeccion(seccionActual));
        }
    }

    // ------------------------------------------------------------------ sin encabezados: inferir por contenido

    private static TablaDetectada? Inferir(HojaCruda hoja, int n)
    {
        var filas = hoja.Filas.Where(f => f.Count(c => c != null) >= 2).Take(2000).ToList();
        if (filas.Count < 3) return null;
        var cols = filas.Max(f => f.Length);

        var stats = new (int num, int txt, double len, int tot, int dec, int uniqLen)[cols];
        for (var c = 0; c < cols; c++)
        {
            var uniq = new HashSet<string>();
            foreach (var f in filas)
            {
                var v = Celda(f, c);
                if (v == null) continue;
                stats[c].tot++;
                if (EsNumero(v))
                {
                    stats[c].num++;
                    if (NumeroLista.TryParse(v, out var d) && d != Math.Floor(d)) stats[c].dec++;
                }
                else if (v is string s) { stats[c].txt++; stats[c].len += s.Length; uniq.Add(s); }
            }
            stats[c].uniqLen = uniq.Count;
        }

        int colDesc = -1; double mejor = 0;
        for (var c = 0; c < cols; c++)
            if (stats[c].txt >= filas.Count * 0.4)
            {
                var avg = stats[c].len / Math.Max(1, stats[c].txt);
                if (avg > mejor) { mejor = avg; colDesc = c; }
            }
        if (colDesc < 0) return null;

        int colPrecio = -1; double mejorScore = 0;
        for (var c = 0; c < cols; c++)
        {
            if (c == colDesc || stats[c].num < filas.Count * 0.4) continue;
            var score = stats[c].num + stats[c].dec * 0.5 + c * 0.01;
            if (score > mejorScore) { mejorScore = score; colPrecio = c; }
        }
        if (colPrecio < 0) return null;

        int colCodigo = -1;
        for (var c = 0; c < colDesc; c++)
            if (stats[c].tot >= filas.Count * 0.4 && stats[c].uniqLen >= stats[c].txt * 0.8 || (stats[c].num >= filas.Count * 0.4 && stats[c].dec == 0))
            { colCodigo = c; break; }

        var t = new TablaDetectada
        {
            Id = "t" + n,
            Hoja = hoja.Nombre,
            Titulo = hoja.Nombre,
            Inferida = true,
            Nota = "No se encontraron encabezados claros: las columnas se infirieron por el contenido. Revisá el mapeo."
        };
        for (var c = 0; c < cols; c++)
        {
            t.Encabezados.Add("Columna " + ColumnaLetra(c));
            t.Roles.Add(c == colDesc ? RolColumna.Descripcion
                : c == colPrecio ? RolColumna.Precio
                : c == colCodigo ? RolColumna.Codigo
                : RolColumna.Ignorar);
        }
        foreach (var f in hoja.Filas)
        {
            if (f.Count(x => x != null) < 2) continue;
            var slice = new object?[cols];
            for (var c = 0; c < cols; c++) slice[c] = Celda(f, c);
            if (!EsTextoConLetras(slice[colDesc])) continue;
            t.Filas.Add(slice);
            t.FilaSeccion.Add(-1);
        }
        return t.Filas.Count == 0 ? null : t;
    }

    private static string ColumnaLetra(int c)
    {
        var s = "";
        c++;
        while (c > 0) { var m = (c - 1) % 26; s = (char)('A' + m) + s; c = (c - 1) / 26; }
        return s;
    }
}
