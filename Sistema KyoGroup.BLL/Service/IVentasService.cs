using SistemaKyoGroup.Models.Ventas;

namespace SistemaKyoGroup.BLL.Service;

public interface IVentasExcelPreviewParser
{
    VentasExcelPreviewDto Parse(Stream stream, string nombreArchivo);
}

/// <summary>
/// <c>locales</c>: ids de los locales asignados al usuario. Todo se limita a esos locales;
/// un <c>idLocal</c> fuera de la lista no devuelve datos.
/// </summary>
public interface IVentasService
{
    Task<VentasExcelPreviewDto> PrevisualizarAsync(Stream stream, string nombreArchivo, int? idLocal);
    Task MarcarIdempotenciaAsync(VentasExcelPreviewDto preview, int? idLocal);
    Task<VentaImportacionResultadoDto> ConfirmarImportacionAsync(VentaImportacionRequestDto request, int idUsuario, IReadOnlyCollection<int> locales);
    Task<VentaPaginaDto<VentaTransaccionalListItemDto>> HistorialAsync(int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, IReadOnlyCollection<int> locales);
    Task<VentaPaginaDto<VentaOperacionListItemDto>> OperacionesAsync(int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? buscar, IReadOnlyCollection<int> locales);
    Task<VentaOperacionDetalleDto?> ObtenerOperacionAsync(long id, IReadOnlyCollection<int> locales);
    Task<VentaDashboardCompletoDto> DashboardAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int> locales);
    Task<List<VentaSnapshotDiarioDto>> SerieDiariaAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int> locales);
    Task<List<VentaDimensionDto>> CanalesAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int> locales);
    Task<List<VentaMedioPagoResumenDto>> MediosAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int> locales);
    Task<List<VentaDimensionDto>> LocalesAsync(DateTime desde, DateTime hasta, IReadOnlyCollection<int> locales);
    Task<VentaControlDiarioDto> ConciliacionesAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int> locales);
    Task<VentaDiferenciasCobroDto> AjustesAsync(int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? estado, IReadOnlyCollection<int> locales);
    Task<VentaPaginaDto<VentaIncidenciaDto>> IncidenciasAsync(int pagina, int tamano, int? idLocal, string? estado, string? severidad, IReadOnlyCollection<int> locales);
    Task<bool> ResolverIncidenciaAsync(long id, string estado, int idUsuario, IReadOnlyCollection<int> locales);
}
