using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaKyoGroup.Application.Extensions;
using SistemaKyoGroup.Application.Helpers;
using SistemaKyoGroup.Application.Services;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.DAL.Grid;
using SistemaKyoGroup.Models.Ventas;
using System.Text.RegularExpressions;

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
    private readonly IVentasImportacionCola _cola;

    public VentasController(IVentasService service, ILogger<VentasController> logger, IWebHostEnvironment env,
        ILocalesAsignadosService localesAsignados, IVentasImportacionCola cola)
    {
        _service = service;
        _logger = logger;
        _env = env;
        _localesAsignados = localesAsignados;
        _cola = cola;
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
    [AllowAnonymous]
    public IActionResult Clientes() => RedirectToAction(nameof(Index), new { sec = "clientes" });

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

    /// <summary>
    /// Manda un Excel a cargarse en segundo plano: lo guarda y lo deja en la cola. La carga sigue aunque la persona
    /// se vaya de la pantalla. El avance se consulta en <see cref="EstadoImportaciones"/>.
    /// </summary>
    [HttpPost]
    [RequestSizeLimit(MaximoArchivo + 2L * 1024 * 1024)]
    public async Task<IActionResult> EncolarImportacion(
        [FromForm] IFormFile? file, [FromForm] int? idLocal, [FromForm] bool reemplazar, [FromForm] string? mapaLocales)
    {
        var userId = User.GetUserId() ?? 0;
        if (userId <= 0) return Unauthorized();
        if (file is null || file.Length <= 0)
            return BadRequest(new { mensaje = "No se recibió el archivo o está vacío." });
        var extension = Path.GetExtension(file.FileName);
        if (!extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".xlsm", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { mensaje = $"{file.FileName}: sólo se admiten .xlsx y .xlsm." });
        if (file.Length > MaximoArchivo)
            return BadRequest(new { mensaje = $"{file.FileName}: el archivo pesa más de 25 MB." });

        var (locales, error) = await Alcance(idLocal);
        if (error is not null) return error;

        var mapa = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(mapaLocales))
        {
            try
            {
                var leido = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, int>>(mapaLocales);
                foreach (var par in leido ?? new Dictionary<string, int>()) mapa[par.Key] = par.Value;
            }
            catch (System.Text.Json.JsonException)
            {
                return BadRequest(new { mensaje = "No se entendió a qué local corresponde cada local del archivo." });
            }
        }

        try
        {
            await using var stream = file.OpenReadStream();
            var id = await _cola.EncolarAsync(userId, file.FileName, stream, idLocal, reemplazar, mapa, locales);
            return Ok(new { Id = id, Archivo = Path.GetFileName(file.FileName) });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { mensaje = ex.Message });
        }
        catch (Exception ex)
        {
            return ErrorServidor(ex, "No pudimos recibir el archivo por un problema del servidor. Probá de nuevo.",
                "Error al encolar la importación de ventas ({Archivo})", file.FileName);
        }
    }

    /// <summary>Borra un archivo cargado con todas sus ventas, resúmenes y avisos.</summary>
    [HttpDelete]
    public async Task<IActionResult> EliminarImportacion(int id)
    {
        var userId = User.GetUserId() ?? 0;
        if (userId <= 0) return Unauthorized();
        var (locales, error) = await Alcance();
        if (error is not null) return error;
        try
        {
            return await _service.EliminarImportacionAsync(id, userId, locales)
                ? Ok(new { Ok = true, Mensaje = "El archivo y todas sus ventas se eliminaron." })
                : Conflict(new { mensaje = "Ese archivo ya no existe. Actualizá la pantalla." });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { mensaje = ex.Message });
        }
        catch (Exception ex)
        {
            return ErrorServidor(ex, "No pudimos eliminar el archivo por un problema del servidor. No se borró nada: probá de nuevo.",
                "Error al eliminar la importación de ventas {IdImportacion}", id);
        }
    }

    /// <summary>Borra una sola venta. Si era la última del archivo, el archivo también se quita.</summary>
    [HttpDelete]
    public async Task<IActionResult> EliminarOperacion(long id)
    {
        var userId = User.GetUserId() ?? 0;
        if (userId <= 0) return Unauthorized();
        var (locales, error) = await Alcance();
        if (error is not null) return error;
        try
        {
            return await _service.EliminarOperacionAsync(id, userId, locales)
                ? Ok(new { Ok = true, Mensaje = "La venta se eliminó." })
                : Conflict(new { mensaje = "Esa venta ya no existe. Actualizá la pantalla." });
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { mensaje = ex.Message });
        }
        catch (Exception ex)
        {
            return ErrorServidor(ex, "No pudimos eliminar la venta por un problema del servidor. No se borró nada: probá de nuevo.",
                "Error al eliminar la venta de ventas {IdOperacion}", id);
        }
    }

    [HttpGet]
    public IActionResult EstadoImportaciones()
    {
        var userId = User.GetUserId() ?? 0;
        return userId <= 0 ? Unauthorized() : Ok(_cola.Estado(userId));
    }

    [HttpPost]
    public IActionResult DescartarImportaciones()
    {
        var userId = User.GetUserId() ?? 0;
        return userId <= 0 ? Unauthorized() : Ok(new { Quitados = _cola.Descartar(userId) });
    }

    [HttpPost]
    public IActionResult CancelarImportaciones()
    {
        var userId = User.GetUserId() ?? 0;
        return userId <= 0 ? Unauthorized() : Ok(new { Cancelados = _cola.CancelarPendientes(userId) });
    }

    [HttpPost]
    public IActionResult ReintentarImportacion(string id)
    {
        var userId = User.GetUserId() ?? 0;
        if (userId <= 0) return Unauthorized();
        return _cola.Reintentar(userId, id)
            ? Ok(new { Ok = true })
            : Conflict(new { mensaje = "Este archivo ya no se puede reintentar. Volvé a elegirlo en Cargar Excel." });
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

    /// <summary>Archivos cargados para la grilla (protocolo DataTables: orden, búsqueda y filtros por columna en el servidor).</summary>
    [HttpGet]
    public async Task<IActionResult> HistorialGrid(int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var draw = DataTablesRequestHelper.GetDraw(Request);
        var (locales, error) = await Alcance(idLocal);
        if (error is not null) return error;
        try
        {
            var result = await _service.HistorialGridAsync(PedidoGrilla(), idLocal, desde, hasta, locales);
            return Ok(new { draw, recordsTotal = result.Total, recordsFiltered = result.Filtered, data = result.Items });
        }
        catch (Exception ex)
        {
            return ErrorGrilla(ex, draw, "Error al listar los archivos de ventas cargados");
        }
    }

    /// <summary>Ventas cargadas para la grilla (protocolo DataTables) + resumen con los mismos filtros en «resumen».</summary>
    [HttpGet]
    public async Task<IActionResult> OperacionesGrid(int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var draw = DataTablesRequestHelper.GetDraw(Request);
        var (locales, error) = await Alcance(idLocal);
        if (error is not null) return error;
        try
        {
            var result = await _service.OperacionesGridAsync(PedidoGrilla(), idLocal, desde, hasta, locales);
            return Ok(new { draw, recordsTotal = result.Total, recordsFiltered = result.Filtered, data = result.Items, resumen = result.Resumen });
        }
        catch (Exception ex)
        {
            return ErrorGrilla(ex, draw, "Error al listar las ventas");
        }
    }

    /// <summary>Control diario para la grilla (protocolo DataTables) + resumen de todo el período en «resumen».</summary>
    [HttpGet]
    public async Task<IActionResult> ConciliacionesGrid(int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var draw = DataTablesRequestHelper.GetDraw(Request);
        var (locales, error) = await Alcance(idLocal);
        if (error is not null) return error;
        try
        {
            var rango = Rango(desde, hasta);
            var result = await _service.ConciliacionesGridAsync(PedidoGrilla(), idLocal, rango.Desde, rango.Hasta, locales);
            return Ok(new { draw, recordsTotal = result.Total, recordsFiltered = result.Filtered, data = result.Items, resumen = result.Resumen });
        }
        catch (Exception ex)
        {
            return ErrorGrilla(ex, draw, "Error al calcular el control diario de ventas");
        }
    }

    /// <summary>Diferencias de cobro para la grilla (protocolo DataTables) + resumen del período en «resumen».</summary>
    [HttpGet]
    public async Task<IActionResult> AjustesGrid(int? idLocal = null, DateTime? desde = null, DateTime? hasta = null)
    {
        var draw = DataTablesRequestHelper.GetDraw(Request);
        var (locales, error) = await Alcance(idLocal);
        if (error is not null) return error;
        try
        {
            var result = await _service.AjustesGridAsync(PedidoGrilla(), idLocal, desde, hasta, locales);
            return Ok(new { draw, recordsTotal = result.Total, recordsFiltered = result.Filtered, data = result.Items, resumen = result.Resumen });
        }
        catch (Exception ex)
        {
            return ErrorGrilla(ex, draw, "Error al listar las diferencias de cobro");
        }
    }

    /// <summary>Borra varios archivos cargados con todas sus ventas. Responde qué se borró y qué no (y por qué).</summary>
    [HttpPost]
    public async Task<IActionResult> EliminarImportacionesMasivo([FromBody] VentaIdsRequestDto body)
    {
        var ids = IdsDelPedido(body, int.MaxValue);
        if (ids is null) return BadRequest(new { valor = false, mensaje = "Elegí al menos un archivo (hasta 1000 por vez)." });
        var userId = User.GetUserId() ?? 0;
        if (userId <= 0) return Unauthorized();
        var (locales, error) = await Alcance();
        if (error is not null) return error;
        try
        {
            var result = await _service.EliminarImportacionesMasivoAsync(ids.Select(x => (int)x).ToList(), userId, locales);
            return RespuestaMasiva(result, "archivo", "archivos");
        }
        catch (Exception ex)
        {
            return ErrorServidor(ex, "No pudimos eliminar los archivos por un problema del servidor. Probá de nuevo.",
                "Error en el borrado masivo de importaciones de ventas");
        }
    }

    /// <summary>Borra varias ventas a la vez. Si algún archivo se queda sin ventas, también se quita.</summary>
    [HttpPost]
    public async Task<IActionResult> EliminarOperacionesMasivo([FromBody] VentaIdsRequestDto body)
    {
        var ids = IdsDelPedido(body, long.MaxValue);
        if (ids is null) return BadRequest(new { valor = false, mensaje = "Elegí al menos una venta (hasta 1000 por vez)." });
        var userId = User.GetUserId() ?? 0;
        if (userId <= 0) return Unauthorized();
        var (locales, error) = await Alcance();
        if (error is not null) return error;
        try
        {
            var result = await _service.EliminarOperacionesMasivoAsync(ids, userId, locales);
            return RespuestaMasiva(result, "venta", "ventas");
        }
        catch (Exception ex)
        {
            return ErrorServidor(ex, "No pudimos eliminar las ventas por un problema del servidor. No se borró nada: probá de nuevo.",
                "Error en el borrado masivo de ventas");
        }
    }

    private const int MaximoPorBorradoMasivo = 1000;

    /// <summary>Ids válidos del pedido (sin repetir, positivos y que entren en <paramref name="tope"/>). null si no hay ninguno o son demasiados.</summary>
    private static List<long>? IdsDelPedido(VentaIdsRequestDto? body, long tope)
    {
        var ids = (body?.Ids ?? new List<long>()).Where(x => x > 0 && x <= tope).Distinct().ToList();
        return ids.Count is > 0 and <= MaximoPorBorradoMasivo ? ids : null;
    }

    /// <summary>
    /// Respuesta que entiende el botón «Eliminar» de las grillas: valor = true si se borró algo (o si no había nada que fallar)
    /// y la lista de fallidos para avisar de lo que no se pudo.
    /// </summary>
    private IActionResult RespuestaMasiva(VentaEliminacionMasivaDto result, string singular, string plural)
    {
        var fallidos = result.Fallidos.Select(f => new { id = f.Id, etiqueta = f.Etiqueta, motivo = f.Motivo }).ToList();
        var mensaje = result.Eliminados == 0
            ? $"No se pudo eliminar ninguno de los {plural} seleccionados."
            : fallidos.Count == 0
                ? $"Se eliminaron {result.Eliminados} {(result.Eliminados == 1 ? singular : plural)}."
                : $"Se eliminaron {result.Eliminados}. No se pudieron eliminar {fallidos.Count}.";
        return Ok(new { valor = result.Eliminados > 0 || fallidos.Count == 0, mensaje, eliminados = result.Eliminados, fallidos });
    }

    /// <summary>Pedido de la grilla, con tope de filas: «Todos» en una tabla de ventas podría traer cientos de miles.</summary>
    private GridQuery PedidoGrilla()
    {
        var grid = DataTablesRequestHelper.Parse(Request);
        if (grid.Take <= 0) grid.Take = 200;
        return grid;
    }

    /// <summary>
    /// Si falla la consulta se devuelve la grilla vacía (con el aviso en «mensaje»): una página rota no sirve de nada.
    /// «instalado = false» le avisa a la pantalla que faltan las tablas del módulo.
    /// </summary>
    private IActionResult ErrorGrilla(Exception ex, int draw, string plantillaLog)
    {
        _logger.LogError(ex, plantillaLog);
        var sinTablas = Regex.IsMatch(ex.GetBaseException().Message, "Invalid object name|no existe|does not exist", RegexOptions.IgnoreCase);
        var mensaje = sinTablas
            ? "El módulo de ventas todavía no está instalado. Avisale al administrador del sistema."
            : "No pudimos cargar la lista por un problema del servidor. Probá de nuevo.";
        return Ok(new { draw, recordsTotal = 0, recordsFiltered = 0, data = Array.Empty<object>(), mensaje, instalado = !sinTablas });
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
    public async Task<IActionResult> RankingClientes(
        int pagina = 1, int tamano = 25, int? idLocal = null, DateTime? desde = null,
        DateTime? hasta = null, string? buscar = null, string? orden = "monto")
    {
        var (locales, error) = await Alcance(idLocal);
        if (error is not null) return error;
        var rango = Rango(desde, hasta);
        return Ok(await _service.RankingClientesAsync(
            pagina, tamano, idLocal, rango.Desde, rango.Hasta, buscar, orden, locales));
    }

    [HttpGet]
    public async Task<IActionResult> RankingClienteVentas(
        string clave, int pagina = 1, int tamano = 25, int? idLocal = null,
        DateTime? desde = null, DateTime? hasta = null)
    {
        if (string.IsNullOrWhiteSpace(clave))
            return BadRequest(new { mensaje = "Falta el cliente." });
        var (locales, error) = await Alcance(idLocal);
        if (error is not null) return error;
        var rango = Rango(desde, hasta);
        return Ok(await _service.RankingClienteVentasAsync(
            clave, pagina, tamano, idLocal, rango.Desde, rango.Hasta, locales));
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
