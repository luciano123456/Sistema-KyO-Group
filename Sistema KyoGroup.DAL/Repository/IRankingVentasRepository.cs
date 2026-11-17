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
    // locales: ids que puede ver el usuario (null = sin restricción). Un idLocal fuera de esa lista no devuelve nada.
    Task<GridResult<RankingVentaImportacionListItem>> ListarPaginado(GridQuery query, DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int>? locales = null);
    Task<RankingVentaKpiIndexDto> ObtenerKpisIndexAsync(DateTime? desde, DateTime? hasta, IReadOnlyCollection<int>? locales = null);
    Task<RankingVentaImportacionDetalleDto?> ObtenerDetalleAsync(int id, IReadOnlyCollection<int>? locales = null);
    Task<(bool Ok, int Id, string? Error, bool Reemplazo)> GuardarImportacionAsync(
        Importacion cabecera,
        List<ImportacionesReceta> lineas,
        bool reemplazarSiExiste,
        int idUsuario);
    Task<bool> EliminarAsync(int id, int idUsuario, IReadOnlyCollection<int>? locales = null);
    Task<List<Local>> ListarLocalesAsync();
    Task<Dictionary<string, Receta>> MapRecetasPorSkuAsync(int? idUnidadNegocio = null);
    Task<Dictionary<string, RankingVentaInsumoMatchInfo>> MapInsumosPorSkuAsync(int? idUnidadNegocio = null);
    Task<RankingVentaResumenDto> ObtenerResumenAsync(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int>? locales = null);
    Task<List<RankingVentaSeriePunto>> ObtenerSerieDiariaAsync(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int>? locales = null);
    Task<List<RankingVentaSeriePunto>> ObtenerComparativaLocalesAsync(DateTime? desde, DateTime? hasta, int idUnidadNegocio, IReadOnlyCollection<int>? locales = null);
    Task<List<RankingVentaRubroPunto>> ObtenerPorRubroAsync(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int>? locales = null);
    Task<List<RankingVentaTopProducto>> ObtenerTopProductosAsync(DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio, int top = 25, IReadOnlyCollection<int>? locales = null);
    Task<RankingVentaMatrizMensualDto> ObtenerMatrizMensualAsync(int anio, int mes, int idLocal, int idUnidadNegocio, IReadOnlyCollection<int>? locales = null);
}
