using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaKyoGroup.Application.Extensions;
using SistemaKyoGroup.Application.Helpers;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.Models.RankingVentas;

namespace SistemaKyoGroup.Application.Controllers;

[Authorize]
public class RankingVentasController : Controller
{
    private const int MaxArchivos = 10;
    private const long MaxBytesPorArchivo = 20_000_000;
    private const int MaxLineasPorLote = 20_000;
    private readonly IRankingVentasService _service;
    private readonly ILogger<RankingVentasController> _logger;
    private readonly ILocalesAsignadosService _localesAsignados;

    public RankingVentasController(IRankingVentasService service, ILogger<RankingVentasController> logger,
        ILocalesAsignadosService localesAsignados)
    {
        _service = service;
        _logger = logger;
        _localesAsignados = localesAsignados;
    }

    private Task<(IReadOnlyCollection<int> Locales, IActionResult? Error)> Alcance(int idLocal = 0) =>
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
    public IActionResult Detalle(int id)
    {
        ViewBag.Id = id;
        return View();
    }

    [AllowAnonymous]
    public IActionResult Analisis() => RedirectToAction(nameof(Index), new { sec = "analisis" });

    [HttpGet]
    public async Task<IActionResult> ListaPaginada(DateTime? fechaDesde, DateTime? fechaHasta, int idLocal = 0, int idUnidadNegocio = 0)
    {
        var validacion = ValidarFiltros(fechaDesde, fechaHasta, idLocal, idUnidadNegocio);
        if (validacion != null) return validacion;
        var (locales, error) = await Alcance(idLocal);
        if (error != null) return error;
        var draw = DataTablesRequestHelper.GetDraw(Request);
        var grid = DataTablesRequestHelper.Parse(Request);
        var result = await _service.ListarPaginado(grid, fechaDesde, fechaHasta, idLocal, idUnidadNegocio, locales);
        return Ok(new { draw, recordsTotal = result.Total, recordsFiltered = result.Filtered, data = result.Items });
    }

    [HttpGet]
    public async Task<IActionResult> Kpis(DateTime? fechaDesde, DateTime? fechaHasta)
    {
        var validacion = ValidarPeriodo(fechaDesde, fechaHasta);
        if (validacion != null) return validacion;
        var (locales, error) = await Alcance();
        return error ?? Ok(await _service.ObtenerKpisIndex(fechaDesde, fechaHasta, locales));
    }

    [HttpGet]
    public async Task<IActionResult> ObtenerDetalle(int id)
    {
        if (id <= 0) return BadRequest(new { mensaje = "Identificador inválido." });
        var (locales, error) = await Alcance();
        if (error != null) return error;
        var d = await _service.ObtenerDetalle(id, locales);
        if (d == null) return NotFound();
        return Ok(d);
    }

    [HttpPost]
    public async Task<IActionResult> Eliminar([FromBody] IdRequest body)
    {
        if (body == null || body.Id <= 0) return BadRequest(new { mensaje = "Identificador inválido." });
        var uid = User.GetUserId() ?? 0;
        if (uid <= 0) return Unauthorized();
        var (locales, _) = await Alcance();
        var ok = await _service.Eliminar(body.Id, uid, locales);
        return Ok(new { valor = ok });
    }

    [HttpPost]
    [RequestSizeLimit(50_000_000)]
    public async Task<IActionResult> Previsualizar(List<IFormFile> files)
    {
        if (files == null || files.Count == 0)
            return BadRequest(new { mensaje = "No se recibieron archivos." });
        if (files.Count > MaxArchivos)
            return BadRequest(new { mensaje = $"Se permiten hasta {MaxArchivos} archivos por vez." });
        if (files.Any(f => f.Length <= 0 || f.Length > MaxBytesPorArchivo))
            return BadRequest(new { mensaje = "Cada archivo debe tener contenido y pesar como máximo 20 MB." });
        if (files.Any(f => !string.Equals(Path.GetExtension(f.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase)))
            return BadRequest(new { mensaje = "Sólo se admiten archivos .xlsx." });

        var (locales, error) = await Alcance();
        if (error != null) return error;
        var list = new List<RankingVentaPreviewArchivoDto>();
        foreach (var file in files)
        {
            if (file.Length == 0) continue;
            await using var stream = file.OpenReadStream();
            var parsed = RankingVentasExcelParser.Parse(stream, file.FileName);
            var enriched = await _service.EnriquecerPreviewAsync(parsed, locales);
            list.Add(enriched);
        }
        return Ok(list);
    }

    [HttpPost]
    [RequestSizeLimit(50_000_000)]
    public async Task<IActionResult> ConfirmarImportacion([FromBody] RankingVentaConfirmRequest request)
    {
        try
        {
            var uid = User.GetUserId() ?? 0;
            if (uid <= 0)
                return JsonConfirm(false, "Sesión expirada. Volvé a iniciar sesión.", 401);

            if (request?.Archivos == null || request.Archivos.Count == 0)
                return JsonConfirm(false, "Sin archivos para confirmar.", 400);
            if (request.Archivos.Count > MaxArchivos)
                return JsonConfirm(false, $"Se permiten hasta {MaxArchivos} archivos por vez.", 400);
            if (request.Archivos.Any(a => a == null || a.Lineas == null || a.Lineas.Count == 0)
                || request.Archivos.Sum(a => a.Lineas.Count) > MaxLineasPorLote)
                return JsonConfirm(false, $"El lote debe contener entre 1 y {MaxLineasPorLote} líneas.", 400);

            var (locales, _) = await Alcance();
            var batch = await _service.ConfirmarImportacionAsync(
                request.Archivos,
                uid,
                request.ReemplazarSiExiste,
                request.CrearRubrosFaltantes,
                locales);

            if (string.Equals(batch.Tipo, "rubrosFaltantes", StringComparison.OrdinalIgnoreCase))
            {
                return Ok(new
                {
                    ok = false,
                    tipo = "rubrosFaltantes",
                    mensaje = batch.Mensaje,
                    rubrosFaltantes = batch.RubrosFaltantes,
                    id = (int?)null,
                    resultados = Array.Empty<RankingVentaConfirmResultDto>()
                });
            }

            return Ok(new
            {
                ok = batch.Ok,
                mensaje = batch.Mensaje,
                id = batch.Id,
                resultados = batch.Resultados,
                archivosOk = batch.ArchivosOk,
                archivosNuevos = batch.ArchivosNuevos,
                archivosActualizados = batch.ArchivosActualizados,
                archivosError = batch.ArchivosError,
                lineasImportadas = batch.LineasImportadas
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al confirmar una importación de RankingVentas");
            return Ok(new
            {
                ok = false,
                mensaje = "No se pudo completar la importación.",
                id = (int?)null,
                resultados = Array.Empty<RankingVentaConfirmResultDto>()
            });
        }
    }

    private IActionResult JsonConfirm(bool ok, string mensaje, int status)
        => StatusCode(status, new
        {
            ok,
            mensaje,
            id = (int?)null,
            resultados = Array.Empty<RankingVentaConfirmResultDto>()
        });

    [HttpGet]
    public async Task<IActionResult> Resumen(DateTime? fechaDesde, DateTime? fechaHasta, int idLocal = 0, int idUnidadNegocio = 0)
    {
        var validacion = ValidarFiltros(fechaDesde, fechaHasta, idLocal, idUnidadNegocio);
        if (validacion != null) return validacion;
        var (locales, error) = await Alcance(idLocal);
        return error ?? Ok(await _service.Resumen(fechaDesde, fechaHasta, idLocal, idUnidadNegocio, locales));
    }

    [HttpGet]
    public async Task<IActionResult> SerieDiaria(DateTime? fechaDesde, DateTime? fechaHasta, int idLocal = 0, int idUnidadNegocio = 0)
    {
        var validacion = ValidarFiltros(fechaDesde, fechaHasta, idLocal, idUnidadNegocio);
        if (validacion != null) return validacion;
        var (locales, error) = await Alcance(idLocal);
        return error ?? Ok(await _service.SerieDiaria(fechaDesde, fechaHasta, idLocal, idUnidadNegocio, locales));
    }

    [HttpGet]
    public async Task<IActionResult> ComparativaLocales(DateTime? fechaDesde, DateTime? fechaHasta, int idUnidadNegocio = 0)
    {
        var validacion = ValidarFiltros(fechaDesde, fechaHasta, 0, idUnidadNegocio);
        if (validacion != null) return validacion;
        var (locales, error) = await Alcance();
        return error ?? Ok(await _service.ComparativaLocales(fechaDesde, fechaHasta, idUnidadNegocio, locales));
    }

    [HttpGet]
    public async Task<IActionResult> PorRubro(DateTime? fechaDesde, DateTime? fechaHasta, int idLocal = 0, int idUnidadNegocio = 0)
    {
        var validacion = ValidarFiltros(fechaDesde, fechaHasta, idLocal, idUnidadNegocio);
        if (validacion != null) return validacion;
        var (locales, error) = await Alcance(idLocal);
        return error ?? Ok(await _service.PorRubro(fechaDesde, fechaHasta, idLocal, idUnidadNegocio, locales));
    }

    [HttpGet]
    public async Task<IActionResult> TopProductos(DateTime? fechaDesde, DateTime? fechaHasta, int idLocal = 0, int idUnidadNegocio = 0, int top = 25)
    {
        var validacion = ValidarFiltros(fechaDesde, fechaHasta, idLocal, idUnidadNegocio);
        if (validacion != null) return validacion;
        if (top is < 1 or > 100) return BadRequest(new { mensaje = "Top debe estar entre 1 y 100." });
        var (locales, error) = await Alcance(idLocal);
        return error ?? Ok(await _service.TopProductos(fechaDesde, fechaHasta, idLocal, idUnidadNegocio, locales, top));
    }

    [HttpGet]
    public async Task<IActionResult> MatrizMensual(int anio, int mes, int idLocal = 0, int idUnidadNegocio = 0)
    {
        if (anio is < 2000 or > 2100 || mes is < 1 or > 12 || idLocal < 0 || idUnidadNegocio < 0)
            return BadRequest(new { mensaje = "Período o filtros inválidos." });
        var (locales, error) = await Alcance(idLocal);
        return error ?? Ok(await _service.MatrizMensual(anio, mes, idLocal, idUnidadNegocio, locales));
    }

    private BadRequestObjectResult? ValidarFiltros(
        DateTime? desde, DateTime? hasta, int idLocal, int idUnidadNegocio)
    {
        if (idLocal < 0 || idUnidadNegocio < 0)
            return BadRequest(new { mensaje = "Los filtros no pueden ser negativos." });
        return ValidarPeriodo(desde, hasta);
    }

    private BadRequestObjectResult? ValidarPeriodo(DateTime? desde, DateTime? hasta)
    {
        if (desde.HasValue && hasta.HasValue && desde.Value.Date > hasta.Value.Date)
            return BadRequest(new { mensaje = "La fecha desde no puede ser posterior a la fecha hasta." });
        return null;
    }

    public class IdRequest { public int Id { get; set; } }

    public class RankingVentaConfirmRequest
    {
        public bool ReemplazarSiExiste { get; set; }
        public bool CrearRubrosFaltantes { get; set; }
        public List<RankingVentaConfirmArchivoDto> Archivos { get; set; } = new();
    }
}
