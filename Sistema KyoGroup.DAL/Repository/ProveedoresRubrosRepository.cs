using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.Models;
using System.Globalization;
using System.Text;

namespace SistemaKyoGroup.DAL.Repository;

public class ProveedoresRubrosRepository : IProveedoresRubrosRepository
{
    private readonly SistemaKyoGroupContext _db;

    public ProveedoresRubrosRepository(SistemaKyoGroupContext context)
    {
        _db = context;
    }

    public static string NormalizarNombre(string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return "";
        var s = nombre.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC).ToUpperInvariant();
    }

    public async Task<bool> Actualizar(ProveedorRubro model)
    {
        var existente = await _db.ProveedoresRubros.FirstOrDefaultAsync(x => x.Id == model.Id);
        if (existente == null) return false;
        var antes = existente.Nombre;
        existente.Nombre = model.Nombre?.Trim() ?? "";
        await _db.SaveChangesAsync();
        await EntidadHistorialHelper.LogNombreCatalogoAsync(
            _db, EntidadHistorialHelper.ProveedorRubro, model.Id,
            EntidadHistorialHelper.AccionModificacion, $"rubro de proveedor \"{existente.Nombre}\"", antes, existente.Nombre);
        return true;
    }

    public async Task<bool> Eliminar(int id)
    {
        var model = await _db.ProveedoresRubros.FirstOrDefaultAsync(c => c.Id == id);
        if (model == null) return false;

        var usados = await _db.Proveedores.CountAsync(p => p.IdRubro == id);
        if (usados > 0)
        {
            var cuantos = usados == 1 ? "1 proveedor lo usa" : $"{usados} proveedores lo usan";
            throw new InvalidOperationException($"No se puede eliminar el rubro porque {cuantos}.");
        }

        var nombre = model.Nombre;
        _db.ProveedoresRubros.Remove(model);
        await _db.SaveChangesAsync();
        await EntidadHistorialHelper.LogNombreCatalogoAsync(
            _db, EntidadHistorialHelper.ProveedorRubro, id,
            EntidadHistorialHelper.AccionEliminacion, $"rubro de proveedor \"{nombre}\"", nombre, null);
        return true;
    }

    public async Task<bool> Insertar(ProveedorRubro model)
    {
        model.Nombre = model.Nombre?.Trim() ?? "";
        if (model.Nombre.Length == 0) return false;
        _db.ProveedoresRubros.Add(model);
        await _db.SaveChangesAsync();
        await EntidadHistorialHelper.LogNombreCatalogoAsync(
            _db, EntidadHistorialHelper.ProveedorRubro, model.Id,
            EntidadHistorialHelper.AccionCreacion, $"rubro de proveedor \"{model.Nombre}\"", null, model.Nombre);
        return true;
    }

    public async Task<ProveedorRubro?> Obtener(int id)
        => await _db.ProveedoresRubros.FindAsync(id);

    public Task<List<ProveedorRubro>> ListarAsync()
        => _db.ProveedoresRubros.AsNoTracking().OrderBy(r => r.Nombre).ToListAsync();

    public async Task<List<ProveedorRubro>> CrearSiNoExistenAsync(IEnumerable<string> nombres)
    {
        var existentes = await _db.ProveedoresRubros.ToListAsync();
        var map = existentes
            .GroupBy(r => NormalizarNombre(r.Nombre))
            .Where(g => g.Key.Length > 0)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var creados = new List<ProveedorRubro>();
        foreach (var raw in nombres
            .Select(n => (n ?? "").Trim())
            .Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var key = NormalizarNombre(raw);
            if (key.Length == 0 || map.ContainsKey(key)) continue;
            var nombre = raw.Length > 80 ? raw[..80] : raw;
            var rubro = new ProveedorRubro { Nombre = nombre };
            _db.ProveedoresRubros.Add(rubro);
            creados.Add(rubro);
            map[key] = rubro;
        }

        if (creados.Count > 0)
        {
            await _db.SaveChangesAsync();
            foreach (var r in creados)
            {
                await EntidadHistorialHelper.LogNombreCatalogoAsync(
                    _db, EntidadHistorialHelper.ProveedorRubro, r.Id,
                    EntidadHistorialHelper.AccionCreacion, $"rubro de proveedor \"{r.Nombre}\"", null, r.Nombre);
            }
        }

        return creados;
    }
}
