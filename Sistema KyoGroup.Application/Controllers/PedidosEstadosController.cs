using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaKyoGroup.BLL.Common;
using SistemaKyoGroup.BLL.Service;

namespace SistemaKyoGroup.Application.Controllers;

[Authorize]
public class PedidosEstadosController : Controller
{
    private readonly IPedidosService _service;

    public PedidosEstadosController(IPedidosService service) => _service = service;

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Lista()
    {
        var items = await _service.ListarEstados();
        return Ok(items.Select(e => new PedidoEstadoNombre { Id = e.Id, Nombre = e.Nombre }));
    }

    [HttpPost]
    public async Task<IActionResult> Insertar([FromBody] PedidoEstadoNombre model)
    {
        if (string.IsNullOrWhiteSpace(model?.Nombre))
            return Ok(new { valor = false, mensaje = "El nombre es obligatorio." });

        var nombre = model.Nombre.Trim();
        if (nombre.Equals("Emitido", StringComparison.OrdinalIgnoreCase)
            || nombre.Equals("Anulado", StringComparison.OrdinalIgnoreCase))
            return Ok(new { valor = false, mensaje = "Emitido y Anulado los asigna el sistema." });

        var todos = await _service.ListarEstados();
        var dup = todos.FirstOrDefault(x =>
            string.Equals(x.Nombre?.Trim(), nombre, StringComparison.OrdinalIgnoreCase));
        if (dup != null)
        {
            return Ok(new
            {
                valor = false,
                tipo = "duplicado",
                idReferencia = dup.Id,
                mensaje = $"Ya existe un estado con el nombre '{dup.Nombre}'."
            });
        }

        var ok = await _service.InsertarEstado(nombre);
        return Ok(new { valor = ok, mensaje = ok ? "Estado creado." : "No se pudo crear el estado." });
    }

    [HttpPut]
    public async Task<IActionResult> Actualizar([FromBody] PedidoEstadoNombre model)
    {
        if (model == null || model.Id <= 0 || string.IsNullOrWhiteSpace(model.Nombre))
            return Ok(new { valor = false, mensaje = "Datos inválidos." });

        var nombre = model.Nombre.Trim();
        var todos = await _service.ListarEstados();
        var dup = todos.FirstOrDefault(x =>
            x.Id != model.Id &&
            string.Equals(x.Nombre?.Trim(), nombre, StringComparison.OrdinalIgnoreCase));
        if (dup != null)
        {
            return Ok(new
            {
                valor = false,
                tipo = "duplicado",
                idReferencia = dup.Id,
                mensaje = $"Ya existe otro estado con el nombre '{dup.Nombre}'."
            });
        }

        var ok = await _service.ActualizarEstado(model.Id, nombre);
        return Ok(new { valor = ok });
    }

    [HttpDelete]
    public async Task<IActionResult> Eliminar(int id, bool cascade = false)
    {
        var sr = await DeleteOperationHelper.ExecuteAsync(
            () => _service.EliminarEstado(id),
            "el estado",
            "Estado eliminado correctamente.",
            id);
        return Ok(sr.ToEliminarJson());
    }

    [HttpGet]
    public async Task<IActionResult> EditarInfo(int id)
    {
        var item = await _service.ObtenerEstado(id);
        if (item == null) return NotFound();
        return Ok(new PedidoEstadoNombre { Id = item.Id, Nombre = item.Nombre });
    }

    public class PedidoEstadoNombre
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
    }
}
