using SistemaKyoGroup.DAL.Repository;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.BLL.Service;

public class InsumosTipoService : IInsumosTipoService
{
    private readonly IInsumosTipoRepository _repo;

    public InsumosTipoService(IInsumosTipoRepository repo)
    {
        _repo = repo;
    }

    public Task<bool> Actualizar(InsumosTipo model) => _repo.Actualizar(model);
    public Task<bool> Eliminar(int id) => _repo.Eliminar(id);
    public Task<bool> Insertar(InsumosTipo model) => _repo.Insertar(model);
    public Task<InsumosTipo?> Obtener(int id) => _repo.Obtener(id);
    public Task<List<InsumosTipo>> Listar() => _repo.ListarAsync();
    public Task<List<InsumosTipo>> CrearSiNoExisten(IEnumerable<string> nombres) => _repo.CrearSiNoExistenAsync(nombres);
}
