using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Ventas;

namespace SistemaKyoGroup.DAL.Repository;

public interface IVentasRepository
{
    Task<List<Local>> ListarLocalesAsync();
    Task<VentaImportacion?> BuscarImportacionAsync(int idLocal, string hash);
    Task<VentaImportacionResultadoDto> ConfirmarDetalleAsync(VentaTransaccionalPreviewDto preview, int idLocal, int idUsuario, bool reemplazar);
    Task<VentaImportacionResultadoDto> ConfirmarConsolidadoAsync(
        VentaConsolidadaPreviewDto preview,
        IReadOnlyDictionary<string, int> locales,
        int idUsuario,
        bool reemplazar);

    // locales: ids que puede ver el usuario (null = sin restricción). Un idLocal fuera de esa lista no devuelve nada.
    Task<VentaPaginaDto<VentaTransaccionalListItemDto>> HistorialAsync(int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, IReadOnlyCollection<int>? locales = null);
    Task<VentaPaginaDto<VentaOperacionListItemDto>> OperacionesAsync(int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? buscar, IReadOnlyCollection<int>? locales = null);
    Task<VentaOperacionDetalleDto?> ObtenerOperacionAsync(long id, IReadOnlyCollection<int>? locales = null);
    Task<VentaDashboardCompletoDto> DashboardAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null);
    Task<List<VentaSnapshotDiarioDto>> SerieDiariaAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null);
    Task<List<VentaDimensionDto>> CanalesAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null);
    Task<List<VentaMedioPagoResumenDto>> MediosAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null);
    Task<List<VentaDimensionDto>> LocalesAsync(DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null);
    Task<VentaControlDiarioDto> ConciliacionesAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null);
    Task<VentaDiferenciasCobroDto> AjustesAsync(int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? estado, IReadOnlyCollection<int>? locales = null);
    Task<VentaPaginaDto<VentaIncidenciaDto>> IncidenciasAsync(int pagina, int tamano, int? idLocal, string? estado, string? severidad, IReadOnlyCollection<int>? locales = null);
    Task<bool> ResolverIncidenciaAsync(long id, string estado, int idUsuario, IReadOnlyCollection<int>? locales = null);
}
