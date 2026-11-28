using SistemaKyoGroup.DAL.Grid;
using SistemaKyoGroup.Models.RankingVentas;

namespace SistemaKyoGroup.BLL.Service;

/// <summary>
/// <c>locales</c>: ids de los locales asignados al usuario. Todo se limita a esos locales;
/// un <c>idLocal</c> fuera de la lista no devuelve datos.
/// </summary>
public interface IRankingVentasService
{
    Task<RankingVentaConfirmBatchResultDto> ConfirmarImportacionAsync(IEnumerable<RankingVentaConfirmArchivoDto> archivos, int idUsuario, bool reemplazarSiExiste, bool crearRubrosFaltantes, IReadOnlyCollection<int> locales);
    Task<GridResult<RankingVentaImportacionListItem>> ListarPaginado(GridQuery query, DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int> locales);
    Task<RankingVentaKpiIndexDto> ObtenerKpisIndex(DateTime? desde, DateTime? hasta, IReadOnlyCollection<int> locales);
    Task<RankingVentaImportacionDetalleDto?> ObtenerDetalle(int id, IReadOnlyCollection<int> locales);
    Task<bool> Eliminar(int id, int idUsuario, IReadOnlyCollection<int> locales);
    Task<RankingVentaPreviewArchivoDto> EnriquecerPreviewAsync(RankingVentaPreviewArchivoDto preview, IReadOnlyCollection<int> locales);
    Task<RankingVentaResumenDto> Resumen(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int> locales);
    Task<List<RankingVentaSeriePunto>> SerieDiaria(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int> locales);
    Task<List<RankingVentaSeriePunto>> ComparativaLocales(DateTime? desde, DateTime? hasta, int idUnidadNegocio, IReadOnlyCollection<int> locales);
    Task<List<RankingVentaRubroPunto>> PorRubro(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int> locales);
    Task<List<RankingVentaTopProducto>> TopProductos(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int> locales, int top = 25);
    Task<RankingVentaMatrizMensualDto> MatrizMensual(int anio, int mes, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int> locales);
}
