using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.BLL.Service;

public interface IInsumosTipoService
{
    Task<bool> Eliminar(int id);
    Task<bool> Actualizar(InsumosTipo model);
    Task<bool> Insertar(InsumosTipo model);
    Task<InsumosTipo?> Obtener(int id);
    Task<List<InsumosTipo>> Listar();
    Task<List<InsumosTipo>> CrearSiNoExisten(IEnumerable<string> nombres);
}
