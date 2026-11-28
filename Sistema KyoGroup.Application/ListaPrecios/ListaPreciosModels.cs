using System.Globalization;
using System.Text.RegularExpressions;

namespace SistemaKyoGroup.Application.ListaPrecios;

/// <summary>Roles posibles de cada columna de una lista de precios.</summary>
public static class RolColumna
{
    public const string Codigo = "codigo";
    public const string Descripcion = "descripcion";
    public const string Presentacion = "presentacion";
    public const string Categoria = "categoria";
    /// <summary>Precio total (Costo en el sistema).</summary>
    public const string Precio = "precio";
    /// <summary>Precio por unidad ya calculado por el proveedor.</summary>
    public const string PrecioUnitario = "precioUnitario";
    public const string Cantidad = "cantidad";
    public const string Descuento = "descuento";
    public const string Ignorar = "ignorar";
}

/// <summary>Hoja tal cual se leyó del archivo (celdas: string, double o null).</summary>
public sealed class HojaCruda
{
    public string Nombre { get; set; } = "";
    public List<object?[]> Filas { get; } = new();
    public bool EsPdf { get; set; }
}

public sealed class TablaDetectada
{
    public string Id { get; set; } = "";
    public string Hoja { get; set; } = "";
    public string Titulo { get; set; } = "";
    public List<string> Encabezados { get; set; } = new();
    public List<string> Roles { get; set; } = new();
    public List<object?[]> Filas { get; set; } = new();
    /// <summary>Índice en <see cref="Secciones"/> por fila (-1 = sin sección).</summary>
    public List<int> FilaSeccion { get; set; } = new();
    public List<string> Secciones { get; set; } = new();
    /// <summary>Si el encabezado dice "Descuento 10%": porcentaje fijo que aplica a toda la tabla.</summary>
    public decimal? DescuentoFijo { get; set; }
    public string? Nota { get; set; }
    public bool Inferida { get; set; }
    /// <summary>El mapeo no es seguro: el usuario debe confirmar qué columna es nombre/precio.</summary>
    public bool RequiereRevision { get; set; }
    /// <summary>Preguntas/avisos en español para mostrar arriba de la grilla.</summary>
    public List<string> Dudas { get; set; } = new();
    /// <summary>Paralelo a <see cref="Roles"/>: true = la asignación es dudosa (encabezado débil o inferido).</summary>
    public List<bool> RolesDudosos { get; set; } = new();
}

public sealed class ProveedorSugerido
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public int Score { get; set; }
    public string Motivo { get; set; } = "";
}

/// <summary>Sugerencia principal (auto-selección) + lista de opciones para elegir a mano.</summary>
public sealed record ResultadoSugerencias(ProveedorSugerido? Principal, List<ProveedorSugerido> Lista);

public sealed class ArchivoAnalizado
{
    public string Archivo { get; set; } = "";
    public string Tipo { get; set; } = "";
    public long Bytes { get; set; }
    public List<TablaDetectada> Tablas { get; set; } = new();
    public List<string> Avisos { get; set; } = new();
    public ProveedorSugerido? ProveedorSugerido { get; set; }
    public List<ProveedorSugerido> Sugerencias { get; set; } = new();
    public List<string> TextosCabecera { get; set; } = new();
}

/// <summary>Conversión tolerante de celdas a número (formato AR "1.234,56" y US "1,234.56").</summary>
public static class NumeroLista
{
    private static readonly Regex RxNumerico = new(
        @"^\s*(?:ARS|AR\$|U\$S|USD|\$)?\s*-?\s*\(?\s*[\d.,\s]*\d[\d.,\s]*\)?\s*(?:\$|%|ARS|USD)?\s*$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool TryParse(object? v, out decimal n)
    {
        n = 0;
        switch (v)
        {
            case null: return false;
            case double d:
                if (double.IsNaN(d) || double.IsInfinity(d)) return false;
                n = (decimal)d; return true;
            case decimal m: n = m; return true;
            case int i: n = i; return true;
            case long l: n = l; return true;
            case string s: return TryParseTexto(s, out n);
            default: return false;
        }
    }

    public static bool TryParseTexto(string? s, out decimal n)
    {
        n = 0;
        if (string.IsNullOrWhiteSpace(s)) return false;
        if (!RxNumerico.IsMatch(s)) return false;

        var neg = s.Contains('-') || (s.Contains('(') && s.Contains(')'));
        var sb = new System.Text.StringBuilder();
        foreach (var c in s)
            if (char.IsDigit(c) || c == '.' || c == ',') sb.Append(c);
        var t = sb.ToString().Trim('.', ',');
        if (t.Length == 0) return false;

        var lastDot = t.LastIndexOf('.');
        var lastCom = t.LastIndexOf(',');
        string normal;

        if (lastDot >= 0 && lastCom >= 0)
        {
            // el último separador es el decimal
            var dec = lastDot > lastCom ? '.' : ',';
            var mil = dec == '.' ? ',' : '.';
            normal = t.Replace(mil.ToString(), "").Replace(dec, '.');
        }
        else if (lastCom >= 0)
        {
            normal = SeparadorUnico(t, ',');
        }
        else if (lastDot >= 0)
        {
            normal = SeparadorUnico(t, '.');
        }
        else normal = t;

        if (!decimal.TryParse(normal, NumberStyles.Number, CultureInfo.InvariantCulture, out n)) return false;
        if (neg) n = -n;
        return true;
    }

    /// <summary>Un solo tipo de separador: ¿miles ("1.200", "1.234.567") o decimal ("12,5")?</summary>
    private static string SeparadorUnico(string t, char sep)
    {
        var partes = t.Split(sep);
        if (partes.Length > 2) return string.Concat(partes);            // 1.234.567 → miles
        var ent = partes[0];
        var frac = partes[1];
        if (frac.Length == 3 && ent.Length is >= 1 and <= 3 && ent != "0") return ent + frac;   // 1.200 → 1200
        return ent + "." + frac;
    }

    /// <summary>Texto de la celda sin espacios raros (null si vacío).</summary>
    public static string? Texto(object? v)
    {
        switch (v)
        {
            case null: return null;
            case string s:
                var t = s.Replace('\u00A0', ' ').Trim();
                return t.Length == 0 ? null : Regex.Replace(t, @"\s+", " ");
            case double d:
                return d == Math.Floor(d) && Math.Abs(d) < 1e15
                    ? ((long)d).ToString(CultureInfo.InvariantCulture)
                    : d.ToString("0.########", CultureInfo.InvariantCulture);
            case DateTime dt: return dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            default: return Convert.ToString(v, CultureInfo.InvariantCulture)?.Trim();
        }
    }
}
