using System.Globalization;
using System.Linq.Expressions;
using System.Text.RegularExpressions;

namespace SistemaKyoGroup.DAL.Grid;

/// <summary>
/// Filtros por columna que se arman a partir de lo que el usuario escribe en la grilla.
/// Las expresiones se traducen a SQL (no se trae nada a memoria).
/// </summary>
public static class GridFilterExtensions
{
    private static readonly Regex FechaLatina = new(@"^(\d{1,2})[/\-.](\d{1,2})(?:[/\-.](\d{2,4}))?$", RegexOptions.Compiled);
    private static readonly Regex FechaIso = new(@"^(\d{4})-(\d{1,2})(?:-(\d{1,2}))?$", RegexOptions.Compiled);
    private static readonly Regex Numero = new(@"^(>=|<=|>|<|=)?\s*(-?[\d.,]+)$", RegexOptions.Compiled);
    private static readonly Regex MilesConPunto = new(@"^-?\d{1,3}(\.\d{3})+$", RegexOptions.Compiled);

    /// <summary>
    /// Fecha escrita como 17/11/2026, 17/11/26, 17/11, 2026-11-17, 2026 o solo el día (17).
    /// Lo que no se puede interpretar no filtra (así no se vacía la grilla mientras se escribe).
    /// </summary>
    public static IQueryable<T> FiltrarFecha<T>(this IQueryable<T> query, Expression<Func<T, DateTime>> fecha, string? texto)
    {
        if (!TryParseFecha(texto, out var dia, out var mes, out var anio)) return query;

        Expression? condicion = null;
        void Igual(string parte, int valor)
        {
            Expression igual = Expression.Equal(Expression.Property(fecha.Body, parte), Expression.Constant(valor));
            condicion = condicion is null ? igual : Expression.AndAlso(condicion, igual);
        }
        if (anio.HasValue) Igual(nameof(DateTime.Year), anio.Value);
        if (mes.HasValue) Igual(nameof(DateTime.Month), mes.Value);
        if (dia.HasValue) Igual(nameof(DateTime.Day), dia.Value);

        return condicion is null ? query : query.Where(Expression.Lambda<Func<T, bool>>(condicion, fecha.Parameters));
    }

    /// <summary>
    /// Número con operador opcional: 65040, 65.040,50, &gt;1000, &lt;=500, =0.
    /// Sin operador compara contra el valor exacto (con 1 centavo de margen).
    /// </summary>
    public static IQueryable<T> FiltrarNumero<T>(this IQueryable<T> query, Expression<Func<T, decimal>> valor, string? texto) =>
        FiltrarNumeroCore(query, valor, typeof(decimal), texto);

    /// <summary>Igual que el anterior para valores que pueden faltar: una fila sin valor nunca cumple la condición.</summary>
    public static IQueryable<T> FiltrarNumero<T>(this IQueryable<T> query, Expression<Func<T, decimal?>> valor, string? texto) =>
        FiltrarNumeroCore(query, valor, typeof(decimal?), texto);

    private static IQueryable<T> FiltrarNumeroCore<T>(IQueryable<T> query, LambdaExpression valor, Type tipo, string? texto)
    {
        var m = Numero.Match((texto ?? "").Trim());
        if (!m.Success || !TryParseNumero(m.Groups[2].Value, out var n)) return query;

        Expression Const(decimal d) => Expression.Constant(tipo == typeof(decimal) ? d : (decimal?)d, tipo);
        Expression cuerpo = m.Groups[1].Value switch
        {
            ">" => Expression.GreaterThan(valor.Body, Const(n)),
            ">=" => Expression.GreaterThanOrEqual(valor.Body, Const(n)),
            "<" => Expression.LessThan(valor.Body, Const(n)),
            "<=" => Expression.LessThanOrEqual(valor.Body, Const(n)),
            _ => Expression.AndAlso(
                Expression.GreaterThanOrEqual(valor.Body, Const(n - 0.005m)),
                Expression.LessThanOrEqual(valor.Body, Const(n + 0.005m)))
        };
        return query.Where(Expression.Lambda<Func<T, bool>>(cuerpo, valor.Parameters));
    }

    /// <summary>Fecha completa (día, mes y año); sirve para preguntar «¿qué período cubre este día?».</summary>
    public static bool TryParseFechaCompleta(string? texto, out DateTime fecha)
    {
        fecha = default;
        if (!TryParseFecha(texto, out var dia, out var mes, out var anio) || dia is null || mes is null || anio is null) return false;
        if (dia > DateTime.DaysInMonth(anio.Value, mes.Value)) return false;
        fecha = new DateTime(anio.Value, mes.Value, dia.Value);
        return true;
    }

    private static bool TryParseFecha(string? texto, out int? dia, out int? mes, out int? anio)
    {
        dia = mes = anio = null;
        var v = (texto ?? "").Trim();
        if (v.Length == 0) return false;

        var iso = FechaIso.Match(v);
        if (iso.Success)
        {
            anio = int.Parse(iso.Groups[1].Value, CultureInfo.InvariantCulture);
            mes = int.Parse(iso.Groups[2].Value, CultureInfo.InvariantCulture);
            if (iso.Groups[3].Success) dia = int.Parse(iso.Groups[3].Value, CultureInfo.InvariantCulture);
            return Valido(dia, mes, anio);
        }

        var latina = FechaLatina.Match(v);
        if (latina.Success)
        {
            dia = int.Parse(latina.Groups[1].Value, CultureInfo.InvariantCulture);
            mes = int.Parse(latina.Groups[2].Value, CultureInfo.InvariantCulture);
            if (latina.Groups[3].Success)
            {
                var a = int.Parse(latina.Groups[3].Value, CultureInfo.InvariantCulture);
                anio = a < 100 ? 2000 + a : a;
            }
            return Valido(dia, mes, anio);
        }

        if (!int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var solo)) return false;
        if (v.Length == 4) { anio = solo; return Valido(null, null, anio); }
        if (v.Length <= 2) { dia = solo; return Valido(dia, null, null); }
        return false;
    }

    private static bool Valido(int? dia, int? mes, int? anio) =>
        (dia is null || (dia >= 1 && dia <= 31)) &&
        (mes is null || (mes >= 1 && mes <= 12)) &&
        (anio is null || (anio >= 2000 && anio <= 2100));

    /// <summary>Acepta 65040, 65040.5, 65,5 y el formato argentino 65.040,50.</summary>
    private static bool TryParseNumero(string texto, out decimal numero)
    {
        var t = texto.Trim();
        if (t.Contains(','))
            t = t.Replace(".", "").Replace(',', '.');
        else if (MilesConPunto.IsMatch(t))
            t = t.Replace(".", "");
        return decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out numero);
    }
}
