using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SistemaKyoGroup.Models;
using SistemaKyoGroup.Models.Ventas;

namespace SistemaKyoGroup.DAL.DataContext;

public partial class SistemaKyoGroupContext : DbContext
{
    public SistemaKyoGroupContext()
    {
    }

    public SistemaKyoGroupContext(DbContextOptions<SistemaKyoGroupContext> options)
        : base(options)
    {
    }

    private readonly IConfiguration _configuration;


    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            var connectionString = _configuration.GetConnectionString("SistemaDB");
            optionsBuilder.UseSqlServer(connectionString);
        }

    }
    public virtual DbSet<Caja> Cajas { get; set; }

    public virtual DbSet<CajasSesion> CajasSesiones { get; set; }

    public virtual DbSet<CajasTransferenciasCuenta> CajasTransferenciasCuentas { get; set; }

    public virtual DbSet<ChequesEmitido> ChequesEmitidos { get; set; }

    public virtual DbSet<ChequesEstado> ChequesEstados { get; set; }

    public virtual DbSet<Compra> Compras { get; set; }

    public virtual DbSet<ComprasInsumo> ComprasInsumos { get; set; }

    public virtual DbSet<CompraAdjunto> ComprasAdjuntos { get; set; }

    public virtual DbSet<Cuenta> Cuentas { get; set; }

    public virtual DbSet<CuentasTipo> CuentasTipos { get; set; }

    public virtual DbSet<EstadosUsuario> EstadosUsuarios { get; set; }

    public virtual DbSet<Gasto> Gastos { get; set; }

    public virtual DbSet<GastosCategoria> GastosCategorias { get; set; }

    public virtual DbSet<GastosPago> GastosPagos { get; set; }

    public virtual DbSet<MediosPago> MediosPagos { get; set; }

    public virtual DbSet<Importacion> Importaciones { get; set; }

    public virtual DbSet<ImportacionesInsumo> ImportacionesInsumos { get; set; }

    public virtual DbSet<ImportacionesReceta> ImportacionesRecetas { get; set; }

    public virtual DbSet<ImportacionesSubReceta> ImportacionesSubRecetas { get; set; }

    public virtual DbSet<ImportacionesTipo> ImportacionesTipos { get; set; }

    public virtual DbSet<Insumo> Insumos { get; set; }

    public virtual DbSet<InsumosCategoria> InsumosCategorias { get; set; }

    public virtual DbSet<InsumosTipo> InsumosTipos { get; set; }

    public virtual DbSet<InsumosCostoHistorial> InsumosCostoHistoriales { get; set; }

    public virtual DbSet<RecetaSubRecetaHistorial> RecetaSubRecetaHistoriales { get; set; }

    public virtual DbSet<ProveedoresInsumosListaHistorial> ProveedoresInsumosListaHistoriales { get; set; }

    public virtual DbSet<InsumoHistorial> InsumosHistorial { get; set; }
    public virtual DbSet<ProveedorHistorial> ProveedoresHistorial { get; set; }
    public virtual DbSet<UsuarioHistorial> UsuariosHistorial { get; set; }
    public virtual DbSet<CompraHistorial> ComprasHistorial { get; set; }
    public virtual DbSet<OrdenCompraHistorial> OrdenesComprasHistorial { get; set; }
    public virtual DbSet<LocalHistorial> LocalesHistorial { get; set; }
    public virtual DbSet<UnidadNegocioHistorial> UnidadesNegocioHistorial { get; set; }
    public virtual DbSet<UnidadMedidaHistorial> UnidadesMedidaHistorial { get; set; }
    public virtual DbSet<CategoriaInsumoHistorial> InsumosCategoriasHistorial { get; set; }
    public virtual DbSet<TipoInsumoHistorial> InsumosTiposHistorial { get; set; }
    public virtual DbSet<CategoriaRecetaHistorial> RecetasCategoriasHistorial { get; set; }
    public virtual DbSet<CategoriaSubRecetaHistorial> SubRecetasCategoriasHistorial { get; set; }
    public virtual DbSet<RolHistorial> RolesHistorial { get; set; }
    public virtual DbSet<EstadoUsuarioHistorial> EstadosUsuariosHistorial { get; set; }
    public virtual DbSet<EstadoOrdenCompraHistorial> OrdenesComprasEstadosHistorial { get; set; }
    public virtual DbSet<CuentaHistorial> CuentasHistorial { get; set; }
    public virtual DbSet<ImportacionHistorial> ImportacionesHistorial { get; set; }
    public virtual DbSet<RubroHistorial> RubrosHistorial { get; set; }
    public virtual DbSet<ProveedorRubroHistorial> ProveedoresRubrosHistorial { get; set; }
    public virtual DbSet<ProveedorSubrubroHistorial> ProveedoresSubrubrosHistorial { get; set; }
    public virtual DbSet<ProveedorFormaPagoHistorial> ProveedoresFormasPagoHistorial { get; set; }
    public virtual DbSet<GastoHistorial> GastosHistorial { get; set; }
    public virtual DbSet<CategoriaGastoHistorial> GastosCategoriasHistorial { get; set; }
    public virtual DbSet<MedioPagoHistorial> MediosPagoHistorial { get; set; }
    public virtual DbSet<CuentaTipoHistorial> CuentasTiposHistorial { get; set; }
    public virtual DbSet<Rubro> Rubros { get; set; }
    public virtual DbSet<ProveedorRubro> ProveedoresRubros { get; set; }
    public virtual DbSet<ProveedorSubrubro> ProveedoresSubrubros { get; set; }
    public virtual DbSet<ProveedorFormaPago> ProveedoresFormasPago { get; set; }

    public virtual DbSet<InsumosProveedor> InsumosProveedores { get; set; }

    public virtual DbSet<InsumosUnidadesNegocio> InsumosUnidadesNegocios { get; set; }

    public virtual DbSet<Inventario> Inventarios { get; set; }

    public virtual DbSet<InventarioMovimiento> InventarioMovimientos { get; set; }

    public virtual DbSet<InventarioTransferencia> InventarioTransferencias { get; set; }

    public virtual DbSet<InventarioTransferenciasMotivo> InventarioTransferenciasMotivos { get; set; }

    public virtual DbSet<StockSaldo> StockSaldos { get; set; }

    public virtual DbSet<StockMovimiento> StockMovimientos { get; set; }

    public virtual DbSet<InvetarioTransferenciasDetalle> InvetarioTransferenciasDetalles { get; set; }

    public virtual DbSet<Local> Locales { get; set; }

    public virtual DbSet<OrdenesCompra> OrdenesCompras { get; set; }

    public virtual DbSet<OrdenesComprasEstado> OrdenesComprasEstados { get; set; }

    public virtual DbSet<OrdenesComprasInsumo> OrdenesComprasInsumos { get; set; }

    public virtual DbSet<OrdenesComprasInsumosEstado> OrdenesComprasInsumosEstados { get; set; }

    public virtual DbSet<Proveedor> Proveedores { get; set; }

    public virtual DbSet<ProveedoresCuentaCorriente> ProveedoresCuentaCorrientes { get; set; }

    public virtual DbSet<ProveedoresInsumosLista> ProveedoresInsumosListas { get; set; }

    public virtual DbSet<ProveedoresPago> ProveedoresPagos { get; set; }

    public virtual DbSet<ProveedoresPagoCompra> ProveedoresPagosCompras { get; set; }

    public virtual DbSet<Provincia> Provincias { get; set; }

    public virtual DbSet<Receta> Recetas { get; set; }

    public virtual DbSet<RecetasCategoria> RecetasCategorias { get; set; }

    public virtual DbSet<RecetasInsumo> RecetasInsumos { get; set; }

    public virtual DbSet<RecetasSubReceta> RecetasSubRecetas { get; set; }

    public virtual DbSet<RecetasUnidadesNegocio> RecetasUnidadesNegocios { get; set; }

    public virtual DbSet<Rol> Roles { get; set; }

    public virtual DbSet<SubReceta> SubRecetas { get; set; }

    public virtual DbSet<SubRecetasCategoria> SubRecetasCategorias { get; set; }

    public virtual DbSet<SubRecetasInsumo> SubRecetasInsumos { get; set; }

    public virtual DbSet<SubRecetasSubReceta> SubRecetasSubRecetas { get; set; }

    public virtual DbSet<SubRecetasUnidadesNegocio> SubRecetasUnidadesNegocios { get; set; }

    public virtual DbSet<UnidadesMedida> UnidadesMedida { get; set; }

    public virtual DbSet<UnidadesNegocio> UnidadesNegocios { get; set; }

    public virtual DbSet<User> Usuarios { get; set; }

    public virtual DbSet<UsuariosConexion> UsuariosConexiones { get; set; }

    public virtual DbSet<UsuariosLocal> UsuariosLocales { get; set; }

    public virtual DbSet<UsuariosUnidadesNegocio> UsuariosUnidadesNegocios { get; set; }

    public virtual DbSet<Pedido> Pedidos { get; set; }

    public virtual DbSet<PedidoEstadoCatalogo> PedidosEstados { get; set; }

    public virtual DbSet<PedidoLinea> PedidosLineas { get; set; }

    public virtual DbSet<InsumoFicha> InsumosFichas { get; set; }

    public virtual DbSet<RecetaPrecioVenta> RecetasPreciosVenta { get; set; }

    public virtual DbSet<VentaImportacion> VentasImportaciones { get; set; }

    public virtual DbSet<VentaOperacion> VentasOperaciones { get; set; }

    public virtual DbSet<VentaMedioPagoDetectado> VentasMediosPagoDetectados { get; set; }

    public virtual DbSet<VentaPago> VentasPagos { get; set; }

    public virtual DbSet<VentaSnapshotDiario> VentasSnapshotsDiarios { get; set; }

    public virtual DbSet<VentaAjuste> VentasAjustes { get; set; }

    public virtual DbSet<VentaIncidencia> VentasIncidencias { get; set; }

    public virtual DbSet<VentaConciliacion> VentasConciliaciones { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Caja>(entity =>
        {
            entity.Property(e => e.Concepto)
                .HasMaxLength(300)
                .IsUnicode(false);
            entity.Property(e => e.Egreso).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Fecha).HasColumnType("date");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime");
            entity.Property(e => e.FechaAnula).HasColumnType("datetime");
            entity.Property(e => e.Ingreso).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TipoMov)
                .HasMaxLength(70)
                .IsUnicode(false);
            entity.Property(e => e.NotaInterna)
                .HasMaxLength(300)
                .IsUnicode(false);
            entity.Property(e => e.MotivoAnula)
                .HasMaxLength(200)
                .IsUnicode(false);

            entity.HasIndex(e => new { e.IdCuenta, e.Fecha }).HasDatabaseName("IX_Cajas_Cuenta_Fecha");
            entity.HasIndex(e => new { e.TipoMov, e.IdMov }).HasDatabaseName("IX_Cajas_Origen");

            entity.HasOne(d => d.IdCuentaNavigation).WithMany(p => p.Cajas)
                .HasForeignKey(d => d.IdCuenta)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Cajas_Cuentas");

            entity.HasOne(d => d.IdSesionNavigation).WithMany(p => p.Cajas)
                .HasForeignKey(d => d.IdSesion)
                .HasConstraintName("FK_Cajas_CajasSesiones");

            entity.HasOne(d => d.IdLocalNavigation).WithMany()
                .HasForeignKey(d => d.IdLocal)
                .HasConstraintName("FK_Cajas_Locales");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany()
                .HasForeignKey(d => d.IdUnidadNegocio)
                .HasConstraintName("FK_Cajas_UnidadesNegocio");

            entity.HasOne(d => d.IdMedioPagoNavigation).WithMany(p => p.Cajas)
                .HasForeignKey(d => d.IdMedioPago)
                .HasConstraintName("FK_Cajas_MediosPago");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.CajaIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_Cajas_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.CajaIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Cajas_UsuarioRegistra");
        });

        modelBuilder.Entity<CajasSesion>(entity =>
        {
            entity.ToTable("CajasSesiones");
            entity.Property(e => e.FechaApertura).HasColumnType("datetime");
            entity.Property(e => e.FechaCierre).HasColumnType("datetime");
            entity.Property(e => e.SaldoInicial).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.SaldoTeorico).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.SaldoDeclarado).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Diferencia).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.NotaApertura).HasMaxLength(300).IsUnicode(false);
            entity.Property(e => e.NotaCierre).HasMaxLength(300).IsUnicode(false);

            entity.HasIndex(e => new { e.IdCuenta, e.IdEstado }).HasDatabaseName("IX_CajasSesiones_Cuenta_Estado");

            entity.HasOne(d => d.IdCuentaNavigation).WithMany(p => p.CajasSesiones)
                .HasForeignKey(d => d.IdCuenta)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_CajasSesiones_Cuentas");

            entity.HasOne(d => d.IdLocalNavigation).WithMany()
                .HasForeignKey(d => d.IdLocal)
                .HasConstraintName("FK_CajasSesiones_Locales");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany()
                .HasForeignKey(d => d.IdUnidadNegocio)
                .HasConstraintName("FK_CajasSesiones_UnidadesNegocio");

            entity.HasOne(d => d.IdUsuarioAbreNavigation).WithMany()
                .HasForeignKey(d => d.IdUsuarioAbre)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_CajasSesiones_UsuarioAbre");

            entity.HasOne(d => d.IdUsuarioCierraNavigation).WithMany()
                .HasForeignKey(d => d.IdUsuarioCierra)
                .HasConstraintName("FK_CajasSesiones_UsuarioCierra");
        });

        modelBuilder.Entity<CajasTransferenciasCuenta>(entity =>
        {
            entity.Property(e => e.Concepto)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Fecha).HasColumnType("date");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime");
            entity.Property(e => e.ImporteDestino).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.ImporteOrigen).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.NotaInterna)
                .HasMaxLength(200)
                .IsUnicode(false);

            entity.HasOne(d => d.IdCuentaDestinoNavigation).WithMany(p => p.CajasTransferenciasCuentaIdCuentaDestinoNavigations)
                .HasForeignKey(d => d.IdCuentaDestino)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_CajasTransferenciasCuentas_Cuentas1");

            entity.HasOne(d => d.IdCuentaOrigenNavigation).WithMany(p => p.CajasTransferenciasCuentaIdCuentaOrigenNavigations)
                .HasForeignKey(d => d.IdCuentaOrigen)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_CajasTransferenciasCuentas_Cuentas");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.CajasTransferenciasCuentaIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_CajasTransferenciasCuentas_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.CajasTransferenciasCuentaIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_CajasTransferenciasCuentas_UsuarioRegistra");
        });

        modelBuilder.Entity<ChequesEmitido>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ChequesEmitidos_1");

            entity.Property(e => e.FechaEmision).HasColumnType("date");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaPago).HasColumnType("date");
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime");
            entity.Property(e => e.Importe).HasColumnType("date");
            entity.Property(e => e.Numero)
                .HasMaxLength(50)
                .IsUnicode(false);

            entity.HasOne(d => d.IdCuentaDebitarNavigation).WithMany(p => p.ChequesEmitidos)
                .HasForeignKey(d => d.IdCuentaDebitar)
                .HasConstraintName("FK_ChequesEmitidos_Cuentas");

            entity.HasOne(d => d.IdEstadoNavigation).WithMany(p => p.ChequesEmitidos)
                .HasForeignKey(d => d.IdEstado)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ChequesEmitidos_ChequesEstados");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.ChequesEmitidoIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_ChequesEmitidos_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.ChequesEmitidoIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ChequesEmitidos_UsuarioRegistra");
        });

        modelBuilder.Entity<ChequesEstado>(entity =>
        {
            entity.Property(e => e.Nombre)
                .HasMaxLength(70)
                .IsUnicode(false);
        });

        modelBuilder.Entity<Compra>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_FacturasProveedores");

            entity.Property(e => e.Descuentos).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.Fecha).HasColumnType("datetime");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime");
            entity.Property(e => e.TipoFactura)
                .HasMaxLength(40)
                .IsUnicode(false);
            entity.Property(e => e.NroFactura)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.NotaInterna)
                .HasMaxLength(500)
                .IsUnicode(false);
            entity.Property(e => e.Subtotal).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.SubtotalFinal).HasColumnType("decimal(20, 2)");

            entity.HasOne(d => d.IdLocalNavigation).WithMany(p => p.Compras)
                .HasForeignKey(d => d.IdLocal)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_FacturasProveedores_Locales");

            entity.HasOne(d => d.IdOrdenCompraNavigation).WithMany(p => p.Compras)
                .HasForeignKey(d => d.IdOrdenCompra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_FacturasProveedores_OrdenesCompras");

            entity.HasOne(d => d.IdProveedorNavigation).WithMany(p => p.Compras)
                .HasForeignKey(d => d.IdProveedor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_FacturasProveedores_Proveedores");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany(p => p.Compras)
                .HasForeignKey(d => d.IdUnidadNegocio)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_FacturasProveedores_Unidades_Negocio");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.CompraIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_Compras_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.CompraIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Compras_UsuarioRegistra");
        });

        modelBuilder.Entity<CompraAdjunto>(entity =>
        {
            entity.ToTable("ComprasAdjuntos");
            entity.Property(e => e.NombreOriginal)
                .HasMaxLength(260)
                .IsUnicode(false);
            entity.Property(e => e.RutaRelativa)
                .HasMaxLength(500)
                .IsUnicode(false);
            entity.Property(e => e.ContentType)
                .HasMaxLength(120)
                .IsUnicode(false);
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime");
            entity.HasIndex(e => e.IdCompra).HasDatabaseName("IX_ComprasAdjuntos_Compra");

            entity.HasOne(d => d.IdCompraNavigation).WithMany(p => p.ComprasAdjuntos)
                .HasForeignKey(d => d.IdCompra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ComprasAdjuntos_Compras");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany()
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ComprasAdjuntos_Usuario");
        });

        modelBuilder.Entity<ComprasInsumo>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_FacturasProveedoresInsumos");

            entity.Property(e => e.Cantidad).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.DescuentoTotal).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.DescuentoUnitario).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.Diferencia).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime");
            entity.Property(e => e.PorcDescuento).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.PrecioFactura).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.PrecioFinal).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.PrecioLista).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.SubtotalConDescuento).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.SubtotalFinal).HasColumnType("decimal(20, 2)");

            entity.HasOne(d => d.IdCompraNavigation).WithMany(p => p.ComprasInsumos)
                .HasForeignKey(d => d.IdCompra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_FacturasProveedoresInsumos_FacturasProveedores");

            entity.HasOne(d => d.IdInsumoNavigation).WithMany(p => p.ComprasInsumos)
                .HasForeignKey(d => d.IdInsumo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ComprasInsumos_Insumos");

            entity.HasOne(d => d.IdProveedorListaNavigation).WithMany(p => p.ComprasInsumos)
                .HasForeignKey(d => d.IdProveedorLista)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_FacturasProveedoresInsumos_Proveedores_Insumos_Listas");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.ComprasInsumoIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_ComprasInsumos_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.ComprasInsumoIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ComprasInsumos_UsuarioRegistra");
        });

        modelBuilder.Entity<Cuenta>(entity =>
        {
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Moneda)
                .HasMaxLength(10)
                .IsUnicode(false)
                .HasDefaultValue("ARS");
            entity.Property(e => e.SaldoInicial).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Banco).HasMaxLength(100).IsUnicode(false);
            entity.Property(e => e.Cbu).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.Alias).HasMaxLength(60).IsUnicode(false);
            entity.Property(e => e.Titular).HasMaxLength(120).IsUnicode(false);
            entity.Property(e => e.Color).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Icono).HasMaxLength(40).IsUnicode(false);
            entity.Property(e => e.IdTipo).HasDefaultValue(1);
            entity.Property(e => e.Activa).HasDefaultValue(true);
            entity.Property(e => e.PermiteNegativo).HasDefaultValue(true);

            entity.HasOne(d => d.IdTipoNavigation).WithMany(p => p.Cuentas)
                .HasForeignKey(d => d.IdTipo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Cuentas_CuentasTipos");

            entity.HasOne(d => d.IdLocalNavigation).WithMany()
                .HasForeignKey(d => d.IdLocal)
                .HasConstraintName("FK_Cuentas_Locales");
        });

        modelBuilder.Entity<CuentasTipo>(entity =>
        {
            entity.ToTable("CuentasTipos");
            entity.Property(e => e.Nombre)
                .HasMaxLength(70)
                .IsUnicode(false);
            entity.HasIndex(e => e.Nombre).IsUnique().HasDatabaseName("UQ_CuentasTipos_Nombre");
        });

        modelBuilder.Entity<MediosPago>(entity =>
        {
            entity.ToTable("MediosPago");
            entity.Property(e => e.Nombre)
                .HasMaxLength(70)
                .IsUnicode(false);
            entity.Property(e => e.AfectaCaja).HasDefaultValue(true);
            entity.Property(e => e.Activo).HasDefaultValue(true);
            entity.HasIndex(e => e.Nombre).IsUnique().HasDatabaseName("UQ_MediosPago_Nombre");

            entity.HasOne(d => d.IdCuentaDefectoNavigation).WithMany(p => p.MediosPagos)
                .HasForeignKey(d => d.IdCuentaDefecto)
                .HasConstraintName("FK_MediosPago_Cuentas");
        });

        modelBuilder.Entity<GastosCategoria>(entity =>
        {
            entity.ToTable("GastosCategorias");
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Color).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Icono).HasMaxLength(40).IsUnicode(false);
            entity.Property(e => e.Activa).HasDefaultValue(true);
            entity.HasIndex(e => e.Nombre).IsUnique().HasDatabaseName("UQ_GastosCategorias_Nombre");

            entity.HasOne(d => d.IdPadreNavigation).WithMany(p => p.Hijas)
                .HasForeignKey(d => d.IdPadre)
                .HasConstraintName("FK_GastosCategorias_Padre");
        });

        modelBuilder.Entity<Gasto>(entity =>
        {
            entity.ToTable("Gastos");
            entity.Property(e => e.Fecha).HasColumnType("date");
            entity.Property(e => e.FechaVencimiento).HasColumnType("date");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.Concepto).HasMaxLength(200).IsUnicode(false);
            entity.Property(e => e.Detalle).HasMaxLength(500).IsUnicode(false);
            entity.Property(e => e.ComprobanteTipo).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.ComprobanteNumero).HasMaxLength(50).IsUnicode(false);
            entity.Property(e => e.MotivoAnula).HasMaxLength(200).IsUnicode(false);
            entity.Property(e => e.NotaInterna).HasMaxLength(300).IsUnicode(false);
            entity.Property(e => e.Importe).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.ImportePagado).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.IdEstado).HasDefaultValue(1);

            entity.HasIndex(e => e.Fecha).HasDatabaseName("IX_Gastos_Fecha");
            entity.HasIndex(e => new { e.IdEstado, e.FechaVencimiento }).HasDatabaseName("IX_Gastos_Estado_Vencimiento");

            entity.HasOne(d => d.IdCategoriaNavigation).WithMany(p => p.Gastos)
                .HasForeignKey(d => d.IdCategoria)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Gastos_GastosCategorias");

            entity.HasOne(d => d.IdProveedorNavigation).WithMany(p => p.Gastos)
                .HasForeignKey(d => d.IdProveedor)
                .HasConstraintName("FK_Gastos_Proveedores");

            entity.HasOne(d => d.IdLocalNavigation).WithMany()
                .HasForeignKey(d => d.IdLocal)
                .HasConstraintName("FK_Gastos_Locales");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany()
                .HasForeignKey(d => d.IdUnidadNegocio)
                .HasConstraintName("FK_Gastos_UnidadesNegocio");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany()
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Gastos_UsuarioRegistra");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany()
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_Gastos_UsuarioModifica");
        });

        modelBuilder.Entity<GastosPago>(entity =>
        {
            entity.ToTable("GastosPagos");
            entity.Property(e => e.Fecha).HasColumnType("date");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.Importe).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.NotaInterna).HasMaxLength(300).IsUnicode(false);

            entity.HasIndex(e => e.IdGasto).HasDatabaseName("IX_GastosPagos_Gasto");

            entity.HasOne(d => d.IdGastoNavigation).WithMany(p => p.GastosPagos)
                .HasForeignKey(d => d.IdGasto)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_GastosPagos_Gastos");

            entity.HasOne(d => d.IdCuentaNavigation).WithMany(p => p.GastosPagos)
                .HasForeignKey(d => d.IdCuenta)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_GastosPagos_Cuentas");

            entity.HasOne(d => d.IdMedioPagoNavigation).WithMany(p => p.GastosPagos)
                .HasForeignKey(d => d.IdMedioPago)
                .HasConstraintName("FK_GastosPagos_MediosPago");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany()
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_GastosPagos_UsuarioRegistra");
        });

        modelBuilder.Entity<EstadosUsuario>(entity =>
        {
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .IsUnicode(false);
        });

        modelBuilder.Entity<Importacion>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_VentasImportaciones");

            entity.Property(e => e.Fecha).HasColumnType("date");
            entity.Property(e => e.PeriodoDesde).HasColumnType("date");
            entity.Property(e => e.PeriodoHasta).HasColumnType("date");
            entity.Property(e => e.TipoPeriodo).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Moneda).HasMaxLength(3).IsUnicode(false).IsFixedLength();
            entity.Property(e => e.HashSHA256).HasMaxLength(64).IsUnicode(false).IsFixedLength();
            entity.Property(e => e.Estado).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.FechaGeneracion).HasColumnType("datetime2(0)");
            entity.Property(e => e.TotalDeclarado).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TotalCalculado).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime");
            entity.Property(e => e.NombreArchivo)
                .HasMaxLength(100)
                .IsUnicode(false);

            entity.HasIndex(e => new { e.IdTipo, e.IdLocal, e.Fecha }).IsUnique().HasDatabaseName("UX_Importaciones_Tipo_Local_Fecha");
            entity.HasIndex(e => e.HashSHA256).HasFilter("[HashSHA256] IS NOT NULL").HasDatabaseName("IX_Importaciones_HashSHA256");

            entity.HasOne(d => d.IdLocalNavigation).WithMany(p => p.Importaciones)
                .HasForeignKey(d => d.IdLocal)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Importaciones_Locales");

            entity.HasOne(d => d.IdTipoNavigation).WithMany(p => p.Importaciones)
                .HasForeignKey(d => d.IdTipo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Importaciones_ImportacionesTipos");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany(p => p.Importaciones)
                .HasForeignKey(d => d.IdUnidadNegocio)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Importaciones_Unidades_Negocio");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.ImportacioneIdUsuarioNavigations)
                .HasForeignKey(d => d.IdUsuario)
                .HasConstraintName("FK_Importaciones_Usuarios");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.ImportacioneIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_Importaciones_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.ImportacioneIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Importaciones_UsuarioRegistra");
        });

        modelBuilder.Entity<ImportacionesInsumo>(entity =>
        {
            entity.Property(e => e.Cantidad).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.CostoUnitario).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime");
            entity.Property(e => e.Subtotal).HasColumnType("decimal(18, 2)");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.ImportacionesInsumoIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_ImportacionesInsumos_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.ImportacionesInsumoIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ImportacionesInsumos_UsuarioRegistra");

            entity.HasOne(d => d.IdVentaRecetaNavigation).WithMany(p => p.ImportacionesInsumos)
                .HasForeignKey(d => d.IdVentaReceta)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ImportacionesInsumos_ImportacionesRecetas");
        });

        modelBuilder.Entity<ImportacionesReceta>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_VentasRecetas");

            entity.Property(e => e.Codigo)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.CostoUnitario).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Descripcion)
                .HasMaxLength(250)
                .IsUnicode(false);
            entity.Property(e => e.Rubro)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.TipoVinculo)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Cantidad).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime");
            entity.Property(e => e.Ganancia).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.PrecioUnitario).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Subtotal).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.SubtotalCosto).HasColumnType("decimal(18, 2)");

            entity.HasOne(d => d.IdImportacionNavigation).WithMany(p => p.ImportacionesReceta)
                .HasForeignKey(d => d.IdImportacion)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_VentasRecetas_VentasImportaciones");

            entity.HasOne(d => d.IdInsumoNavigation).WithMany()
                .HasForeignKey(d => d.IdInsumo)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_ImportacionesRecetas_Insumos");

            entity.HasOne(d => d.IdRubroNavigation).WithMany()
                .HasForeignKey(d => d.IdRubro)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_ImportacionesRecetas_Rubros");

            entity.HasIndex(e => e.IdInsumo)
                .HasFilter("[IdInsumo] IS NOT NULL")
                .HasDatabaseName("IX_ImportacionesRecetas_IdInsumo");

            entity.HasIndex(e => e.IdRubro)
                .HasFilter("[IdRubro] IS NOT NULL")
                .HasDatabaseName("IX_ImportacionesRecetas_IdRubro");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.ImportacionesRecetaIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_ImportacionesRecetas_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.ImportacionesRecetaIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ImportacionesRecetas_UsuarioRegistra");
        });

        modelBuilder.Entity<ImportacionesSubReceta>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_VentasRecetasSubRecetas");

            entity.Property(e => e.Cantidad).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.CostoUnitario).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime");
            entity.Property(e => e.Subtotal).HasColumnType("decimal(18, 2)");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.ImportacionesSubRecetaIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_ImportacionesSubRecetas_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.ImportacionesSubRecetaIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ImportacionesSubRecetas_UsuarioRegistra");

            entity.HasOne(d => d.IdVentaRecetaNavigation).WithMany(p => p.ImportacionesSubReceta)
                .HasForeignKey(d => d.IdVentaReceta)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_VentasRecetasSubRecetas_VentasRecetas");
        });

        modelBuilder.Entity<ImportacionesTipo>(entity =>
        {
            entity.Property(e => e.Nombre)
                .HasMaxLength(70)
                .IsUnicode(false);
        });

        modelBuilder.Entity<Insumo>(entity =>
        {
            entity.HasIndex(e => e.Sku, "UQ_Insumos_SKU").IsUnique();

            entity.Property(e => e.Descripcion)
                .HasMaxLength(150)
                .IsUnicode(false);
            entity.Property(e => e.FechaActualizacion).HasColumnType("datetime");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.Sku)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.CodRubro).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.CodProducto).HasMaxLength(40).IsUnicode(false);
            entity.Property(e => e.IvaPorc).HasColumnType("decimal(9, 4)");
            entity.Property(e => e.Rendimiento)
                .HasColumnType("decimal(9, 4)")
                .HasDefaultValue(1m);
            entity.Property(e => e.TipoRendimiento).HasDefaultValue((byte)0);
            entity.Property(e => e.Activo).HasDefaultValue(true);
            entity.Ignore(e => e.Presentacion);
            entity.Ignore(e => e.ActualizarPresentacion);

            entity.HasOne(d => d.IdCategoriaNavigation).WithMany(p => p.Insumos)
                .HasForeignKey(d => d.IdCategoria)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Insumos_Insumos_Categorias");

            entity.HasOne(d => d.IdTipoNavigation).WithMany(p => p.Insumos)
                .HasForeignKey(d => d.IdTipo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Insumos_Insumos_Tipos");

            entity.HasOne(d => d.IdUnidadMedidaNavigation).WithMany(p => p.Insumos)
                .HasForeignKey(d => d.IdUnidadMedida)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Insumos_Unidades_Medida");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.InsumoIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_Insumos_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.InsumoIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .HasConstraintName("FK_Insumos_UsuarioRegistra");
        });

        modelBuilder.Entity<InsumosCategoria>(entity =>
        {
            entity.ToTable("Insumos_Categorias");

            entity.Property(e => e.Nombre)
                .HasMaxLength(255)
                .IsUnicode(false);
        });

        modelBuilder.Entity<InsumosTipo>(entity =>
        {
            entity.ToTable("Insumos_Tipos");

            entity.Property(e => e.Nombre)
                .HasMaxLength(80)
                .IsUnicode(false);
            entity.HasIndex(e => e.Nombre).IsUnique().HasDatabaseName("UQ_Insumos_Tipos_Nombre");
        });

        modelBuilder.Entity<InsumosCostoHistorial>(entity =>
        {
            entity.ToTable("Insumos_CostoHistorial");

            entity.Property(e => e.CostoAnterior).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.CostoNuevo).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Fecha).HasColumnType("datetime");
            entity.Property(e => e.Origen)
                .HasMaxLength(50)
                .IsUnicode(false);

            entity.HasOne(d => d.IdInsumoNavigation).WithMany()
                .HasForeignKey(d => d.IdInsumo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Insumos_CostoHistorial_Insumos");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany()
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Insumos_CostoHistorial_Usuarios");
        });

        modelBuilder.Entity<RecetaSubRecetaHistorial>(entity =>
        {
            entity.ToTable("Recetas_SubRecetas_Historial");

            entity.Property(e => e.TipoEntidad)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Accion)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Resumen)
                .HasMaxLength(500);
            entity.Property(e => e.UsuarioNombre)
                .HasMaxLength(150);
            entity.Property(e => e.Fecha).HasColumnType("datetime");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany()
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<ProveedoresInsumosListaHistorial>(entity =>
        {
            entity.ToTable("Proveedores_Insumos_Listas_Historial");

            entity.Property(e => e.Accion)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Origen)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Resumen)
                .HasMaxLength(500);
            entity.Property(e => e.UsuarioNombre)
                .HasMaxLength(150);
            entity.Property(e => e.CostoAnterior).HasColumnType("decimal(18,4)");
            entity.Property(e => e.CostoNuevo).HasColumnType("decimal(18,4)");
            entity.Property(e => e.CostoUnitarioAnterior).HasColumnType("decimal(18,4)");
            entity.Property(e => e.CostoUnitarioNuevo).HasColumnType("decimal(18,4)");
            entity.Property(e => e.CantidadAnterior).HasColumnType("decimal(18,4)");
            entity.Property(e => e.CantidadNueva).HasColumnType("decimal(18,4)");
            entity.Property(e => e.PorcDescAnterior).HasColumnType("decimal(18,4)");
            entity.Property(e => e.PorcDescNuevo).HasColumnType("decimal(18,4)");
            entity.Property(e => e.Fecha).HasColumnType("datetime");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany()
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        MapEntidadHistorial<InsumoHistorial>(modelBuilder, "Insumos_Historial");
        MapEntidadHistorial<ProveedorHistorial>(modelBuilder, "Proveedores_Historial");
        MapEntidadHistorial<UsuarioHistorial>(modelBuilder, "Usuarios_Historial");
        MapEntidadHistorial<CompraHistorial>(modelBuilder, "Compras_Historial");
        MapEntidadHistorial<OrdenCompraHistorial>(modelBuilder, "OrdenesCompras_Historial");
        MapEntidadHistorial<LocalHistorial>(modelBuilder, "Locales_Historial");
        MapEntidadHistorial<UnidadNegocioHistorial>(modelBuilder, "UnidadesNegocio_Historial");
        MapEntidadHistorial<UnidadMedidaHistorial>(modelBuilder, "UnidadesMedida_Historial");
        MapEntidadHistorial<CategoriaInsumoHistorial>(modelBuilder, "InsumosCategorias_Historial");
        MapEntidadHistorial<TipoInsumoHistorial>(modelBuilder, "InsumosTipos_Historial");
        MapEntidadHistorial<CategoriaRecetaHistorial>(modelBuilder, "RecetasCategorias_Historial");
        MapEntidadHistorial<CategoriaSubRecetaHistorial>(modelBuilder, "SubRecetasCategorias_Historial");
        MapEntidadHistorial<RolHistorial>(modelBuilder, "Roles_Historial");
        MapEntidadHistorial<EstadoUsuarioHistorial>(modelBuilder, "EstadosUsuarios_Historial");
        MapEntidadHistorial<EstadoOrdenCompraHistorial>(modelBuilder, "OrdenesComprasEstados_Historial");
        MapEntidadHistorial<CuentaHistorial>(modelBuilder, "Cuentas_Historial");
        MapEntidadHistorial<ImportacionHistorial>(modelBuilder, "Importaciones_Historial");
        MapEntidadHistorial<RubroHistorial>(modelBuilder, "Rubros_Historial");
        MapEntidadHistorial<ProveedorRubroHistorial>(modelBuilder, "ProveedoresRubros_Historial");
        MapEntidadHistorial<ProveedorSubrubroHistorial>(modelBuilder, "ProveedoresSubrubros_Historial");
        MapEntidadHistorial<ProveedorFormaPagoHistorial>(modelBuilder, "ProveedoresFormasPago_Historial");
        MapEntidadHistorial<GastoHistorial>(modelBuilder, "Gastos_Historial");
        MapEntidadHistorial<CategoriaGastoHistorial>(modelBuilder, "GastosCategorias_Historial");
        MapEntidadHistorial<MedioPagoHistorial>(modelBuilder, "MediosPago_Historial");
        MapEntidadHistorial<CuentaTipoHistorial>(modelBuilder, "CuentasTipos_Historial");

        modelBuilder.Entity<Rubro>(entity =>
        {
            entity.ToTable("Rubros");
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.HasIndex(e => e.Nombre).IsUnique().HasDatabaseName("UQ_Rubros_Nombre");
        });

        modelBuilder.Entity<InsumosProveedor>(entity =>
        {
            entity.ToTable("Insumos_Proveedores");

            entity.HasOne(d => d.IdInsumoNavigation).WithMany(p => p.InsumosProveedores)
                .HasForeignKey(d => d.IdInsumo)
                .HasConstraintName("FK_Insumos_Proveedores_Insumos");

            entity.HasOne(d => d.IdListaProveedorNavigation).WithMany(p => p.InsumosProveedores)
                .HasForeignKey(d => d.IdListaProveedor)
                .HasConstraintName("FK_Insumos_Proveedores_Proveedores_Insumos_Listas");

            entity.HasOne(d => d.IdProveedorNavigation).WithMany(p => p.InsumosProveedores)
                .HasForeignKey(d => d.IdProveedor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Insumos_Proveedores_Proveedores");
        });

        modelBuilder.Entity<InsumosUnidadesNegocio>(entity =>
        {
            entity.ToTable("Insumos_UnidadesNegocio");

            entity.HasOne(d => d.IdInsumoNavigation).WithMany(p => p.InsumosUnidadesNegocios)
                .HasForeignKey(d => d.IdInsumo)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_Insumos_UnidadesNegocio_Insumos");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany(p => p.InsumosUnidadesNegocios)
                .HasForeignKey(d => d.IdUnidadNegocio)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_Insumos_UnidadesNegocio_Unidades_Negocio");
        });

        modelBuilder.Entity<Inventario>(entity =>
        {
            entity.ToTable("Inventario");

            entity.Property(e => e.Cantidad).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Tipo)
                .HasMaxLength(50)
                .IsUnicode(false);

            entity.HasOne(d => d.IdLocalNavigation).WithMany(p => p.Inventarios)
                .HasForeignKey(d => d.IdLocal)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Inventario_Locales");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany(p => p.Inventarios)
                .HasForeignKey(d => d.IdUnidadNegocio)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Inventario_Unidades_Negocio");
        });

        modelBuilder.Entity<InventarioMovimiento>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_Insumos_Stock");

            entity.Property(e => e.Concepto)
                .HasMaxLength(200)
                .IsUnicode(false);
            entity.Property(e => e.Entrada).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.Fecha).HasColumnType("date");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.Salida).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.Tipo)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.TipoMovimiento)
                .HasMaxLength(70)
                .IsUnicode(false);

            entity.HasOne(d => d.IdLocalNavigation).WithMany(p => p.InventarioMovimientos)
                .HasForeignKey(d => d.IdLocal)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Insumos_Stock_Locales");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany(p => p.InventarioMovimientos)
                .HasForeignKey(d => d.IdUnidadNegocio)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Insumos_Stock_Unidades_Negocio");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.InventarioMovimientoIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_InventarioMovimientos_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.InventarioMovimientoIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_InventarioMovimientos_UsuarioRegistra");
        });

        modelBuilder.Entity<InventarioTransferencia>(entity =>
        {
            entity.Property(e => e.Concepto)
                .HasMaxLength(150)
                .IsUnicode(false);
            entity.Property(e => e.Fecha).HasColumnType("date");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.NotaInterna)
                .HasMaxLength(200)
                .IsUnicode(false);

            entity.HasOne(d => d.IdLocalDestinoNavigation).WithMany(p => p.InventarioTransferenciaIdLocalDestinoNavigations)
                .HasForeignKey(d => d.IdLocalDestino)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_InventarioTransferencias_Locales1");

            entity.HasOne(d => d.IdLocalOrigenNavigation).WithMany(p => p.InventarioTransferenciaIdLocalOrigenNavigations)
                .HasForeignKey(d => d.IdLocalOrigen)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_InventarioTransferencias_Locales");

            entity.HasOne(d => d.IdMotivoNavigation).WithMany(p => p.InventarioTransferencia)
                .HasForeignKey(d => d.IdMotivo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_InventarioTransferencias_InventarioTransferenciasMotivos");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany(p => p.InventarioTransferencia)
                .HasForeignKey(d => d.IdUnidadNegocio)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_InventarioTransferencias_Unidades_Negocio");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.InventarioTransferenciaIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_InventarioTransferencias_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.InventarioTransferenciaIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_InventarioTransferencias_UsuarioRegistra");
        });

        modelBuilder.Entity<InventarioTransferenciasMotivo>(entity =>
        {
            entity.Property(e => e.Nombre)
                .HasMaxLength(50)
                .IsUnicode(false);
        });

        modelBuilder.Entity<InvetarioTransferenciasDetalle>(entity =>
        {
            entity.ToTable("InvetarioTransferenciasDetalle");

            entity.Property(e => e.Cantidad).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.Tipo)
                .HasMaxLength(50)
                .IsUnicode(false);

            entity.HasOne(d => d.IdTransferenciaNavigation).WithMany(p => p.InvetarioTransferenciasDetalles)
                .HasForeignKey(d => d.IdTransferencia)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_InvetarioTransferenciasDetalle_InventarioTransferencias");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.InvetarioTransferenciasDetalleIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_InvetarioTransferenciasDetalle_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.InvetarioTransferenciasDetalleIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_InvetarioTransferenciasDetalle_UsuarioRegistra");
        });

        modelBuilder.Entity<Local>(entity =>
        {
            entity.Property(e => e.Nombre)
                .HasMaxLength(150)
                .IsUnicode(false);

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany(p => p.Locales)
                .HasForeignKey(d => d.IdUnidadNegocio)
                .OnDelete(DeleteBehavior.Cascade)
                .HasConstraintName("FK_Locales_Unidades_Negocio");
        });

        modelBuilder.Entity<OrdenesCompra>(entity =>
        {
            entity.Property(e => e.CostoTotal).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.FechaEmision).HasColumnType("datetime");
            entity.Property(e => e.FechaEntrega).HasColumnType("datetime");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.NotaInterna)
                .HasMaxLength(500)
                .IsUnicode(false);

            entity.HasOne(d => d.IdEstadoNavigation).WithMany(p => p.OrdenesCompras)
                .HasForeignKey(d => d.IdEstado)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrdenesCompras_OrdenesComprasEstados");

            entity.HasOne(d => d.IdLocalNavigation).WithMany(p => p.OrdenesCompras)
                .HasForeignKey(d => d.IdLocal)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrdenesCompras_Locales");

            entity.HasOne(d => d.IdProveedorNavigation).WithMany(p => p.OrdenesCompras)
                .HasForeignKey(d => d.IdProveedor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrdenesCompras_Proveedores");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany(p => p.OrdenesCompras)
                .HasForeignKey(d => d.IdUnidadNegocio)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrdenesCompras_Unidades_Negocio");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.OrdenesCompraIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_OrdenesCompras_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.OrdenesCompraIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrdenesCompras_UsuarioRegistra");
        });

        modelBuilder.Entity<OrdenesComprasEstado>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_Estados");

            entity.Property(e => e.Nombre)
                .HasMaxLength(255)
                .IsUnicode(false);
        });

        modelBuilder.Entity<OrdenesComprasInsumo>(entity =>
        {
            entity.Property(e => e.CantidadEntregada).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.CantidadPedida).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.CantidadRestante).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.NotaInterna)
                .HasMaxLength(500)
                .IsUnicode(false);
            entity.Property(e => e.PrecioLista).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.Subtotal).HasColumnType("decimal(20, 2)");

            entity.HasOne(d => d.IdEstadoNavigation).WithMany(p => p.OrdenesComprasInsumos)
                .HasForeignKey(d => d.IdEstado)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrdenesComprasInsumos_OrdenesComprasInsumosEstados");

            entity.HasOne(d => d.IdInsumoNavigation).WithMany(p => p.OrdenesComprasInsumos)
                .HasForeignKey(d => d.IdInsumo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrdenesComprasInsumos_Insumos");

            entity.HasOne(d => d.IdOrdenCompraNavigation).WithMany(p => p.OrdenesComprasInsumos)
                .HasForeignKey(d => d.IdOrdenCompra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrdenesComprasInsumos_OrdenesCompras");

            entity.HasOne(d => d.IdProveedorListaNavigation).WithMany(p => p.OrdenesComprasInsumos)
                .HasForeignKey(d => d.IdProveedorLista)
                .HasConstraintName("FK_OrdenesComprasInsumos_Proveedores_Insumos_Listas");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.OrdenesComprasInsumoIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_OrdenesComprasInsumos_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.OrdenesComprasInsumoIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrdenesComprasInsumos_UsuarioRegistra");
        });

        modelBuilder.Entity<OrdenesComprasInsumosEstado>(entity =>
        {
            entity.Property(e => e.Nombre)
                .HasMaxLength(200)
                .IsUnicode(false);
        });

        modelBuilder.Entity<Proveedor>(entity =>
        {
            entity.Property(e => e.Apodo)
                .HasMaxLength(255)
                .IsUnicode(false);
            entity.Property(e => e.Cbu)
                .HasMaxLength(100)
                .IsUnicode(false)
                .HasColumnName("CBU");
            entity.Property(e => e.Cuit)
                .HasMaxLength(50)
                .IsUnicode(false)
                .HasColumnName("CUIT");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.Nombre)
                .HasMaxLength(255)
                .IsUnicode(false);
            entity.Property(e => e.Telefono)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.Ubicacion)
                .HasMaxLength(500)
                .IsUnicode(false);
            entity.Property(e => e.Fantasia).HasMaxLength(255).IsUnicode(false);
            entity.Property(e => e.CondicionPago).HasMaxLength(80).IsUnicode(false);
            entity.Property(e => e.PercepcionIibb).HasColumnType("decimal(6, 2)");
            entity.Property(e => e.PercepcionIva).HasColumnType("decimal(6, 2)");
            entity.Property(e => e.OtrosImpuestos).HasColumnType("decimal(6, 2)");
            entity.Property(e => e.RetencionIibb).HasColumnType("decimal(6, 2)");
            entity.Property(e => e.RetencionGanancias).HasColumnType("decimal(6, 2)");
            entity.Property(e => e.RetencionIva).HasColumnType("decimal(6, 2)");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.ProveedorIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_Proveedores_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.ProveedorIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .HasConstraintName("FK_Proveedores_UsuarioRegistra");

            entity.HasOne(d => d.IdRubroNavigation).WithMany(p => p.Proveedores)
                .HasForeignKey(d => d.IdRubro)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Proveedores_ProveedoresRubros");

            entity.HasOne(d => d.IdSubrubroNavigation).WithMany()
                .HasForeignKey(d => d.IdSubrubro)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Proveedores_ProveedoresSubrubros");

            entity.HasOne(d => d.IdFormaPagoNavigation).WithMany()
                .HasForeignKey(d => d.IdFormaPago)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Proveedores_ProveedoresFormasPago");
        });

        modelBuilder.Entity<ProveedorRubro>(entity =>
        {
            entity.ToTable("ProveedoresRubros");
            entity.Property(e => e.Nombre)
                .HasMaxLength(80)
                .IsUnicode(false);
            entity.HasIndex(e => e.Nombre).IsUnique().HasDatabaseName("UQ_ProveedoresRubros_Nombre");
        });

        modelBuilder.Entity<ProveedorSubrubro>(entity =>
        {
            entity.ToTable("ProveedoresSubrubros");
            entity.Property(e => e.Nombre).HasMaxLength(80).IsUnicode(false);
            entity.HasIndex(e => e.Nombre).IsUnique().HasDatabaseName("UQ_ProveedoresSubrubros_Nombre");
        });

        modelBuilder.Entity<ProveedorFormaPago>(entity =>
        {
            entity.ToTable("ProveedoresFormasPago");
            entity.Property(e => e.Nombre).HasMaxLength(80).IsUnicode(false);
            entity.HasIndex(e => e.Nombre).IsUnique().HasDatabaseName("UQ_ProveedoresFormasPago_Nombre");
        });

        modelBuilder.Entity<ProveedoresCuentaCorriente>(entity =>
        {
            entity.ToTable("Proveedores_CuentaCorriente");

            entity.Property(e => e.Concepto)
                .HasMaxLength(200)
                .IsUnicode(false);
            entity.Property(e => e.Debe).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Fecha).HasColumnType("date");
            entity.Property(e => e.Haber).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TipoMov)
                .HasMaxLength(50)
                .IsUnicode(false);

            entity.HasOne(d => d.IdProveedorNavigation).WithMany(p => p.ProveedoresCuentaCorrientes)
                .HasForeignKey(d => d.IdProveedor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Proveedores_CuentaCorriente_Proveedores");
        });

        modelBuilder.Entity<ProveedoresInsumosLista>(entity =>
        {
            entity.ToTable("Proveedores_Insumos_Listas");

            entity.Property(e => e.Cantidad).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.Codigo)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Costo).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.CostoUnitario).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Descripcion)
                .HasMaxLength(150)
                .IsUnicode(false);
            entity.Property(e => e.FechaActualizacion).HasColumnType("datetime");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.PorcDesc).HasColumnType("decimal(20, 2)");

            entity.HasOne(d => d.IdProveedorNavigation).WithMany(p => p.ProveedoresInsumosLista)
                .HasForeignKey(d => d.IdProveedor)
                .HasConstraintName("FK_Proveedores_Insumos_Listas_Proveedores");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.ProveedoresInsumosListaIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_Proveedores_Insumos_Listas_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.ProveedoresInsumosListaIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .HasConstraintName("FK_Proveedores_Insumos_Listas_UsuarioRegistra");
        });

        modelBuilder.Entity<ProveedoresPago>(entity =>
        {
            entity.Property(e => e.Concepto)
                .HasMaxLength(200)
                .IsUnicode(false);
            entity.Property(e => e.Fecha).HasColumnType("date");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.Importe).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.NotaInterna)
                .HasMaxLength(200)
                .IsUnicode(false);
            entity.Property(e => e.ComprobanteNumero)
                .HasMaxLength(50)
                .IsUnicode(false);

            entity.HasOne(d => d.IdCuentaNavigation).WithMany(p => p.ProveedoresPagos)
                .HasForeignKey(d => d.IdCuenta)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ComprasPagos_Cuentas");

            entity.HasOne(d => d.IdMedioPagoNavigation).WithMany(p => p.ProveedoresPagos)
                .HasForeignKey(d => d.IdMedioPago)
                .HasConstraintName("FK_ProveedoresPagos_MediosPago");

            entity.HasOne(d => d.IdProveedorNavigation).WithMany(p => p.ProveedoresPagos)
                .HasForeignKey(d => d.IdProveedor)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ProveedoresPagos_Proveedores");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.ProveedoresPagoIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_ProveedoresPagos_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.ProveedoresPagoIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ProveedoresPagos_UsuarioRegistra");
        });

        modelBuilder.Entity<ProveedoresPagoCompra>(entity =>
        {
            entity.ToTable("ProveedoresPagosCompras");
            entity.Property(e => e.Importe).HasColumnType("decimal(18, 2)");
            entity.HasIndex(e => e.IdCompra).HasDatabaseName("IX_ProveedoresPagosCompras_Compra");
            entity.HasIndex(e => e.IdPago).HasDatabaseName("IX_ProveedoresPagosCompras_Pago");

            entity.HasOne(d => d.IdPagoNavigation)
                .WithMany()
                .HasForeignKey(d => d.IdPago)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ProveedoresPagosCompras_Pago");

            entity.HasOne(d => d.IdCompraNavigation)
                .WithMany()
                .HasForeignKey(d => d.IdCompra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_ProveedoresPagosCompras_Compra");
        });

        modelBuilder.Entity<Provincia>(entity =>
        {
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .IsUnicode(false);
        });

        modelBuilder.Entity<Receta>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_Productos");

            entity.Property(e => e.CostoInsumos).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.CostoPorcion).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.CostoSubRecetas).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.CostoUnitario).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.Descripcion)
                .HasMaxLength(255)
                .IsUnicode(false);
            entity.Property(e => e.FechaActualizacion).HasColumnType("datetime");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.Rendimiento).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.Sku)
                .HasMaxLength(150)
                .IsUnicode(false);

            entity.HasOne(d => d.IdCategoriaNavigation).WithMany(p => p.Receta)
                .HasForeignKey(d => d.IdCategoria)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Recetas_Recetas_Categorias");

            entity.HasOne(d => d.IdUnidadMedidaNavigation).WithMany(p => p.Receta)
                .HasForeignKey(d => d.IdUnidadMedida)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Recetas_Unidades_Medida");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany(p => p.Receta)
                .HasForeignKey(d => d.IdUnidadNegocio)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Recetas_Unidades_Negocio");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.RecetaIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_Recetas_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.RecetaIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Recetas_UsuarioRegistra");
        });

        modelBuilder.Entity<RecetasCategoria>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_Productos_Categorias");

            entity.ToTable("Recetas_Categorias");

            entity.Property(e => e.Nombre)
                .HasMaxLength(150)
                .IsUnicode(false);
        });

        modelBuilder.Entity<RecetasInsumo>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_Productos_Insumos");

            entity.ToTable("Recetas_Insumos");

            entity.Property(e => e.Cantidad).HasColumnType("decimal(20, 6)");
            entity.Property(e => e.CostoUnitario).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.SubTotal).HasColumnType("decimal(20, 2)");

            entity.HasOne(d => d.IdInsumoNavigation).WithMany(p => p.RecetasInsumos)
                .HasForeignKey(d => d.IdInsumo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Recetas_Insumos_Insumos");

            entity.HasOne(d => d.IdRecetaNavigation).WithMany(p => p.RecetasInsumos)
                .HasForeignKey(d => d.IdReceta)
                .HasConstraintName("FK_Recetas_Insumos_Recetas");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.RecetasInsumoIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_Recetas_Insumos_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.RecetasInsumoIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Recetas_Insumos_UsuarioRegistra");
        });

        modelBuilder.Entity<RecetasSubReceta>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_Recetas_Prefabricados");

            entity.ToTable("Recetas_SubRecetas");

            entity.Property(e => e.Cantidad).HasColumnType("decimal(20, 6)");
            entity.Property(e => e.CostoUnitario).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.SubTotal).HasColumnType("decimal(20, 2)");

            entity.HasOne(d => d.IdRecetaNavigation).WithMany(p => p.RecetasSubReceta)
                .HasForeignKey(d => d.IdReceta)
                .HasConstraintName("FK_Recetas_Prefabricados_Recetas");

            entity.HasOne(d => d.IdSubRecetaNavigation).WithMany(p => p.RecetasSubReceta)
                .HasForeignKey(d => d.IdSubReceta)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Recetas_SubRecetas_SubRecetas");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.RecetasSubRecetaIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_Recetas_SubRecetas_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.RecetasSubRecetaIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Recetas_SubRecetas_UsuarioRegistra");
        });

        modelBuilder.Entity<RecetasUnidadesNegocio>(entity =>
        {
            entity.ToTable("Recetas_UnidadesNegocio");

            entity.HasOne(d => d.IdRecetaNavigation).WithMany(p => p.RecetasUnidadesNegocios)
                .HasForeignKey(d => d.IdReceta)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Recetas_UnidadesNegocio_Recetas");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany(p => p.RecetasUnidadesNegocios)
                .HasForeignKey(d => d.IdUnidadNegocio)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Recetas_UnidadesNegocio_Unidades_Negocio");
        });

        modelBuilder.Entity<Rol>(entity =>
        {
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .IsUnicode(false);
        });

        modelBuilder.Entity<SubReceta>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_Prefabricados");

            entity.Property(e => e.CostoInsumos).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.CostoPorcion).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.CostoSubRecetas).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.CostoUnitario).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.Descripcion)
                .HasMaxLength(150)
                .IsUnicode(false);
            entity.Property(e => e.FechaActualizacion).HasColumnType("datetime");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.Rendimiento).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.Sku)
                .HasMaxLength(150)
                .IsUnicode(false);

            entity.HasOne(d => d.IdCategoriaNavigation).WithMany(p => p.SubReceta)
                .HasForeignKey(d => d.IdCategoria)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SubRecetas_SubRecetas_Categorias");

            entity.HasOne(d => d.IdUnidadMedidaNavigation).WithMany(p => p.SubReceta)
                .HasForeignKey(d => d.IdUnidadMedida)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SubRecetas_Unidades_Medida");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany(p => p.SubReceta)
                .HasForeignKey(d => d.IdUnidadNegocio)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SubRecetas_Unidades_Negocio");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.SubRecetaIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_SubRecetas_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.SubRecetaIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SubRecetas_UsuarioRegistra");
        });

        modelBuilder.Entity<SubRecetasCategoria>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_Prefabricados_Categorias");

            entity.ToTable("SubRecetas_Categorias");

            entity.Property(e => e.Nombre)
                .HasMaxLength(150)
                .IsUnicode(false);
        });

        modelBuilder.Entity<SubRecetasInsumo>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_Prefabricados_Insumos");

            entity.ToTable("SubRecetas_Insumos");

            entity.Property(e => e.Cantidad).HasColumnType("decimal(20, 6)");
            entity.Property(e => e.CostoUnitario).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.SubTotal).HasColumnType("decimal(20, 2)");

            entity.HasOne(d => d.IdInsumoNavigation).WithMany(p => p.SubrecetasInsumos)
                .HasForeignKey(d => d.IdInsumo)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SubRecetas_Insumos_Insumos");

            entity.HasOne(d => d.IdSubRecetaNavigation).WithMany(p => p.SubRecetasInsumos)
                .HasForeignKey(d => d.IdSubReceta)
                .HasConstraintName("FK_SubRecetas_Insumos_SubRecetas");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.SubRecetasInsumoIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_SubRecetas_Insumos_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.SubRecetasInsumoIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SubRecetas_Insumos_UsuarioRegistra");
        });

        modelBuilder.Entity<SubRecetasSubReceta>(entity =>
        {
            entity.ToTable("SubRecetas_SubRecetas");

            entity.Property(e => e.Cantidad).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.CostoUnitario).HasColumnType("decimal(20, 2)");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.IdUsuarioRegistra).HasDefaultValueSql("((1))");
            entity.Property(e => e.Subtotal).HasColumnType("decimal(20, 2)");

            entity.HasOne(d => d.IdSubRecetaHijaNavigation).WithMany(p => p.SubRecetasSubRecetaIdSubRecetaHijaNavigations)
                .HasForeignKey(d => d.IdSubRecetaHija)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SubRecetas_SubRecetas_SubRecetas");

            entity.HasOne(d => d.IdSubRecetaPadreNavigation).WithMany(p => p.SubRecetasSubRecetaIdSubRecetaPadreNavigations)
                .HasForeignKey(d => d.IdSubRecetaPadre)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SubRecetas_SubRecetas_SubRecetas1");

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.SubRecetasSubRecetaIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_SubRecetas_SubRecetas_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.SubRecetasSubRecetaIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_SubRecetas_SubRecetas_UsuarioRegistra");
        });

        modelBuilder.Entity<SubRecetasUnidadesNegocio>(entity =>
        {
            entity.ToTable("SubRecetas_UnidadesNegocio");

            entity.HasOne(d => d.IdSubRecetaNavigation).WithMany(p => p.SubRecetasUnidadesNegocios)
                .HasForeignKey(d => d.IdSubReceta)
                .HasConstraintName("FK_SubRecetas_UnidadesNegocio_SubRecetas");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany(p => p.SubRecetasUnidadesNegocios)
                .HasForeignKey(d => d.IdUnidadNegocio)
                .HasConstraintName("FK_SubRecetas_UnidadesNegocio_Unidades_Negocio");
        });

        modelBuilder.Entity<UnidadesMedida>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PK_ProductosUnidadesDeMedida");

            entity.ToTable("Unidades_Medida");

            entity.Property(e => e.Nombre)
                .HasMaxLength(255)
                .IsUnicode(false);
        });

        modelBuilder.Entity<UnidadesNegocio>(entity =>
        {
            entity.ToTable("Unidades_Negocio");

            entity.Property(e => e.Nombre)
                .HasMaxLength(150)
                .IsUnicode(false);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.Property(e => e.Apellido)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Contrasena)
                .HasMaxLength(255)
                .IsUnicode(false);
            entity.Property(e => e.Direccion)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Dni)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Nombre)
                .HasMaxLength(100)
                .IsUnicode(false);
            entity.Property(e => e.Telefono)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.Usuario)
                .HasMaxLength(100)
                .IsUnicode(false)
                .HasColumnName("Usuario");
            entity.Property(e => e.AvatarColor)
                .HasMaxLength(20)
                .IsUnicode(false);
            entity.Property(e => e.AvatarIcono)
                .HasMaxLength(50)
                .IsUnicode(false);
            entity.Property(e => e.AvatarFoto)
                .HasMaxLength(250)
                .IsUnicode(false);
            entity.Property(e => e.UltimoModulo)
                .HasMaxLength(40)
                .IsUnicode(false);

            entity.HasOne(d => d.IdEstadoNavigation).WithMany(p => p.Usuarios)
                .HasForeignKey(d => d.IdEstado)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Usuarios_EstadosUsuarios");

            entity.HasOne(d => d.IdRolNavigation).WithMany(p => p.Usuarios)
                .HasForeignKey(d => d.IdRol)
                .HasConstraintName("FK_Usuarios_Roles");
        });

        modelBuilder.Entity<UsuariosConexion>(entity =>
        {
            entity.ToTable("UsuariosConexiones");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Fecha).HasDefaultValueSql("(sysutcdatetime())");
            entity.Property(e => e.Ip).HasMaxLength(64);
            entity.Property(e => e.UserAgent).HasMaxLength(512);
            entity.Property(e => e.TokenJti).HasMaxLength(64);
            entity.Property(e => e.Detalle).HasMaxLength(200);

            entity.HasOne(d => d.IdUsuarioNavigation)
                .WithMany()
                .HasForeignKey(d => d.IdUsuario)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_UsuariosConexiones_Usuarios");
        });

        modelBuilder.Entity<UsuariosLocal>(entity =>
        {
            entity.ToTable("Usuarios_Locales");

            entity.HasOne(d => d.IdLocalNavigation).WithMany(p => p.UsuariosLocales)
                .HasForeignKey(d => d.IdLocal)
                .HasConstraintName("FK_Usuarios_Locales_Locales");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.UsuariosLocales)
                .HasForeignKey(d => d.IdUsuario)
                .HasConstraintName("FK_Usuarios_Locales_Usuarios");
        });

        modelBuilder.Entity<UsuariosUnidadesNegocio>(entity =>
        {
            entity.ToTable("Usuarios_UnidadesNegocio");

            entity.HasOne(d => d.IdUnidadNegocioNavigation).WithMany(p => p.UsuariosUnidadesNegocios)
                .HasForeignKey(d => d.IdUnidadNegocio)
                .HasConstraintName("FK_Usuarios_UnidadesNegocio_Unidades_Negocio");

            entity.HasOne(d => d.IdUsuarioNavigation).WithMany(p => p.UsuariosUnidadesNegocios)
                .HasForeignKey(d => d.IdUsuario)
                .HasConstraintName("FK_Usuarios_UnidadesNegocio_Usuarios");
        });

        modelBuilder.Entity<StockSaldo>(entity =>
        {
            entity.ToTable("StockSaldos");
            entity.Property(e => e.TipoItem).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.StockActual).HasColumnType("decimal(18, 4)");
            entity.Property(e => e.StockMinimo).HasColumnType("decimal(18, 4)");
            entity.Property(e => e.FechaActualiza).HasColumnType("datetime");
            entity.HasIndex(e => new { e.TipoItem, e.IdItem, e.IdLocal }).IsUnique().HasDatabaseName("UQ_StockSaldos_ItemLocal");
        });

        modelBuilder.Entity<StockMovimiento>(entity =>
        {
            entity.ToTable("StockMovimientos");
            entity.Property(e => e.TipoItem).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.TipoMov).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Origen).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Concepto).HasMaxLength(250).IsUnicode(false);
            entity.Property(e => e.Cantidad).HasColumnType("decimal(18, 4)");
            entity.Property(e => e.StockResultante).HasColumnType("decimal(18, 4)");
            entity.Property(e => e.Fecha).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime");
        });

        modelBuilder.Entity<Pedido>(entity =>
        {
            entity.ToTable("Pedidos");
            entity.Property(e => e.Estado).HasMaxLength(80);
            entity.Property(e => e.Nota).HasMaxLength(500);
            entity.Property(e => e.Fecha).HasColumnType("date");
            entity.Property(e => e.Total).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.IvaPorcentaje).HasColumnType("decimal(5, 2)");
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime");
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.HasOne(e => e.IdLocalNavigation).WithMany()
                .HasForeignKey(e => e.IdLocal)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(e => e.Lineas).WithOne(l => l.Pedido!)
                .HasForeignKey(l => l.IdPedido)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PedidoLinea>(entity =>
        {
            entity.ToTable("PedidosLineas");
            entity.Property(e => e.Cantidad).HasColumnType("decimal(18, 6)");
            entity.Property(e => e.CantidadPedidoLocal).HasColumnType("decimal(18, 6)");
            entity.Property(e => e.PrecioUnitario).HasColumnType("decimal(18, 4)");
            entity.Property(e => e.Stock).HasColumnType("decimal(18, 4)");
            entity.Property(e => e.ConsumoTeorico).HasColumnType("decimal(18, 6)");
            entity.Property(e => e.Marca).HasMaxLength(80);
            entity.Property(e => e.Presentacion).HasMaxLength(150);
            entity.Property(e => e.UnidadMedida).HasMaxLength(30);
            entity.Property(e => e.DiaEntrega).HasMaxLength(40);
            entity.Property(e => e.EstadoLinea).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.TipoItem).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Observaciones).HasMaxLength(300);
            entity.Property(e => e.MotivoAjuste).HasMaxLength(300);
            entity.HasOne(e => e.Insumo).WithMany()
                .HasForeignKey(e => e.IdInsumo)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Receta).WithMany()
                .HasForeignKey(e => e.IdReceta)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.SubReceta).WithMany()
                .HasForeignKey(e => e.IdSubReceta)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Proveedor).WithMany()
                .HasForeignKey(e => e.IdProveedor)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PedidoEstadoCatalogo>(entity =>
        {
            entity.ToTable("PedidosEstados");
            entity.Property(e => e.Nombre).HasMaxLength(80);
            entity.HasIndex(e => e.Nombre).IsUnique();
        });

        modelBuilder.Entity<InsumoFicha>(entity =>
        {
            entity.ToTable("Insumos_Ficha");
            entity.HasKey(e => e.IdInsumo);
            entity.Property(e => e.IdInsumo).ValueGeneratedNever();
            entity.Property(e => e.Presentacion).HasMaxLength(150);
            entity.Property(e => e.Marca).HasMaxLength(80);
            entity.Property(e => e.DiaEntrega).HasMaxLength(40);
            entity.Property(e => e.UnidadCompra).HasMaxLength(30);
            entity.HasOne<Insumo>().WithOne(i => i.Ficha)
                .HasForeignKey<InsumoFicha>(e => e.IdInsumo)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecetaPrecioVenta>(entity =>
        {
            entity.ToTable("Recetas_PreciosVenta");
            entity.HasIndex(e => e.IdReceta).IsUnique();
            entity.Property(e => e.Precio).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.FechaActualizacion).HasColumnType("datetime");
            entity.HasOne<Receta>().WithMany()
                .HasForeignKey(e => e.IdReceta)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<VentaImportacion>(entity =>
        {
            entity.ToTable("VentasImportaciones");
            entity.HasKey(e => e.Id).HasName("PK_VentasImportacionesTransaccionales");
            entity.Property(e => e.Lote).HasDefaultValueSql("(newsequentialid())");
            entity.Property(e => e.NombreArchivo).HasMaxLength(260);
            entity.Property(e => e.HashSHA256).HasMaxLength(64).IsUnicode(false).IsFixedLength();
            entity.Property(e => e.Formato).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.TipoFuente).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.HojaOrigen).HasMaxLength(128);
            entity.Property(e => e.Estado).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.PeriodoDesde).HasColumnType("date");
            entity.Property(e => e.PeriodoHasta).HasColumnType("date");
            entity.Property(e => e.Moneda).HasMaxLength(3).IsUnicode(false).IsFixedLength().HasDefaultValue("ARS");
            entity.Property(e => e.FechaGeneracion).HasColumnType("datetime2(0)");
            entity.Property(e => e.FechaImportacion).HasColumnType("datetime2(0)").HasDefaultValueSql("(sysdatetime())");
            entity.Property(e => e.CantidadRegistros).HasDefaultValue(0);
            entity.Property(e => e.TotalDeclarado).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TotalCalculado).HasColumnType("decimal(18, 2)").HasDefaultValue(0m);
            entity.HasIndex(e => e.Lote).IsUnique().HasDatabaseName("UX_VentasImportaciones_Lote");
            entity.HasIndex(e => new { e.IdLocal, e.TipoFuente, e.HashSHA256 }).IsUnique().HasDatabaseName("UX_VentasImportaciones_Local_Fuente_Hash");
            entity.HasIndex(e => new { e.IdLocal, e.PeriodoDesde, e.PeriodoHasta }).HasDatabaseName("IX_VentasImportaciones_Periodo");
            entity.HasOne(e => e.IdLocalNavigation).WithMany()
                .HasForeignKey(e => e.IdLocal).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasImportaciones_Locales");
            entity.HasOne(e => e.IdUnidadNegocioNavigation).WithMany()
                .HasForeignKey(e => e.IdUnidadNegocio).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasImportaciones_UnidadesNegocio");
            entity.HasOne(e => e.IdUsuarioNavigation).WithMany()
                .HasForeignKey(e => e.IdUsuario).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasImportaciones_Usuarios");
        });

        modelBuilder.Entity<VentaOperacion>(entity =>
        {
            entity.ToTable("VentasOperaciones");
            entity.Property(e => e.IdVenta).HasMaxLength(60);
            entity.Property(e => e.TurnoId).HasMaxLength(60);
            entity.Property(e => e.Turno).HasMaxLength(80);
            entity.Property(e => e.Fecha).HasColumnType("datetime2(0)");
            entity.Property(e => e.FechaNegocio).HasColumnType("date");
            entity.Property(e => e.FechaFiscal).HasColumnType("date");
            entity.Property(e => e.FechaEntrega).HasColumnType("datetime2(0)");
            entity.Property(e => e.PuntoDeVenta).HasMaxLength(60);
            entity.Property(e => e.TipoDocumento).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.NumeroDocumento).HasMaxLength(60);
            entity.Property(e => e.RazonSocial).HasMaxLength(200);
            entity.Property(e => e.TipoComprobante).HasMaxLength(80);
            entity.Property(e => e.NroComp).HasMaxLength(80);
            entity.Property(e => e.CAE).HasMaxLength(60);
            entity.Property(e => e.Anular).HasMaxLength(30);
            entity.Property(e => e.Identificador).HasMaxLength(100);
            entity.Property(e => e.Mesa).HasMaxLength(60);
            entity.Property(e => e.Concepto).HasMaxLength(250);
            entity.Property(e => e.Mozo).HasMaxLength(160);
            entity.Property(e => e.Canal).HasMaxLength(80);
            entity.Property(e => e.IdCliente).HasMaxLength(60);
            entity.Property(e => e.ClienteNombre).HasMaxLength(160);
            entity.Property(e => e.IdMozo).HasMaxLength(60);
            entity.Property(e => e.MozoNombre).HasMaxLength(160);
            entity.Property(e => e.Subtotal).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Descuento).HasColumnType("decimal(18, 2)").HasDefaultValue(0m);
            entity.Property(e => e.Recargo).HasColumnType("decimal(18, 2)").HasDefaultValue(0m);
            entity.Property(e => e.Impuestos).HasColumnType("decimal(18, 2)").HasDefaultValue(0m);
            entity.Property(e => e.Total).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TotalOrigen).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.FormaPagoOriginal).HasMaxLength(160);
            entity.Property(e => e.ImporteCobrado).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TarjetaVip).HasMaxLength(80);
            entity.Property(e => e.Anulada).HasDefaultValue(false);
            entity.Property(e => e.FechaAnulacion).HasColumnType("datetime2(0)");
            entity.Property(e => e.MotivoAnulacion).HasMaxLength(250);
            entity.HasIndex(e => new { e.IdLocal, e.IdVenta }).IsUnique().HasDatabaseName("UX_VentasOperaciones_Local_IdVenta");
            entity.HasIndex(e => e.IdImportacion).HasDatabaseName("IX_VentasOperaciones_Importacion");
            entity.HasIndex(e => new { e.IdLocal, e.FechaNegocio }).HasDatabaseName("IX_VentasOperaciones_Local_Fecha");
            entity.HasIndex(e => new { e.IdLocal, e.IdCliente }).HasFilter("[IdCliente] IS NOT NULL").HasDatabaseName("IX_VentasOperaciones_Cliente");
            entity.HasIndex(e => new { e.IdLocal, e.IdMozo }).HasFilter("[IdMozo] IS NOT NULL").HasDatabaseName("IX_VentasOperaciones_Mozo");
            entity.HasOne(e => e.IdImportacionNavigation).WithMany(e => e.Operaciones)
                .HasForeignKey(e => e.IdImportacion).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasOperaciones_Importaciones");
            entity.HasOne(e => e.IdLocalNavigation).WithMany()
                .HasForeignKey(e => e.IdLocal).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasOperaciones_Locales");
        });

        modelBuilder.Entity<VentaMedioPagoDetectado>(entity =>
        {
            entity.ToTable("VentasMediosPagoDetectados");
            entity.Property(e => e.CodigoOrigen).HasMaxLength(60);
            entity.Property(e => e.NombreOrigen).HasMaxLength(120);
            entity.Property(e => e.NombreNormalizado).HasMaxLength(120);
            entity.Property(e => e.Activo).HasDefaultValue(true);
            entity.Property(e => e.FechaDeteccion).HasColumnType("datetime2(0)").HasDefaultValueSql("(sysdatetime())");
            entity.HasIndex(e => new { e.NombreNormalizado, e.CodigoOrigen }).IsUnique().HasDatabaseName("UX_VentasMediosPagoDetectados_Origen");
            entity.HasOne(e => e.IdMedioPagoNavigation).WithMany()
                .HasForeignKey(e => e.IdMedioPago).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasMediosPagoDetectados_MediosPago");
        });

        modelBuilder.Entity<VentaPago>(entity =>
        {
            entity.ToTable("VentasPagos");
            entity.Property(e => e.IdPago).HasMaxLength(60);
            entity.Property(e => e.Importe).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Moneda).HasMaxLength(3).IsUnicode(false).IsFixedLength().HasDefaultValue("ARS");
            entity.Property(e => e.Referencia).HasMaxLength(120);
            entity.HasIndex(e => e.IdOperacion).HasDatabaseName("IX_VentasPagos_Operacion");
            entity.HasOne(e => e.IdOperacionNavigation).WithMany(e => e.Pagos)
                .HasForeignKey(e => e.IdOperacion).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasPagos_Operaciones");
            entity.HasOne(e => e.IdMedioDetectadoNavigation).WithMany(e => e.Pagos)
                .HasForeignKey(e => e.IdMedioDetectado).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasPagos_MediosDetectados");
        });

        modelBuilder.Entity<VentaSnapshotDiario>(entity =>
        {
            entity.ToTable("VentasSnapshotsDiarios");
            entity.Property(e => e.Fecha).HasColumnType("date");
            entity.Property(e => e.VentaBruta).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.NotaCredito).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Descuentos).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Impuestos).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.VentaNeta).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.VentaFueraSalonDia).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.VentaFueraSalonNoche).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.VentaFueraSalonTotal).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.VentaSalonDia).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.VentaSalonNoche).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.VentaSalonTotal).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.SushiGift).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.ValorizacionSushiGift).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.CierreZBruto).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.CierreZNotas).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.CierreZNeto).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.PorcentajeZ).HasColumnType("decimal(9, 4)");
            entity.Property(e => e.DiaSemana).HasMaxLength(20);
            entity.Property(e => e.EstadoCompletitud).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.HojaOrigen).HasMaxLength(128);
            entity.Property(e => e.TotalCobrado).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.FechaCalculado).HasColumnType("datetime2(0)").HasDefaultValueSql("(sysdatetime())");
            entity.HasIndex(e => new { e.IdLocal, e.Fecha }).IsUnique().HasDatabaseName("UX_VentasSnapshotsDiarios_Local_Fecha");
            entity.HasIndex(e => e.IdImportacion).HasFilter("[IdImportacion] IS NOT NULL").HasDatabaseName("IX_VentasSnapshotsDiarios_Importacion");
            entity.HasOne(e => e.IdImportacionNavigation).WithMany()
                .HasForeignKey(e => e.IdImportacion).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasSnapshotsDiarios_Importaciones");
            entity.HasOne(e => e.IdLocalNavigation).WithMany()
                .HasForeignKey(e => e.IdLocal).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasSnapshotsDiarios_Locales");
        });

        modelBuilder.Entity<VentaAjuste>(entity =>
        {
            entity.ToTable("VentasAjustes");
            entity.Property(e => e.Fecha).HasColumnType("date");
            entity.Property(e => e.IdVentaOrigen).HasMaxLength(60);
            entity.Property(e => e.ValorOriginal).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.ValorCobrado).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Diferencia).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Categoria).HasMaxLength(40).IsUnicode(false);
            entity.Property(e => e.Porcentaje).HasColumnType("decimal(9, 4)");
            entity.Property(e => e.Regla).HasMaxLength(250);
            entity.Property(e => e.Estado).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Tipo).HasMaxLength(30).IsUnicode(false);
            entity.Property(e => e.Importe).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Motivo).HasMaxLength(300);
            entity.Property(e => e.DatosOrigen).HasColumnType("nvarchar(max)");
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime2(0)").HasDefaultValueSql("(sysdatetime())");
            entity.HasIndex(e => new { e.IdLocal, e.Fecha }).HasDatabaseName("IX_VentasAjustes_Local_Fecha");
            entity.HasIndex(e => e.IdImportacion).HasFilter("[IdImportacion] IS NOT NULL").HasDatabaseName("IX_VentasAjustes_Importacion");
            entity.HasOne(e => e.IdOperacionNavigation).WithMany(e => e.Ajustes)
                .HasForeignKey(e => e.IdOperacion).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasAjustes_Operaciones");
            entity.HasOne(e => e.IdImportacionNavigation).WithMany()
                .HasForeignKey(e => e.IdImportacion).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasAjustes_Importaciones");
            entity.HasOne(e => e.IdLocalNavigation).WithMany()
                .HasForeignKey(e => e.IdLocal).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasAjustes_Locales");
            entity.HasOne(e => e.IdUsuarioNavigation).WithMany()
                .HasForeignKey(e => e.IdUsuario).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasAjustes_Usuarios");
        });

        modelBuilder.Entity<VentaIncidencia>(entity =>
        {
            entity.ToTable("VentasIncidencias");
            entity.Property(e => e.Tipo).HasMaxLength(40).IsUnicode(false);
            entity.Property(e => e.Severidad).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Estado).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Codigo).HasMaxLength(50).IsUnicode(false);
            entity.Property(e => e.Descripcion).HasMaxLength(500);
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime2(0)").HasDefaultValueSql("(sysdatetime())");
            entity.Property(e => e.FechaResuelve).HasColumnType("datetime2(0)");
            entity.HasIndex(e => new { e.Estado, e.Severidad, e.FechaRegistra }).HasDatabaseName("IX_VentasIncidencias_Estado");
            entity.HasOne(e => e.IdImportacionNavigation).WithMany(e => e.Incidencias)
                .HasForeignKey(e => e.IdImportacion).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasIncidencias_Importaciones");
            entity.HasOne(e => e.IdOperacionNavigation).WithMany(e => e.Incidencias)
                .HasForeignKey(e => e.IdOperacion).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasIncidencias_Operaciones");
            entity.HasOne(e => e.IdUsuarioResuelveNavigation).WithMany()
                .HasForeignKey(e => e.IdUsuarioResuelve).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasIncidencias_UsuarioResuelve");
        });

        modelBuilder.Entity<VentaConciliacion>(entity =>
        {
            entity.ToTable("VentasConciliaciones");
            entity.Property(e => e.PeriodoDesde).HasColumnType("date");
            entity.Property(e => e.PeriodoHasta).HasColumnType("date");
            entity.Property(e => e.Estado).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.TotalOperaciones).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TotalPagos).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TotalAjustes).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Diferencia).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TotalDetalle).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TotalSnapshot).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.TotalCierreZ).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.DiferenciaDetalleSnapshot).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.DiferenciaSnapshotZ).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.DiferenciaDetalleZ).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Observaciones).HasMaxLength(500);
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime2(0)").HasDefaultValueSql("(sysdatetime())");
            entity.Property(e => e.FechaCierre).HasColumnType("datetime2(0)");
            entity.HasIndex(e => new { e.IdLocal, e.PeriodoDesde, e.PeriodoHasta }).IsUnique().HasDatabaseName("UX_VentasConciliaciones_Local_Periodo");
            entity.HasIndex(e => new { e.IdImportacionDetalle, e.IdImportacionSnapshot }).HasDatabaseName("IX_VentasConciliaciones_Importaciones");
            entity.HasOne(e => e.IdImportacionDetalleNavigation).WithMany()
                .HasForeignKey(e => e.IdImportacionDetalle).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasConciliaciones_ImportacionDetalle");
            entity.HasOne(e => e.IdImportacionSnapshotNavigation).WithMany()
                .HasForeignKey(e => e.IdImportacionSnapshot).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasConciliaciones_ImportacionSnapshot");
            entity.HasOne(e => e.IdLocalNavigation).WithMany()
                .HasForeignKey(e => e.IdLocal).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasConciliaciones_Locales");
            entity.HasOne(e => e.IdUsuarioNavigation).WithMany()
                .HasForeignKey(e => e.IdUsuario).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_VentasConciliaciones_Usuarios");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    private static void MapEntidadHistorial<T>(ModelBuilder modelBuilder, string tableName) where T : EntidadHistorialBase
    {
        modelBuilder.Entity<T>(entity =>
        {
            entity.ToTable(tableName);
            entity.Property(e => e.Accion).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.Resumen).HasMaxLength(500);
            entity.Property(e => e.UsuarioNombre).HasMaxLength(150);
            entity.Property(e => e.Fecha).HasColumnType("datetime");
        });
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
