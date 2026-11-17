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

    Task<VentaPaginaDto<VentaTransaccionalListItemDto>> HistorialAsync(int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta);
    Task<VentaPaginaDto<VentaOperacionListItemDto>> OperacionesAsync(int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? buscar);
    Task<VentaOperacionDetalleDto?> ObtenerOperacionAsync(long id);
    Task<VentaDashboardCompletoDto> DashboardAsync(int? idLocal, DateTime desde, DateTime hasta);
    Task<List<VentaSnapshotDiarioDto>> SerieDiariaAsync(int? idLocal, DateTime desde, DateTime hasta);
    Task<List<VentaDimensionDto>> CanalesAsync(int? idLocal, DateTime desde, DateTime hasta);
    Task<List<VentaMedioPagoResumenDto>> MediosAsync(int? idLocal, DateTime desde, DateTime hasta);
    Task<List<VentaDimensionDto>> LocalesAsync(DateTime desde, DateTime hasta);
    Task<List<VentaConciliacionDto>> ConciliacionesAsync(int? idLocal, DateTime desde, DateTime hasta, int idUsuario);
    Task<VentaPaginaDto<VentaAjusteDto>> AjustesAsync(int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? estado);
    Task<VentaPaginaDto<VentaIncidenciaDto>> IncidenciasAsync(int pagina, int tamano, string? estado, string? severidad);
    Task<bool> ResolverIncidenciaAsync(long id, string estado, int idUsuario);
}
