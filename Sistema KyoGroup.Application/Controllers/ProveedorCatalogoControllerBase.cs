using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaKyoGroup.BLL.Common;
using SistemaKyoGroup.BLL.Service;
using SistemaKyoGroup.DAL.Repository;
using SistemaKyoGroup.Models;

namespace SistemaKyoGroup.Application.Controllers;

[Authorize]
public abstract class ProveedorCatalogoControllerBase<T> : Controller
    where T : class, ICatalogoNombre, new()
{
    private readonly IProveedorCatalogoService<T> _service;

    protected ProveedorCatalogoControllerBase(IProveedorCatalogoService<T> service)
    {
        _service = service;
    }

    protected abstract string Titulo { get; }
    protected abstract string Frase { get; }
    protected abstract string FraseIndef { get; }
    protected abstract string FraseOtro { get; }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Lista()
    {
        var items = await _service.Listar();
        return Ok(items.Select(c => new { c.Id, c.Nombre }).ToList());
    }

    [HttpPost]
    public async Task<IActionResult> Insertar([FromBody] CatalogoNombre model)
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
                mensaje = $"Ya existe {FraseIndef} con el nombre '{dup.Nombre}'."
            });
        }

        var entity = new T { Nombre = nombre };
        var ok = await _service.Insertar(entity);
        return Ok(new { valor = ok, id = entity.Id, mensaje = ok ? $"{Titulo} creado." : $"No se pudo crear {FraseIndef}." });
    }

    [HttpPut]
    public async Task<IActionResult> Actualizar([FromBody] CatalogoNombre model)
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
                mensaje = $"Ya existe {FraseOtro} con el nombre '{dup.Nombre}'."
            });
        }

        var ok = await _service.Actualizar(new T { Id = model.Id, Nombre = nombre });
        return Ok(new { valor = ok });
    }

    [HttpDelete]
    public async Task<IActionResult> Eliminar(int id, bool cascade = false)
    {
        var sr = await DeleteOperationHelper.ExecuteAsync(
            () => _service.Eliminar(id),
            $"el {Frase}",
            $"{Titulo} eliminado correctamente.",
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

    private async Task<T?> BuscarDuplicado(string nombre, int idExcluir)
    {
        var clave = ProveedoresRubrosRepository.NormalizarNombre(nombre);
        if (clave.Length == 0) return null;
        var todos = await _service.Listar();
        return todos.FirstOrDefault(x =>
            x.Id != idExcluir &&
            ProveedoresRubrosRepository.NormalizarNombre(x.Nombre) == clave);
    }

    public class CatalogoNombre
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
    }
}

public class ProveedoresSubrubrosController : ProveedorCatalogoControllerBase<ProveedorSubrubro>
{
    public ProveedoresSubrubrosController(IProveedorCatalogoService<ProveedorSubrubro> service) : base(service) { }
    protected override string Titulo => "Subrubro";
    protected override string Frase => "subrubro";
    protected override string FraseIndef => "un subrubro";
    protected override string FraseOtro => "otro subrubro";
}

public class ProveedoresFormasPagoController : ProveedorCatalogoControllerBase<ProveedorFormaPago>
{
    public ProveedoresFormasPagoController(IProveedorCatalogoService<ProveedorFormaPago> service) : base(service) { }
    protected override string Titulo => "Forma de pago";
    protected override string Frase => "forma de pago";
    protected override string FraseIndef => "una forma de pago";
    protected override string FraseOtro => "otra forma de pago";
}
