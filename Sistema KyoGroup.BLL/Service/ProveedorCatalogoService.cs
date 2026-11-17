using SistemaKyoGroup.DAL.Repository;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.BLL.Service;

public class ProveedorCatalogoService<T> : IProveedorCatalogoService<T>
    where T : class, ICatalogoNombre, new()
{
    private readonly IProveedorCatalogoRepository<T> _repo;

    public ProveedorCatalogoService(IProveedorCatalogoRepository<T> repo)
    {
        _repo = repo;
    }

    public Task<bool> Actualizar(T model) => _repo.Actualizar(model);
    public Task<bool> Eliminar(int id) => _repo.Eliminar(id);
    public Task<bool> Insertar(T model) => _repo.Insertar(model);
    public Task<T?> Obtener(int id) => _repo.Obtener(id);
    public Task<List<T>> Listar() => _repo.ListarAsync();
    public Task<List<T>> CrearSiNoExisten(IEnumerable<string> nombres) => _repo.CrearSiNoExistenAsync(nombres);
}
