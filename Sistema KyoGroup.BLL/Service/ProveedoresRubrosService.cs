using SistemaKyoGroup.DAL.Repository;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.BLL.Service;

public class ProveedoresRubrosService : IProveedoresRubrosService
{
    private readonly IProveedoresRubrosRepository _repo;

    public ProveedoresRubrosService(IProveedoresRubrosRepository repo)
    {
        _repo = repo;
    }

    public Task<bool> Actualizar(ProveedorRubro model) => _repo.Actualizar(model);
    public Task<bool> Eliminar(int id) => _repo.Eliminar(id);
    public Task<bool> Insertar(ProveedorRubro model) => _repo.Insertar(model);
    public Task<ProveedorRubro?> Obtener(int id) => _repo.Obtener(id);
    public Task<List<ProveedorRubro>> Listar() => _repo.ListarAsync();
    public Task<List<ProveedorRubro>> CrearSiNoExisten(IEnumerable<string> nombres) => _repo.CrearSiNoExistenAsync(nombres);
}
