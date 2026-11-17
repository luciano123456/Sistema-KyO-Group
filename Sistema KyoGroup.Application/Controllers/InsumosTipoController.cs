using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaKyoGroup.BLL.Common;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.DAL;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.Application.Controllers;

[Authorize]
public class InsumosTipoController : Controller
{
    private readonly IInsumosTipoService _service;

    public InsumosTipoController(IInsumosTipoService service)
    {
        _service = service;
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Lista()
    {
        var items = await _service.Listar();
        return Ok(items.Select(c => new { c.Id, c.Nombre }).ToList());
    }

    [HttpPost]
    public async Task<IActionResult> Insertar([FromBody] NombreDto model)
    {
        var nombre = (model?.Nombre ?? "").Trim();
        if (nombre.Length == 0)
            return Ok(new { valor = false, mensaje = "El nombre es obligatorio." });
        if (nombre.Length > 80)
            return Ok(new { valor = false, mensaje = "El nombre puede tener hasta 80 caracteres." });

        var dup = await BuscarDuplicado(nombre, 0);
        if (dup != null)
        {
            return Ok(new
            {
                valor = false,
                tipo = "duplicado",
                idReferencia = dup.Id,
                mensaje = $"Ya existe un tipo de insumo con el nombre '{dup.Nombre}'."
            });
        }

        var entity = new InsumosTipo { Nombre = nombre };
        var ok = await _service.Insertar(entity);
        return Ok(new { valor = ok, id = entity.Id, mensaje = ok ? "Tipo creado." : "No se pudo crear el tipo." });
    }

    [HttpPut]
    public async Task<IActionResult> Actualizar([FromBody] NombreDto model)
    {
        if (model == null || model.Id <= 0)
            return Ok(new { valor = false, mensaje = "Datos inválidos." });

        var nombre = (model.Nombre ?? "").Trim();
        if (nombre.Length == 0)
            return Ok(new { valor = false, mensaje = "El nombre es obligatorio." });
        if (nombre.Length > 80)
            return Ok(new { valor = false, mensaje = "El nombre puede tener hasta 80 caracteres." });

        var dup = await BuscarDuplicado(nombre, model.Id);
        if (dup != null)
        {
            return Ok(new
            {
                valor = false,
                tipo = "duplicado",
                idReferencia = dup.Id,
                mensaje = $"Ya existe otro tipo de insumo con el nombre '{dup.Nombre}'."
            });
        }

        var ok = await _service.Actualizar(new InsumosTipo { Id = model.Id, Nombre = nombre });
        return Ok(new { valor = ok });
    }

    [HttpDelete]
    public async Task<IActionResult> Eliminar(int id, bool cascade = false)
    {
        var sr = await DeleteOperationHelper.ExecuteAsync(
            () => _service.Eliminar(id),
            "el tipo de insumo",
            "Tipo eliminado correctamente.",
            id);
        return Ok(sr.ToEliminarJson());
    }

    [HttpGet]
    public async Task<IActionResult> EditarInfo(int id)
    {
        var item = await _service.Obtener(id);
        if (item == null) return NotFound();
        return Ok(new { item.Id, item.Nombre });
    }

    private async Task<InsumosTipo?> BuscarDuplicado(string nombre, int idExcluir)
    {
        var clave = CatalogoNombre.Normalizar(nombre);
        if (clave.Length == 0) return null;
        var todos = await _service.Listar();
        return todos.FirstOrDefault(x =>
            x.Id != idExcluir &&
            CatalogoNombre.Normalizar(x.Nombre) == clave);
    }

    public class NombreDto
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
    }
}
