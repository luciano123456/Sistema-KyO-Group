using SistemaKyoGroup.DAL.Repository;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.BLL.Service;

public interface ILocalesAsignadosService
{
    Task<List<Local>> ListarAsync(int idUsuario);
    Task<IReadOnlyCollection<int>> IdsAsync(int idUsuario);
}

public class LocalesAsignadosService : ILocalesAsignadosService
{
    private readonly ILocalesAsignadosRepository _repository;
    private readonly Dictionary<int, IReadOnlyCollection<int>> _ids = new();

    public LocalesAsignadosService(ILocalesAsignadosRepository repository) => _repository = repository;

    public Task<List<Local>> ListarAsync(int idUsuario) =>
        idUsuario > 0 ? _repository.ListarAsync(idUsuario) : Task.FromResult(new List<Local>());

    public async Task<IReadOnlyCollection<int>> IdsAsync(int idUsuario)
    {
        if (idUsuario <= 0) return Array.Empty<int>();
        if (!_ids.TryGetValue(idUsuario, out var ids))
            _ids[idUsuario] = ids = (await _repository.IdsAsync(idUsuario)).ToHashSet();
        return ids;
    }
}
