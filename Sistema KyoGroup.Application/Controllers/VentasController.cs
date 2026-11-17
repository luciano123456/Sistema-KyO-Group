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

    public VentasController(IVentasService service) => _service = service;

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
            return Ok(await _service.ConfirmarImportacionAsync(request, userId));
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
    }

    [HttpGet]
    public async Task<IActionResult> Historial(
        int pagina = 1, int tamano = 25, int? idLocal = null, DateTime? desde = null, DateTime? hasta = null) =>
        Ok(await _service.HistorialAsync(pagina, tamano, idLocal, desde, hasta));

    [HttpGet]
    public async Task<IActionResult> OperacionesPaginadas(
        int pagina = 1, int tamano = 25, int? idLocal = null, DateTime? desde = null,
        DateTime? hasta = null, string? buscar = null) =>
        Ok(await _service.OperacionesAsync(pagina, tamano, idLocal, desde, hasta, buscar));

    [HttpGet]
    public async Task<IActionResult> ObtenerOperacion(long id)
    {
        var result = await _service.ObtenerOperacionAsync(id);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet]
    public async Task<IActionResult> Dashboard(int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var rango = Rango(desde, hasta);
        return Ok(await _service.DashboardAsync(idLocal, rango.Desde, rango.Hasta));
    }

    [HttpGet]
    public async Task<IActionResult> SerieDiaria(int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var rango = Rango(desde, hasta);
        return Ok(await _service.SerieDiariaAsync(idLocal, rango.Desde, rango.Hasta));
    }

    [HttpGet]
    public async Task<IActionResult> Canales(int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var rango = Rango(desde, hasta);
        return Ok(await _service.CanalesAsync(idLocal, rango.Desde, rango.Hasta));
    }

    [HttpGet]
    public async Task<IActionResult> Medios(int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var rango = Rango(desde, hasta);
        return Ok(await _service.MediosAsync(idLocal, rango.Desde, rango.Hasta));
    }

    [HttpGet]
    public async Task<IActionResult> Locales(DateTime? desde = null, DateTime? hasta = null)
    {
        var rango = Rango(desde, hasta);
        return Ok(await _service.LocalesAsync(rango.Desde, rango.Hasta));
    }

    [HttpGet]
    public async Task<IActionResult> Conciliaciones(int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var rango = Rango(desde, hasta);
        return Ok(await _service.ConciliacionesAsync(
            idLocal, rango.Desde, rango.Hasta, User.GetUserId() ?? 0));
    }

    [HttpGet]
    public async Task<IActionResult> Ajustes(
        int pagina = 1, int tamano = 25, int? idLocal = null, DateTime? desde = null,
        DateTime? hasta = null, string? estado = null) =>
        Ok(await _service.AjustesAsync(pagina, tamano, idLocal, desde, hasta, estado));

    [HttpGet]
    public async Task<IActionResult> Incidencias(
        int pagina = 1, int tamano = 25, string? estado = null, string? severidad = null) =>
        Ok(await _service.IncidenciasAsync(pagina, tamano, estado, severidad));

    [HttpPost]
    public async Task<IActionResult> ResolverIncidencia(long id, [FromBody] VentaIncidenciaResolverDto? request)
    {
        var userId = User.GetUserId() ?? 0;
        if (userId <= 0) return Unauthorized();
        if (id <= 0 || request is null)
            return BadRequest(new { mensaje = "Solicitud inválida." });
        var ok = await _service.ResolverIncidenciaAsync(id, request.Estado, userId);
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
