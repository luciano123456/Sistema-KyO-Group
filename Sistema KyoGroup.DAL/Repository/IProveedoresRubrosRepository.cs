using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.DAL.Repository;

public interface IProveedoresRubrosRepository
{
    Task<bool> Eliminar(int id);
    Task<bool> Actualizar(ProveedorRubro model);
    Task<bool> Insertar(ProveedorRubro model);
    Task<ProveedorRubro?> Obtener(int id);
    Task<List<ProveedorRubro>> ListarAsync();
    Task<List<ProveedorRubro>> CrearSiNoExistenAsync(IEnumerable<string> nombres);
}
