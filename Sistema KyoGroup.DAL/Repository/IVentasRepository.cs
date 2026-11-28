using SistemaKyoGroup.DAL.Grid;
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
    // Listas para las grillas (protocolo DataTables: orden y filtros por columna; los índices son los de las columnas de la grilla).
    Task<GridResult<VentaTransaccionalListItemDto>> HistorialGridAsync(GridQuery query, int? idLocal, DateTime? desde, DateTime? hasta, IReadOnlyCollection<int>? locales = null);
    // Ventas cargadas: el resumen usa los mismos filtros que la grilla (fechas, local, columnas y búsqueda), no solo la página.
    Task<GridResultConResumen<VentaOperacionListItemDto, VentaOperacionesResumenDto>> OperacionesGridAsync(GridQuery query, int? idLocal, DateTime? desde, DateTime? hasta, IReadOnlyCollection<int>? locales = null);
    // Control diario y diferencias de cobro se calculan en el momento: la grilla filtra, ordena y pagina sobre ese resultado.
    // El resumen trae los totales de todo el período (sin los filtros de columna).
    Task<GridResultConResumen<VentaConciliacionDto, VentaControlDiarioDto>> ConciliacionesGridAsync(GridQuery query, int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null);
    Task<GridResultConResumen<VentaAjusteDto, VentaDiferenciasCobroDto>> AjustesGridAsync(GridQuery query, int? idLocal, DateTime? desde, DateTime? hasta, IReadOnlyCollection<int>? locales = null);
    Task<VentaOperacionDetalleDto?> ObtenerOperacionAsync(long id, IReadOnlyCollection<int>? locales = null);
    Task<VentaDashboardCompletoDto> DashboardAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null);
    Task<List<VentaSnapshotDiarioDto>> SerieDiariaAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null);
    Task<List<VentaDimensionDto>> CanalesAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null);
    Task<List<VentaMedioPagoResumenDto>> MediosAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null);
    Task<List<VentaDimensionDto>> LocalesAsync(DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null);
    Task<VentaClienteRankingDto> RankingClientesAsync(
        int pagina, int tamano, int? idLocal, DateTime desde, DateTime hasta,
        string? buscar, string? orden, IReadOnlyCollection<int>? locales = null);
    Task<VentaPaginaDto<VentaOperacionListItemDto>> RankingClienteVentasAsync(
        string clave, int pagina, int tamano, int? idLocal, DateTime desde, DateTime hasta,
        IReadOnlyCollection<int>? locales = null);
    Task<VentaControlDiarioDto> ConciliacionesAsync(int? idLocal, DateTime desde, DateTime hasta, IReadOnlyCollection<int>? locales = null);
    Task<VentaDiferenciasCobroDto> AjustesAsync(int pagina, int tamano, int? idLocal, DateTime? desde, DateTime? hasta, string? estado, IReadOnlyCollection<int>? locales = null);
    Task<VentaPaginaDto<VentaIncidenciaDto>> IncidenciasAsync(int pagina, int tamano, int? idLocal, string? estado, string? severidad, IReadOnlyCollection<int>? locales = null);
    Task<bool> ResolverIncidenciaAsync(long id, string estado, int idUsuario, IReadOnlyCollection<int>? locales = null);

    // Borrado manual. Devuelve false si no existe; lanza UnauthorizedAccessException si el local no está entre los permitidos.
    Task<bool> EliminarImportacionAsync(int id, int idUsuario, IReadOnlyCollection<int> locales);
    Task<bool> EliminarOperacionAsync(long id, int idUsuario, IReadOnlyCollection<int> locales);
    // Borrado de varios elementos a la vez. Lo que no existe, es de un local no asignado o falla se informa en Fallidos.
    Task<VentaEliminacionMasivaDto> EliminarImportacionesMasivoAsync(IReadOnlyCollection<int> ids, int idUsuario, IReadOnlyCollection<int> locales);
    Task<VentaEliminacionMasivaDto> EliminarOperacionesMasivoAsync(IReadOnlyCollection<long> ids, int idUsuario, IReadOnlyCollection<int> locales);
}
