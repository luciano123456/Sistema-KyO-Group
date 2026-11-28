using SistemaKyoGroup.BLL.Common;
using SistemaKyoGroup.DAL.Repository;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Pedidos;

namespace SistemaKyoGroup.BLL.Service;

public class PedidosService : IPedidosService
{
    private readonly IPedidosRepository _repo;

    public PedidosService(IPedidosRepository repo) => _repo = repo;

    public Task<List<PedidoListItemDto>> Listar(int idLocal, string? estado) => _repo.Listar(idLocal, estado);
    public Task<PedidoDetalleDto?> Obtener(int id) => _repo.Obtener(id);
    public Task<PedidoSugeridoDto> Sugerir(int idLocal, DateTime desde, DateTime hasta, int diasCubiertos)
        => _repo.Sugerir(idLocal, desde, hasta, diasCubiertos);
    public Task<List<PedidoComparativaLineaDto>> Comparativa(int idLocal, bool soloAbiertos)
        => _repo.Comparativa(idLocal, soloAbiertos);
    public Task<PedidoDetalleDto?> ObtenerAbiertoLocal(int idLocal) => _repo.ObtenerAbiertoLocal(idLocal);
    public Task<List<InsumoCompraDto>> BuscarInsumos(string texto) => _repo.BuscarInsumos(texto);
    public Task<List<PedidoItemBusquedaDto>> Buscar(string texto, string? tipo) => _repo.Buscar(texto, tipo);
    public Task<List<PedidoItemBusquedaDto>> ListarCatalogo() => _repo.ListarCatalogo();
    public Task<List<PedidoEstadoCatalogo>> ListarEstados() => _repo.ListarEstados();
    public Task<PedidoEstadoCatalogo?> ObtenerEstado(int id) => _repo.ObtenerEstado(id);
    public Task<bool> InsertarEstado(string nombre) => _repo.InsertarEstado(nombre);
    public Task<bool> ActualizarEstado(int id, string nombre) => _repo.ActualizarEstado(id, nombre);
    public Task<bool> EliminarEstado(int id) => _repo.EliminarEstado(id);

    public async Task<ServiceResult> Guardar(PedidoGuardarDto dto, int idUsuario)
    {
        var r = await _repo.Guardar(dto, idUsuario);
        return r.Ok ? withId(ServiceResult.Success(r.Mensaje), r) : ServiceResult.Error(r.Mensaje);
    }

    public async Task<ServiceResult> GuardarAjustes(PedidoAjustesDto dto, int idUsuario)
    {
        var r = await _repo.GuardarAjustes(dto, idUsuario);
        return r.Ok ? withId(ServiceResult.Success(r.Mensaje), r) : ServiceResult.Error(r.Mensaje);
    }

    public async Task<ServiceResult> Anular(int id, int idUsuario)
    {
        var r = await _repo.Anular(id, idUsuario);
        return r.Ok ? withId(ServiceResult.Success(r.Mensaje), r) : ServiceResult.Error(r.Mensaje);
    }

    public async Task<ServiceResult> Eliminar(int id, int idUsuario)
    {
        var r = await _repo.Eliminar(id, idUsuario);
        return r.Ok ? withId(ServiceResult.Success(r.Mensaje), r) : ServiceResult.Error(r.Mensaje);
    }

    public async Task<ServiceResult> EmitirOrdenes(int idPedido, int idUsuario)
    {
        var r = await _repo.EmitirOrdenes(idPedido, idUsuario);
        return r.Ok ? withId(ServiceResult.Success(r.Mensaje), r) : ServiceResult.Error(r.Mensaje);
    }

    private static ServiceResult withId(ServiceResult s, PedidoResult r)
    {
        s.IdReferencia = r.Id;
        return s;
    }
}
