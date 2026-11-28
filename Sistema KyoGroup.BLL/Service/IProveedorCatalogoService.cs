using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.BLL.Service;

public interface IProveedorCatalogoService<T> where T : class, ICatalogoNombre, new()
{
    Task<bool> Actualizar(T model);
    Task<bool> Eliminar(int id);
    Task<bool> Insertar(T model);
    Task<T?> Obtener(int id);
    Task<List<T>> Listar();
    Task<List<T>> CrearSiNoExisten(IEnumerable<string> nombres);
}
