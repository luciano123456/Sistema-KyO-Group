namespace SistemaKyoGroup.Models;

public static class PedidoEstado
{
    public const string Borrador = "Borrador";
    /// <summary>El local está cargando / ya cargó su pedido.</summary>
    public const string SolicitudLocal = "SolicitudLocal";
    /// <summary>Compras está revisando y ajustando cantidades.</summary>
    public const string RevisionCompras = "RevisionCompras";
    public const string Confirmado = "Confirmado";
    public const string Emitido = "Emitido";
    public const string Anulado = "Anulado";
}

public class Pedido
{
    public int Id { get; set; }
    public int IdLocal { get; set; }
    public int IdUnidadNegocio { get; set; }
    public DateTime Fecha { get; set; }
    public int DiasCubiertos { get; set; } = 7;
    public string Estado { get; set; } = PedidoEstado.Borrador;
    public string? Nota { get; set; }
    public decimal Total { get; set; }
    public decimal IvaPorcentaje { get; set; } = 21m;
    public int IdUsuarioRegistra { get; set; }
    public DateTime FechaRegistra { get; set; }
    public int? IdUsuarioModifica { get; set; }
    public DateTime? FechaModifica { get; set; }

    public Local? IdLocalNavigation { get; set; }
    public ICollection<PedidoLinea> Lineas { get; set; } = new List<PedidoLinea>();
}

/// <summary>Catálogo de estados del pedido. Emitido y Anulado los asigna el sistema.</summary>
public class PedidoEstadoCatalogo
{
    public int Id { get; set; }
    public string Nombre { get; set; } = null!;
}

public class PedidoLinea
{
    public int Id { get; set; }
    public int IdPedido { get; set; }
    /// <summary>Insumo, Receta o SubReceta.</summary>
    public string TipoItem { get; set; } = "Insumo";
    public int? IdInsumo { get; set; }
    public int? IdReceta { get; set; }
    public int? IdSubReceta { get; set; }
    public int? IdProveedor { get; set; }
    public int? IdListaProveedor { get; set; }
    public string? Marca { get; set; }
    public string? Presentacion { get; set; }
    public string? UnidadMedida { get; set; }
    public decimal PrecioUnitario { get; set; }
    /// <summary>Cantidad que Compras confirma / emite en la OC.</summary>
    public decimal Cantidad { get; set; }
    /// <summary>Cantidad pedida por el local (antes del ajuste de Compras).</summary>
    public decimal? CantidadPedidoLocal { get; set; }
    public string? DiaEntrega { get; set; }
    public string EstadoLinea { get; set; } = "Pendiente";
    public decimal? Stock { get; set; }
    public decimal? ConsumoTeorico { get; set; }
    public string? Observaciones { get; set; }
    /// <summary>Motivo cuando Compras modifica la cantidad vs el pedido del local.</summary>
    public string? MotivoAjuste { get; set; }
    public int Orden { get; set; }

    public Pedido? Pedido { get; set; }
    public Insumo? Insumo { get; set; }
    public Receta? Receta { get; set; }
    public SubReceta? SubReceta { get; set; }
    public Proveedor? Proveedor { get; set; }
}

/// <summary>Presentación, marca y día de entrega del insumo (planilla de pedidos).</summary>
public class InsumoFicha
{
    public int IdInsumo { get; set; }
    public string? Presentacion { get; set; }
    public string? Marca { get; set; }
    public string? DiaEntrega { get; set; }
    public string? UnidadCompra { get; set; }
}

/// <summary>Precio de carta / MaxiRest. No pisa el costo de la receta.</summary>
public class RecetaPrecioVenta
{
    public int Id { get; set; }
    public int IdReceta { get; set; }
    public decimal Precio { get; set; }
    public DateTime FechaActualizacion { get; set; }
}
