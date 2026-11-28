namespace SistemaKyoGroup.Application.Models.ViewModels;

public class VMInsumoImportacion
{
    public bool Ok { get; set; }
    public string? Error { get; set; }
    public string Hoja { get; set; } = "";
    public bool PuedeConfirmar { get; set; }
    public int Total { get; set; }
    public int Altas { get; set; }
    public int Actualizaciones { get; set; }
    public int SinCambios { get; set; }
    public int Repetidos { get; set; }
    public int Errores { get; set; }
    public int Omitidas { get; set; }
    public string Mensaje { get; set; } = "";
    public string Confirmacion { get; set; } = "";
    public List<string> RubrosFaltantes { get; set; } = new();
    public List<string> UnidadesFaltantes { get; set; } = new();
    public List<string> TiposFaltantes { get; set; } = new();
    public List<string> Columnas { get; set; } = new();
    public List<VMInsumoImportFila> Filas { get; set; } = new();
}

public class VMInsumoImportFila
{
    public int Fila { get; set; }
    public string Estado { get; set; } = "";
    public string? Descripcion { get; set; }
    public string? Sku { get; set; }
    public string? Presentacion { get; set; }
    public string? Unidad { get; set; }
    public bool UnidadInexistente { get; set; }
    public string? Tipo { get; set; }
    public bool TipoInexistente { get; set; }
    public string? Rubro { get; set; }
    public bool RubroInexistente { get; set; }
    public string? Activo { get; set; }
    public string? CodRubro { get; set; }
    public string? CodProducto { get; set; }
    public string? Orden { get; set; }
    public string? StockDely { get; set; }
    public string? StockSalon { get; set; }
    public string? IvaPorc { get; set; }
    public string? NombreSistema { get; set; }
    public int? IdInsumo { get; set; }
    public string? Coincidencia { get; set; }
    public List<string> Faltantes { get; set; } = new();
    public List<string> Errores { get; set; } = new();
    public List<string> Observaciones { get; set; } = new();
    public bool Bloquea { get; set; }
    public bool Editada { get; set; }
}
