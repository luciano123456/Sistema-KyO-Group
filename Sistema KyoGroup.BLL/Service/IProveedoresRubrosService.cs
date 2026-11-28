using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.BLL.Service;

public interface IProveedoresRubrosService
{
    Task<bool> Actualizar(ProveedorRubro model);
    Task<bool> Eliminar(int id);
    Task<bool> Insertar(ProveedorRubro model);
    Task<ProveedorRubro?> Obtener(int id);
    Task<List<ProveedorRubro>> Listar();
    Task<List<ProveedorRubro>> CrearSiNoExisten(IEnumerable<string> nombres);
}
