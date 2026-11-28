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
    private static readonly Regex RxDesc = new(@"^(?:descripcion|descripcion \w+|detalle|nombre|nombre \w+|producto|productos|denominacion|insumo|insumos|mercaderia|concepto|detalle producto|descripcion del producto|descripcion de articulo|descrip|articulo descripcion)$", RegexOptions.Compiled);
    private static readonly Regex RxPres = new(@"^(?:presentacion|presentac\w*|pres|pres comercial|presentacion comercial|formato|formato venta|envase|contenido|medida|u m|um|unidad de medida|unidad medida|u medida|und medida|u de medida|unidad venta|unidad de venta|tamano|tamaño|peso|cont|embalaje|packing|pack size|capacidad)$", RegexOptions.Compiled);
    private static readonly Regex RxCat = new(@"^(?:categoria|categorias|rubro|familia|linea|grupo|bodega|bodegas|seccion|tipo|clase|subrubro|sub rubro|marca|subfamilia|sub categoria|subcategoria)$", RegexOptions.Compiled);
    // Frase corta (hasta 5 palabras) que contiene una palabra típica de precio: evita confundir descripciones largas con encabezados.
    // Incluye formas de verdulería/mayorista: bolsa, cajón, paq, bulto, caja (sin "precio" delante).
    private static readonly Regex RxPrecio = new(@"^(?:\w+\s+){0,2}(?:precio|precios|prec|s iva|c iva|sin iva|con iva|neto|importe|costo|pvp|lista|valor|mayorista|final|total|bulto|caja|cajon|bolsa|paq|paquete|pack)(?:\s+\w+){0,3}$", RegexOptions.Compiled);
    private static readonly Regex RxPrecioUnit = new(@"^(?:unidad|unidades|unitario|unit|precio unitario|precio unit|p unit|p unitario|punit|precio x unidad|precio por unidad|x unidad|por unidad|precio x u|pu|un kg|u kg|x kg|por kg|precio kg|precio por kg|precio por kilo|kg|kilo|x kilo|por kilo)$", RegexOptions.Compiled);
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
        /// <summary>Asignación poco segura (encabezado raro, inferido, etc.).</summary>
        public bool Dudoso;
        /// <summary>Se inventó el rol sin encabezado típico.</summary>
        public bool Inferido;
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
        public List<string> AlternativasPrecio = new();
    }

    // ------------------------------------------------------------------ API

    public static List<TablaDetectada> Detectar(IReadOnlyList<HojaCruda> hojas, List<string> avisos, List<string>? textosCabecera = null)
    {
        var salida = new List<TablaDetectada>();
        var contador = 0;

        // Evita clasificaciones viejas si el proceso de encabezados cambió en caliente.
        lock (LockEnc) CacheEnc.Clear();

        foreach (var hoja in hojas)
        {
            // PDFs (y algunos Excel) parten el encabezado en 2-3 filas: "PRECIO"+"BASE", "COD"+"ARTIC", etc.
            FusionarEncabezadosMultilinea(hoja);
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
                var esquemaPorFirma = new Dictionary<string, Grupo>(StringComparer.Ordinal);
                foreach (var g in grupos.OrderBy(g => g.FilaHeader).ThenBy(g => g.Min))
                {
                    var firma = Firma(g);
                    if (!porFirma.TryGetValue(firma, out var tabla))
                    {
                        tabla = NuevaTabla(hoja, g, ++contador);
                        porFirma[firma] = tabla;
                        esquemaPorFirma[firma] = g;
                        tablasHoja.Add(tabla);
                    }
                    else if (g.Cols.Count > esquemaPorFirma[firma].Cols.Count)
                    {
                        // Preferir el bloque con más columnas como esquema (ej. izq con BOLSA).
                        // Si el primero fue el angosto, rearmamos encabezados/roles y re-proyectamos filas ya cargadas.
                        var prev = esquemaPorFirma[firma];
                        var filasPrev = tabla.Filas.ToList();
                        var secPrev = tabla.FilaSeccion.ToList();
                        tablasHoja.Remove(tabla);
                        tabla = NuevaTabla(hoja, g, contador);
                        porFirma[firma] = tabla;
                        esquemaPorFirma[firma] = g;
                        tablasHoja.Add(tabla);
                        ReproyectarFilas(filasPrev, secPrev, prev, tabla);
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

    // ------------------------------------------------------------------ encabezados multilínea (PDF)

    /// <summary>
    /// Une 2-3 filas consecutivas de encabezado partido ("COD"+"ARTIC", "PRECIO"+"BASE") en la última fila.
    /// Solo actúa si cada fila parece encabezado (textos cortos, sin precios) y juntas clasifican mejor.
    /// </summary>
    private static void FusionarEncabezadosMultilinea(HojaCruda hoja)
    {
        var filas = hoja.Filas;
        if (filas.Count < 4) return;

        bool PareceFilaEncabezado(object?[] fila, bool exigirVarios)
        {
            var textos = 0;
            var nums = 0;
            foreach (var c in fila)
            {
                if (c == null) continue;
                if (EsNumero(c)) nums++;
                else if (EsTextoConLetras(c))
                {
                    var s = (string)c!;
                    if (s.Length > 28) return false;
                    textos++;
                }
            }
            if (nums > 0 || textos == 0 || textos > 10) return false;
            return !exigirVarios || textos >= 2;
        }

        // Buscamos en las primeras ~25 filas (cabecera de lista).
        var tope = Math.Min(filas.Count - 1, 25);
        for (var r = 0; r < tope; r++)
        {
            // La primera fila del bloque debe tener varios textos; las siguientes pueden ser
            // "continuaciones" de una sola palabra ("DESCRIP", "ARTIC", "BASE").
            if (!PareceFilaEncabezado(filas[r], exigirVarios: true)) continue;
            var largo = 1;
            for (var k = 1; k <= 2 && r + k < filas.Count; k++)
            {
                if (!PareceFilaEncabezado(filas[r + k], exigirVarios: false)) break;
                largo = k + 1;
            }
            if (largo < 2) continue;

            var cols = 0;
            for (var k = 0; k < largo; k++) cols = Math.Max(cols, filas[r + k].Length);
            var fusion = new object?[cols];
            var piezas = new string[cols];
            for (var c = 0; c < cols; c++)
            {
                var partes = new List<string>();
                for (var k = 0; k < largo; k++)
                {
                    var v = Celda(filas[r + k], c);
                    if (v is string s && s.Trim().Length > 0) partes.Add(s.Trim());
                }
                if (partes.Count == 0) continue;
                var joined = string.Join(" ", partes);
                fusion[c] = joined;
                piezas[c] = joined;
            }

            // ¿Mejora la clasificación? Al menos un precio + (código o descripción).
            var encs = piezas.Where(p => p != null).Select(ClasificarEncabezado).ToList();
            var hayPrecio = encs.Any(e => e.Cand is Cand.Precio or Cand.PrecioUnitario or Cand.PrecioDescontado);
            var hayId = encs.Any(e => e.Cand is Cand.Codigo or Cand.Descripcion or Cand.AmbiguoCodDesc);
            if (!hayPrecio || !hayId) continue;

            // Reemplazamos la última fila del bloque por la fusión y vaciamos las anteriores.
            filas[r + largo - 1] = fusion;
            for (var k = 0; k < largo - 1; k++)
                filas[r + k] = new object?[0];
            r += largo - 1;
        }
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
        var idxUltimoPrecio = -1;

        static bool EsCandPrecio(Cand c) =>
            c is Cand.Precio or Cand.PrecioUnitario or Cand.PrecioDescontado;

        foreach (var ci in info.OrderBy(i => i.Col))
        {
            var esCod = ci.Cand is Cand.Codigo or Cand.AmbiguoCodDesc;
            var esDesc = ci.Cand == Cand.Descripcion;
            var esPrecio = EsCandPrecio(ci.Cand);

            // Código o descripción que se repite → otro bloque lado a lado.
            var repiteId = (ci.Cand == Cand.Codigo && tieneCod) || (esDesc && tieneDesc);
            // Precio que se repite SOLO parte bloque si entre medias hay un título/desc/código
            // (p. ej. "Cortes vacunos | Precio | Cortes de Pollo | Precio"). Varias columnas de
            // precio del mismo producto (BOLSA/CAJÓN/KG) NO se parten.
            var repitePrecio = false;
            if (esPrecio && idxUltimoPrecio >= 0)
            {
                var entre = cur.Skip(idxUltimoPrecio + 1)
                    .Any(x => x.Cand is Cand.Ninguno or Cand.Descripcion or Cand.Codigo or Cand.AmbiguoCodDesc);
                repitePrecio = entre;
            }

            if ((repiteId || repitePrecio) && cur.Count > 0)
            {
                if (repitePrecio && !repiteId)
                {
                    // El texto suelto entre precios pertenece al nuevo bloque.
                    var cabeza = cur.Take(idxUltimoPrecio + 1).ToList();
                    var cola = cur.Skip(idxUltimoPrecio + 1).ToList();
                    if (cabeza.Count > 0) res.Add(cabeza);
                    cur = cola;
                }
                else
                {
                    res.Add(cur);
                    cur = new List<ColInfo>();
                }
                tieneCod = false; tieneDesc = false; idxUltimoPrecio = -1;
            }
            cur.Add(ci);
            if (esCod && ci.Cand == Cand.Codigo) tieneCod = true;
            if (esDesc) tieneDesc = true;
            if (esPrecio) idxUltimoPrecio = cur.Count - 1;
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
                s.Dudoso = true;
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

        bool PareceColumnaCodigoFlexible(int col)
        {
            int tot = 0, cod = 0;
            for (var r = g.FilaHeader + 1; r < tope; r++)
            {
                var v = NumeroLista.Texto(Celda(filas[r], col));
                if (v == null) continue;
                tot++;
                if (v.Length is >= 2 and <= 24 && !v.Contains(' ') && v.Any(char.IsLetterOrDigit)
                    && (v.Any(char.IsDigit) || Regex.IsMatch(v, @"[.\-_/]")))
                    cod++;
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
            if (mejor != null)
            {
                mejor.Rol = RolColumna.Descripcion;
                mejor.Inferido = true;
                mejor.Dudoso = true;
            }
        }

        // Si hay columnas "KG"/"un kg" clasificadas como Precio, promover la mejor a PrecioUnitario.
        if (!g.Cols.Any(c => c.Rol == RolColumna.PrecioUnitario))
        {
            var candidataKg = g.Cols
                .Where(c => c.Rol == RolColumna.Precio && ParecePrecioUnitario(c.Header))
                .OrderByDescending(c => PuntajePrecio(c.Header))
                .ThenBy(c => c.Col)
                .FirstOrDefault();
            if (candidataKg != null) candidataKg.Rol = RolColumna.PrecioUnitario;
        }

        // Varias columnas de precio:
        // - Si son "presentación" (BOLSA/CAJÓN/PAQ/bulto): se dejan todas como Precio para
        //   tomar el primer valor positivo por fila (FrutosPao, verdulería).
        // - Si compiten precios "de libro" (precio/base/neto…): se elige uno y el resto a Ignorar.
        var precios = g.Cols.Where(c => c.Rol == RolColumna.Precio).ToList();
        if (precios.Count > 1)
        {
            var fuertes = precios.Where(c => EncabezadoPrecioFuerte(c.Header)).ToList();
            var debiles = precios.Where(c => !EncabezadoPrecioFuerte(c.Header)).ToList();
            g.AlternativasPrecio.Clear();

            if (fuertes.Count == 0)
            {
                // FrutosPao / verdulería: BOLSA+CAJÓN+PAQ → conservar todas.
                foreach (var p in debiles)
                {
                    if (PuntajePrecio(p.Header) <= -2) { p.Rol = RolColumna.Ignorar; continue; }
                    p.Dudoso = true;
                    g.AlternativasPrecio.Add(string.IsNullOrWhiteSpace(p.Header) ? "(sin título)" : p.Header.Trim());
                }
            }
            else
            {
                var ordenados = precios.OrderByDescending(c => PuntajePrecio(c.Header)).ThenBy(c => c.Col).ToList();
                var elegido = ordenados[0];
                foreach (var p in ordenados.Skip(1))
                {
                    var score = PuntajePrecio(p.Header);
                    if (score <= -2) { p.Rol = RolColumna.Ignorar; continue; }
                    g.AlternativasPrecio.Add(string.IsNullOrWhiteSpace(p.Header) ? "(sin título)" : p.Header.Trim());
                    p.Rol = RolColumna.Ignorar;
                    p.Dudoso = true;
                }
                if (g.AlternativasPrecio.Count > 0 || !EncabezadoPrecioFuerte(elegido.Header))
                    elegido.Dudoso = true;
            }
        }
        // Si solo hay precio descontado ("Descuento 10%") y no hay precio base, usamos esa columna como precio.
        if (!g.Cols.Any(c => c.Rol is RolColumna.Precio or RolColumna.PrecioUnitario))
        {
            var pd = g.Cols.FirstOrDefault(c => c.Cand == Cand.PrecioDescontado);
            if (pd != null) { pd.Rol = RolColumna.Precio; g.DescuentoFijo = null; }
        }

        // Una sola descripción / categoría / código / unitario
        foreach (var rol in new[] { RolColumna.Descripcion, RolColumna.Categoria, RolColumna.Codigo, RolColumna.Cantidad, RolColumna.Descuento, RolColumna.PrecioUnitario })
        {
            var l = g.Cols.Where(c => c.Rol == rol).ToList();
            foreach (var extra in l.Skip(1)) extra.Rol = RolColumna.Ignorar;
        }

        // Columna de códigos sin encabezado (p. ej. SUSHICLUB: ARR.C.SUS | descripción | precio)
        if (!g.Cols.Any(c => c.Rol == RolColumna.Codigo))
            InferirColumnaCodigo(hoja, g);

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

        // Extensión a la izquierda: códigos sin encabezado pegados a la descripción (SUSHICLUB, etc.).
        // No robar columnas del bloque vecino (BOLSA/PAQ/precio) ni columnas ya muy numéricas.
        if (!g.Cols.Any(c => c.Rol == RolColumna.Codigo))
        {
            var minActual = g.Cols.Min(c => c.Col);
            for (var col = minActual - 1; col >= Math.Max(0, minActual - 2); col--)
            {
                if (g.Cols.Any(c => c.Col == col)) continue;
                var ht = NumeroLista.Texto(Celda(filas[g.FilaHeader], col));
                if (!string.IsNullOrWhiteSpace(ht))
                {
                    var cand = ClasificarEncabezado(ht).Cand;
                    // Encabezado de precio/desc/categoría del bloque de la izquierda: no tocar.
                    if (cand is not (Cand.Ninguno or Cand.Ignorar or Cand.Codigo or Cand.AmbiguoCodDesc))
                        break;
                }
                if (RatioNumerico(col) >= 0.85) break; // casi seguro es precio del bloque vecino
                if (!PareceColumnaCodigoFlexible(col)) break;
                g.Cols.Add(new ColInfo
                {
                    Col = col,
                    Cand = Cand.Codigo,
                    Header = string.IsNullOrWhiteSpace(ht) ? "Código" : ht,
                    Rol = RolColumna.Codigo,
                    Inferido = true,
                    Dudoso = true
                });
                break;
            }
        }

        // Marcar columnas con encabezado débil / inferido para pedirle confirmación al usuario.
        foreach (var c in g.Cols.Where(c => c.Rol != RolColumna.Ignorar))
        {
            if (c.EsSeccionDesc || c.Inferido) c.Dudoso = true;
            else if (c.Rol is RolColumna.Precio or RolColumna.PrecioUnitario && !EncabezadoPrecioFuerte(c.Header))
                c.Dudoso = true;
            else if (c.Rol == RolColumna.Descripcion && !EncabezadoDescFuerte(c.Header))
                c.Dudoso = true;
            else if (c.Rol == RolColumna.Codigo && !EncabezadoCodigoFuerte(c.Header))
                c.Dudoso = true;
        }

        g.Cols = g.Cols.OrderBy(c => c.Col).ToList();
        g.Min = g.Cols.Min(c => c.Col);
        g.Max = g.Cols.Max(c => c.Col);
    }

    private static bool EncabezadoPrecioFuerte(string header)
    {
        var n = TextoProducto.Limpiar(header);
        return Regex.IsMatch(n, @"\b(precio|precios|prec|costo|importe|neto|pvp|lista|valor|unitario|sin iva|s iva)\b");
    }

    private static bool EncabezadoDescFuerte(string header)
    {
        var n = TextoProducto.Limpiar(header);
        return Regex.IsMatch(n, @"^(?:descripcion|descrip|producto|productos|nombre|detalle|denominacion|insumo|concepto)(?:\b|$)")
            || n.StartsWith("descripcion") || n.StartsWith("nombre") || n.StartsWith("producto");
    }

    private static bool EncabezadoCodigoFuerte(string header)
    {
        var n = TextoProducto.Limpiar(header);
        return Regex.IsMatch(n, @"^(?:cod|codigo|sku|ref|referencia|art|nro|numero)\b")
            || n.StartsWith("cod ");
    }

    private static bool ParecePrecioUnitario(string header)
    {
        var n = TextoProducto.Limpiar(header);
        return Regex.IsMatch(n, @"\b(un kg|u kg|x kg|por kg|precio kg|kg|kilo|por kilo|unitario|por unidad|x unidad|pu)\b");
    }

    private static int PuntajePrecio(string header)
    {
        var n = TextoProducto.Limpiar(header);
        var p = 1;
        if (Regex.IsMatch(n, @"\b(actual|nuevo|vigente|lista|neto|base|s iva|sin iva)\b")) p += 3;
        if (Regex.IsMatch(n, @"\b(cajon|caja|bulto)\b")) p += 1;
        if (Regex.IsMatch(n, @"\b(bolsa|paq|paquete)\b")) p += 0;
        if (Regex.IsMatch(n, @"\b(c iva|con iva|final|publico|venta)\b")) p -= 3;
        // Columna "IVA" suelta (importe de impuesto, no precio): muy baja.
        if (Regex.IsMatch(n, @"^(?:pct\s*)?iva(?:\s+pct)?$") || n is "iva") p -= 5;
        if (Regex.IsMatch(n, @"\b(pvp)\b")) p -= 1;
        return p;
    }

    /// <summary>Si a la izquierda de la descripción hay una columna de códigos cortos sin rol, la marca como código.</summary>
    private static void InferirColumnaCodigo(HojaCruda hoja, Grupo g)
    {
        var iDesc = g.Cols.FindIndex(c => c.Rol == RolColumna.Descripcion);
        if (iDesc <= 0) return;
        var filas = hoja.Filas;
        var tope = Math.Min(g.FilaFin, g.FilaHeader + 40);

        for (var i = 0; i < iDesc; i++)
        {
            var c = g.Cols[i];
            if (c.Rol != RolColumna.Ignorar) continue;
            int tot = 0, cod = 0;
            for (var r = g.FilaHeader + 1; r < tope; r++)
            {
                var v = NumeroLista.Texto(Celda(filas[r], c.Col));
                if (v == null) continue;
                tot++;
                // Códigos alfanuméricos cortos (ARR.C.SUS, MF5, 010004) sin espacios.
                if (v.Length is >= 2 and <= 20 && !v.Contains(' ') && v.Any(char.IsLetterOrDigit)
                    && (v.Any(char.IsDigit) || v.Contains('.') || v.Contains('-') || v.Count(char.IsLetter) <= 8))
                    cod++;
            }
            if (tot >= 2 && (double)cod / tot >= 0.7)
            {
                c.Rol = RolColumna.Codigo;
                c.Inferido = true;
                c.Dudoso = true;
                return;
            }
        }
    }

    /// <summary>
    /// Firma "compatible" para consolidar bloques lado a lado aunque falte una columna
    /// (ej. izq PRODUCTO|BOLSA|CAJÓN|KG|PAQ y der PRODUCTO|CAJÓN|KG|PAQ sin BOLSA).
    /// Usa presencia de roles, no la secuencia exacta con Ignorar.
    /// </summary>
    private static string Firma(Grupo g)
    {
        var roles = g.Cols.Select(c => c.Rol).Where(r => r != RolColumna.Ignorar).ToHashSet(StringComparer.Ordinal);
        var partes = new List<string>();
        if (roles.Contains(RolColumna.Codigo)) partes.Add("C");
        if (roles.Contains(RolColumna.Descripcion)) partes.Add("D");
        if (roles.Contains(RolColumna.Presentacion)) partes.Add("Pres");
        if (roles.Contains(RolColumna.Cantidad)) partes.Add("Q");
        if (roles.Contains(RolColumna.Descuento)) partes.Add("Dto");
        if (roles.Contains(RolColumna.Precio) || roles.Contains(RolColumna.PrecioUnitario)) partes.Add("P");
        if (roles.Contains(RolColumna.Categoria)) partes.Add("Cat");
        return string.Join("|", partes) + "#" + (g.DescuentoFijo?.ToString("0.##", CultureInfo.InvariantCulture) ?? "");
    }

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
            t.RolesDudosos.Add(c.Dudoso && c.Rol != RolColumna.Ignorar);
        }
        if (g.DescuentoFijo is > 0)
            t.Nota = $"El encabezado indica un descuento fijo de {g.DescuentoFijo.Value.ToString("0.##", CultureInfo.InvariantCulture)}%: se carga como % Desc sobre el precio base.";

        EvaluarConfianza(t, g);
        return t;
    }

    /// <summary>
    /// Pedimos confirmación solo cuando el nombre o el precio no están claros
    /// (encabezados raros, varias columnas de precio, o todo inferido).
    /// </summary>
    private static void EvaluarConfianza(TablaDetectada t, Grupo g)
    {
        bool DudosoDe(string rol)
        {
            for (var i = 0; i < t.Roles.Count; i++)
                if (t.Roles[i] == rol && i < t.RolesDudosos.Count && t.RolesDudosos[i])
                    return true;
            return false;
        }

        if (t.Inferida)
        {
            t.RequiereRevision = true;
            t.Dudas.Add("No se encontraron encabezados claros. Indique cuál columna es el nombre del producto y cuál es el precio.");
            for (var i = 0; i < t.RolesDudosos.Count; i++)
                if (t.Roles[i] != RolColumna.Ignorar) t.RolesDudosos[i] = true;
            return;
        }

        if (g.AlternativasPrecio.Count > 0)
        {
            t.RequiereRevision = true;
            t.Dudas.Add("Hay varias columnas que podrían ser precio («"
                + string.Join("», «", g.AlternativasPrecio.Take(4))
                + "»). Se sugirió una; si corresponde otra, cámbiela en el desplegable y deje el resto en «Ignorar».");
        }

        var hayDesc = t.Roles.Contains(RolColumna.Descripcion);
        var hayCod = t.Roles.Contains(RolColumna.Codigo);
        var hayPrecio = t.Roles.Any(r => r is RolColumna.Precio or RolColumna.PrecioUnitario);
        var precioDudoso = DudosoDe(RolColumna.Precio) || DudosoDe(RolColumna.PrecioUnitario);
        var descDudosa = DudosoDe(RolColumna.Descripcion);
        var codDudoso = DudosoDe(RolColumna.Codigo);

        // Precio con encabezado raro (BOLSA/CAJÓN/$ BULTO…) → preguntar.
        if (precioDudoso)
        {
            t.RequiereRevision = true;
            if (!t.Dudas.Any(d => d.Contains("precio", StringComparison.OrdinalIgnoreCase)))
                t.Dudas.Add("No se pudo determinar con certeza la columna de precio. Confírmela en el desplegable (marcadas en amarillo).");
        }

        // Sin nombre claro ni código confiable → preguntar.
        if (descDudosa && (!hayCod || codDudoso))
        {
            t.RequiereRevision = true;
            if (!t.Dudas.Any(d => d.Contains("nombre", StringComparison.OrdinalIgnoreCase)))
                t.Dudas.Insert(0, "No se pudo determinar con certeza la columna del nombre del producto. Indíquela en el desplegable.");
        }

        if (!hayDesc && !hayCod)
        {
            t.RequiereRevision = true;
            t.Dudas.Add("No se identificó la columna de nombre o código. Selecciónela en el desplegable.");
        }
        if (!hayPrecio)
        {
            t.RequiereRevision = true;
            t.Dudas.Add("No se identificó la columna de precio. Selecciónela en el desplegable.");
        }
    }

    private static bool MismoEncabezado(string? a, string? b) =>
        string.Equals(TextoProducto.Limpiar(a), TextoProducto.Limpiar(b), StringComparison.Ordinal);

    /// <summary>Proyecta valores del grupo origen al esquema de la tabla (por encabezado+rol, luego por rol).</summary>
    private static object?[] ProyectarFila(object?[]? srcPorGrupo, Grupo origen, TablaDetectada tabla)
    {
        var slice = new object?[tabla.Roles.Count];
        if (srcPorGrupo == null) return slice;

        // Caso idéntico: copiar directo.
        if (origen.Cols.Count == tabla.Roles.Count
            && origen.Cols.Zip(tabla.Roles, (c, r) => c.Rol == r).All(x => x))
        {
            for (var i = 0; i < slice.Length && i < srcPorGrupo.Length; i++)
                slice[i] = srcPorGrupo[i];
            return slice;
        }

        var usados = new bool[origen.Cols.Count];
        for (var i = 0; i < tabla.Roles.Count; i++)
        {
            var rol = tabla.Roles[i];
            if (rol == RolColumna.Ignorar) continue;
            var header = i < tabla.Encabezados.Count ? tabla.Encabezados[i] : null;
            var match = -1;
            for (var k = 0; k < origen.Cols.Count; k++)
            {
                if (usados[k] || origen.Cols[k].Rol != rol) continue;
                if (MismoEncabezado(origen.Cols[k].Header, header)) { match = k; break; }
            }
            if (match < 0)
            {
                for (var k = 0; k < origen.Cols.Count; k++)
                {
                    if (usados[k] || origen.Cols[k].Rol != rol) continue;
                    match = k; break;
                }
            }
            if (match >= 0)
            {
                usados[match] = true;
                slice[i] = match < srcPorGrupo.Length ? srcPorGrupo[match] : null;
            }
        }
        return slice;
    }

    private static void ReproyectarFilas(List<object?[]> filasPrev, List<int> secPrev, Grupo origen, TablaDetectada tabla)
    {
        for (var i = 0; i < filasPrev.Count; i++)
        {
            tabla.Filas.Add(ProyectarFila(filasPrev[i], origen, tabla));
            tabla.FilaSeccion.Add(i < secPrev.Count ? secPrev[i] : -1);
        }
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
            var raw = new object?[g.Cols.Count];
            var noVacias = 0;
            for (var i = 0; i < g.Cols.Count; i++)
            {
                var v = Celda(src, g.Cols[i].Col);
                raw[i] = v;
                if (v != null) noVacias++;
            }
            if (noVacias == 0) continue;

            var desc = iDesc >= 0 ? NumeroLista.Texto(raw[iDesc]) : null;
            var codigo = iCodigo >= 0 ? NumeroLista.Texto(raw[iCodigo]) : null;
            var tienePrecio = iPrecios.Any(i => EsNumero(raw[i]));

            // Fila de sección: un único texto, sin precio
            if (!tienePrecio && noVacias == 1)
            {
                var unico = raw.First(v => v != null);
                if (unico is string s && s.Any(char.IsLetter) && s.Length <= 80)
                {
                    seccionActual = s.Trim().TrimEnd(':').Trim();
                    continue;
                }
            }

            if (string.IsNullOrWhiteSpace(desc) && string.IsNullOrWhiteSpace(codigo)) continue;

            tabla.Filas.Add(ProyectarFila(raw, g, tabla));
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

        // Si las primeras filas parecen encabezado, preferir "base/neto/sin IVA" y evitar "IVA"/"final".
        var bonusHeader = new double[cols];
        foreach (var f in filas.Take(5))
        {
            for (var c = 0; c < Math.Min(cols, f.Length); c++)
            {
                if (f[c] is not string s || !s.Any(char.IsLetter)) continue;
                bonusHeader[c] += PuntajePrecio(s);
            }
        }

        int colPrecio = -1; double mejorScore = double.MinValue;
        for (var c = 0; c < cols; c++)
        {
            if (c == colDesc || stats[c].num < filas.Count * 0.4) continue;
            var score = stats[c].num + stats[c].dec * 0.5 + c * 0.01 + bonusHeader[c] * 3;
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
            RequiereRevision = true,
            Nota = "No se encontraron encabezados claros: las columnas se infirieron por el contenido. Revisá el mapeo."
        };
        t.Dudas.Add("No se reconocieron los encabezados. Indique cuál columna es el nombre del producto y cuál es el precio.");
        for (var c = 0; c < cols; c++)
        {
            t.Encabezados.Add("Columna " + ColumnaLetra(c));
            var rol = c == colDesc ? RolColumna.Descripcion
                : c == colPrecio ? RolColumna.Precio
                : c == colCodigo ? RolColumna.Codigo
                : RolColumna.Ignorar;
            t.Roles.Add(rol);
            t.RolesDudosos.Add(rol != RolColumna.Ignorar);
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
