using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SistemaKyoGroup.Application.RecetasImport;

// =====================================================================
// Lo que se lee del Excel (plantilla: hojas SUBRECETAS / COMP_SUBRECETAS o RECETAS / COMP_RECETAS)
// =====================================================================

/// <summary>Una fila de la hoja SUBRECETAS o RECETAS.</summary>
public sealed class ImpCabecera
{
    public int Fila { get; set; }
    public string Sku { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string? Categoria { get; set; }
    public string Unidad { get; set; } = "";
    /// <summary>Null si la celda está vacía o no es un número.</summary>
    public decimal? Rinde { get; set; }
    public string RindeTexto { get; set; } = "";
}

/// <summary>Una fila de COMP_SUBRECETAS o COMP_RECETAS: el padre lleva un componente en una cantidad.</summary>
public sealed class ImpLineaLeida
{
    public int Fila { get; set; }
    public string SkuPadre { get; set; } = "";
    /// <summary>"I" insumo, "S" subreceta, "" si no se entiende.</summary>
    public string Tipo { get; set; } = "";
    public string TipoTexto { get; set; } = "";
    public string SkuComponente { get; set; } = "";
    public decimal? Cantidad { get; set; }
    public string CantidadTexto { get; set; } = "";
}

public sealed class ImpLectura
{
    public string? Error { get; set; }
    public string Archivo { get; set; } = "";
    public bool EsSubrecetas { get; set; }
    public string HojaCabecera { get; set; } = "";
    public string HojaComposicion { get; set; } = "";
    public List<ImpCabecera> Cabeceras { get; set; } = new();
    public List<ImpLineaLeida> Lineas { get; set; } = new();
    /// <summary>Solo al importar recetas: SKUs de la hoja SUBRECETAS (para avisar "importá primero las subrecetas").</summary>
    public HashSet<string> SkusSubrecetasHoja { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Avisos { get; set; } = new();
}

// =====================================================================
// Lo que ya hay en el sistema
// =====================================================================

public sealed record ImpInsumo(int Id, string Nombre, string Sku, string Unidad, decimal Costo);

public sealed record ImpLineaExistente(char Tipo, int IdDestino, decimal Cantidad);

/// <summary>Una subreceta o receta que ya está cargada.</summary>
public sealed record ImpExistente(int Id, string Sku, string Nombre, int IdUnidadMedida, string Unidad, decimal? Rinde, decimal CostoUnitario,
    IReadOnlyList<ImpLineaExistente> Lineas);

public sealed record ImpUnidad(int Id, string Nombre);

public sealed class ImpCatalogos
{
    public List<ImpInsumo> Insumos { get; set; } = new();
    /// <summary>Subrecetas del sistema (de la unidad de negocio elegida).</summary>
    public List<ImpExistente> Subrecetas { get; set; } = new();
    /// <summary>Recetas del sistema (solo se cargan al importar recetas).</summary>
    public List<ImpExistente> Recetas { get; set; } = new();
    public List<ImpUnidad> Unidades { get; set; } = new();
    /// <summary>Nombres de las categorías que ya existen (de recetas o de subrecetas, según lo que se importe).</summary>
    public List<string> Categorias { get; set; } = new();
}

public sealed class ImpOpciones
{
    public bool EsSubrecetas { get; set; }
    public bool ActualizarExistentes { get; set; } = true;
}

// =====================================================================
// Plan de escritura (lo que se guarda al confirmar)
// =====================================================================

public sealed class ImpLineaPlan
{
    /// <summary>'I' insumo, 'S' subreceta.</summary>
    public char Tipo { get; set; }
    public int IdDestino { get; set; }
    /// <summary>Subreceta que se crea o actualiza en esta misma importación (su Id se conoce recién al guardar).</summary>
    public string? KeySub { get; set; }
    public decimal Cantidad { get; set; }
    public decimal CostoUnitario { get; set; }
    public decimal Subtotal { get; set; }
}

public sealed class ImpUnidadPlan
{
    public string Key { get; set; } = "";
    public string Sku { get; set; } = "";
    public string Nombre { get; set; } = "";
    public int? IdExistente { get; set; }
    public int IdUnidadMedida { get; set; }
    public string? Categoria { get; set; }
    public decimal Rendimiento { get; set; }
    public decimal CostoInsumos { get; set; }
    public decimal CostoSubrecetas { get; set; }
    public decimal CostoPorcion { get; set; }
    public decimal CostoUnitario { get; set; }
    public string Estado { get; set; } = "";
    public List<ImpLineaPlan> Lineas { get; set; } = new();
}

public sealed class ImpPlan
{
    public VMImportacionRecetas Preview { get; set; } = new();
    /// <summary>En orden de creación: las subrecetas que otras usan van antes que las que las usan.</summary>
    public List<ImpUnidadPlan> Unidades { get; set; } = new();
}

// =====================================================================
// Vista previa que ve la persona en el modal
// =====================================================================

public class VMImportacionRecetas
{
    public bool Ok { get; set; }
    public string? Error { get; set; }
    /// <summary>"recetas" o "subrecetas".</summary>
    public string Tipo { get; set; } = "recetas";
    public string Archivo { get; set; } = "";
    public string HojaCabecera { get; set; } = "";
    public string HojaComposicion { get; set; } = "";
    public bool PuedeConfirmar { get; set; }
    public string Confirmacion { get; set; } = "";

    public int Total { get; set; }
    public int Altas { get; set; }
    public int Actualizaciones { get; set; }
    public int SinCambios { get; set; }
    public int Omitidas { get; set; }
    public int Errores { get; set; }
    public int Bloqueadas { get; set; }
    public int SinPrecio { get; set; }

    public List<string> Avisos { get; set; } = new();
    public List<string> CategoriasNuevas { get; set; } = new();
    public List<VMImportacionFila> Filas { get; set; } = new();
}

public class VMImportacionFila
{
    /// <summary>Clave estable de la fila (el SKU normalizado).</summary>
    public string Clave { get; set; } = "";
    /// <summary>Fila de la hoja del Excel.</summary>
    public int FilaExcel { get; set; }
    public string Sku { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string? Categoria { get; set; }
    public decimal Rinde { get; set; }
    public string? Unidad { get; set; }
    /// <summary>alta | actualizacion | sinCambios | omitida | error | bloqueada</summary>
    public string Estado { get; set; } = "";
    public int? IdExistente { get; set; }
    public string? NombreExistente { get; set; }
    public int CantidadInsumos { get; set; }
    public int CantidadSubrecetas { get; set; }
    public decimal CostoPorcion { get; set; }
    public decimal CostoUnitario { get; set; }
    /// <summary>Orden en que se guarda (1 = primera). Las subrecetas que otras usan van antes.</summary>
    public int Orden { get; set; }
    /// <summary>Subrecetas de esta misma importación que esta fila necesita ("SKU · Nombre").</summary>
    public List<string> UsaDeEstaTanda { get; set; } = new();
    public List<string> Errores { get; set; } = new();
    public List<string> Advertencias { get; set; } = new();
    public List<VMImportacionLinea> Lineas { get; set; } = new();
}

public class VMImportacionLinea
{
    public int Fila { get; set; }
    /// <summary>insumo | subreceta | ""</summary>
    public string Tipo { get; set; } = "";
    public string Sku { get; set; } = "";
    public string? Nombre { get; set; }
    public decimal Cantidad { get; set; }
    public string? Unidad { get; set; }
    public decimal Costo { get; set; }
    public decimal Subtotal { get; set; }
    /// <summary>"sistema" (ya existe) o "tanda" (se crea o actualiza en esta importación).</summary>
    public string? Origen { get; set; }
    public string? Aviso { get; set; }
    public string? Error { get; set; }
}

// =====================================================================
// Texto
// =====================================================================

public static class ImpTexto
{
    public static string Limpiar(string? texto)
        => string.IsNullOrWhiteSpace(texto) ? "" : Regex.Replace(texto.Trim(), "\\s+", " ");

    public static string SinAcentos(string texto)
    {
        var form = texto.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(form.Length);
        foreach (var ch in form)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Solo letras y números en minúscula, sin acentos. Sirve para comparar encabezados y nombres.</summary>
    public static string Clave(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return "";
        var sb = new StringBuilder(texto.Length);
        foreach (var ch in SinAcentos(texto))
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
    }

    /// <summary>SKU tal cual se muestra: sin espacios de más y sin el ".0" que deja Excel en los números.</summary>
    public static string Sku(string? sku)
    {
        var s = Limpiar(sku);
        if (s.EndsWith(".0", StringComparison.Ordinal)) s = s[..^2];
        return s;
    }

    /// <summary>Clave para comparar SKUs (sin distinguir mayúsculas).</summary>
    public static string KeySku(string? sku) => Sku(sku).ToUpperInvariant();
}
