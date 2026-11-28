namespace SistemaKyoGroup.Models.Pedidos;

public class PedidoResult
{
    public bool Ok { get; set; }
    public string Mensaje { get; set; } = "";
    public int Id { get; set; }

    public static PedidoResult Success(string mensaje, int id = 0) => new() { Ok = true, Mensaje = mensaje, Id = id };
    public static PedidoResult Fail(string mensaje) => new() { Ok = false, Mensaje = mensaje };
}

public class PedidoListItemDto
{
    public int Id { get; set; }
    public DateTime Fecha { get; set; }
    public int IdLocal { get; set; }
    public string Local { get; set; } = "";
    public string Estado { get; set; } = "";
    public int DiasCubiertos { get; set; }
    public int Lineas { get; set; }
    public decimal Total { get; set; }
    public string? Nota { get; set; }
}

public class PedidoDetalleDto
{
    public int Id { get; set; }
    public int IdLocal { get; set; }
    public string Local { get; set; } = "";
    public int IdUnidadNegocio { get; set; }
    public DateTime Fecha { get; set; }
    public int DiasCubiertos { get; set; }
    public string Estado { get; set; } = "";
    public string? Nota { get; set; }
    public decimal Total { get; set; }
    public decimal IvaPorcentaje { get; set; }
    public List<PedidoLineaDto> Lineas { get; set; } = new();
}

public class PedidoLineaDto
{
    public int Id { get; set; }
    /// <summary>Insumo, Receta o SubReceta.</summary>
    public string Tipo { get; set; } = "Insumo";
    public int IdInsumo { get; set; }
    public int? IdReceta { get; set; }
    public int? IdSubReceta { get; set; }
    public string Sku { get; set; } = "";
    public string Insumo { get; set; } = "";
    public int? IdProveedor { get; set; }
    public string Proveedor { get; set; } = "";
    public int? IdListaProveedor { get; set; }
    public string? Marca { get; set; }
    public string? Presentacion { get; set; }
    public string? UnidadMedida { get; set; }
    public decimal PrecioUnitario { get; set; }
    /// <summary>Cantidad confirmada por Compras (la que se emite en OC).</summary>
    public decimal Cantidad { get; set; }
    /// <summary>Cantidad pedida por el local.</summary>
    public decimal? CantidadPedidoLocal { get; set; }
    public string? DiaEntrega { get; set; }
    public string EstadoLinea { get; set; } = "Pendiente";
    public decimal? Stock { get; set; }
    public decimal? ConsumoTeorico { get; set; }
    /// <summary>Cantidad a pedir calculada desde ranking (se setea al sugerir; no requiere columna propia).</summary>
    public decimal? CantidadSugerida { get; set; }
    public string? Observaciones { get; set; }
    /// <summary>Motivo de ajuste de Compras vs pedido del local.</summary>
    public string? MotivoAjuste { get; set; }
    public int Orden { get; set; }
}

public class PedidoGuardarDto
{
    public int Id { get; set; }
    public int IdLocal { get; set; }
    public DateTime Fecha { get; set; }
    public int DiasCubiertos { get; set; } = 7;
    public string? Estado { get; set; }
    public string? Nota { get; set; }
    public decimal IvaPorcentaje { get; set; } = 21m;
    /// <summary>Si true, el local está cargando: prioriza CantidadPedidoLocal y no pisa ajustes de Compras.</summary>
    public bool ModoCargaLocal { get; set; }
    public List<PedidoLineaDto> Lineas { get; set; } = new();
}

public class PedidoComparativaLineaDto
{
    public int IdPedido { get; set; }
    public int IdLinea { get; set; }
    public int IdLocal { get; set; }
    public string Local { get; set; } = "";
    public string EstadoPedido { get; set; } = "";
    public DateTime Fecha { get; set; }
    public string Tipo { get; set; } = "Insumo";
    public int IdInsumo { get; set; }
    public int? IdReceta { get; set; }
    public int? IdSubReceta { get; set; }
    public string Sku { get; set; } = "";
    public string Insumo { get; set; } = "";
    public string Proveedor { get; set; } = "";
    public string? Presentacion { get; set; }
    public string? UnidadMedida { get; set; }
    public decimal? Stock { get; set; }
    public decimal? ConsumoTeorico { get; set; }
    public decimal? CantidadPedidoLocal { get; set; }
    public decimal Cantidad { get; set; }
    public decimal? CantidadSugerida { get; set; }
    public string? MotivoAjuste { get; set; }
    public bool Ajustado => CantidadPedidoLocal.HasValue
        && Math.Abs(Cantidad - CantidadPedidoLocal.Value) > 0.0001m;
}

public class PedidoAjusteLineaDto
{
    public int IdPedido { get; set; }
    public int IdLinea { get; set; }
    public decimal Cantidad { get; set; }
    public string? MotivoAjuste { get; set; }
}

public class PedidoAjustesDto
{
    public List<PedidoAjusteLineaDto> Lineas { get; set; } = new();
    /// <summary>Si true, marca los pedidos tocados como RevisionCompras.</summary>
    public bool MarcarRevisionCompras { get; set; } = true;
}

public class PedidoSugeridoDto
{
    public int DiasConVenta { get; set; }
    public int RecetasVendidas { get; set; }
    public int RecetasSinFormula { get; set; }
    public decimal VentaTotal { get; set; }
    public List<string> Avisos { get; set; } = new();
    public List<PedidoLineaDto> Lineas { get; set; } = new();
}

public class PedidoItemBusquedaDto
{
    public string Tipo { get; set; } = "Insumo";
    public int Id { get; set; }
    public string Sku { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string? Categoria { get; set; }
    public string? Unidad { get; set; }
    public int? IdProveedor { get; set; }
    public string Proveedor { get; set; } = "";
    public int? IdListaProveedor { get; set; }
    public string? Marca { get; set; }
    public string? Presentacion { get; set; }
    public string? DiaEntrega { get; set; }
    public decimal PrecioUnitario { get; set; }
}

public class InsumoCompraDto
{
    public int IdInsumo { get; set; }
    public string Sku { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string? Categoria { get; set; }
    public string? Unidad { get; set; }
    public int? IdProveedor { get; set; }
    public string Proveedor { get; set; } = "";
    public int? IdListaProveedor { get; set; }
    public string? Marca { get; set; }
    public string? Presentacion { get; set; }
    public string? DiaEntrega { get; set; }
    public decimal PrecioUnitario { get; set; }
}
