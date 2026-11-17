using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaKyoGroup.Application.Extensions;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.Models.Ventas;

namespace SistemaKyoGroup.Application.Controllers;

[Authorize]
public class VentasController : Controller
{
    private const long MaximoArchivo = 25L * 1024 * 1024;
    private const long MaximoSolicitud = 80L * 1024 * 1024;
    private readonly IVentasService _service;
    private readonly ILogger<VentasController> _logger;
    private readonly IWebHostEnvironment _env;
    private readonly ILocalesAsignadosService _localesAsignados;

    public VentasController(IVentasService service, ILogger<VentasController> logger, IWebHostEnvironment env,
        ILocalesAsignadosService localesAsignados)
    {
        _service = service;
        _logger = logger;
        _env = env;
        _localesAsignados = localesAsignados;
    }

    private Task<(IReadOnlyCollection<int> Locales, IActionResult? Error)> Alcance(int? idLocal = null) =>
        this.LocalesAsignadosAsync(_localesAsignados, idLocal);

    [AllowAnonymous]
    public IActionResult Index(string? sec = null)
    {
        ViewBag.Sec = sec;
        return View();
    }

    [AllowAnonymous]
    public IActionResult Importar() => RedirectToAction(nameof(Index), new { sec = "importar" });
    [AllowAnonymous]
    public IActionResult Operaciones() => RedirectToAction(nameof(Index), new { sec = "operaciones" });
    [AllowAnonymous]
    public IActionResult Detalle(long id) { ViewBag.Id = id; return View(); }
    [AllowAnonymous]
    public IActionResult Conciliacion() => RedirectToAction(nameof(Index), new { sec = "conciliacion" });
    [AllowAnonymous]
    public IActionResult ControlAjustes() => RedirectToAction(nameof(Index), new { sec = "ajustes" });
    [AllowAnonymous]
    public IActionResult Calidad() => RedirectToAction(nameof(Index), new { sec = "calidad" });
    [AllowAnonymous]
    public IActionResult Analisis() => RedirectToAction(nameof(Index), new { sec = "analisis" });

    [HttpPost]
    [RequestSizeLimit(MaximoSolicitud)]
    public async Task<IActionResult> Previsualizar([FromForm] List<IFormFile> files, [FromForm] int? idLocal)
    {
        if (files is null || files.Count == 0)
            return BadRequest(new { mensaje = "No se recibieron archivos." });
        if (files.Sum(x => x.Length) > MaximoSolicitud)
            return BadRequest(new { mensaje = "Los archivos superan los 80 MB permitidos." });
        var (_, error) = await Alcance(idLocal);
        if (error is not null) return error;

        try
        {
            var result = new List<VentasExcelPreviewDto>();
            foreach (var file in files)
            {
                var extension = Path.GetExtension(file.FileName);
                if (!extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase) &&
                    !extension.Equals(".xlsm", StringComparison.OrdinalIgnoreCase))
                    return BadRequest(new { mensaje = $"{file.FileName}: sólo se admiten .xlsx y .xlsm." });
                if (file.Length <= 0 || file.Length > MaximoArchivo)
                    return BadRequest(new { mensaje = $"{file.FileName}: el archivo está vacío o pesa más de 25 MB." });

                await using var stream = file.OpenReadStream();
                result.Add(await _service.PrevisualizarAsync(
                    stream, Path.GetFileName(file.FileName), idLocal));
            }
            return Ok(result);
        }
        catch (InvalidDataException ex)
        {
            return BadRequest(new { mensaje = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { mensaje = ex.Message });
        }
        catch (Exception ex)
        {
            return ErrorServidor(ex, "No pudimos leer el archivo por un problema del servidor. Probá de nuevo y, si sigue pasando, avisale al administrador.",
                "Error al previsualizar ventas ({Archivos})", string.Join(", ", files.Select(x => x.FileName)));
        }
    }

    // Revisa si un archivo ya se cargó en un local, sin volver a leer el Excel.
    [HttpGet]
    public async Task<IActionResult> ArchivoYaCargado(string? hash, int idLocal)
    {
        if (string.IsNullOrWhiteSpace(hash) || idLocal <= 0)
            return Ok(new { yaImportado = false });
        var (_, error) = await Alcance(idLocal);
        if (error is not null) return error;
        var preview = new VentasExcelPreviewDto
        {
            HashSHA256 = hash,
            Transaccional = new VentaTransaccionalPreviewDto { HashSHA256 = hash }
        };
        await _service.MarcarIdempotenciaAsync(preview, idLocal);
        return Ok(new { yaImportado = preview.Transaccional.YaImportado });
    }

    [HttpPost]
    [RequestSizeLimit(MaximoSolicitud)]
    public async Task<IActionResult> ConfirmarImportacion([FromBody] VentaImportacionRequestDto? request)
    {
        var userId = User.GetUserId() ?? 0;
        if (userId <= 0) return Unauthorized();
        if (request?.Preview is null)
            return BadRequest(new VentaImportacionResultadoDto { Ok = false, Mensaje = "No se recibieron datos para cargar. Volvé a elegir el archivo." });
        try
        {
            var (locales, _) = await Alcance();
            return Ok(await _service.ConfirmarImportacionAsync(request, userId, locales));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new VentaImportacionResultadoDto { Ok = false, Mensaje = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new VentaImportacionResultadoDto { Ok = false, Mensaje = ex.Message });
        }
        catch (InvalidDataException ex)
        {
            return BadRequest(new VentaImportacionResultadoDto { Ok = false, Mensaje = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new VentaImportacionResultadoDto { Ok = false, Mensaje = ex.Message });
        }
        catch (Exception ex)
        {
            return ErrorServidor(ex, "No pudimos cargar las ventas por un problema del servidor. No se guardó nada: probá de nuevo y, si sigue pasando, avisale al administrador.",
                "Error al confirmar importación de ventas ({Archivo}, local {IdLocal})",
                request.Preview.Transaccional?.NombreArchivo ?? request.Preview.Consolidado?.NombreArchivo, request.IdLocal);
        }
    }

    private ObjectResult ErrorServidor(Exception ex, string mensaje, string plantillaLog, params object?[] datosLog)
    {
        _logger.LogError(ex, plantillaLog, datosLog);
        var detalle = _env.IsDevelopment() ? $"{ex.GetType().Name}: {ex.GetBaseException().Message}" : null;
        return StatusCode(StatusCodes.Status500InternalServerError,
            new { Ok = false, Mensaje = mensaje, Detalle = detalle });
    }

    [HttpGet]
    public async Task<IActionResult> Historial(
        int pagina = 1, int tamano = 25, int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var (locales, error) = await Alcance(idLocal);
        return error ?? Ok(await _service.HistorialAsync(pagina, tamano, idLocal, desde, hasta, locales));
    }

    [HttpGet]
    public async Task<IActionResult> OperacionesPaginadas(
        int pagina = 1, int tamano = 25, int? idLocal = null, DateTime? desde = null,
        DateTime? hasta = null, string? buscar = null)
    {
        var (locales, error) = await Alcance(idLocal);
        return error ?? Ok(await _service.OperacionesAsync(pagina, tamano, idLocal, desde, hasta, buscar, locales));
    }

    [HttpGet]
    public async Task<IActionResult> ObtenerOperacion(long id)
    {
        var (locales, error) = await Alcance();
        if (error is not null) return error;
        var result = await _service.ObtenerOperacionAsync(id, locales);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard(int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var (locales, error) = await Alcance(idLocal);
        if (error is not null) return error;
        var rango = Rango(desde, hasta);
        return Ok(await _service.DashboardAsync(idLocal, rango.Desde, rango.Hasta, locales));
    }

    [HttpGet]
    public async Task<IActionResult> SerieDiaria(int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var (locales, error) = await Alcance(idLocal);
        if (error is not null) return error;
        var rango = Rango(desde, hasta);
        return Ok(await _service.SerieDiariaAsync(idLocal, rango.Desde, rango.Hasta, locales));
    }

    [HttpGet]
    public async Task<IActionResult> Canales(int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var (locales, error) = await Alcance(idLocal);
        if (error is not null) return error;
        var rango = Rango(desde, hasta);
        return Ok(await _service.CanalesAsync(idLocal, rango.Desde, rango.Hasta, locales));
    }

    [HttpGet]
    public async Task<IActionResult> Medios(int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var (locales, error) = await Alcance(idLocal);
        if (error is not null) return error;
        var rango = Rango(desde, hasta);
        return Ok(await _service.MediosAsync(idLocal, rango.Desde, rango.Hasta, locales));
    }

    [HttpGet]
    public async Task<IActionResult> Locales(DateTime? desde = null, DateTime? hasta = null)
    {
        var (locales, error) = await Alcance();
        if (error is not null) return error;
        var rango = Rango(desde, hasta);
        return Ok(await _service.LocalesAsync(rango.Desde, rango.Hasta, locales));
    }

    [HttpGet]
    public async Task<IActionResult> Conciliaciones(int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var (locales, error) = await Alcance(idLocal);
        if (error is not null) return error;
        var rango = Rango(desde, hasta);
        return Ok(await _service.ConciliacionesAsync(idLocal, rango.Desde, rango.Hasta, locales));
    }

    [HttpGet]
    public async Task<IActionResult> Ajustes(
        int pagina = 1, int tamano = 25, int? idLocal = null, DateTime? desde = null,
        DateTime? hasta = null, string? estado = null)
    {
        var (locales, error) = await Alcance(idLocal);
        return error ?? Ok(await _service.AjustesAsync(pagina, tamano, idLocal, desde, hasta, estado, locales));
    }

    [HttpGet]
    public async Task<IActionResult> Incidencias(
        int pagina = 1, int tamano = 25, int? idLocal = null, string? estado = null, string? severidad = null)
    {
        var (locales, error) = await Alcance(idLocal);
        return error ?? Ok(await _service.IncidenciasAsync(pagina, tamano, idLocal, estado, severidad, locales));
    }

    [HttpPost]
    public async Task<IActionResult> ResolverIncidencia(long id, [FromBody] VentaIncidenciaResolverDto? request)
    {
        var userId = User.GetUserId() ?? 0;
        if (userId <= 0) return Unauthorized();
        if (id <= 0 || request is null)
            return BadRequest(new { mensaje = "Solicitud inválida." });
        var (locales, _) = await Alcance();
        var ok = await _service.ResolverIncidenciaAsync(id, request.Estado, userId, locales);
        return ok ? Ok(new { ok = true }) : NotFound();
    }

    private static (DateTime Desde, DateTime Hasta) Rango(DateTime? desde, DateTime? hasta)
    {
        var fin = (hasta ?? DateTime.Today).Date;
        var inicio = (desde ?? fin.AddDays(-30)).Date;
        if (inicio > fin) (inicio, fin) = (fin, inicio);
        return (inicio, fin);
    }
}
