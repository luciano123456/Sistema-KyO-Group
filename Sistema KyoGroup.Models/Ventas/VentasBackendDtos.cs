namespace SistemaKyoGroup.Models.Ventas;

public class VentaImportacionRequestDto
{
    public int? IdLocal { get; set; }
    public bool ReemplazarSiExiste { get; set; }
    public Dictionary<string, int> MapaLocales { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public VentasExcelPreviewDto Preview { get; set; } = new();
}

public class VentaImportacionResultadoDto
{
    public bool Ok { get; set; }
    public string Mensaje { get; set; } = "";
    public List<int> IdsImportaciones { get; set; } = new();
}

public class VentaPaginaDto<T>
{
    public int Total { get; set; }
    public IReadOnlyList<T> Items { get; set; } = Array.Empty<T>();
}

public class VentaOperacionListItemDto
{
    public long Id { get; set; }
    public int IdImportacion { get; set; }
    public int IdLocal { get; set; }
    public string LocalNombre { get; set; } = "";
    public string IdVenta { get; set; } = "";
    public DateTime Fecha { get; set; }
    public string? Turno { get; set; }
    public string? Canal { get; set; }
    public string? Mesa { get; set; }
    public string? TipoComprobante { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Descuento { get; set; }
    public decimal Total { get; set; }
    public decimal ImporteCobrado { get; set; }
    public int Cubiertos { get; set; }
    public bool Anulada { get; set; }
    public bool EsNotaCredito { get; set; }
}

public class VentaOperacionDetalleDto : VentaOperacionListItemDto
{
    public string? Cliente { get; set; }
    public string? Mozo { get; set; }
    public string? RazonSocial { get; set; }
    public string? NumeroDocumento { get; set; }
    public string? NroComp { get; set; }
    public string? Concepto { get; set; }
    public string? FormaPagoOriginal { get; set; }
    public List<VentaPagoDetalleDto> Pagos { get; set; } = new();
}

public class VentaPagoDetalleDto
{
    public string Medio { get; set; } = "";
    public decimal Importe { get; set; }
    public string Moneda { get; set; } = "ARS";
}

public class VentaDimensionDto
{
    public string Nombre { get; set; } = "";
    public decimal Importe { get; set; }
    public int Cantidad { get; set; }
}

public class VentaCompletitudDto
{
    public int DiasEsperados { get; set; }
    public int DiasConDetalle { get; set; }
    public int DiasConConsolidado { get; set; }
    public int DiasCompletos { get; set; }
    public decimal Porcentaje { get; set; }
}

public class VentaDashboardCompletoDto : VentaTransaccionalDashboardDto
{
    public decimal VentaNotasCredito { get; set; }
    public decimal VentaAnulada { get; set; }
    public List<VentaDimensionDto> Canales { get; set; } = new();
    public List<VentaDimensionDto> Turnos { get; set; } = new();
    public List<VentaDimensionDto> Locales { get; set; } = new();
    public VentaCompletitudDto Completitud { get; set; } = new();
}

public class VentaIncidenciaResolverDto
{
    public string Estado { get; set; } = "Resuelta";
}
