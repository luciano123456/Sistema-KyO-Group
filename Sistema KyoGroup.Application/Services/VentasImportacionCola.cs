using System.Collections.Concurrent;
using System.Threading.Channels;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.DAL;
using SistemaKyoGroup.Models.Ventas;

namespace SistemaKyoGroup.Application.Services;

public enum EstadoTrabajoImportacion
{
    Pendiente = 0,
    Procesando = 1,
    Listo = 2,
    Error = 3,
    Cancelado = 4
}

public class VentaLoteTrabajoDto
{
    public string Id { get; set; } = "";
    public string Archivo { get; set; } = "";
    public string Estado { get; set; } = "";
    public string? Mensaje { get; set; }
    public DateTime Encolado { get; set; }
    public DateTime? Inicio { get; set; }
    public DateTime? Fin { get; set; }
}

public class VentaLoteEstadoDto
{
    public List<VentaLoteTrabajoDto> Items { get; set; } = new();
    public int Pendientes { get; set; }
    public int Procesando { get; set; }
    public int Listos { get; set; }
    public int Errores { get; set; }
    public int Cancelados { get; set; }
    public int Total { get; set; }
    /// <summary>true mientras quede algo por cargar.</summary>
    public bool Activo { get; set; }
}

public interface IVentasImportacionCola
{
    /// <summary>Guarda el archivo y lo deja en la cola para cargarlo en segundo plano. Devuelve el id del trabajo.</summary>
    Task<string> EncolarAsync(int idUsuario, string nombreArchivo, Stream contenido, int? idLocal,
        bool reemplazar, IReadOnlyDictionary<string, int> mapaLocales, IReadOnlyCollection<int> locales);
    VentaLoteEstadoDto Estado(int idUsuario);
    /// <summary>Saca de la lista los trabajos terminados (cargados, con error o cancelados).</summary>
    int Descartar(int idUsuario);
    /// <summary>Cancela los que todavía no empezaron. El que se está cargando termina.</summary>
    int CancelarPendientes(int idUsuario);
    bool Reintentar(int idUsuario, string id);
}

/// <summary>
/// Carga los Excel de ventas en segundo plano, de a uno, aunque la persona se vaya de la pantalla o cierre el navegador.
/// Los archivos se guardan en una carpeta temporal y se vuelven a leer al cargarlos. El estado vive en memoria:
/// si el sitio se reinicia, lo que estaba en la cola se pierde (los archivos temporales se borran al arrancar).
/// </summary>
public sealed class VentasImportacionCola : BackgroundService, IVentasImportacionCola
{
    private const int MaximoActivosPorUsuario = 200;
    private static readonly TimeSpan VidaTerminados = TimeSpan.FromHours(12);

    private sealed class Trabajo
    {
        public Guid Id { get; init; }
        public int IdUsuario { get; init; }
        public string Archivo { get; init; } = "";
        public string Ruta { get; init; } = "";
        public int? IdLocal { get; init; }
        public bool Reemplazar { get; init; }
        public Dictionary<string, int> Mapa { get; init; } = new();
        public int[] Locales { get; init; } = Array.Empty<int>();
        public DateTime Encolado { get; init; }

        public readonly object Candado = new();
        public EstadoTrabajoImportacion Estado;
        public string? Mensaje;
        public DateTime? Inicio, Fin;
    }

    private readonly Channel<Trabajo> _canal = Channel.CreateUnbounded<Trabajo>();
    private readonly ConcurrentDictionary<Guid, Trabajo> _trabajos = new();
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<VentasImportacionCola> _logger;
    private readonly string _carpeta = Path.Combine(Path.GetTempPath(), "KyoGroup", "ventas-lote");

    public VentasImportacionCola(IServiceScopeFactory scopes, ILogger<VentasImportacionCola> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    public async Task<string> EncolarAsync(int idUsuario, string nombreArchivo, Stream contenido, int? idLocal,
        bool reemplazar, IReadOnlyDictionary<string, int> mapaLocales, IReadOnlyCollection<int> locales)
    {
        Limpiar();
        var activos = _trabajos.Values.Count(t => t.IdUsuario == idUsuario && EstaActivo(t));
        if (activos >= MaximoActivosPorUsuario)
            throw new InvalidOperationException($"Ya hay {activos} archivos esperando cargarse. Esperá a que terminen para mandar más.");

        var id = Guid.NewGuid();
        Directory.CreateDirectory(_carpeta);
        var ruta = Path.Combine(_carpeta, $"{id:N}.xlsx");
        await using (var salida = File.Create(ruta))
            await contenido.CopyToAsync(salida);

        var trabajo = new Trabajo
        {
            Id = id,
            IdUsuario = idUsuario,
            Archivo = Path.GetFileName(nombreArchivo),
            Ruta = ruta,
            IdLocal = idLocal > 0 ? idLocal : null,
            Reemplazar = reemplazar,
            Mapa = new Dictionary<string, int>(mapaLocales, StringComparer.OrdinalIgnoreCase),
            Locales = locales.ToArray(),
            Encolado = DateTime.Now,
            Estado = EstadoTrabajoImportacion.Pendiente
        };
        _trabajos[id] = trabajo;
        await _canal.Writer.WriteAsync(trabajo);
        return id.ToString("N");
    }

    public VentaLoteEstadoDto Estado(int idUsuario)
    {
        Limpiar();
        var dto = new VentaLoteEstadoDto();
        foreach (var t in _trabajos.Values.Where(x => x.IdUsuario == idUsuario).OrderBy(x => x.Encolado))
        {
            VentaLoteTrabajoDto item;
            lock (t.Candado)
            {
                item = new VentaLoteTrabajoDto
                {
                    Id = t.Id.ToString("N"),
                    Archivo = t.Archivo,
                    Estado = t.Estado.ToString(),
                    Mensaje = t.Mensaje,
                    Encolado = t.Encolado,
                    Inicio = t.Inicio,
                    Fin = t.Fin
                };
                switch (t.Estado)
                {
                    case EstadoTrabajoImportacion.Pendiente: dto.Pendientes++; break;
                    case EstadoTrabajoImportacion.Procesando: dto.Procesando++; break;
                    case EstadoTrabajoImportacion.Listo: dto.Listos++; break;
                    case EstadoTrabajoImportacion.Error: dto.Errores++; break;
                    case EstadoTrabajoImportacion.Cancelado: dto.Cancelados++; break;
                }
            }
            dto.Items.Add(item);
        }
        dto.Total = dto.Items.Count;
        dto.Activo = dto.Pendientes + dto.Procesando > 0;
        return dto;
    }

    public int Descartar(int idUsuario)
    {
        var quitados = 0;
        foreach (var t in _trabajos.Values.Where(x => x.IdUsuario == idUsuario && !EstaActivo(x)).ToList())
            if (_trabajos.TryRemove(t.Id, out _)) { BorrarArchivo(t); quitados++; }
        return quitados;
    }

    public int CancelarPendientes(int idUsuario)
    {
        var cancelados = 0;
        foreach (var t in _trabajos.Values.Where(x => x.IdUsuario == idUsuario))
        {
            lock (t.Candado)
            {
                if (t.Estado != EstadoTrabajoImportacion.Pendiente) continue;
                t.Estado = EstadoTrabajoImportacion.Cancelado;
                t.Mensaje = "Lo cancelaste antes de que empezara a cargarse.";
                t.Fin = DateTime.Now;
            }
            BorrarArchivo(t);
            cancelados++;
        }
        return cancelados;
    }

    public bool Reintentar(int idUsuario, string id)
    {
        if (!Guid.TryParseExact(id, "N", out var guid) || !_trabajos.TryGetValue(guid, out var t) || t.IdUsuario != idUsuario) return false;
        lock (t.Candado)
        {
            if (t.Estado != EstadoTrabajoImportacion.Error || !File.Exists(t.Ruta)) return false;
            t.Estado = EstadoTrabajoImportacion.Pendiente;
            t.Mensaje = null; t.Inicio = null; t.Fin = null;
        }
        return _canal.Writer.TryWrite(t);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            if (Directory.Exists(_carpeta)) Directory.Delete(_carpeta, recursive: true);
        }
        catch (Exception ex) { _logger.LogWarning(ex, "No se pudo limpiar la carpeta temporal de importaciones de ventas."); }

        try
        {
            await foreach (var trabajo in _canal.Reader.ReadAllAsync(stoppingToken))
            {
                lock (trabajo.Candado)
                {
                    if (trabajo.Estado != EstadoTrabajoImportacion.Pendiente) continue;
                    trabajo.Estado = EstadoTrabajoImportacion.Procesando;
                    trabajo.Inicio = DateTime.Now;
                }
                await ProcesarAsync(trabajo);
            }
        }
        catch (OperationCanceledException) { /* el sitio se está apagando */ }
    }

    private async Task ProcesarAsync(Trabajo trabajo)
    {
        EstadoTrabajoImportacion estado;
        string mensaje;
        try
        {
            // Los historiales toman el usuario de este contexto: acá no hay request, así que se indica a mano.
            EntidadHistorialHelper.SetCurrentUserId(trabajo.IdUsuario);
            using var scope = _scopes.CreateScope();
            var parser = scope.ServiceProvider.GetRequiredService<IVentasExcelPreviewParser>();
            var service = scope.ServiceProvider.GetRequiredService<IVentasService>();

            VentasExcelPreviewDto preview;
            await using (var entrada = File.OpenRead(trabajo.Ruta))
                preview = parser.Parse(entrada, trabajo.Archivo);

            var request = new VentaImportacionRequestDto
            {
                IdLocal = trabajo.IdLocal,
                ReemplazarSiExiste = trabajo.Reemplazar,
                MapaLocales = new Dictionary<string, int>(trabajo.Mapa, StringComparer.OrdinalIgnoreCase),
                Preview = preview
            };
            var resultado = await service.ConfirmarImportacionAsync(request, trabajo.IdUsuario, trabajo.Locales);
            estado = resultado.Ok ? EstadoTrabajoImportacion.Listo : EstadoTrabajoImportacion.Error;
            mensaje = string.IsNullOrWhiteSpace(resultado.Mensaje) ? "Las ventas se cargaron correctamente." : resultado.Mensaje;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or InvalidDataException or ArgumentException)
        {
            estado = EstadoTrabajoImportacion.Error;
            mensaje = ex.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al cargar en segundo plano el archivo de ventas {Archivo}", trabajo.Archivo);
            estado = EstadoTrabajoImportacion.Error;
            mensaje = "No pudimos cargar este archivo por un problema del servidor. No se guardó nada: probá de nuevo y, si sigue pasando, avisale al administrador.";
        }
        finally
        {
            EntidadHistorialHelper.SetCurrentUserId(null);
        }

        lock (trabajo.Candado)
        {
            trabajo.Estado = estado;
            trabajo.Mensaje = mensaje;
            trabajo.Fin = DateTime.Now;
        }
        // Si falló se deja el archivo para poder reintentar; si se cargó, ya no hace falta.
        if (estado == EstadoTrabajoImportacion.Listo) BorrarArchivo(trabajo);
    }

    private static bool EstaActivo(Trabajo t)
    {
        lock (t.Candado)
            return t.Estado is EstadoTrabajoImportacion.Pendiente or EstadoTrabajoImportacion.Procesando;
    }

    private void BorrarArchivo(Trabajo t)
    {
        try { if (File.Exists(t.Ruta)) File.Delete(t.Ruta); }
        catch (Exception ex) { _logger.LogWarning(ex, "No se pudo borrar el archivo temporal {Ruta}", t.Ruta); }
    }

    /// <summary>Quita lo terminado hace mucho, así la lista no crece para siempre.</summary>
    private void Limpiar()
    {
        var limite = DateTime.Now - VidaTerminados;
        foreach (var t in _trabajos.Values.ToList())
        {
            bool vencido;
            lock (t.Candado) vencido = t.Fin is { } fin && fin < limite;
            if (vencido && _trabajos.TryRemove(t.Id, out _)) BorrarArchivo(t);
        }
    }
}
