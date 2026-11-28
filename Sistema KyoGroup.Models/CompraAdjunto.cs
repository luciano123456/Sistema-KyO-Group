using System;

namespace SistemaKyoGroup.Models;

/// <summary>PDF o imagen de factura/remito adjunto a una compra.</summary>
public class CompraAdjunto
{
    public int Id { get; set; }

    public int IdCompra { get; set; }

    /// <summary>Nombre original del archivo subido.</summary>
    public string NombreOriginal { get; set; } = "";

    /// <summary>Ruta web relativa (ej. /Uploads/Compras/12/xxx.pdf).</summary>
    public string RutaRelativa { get; set; } = "";

    public string ContentType { get; set; } = "";

    public long TamanoBytes { get; set; }

    public int IdUsuarioRegistra { get; set; }

    public DateTime FechaRegistra { get; set; }

    public virtual Compra IdCompraNavigation { get; set; } = null!;

    public virtual User IdUsuarioRegistraNavigation { get; set; } = null!;
}
