using SistemaKyoGroup.DAL.Grid;
using SistemaKyoGroup.Models.RankingVentas;

namespace SistemaKyoGroup.BLL.Service;

public interface IRankingVentasService
{
    Task<RankingVentaConfirmBatchResultDto> ConfirmarImportacionAsync(IEnumerable<RankingVentaConfirmArchivoDto> archivos, int idUsuario, bool reemplazarSiExiste, bool crearRubrosFaltantes);
    Task<GridResult<RankingVentaImportacionListItem>> ListarPaginado(GridQuery query, DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio);
    Task<RankingVentaKpiIndexDto> ObtenerKpisIndex(DateTime? desde, DateTime? hasta);
    Task<RankingVentaImportacionDetalleDto?> ObtenerDetalle(int id);
    Task<bool> Eliminar(int id, int idUsuario);
    Task<RankingVentaPreviewArchivoDto> EnriquecerPreviewAsync(RankingVentaPreviewArchivoDto preview);
    Task<RankingVentaConfirmResultDto> ConfirmarArchivoAsync(RankingVentaConfirmArchivoDto archivo, int idUsuario, bool reemplazarSiExiste);
    Task<RankingVentaResumenDto> Resumen(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio);
    Task<List<RankingVentaSeriePunto>> SerieDiaria(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio);
    Task<List<RankingVentaSeriePunto>> ComparativaLocales(DateTime? desde, DateTime? hasta, int idUnidadNegocio);
    Task<List<RankingVentaRubroPunto>> PorRubro(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio);
    Task<List<RankingVentaTopProducto>> TopProductos(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, int top = 25);
    Task<RankingVentaMatrizMensualDto> MatrizMensual(int anio, int mes, int idLocal, int idUnidadNegocio);
}
