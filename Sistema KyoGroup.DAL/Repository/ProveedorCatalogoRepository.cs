using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.Models;
using System.Linq.Expressions;

namespace SistemaKyoGroup.DAL.Repository;

public class ProveedorCatalogoRepository<T> : IProveedorCatalogoRepository<T>
    where T : class, ICatalogoNombre, new()
{
    private readonly SistemaKyoGroupContext _db;
    private readonly Func<SistemaKyoGroupContext, DbSet<T>> _set;
    private readonly Expression<Func<Proveedor, int?>> _fk;
    private readonly string _historialKey;
    private readonly string _etiqueta;

    public ProveedorCatalogoRepository(
        SistemaKyoGroupContext db,
        Func<SistemaKyoGroupContext, DbSet<T>> set,
        Expression<Func<Proveedor, int?>> fk,
        string historialKey,
        string etiqueta)
    {
        _db = db;
        _set = set;
        _fk = fk;
        _historialKey = historialKey;
        _etiqueta = etiqueta;
    }

    private DbSet<T> Set => _set(_db);

    public async Task<bool> Actualizar(T model)
    {
        var existente = await Set.FirstOrDefaultAsync(x => x.Id == model.Id);
        if (existente == null) return false;
        var antes = existente.Nombre;
        existente.Nombre = model.Nombre?.Trim() ?? "";
        await _db.SaveChangesAsync();
        await EntidadHistorialHelper.LogNombreCatalogoAsync(
            _db, _historialKey, model.Id,
            EntidadHistorialHelper.AccionModificacion, $"{_etiqueta} \"{existente.Nombre}\"", antes, existente.Nombre);
        return true;
    }

    public async Task<bool> Eliminar(int id)
    {
        var model = await Set.FirstOrDefaultAsync(c => c.Id == id);
        if (model == null) return false;

        var usados = await ContarUsosAsync(id);
        if (usados > 0)
        {
            var cuantos = usados == 1 ? "1 proveedor lo usa" : $"{usados} proveedores lo usan";
            throw new InvalidOperationException($"No se puede eliminar porque {cuantos}.");
        }

        var nombre = model.Nombre;
        Set.Remove(model);
        await _db.SaveChangesAsync();
        await EntidadHistorialHelper.LogNombreCatalogoAsync(
            _db, _historialKey, id,
            EntidadHistorialHelper.AccionEliminacion, $"{_etiqueta} \"{nombre}\"", nombre, null);
        return true;
    }

    public async Task<bool> Insertar(T model)
    {
        model.Nombre = model.Nombre?.Trim() ?? "";
        if (model.Nombre.Length == 0) return false;
        Set.Add(model);
        await _db.SaveChangesAsync();
        await EntidadHistorialHelper.LogNombreCatalogoAsync(
            _db, _historialKey, model.Id,
            EntidadHistorialHelper.AccionCreacion, $"{_etiqueta} \"{model.Nombre}\"", null, model.Nombre);
        return true;
    }

    public async Task<T?> Obtener(int id)
        => await Set.FindAsync(id);

    public Task<List<T>> ListarAsync()
        => Set.AsNoTracking().OrderBy(r => r.Nombre).ToListAsync();

    public async Task<List<T>> CrearSiNoExistenAsync(IEnumerable<string> nombres)
    {
        var existentes = await Set.ToListAsync();
        var map = existentes
            .GroupBy(r => ProveedoresRubrosRepository.NormalizarNombre(r.Nombre))
            .Where(g => g.Key.Length > 0)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var creados = new List<T>();
        foreach (var raw in nombres
            .Select(n => (n ?? "").Trim())
            .Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var key = ProveedoresRubrosRepository.NormalizarNombre(raw);
            if (key.Length == 0 || map.ContainsKey(key)) continue;
            var nombre = raw.Length > 80 ? raw[..80] : raw;
            var item = new T { Nombre = nombre };
            Set.Add(item);
            creados.Add(item);
            map[key] = item;
        }

        if (creados.Count > 0)
        {
            await _db.SaveChangesAsync();
            foreach (var r in creados)
            {
                await EntidadHistorialHelper.LogNombreCatalogoAsync(
                    _db, _historialKey, r.Id,
                    EntidadHistorialHelper.AccionCreacion, $"{_etiqueta} \"{r.Nombre}\"", null, r.Nombre);
            }
        }

        return creados;
    }

    private Task<int> ContarUsosAsync(int id)
    {
        var param = _fk.Parameters[0];
        var igual = Expression.Equal(_fk.Body, Expression.Constant((int?)id, typeof(int?)));
        var lambda = Expression.Lambda<Func<Proveedor, bool>>(igual, param);
        return _db.Proveedores.CountAsync(lambda);
    }
}
