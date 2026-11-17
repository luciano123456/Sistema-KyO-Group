using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.DAL.Repository;

public interface ILocalesAsignadosRepository
{
    Task<List<Local>> ListarAsync(int idUsuario);
    Task<List<int>> IdsAsync(int idUsuario);
}

/// <summary>
/// Locales que puede ver un usuario, con la misma regla que la pantalla de asignaciones de Usuarios:
/// de cada unidad de negocio asignada, los locales elegidos; si no eligió ninguno de esa unidad, todos los de la unidad.
/// </summary>
public class LocalesAsignadosRepository : ILocalesAsignadosRepository
{
    private readonly SistemaKyoGroupContext _db;

    public LocalesAsignadosRepository(SistemaKyoGroupContext db) => _db = db;

    public static IQueryable<Local> Query(SistemaKyoGroupContext db, int idUsuario)
    {
        var unidades = db.UsuariosUnidadesNegocios.Where(u => u.IdUsuario == idUsuario).Select(u => u.IdUnidadNegocio);
        var elegidos = db.UsuariosLocales.Where(x => x.IdUsuario == idUsuario);
        return db.Locales.Where(l =>
            l.IdUnidadNegocio != null &&
            unidades.Contains(l.IdUnidadNegocio.Value) &&
            (elegidos.Any(x => x.IdLocal == l.Id) ||
             !elegidos.Any(x => x.IdLocalNavigation.IdUnidadNegocio == l.IdUnidadNegocio)));
    }

    public Task<List<Local>> ListarAsync(int idUsuario) =>
        Query(_db, idUsuario).AsNoTracking()
            .Include(l => l.IdUnidadNegocioNavigation)
            .OrderBy(l => l.Id)
            .ToListAsync();

    public Task<List<int>> IdsAsync(int idUsuario) =>
        Query(_db, idUsuario).Select(l => l.Id).ToListAsync();
}
