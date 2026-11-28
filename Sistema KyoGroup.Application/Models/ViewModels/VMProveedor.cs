using System;

namespace SistemaKyoGroup.Application.Models.ViewModels
{
    public class VMProveedor
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = null!;
        public string? Apodo { get; set; }
        public string? Ubicacion { get; set; }
        public string? Telefono { get; set; }
        public string? Cbu { get; set; }
        public string? Cuit { get; set; }
        public string? Fantasia { get; set; }
        public int? IdRubro { get; set; }
        public string? Rubro { get; set; }
        public int? IdSubrubro { get; set; }
        public string? Subrubro { get; set; }
        public int? IdFormaPago { get; set; }
        public string? FormaPago { get; set; }
        public int? PlazoDias { get; set; }
        public string? CondicionPago { get; set; }
        public decimal? PercepcionIibb { get; set; }
        public decimal? PercepcionIva { get; set; }
        public decimal? OtrosImpuestos { get; set; }
        public decimal? RetencionIibb { get; set; }
        public decimal? RetencionGanancias { get; set; }
        public decimal? RetencionIva { get; set; }
        public int IdUsuarioRegistra { get; set; }
        public DateTime FechaRegistra { get; set; }
        public int? IdUsuarioModifica { get; set; }
        public DateTime? FechaModifica { get; set; }

        public string? UsuarioRegistra { get; set; }
        public string? UsuarioModifica { get; set; }
    }
}