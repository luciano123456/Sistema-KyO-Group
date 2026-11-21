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

/// <summary>Un elemento que no se pudo borrar en un borrado masivo, con el motivo para mostrarle al usuario.</summary>
public class VentaEliminacionFallidaDto
{
    public long Id { get; set; }
    public string Etiqueta { get; set; } = "";
    public string Motivo { get; set; } = "";
}

public class VentaEliminacionMasivaDto
{
    public int Eliminados { get; set; }
    public List<VentaEliminacionFallidaDto> Fallidos { get; set; } = new();
}

/// <summary>Cuerpo del borrado masivo: ids de los archivos o ventas seleccionados.</summary>
public class VentaIdsRequestDto
{
    public List<long> Ids { get; set; } = new();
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

    // Datos extra para el panel desplegable de la lista de ventas.
    public DateTime FechaNegocio { get; set; }
    public decimal Recargo { get; set; }
    public decimal Impuestos { get; set; }
    public decimal? TotalOrigen { get; set; }
    public string? IdCliente { get; set; }
    public string? TarjetaVip { get; set; }
    public string? PuntoDeVenta { get; set; }
    public string? Identificador { get; set; }
    public int? NumeroFilaOrigen { get; set; }
    public DateTime? FechaAnulacion { get; set; }
    public string? MotivoAnulacion { get; set; }
    public string? ImportacionArchivo { get; set; }
    public string? ImportacionTipoFuente { get; set; }
    public string? ImportacionHoja { get; set; }
    public DateTime? ImportacionFecha { get; set; }
    public List<VentaIncidenciaDto> Avisos { get; set; } = new();
    public List<VentaAjusteOperacionDto> Ajustes { get; set; } = new();
}

public class VentaAjusteOperacionDto
{
    public decimal? ValorOriginal { get; set; }
    public decimal? ValorCobrado { get; set; }
    public decimal? Diferencia { get; set; }
    public string? Categoria { get; set; }
    public string? Motivo { get; set; }
    public string? Estado { get; set; }
    public int? NumeroFilaOrigen { get; set; }
}

public class VentaPagoDetalleDto
{
    public string Medio { get; set; } = "";
    public decimal Importe { get; set; }
    public string Moneda { get; set; } = "ARS";
    public string? Referencia { get; set; }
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

public class VentaControlDiarioDto
{
    public List<VentaConciliacionDto> Items { get; set; } = new();
    public int Total { get; set; }
    /// <summary>Si alguna vez se cargó un resumen diario (para el local elegido o para cualquiera).</summary>
    public bool HayResumenDiario { get; set; }
    public int DiasCoinciden { get; set; }
    public int DiasConDiferencia { get; set; }
    public int DiasSinResumen { get; set; }
    public int DiasSinTickets { get; set; }
    /// <summary>Días del período que tienen resumen diario cargado (para saber si hay con qué comparar).</summary>
    public int DiasConResumen { get; set; }
    /// <summary>Suma de lo que dan los tickets de todos los días del período.</summary>
    public decimal SumaTickets { get; set; }
}

public class VentaDiferenciasCobroDto : VentaPaginaDto<VentaAjusteDto>
{
    /// <summary>Suma de lo que se cobró de menos (precio original mayor que lo cobrado).</summary>
    public decimal CobradoDeMenos { get; set; }
    /// <summary>Suma de lo que se cobró de más (precio original menor que lo cobrado).</summary>
    public decimal CobradoDeMas { get; set; }
    public int DesdeTickets { get; set; }
    public int DesdeResumenDiario { get; set; }
}
