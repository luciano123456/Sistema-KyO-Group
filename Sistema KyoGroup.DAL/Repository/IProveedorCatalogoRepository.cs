using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.DAL.Repository;

public interface IProveedorCatalogoRepository<T> where T : class, ICatalogoNombre, new()
{
    Task<bool> Eliminar(int id);
    Task<bool> Actualizar(T model);
    Task<bool> Insertar(T model);
    Task<T?> Obtener(int id);
    Task<List<T>> ListarAsync();
    Task<List<T>> CrearSiNoExistenAsync(IEnumerable<string> nombres);
}
