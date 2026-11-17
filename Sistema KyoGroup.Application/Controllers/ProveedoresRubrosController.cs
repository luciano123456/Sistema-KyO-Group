using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaKyoGroup.BLL.Common;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.DAL.Repository;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.Application.Controllers;

[Authorize]
public class ProveedoresRubrosController : Controller
{
    private readonly IProveedoresRubrosService _service;

    public ProveedoresRubrosController(IProveedoresRubrosService service)
    {
        _service = service;
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Lista()
    {
        var items = await _service.Listar();
        return Ok(items.Select(c => new ProveedorRubroNombre { Id = c.Id, Nombre = c.Nombre }).ToList());
    }

    [HttpPost]
    public async Task<IActionResult> Insertar([FromBody] ProveedorRubroNombre model)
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
                mensaje = $"Ya existe un rubro con el nombre '{dup.Nombre}'."
            });
        }

        var entity = new ProveedorRubro { Nombre = nombre };
        var ok = await _service.Insertar(entity);
        return Ok(new { valor = ok, id = entity.Id, mensaje = ok ? "Rubro creado." : "No se pudo crear el rubro." });
    }

    [HttpPut]
    public async Task<IActionResult> Actualizar([FromBody] ProveedorRubroNombre model)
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
                mensaje = $"Ya existe otro rubro con el nombre '{dup.Nombre}'."
            });
        }

        var ok = await _service.Actualizar(new ProveedorRubro { Id = model.Id, Nombre = nombre });
        return Ok(new { valor = ok });
    }

    [HttpDelete]
    public async Task<IActionResult> Eliminar(int id, bool cascade = false)
    {
        var sr = await DeleteOperationHelper.ExecuteAsync(
            () => _service.Eliminar(id),
            "el rubro",
            "Rubro eliminado correctamente.",
            id);
        return Ok(sr.ToEliminarJson());
    }

    [HttpGet]
    public async Task<IActionResult> EditarInfo(int id)
    {
        var item = await _service.Obtener(id);
        if (item == null) return NotFound();
        return Ok(new ProveedorRubroNombre { Id = item.Id, Nombre = item.Nombre });
    }

    private async Task<ProveedorRubro?> BuscarDuplicado(string nombre, int idExcluir)
    {
        var clave = ProveedoresRubrosRepository.NormalizarNombre(nombre);
        if (clave.Length == 0) return null;
        var todos = await _service.Listar();
        return todos.FirstOrDefault(x =>
            x.Id != idExcluir &&
            ProveedoresRubrosRepository.NormalizarNombre(x.Nombre) == clave);
    }

    public class ProveedorRubroNombre
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
    }
}
