using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.DAL.Repository;

public class InsumosTipoRepository : IInsumosTipoRepository
{
    private readonly SistemaKyoGroupContext _db;

    public InsumosTipoRepository(SistemaKyoGroupContext db)
    {
        _db = db;
    }

    public async Task<bool> Actualizar(InsumosTipo model)
    {
        var existente = await _db.InsumosTipos.FirstOrDefaultAsync(x => x.Id == model.Id);
        if (existente == null) return false;
        var antes = existente.Nombre;
        existente.Nombre = model.Nombre;
        await _db.SaveChangesAsync();
        await EntidadHistorialHelper.LogNombreCatalogoAsync(
            _db, EntidadHistorialHelper.TipoInsumo, model.Id,
            EntidadHistorialHelper.AccionModificacion, $"tipo de insumo \"{existente.Nombre}\"", antes, existente.Nombre);
        return true;
    }

    public async Task<bool> Eliminar(int id)
    {
        var model = await _db.InsumosTipos.FirstAsync(c => c.Id == id);
        var nombre = model.Nombre;
        _db.InsumosTipos.Remove(model);
        await _db.SaveChangesAsync();
        await EntidadHistorialHelper.LogNombreCatalogoAsync(
            _db, EntidadHistorialHelper.TipoInsumo, id,
            EntidadHistorialHelper.AccionEliminacion, $"tipo de insumo \"{nombre}\"", nombre, null);
        return true;
    }

    public async Task<bool> Insertar(InsumosTipo model)
    {
        _db.InsumosTipos.Add(model);
        await _db.SaveChangesAsync();
        await EntidadHistorialHelper.LogNombreCatalogoAsync(
            _db, EntidadHistorialHelper.TipoInsumo, model.Id,
            EntidadHistorialHelper.AccionCreacion, $"tipo de insumo \"{model.Nombre}\"", null, model.Nombre);
        return true;
    }

    public Task<InsumosTipo?> Obtener(int id)
        => _db.InsumosTipos.FindAsync(id).AsTask();

    public Task<List<InsumosTipo>> ListarAsync()
        => _db.InsumosTipos.AsNoTracking().OrderBy(x => x.Nombre).ToListAsync();

    public async Task<List<InsumosTipo>> CrearSiNoExistenAsync(IEnumerable<string> nombres)
    {
        var existentes = await _db.InsumosTipos.ToListAsync();
        var map = existentes
            .GroupBy(r => CatalogoNombre.Normalizar(r.Nombre))
            .Where(g => g.Key.Length > 0)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var creados = new List<InsumosTipo>();
        foreach (var raw in nombres
            .Select(n => (n ?? "").Trim())
            .Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var key = CatalogoNombre.Normalizar(raw);
            if (key.Length == 0 || map.ContainsKey(key)) continue;
            var nombre = raw.Length > 80 ? raw[..80] : raw;
            var item = new InsumosTipo { Nombre = nombre };
            _db.InsumosTipos.Add(item);
            creados.Add(item);
            map[key] = item;
        }

        if (creados.Count == 0) return creados;
        await _db.SaveChangesAsync();
        foreach (var item in creados)
        {
            await EntidadHistorialHelper.LogNombreCatalogoAsync(
                _db, EntidadHistorialHelper.TipoInsumo, item.Id,
                EntidadHistorialHelper.AccionCreacion, $"tipo de insumo \"{item.Nombre}\"", null, item.Nombre);
        }
        return creados;
    }
}
