using SistemaKyoGroup.DAL.Grid;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.RankingVentas;

namespace SistemaKyoGroup.DAL.Repository;

public interface IRankingVentasRepository
{
    Task EnsureTipoMaxiRestAsync();
    Task<int> ObtenerIdTipoMaxiRestAsync();
    Task<Importacion?> ObtenerPorLocalFechaAsync(int idLocal, DateTime fecha);
    Task<Importacion?> ObtenerConLineasAsync(int id);
    Task<GridResult<RankingVentaImportacionListItem>> ListarPaginado(GridQuery query, DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio);
    Task<RankingVentaKpiIndexDto> ObtenerKpisIndexAsync(DateTime? desde, DateTime? hasta);
    Task<RankingVentaImportacionDetalleDto?> ObtenerDetalleAsync(int id);
    Task<(bool Ok, int Id, string? Error, bool Reemplazo)> GuardarImportacionAsync(
        Importacion cabecera,
        List<ImportacionesReceta> lineas,
        bool reemplazarSiExiste,
        int idUsuario);
    Task<bool> EliminarAsync(int id, int idUsuario);
    Task<List<Local>> ListarLocalesAsync();
    Task<Dictionary<string, Receta>> MapRecetasPorSkuAsync(int? idUnidadNegocio = null);
    Task<Dictionary<string, RankingVentaInsumoMatchInfo>> MapInsumosPorSkuAsync(int? idUnidadNegocio = null);
    Task<RankingVentaResumenDto> ObtenerResumenAsync(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio);
    Task<List<RankingVentaSeriePunto>> ObtenerSerieDiariaAsync(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio);
    Task<List<RankingVentaSeriePunto>> ObtenerComparativaLocalesAsync(DateTime? desde, DateTime? hasta, int idUnidadNegocio);
    Task<List<RankingVentaRubroPunto>> ObtenerPorRubroAsync(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio);
    Task<List<RankingVentaTopProducto>> ObtenerTopProductosAsync(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, int top = 25);
    Task<RankingVentaMatrizMensualDto> ObtenerMatrizMensualAsync(int anio, int mes, int idLocal, int idUnidadNegocio);
}
