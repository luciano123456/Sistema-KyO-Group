using System.Globalization;
using System.Text.RegularExpressions;
using SistemaKyoGroup.Application.ListaPrecios;

namespace SistemaKyoGroup.Application.ComprasFactura;

public sealed class FacturaLineaCompraDto
{
    public int Indice { get; set; }
    public int IdInsumo { get; set; }
    public string? Nombre { get; set; }
    public string? Sku { get; set; }
    public decimal CantRecibida { get; set; }
    public decimal PrecioFactura { get; set; }
}

/// <summary>Producto leído de la hoja de factura (antes de comparar con la compra).</summary>
public sealed class FacturaProductoLeido
{
    public int Indice { get; set; }
    public string Nombre { get; set; } = "";
    public string? Codigo { get; set; }
    public decimal? Cantidad { get; set; }
    public decimal? PrecioUnitario { get; set; }
    public decimal? Importe { get; set; }
}

public sealed class FacturaComparacionMatch
{
    /// <summary>Índice del producto leído en la factura.</summary>
    public int IndiceProductoFactura { get; set; }

    /// <summary>Nombre tal como se leyó en la factura.</summary>
    public string NombreFactura { get; set; } = "";

    public string? CodigoFactura { get; set; }
    public decimal? CantidadFactura { get; set; }
    public decimal? PrecioFactura { get; set; }

    /// <summary>Índice de la línea de compra emparejada; -1 si no hay match &gt; 50%.</summary>
    public int IndiceLinea { get; set; } = -1;

    public string NombreSistema { get; set; } = "";
    public int Score { get; set; }
    public string Motivo { get; set; } = "";
    public decimal CantidadActual { get; set; }
    public decimal PrecioActual { get; set; }
    public bool AplicarCantidad { get; set; }
    public bool AplicarPrecio { get; set; }

    /// <summary>ok | dif | sin_match | sin_reconocer</summary>
    public string Estado { get; set; } = "sin_match";
}

public sealed class FacturaComparacionResultado
{
    public bool Ok { get; set; }
    public string Mensaje { get; set; } = "";
    public string Origen { get; set; } = "";
    public string? NroFacturaDetectado { get; set; }
    public string? TextoMuestra { get; set; }

    /// <summary>Productos que el OCR/parser reconoció en la hoja.</summary>
    public List<FacturaProductoLeido> ProductosFactura { get; set; } = new();

    public List<FacturaComparacionMatch> Matches { get; set; } = new();
}

/// <summary>
/// Flujo: 1) leer productos de la factura → 2) si no hay, avisar →
/// 3) para cada producto, buscar en la compra solo si similitud &gt; 50%.
/// </summary>
public static class FacturaComparadorService
{
    public const int MinScoreCoincidencia = 51; // más del 50%

    private static readonly Regex RxNroFactura = new(
        @"(?:n[°ºo\.]?\s*|factura\s*(?:n[°ºo\.]?\s*)?|comp\.?\s*nro\.?\s*)?(\d{4,5}\s*[-–]\s*\d{6,8})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Números AR/EU: 16.500,00 · 2,350 · 1763,09 · 16198,21 · 12.049.5868
    /// El orden importa: primero miles con separador, después enteros con decimales (evita partir 1763,09).
    /// </summary>
    private static readonly Regex RxNumero = new(
        @"\d{1,3}(?:\.\d{3})+,\d+|\d{1,3}(?:,\d{3})+\.\d+|\d{1,3}(?:\.\d{3}){2,}(?:\.\d+)?|\d{1,3}(?:\.\d{3})+|\d+[.,]\d+|\d+",
        RegexOptions.Compiled);

    private static readonly Regex RxTieneLetra = new(@"[A-Za-zÁÉÍÓÚÜÑáéíóúüñ]", RegexOptions.Compiled);

    public static FacturaComparacionResultado Comparar(FacturaTextoResultado lectura, IReadOnlyList<FacturaLineaCompraDto> lineas)
    {
        if (lectura == null || !lectura.Ok || string.IsNullOrWhiteSpace(lectura.Texto))
        {
            return new FacturaComparacionResultado
            {
                Ok = false,
                Mensaje = lectura?.Mensaje ?? "No hay texto de factura para comparar."
            };
        }

        if (lineas == null || lineas.Count == 0)
        {
            return new FacturaComparacionResultado
            {
                Ok = false,
                Mensaje = "No hay insumos en la compra para comparar."
            };
        }

        var nro = DetectarNroFactura(lectura.Texto);
        var muestra = lectura.Texto.Length > 500 ? lectura.Texto[..500] + "…" : lectura.Texto;

        // 1) Leer productos de la hoja
        var productos = ExtraerProductosDeFactura(lectura);

        if (productos.Count == 0)
        {
            return new FacturaComparacionResultado
            {
                Ok = false,
                Origen = lectura.Origen,
                NroFacturaDetectado = nro,
                TextoMuestra = muestra,
                ProductosFactura = productos,
                Mensaje = "No se reconocieron productos en la hoja. Probá con una foto más nítida o un PDF con texto."
            };
        }

        // 2) Índice de la compra: buscamos desde el nombre de factura → insumo de la compra.
        // No indexamos/pasamos códigos al Buscar: un código OCR ("RC", número de percepción, etc.)
        // no debe dar 100% por "el código coincide" contra el SKU de la compra.
        var docs = lineas.Select(l => new DocProducto
        {
            Id = l.Indice,
            Codigo = null,
            Texto = TextoProducto.Combinar(l.Nombre, null),
            Origen = "compra"
        }).ToList();
        var indiceCompra = new IndiceProductos(docs);

        var usadosCompra = new HashSet<int>();
        var matches = new List<FacturaComparacionMatch>();

        foreach (var prod in productos)
        {
            // Solo similitud de texto (nunca código OCR → SKU).
            var cands = indiceCompra.Buscar(prod.Nombre, codigo: null, top: 8, minScore: MinScoreCoincidencia)
                .Where(c => !usadosCompra.Contains(c.Id))
                .Where(c => TieneSolapamientoSemantico(prod.Nombre, c.Texto))
                .OrderByDescending(c => c.Score)
                .ToList();

            var mejor = cands.FirstOrDefault();
            if (mejor == null || mejor.Score < MinScoreCoincidencia)
            {
                matches.Add(new FacturaComparacionMatch
                {
                    IndiceProductoFactura = prod.Indice,
                    NombreFactura = prod.Nombre,
                    CodigoFactura = prod.Codigo,
                    CantidadFactura = prod.Cantidad,
                    PrecioFactura = prod.PrecioUnitario ?? InferirPrecio(prod, null),
                    IndiceLinea = -1,
                    Score = mejor?.Score ?? 0,
                    Motivo = mejor != null
                        ? $"mejor coincidencia {mejor.Score}% (hace falta más del 50%)"
                        : "ningún insumo de la compra supera el 50% de similitud",
                    Estado = "sin_match",
                    AplicarCantidad = false,
                    AplicarPrecio = false
                });
                continue;
            }

            usadosCompra.Add(mejor.Id);
            var linea = lineas.First(l => l.Indice == mejor.Id);
            var cant = prod.Cantidad;
            var precio = prod.PrecioUnitario ?? InferirPrecio(prod, linea);

            var difCant = cant.HasValue && Math.Abs(cant.Value - linea.CantRecibida) > 0.009m;
            var difPrecio = precio.HasValue && Math.Abs(precio.Value - linea.PrecioFactura) > 0.05m;

            matches.Add(new FacturaComparacionMatch
            {
                IndiceProductoFactura = prod.Indice,
                NombreFactura = prod.Nombre,
                CodigoFactura = prod.Codigo,
                CantidadFactura = cant,
                PrecioFactura = precio,
                IndiceLinea = linea.Indice,
                NombreSistema = linea.Nombre ?? "",
                Score = mejor.Score,
                Motivo = mejor.Motivo,
                CantidadActual = linea.CantRecibida,
                PrecioActual = linea.PrecioFactura,
                AplicarCantidad = cant.HasValue && cant.Value > 0,
                AplicarPrecio = precio.HasValue && precio.Value > 0,
                Estado = (difCant || difPrecio) ? "dif" : "ok"
            });
        }

        // Solo mostrar coincidencias reales; las filas sin match se listan aparte en productosFactura.
        var conMatch = matches.Count(m => m.IndiceLinea >= 0);
        var sinMatch = matches.Count - conMatch;
        var mensaje = conMatch == 0
            ? $"Se leyeron {productos.Count} producto(s) de la factura, pero ninguno coincide en más del 50% con los insumos de la compra."
            : $"Se leyeron {productos.Count} producto(s) de la factura · {conMatch} coinciden en más del 50% con la compra"
              + (sinMatch > 0 ? $" · {sinMatch} sin coincidencia." : ".");

        return new FacturaComparacionResultado
        {
            Ok = true,
            Origen = lectura.Origen,
            NroFacturaDetectado = nro,
            TextoMuestra = muestra,
            ProductosFactura = productos,
            Mensaje = mensaje,
            Matches = matches
        };
    }

    private static readonly Regex RxHeaderDetalle = new(
        @"\b(?:c[oó]digo|cant(?:idad)?|descripci[oó]n|art[ií]culo|detalle|p\.?\s*unit(?:ario)?|importe|u\.?\s*medida|doc\.?/?\s*kg)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex RxFinDetalle = new(
        @"^(?:sub[\s\-]?total|total(?:\s+general)?|neto(?:\s+gravado)?|percepc?(?:ion)?|imp(?:uestos)?\s*rc|iva\b|i\.?v\.?a\.?\b|importe\s+total|son\s+pesos|descuento\s*%|cae\b|observaciones|afip\b|otros\s+tributos)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex RxUnidadMedida = new(
        @"\b(?:KG|KGS|UN|U\.?N\.?|LT|LTS|LTR|LITROS?|DOC|DOZ|PZ|PZA|PZAS|BULTOS?|CAJAS?|ROLLOS?|MTS?|CM|GR|GRS|U\.?M\.?)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Extrae ítems de producto reales de la factura (nombre, cantidad, precios),
    /// priorizando la zona de detalle entre encabezado de columnas y totales/percepciones.
    /// </summary>
    public static List<FacturaProductoLeido> ExtraerProductosDeFactura(FacturaTextoResultado lectura)
    {
        var lineas = lectura.Lineas ?? PartirTexto(lectura.Texto);
        // Unir continuaciones OCR típicas (descripción partida sin números)
        lineas = FusionarContinuaciones(lineas);

        var (desde, hasta) = DetectarZonaDetalle(lineas);
        var raw = new List<FacturaProductoLeido>();
        var id = 0;

        for (var i = 0; i < lineas.Count; i++)
        {
            var enZona = i >= desde && i <= hasta;
            var linea = lineas[i].Trim();
            if (linea.Length < 4) continue;
            if (EsRuido(linea)) continue;
            if (!RxTieneLetra.IsMatch(linea)) continue;
            if (EsLineaNoProducto(linea)) continue;

            // Fuera de la zona de detalle: solo aceptar patrones muy claros de ítem
            if (!enZona && !PareceLineaItemEstructurada(linea))
                continue;

            var parseado = IntentarParsearLineaProducto(linea, exigirNumeros: true);
            if (parseado == null) continue;

            parseado.Indice = id++;
            raw.Add(parseado);
        }

        // Si la zona no aportó nada, reintento más permisivo sobre todo el texto
        // (OCR a veces no reconoce el encabezado de columnas).
        if (raw.Count == 0)
        {
            foreach (var rawLine in lineas)
            {
                var linea = rawLine.Trim();
                if (linea.Length < 5) continue;
                if (EsRuido(linea) || EsLineaNoProducto(linea)) continue;
                if (!PareceLineaItemEstructurada(linea) && !TieneSenalProductoFuerte(linea))
                    continue;

                var parseado = IntentarParsearLineaProducto(linea, exigirNumeros: true);
                if (parseado == null) continue;
                parseado.Indice = id++;
                raw.Add(parseado);
            }
        }

        // Deduplicar por descripción similar (mismo texto limpio)
        var unicos = new List<FacturaProductoLeido>();
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in raw)
        {
            var clave = TextoProducto.ClaveDescripcion(p.Nombre);
            if (clave.Length < 3) continue;
            // Evitar nombres que son solo unidad + basura
            if (!EsDescripcionProductoValida(p.Nombre)) continue;
            if (!vistos.Add(clave)) continue;
            p.Indice = unicos.Count;
            unicos.Add(p);
        }

        return unicos;
    }

    /// <summary>Detecta el rango de filas de la tabla de ítems (después del header, antes de totales).</summary>
    public static (int Desde, int Hasta) DetectarZonaDetalle(IReadOnlyList<string> lineas)
    {
        var desde = -1;
        var hasta = lineas.Count - 1;

        for (var i = 0; i < lineas.Count; i++)
        {
            var t = lineas[i].Trim();
            if (desde < 0 && RxHeaderDetalle.IsMatch(t))
            {
                // El header suele ocupar 1–2 líneas; el detalle empieza después
                desde = i + 1;
                continue;
            }
            if (desde >= 0 && RxFinDetalle.IsMatch(TextoProducto.Limpiar(t)))
            {
                hasta = Math.Max(desde, i - 1);
                break;
            }
        }

        // Fallback: si no hay header, cortar al primer total/percepción claro
        if (desde < 0)
        {
            desde = 0;
            for (var i = 0; i < lineas.Count; i++)
            {
                var limpio = TextoProducto.Limpiar(lineas[i]);
                if (RxFinDetalle.IsMatch(limpio) || EsLineaNoProducto(lineas[i]))
                {
                    // Si aparece muy arriba, no cortar todavía (puede ser ruido); recién tras algún contenido
                    if (i >= 3)
                    {
                        hasta = i - 1;
                        break;
                    }
                }
            }
        }

        if (hasta < desde) hasta = desde;
        return (desde, hasta);
    }

    private static List<string> FusionarContinuaciones(IReadOnlyList<string> lineas)
    {
        var outp = new List<string>();
        foreach (var raw in lineas)
        {
            var l = raw.Trim();
            if (l.Length == 0) continue;

            // Continuación: solo letras (sin números), corta, y la anterior parece ítem incompleto
            if (outp.Count > 0
                && l.Length <= 40
                && RxTieneLetra.IsMatch(l)
                && !RxNumero.IsMatch(l)
                && !EsRuido(l)
                && !EsLineaNoProducto(l)
                && RxTieneLetra.IsMatch(outp[^1])
                && RxNumero.IsMatch(outp[^1])
                && !RxFinDetalle.IsMatch(TextoProducto.Limpiar(l)))
            {
                outp[^1] = outp[^1] + " " + l;
                continue;
            }
            outp.Add(l);
        }
        return outp;
    }

    private static bool PareceLineaItemEstructurada(string linea)
    {
        // code + qty + unit + desc  |  qty + unit + desc  |  code + qty + desc + amounts
        if (RxUnidadMedida.IsMatch(linea) && RxNumero.IsMatch(linea) && RxTieneLetra.IsMatch(linea))
            return true;

        // típico: "77 0162 SALMON ... 12,9" o "2037 2.00 RAPID PLUS ... 24099"
        var m = Regex.Match(linea.TrimStart(),
            @"^(?:[A-Za-z]?\d[\w./-]{0,10}|\d{1,8})\s+[\d.,]+\s+\S*[A-Za-zÁÉÍÓÚÜÑáéíóúüñ]");
        return m.Success;
    }

    private static bool TieneSenalProductoFuerte(string linea)
    {
        if (RxUnidadMedida.IsMatch(linea)) return true;
        var letras = linea.Count(c => char.IsLetter(c));
        var digitos = linea.Count(char.IsDigit);
        // Descripción sustancial + al menos 2 números (qty + precio/importe)
        return letras >= 8 && digitos >= 2 && ExtraerNumerosConPosicion(linea).Count >= 2;
    }

    private static FacturaProductoLeido? IntentarParsearLineaProducto(string linea, bool exigirNumeros)
    {
        var nums = ExtraerNumerosConPosicion(linea);
        if (exigirNumeros && nums.Count == 0) return null;

        // Código solo si parece SKU (dígitos / alfanumérico corto), NUNCA la primera palabra del nombre.
        string? codigo = null;
        var mCod = Regex.Match(linea.TrimStart(),
            @"^(\d{1,8}[A-Za-z][\w./-]{0,8}|\d{1,8}|[A-Za-z]\d[\w./-]{1,12})\b");
        if (mCod.Success)
        {
            var candidato = mCod.Groups[1].Value;
            var resto = linea.TrimStart().Substring(mCod.Length).TrimStart();
            if (EsSoloDigitos(candidato))
            {
                if ((RxNumero.IsMatch(resto) || RxUnidadMedida.IsMatch(resto)) && RxTieneLetra.IsMatch(resto))
                    codigo = candidato;
            }
            else if (!EsCodigoFiscalOBasura(candidato) && RxTieneLetra.IsMatch(resto))
            {
                codigo = candidato;
            }
        }

        AsignarCantidadYPrecios(nums, codigo, out var cant, out var precio, out var importe);

        // Preferir cantidad justo antes de unidad de medida (2,350 KG ... / 29,640. KG)
        var mQtyU = Regex.Match(linea,
            @"([\d.,]+)\.?\s*(?:KG|KGS|UN|U\.?N\.?|LT|LTS|DOC|PZ|PZA|BULTOS?|MTS?|GRS?)\b",
            RegexOptions.IgnoreCase);
        if (mQtyU.Success)
        {
            var rawQty = mQtyU.Groups[1].Value.TrimEnd('.');
            if (TryParseNumeroAr(rawQty, out var qtyU) && qtyU > 0 && qtyU <= 50000)
                cant = qtyU;
        }

        if (!cant.HasValue && !importe.HasValue && !precio.HasValue) return null;

        var desc = ExtraerDescripcion(linea, nums);
        desc = LimpiarNombreProducto(desc, codigo);
        if (!EsDescripcionProductoValida(desc)) return null;
        if (EsLineaNoProducto(desc)) return null;

        return new FacturaProductoLeido
        {
            Nombre = desc,
            Codigo = codigo,
            Cantidad = cant,
            PrecioUnitario = precio,
            Importe = importe
        };
    }

    private static string LimpiarNombreProducto(string desc, string? codigo)
    {
        if (string.IsNullOrWhiteSpace(desc)) return "";
        var s = desc.Trim();

        // Quitar código repetido al inicio
        if (!string.IsNullOrEmpty(codigo))
            s = Regex.Replace(s, @"^" + Regex.Escape(codigo) + @"\b\s*", "", RegexOptions.IgnoreCase);

        // Quitar unidades sueltas al inicio/fin
        s = Regex.Replace(s, @"^(?:KG|KGS|UN|U\.?N\.?|LT|LTS|DOC|PZ|PZA|BULTOS?|MTS?|GRS?|U\.?M\.?)\b[\s.:\-]*",
            "", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"[\s.:\-]*(?:KG|KGS|UN|LT|LTS|DOC|PZ|PZA)\s*$",
            "", RegexOptions.IgnoreCase);

        // Quitar restos de columnas (% IVA, etc.)
        s = Regex.Replace(s, @"\b\d+(?:[.,]\d+)?\s*%", " ");
        s = Regex.Replace(s, @"\bIVA\b", " ", RegexOptions.IgnoreCase);

        // Preferir el tramo con más palabras alfabéticas reales (descarta basura OCR de bordes)
        var palabras = Regex.Matches(s, @"[A-Za-zÁÉÍÓÚÜÑáéíóúüñ][A-Za-zÁÉÍÓÚÜÑáéíóúüñ0-9./\-]{2,}")
            .Select(m => m.Value)
            .Where(w => w.Count(char.IsLetter) >= 3)
            .Where(w => !TokensFiscales.Contains(TextoProducto.Limpiar(w)))
            .ToList();
        if (palabras.Count >= 2)
            s = string.Join(" ", palabras);
        else if (palabras.Count == 1 && palabras[0].Count(char.IsLetter) >= 5)
            s = palabras[0];
        else
        {
            s = Regex.Replace(s, @"\s+", " ").Trim();
            s = s.Trim(' ', '-', '|', '·', '.', ',', ';', ':', '"', '\'', '¿', '¡', '=', '+');
            s = Regex.Replace(s, @"^[a-z]{1,2}\s+", "", RegexOptions.IgnoreCase);
        }

        return Regex.Replace(s, @"\s+", " ").Trim();
    }

    private static List<string> PartirTexto(string texto) =>
        (texto ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => l.Length > 0).ToList();

    private static decimal? InferirPrecio(FacturaProductoLeido item, FacturaLineaCompraDto? linea)
    {
        if (item.PrecioUnitario.HasValue) return item.PrecioUnitario;
        if (item.Importe.HasValue && item.Cantidad.HasValue && item.Cantidad.Value > 0)
            return Math.Round(item.Importe.Value / item.Cantidad.Value, 2);
        if (item.Importe.HasValue && linea != null && linea.CantRecibida > 0)
            return Math.Round(item.Importe.Value / linea.CantRecibida, 2);
        return null;
    }

    private static string? DetectarNroFactura(string texto)
    {
        var m = RxNroFactura.Match(texto);
        if (!m.Success) return null;
        return Regex.Replace(m.Groups[1].Value, @"\s+", "").Replace('–', '-');
    }

    private static readonly HashSet<string> DescripcionesProhibidas = new(StringComparer.Ordinal)
    {
        "total", "subtotal", "sub total", "iva", "cae", "descuento", "neto", "gravado",
        "importe", "percepcion", "percep", "perc", "bonificacion", "bonif", "saldo", "pago", "contado",
        "cantidad", "precio", "codigo", "descripcion", "unidad", "alicuota", "impuesto", "impuestos",
        "retencion", "retenciones", "redondeo", "tributo", "tributos", "iibb", "ingresos"
    };

    /// <summary>
    /// Tokens típicos de percepciones / impuestos / totales / notas fiscales (no son insumos).
    /// </summary>
    private static readonly HashSet<string> TokensFiscales = new(StringComparer.Ordinal)
    {
        "percep", "percepcion", "percepciones", "perc", "retencion", "retenciones",
        "impuesto", "impuestos", "tributo", "tributos", "alicuota", "iibb",
        "iva", "cae", "cuit", "redondeo", "neto", "gravado", "exento", "exenta",
        "subtotal", "total", "descuento", "bonif", "bonificacion", "flete",
        "percepcioniva", "percepcioniibb", "ingresosbrutos", "ingbrutos"
    };

    private static readonly Regex RxPrefijoFiscal = new(
        @"^(?:rc\s*[>\-:]?\s*)?(?:percep(?:cion)?|perc|retencion|impuesto|tributo|iibb|iva|cae|neto|gravado|exento|subtotal|total|redondeo|descuento|bonif)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex RxContieneFiscal = new(
        @"\b(?:percep(?:cion(?:es)?)?|perc\.?|retencion(?:es)?|ing(?:resos)?\s*brutos|iibb|alicuota|percepcion\s*iva|percepcion\s*iibb|imp(?:uesto)?\s*interno|nota\s*de\s*credito\s*fiscal|credito\s*fiscal)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>True si la línea/descripción es percepción, impuesto, total, etc. (no producto).</summary>
    public static bool EsLineaNoProducto(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return true;
        var limpio = TextoProducto.Limpiar(texto);
        if (limpio.Length < 2) return true;

        // "RC>" / "RC -" típico de percepciones / conceptos fiscales en facturas AR
        var raw = texto.TrimStart();
        if (Regex.IsMatch(raw, @"^RC\s*[>\-:]", RegexOptions.IgnoreCase))
            return true;

        if (RxPrefijoFiscal.IsMatch(limpio)) return true;
        if (RxContieneFiscal.IsMatch(limpio)) return true;
        if (RxContieneFiscal.IsMatch(texto)) return true;

        // OCR deforma "SUBTOTAL" → "sus-ToTa" / "SUB TOTA"
        if (Regex.IsMatch(limpio, @"sus[\s\-]*tot|sub[\s\-]*tot|abasto\b"))
            return true;

        if (DescripcionesProhibidas.Contains(limpio)) return true;
        if (DescripcionesProhibidas.Any(p => limpio == p || limpio.StartsWith(p + " "))) return true;

        var tokens = TextoProducto.Tokens(texto);
        if (tokens.Count == 0) return true;
        if (tokens.Any(t => TokensFiscales.Contains(t))) return true;

        // "ing brutos", "ingresos brutos" tras tokenizar (ing + bruto)
        for (var i = 0; i + 1 < tokens.Count; i++)
        {
            if (tokens[i] is "ing" or "ingreso" && tokens[i + 1].StartsWith("bruto", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>Exige al menos un token significativo en común (evita scores inflados sin relación).</summary>
    public static bool TieneSolapamientoSemantico(string? textoFactura, string? textoCompra)
    {
        var a = TextoProducto.Tokens(textoFactura);
        var b = new HashSet<string>(TextoProducto.Tokens(textoCompra), StringComparer.Ordinal);
        if (a.Count == 0 || b.Count == 0) return false;

        foreach (var t in a)
        {
            if (t.Length < 3) continue;
            if (b.Contains(t)) return true;
            // prefijo razonable (mani/manies, sesamo/sesamos)
            foreach (var u in b)
            {
                if (u.Length < 3) continue;
                var min = Math.Min(t.Length, u.Length);
                var max = Math.Max(t.Length, u.Length);
                if (min >= 4 && max - min <= 2
                    && (t.StartsWith(u, StringComparison.Ordinal) || u.StartsWith(t, StringComparison.Ordinal)))
                    return true;
            }
        }
        return false;
    }

    private static bool EsCodigoFiscalOBasura(string candidato)
    {
        if (string.IsNullOrWhiteSpace(candidato)) return true;
        var c = candidato.Trim();
        if (c.Length <= 2) return true; // "RC", "NC", etc.
        var limpio = TextoProducto.Limpiar(c);
        return TokensFiscales.Contains(limpio)
               || limpio is "rc" or "nc" or "nd" or "fc" or "fa" or "fb" or "fac";
    }

    private static bool EsDescripcionProductoValida(string desc)
    {
        if (string.IsNullOrWhiteSpace(desc) || desc.Length < 4) return false;
        if (EsLineaNoProducto(desc)) return false;

        var letras = desc.Count(char.IsLetter);
        var simbolos = desc.Count(c => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c));
        // Basura OCR: "/// [,M ES + Pal!" — más símbolos que letras o casi sin letras
        if (letras < 4) return false;
        if (simbolos > letras) return false;
        if (desc.Length >= 8 && letras * 2 < desc.Length) return false;

        var tokens = TextoProducto.Tokens(desc);
        if (tokens.Count == 0) return false;
        // Evitar filas que son solo "IVA", "TOTAL", etc.
        if (tokens.Count == 1 && (tokens[0].Length <= 5 || DescripcionesProhibidas.Contains(tokens[0]) || TokensFiscales.Contains(tokens[0])))
            return false;
        // Al menos un token con 4+ letras (nombre real de producto)
        if (!tokens.Any(t => t.Count(char.IsLetter) >= 4)) return false;

        // Un solo token corto/raro suele ser basura OCR ("vozorr", "IFIES")
        if (tokens.Count == 1 && tokens[0].Length < 8) return false;

        // Restos de encabezado de columnas
        if (tokens.All(t => t is "dto" or "importe" or "precio" or "codigo" or "cant"
                or "cantidad" or "descripcion" or "pad" or "aia" or "cerro" or "mon"))
            return false;

        return true;
    }

    private static bool EsSoloDigitos(string s) => s.Length > 0 && s.All(char.IsDigit);

    private static string ExtraerDescripcion(string linea, List<(decimal Valor, int Index, int Length)> nums)
    {
        // Sacamos $ y los números (de atrás hacia adelante para no romper índices)
        var chars = linea.ToCharArray();
        var mask = new bool[chars.Length];
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] == '$') mask[i] = true;
        }
        foreach (var n in nums)
        {
            for (var i = n.Index; i < n.Index + n.Length && i < mask.Length; i++)
                mask[i] = true;
        }

        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < chars.Length; i++)
        {
            if (mask[i]) { if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' '); continue; }
            sb.Append(chars[i]);
        }
        var s = Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        // Limpiar restos de % IVA sueltos al final
        s = Regex.Replace(s, @"\b\d+(?:[.,]\d+)?\s*%?\s*$", "").Trim();
        return s;
    }

    private static void AsignarCantidadYPrecios(
        List<(decimal Valor, int Index, int Length)> nums,
        string? codigo,
        out decimal? cant, out decimal? precio, out decimal? importe)
    {
        cant = null;
        precio = null;
        importe = null;
        if (nums.Count == 0) return;

        // Si el primer número es el código del artículo, no usarlo como cantidad
        var utiles = nums.ToList();
        if (!string.IsNullOrEmpty(codigo) && EsSoloDigitos(codigo)
            && utiles.Count > 0
            && utiles[0].Valor == decimal.Parse(codigo, CultureInfo.InvariantCulture))
        {
            utiles.RemoveAt(0);
        }
        if (utiles.Count == 0) return;

        var valores = utiles.Select(n => n.Valor).ToList();

        // Cantidad: el primer número "chico" típico de qty/peso (no un precio de miles).
        // Preferir decimales de peso (2,350) o enteros/decimales <= 500 antes que precios.
        var candidatosQty = valores
            .Where(n => n > 0 && n <= 5000)
            .ToList();
        var pesos = candidatosQty.Where(n => n != Math.Truncate(n) && n < 500).ToList();
        if (pesos.Count > 0)
            cant = pesos[0];
        else
        {
            var chicos = candidatosQty.Where(n => n <= 500).ToList();
            if (chicos.Count > 0)
                cant = chicos[0];
            else if (candidatosQty.Count > 0 && valores.Count >= 2)
                cant = candidatosQty[0]; // ej. 2000 unidades si hay más números después
        }

        // Importe / precio: montos grandes (precios AR típicos), excluyendo la cantidad elegida
        var cantLocal = cant;
        var grandes = valores
            .Where(n => n >= 50)
            .Where(n => !cantLocal.HasValue || Math.Abs(n - cantLocal.Value) > 0.001m)
            .OrderByDescending(n => n)
            .ToList();
        if (grandes.Count >= 2)
        {
            importe = grandes[0];
            precio = grandes[1];
            // Si el "precio" quedó mayor que el importe, invertir
            if (precio > importe)
                (precio, importe) = (importe, precio);
        }
        else if (grandes.Count == 1)
        {
            importe = grandes[0];
            if (cant.HasValue && cant.Value > 0 && importe.Value / cant.Value >= 1)
                precio = Math.Round(importe.Value / cant.Value, 2);
        }

        if (precio.HasValue && cant.HasValue && Math.Abs(precio.Value - cant.Value) < 0.001m)
            precio = null;
    }

    private static bool EsRuido(string linea)
    {
        if (EsLineaNoProducto(linea)) return true;

        var t = TextoProducto.Limpiar(linea);
        if (t.Length == 0) return true;

        string[] exactos =
        {
            "cuit", "iva", "cae", "factura", "remito", "total", "subtotal", "descuento",
            "domicilio", "telefono", "whatsapp", "codigo", "descripcion", "cantidad",
            "precio", "importe", "alicuota", "bonif", "unidad", "u medida"
        };
        if (exactos.Any(r => t == r)) return true;

        string[] prefijos =
        {
            "cuit ", "cae ", "vto cae", "vto. cae", "factura a", "factura b", "factura c",
            "razon social", "condicion de venta", "responsable inscripto", "iva responsable",
            "importe total", "importe neto", "neto gravado", "sub total", "subtotal",
            "inicio de actividades", "ingresos brutos", "ing brutos", "perc ", "percep ",
            "percepcion", "retencion", "impuesto", "son pesos", "codigo descripcion",
            "precio unitario", "alicuota iva", "forma de pago", "cuenta corriente",
            "punto de venta", "comp nro", "fecha de emision", "fecha emision",
            "original", "duplicado", "planilla control", "sucursal", "comentarios",
            "flete", "gerente", "responsable administrativo", "responsable sushi",
            "rc ", "nc ", "nota de credito", "comprobante", "condiciones de venta",
            "cond de pago", "cond:de pago", "telefono", "domicilio de entrega",
            "bultos ", "afip observa", "siempre", "las devoluciones", "este comprobante",
            "emitir cheques", "hoja ", "vendedor", "cuenta n", "son pesos", "pesos ciento",
            "ciento ocho", "quinientos", "importante", "con el pago", "con pago",
            "afip ", "arca "
        };
        if (prefijos.Any(r => t.StartsWith(r))) return true;
        if (t.Contains("son pesos") || t.Contains("pesos ciento") || t.Contains("recibo oficial"))
            return true;
        if (t.Contains("actualizo la version") || t.Contains("actualizo version"))
            return true;

        // Solo CUIT / números fiscales
        if (Regex.IsMatch(t, @"^\d{2}\s*\d{8}\s*\d$")) return true;

        // Direcciones / CP / "Capital Federal" sin pinta de ítem
        if (Regex.IsMatch(t, @"\b(capital federal|ciudad autonoma|buenos aires|san martin|caseros)\b")
            && !RxUnidadMedida.IsMatch(linea)
            && !PareceLineaItemEstructurada(linea))
            return true;

        // "15 dias fecha factura", condiciones de pago
        if (Regex.IsMatch(t, @"\bdias\b.*\b(fecha|factura|venta|pago)\b")) return true;

        // Poco texto alfabético significativo (basura OCR)
        var tokens = TextoProducto.Tokens(linea);
        if (tokens.Count == 0) return true;
        if (tokens.Count == 1 && tokens[0].Length <= 3) return true;

        return false;
    }

    private static List<(decimal Valor, int Index, int Length)> ExtraerNumerosConPosicion(string texto)
    {
        var list = new List<(decimal, int, int)>();
        foreach (Match m in RxNumero.Matches(texto))
        {
            if (TryParseNumeroAr(m.Value, out var n) && n > 0)
                list.Add((n, m.Index, m.Length));
        }
        return list;
    }

    private static bool TryParseNumeroAr(string raw, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var s = raw.Trim().Replace(" ", "").TrimEnd('.');

        if (s.Contains(',') && s.Contains('.'))
        {
            if (s.LastIndexOf(',') > s.LastIndexOf('.'))
                s = s.Replace(".", "").Replace(',', '.');
            else
                s = s.Replace(",", "");
        }
        else if (s.Contains(','))
        {
            var parts = s.Split(',');
            if (parts.Length == 2 && parts[1].Length == 3 && parts[0].Length <= 2)
                s = parts[0] + "." + parts[1]; // peso/qty AR: 2,350 / 29,640
            else if (parts.Length == 2 && parts[1].Length == 3 && parts[0].Length >= 3)
                s = parts[0] + parts[1]; // miles sin decimal: 158,678
            else if (parts.Length == 2)
                s = parts[0] + "." + parts[1]; // 1763,09 / 1,5
            else
                s = s.Replace(".", "").Replace(',', '.');
        }

        return decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }
}
