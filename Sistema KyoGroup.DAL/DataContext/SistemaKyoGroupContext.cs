using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SistemaKyoGroup.Models;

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
    public virtual DbSet<CategoriaRecetaHistorial> RecetasCategoriasHistorial { get; set; }
    public virtual DbSet<CategoriaSubRecetaHistorial> SubRecetasCategoriasHistorial { get; set; }
    public virtual DbSet<RolHistorial> RolesHistorial { get; set; }
    public virtual DbSet<EstadoUsuarioHistorial> EstadosUsuariosHistorial { get; set; }
    public virtual DbSet<EstadoOrdenCompraHistorial> OrdenesComprasEstadosHistorial { get; set; }
    public virtual DbSet<CuentaHistorial> CuentasHistorial { get; set; }
    public virtual DbSet<ImportacionHistorial> ImportacionesHistorial { get; set; }
    public virtual DbSet<RubroHistorial> RubrosHistorial { get; set; }
    public virtual DbSet<GastoHistorial> GastosHistorial { get; set; }
    public virtual DbSet<CategoriaGastoHistorial> GastosCategoriasHistorial { get; set; }
    public virtual DbSet<MedioPagoHistorial> MediosPagoHistorial { get; set; }
    public virtual DbSet<CuentaTipoHistorial> CuentasTiposHistorial { get; set; }
    public virtual DbSet<Rubro> Rubros { get; set; }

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
            entity.Property(e => e.FechaModifica).HasColumnType("datetime");
            entity.Property(e => e.FechaRegistra).HasColumnType("datetime");
            entity.Property(e => e.NombreArchivo)
                .HasMaxLength(100)
                .IsUnicode(false);

            entity.HasIndex(e => new { e.IdLocal, e.Fecha }).IsUnique().HasDatabaseName("UX_Importaciones_Local_Fecha");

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
            entity.Ignore(e => e.IdInsumo);
            entity.Ignore(e => e.TipoVinculo);
            entity.Ignore(e => e.IdRubro);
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

            entity.HasOne(d => d.IdCategoriaNavigation).WithMany(p => p.Insumos)
                .HasForeignKey(d => d.IdCategoria)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Insumos_Insumos_Categorias");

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
        MapEntidadHistorial<CategoriaRecetaHistorial>(modelBuilder, "RecetasCategorias_Historial");
        MapEntidadHistorial<CategoriaSubRecetaHistorial>(modelBuilder, "SubRecetasCategorias_Historial");
        MapEntidadHistorial<RolHistorial>(modelBuilder, "Roles_Historial");
        MapEntidadHistorial<EstadoUsuarioHistorial>(modelBuilder, "EstadosUsuarios_Historial");
        MapEntidadHistorial<EstadoOrdenCompraHistorial>(modelBuilder, "OrdenesComprasEstados_Historial");
        MapEntidadHistorial<CuentaHistorial>(modelBuilder, "Cuentas_Historial");
        MapEntidadHistorial<ImportacionHistorial>(modelBuilder, "Importaciones_Historial");
        MapEntidadHistorial<RubroHistorial>(modelBuilder, "Rubros_Historial");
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

            entity.HasOne(d => d.IdUsuarioModificaNavigation).WithMany(p => p.ProveedorIdUsuarioModificaNavigations)
                .HasForeignKey(d => d.IdUsuarioModifica)
                .HasConstraintName("FK_Proveedores_UsuarioModifica");

            entity.HasOne(d => d.IdUsuarioRegistraNavigation).WithMany(p => p.ProveedorIdUsuarioRegistraNavigations)
                .HasForeignKey(d => d.IdUsuarioRegistra)
                .HasConstraintName("FK_Proveedores_UsuarioRegistra");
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

            entity.Property(e => e.Cantidad).HasColumnType("decimal(20, 2)");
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

            entity.Property(e => e.Cantidad).HasColumnType("decimal(20, 2)");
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

            entity.Property(e => e.Cantidad).HasColumnType("decimal(20, 2)");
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
