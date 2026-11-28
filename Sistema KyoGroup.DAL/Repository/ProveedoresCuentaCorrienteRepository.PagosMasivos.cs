using Microsoft.EntityFrameworkCore;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Common;

namespace SistemaKyoGroup.DAL.Repository
{
    public partial class ProveedoresCuentaCorrienteRepository
    {
        private const decimal Centavo = 0.009m;

        /// <summary>
        /// Deuda por compra. Los pagos nuevos se imputan a la compra elegida.
        /// Los pagos viejos, que no tenían imputación, se aplican FIFO a las
        /// compras más antiguas para no mostrar como impaga una deuda ya cubierta.
        /// </summary>
        public async Task<List<DeudaProveedorVista>> ListarDeudaCompras()
        {
            var saldos = await CalcularSaldosCompras();
            var pendientes = saldos.Values.Where(x => x.Pendiente > Centavo).ToList();
            if (pendientes.Count == 0) return new List<DeudaProveedorVista>();

            var idsCompra = pendientes.Select(x => x.IdCompra).ToList();
            var idsProveedor = pendientes.Select(x => x.IdProveedor).Distinct().ToList();

            var compras = await _db.Compras.AsNoTracking()
                .Where(c => idsCompra.Contains(c.Id))
                .Select(c => new
                {
                    c.Id,
                    c.Fecha,
                    Local = c.IdLocalNavigation.Nombre,
                    c.TipoFactura,
                    c.NroFactura
                })
                .ToListAsync();
            var compraPorId = compras.ToDictionary(
                c => c.Id,
                c => (Fecha: c.Fecha, Local: (string?)c.Local, TipoFactura: c.TipoFactura, NroFactura: c.NroFactura));

            var items = await _db.ComprasInsumos.AsNoTracking()
                .Where(d => idsCompra.Contains(d.IdCompra))
                .Select(d => new
                {
                    d.IdCompra,
                    Nombre = d.IdInsumoNavigation.Descripcion,
                    Unidad = d.IdInsumoNavigation.IdUnidadMedidaNavigation.Nombre,
                    d.Cantidad,
                    Precio = d.PrecioFinal,
                    Subtotal = d.SubtotalFinal
                })
                .ToListAsync();
            var itemsPorCompra = items
                .GroupBy(x => x.IdCompra)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(d => new DeudaCompraItemVista
                    {
                        Nombre = d.Nombre,
                        Unidad = d.Unidad,
                        Cantidad = d.Cantidad,
                        Precio = d.Precio,
                        Subtotal = d.Subtotal
                    }).ToList());

            var proveedores = await _db.Proveedores.AsNoTracking()
                .Where(p => idsProveedor.Contains(p.Id))
                .Select(p => new { p.Id, p.Nombre, p.Cuit })
                .ToListAsync();

            var saldosCc = await _db.ProveedoresCuentaCorrientes.AsNoTracking()
                .Where(x => idsProveedor.Contains(x.IdProveedor))
                .GroupBy(x => x.IdProveedor)
                .Select(g => new { Id = g.Key, Saldo = g.Sum(m => m.Debe - m.Haber) })
                .ToListAsync();
            var saldoPorProveedor = saldosCc.ToDictionary(x => x.Id, x => Redondear(x.Saldo));

            var lista = new List<DeudaProveedorVista>();
            foreach (var prov in proveedores.OrderBy(p => p.Nombre))
            {
                var comprasProv = pendientes
                    .Where(x => x.IdProveedor == prov.Id)
                    .OrderBy(x => x.Fecha)
                    .ThenBy(x => x.IdCompra)
                    .Select(x =>
                    {
                        compraPorId.TryGetValue(x.IdCompra, out var cab);
                        itemsPorCompra.TryGetValue(x.IdCompra, out var lineas);
                        return new DeudaCompraVista
                        {
                            IdCompra = x.IdCompra,
                            Fecha = cab.Fecha == default ? x.Fecha : cab.Fecha,
                            Local = cab.Local,
                            TipoFactura = cab.TipoFactura,
                            NroFactura = cab.NroFactura,
                            Importe = x.Importe,
                            Pagado = x.Pagado,
                            Pendiente = x.Pendiente,
                            Items = lineas ?? new List<DeudaCompraItemVista>()
                        };
                    })
                    .ToList();

                var deuda = Redondear(comprasProv.Sum(c => c.Pendiente));
                saldoPorProveedor.TryGetValue(prov.Id, out var saldo);
                lista.Add(new DeudaProveedorVista
                {
                    Id = prov.Id,
                    Nombre = prov.Nombre,
                    Cuit = prov.Cuit,
                    Saldo = saldo,
                    DeudaCompras = deuda,
                    Otros = Redondear(saldo - deuda),
                    Compras = comprasProv
                });
            }

            return lista;
        }

        public async Task<Dictionary<int, CompraSaldoPago>> SaldosPorCompra()
        {
            var saldos = await CalcularSaldosCompras();
            return saldos.ToDictionary(
                kv => kv.Key,
                kv => new CompraSaldoPago
                {
                    Importe = kv.Value.Importe,
                    Pagado = kv.Value.Pagado,
                    Pendiente = kv.Value.Pendiente,
                    Estado = EstadoPago(kv.Value.Importe, kv.Value.Pagado, kv.Value.Pendiente)
                });
        }

        public async Task<(bool ok, string mensaje)> RegistrarPagoMasivo(
            DateTime fecha, int idCuenta, string? concepto, string? nota, int idUsuario,
            IReadOnlyList<PagoMasivoItem> items)
        {
            var cuenta = await _db.Cuentas.AsNoTracking().FirstOrDefaultAsync(c => c.Id == idCuenta);
            if (cuenta == null)
                return (false, "La cuenta de origen no existe.");
            if (!cuenta.Activa)
                return (false, "La cuenta de origen está inactiva.");

            var pedidos = items
                .GroupBy(x => x.IdCompra)
                .Select(g => new PagoMasivoItem
                {
                    IdCompra = g.Key,
                    Importe = Redondear(g.Sum(x => x.Importe))
                })
                .Where(x => x.Importe > Centavo)
                .ToList();

            if (pedidos.Count == 0)
                return (false, "Elegí al menos una compra para pagar.");

            var saldos = await CalcularSaldosCompras();
            foreach (var item in pedidos)
            {
                if (!saldos.TryGetValue(item.IdCompra, out var saldo) || saldo.Pendiente <= Centavo)
                    return (false, $"La compra #{item.IdCompra} no tiene deuda pendiente.");
                if (item.Importe > saldo.Pendiente + Centavo)
                    return (false, $"La compra #{item.IdCompra} tiene {saldo.Pendiente:C2} pendientes y se quiso pagar {item.Importe:C2}.");
            }

            var ids = pedidos.Select(x => x.IdCompra).ToList();
            var compras = await _db.Compras.AsNoTracking()
                .Where(c => ids.Contains(c.Id))
                .Select(c => new { c.Id, c.IdProveedor, Proveedor = c.IdProveedorNavigation.Nombre })
                .ToListAsync();
            if (compras.Count != ids.Count)
                return (false, "Hay una compra seleccionada que ya no existe.");

            var compraPorId = compras.ToDictionary(c => c.Id);
            var grupos = pedidos.GroupBy(x => compraPorId[x.IdCompra].IdProveedor).ToList();

            await using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                var fechaPago = (fecha == default ? DateTime.Today : fecha).Date;
                var notaLimpia = Cortar(nota, 200);
                var total = 0m;

                foreach (var grupo in grupos)
                {
                    var lineas = grupo.ToList();
                    var importe = Redondear(lineas.Sum(x => x.Importe));
                    var proveedor = compraPorId[lineas[0].IdCompra].Proveedor;
                    var conceptoPago = string.IsNullOrWhiteSpace(concepto)
                        ? ConceptoCompras(lineas.Select(x => x.IdCompra))
                        : Cortar(concepto, 200);

                    var pago = new ProveedoresPago
                    {
                        IdProveedor = grupo.Key,
                        Fecha = fechaPago,
                        IdCuenta = idCuenta,
                        Concepto = conceptoPago,
                        Importe = importe,
                        NotaInterna = notaLimpia,
                        Anulado = false,
                        IdUsuarioRegistra = idUsuario,
                        FechaRegistra = DateTime.Now
                    };
                    _db.ProveedoresPagos.Add(pago);
                    await _db.SaveChangesAsync();

                    var mov = new ProveedoresCuentaCorriente
                    {
                        IdProveedor = grupo.Key,
                        Fecha = fechaPago,
                        TipoMov = TipoPago,
                        IdMov = pago.Id,
                        Concepto = conceptoPago,
                        Debe = 0,
                        Haber = importe
                    };
                    _db.ProveedoresCuentaCorrientes.Add(mov);
                    await _db.SaveChangesAsync();

                    var asiento = await _cajas.Registrar(new CajaAsiento
                    {
                        IdCuenta = idCuenta,
                        Fecha = fechaPago,
                        TipoMov = CajaTipoMov.PagoProveedor,
                        IdMov = pago.Id,
                        Concepto = Cortar($"Pago a {proveedor} — {conceptoPago}", 300),
                        Egreso = importe,
                        NotaInterna = notaLimpia,
                        IdUsuario = idUsuario
                    });

                    pago.IdCaja = asiento.Id;
                    pago.IdCuentaCorriente = mov.Id;

                    foreach (var linea in lineas)
                    {
                        _db.ProveedoresPagosCompras.Add(new ProveedoresPagoCompra
                        {
                            IdPago = pago.Id,
                            IdCompra = linea.IdCompra,
                            Importe = linea.Importe
                        });
                    }

                    await _db.SaveChangesAsync();
                    total += importe;
                }

                await tx.CommitAsync();
                var nPagos = grupos.Count;
                var nCompras = pedidos.Count;
                return (true,
                    $"Se registraron {nPagos} pago{(nPagos == 1 ? "" : "s")} por {total:C2}, aplicados a {nCompras} compra{(nCompras == 1 ? "" : "s")}. Quedaron en la cuenta corriente, en la caja y en cada compra.");
            }
            catch (Exception ex)
            {
                try { await tx.RollbackAsync(); } catch { /* la transacción ya quedó abortada */ }
                var detalle = ex.InnerException?.Message ?? ex.Message ?? "";
                if (detalle.Contains("ProveedoresPagosCompras", StringComparison.OrdinalIgnoreCase))
                    return (false, "Falta la tabla de imputación de pagos. Ejecutá el script 025_ProveedoresPagosCompras.sql.");
                return (false, "No se pudo registrar el pago masivo.");
            }
        }

        private async Task<Dictionary<int, SaldoCompraCalc>> CalcularSaldosCompras()
        {
            var deudas = await _db.ProveedoresCuentaCorrientes.AsNoTracking()
                .Where(x => x.TipoMov == TipoCompra && x.Debe > 0)
                .GroupBy(x => new { x.IdProveedor, x.IdMov })
                .Select(g => new
                {
                    g.Key.IdProveedor,
                    IdCompra = g.Key.IdMov,
                    Importe = g.Sum(x => x.Debe),
                    Fecha = g.Min(x => x.Fecha),
                    Orden = g.Min(x => x.Id)
                })
                .ToListAsync();

            var idsDeuda = deudas.Select(d => d.IdCompra).Distinct().ToList();
            var idsExistentes = idsDeuda.Count == 0
                ? new List<int>()
                : await _db.Compras.AsNoTracking()
                    .Where(c => idsDeuda.Contains(c.Id))
                    .Select(c => c.Id)
                    .ToListAsync();
            var comprasVivas = idsExistentes.ToHashSet();
            deudas = deudas.Where(d => comprasVivas.Contains(d.IdCompra)).ToList();

            var aplicaciones = await (
                from a in _db.ProveedoresPagosCompras.AsNoTracking()
                join p in _db.ProveedoresPagos.AsNoTracking() on a.IdPago equals p.Id
                where !p.Anulado
                select new { a.IdCompra, p.IdProveedor, a.Importe }
            ).ToListAsync();

            var explicitoPorCompra = aplicaciones
                .GroupBy(a => a.IdCompra)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Importe));
            var explicitoPorProveedor = aplicaciones
                .GroupBy(a => a.IdProveedor)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Importe));

            var haberPagos = await _db.ProveedoresCuentaCorrientes.AsNoTracking()
                .Where(x => x.TipoMov == TipoPago)
                .GroupBy(x => x.IdProveedor)
                .Select(g => new { IdProveedor = g.Key, Haber = g.Sum(x => x.Haber) })
                .ToListAsync();
            var haberPorProveedor = haberPagos.ToDictionary(x => x.IdProveedor, x => x.Haber);

            var resultado = new Dictionary<int, SaldoCompraCalc>();
            foreach (var grupo in deudas.GroupBy(d => d.IdProveedor))
            {
                haberPorProveedor.TryGetValue(grupo.Key, out var haber);
                explicitoPorProveedor.TryGetValue(grupo.Key, out var explicitoProv);
                var pool = Redondear(haber - explicitoProv);
                if (pool < 0) pool = 0;

                foreach (var deuda in grupo.OrderBy(d => d.Fecha).ThenBy(d => d.Orden))
                {
                    var importe = Redondear(deuda.Importe);
                    explicitoPorCompra.TryGetValue(deuda.IdCompra, out var explicito);
                    explicito = Redondear(explicito);
                    var basePend = Redondear(importe - explicito);
                    if (basePend < 0) basePend = 0;

                    var fifo = Redondear(Math.Min(basePend, pool));
                    if (fifo > pool) fifo = pool;
                    pool = Redondear(pool - fifo);

                    var pagado = Redondear(explicito + fifo);
                    if (pagado > importe) pagado = importe;
                    var pendiente = Redondear(importe - pagado);
                    if (pendiente < 0) pendiente = 0;

                    resultado[deuda.IdCompra] = new SaldoCompraCalc
                    {
                        IdCompra = deuda.IdCompra,
                        IdProveedor = deuda.IdProveedor,
                        Fecha = deuda.Fecha,
                        Importe = importe,
                        Pagado = pagado,
                        Pendiente = pendiente
                    };
                }
            }

            return resultado;
        }

        private static string EstadoPago(decimal importe, decimal pagado, decimal pendiente)
        {
            if (importe <= Centavo) return "Sin cargo";
            if (pendiente <= Centavo) return "Pagada";
            if (pagado <= Centavo) return "Pendiente";
            return "Parcial";
        }

        private static string ConceptoCompras(IEnumerable<int> ids)
        {
            var lista = ids.Distinct().OrderBy(x => x).ToList();
            var texto = "Pago compras " + string.Join(", ", lista.Select(id => "#" + id));
            if (texto.Length <= 200) return texto;
            return Cortar($"Pago de {lista.Count} compras", 200);
        }

        private static string Cortar(string? texto, int max)
        {
            var s = (texto ?? "").Trim();
            return s.Length <= max ? s : s.Substring(0, max);
        }

        private static decimal Redondear(decimal valor)
            => Math.Round(valor, 2, MidpointRounding.AwayFromZero);

        private sealed class SaldoCompraCalc
        {
            public int IdCompra { get; set; }
            public int IdProveedor { get; set; }
            public DateTime Fecha { get; set; }
            public decimal Importe { get; set; }
            public decimal Pagado { get; set; }
            public decimal Pendiente { get; set; }
        }
    }
}
