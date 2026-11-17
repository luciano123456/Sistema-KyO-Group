using Microsoft.AspNetCore.Mvc;
using SistemaKyoGroup.BLL.Service;

namespace SistemaKyoGroup.Application.Extensions
{
    public static class LocalesAsignadosExtensions
    {
        public const string MensajeLocalNoAsignado = "No tenés asignado ese local. Pedile al administrador que te lo asigne.";

        /// <summary>
        /// Locales asignados al usuario logueado. Si se pide un local puntual que no tiene asignado, devuelve el error (403) para responder.
        /// Sin local (null o 0) = todos sus locales asignados.
        /// </summary>
        public static async Task<(IReadOnlyCollection<int> Locales, IActionResult? Error)> LocalesAsignadosAsync(
            this ControllerBase controller, ILocalesAsignadosService service, int? idLocal = null)
        {
            var idUsuario = controller.User.GetUserId() ?? 0;
            if (idUsuario <= 0) return (Array.Empty<int>(), controller.Unauthorized());
            var locales = await service.IdsAsync(idUsuario);
            if (idLocal > 0 && !locales.Contains(idLocal.Value))
                return (locales, controller.StatusCode(StatusCodes.Status403Forbidden, new { mensaje = MensajeLocalNoAsignado, Mensaje = MensajeLocalNoAsignado }));
            return (locales, null);
        }
    }
}
