using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.DAL.DataContext;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.Application.ComprasFactura;

public sealed class CompraAdjuntoVm
{
    public int Id { get; set; }
    public string NombreOriginal { get; set; } = "";
    public string RutaRelativa { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long TamanoBytes { get; set; }
    public DateTime FechaRegistra { get; set; }
    public bool EsImagen { get; set; }
}

public class ComprasAdjuntosService
{
    private static readonly HashSet<string> ExtOk = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp"
    };

    private const long MaxBytes = 12_000_000; // 12 MB
    private const int MaxPorCompra = 20;

    private readonly SistemaKyoGroupContext _db;
    private readonly IWebHostEnvironment _env;

    public ComprasAdjuntosService(SistemaKyoGroupContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    public async Task<List<CompraAdjuntoVm>> ListarAsync(int idCompra)
    {
        if (idCompra <= 0) return new List<CompraAdjuntoVm>();
        return await _db.ComprasAdjuntos.AsNoTracking()
            .Where(a => a.IdCompra == idCompra)
            .OrderByDescending(a => a.FechaRegistra)
            .Select(a => new CompraAdjuntoVm
            {
                Id = a.Id,
                NombreOriginal = a.NombreOriginal,
                RutaRelativa = a.RutaRelativa,
                ContentType = a.ContentType,
                TamanoBytes = a.TamanoBytes,
                FechaRegistra = a.FechaRegistra,
                EsImagen = a.ContentType.StartsWith("image/")
            })
            .ToListAsync();
    }

    public async Task<(bool ok, string mensaje, CompraAdjuntoVm? item)> SubirAsync(
        int idCompra, string? tempKey, IFormFile file, int userId)
    {
        var valid = ValidarArchivo(file);
        if (valid != null) return (false, valid, null);

        if (idCompra > 0)
        {
            var existe = await _db.Compras.AnyAsync(c => c.Id == idCompra);
            if (!existe) return (false, "La compra no existe.", null);

            var cant = await _db.ComprasAdjuntos.CountAsync(a => a.IdCompra == idCompra);
            if (cant >= MaxPorCompra) return (false, $"Máximo {MaxPorCompra} archivos por compra.", null);

            return await GuardarEnCompraAsync(idCompra, file, userId);
        }

        if (string.IsNullOrWhiteSpace(tempKey) || !EsTempKeyValida(tempKey))
            return (false, "Falta la clave temporal de adjuntos.", null);

        var tempFolder = CarpetaTemp(tempKey);
        Directory.CreateDirectory(tempFolder);
        var existentes = Directory.GetFiles(tempFolder);
        if (existentes.Length >= MaxPorCompra)
            return (false, $"Máximo {MaxPorCompra} archivos por compra.", null);

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var fileName = $"{Guid.NewGuid():N}{ext}";
        var physical = Path.Combine(tempFolder, fileName);
        await using (var fs = new FileStream(physical, FileMode.Create, FileAccess.Write, FileShare.None))
            await file.CopyToAsync(fs);

        // Meta junto al archivo
        var metaPath = physical + ".meta";
        await File.WriteAllTextAsync(metaPath,
            $"{file.FileName}\n{file.ContentType ?? ""}\n{file.Length}");

        return (true, "OK", new CompraAdjuntoVm
        {
            Id = 0,
            NombreOriginal = Path.GetFileName(file.FileName),
            RutaRelativa = $"/temp/{tempKey}/{fileName}",
            ContentType = file.ContentType ?? "",
            TamanoBytes = file.Length,
            FechaRegistra = DateTime.Now,
            EsImagen = (file.ContentType ?? "").StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                       || ExtImagen(ext)
        });
    }

    public async Task<List<CompraAdjuntoVm>> ListarTempAsync(string tempKey)
    {
        if (!EsTempKeyValida(tempKey)) return new List<CompraAdjuntoVm>();
        var folder = CarpetaTemp(tempKey);
        if (!Directory.Exists(folder)) return new List<CompraAdjuntoVm>();

        var list = new List<CompraAdjuntoVm>();
        foreach (var path in Directory.GetFiles(folder).Where(f => !f.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)))
        {
            var name = Path.GetFileName(path);
            var meta = path + ".meta";
            var original = name;
            var ct = "";
            long size = new FileInfo(path).Length;
            if (File.Exists(meta))
            {
                var lines = await File.ReadAllLinesAsync(meta);
                if (lines.Length > 0) original = lines[0];
                if (lines.Length > 1) ct = lines[1];
                if (lines.Length > 2 && long.TryParse(lines[2], out var s)) size = s;
            }
            var ext = Path.GetExtension(path);
            list.Add(new CompraAdjuntoVm
            {
                Id = 0,
                NombreOriginal = original,
                RutaRelativa = $"/temp/{tempKey}/{name}",
                ContentType = ct,
                TamanoBytes = size,
                FechaRegistra = File.GetCreationTime(path),
                EsImagen = ct.StartsWith("image/", StringComparison.OrdinalIgnoreCase) || ExtImagen(ext)
            });
        }
        return list.OrderByDescending(a => a.FechaRegistra).ToList();
    }

    public async Task<(bool ok, string mensaje, int asociados)> ConfirmarTempAsync(int idCompra, string tempKey, int userId)
    {
        if (idCompra <= 0) return (false, "Id de compra inválido.", 0);
        if (!EsTempKeyValida(tempKey)) return (false, "Clave temporal inválida.", 0);

        var existe = await _db.Compras.AnyAsync(c => c.Id == idCompra);
        if (!existe) return (false, "La compra no existe.", 0);

        var folder = CarpetaTemp(tempKey);
        if (!Directory.Exists(folder)) return (true, "Sin archivos temporales.", 0);

        var destFolder = CarpetaCompra(idCompra);
        Directory.CreateDirectory(destFolder);

        var count = 0;
        foreach (var path in Directory.GetFiles(folder).Where(f => !f.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)))
        {
            var fileName = Path.GetFileName(path);
            var dest = Path.Combine(destFolder, fileName);
            File.Move(path, dest, overwrite: true);

            var meta = path + ".meta";
            var original = fileName;
            var ct = GuessContentType(fileName);
            long size = new FileInfo(dest).Length;
            if (File.Exists(meta))
            {
                var lines = await File.ReadAllLinesAsync(meta);
                if (lines.Length > 0) original = lines[0];
                if (lines.Length > 1 && !string.IsNullOrWhiteSpace(lines[1])) ct = lines[1];
                try { File.Delete(meta); } catch { /* ignore */ }
            }

            _db.ComprasAdjuntos.Add(new CompraAdjunto
            {
                IdCompra = idCompra,
                NombreOriginal = Trunc(original, 260),
                RutaRelativa = $"/Uploads/Compras/{idCompra}/{fileName}",
                ContentType = Trunc(ct, 120),
                TamanoBytes = size,
                IdUsuarioRegistra = userId,
                FechaRegistra = DateTime.Now
            });
            count++;
        }

        await _db.SaveChangesAsync();
        try { Directory.Delete(folder, recursive: true); } catch { /* ignore */ }
        return (true, "OK", count);
    }

    public async Task<(bool ok, string mensaje)> EliminarAsync(int idAdjunto, string? tempKey, string? tempFileName)
    {
        if (idAdjunto > 0)
        {
            var adj = await _db.ComprasAdjuntos.FirstOrDefaultAsync(a => a.Id == idAdjunto);
            if (adj == null) return (false, "Adjunto no encontrado.");

            EliminarArchivoFisico(adj.RutaRelativa);
            _db.ComprasAdjuntos.Remove(adj);
            await _db.SaveChangesAsync();
            return (true, "OK");
        }

        if (!EsTempKeyValida(tempKey) || string.IsNullOrWhiteSpace(tempFileName))
            return (false, "Datos insuficientes para eliminar.");

        var safe = Path.GetFileName(tempFileName);
        var path = Path.Combine(CarpetaTemp(tempKey!), safe);
        if (File.Exists(path)) File.Delete(path);
        var meta = path + ".meta";
        if (File.Exists(meta)) File.Delete(meta);
        return (true, "OK");
    }

    public async Task EliminarTodosDeCompraAsync(int idCompra)
    {
        var list = await _db.ComprasAdjuntos.Where(a => a.IdCompra == idCompra).ToListAsync();
        foreach (var a in list)
            EliminarArchivoFisico(a.RutaRelativa);
        if (list.Count > 0)
        {
            _db.ComprasAdjuntos.RemoveRange(list);
            await _db.SaveChangesAsync();
        }
        var folder = CarpetaCompra(idCompra);
        try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch { /* ignore */ }
    }

    private async Task<(bool ok, string mensaje, CompraAdjuntoVm? item)> GuardarEnCompraAsync(
        int idCompra, IFormFile file, int userId)
    {
        var folder = CarpetaCompra(idCompra);
        Directory.CreateDirectory(folder);

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var fileName = $"{Guid.NewGuid():N}{ext}";
        var physical = Path.Combine(folder, fileName);
        await using (var fs = new FileStream(physical, FileMode.Create, FileAccess.Write, FileShare.None))
            await file.CopyToAsync(fs);

        var ruta = $"/Uploads/Compras/{idCompra}/{fileName}";
        var entity = new CompraAdjunto
        {
            IdCompra = idCompra,
            NombreOriginal = Trunc(Path.GetFileName(file.FileName), 260),
            RutaRelativa = ruta,
            ContentType = Trunc(file.ContentType ?? GuessContentType(fileName), 120),
            TamanoBytes = file.Length,
            IdUsuarioRegistra = userId,
            FechaRegistra = DateTime.Now
        };
        _db.ComprasAdjuntos.Add(entity);
        await _db.SaveChangesAsync();

        return (true, "OK", new CompraAdjuntoVm
        {
            Id = entity.Id,
            NombreOriginal = entity.NombreOriginal,
            RutaRelativa = entity.RutaRelativa,
            ContentType = entity.ContentType,
            TamanoBytes = entity.TamanoBytes,
            FechaRegistra = entity.FechaRegistra,
            EsImagen = entity.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) || ExtImagen(ext)
        });
    }

    private string? ValidarArchivo(IFormFile? file)
    {
        if (file == null || file.Length == 0) return "Selecciona un archivo.";
        if (file.Length > MaxBytes) return "El archivo no puede superar 12 MB.";
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!ExtOk.Contains(ext)) return "Formatos permitidos: PDF, JPG, PNG, WEBP, GIF, BMP.";
        return null;
    }

    private static bool EsTempKeyValida(string? key) =>
        !string.IsNullOrWhiteSpace(key)
        && key.Length >= 16 && key.Length <= 64
        && key.All(c => char.IsLetterOrDigit(c) || c == '-' || c == '_');

    private string CarpetaCompra(int id) =>
        Path.Combine(_env.WebRootPath, "Uploads", "Compras", id.ToString());

    private string CarpetaTemp(string key) =>
        Path.Combine(Path.GetTempPath(), "KyoGroup", "compras-adjuntos", key);

    private void EliminarArchivoFisico(string? rutaRelativa)
    {
        if (string.IsNullOrWhiteSpace(rutaRelativa)) return;
        try
        {
            var relative = rutaRelativa.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            if (!relative.StartsWith($"Uploads{Path.DirectorySeparatorChar}Compras{Path.DirectorySeparatorChar}",
                    StringComparison.OrdinalIgnoreCase))
                return;
            var physical = Path.Combine(_env.WebRootPath, relative);
            if (File.Exists(physical)) File.Delete(physical);
        }
        catch { /* ignore */ }
    }

    private static bool ExtImagen(string ext) =>
        ext is ".jpg" or ".jpeg" or ".png" or ".webp" or ".gif" or ".bmp";

    private static string GuessContentType(string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            ".bmp" => "image/bmp",
            _ => "application/octet-stream"
        };
    }

    private static string Trunc(string s, int max) =>
        string.IsNullOrEmpty(s) ? "" : (s.Length <= max ? s : s[..max]);
}
