using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.DAL.Repository;

public interface IInsumosTipoRepository
{
    Task<bool> Eliminar(int id);
    Task<bool> Actualizar(InsumosTipo model);
    Task<bool> Insertar(InsumosTipo model);
    Task<InsumosTipo?> Obtener(int id);
    Task<List<InsumosTipo>> ListarAsync();
    Task<List<InsumosTipo>> CrearSiNoExistenAsync(IEnumerable<string> nombres);
}
