using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.Models.Ventas;

namespace SistemaKyoGroup.Application.Helpers;

public sealed class VentasExcelPreviewParser : IVentasExcelPreviewParser
{
    public VentasExcelPreviewDto Parse(Stream stream, string nombreArchivo) =>
        VentasExcelParser.Parse(stream, nombreArchivo);
}
