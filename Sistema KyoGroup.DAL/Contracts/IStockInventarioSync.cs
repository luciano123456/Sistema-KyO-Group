using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Ventas;

namespace SistemaKyoGroup.DAL.Contracts;

public interface IStockInventarioSync
{
    Task AplicarCompraAsync(Compra compra, int idUsuario);
    Task RevertirCompraAsync(int idCompra, int idUsuario);
    Task AplicarVentaImportacionAsync(
        int idImportacion,
        IEnumerable<ImportacionesReceta> lineas,
        int idLocal,
        int idUnidadNegocio,
        DateTime fecha,
        int idUsuario);
    Task RevertirVentaImportacionAsync(int idImportacion, int idUsuario);
}
