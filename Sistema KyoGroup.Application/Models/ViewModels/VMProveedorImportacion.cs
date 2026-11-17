using System.Collections.Generic;

namespace SistemaKyoGroup.Application.Models.ViewModels
{
    public class VMProveedorImportacion
    {
        public bool Ok { get; set; }
        public string? Error { get; set; }
        public string Modo { get; set; } = "";
        public string Hoja { get; set; } = "";
        public bool IncluyeImpuestos { get; set; }
        public bool PuedeConfirmar { get; set; }
        public int Total { get; set; }
        public int Altas { get; set; }
        public int Actualizaciones { get; set; }
        public int SinCambios { get; set; }
        public int NoEncontrados { get; set; }
        public int Repetidos { get; set; }
        public int Errores { get; set; }
        public int Omitidas { get; set; }
        public string Mensaje { get; set; } = "";
        public string Confirmacion { get; set; } = "";
        public List<string> RubrosFaltantes { get; set; } = new();
        public List<string> SubrubrosFaltantes { get; set; } = new();
        public List<string> FormasPagoFaltantes { get; set; } = new();
        public List<string> Columnas { get; set; } = new();
        public List<VMProveedorImportFila> Filas { get; set; } = new();
    }

    public class VMProveedorImportFila
    {
        public int Fila { get; set; }
        public string Estado { get; set; } = "";
        public string? Nombre { get; set; }
        public string? Fantasia { get; set; }
        public string? NombreArchivo { get; set; }
        public string? NombreSistema { get; set; }
        public int? IdProveedor { get; set; }
        public string? Coincidencia { get; set; }
        public string? Rubro { get; set; }
        public bool RubroInexistente { get; set; }
        public string? Subrubro { get; set; }
        public bool SubrubroInexistente { get; set; }
        public string? Cuit { get; set; }
        public string? FormaPago { get; set; }
        public bool FormaPagoInexistente { get; set; }
        public string? PlazoDias { get; set; }
        public string? CondicionPago { get; set; }
        public string? Ubicacion { get; set; }
        public string? Telefono { get; set; }
        public string? Apodo { get; set; }
        public string? Cbu { get; set; }
        public string? PercepcionIibb { get; set; }
        public string? PercepcionIva { get; set; }
        public string? OtrosImpuestos { get; set; }
        public string? RetencionIibb { get; set; }
        public string? RetencionGanancias { get; set; }
        public string? RetencionIva { get; set; }
        public List<string> Faltantes { get; set; } = new();
        public List<string> Errores { get; set; } = new();
        public List<string> Observaciones { get; set; } = new();
        public bool Bloquea { get; set; }
        public bool Editada { get; set; }
    }
}
