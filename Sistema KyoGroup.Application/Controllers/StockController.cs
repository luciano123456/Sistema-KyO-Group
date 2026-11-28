using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaKyoGroup.Application.Extensions;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.Models.Stock;

namespace SistemaKyoGroup.Application.Controllers;

[Authorize]
public class StockController : Controller
{
    private readonly IStockService _stock;

    public StockController(IStockService stock) => _stock = stock;

    [AllowAnonymous]
    public IActionResult Index() => View();

    [HttpGet]
    public Task<IActionResult> Resumen() => Safe(() => _stock.Resumen());

    [HttpGet]
    public Task<IActionResult> Inventario(string? tipo, string? alerta, string? texto, int? idLocal)
        => Safe(() => _stock.Inventario(tipo, alerta, texto, idLocal));

    [HttpGet]
    public Task<IActionResult> Historial(string? tipo, int? idItem, string? origen, string? desde, string? hasta, int? idLocal)
        => Safe(() => _stock.Historial(tipo, idItem, origen, StockService.ParseFechaFiltro(desde), StockService.ParseFechaFiltro(hasta), idLocal));

    [HttpGet]
    public Task<IActionResult> Alertas() => Safe(() => _stock.Alertas());

    [HttpGet]
    public Task<IActionResult> Analisis(string? desde, string? hasta, int? idLocal, int anio = 0)
        => Safe(() => _stock.Analisis(StockService.ParseFechaFiltro(desde), StockService.ParseFechaFiltro(hasta), idLocal, anio));

    [HttpGet]
    public Task<IActionResult> Catalogo(string tipo = "INSUMO")
        => Safe(() => _stock.Catalogo(tipo));

    [HttpGet]
    public Task<IActionResult> Saldos(string tipo, string ids)
    {
        var list = (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => int.TryParse(x, out var n) ? n : 0).Where(n => n > 0);
        return Safe(() => _stock.SaldosMapa(tipo, list));
    }

    [HttpPost]
    public Task<IActionResult> Movimiento([FromBody] StockManualRequest req)
        => SafeResult(() => _stock.MovimientoManual(req, User.GetUserId() ?? 0));

    [HttpPost]
    public Task<IActionResult> Transferir([FromBody] StockTransferenciaRequest req)
        => SafeResult(() => _stock.Transferir(req, User.GetUserId() ?? 0));

    [HttpPost]
    public Task<IActionResult> Minimo([FromBody] StockMinimoRequest req)
        => SafeResult(() => _stock.ActualizarMinimo(req));

    [HttpPost]
    [HttpDelete]
    public Task<IActionResult> EliminarMovimiento(int id)
        => SafeResult(() => _stock.AnularMovimientoManual(id));

    private async Task<IActionResult> Safe<T>(Func<Task<T>> accion)
    {
        try { return Ok(await accion()); }
        catch (Exception ex)
        {
            return StatusCode(500, new { valor = false, mensaje = Mensaje(ex), tipo = "error" });
        }
    }

    private async Task<IActionResult> SafeResult(Func<Task<SistemaKyoGroup.BLL.Common.ServiceResult>> accion)
    {
        try
        {
            var r = await accion();
            return Ok(new { valor = r.Ok, mensaje = r.Mensaje, tipo = r.Tipo });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { valor = false, mensaje = Mensaje(ex), tipo = "error" });
        }
    }

    private static string Mensaje(Exception ex)
    {
        var m = ex.GetBaseException().Message ?? ex.Message;
        if (m.Contains("Invalid column name", StringComparison.OrdinalIgnoreCase)
            || m.Contains("Invalid object name", StringComparison.OrdinalIgnoreCase))
            return "Faltan tablas de stock. Corré Scripts/010_Stock.sql en SSMS o reiniciá la app. Detalle: " + m;
        return m;
    }
}
