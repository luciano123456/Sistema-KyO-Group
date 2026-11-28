namespace SistemaKyoGroup.Models.Ventas;

public static class VentaTipoFuente
{
    public const string FuenteDetalle = "FuenteDetalle";
    public const string FuenteConsolidada = "FuenteConsolidada";
}

public static class VentaAjusteEstado
{
    public const string Revisar = "REVISAR";
    public const string Clasificado = "CLASIFICADO";
}

public class VentaImportacion
{
    public int Id { get; set; }
    public Guid Lote { get; set; }
    public int IdLocal { get; set; }
    public int? IdUnidadNegocio { get; set; }
    public string NombreArchivo { get; set; } = null!;
    public string HashSHA256 { get; set; } = null!;
    public string Formato { get; set; } = null!;
    public string? TipoFuente { get; set; }
    public string? HojaOrigen { get; set; }
    public string Estado { get; set; } = null!;
    public DateTime PeriodoDesde { get; set; }
    public DateTime PeriodoHasta { get; set; }
    public string Moneda { get; set; } = "ARS";
    public DateTime? FechaGeneracion { get; set; }
    public DateTime FechaImportacion { get; set; }
    public int CantidadRegistros { get; set; }
    public decimal? TotalDeclarado { get; set; }
    public decimal TotalCalculado { get; set; }
    public int? IdUsuario { get; set; }

    public virtual Local IdLocalNavigation { get; set; } = null!;
    public virtual UnidadesNegocio? IdUnidadNegocioNavigation { get; set; }
    public virtual User? IdUsuarioNavigation { get; set; }
    public virtual ICollection<VentaOperacion> Operaciones { get; set; } = new List<VentaOperacion>();
    public virtual ICollection<VentaIncidencia> Incidencias { get; set; } = new List<VentaIncidencia>();
}

public class VentaOperacion
{
    public long Id { get; set; }
    public int IdImportacion { get; set; }
    public int IdLocal { get; set; }
    public string IdVenta { get; set; } = null!;
    public int? NumeroFilaOrigen { get; set; }
    public string? TurnoId { get; set; }
    public string? Turno { get; set; }
    public DateTime Fecha { get; set; }
    public DateTime FechaNegocio { get; set; }
    public DateTime? FechaFiscal { get; set; }
    public DateTime? FechaEntrega { get; set; }
    public string? PuntoDeVenta { get; set; }
    public string? TipoDocumento { get; set; }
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
    public string? Mozo { get; set; }
    public string? Canal { get; set; }
    public string? IdCliente { get; set; }
    public string? ClienteNombre { get; set; }
    public string? IdMozo { get; set; }
    public string? MozoNombre { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Descuento { get; set; }
    public decimal Recargo { get; set; }
    public decimal Impuestos { get; set; }
    public decimal Total { get; set; }
    public decimal? TotalOrigen { get; set; }
    public string? FormaPagoOriginal { get; set; }
    public decimal? ImporteCobrado { get; set; }
    public string? TarjetaVip { get; set; }
    public bool Anulada { get; set; }
    public DateTime? FechaAnulacion { get; set; }
    public string? MotivoAnulacion { get; set; }

    public virtual VentaImportacion IdImportacionNavigation { get; set; } = null!;
    public virtual Local IdLocalNavigation { get; set; } = null!;
    public virtual ICollection<VentaPago> Pagos { get; set; } = new List<VentaPago>();
    public virtual ICollection<VentaAjuste> Ajustes { get; set; } = new List<VentaAjuste>();
    public virtual ICollection<VentaIncidencia> Incidencias { get; set; } = new List<VentaIncidencia>();
}

public class VentaMedioPagoDetectado
{
    public int Id { get; set; }
    public string? CodigoOrigen { get; set; }
    public string NombreOrigen { get; set; } = null!;
    public string NombreNormalizado { get; set; } = null!;
    public int? IdMedioPago { get; set; }
    public bool Activo { get; set; }
    public DateTime FechaDeteccion { get; set; }

    public virtual MediosPago? IdMedioPagoNavigation { get; set; }
    public virtual ICollection<VentaPago> Pagos { get; set; } = new List<VentaPago>();
}

public class VentaPago
{
    public long Id { get; set; }
    public long IdOperacion { get; set; }
    public int? IdMedioDetectado { get; set; }
    public string? IdPago { get; set; }
    public decimal Importe { get; set; }
    public string Moneda { get; set; } = "ARS";
    public string? Referencia { get; set; }

    public virtual VentaOperacion IdOperacionNavigation { get; set; } = null!;
    public virtual VentaMedioPagoDetectado? IdMedioDetectadoNavigation { get; set; }
}

public class VentaSnapshotDiario
{
    public long Id { get; set; }
    public int IdImportacion { get; set; }
    public int IdLocal { get; set; }
    public DateTime Fecha { get; set; }
    public int CantidadOperaciones { get; set; }
    public int CantidadAnuladas { get; set; }
    public decimal VentaBruta { get; set; }
    public decimal? NotaCredito { get; set; }
    public decimal Descuentos { get; set; }
    public decimal Impuestos { get; set; }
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
    public DateTime FechaCalculado { get; set; }

    public virtual VentaImportacion IdImportacionNavigation { get; set; } = null!;
    public virtual Local IdLocalNavigation { get; set; } = null!;
}

public class VentaAjuste
{
    public long Id { get; set; }
    public long? IdOperacion { get; set; }
    public int? IdImportacion { get; set; }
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
    public string Tipo { get; set; } = null!;
    public decimal Importe { get; set; }
    public string Motivo { get; set; } = null!;
    public string? DatosOrigen { get; set; }
    public int? IdUsuario { get; set; }
    public DateTime FechaRegistra { get; set; }

    public virtual VentaOperacion? IdOperacionNavigation { get; set; }
    public virtual VentaImportacion? IdImportacionNavigation { get; set; }
    public virtual Local IdLocalNavigation { get; set; } = null!;
    public virtual User? IdUsuarioNavigation { get; set; }
}

public class VentaIncidencia
{
    public long Id { get; set; }
    public int? IdImportacion { get; set; }
    public long? IdOperacion { get; set; }
    public string Tipo { get; set; } = null!;
    public string Severidad { get; set; } = null!;
    public string Estado { get; set; } = null!;
    public string? Codigo { get; set; }
    public string Descripcion { get; set; } = null!;
    public string? Datos { get; set; }
    public DateTime FechaRegistra { get; set; }
    public DateTime? FechaResuelve { get; set; }
    public int? IdUsuarioResuelve { get; set; }

    public virtual VentaImportacion? IdImportacionNavigation { get; set; }
    public virtual VentaOperacion? IdOperacionNavigation { get; set; }
    public virtual User? IdUsuarioResuelveNavigation { get; set; }
}

public class VentaConciliacion
{
    public int Id { get; set; }
    public int? IdImportacionDetalle { get; set; }
    public int? IdImportacionSnapshot { get; set; }
    public int IdLocal { get; set; }
    public DateTime PeriodoDesde { get; set; }
    public DateTime PeriodoHasta { get; set; }
    public string Estado { get; set; } = null!;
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
    public DateTime FechaRegistra { get; set; }
    public DateTime? FechaCierre { get; set; }
    public int? IdUsuario { get; set; }

    public virtual VentaImportacion? IdImportacionDetalleNavigation { get; set; }
    public virtual VentaImportacion? IdImportacionSnapshotNavigation { get; set; }
    public virtual Local IdLocalNavigation { get; set; } = null!;
    public virtual User? IdUsuarioNavigation { get; set; }
}
