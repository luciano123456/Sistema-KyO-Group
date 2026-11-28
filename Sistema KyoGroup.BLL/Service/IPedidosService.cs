using SistemaKyoGroup.BLL.Common;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Pedidos;

namespace SistemaKyoGroup.BLL.Service;

public interface IPedidosService
{
    Task<List<PedidoListItemDto>> Listar(int idLocal, string? estado);
    Task<PedidoDetalleDto?> Obtener(int id);
    Task<ServiceResult> Guardar(PedidoGuardarDto dto, int idUsuario);
    Task<ServiceResult> Anular(int id, int idUsuario);
    Task<ServiceResult> Eliminar(int id, int idUsuario);
    Task<PedidoSugeridoDto> Sugerir(int idLocal, DateTime desde, DateTime hasta, int diasCubiertos);
    Task<ServiceResult> EmitirOrdenes(int idPedido, int idUsuario);
    Task<List<PedidoComparativaLineaDto>> Comparativa(int idLocal, bool soloAbiertos);
    Task<ServiceResult> GuardarAjustes(PedidoAjustesDto dto, int idUsuario);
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
