namespace SistemaKyoGroup.Models.Ventas;

public class VentaTransaccionalPreviewDto
{
    public string NombreArchivo { get; set; } = "";
    public string HashSHA256 { get; set; } = "";
    public string Formato { get; set; } = "";
    public string? TipoFuente { get; set; }
    public string? HojaOrigen { get; set; }
    public DateTime? PeriodoDesde { get; set; }
    public DateTime? PeriodoHasta { get; set; }
    public DateTime? FechaGeneracion { get; set; }
    public string Moneda { get; set; } = "ARS";
    public int CantidadOperaciones { get; set; }
    public int CantidadPagos { get; set; }
    public decimal? TotalDeclarado { get; set; }
    public decimal TotalCalculado { get; set; }
    public bool YaImportado { get; set; }
    public int? IdImportacionExistente { get; set; }
    public List<VentaOperacionPreviewDto> Operaciones { get; set; } = new();
    public List<VentaIncidenciaDto> Incidencias { get; set; } = new();
}

public class VentaOperacionPreviewDto
{
    public string IdVenta { get; set; } = "";
    public int? NumeroFilaOrigen { get; set; }
    public string? TurnoId { get; set; }
    public string? Turno { get; set; }
    public DateTime Fecha { get; set; }
    public DateTime? FechaFiscal { get; set; }
    public DateTime? FechaEntrega { get; set; }
    public string? PuntoDeVenta { get; set; }
    public string? NumeroDocumento { get; set; }
    public string? RazonSocial { get; set; }
    public string? TipoComprobante { get; set; }
    public string? NroComp { get; set; }
    public string? CAE { get; set; }
    public string? Anular { get; set; }
    public string? Identificador { get; set; }
    public string? Mesa { get; set; }
    public string? Concepto { get; set; }
    public int? Cubiertos { get; set; }
    public string? Canal { get; set; }
    public string? Cliente { get; set; }
    public string? Mozo { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Descuento { get; set; }
    public decimal Impuestos { get; set; }
    public decimal Total { get; set; }
    public decimal? TotalOrigen { get; set; }
    public string? FormaPagoOriginal { get; set; }
    public decimal? ImporteCobrado { get; set; }
    public string? TarjetaVip { get; set; }
    public bool Anulada { get; set; }
    public bool EsNotaCredito { get; set; }
    public Dictionary<string, string?> CamposOrigen { get; set; } = new();
    public List<VentaPagoPreviewDto> Pagos { get; set; } = new();
}

public class VentaConsolidadaPreviewDto
{
    public string NombreArchivo { get; set; } = "";
    public string HashSHA256 { get; set; } = "";
    public string Formato { get; set; } = "";
    public string TipoFuente { get; set; } = VentaTipoFuente.FuenteConsolidada;
    public DateTime? PeriodoDesde { get; set; }
    public DateTime? PeriodoHasta { get; set; }
    public decimal TotalCalculado { get; set; }
    public int CantidadSnapshots { get; set; }
    public int CantidadAjustes { get; set; }
    public List<VentaSnapshotDiarioDto> Snapshots { get; set; } = new();
    public List<VentaAjusteDto> Ajustes { get; set; } = new();
    public List<VentaIncidenciaDto> Incidencias { get; set; } = new();
}

public class VentasExcelPreviewDto
{
    public string HashSHA256 { get; set; } = "";
    public string Formato { get; set; } = "";
    public VentaTransaccionalPreviewDto? Transaccional { get; set; }
    public VentaConsolidadaPreviewDto? Consolidado { get; set; }
}

public class VentaPagoPreviewDto
{
    public string? IdPago { get; set; }
    public string MedioPagoOrigen { get; set; } = "";
    public int? IdMedioPagoSugerido { get; set; }
    public decimal Importe { get; set; }
    public string Moneda { get; set; } = "ARS";
}

public class VentaTransaccionalListItemDto
{
    public int Id { get; set; }
    public Guid Lote { get; set; }
    public int IdLocal { get; set; }
    public string LocalNombre { get; set; } = "";
    public string NombreArchivo { get; set; } = "";
    public string Formato { get; set; } = "";
    public string? TipoFuente { get; set; }
    public string? HojaOrigen { get; set; }
    public string Estado { get; set; } = "";
    public DateTime PeriodoDesde { get; set; }
    public DateTime PeriodoHasta { get; set; }
    public int CantidadRegistros { get; set; }
    public decimal? TotalDeclarado { get; set; }
    public decimal TotalCalculado { get; set; }
    public DateTime FechaImportacion { get; set; }
    public int IncidenciasAbiertas { get; set; }
}

public class VentaTransaccionalDashboardDto
{
    public DateTime Desde { get; set; }
    public DateTime Hasta { get; set; }
    public decimal VentaBruta { get; set; }
    public decimal NotaCredito { get; set; }
    public decimal VentaNeta { get; set; }
    public decimal VentaFueraSalon { get; set; }
    public decimal VentaSalon { get; set; }
    public decimal TotalCobrado { get; set; }
    public decimal Descuentos { get; set; }
    public decimal Impuestos { get; set; }
    public decimal Ajustes { get; set; }
    public decimal DiferenciaConciliacion { get; set; }
    public int Operaciones { get; set; }
    public int OperacionesAnuladas { get; set; }
    public int Pedidos { get; set; }
    public int Cubiertos { get; set; }
    public decimal SushiGift { get; set; }
    public decimal ValorizacionSushiGift { get; set; }
    public decimal CierreZNeto { get; set; }
    public decimal PorcentajeZ { get; set; }
    public decimal TicketPromedio { get; set; }
    public List<VentaSnapshotDiarioDto> SerieDiaria { get; set; } = new();
    public List<VentaMedioPagoResumenDto> MediosPago { get; set; } = new();
}

public class VentaSnapshotDiarioDto
{
    public long? Id { get; set; }
    public int? IdImportacion { get; set; }
    public DateTime Fecha { get; set; }
    public int IdLocal { get; set; }
    public string? LocalNombre { get; set; }
    public int CantidadOperaciones { get; set; }
    public int CantidadAnuladas { get; set; }
    public decimal VentaBruta { get; set; }
    public decimal? NotaCredito { get; set; }
    public decimal VentaNeta { get; set; }
    public decimal? VentaFueraSalonDia { get; set; }
    public decimal? VentaFueraSalonNoche { get; set; }
    public decimal? VentaFueraSalonTotal { get; set; }
    public decimal? VentaSalonDia { get; set; }
    public decimal? VentaSalonNoche { get; set; }
    public decimal? VentaSalonTotal { get; set; }
    public int? PedidosRetiro { get; set; }
    public int? PedidosDomicilio { get; set; }
    public int? PedidosYa { get; set; }
    public int? PedidosTotal { get; set; }
    public int? Cubiertos { get; set; }
    public decimal? SushiGift { get; set; }
    public decimal? ValorizacionSushiGift { get; set; }
    public decimal? CierreZBruto { get; set; }
    public decimal? CierreZNotas { get; set; }
    public decimal? CierreZNeto { get; set; }
    public decimal? PorcentajeZ { get; set; }
    public int? Anio { get; set; }
    public int? Mes { get; set; }
    public string? DiaSemana { get; set; }
    public string? EstadoCompletitud { get; set; }
    public string? HojaOrigen { get; set; }
    public int? NumeroFilaOrigen { get; set; }
    public decimal TotalCobrado { get; set; }
    public string? LocalOrigen { get; set; }
    public Dictionary<string, decimal?> MetricasOrigen { get; set; } = new();
}

public class VentaAjusteDto
{
    public long? Id { get; set; }
    public int? IdImportacion { get; set; }
    public long? IdOperacion { get; set; }
    public int IdLocal { get; set; }
    public DateTime Fecha { get; set; }
    public string? IdVentaOrigen { get; set; }
    public int? NumeroFilaOrigen { get; set; }
    public decimal? ValorOriginal { get; set; }
    public decimal? ValorCobrado { get; set; }
    public decimal? Diferencia { get; set; }
    public string? Categoria { get; set; }
    public decimal? Porcentaje { get; set; }
    public string? Regla { get; set; }
    public string? Estado { get; set; }
    public string? LocalOrigen { get; set; }
    public string? TurnoTipo { get; set; }
    public string? Mesa { get; set; }
    public string? RazonSocial { get; set; }
    public string? Concepto { get; set; }
    public string? Canal { get; set; }
    public int? Cubiertos { get; set; }
    public bool? EsSushiGift { get; set; }
    public string? MotivoAjuste { get; set; }
    public int? PrioridadAjuste { get; set; }
    public string? ObservacionAjuste { get; set; }
    public string? ArchivoOrigen { get; set; }
    public Dictionary<string, string?> CamposOrigen { get; set; } = new();

    // Datos para la pestaña «Diferencias de cobro».
    public string? LocalNombre { get; set; }
    /// <summary>FuenteConsolidada (hoja CONTROL $1) o FuenteDetalle (calculado desde el Excel por ticket).</summary>
    public string? Fuente { get; set; }
    public string? Motivo { get; set; }
    public decimal? TotalVenta { get; set; }
    public decimal? Descuento { get; set; }
    /// <summary>Motivo redactado para mostrar («Invitación de la dirección», «Redondeo»…).</summary>
    public string? MotivoTexto { get; set; }
    /// <summary>Regla de la hoja CONTROL $1 que lo clasificó, redactada para mostrar (vacía si no aplica).</summary>
    public string? ReglaTexto { get; set; }
}

public class VentaMedioPagoResumenDto
{
    public int? IdMedioPago { get; set; }
    public string Nombre { get; set; } = "";
    public decimal Importe { get; set; }
    public int Cantidad { get; set; }
    public bool Vinculado { get; set; }
}

public class VentaIncidenciaDto
{
    public long? Id { get; set; }
    public int? IdImportacion { get; set; }
    public long? IdOperacion { get; set; }
    public string Tipo { get; set; } = "";
    public string Severidad { get; set; } = "";
    public string Estado { get; set; } = "";
    public string? Codigo { get; set; }
    public string Descripcion { get; set; } = "";
    public DateTime? FechaRegistra { get; set; }
}

public class VentaConciliacionDto
{
    public int Id { get; set; }
    public int? IdImportacionDetalle { get; set; }
    public int? IdImportacionSnapshot { get; set; }
    public int IdLocal { get; set; }
    public string LocalNombre { get; set; } = "";
    public DateTime PeriodoDesde { get; set; }
    public DateTime PeriodoHasta { get; set; }
    public string Estado { get; set; } = "";
    public decimal TotalOperaciones { get; set; }
    public decimal TotalPagos { get; set; }
    public decimal TotalAjustes { get; set; }
    public decimal Diferencia { get; set; }
    public decimal? TotalDetalle { get; set; }
    public decimal? TotalSnapshot { get; set; }
    public decimal? TotalCierreZ { get; set; }
    public decimal? DiferenciaDetalleSnapshot { get; set; }
    public decimal? DiferenciaSnapshotZ { get; set; }
    public decimal? DiferenciaDetalleZ { get; set; }
    public string? Observaciones { get; set; }
    public int CantidadVentas { get; set; }
}
