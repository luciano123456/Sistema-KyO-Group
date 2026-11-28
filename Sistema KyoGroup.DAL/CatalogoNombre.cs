using System.Globalization;
using System.Text;

namespace SistemaKyoGroup.DAL;

public static class CatalogoNombre
{
    public static string Normalizar(string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return "";
        var s = nombre.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }
}
