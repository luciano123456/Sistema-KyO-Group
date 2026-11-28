using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Pedidos;

namespace SistemaKyoGroup.DAL.Repository;

public interface IPedidosRepository
{
    Task<List<PedidoListItemDto>> Listar(int idLocal, string? estado);
    Task<PedidoDetalleDto?> Obtener(int id);
    Task<PedidoResult> Guardar(PedidoGuardarDto dto, int idUsuario);
    Task<PedidoResult> Anular(int id, int idUsuario);
    Task<PedidoResult> Eliminar(int id, int idUsuario);
    Task<PedidoSugeridoDto> Sugerir(int idLocal, DateTime desde, DateTime hasta, int diasCubiertos);
    Task<PedidoResult> EmitirOrdenes(int idPedido, int idUsuario);
    Task<List<PedidoComparativaLineaDto>> Comparativa(int idLocal, bool soloAbiertos);
    Task<PedidoResult> GuardarAjustes(PedidoAjustesDto dto, int idUsuario);
    Task<PedidoDetalleDto?> ObtenerAbiertoLocal(int idLocal);
    Task<List<InsumoCompraDto>> BuscarInsumos(string texto);
    Task<List<PedidoItemBusquedaDto>> Buscar(string texto, string? tipo);
    Task<List<PedidoItemBusquedaDto>> ListarCatalogo();
    Task<List<PedidoEstadoCatalogo>> ListarEstados();
    Task<PedidoEstadoCatalogo?> ObtenerEstado(int id);
    Task<bool> InsertarEstado(string nombre);
    Task<bool> ActualizarEstado(int id, string nombre);
    Task<bool> EliminarEstado(int id);
}
