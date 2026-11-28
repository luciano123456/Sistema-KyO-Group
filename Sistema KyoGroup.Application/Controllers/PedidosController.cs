using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaKyoGroup.Application.Extensions;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.Models.Pedidos;

namespace SistemaKyoGroup.Application.Controllers;

[Authorize]
public class PedidosController : Controller
{
    private readonly IPedidosService _service;

    public PedidosController(IPedidosService service) => _service = service;

    [AllowAnonymous]
    public IActionResult Index() => View();

    [AllowAnonymous]
    public IActionResult Editor(int id = 0)
    {
        ViewData["IdPedido"] = id;
        return View();
    }

    /// <summary>Carga del pedido por el local (cantidades pedidas).</summary>
    [AllowAnonymous]
    public IActionResult CargaLocal(int id = 0, int idLocal = 0)
    {
        ViewData["IdPedido"] = id;
        ViewData["IdLocal"] = idLocal;
        return View();
    }

    /// <summary>Dashboard comparativo multi-local para Compras.</summary>
    [AllowAnonymous]
    public IActionResult Comparativa() => View();

    [HttpGet]
    public async Task<IActionResult> Lista(int idLocal = 0, string? estado = null)
    {
        try
        {
            return Ok(await _service.Listar(idLocal, estado));
        }
        catch (Exception ex)
        {
            return BadRequest(new { mensaje = MensajeSql(ex) });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Obtener(int id)
    {
        try
        {
            var pedido = await _service.Obtener(id);
            if (pedido == null) return NotFound(new { mensaje = "El pedido no existe." });
            return Ok(pedido);
        }
        catch (Exception ex)
        {
            return BadRequest(new { mensaje = MensajeSql(ex) });
        }
    }

    [HttpPost]
    public async Task<IActionResult> Guardar([FromBody] PedidoGuardarDto model)
    {
        try
        {
            var r = await _service.Guardar(model, User.GetUserId() ?? 1);
            return Ok(new { valor = r.Ok, mensaje = r.Mensaje, id = r.IdReferencia });
        }
        catch (Exception ex)
        {
            return BadRequest(new { valor = false, mensaje = MensajeSql(ex) });
        }
    }

    [HttpPost]
    public async Task<IActionResult> Eliminar(int id)
    {
        try
        {
            var r = await _service.Eliminar(id, User.GetUserId() ?? 1);
            return Ok(new { valor = r.Ok, mensaje = r.Mensaje });
        }
        catch (Exception ex)
        {
            return BadRequest(new { valor = false, mensaje = MensajeSql(ex) });
        }
    }

    [HttpPost]
    public async Task<IActionResult> Anular(int id)
    {
        try
        {
            var r = await _service.Anular(id, User.GetUserId() ?? 1);
            return Ok(new { valor = r.Ok, mensaje = r.Mensaje });
        }
        catch (Exception ex)
        {
            return BadRequest(new { valor = false, mensaje = MensajeSql(ex) });
        }
    }

    [HttpPost]
    public async Task<IActionResult> Emitir(int id)
    {
        try
        {
            var r = await _service.EmitirOrdenes(id, User.GetUserId() ?? 1);
            return Ok(new { valor = r.Ok, mensaje = r.Mensaje, id = r.IdReferencia });
        }
        catch (Exception ex)
        {
            return BadRequest(new { valor = false, mensaje = MensajeSql(ex) });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Sugerir(int idLocal, DateTime desde, DateTime hasta, int dias = 7)
    {
        try
        {
            return Ok(await _service.Sugerir(idLocal, desde, hasta, dias));
        }
        catch (Exception ex)
        {
            return BadRequest(new { mensaje = MensajeSql(ex) });
        }
    }

    [HttpGet]
    public async Task<IActionResult> BuscarInsumos(string q)
    {
        try
        {
            return Ok(await _service.BuscarInsumos(q));
        }
        catch (Exception ex)
        {
            return BadRequest(new { mensaje = MensajeSql(ex) });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Catalogo()
    {
        try
        {
            return Ok(await _service.ListarCatalogo());
        }
        catch (Exception ex)
        {
            return BadRequest(new { mensaje = MensajeSql(ex) });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Buscar(string q, string? tipo = null)
    {
        try
        {
            return Ok(await _service.Buscar(q, tipo));
        }
        catch (Exception ex)
        {
            return BadRequest(new { mensaje = MensajeSql(ex) });
        }
    }

    [HttpGet]
    public async Task<IActionResult> ComparativaDatos(int idLocal = 0, bool soloAbiertos = true)
    {
        try
        {
            return Ok(await _service.Comparativa(idLocal, soloAbiertos));
        }
        catch (Exception ex)
        {
            return BadRequest(new { mensaje = MensajeSql(ex) });
        }
    }

    [HttpPost]
    public async Task<IActionResult> GuardarAjustes([FromBody] PedidoAjustesDto model)
    {
        try
        {
            var r = await _service.GuardarAjustes(model, User.GetUserId() ?? 1);
            return Ok(new { valor = r.Ok, mensaje = r.Mensaje, id = r.IdReferencia });
        }
        catch (Exception ex)
        {
            return BadRequest(new { valor = false, mensaje = MensajeSql(ex) });
        }
    }

    [HttpGet]
    public async Task<IActionResult> AbiertoLocal(int idLocal)
    {
        try
        {
            if (idLocal <= 0) return BadRequest(new { mensaje = "Elegí el local." });
            var pedido = await _service.ObtenerAbiertoLocal(idLocal);
            if (pedido == null) return Ok(new { existe = false });
            return Ok(new { existe = true, pedido });
        }
        catch (Exception ex)
        {
            return BadRequest(new { mensaje = MensajeSql(ex) });
        }
    }

    private static string MensajeSql(Exception ex)
    {
        var texto = ex.GetBaseException().Message;
        if (texto.Contains("Invalid object name", StringComparison.OrdinalIgnoreCase)
            || texto.Contains("Pedidos", StringComparison.OrdinalIgnoreCase) && texto.Contains("Invalid", StringComparison.OrdinalIgnoreCase))
            return "Faltan las tablas de pedidos. Ejecutá los scripts 013, 014 y 015 de DataBaseScripts.";
        if (texto.Contains("Invalid column name", StringComparison.OrdinalIgnoreCase))
            return "Falta actualizar la base. Ejecutá los scripts 017 y 029 de DataBaseScripts (Pedido local / Motivo ajuste).";
        return texto;
    }
}
