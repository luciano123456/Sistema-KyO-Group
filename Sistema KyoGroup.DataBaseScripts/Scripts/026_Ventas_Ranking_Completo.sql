/* ============================================================================
   026 — Ranking de ventas y ventas transaccionales.
   Extiende el esquema de ranking existente y agrega importaciones por lote,
   operaciones, pagos, snapshots, ajustes, incidencias y conciliaciones.
   Idempotente. Ejecutar sobre Sistema_KyoGroup después de 025.
   ============================================================================ */

SET NOCOUNT ON;
GO

/* ───────────────────── 1. RankingVentas existente ───────────────────── */

IF OBJECT_ID(N'dbo.Importaciones', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Importaciones', N'PeriodoDesde') IS NULL
        ALTER TABLE dbo.Importaciones ADD PeriodoDesde DATE NULL;
    IF COL_LENGTH(N'dbo.Importaciones', N'PeriodoHasta') IS NULL
        ALTER TABLE dbo.Importaciones ADD PeriodoHasta DATE NULL;
    IF COL_LENGTH(N'dbo.Importaciones', N'TipoPeriodo') IS NULL
        ALTER TABLE dbo.Importaciones ADD TipoPeriodo VARCHAR(20) NULL;
    IF COL_LENGTH(N'dbo.Importaciones', N'Moneda') IS NULL
        ALTER TABLE dbo.Importaciones ADD Moneda CHAR(3) NULL;
    IF COL_LENGTH(N'dbo.Importaciones', N'HashSHA256') IS NULL
        ALTER TABLE dbo.Importaciones ADD HashSHA256 CHAR(64) NULL;
    IF COL_LENGTH(N'dbo.Importaciones', N'Estado') IS NULL
        ALTER TABLE dbo.Importaciones ADD Estado VARCHAR(20) NULL;
    IF COL_LENGTH(N'dbo.Importaciones', N'FechaGeneracion') IS NULL
        ALTER TABLE dbo.Importaciones ADD FechaGeneracion DATETIME2(0) NULL;
    IF COL_LENGTH(N'dbo.Importaciones', N'TotalDeclarado') IS NULL
        ALTER TABLE dbo.Importaciones ADD TotalDeclarado DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.Importaciones', N'TotalCalculado') IS NULL
        ALTER TABLE dbo.Importaciones ADD TotalCalculado DECIMAL(18, 2) NULL;
END
GO

IF OBJECT_ID(N'dbo.Importaciones', N'U') IS NOT NULL
AND EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Importaciones')
      AND name = N'UX_Importaciones_Local_Fecha')
    DROP INDEX UX_Importaciones_Local_Fecha ON dbo.Importaciones;
GO

IF OBJECT_ID(N'dbo.Importaciones', N'U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Importaciones')
      AND name = N'UX_Importaciones_Tipo_Local_Fecha')
AND NOT EXISTS (
    SELECT 1
    FROM dbo.Importaciones
    GROUP BY IdTipo, IdLocal, Fecha
    HAVING COUNT(*) > 1)
    CREATE UNIQUE INDEX UX_Importaciones_Tipo_Local_Fecha
        ON dbo.Importaciones (IdTipo, IdLocal, Fecha);
GO

IF OBJECT_ID(N'dbo.Importaciones', N'U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.Importaciones')
      AND name = N'IX_Importaciones_HashSHA256')
    CREATE INDEX IX_Importaciones_HashSHA256
        ON dbo.Importaciones (HashSHA256)
        WHERE HashSHA256 IS NOT NULL;
GO

IF OBJECT_ID(N'dbo.ImportacionesRecetas', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.ImportacionesRecetas', N'IdInsumo') IS NULL
        ALTER TABLE dbo.ImportacionesRecetas ADD IdInsumo INT NULL;
    IF COL_LENGTH(N'dbo.ImportacionesRecetas', N'TipoVinculo') IS NULL
        ALTER TABLE dbo.ImportacionesRecetas ADD TipoVinculo VARCHAR(20) NULL;
    IF COL_LENGTH(N'dbo.ImportacionesRecetas', N'IdRubro') IS NULL
        ALTER TABLE dbo.ImportacionesRecetas ADD IdRubro INT NULL;
END
GO

IF OBJECT_ID(N'dbo.ImportacionesRecetas', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Insumos', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ImportacionesRecetas_Insumos')
AND NOT EXISTS (
    SELECT 1
    FROM dbo.ImportacionesRecetas r
    LEFT JOIN dbo.Insumos i ON i.Id = r.IdInsumo
    WHERE r.IdInsumo IS NOT NULL AND i.Id IS NULL)
    ALTER TABLE dbo.ImportacionesRecetas WITH CHECK
        ADD CONSTRAINT FK_ImportacionesRecetas_Insumos
        FOREIGN KEY (IdInsumo) REFERENCES dbo.Insumos (Id);
GO

IF OBJECT_ID(N'dbo.ImportacionesRecetas', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Rubros', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_ImportacionesRecetas_Rubros')
AND NOT EXISTS (
    SELECT 1
    FROM dbo.ImportacionesRecetas r
    LEFT JOIN dbo.Rubros c ON c.Id = r.IdRubro
    WHERE r.IdRubro IS NOT NULL AND c.Id IS NULL)
    ALTER TABLE dbo.ImportacionesRecetas WITH CHECK
        ADD CONSTRAINT FK_ImportacionesRecetas_Rubros
        FOREIGN KEY (IdRubro) REFERENCES dbo.Rubros (Id);
GO

IF OBJECT_ID(N'dbo.ImportacionesRecetas', N'U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.ImportacionesRecetas')
      AND name = N'IX_ImportacionesRecetas_IdInsumo')
    CREATE INDEX IX_ImportacionesRecetas_IdInsumo
        ON dbo.ImportacionesRecetas (IdInsumo)
        WHERE IdInsumo IS NOT NULL;
GO

IF OBJECT_ID(N'dbo.ImportacionesRecetas', N'U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.ImportacionesRecetas')
      AND name = N'IX_ImportacionesRecetas_IdRubro')
    CREATE INDEX IX_ImportacionesRecetas_IdRubro
        ON dbo.ImportacionesRecetas (IdRubro)
        WHERE IdRubro IS NOT NULL;
GO

/* ───────────────────── 2. Importaciones transaccionales ───────────────────── */

IF OBJECT_ID(N'dbo.VentasImportaciones', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.VentasImportaciones (
        Id                  INT IDENTITY(1,1) NOT NULL
                            CONSTRAINT PK_VentasImportacionesTransaccionales PRIMARY KEY,
        Lote                UNIQUEIDENTIFIER NOT NULL
                            CONSTRAINT DF_VentasImportaciones_Lote DEFAULT NEWSEQUENTIALID(),
        IdLocal             INT NOT NULL,
        IdUnidadNegocio     INT NULL,
        NombreArchivo       NVARCHAR(260) NOT NULL,
        HashSHA256          CHAR(64) NOT NULL,
        Formato             VARCHAR(30) NOT NULL,
        TipoFuente          VARCHAR(30) NULL,
        HojaOrigen          NVARCHAR(128) NULL,
        Estado              VARCHAR(30) NOT NULL,
        PeriodoDesde        DATE NOT NULL,
        PeriodoHasta        DATE NOT NULL,
        Moneda              CHAR(3) NOT NULL
                            CONSTRAINT DF_VentasImportaciones_Moneda DEFAULT ('ARS'),
        FechaGeneracion     DATETIME2(0) NULL,
        FechaImportacion    DATETIME2(0) NOT NULL
                            CONSTRAINT DF_VentasImportaciones_Fecha DEFAULT (SYSDATETIME()),
        CantidadRegistros   INT NOT NULL
                            CONSTRAINT DF_VentasImportaciones_Cantidad DEFAULT (0),
        TotalDeclarado      DECIMAL(18, 2) NULL,
        TotalCalculado      DECIMAL(18, 2) NOT NULL
                            CONSTRAINT DF_VentasImportaciones_Total DEFAULT (0),
        IdUsuario           INT NULL,
        CONSTRAINT CK_VentasImportaciones_TipoFuente
            CHECK (TipoFuente IS NULL OR TipoFuente IN ('FuenteDetalle', 'FuenteConsolidada')),
        CONSTRAINT CK_VentasImportaciones_Periodo
            CHECK (PeriodoHasta >= PeriodoDesde),
        CONSTRAINT CK_VentasImportaciones_Cantidad
            CHECK (CantidadRegistros >= 0)
    );
END
GO

IF OBJECT_ID(N'dbo.VentasOperaciones', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.VentasOperaciones (
        Id                  BIGINT IDENTITY(1,1) NOT NULL
                            CONSTRAINT PK_VentasOperaciones PRIMARY KEY,
        IdImportacion       INT NOT NULL,
        IdLocal             INT NOT NULL,
        IdVenta             NVARCHAR(60) NOT NULL,
        NumeroFilaOrigen    INT NULL,
        TurnoId             NVARCHAR(60) NULL,
        Turno               NVARCHAR(80) NULL,
        Fecha               DATETIME2(0) NOT NULL,
        FechaNegocio        DATE NOT NULL,
        FechaFiscal         DATE NULL,
        FechaEntrega        DATETIME2(0) NULL,
        PuntoDeVenta        NVARCHAR(60) NULL,
        TipoDocumento       VARCHAR(30) NULL,
        NumeroDocumento     NVARCHAR(60) NULL,
        RazonSocial         NVARCHAR(200) NULL,
        TipoComprobante     NVARCHAR(80) NULL,
        NroComp             NVARCHAR(80) NULL,
        CAE                 NVARCHAR(60) NULL,
        Anular              NVARCHAR(30) NULL,
        Identificador       NVARCHAR(100) NULL,
        Mesa                NVARCHAR(60) NULL,
        Concepto            NVARCHAR(250) NULL,
        Cubiertos           INT NULL,
        Mozo                NVARCHAR(160) NULL,
        Canal               NVARCHAR(80) NULL,
        IdCliente           NVARCHAR(60) NULL,
        ClienteNombre       NVARCHAR(160) NULL,
        IdMozo              NVARCHAR(60) NULL,
        MozoNombre          NVARCHAR(160) NULL,
        Subtotal            DECIMAL(18, 2) NOT NULL,
        Descuento           DECIMAL(18, 2) NOT NULL
                            CONSTRAINT DF_VentasOperaciones_Descuento DEFAULT (0),
        Recargo             DECIMAL(18, 2) NOT NULL
                            CONSTRAINT DF_VentasOperaciones_Recargo DEFAULT (0),
        Impuestos           DECIMAL(18, 2) NOT NULL
                            CONSTRAINT DF_VentasOperaciones_Impuestos DEFAULT (0),
        Total               DECIMAL(18, 2) NOT NULL,
        TotalOrigen         DECIMAL(18, 2) NULL,
        FormaPagoOriginal   NVARCHAR(160) NULL,
        ImporteCobrado      DECIMAL(18, 2) NULL,
        TarjetaVip          NVARCHAR(80) NULL,
        Anulada             BIT NOT NULL
                            CONSTRAINT DF_VentasOperaciones_Anulada DEFAULT (0),
        FechaAnulacion      DATETIME2(0) NULL,
        MotivoAnulacion     NVARCHAR(250) NULL
    );
END
GO

IF OBJECT_ID(N'dbo.VentasMediosPagoDetectados', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.VentasMediosPagoDetectados (
        Id                  INT IDENTITY(1,1) NOT NULL
                            CONSTRAINT PK_VentasMediosPagoDetectados PRIMARY KEY,
        CodigoOrigen        NVARCHAR(60) NULL,
        NombreOrigen        NVARCHAR(120) NOT NULL,
        NombreNormalizado   NVARCHAR(120) NOT NULL,
        IdMedioPago         INT NULL,
        Activo              BIT NOT NULL
                            CONSTRAINT DF_VentasMediosPagoDetectados_Activo DEFAULT (1),
        FechaDeteccion      DATETIME2(0) NOT NULL
                            CONSTRAINT DF_VentasMediosPagoDetectados_Fecha DEFAULT (SYSDATETIME())
    );
END
GO

IF OBJECT_ID(N'dbo.VentasPagos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.VentasPagos (
        Id                  BIGINT IDENTITY(1,1) NOT NULL
                            CONSTRAINT PK_VentasPagos PRIMARY KEY,
        IdOperacion         BIGINT NOT NULL,
        IdMedioDetectado    INT NULL,
        IdPago              NVARCHAR(60) NULL,
        Importe             DECIMAL(18, 2) NOT NULL,
        Moneda              CHAR(3) NOT NULL
                            CONSTRAINT DF_VentasPagos_Moneda DEFAULT ('ARS'),
        Referencia          NVARCHAR(120) NULL
    );
END
GO

IF OBJECT_ID(N'dbo.VentasSnapshotsDiarios', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.VentasSnapshotsDiarios (
        Id                  BIGINT IDENTITY(1,1) NOT NULL
                            CONSTRAINT PK_VentasSnapshotsDiarios PRIMARY KEY,
        IdImportacion       INT NOT NULL,
        IdLocal             INT NOT NULL,
        Fecha               DATE NOT NULL,
        CantidadOperaciones INT NOT NULL,
        CantidadAnuladas    INT NOT NULL,
        VentaBruta          DECIMAL(18, 2) NOT NULL,
        NotaCredito         DECIMAL(18, 2) NULL,
        Descuentos          DECIMAL(18, 2) NOT NULL,
        Impuestos           DECIMAL(18, 2) NOT NULL,
        VentaNeta           DECIMAL(18, 2) NOT NULL,
        VentaFueraSalonDia  DECIMAL(18, 2) NULL,
        VentaFueraSalonNoche DECIMAL(18, 2) NULL,
        VentaFueraSalonTotal DECIMAL(18, 2) NULL,
        VentaSalonDia       DECIMAL(18, 2) NULL,
        VentaSalonNoche     DECIMAL(18, 2) NULL,
        VentaSalonTotal     DECIMAL(18, 2) NULL,
        PedidosRetiro       INT NULL,
        PedidosDomicilio    INT NULL,
        PedidosYa           INT NULL,
        PedidosTotal        INT NULL,
        Cubiertos           INT NULL,
        SushiGift           DECIMAL(18, 2) NULL,
        ValorizacionSushiGift DECIMAL(18, 2) NULL,
        CierreZBruto        DECIMAL(18, 2) NULL,
        CierreZNotas        DECIMAL(18, 2) NULL,
        CierreZNeto         DECIMAL(18, 2) NULL,
        PorcentajeZ         DECIMAL(9, 4) NULL,
        Anio                INT NULL,
        Mes                 INT NULL,
        DiaSemana           NVARCHAR(20) NULL,
        EstadoCompletitud   VARCHAR(30) NULL,
        HojaOrigen          NVARCHAR(128) NULL,
        NumeroFilaOrigen    INT NULL,
        TotalCobrado        DECIMAL(18, 2) NOT NULL,
        FechaCalculado      DATETIME2(0) NOT NULL
                            CONSTRAINT DF_VentasSnapshotsDiarios_Fecha DEFAULT (SYSDATETIME()),
        CONSTRAINT CK_VentasSnapshotsDiarios_Cantidades
            CHECK (CantidadOperaciones >= 0 AND CantidadAnuladas >= 0)
    );
END
GO

IF OBJECT_ID(N'dbo.VentasAjustes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.VentasAjustes (
        Id                  BIGINT IDENTITY(1,1) NOT NULL
                            CONSTRAINT PK_VentasAjustes PRIMARY KEY,
        IdOperacion         BIGINT NULL,
        IdImportacion       INT NULL,
        IdLocal             INT NOT NULL,
        Fecha               DATE NOT NULL,
        IdVentaOrigen       NVARCHAR(60) NULL,
        NumeroFilaOrigen    INT NULL,
        ValorOriginal       DECIMAL(18, 2) NULL,
        ValorCobrado        DECIMAL(18, 2) NULL,
        Diferencia          DECIMAL(18, 2) NULL,
        Categoria           VARCHAR(40) NULL,
        Porcentaje          DECIMAL(9, 4) NULL,
        Regla               NVARCHAR(250) NULL,
        Estado              VARCHAR(20) NULL,
        Tipo                VARCHAR(30) NOT NULL,
        Importe             DECIMAL(18, 2) NOT NULL,
        Motivo              NVARCHAR(300) NOT NULL,
        DatosOrigen         NVARCHAR(MAX) NULL,
        IdUsuario           INT NULL,
        FechaRegistra       DATETIME2(0) NOT NULL
                            CONSTRAINT DF_VentasAjustes_Fecha DEFAULT (SYSDATETIME()),
        CONSTRAINT CK_VentasAjustes_Estado
            CHECK (Estado IS NULL OR Estado IN ('REVISAR', 'CLASIFICADO'))
    );
END
GO

IF OBJECT_ID(N'dbo.VentasIncidencias', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.VentasIncidencias (
        Id                  BIGINT IDENTITY(1,1) NOT NULL
                            CONSTRAINT PK_VentasIncidencias PRIMARY KEY,
        IdImportacion       INT NULL,
        IdOperacion         BIGINT NULL,
        Tipo                VARCHAR(40) NOT NULL,
        Severidad           VARCHAR(20) NOT NULL,
        Estado              VARCHAR(20) NOT NULL,
        Codigo              VARCHAR(50) NULL,
        Descripcion         NVARCHAR(500) NOT NULL,
        Datos               NVARCHAR(MAX) NULL,
        FechaRegistra       DATETIME2(0) NOT NULL
                            CONSTRAINT DF_VentasIncidencias_Fecha DEFAULT (SYSDATETIME()),
        FechaResuelve       DATETIME2(0) NULL,
        IdUsuarioResuelve   INT NULL
    );
END
GO

IF OBJECT_ID(N'dbo.VentasConciliaciones', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.VentasConciliaciones (
        Id                  INT IDENTITY(1,1) NOT NULL
                            CONSTRAINT PK_VentasConciliaciones PRIMARY KEY,
        IdImportacionDetalle INT NULL,
        IdImportacionSnapshot INT NULL,
        IdLocal             INT NOT NULL,
        PeriodoDesde        DATE NOT NULL,
        PeriodoHasta        DATE NOT NULL,
        Estado              VARCHAR(20) NOT NULL,
        TotalOperaciones    DECIMAL(18, 2) NOT NULL,
        TotalPagos          DECIMAL(18, 2) NOT NULL,
        TotalAjustes        DECIMAL(18, 2) NOT NULL,
        Diferencia          DECIMAL(18, 2) NOT NULL,
        TotalDetalle        DECIMAL(18, 2) NULL,
        TotalSnapshot       DECIMAL(18, 2) NULL,
        TotalCierreZ        DECIMAL(18, 2) NULL,
        DiferenciaDetalleSnapshot DECIMAL(18, 2) NULL,
        DiferenciaSnapshotZ DECIMAL(18, 2) NULL,
        DiferenciaDetalleZ  DECIMAL(18, 2) NULL,
        Observaciones       NVARCHAR(500) NULL,
        FechaRegistra       DATETIME2(0) NOT NULL
                            CONSTRAINT DF_VentasConciliaciones_Fecha DEFAULT (SYSDATETIME()),
        FechaCierre         DATETIME2(0) NULL,
        IdUsuario           INT NULL,
        CONSTRAINT CK_VentasConciliaciones_Periodo
            CHECK (PeriodoHasta >= PeriodoDesde)
    );
END
GO

/* Las tablas pueden haber sido creadas por una ejecución anterior de 026.
   Toda ampliación posterior se aplica columna por columna. */

IF OBJECT_ID(N'dbo.VentasImportaciones', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.VentasImportaciones', N'TipoFuente') IS NULL
        ALTER TABLE dbo.VentasImportaciones ADD TipoFuente VARCHAR(30) NULL;
    IF COL_LENGTH(N'dbo.VentasImportaciones', N'HojaOrigen') IS NULL
        ALTER TABLE dbo.VentasImportaciones ADD HojaOrigen NVARCHAR(128) NULL;
END
GO

IF OBJECT_ID(N'dbo.VentasOperaciones', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'NumeroFilaOrigen') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD NumeroFilaOrigen INT NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'TurnoId') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD TurnoId NVARCHAR(60) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'Turno') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD Turno NVARCHAR(80) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'FechaFiscal') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD FechaFiscal DATE NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'FechaEntrega') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD FechaEntrega DATETIME2(0) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'PuntoDeVenta') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD PuntoDeVenta NVARCHAR(60) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'RazonSocial') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD RazonSocial NVARCHAR(200) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'TipoComprobante') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD TipoComprobante NVARCHAR(80) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'NroComp') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD NroComp NVARCHAR(80) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'CAE') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD CAE NVARCHAR(60) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'Anular') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD Anular NVARCHAR(30) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'Identificador') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD Identificador NVARCHAR(100) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'Mesa') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD Mesa NVARCHAR(60) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'Concepto') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD Concepto NVARCHAR(250) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'Cubiertos') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD Cubiertos INT NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'Mozo') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD Mozo NVARCHAR(160) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'TotalOrigen') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD TotalOrigen DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'FormaPagoOriginal') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD FormaPagoOriginal NVARCHAR(160) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'ImporteCobrado') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD ImporteCobrado DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasOperaciones', N'TarjetaVip') IS NULL
        ALTER TABLE dbo.VentasOperaciones ADD TarjetaVip NVARCHAR(80) NULL;
END
GO

IF OBJECT_ID(N'dbo.VentasSnapshotsDiarios', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'IdImportacion') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD IdImportacion INT NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'NotaCredito') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD NotaCredito DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'VentaFueraSalonDia') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD VentaFueraSalonDia DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'VentaFueraSalonNoche') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD VentaFueraSalonNoche DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'VentaFueraSalonTotal') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD VentaFueraSalonTotal DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'VentaSalonDia') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD VentaSalonDia DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'VentaSalonNoche') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD VentaSalonNoche DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'VentaSalonTotal') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD VentaSalonTotal DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'PedidosRetiro') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD PedidosRetiro INT NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'PedidosDomicilio') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD PedidosDomicilio INT NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'PedidosYa') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD PedidosYa INT NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'PedidosTotal') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD PedidosTotal INT NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'Cubiertos') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD Cubiertos INT NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'SushiGift') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD SushiGift DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'ValorizacionSushiGift') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD ValorizacionSushiGift DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'CierreZBruto') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD CierreZBruto DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'CierreZNotas') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD CierreZNotas DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'CierreZNeto') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD CierreZNeto DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'PorcentajeZ') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD PorcentajeZ DECIMAL(9, 4) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'Anio') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD Anio INT NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'Mes') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD Mes INT NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'DiaSemana') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD DiaSemana NVARCHAR(20) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'EstadoCompletitud') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD EstadoCompletitud VARCHAR(30) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'HojaOrigen') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD HojaOrigen NVARCHAR(128) NULL;
    IF COL_LENGTH(N'dbo.VentasSnapshotsDiarios', N'NumeroFilaOrigen') IS NULL
        ALTER TABLE dbo.VentasSnapshotsDiarios ADD NumeroFilaOrigen INT NULL;
END
GO

IF OBJECT_ID(N'dbo.VentasAjustes', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.VentasAjustes', N'IdImportacion') IS NULL
        ALTER TABLE dbo.VentasAjustes ADD IdImportacion INT NULL;
    IF COL_LENGTH(N'dbo.VentasAjustes', N'IdVentaOrigen') IS NULL
        ALTER TABLE dbo.VentasAjustes ADD IdVentaOrigen NVARCHAR(60) NULL;
    IF COL_LENGTH(N'dbo.VentasAjustes', N'NumeroFilaOrigen') IS NULL
        ALTER TABLE dbo.VentasAjustes ADD NumeroFilaOrigen INT NULL;
    IF COL_LENGTH(N'dbo.VentasAjustes', N'ValorOriginal') IS NULL
        ALTER TABLE dbo.VentasAjustes ADD ValorOriginal DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasAjustes', N'ValorCobrado') IS NULL
        ALTER TABLE dbo.VentasAjustes ADD ValorCobrado DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasAjustes', N'Diferencia') IS NULL
        ALTER TABLE dbo.VentasAjustes ADD Diferencia DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasAjustes', N'Categoria') IS NULL
        ALTER TABLE dbo.VentasAjustes ADD Categoria VARCHAR(40) NULL;
    IF COL_LENGTH(N'dbo.VentasAjustes', N'Porcentaje') IS NULL
        ALTER TABLE dbo.VentasAjustes ADD Porcentaje DECIMAL(9, 4) NULL;
    IF COL_LENGTH(N'dbo.VentasAjustes', N'Regla') IS NULL
        ALTER TABLE dbo.VentasAjustes ADD Regla NVARCHAR(250) NULL;
    IF COL_LENGTH(N'dbo.VentasAjustes', N'Estado') IS NULL
        ALTER TABLE dbo.VentasAjustes ADD Estado VARCHAR(20) NULL;
    IF COL_LENGTH(N'dbo.VentasAjustes', N'DatosOrigen') IS NULL
        ALTER TABLE dbo.VentasAjustes ADD DatosOrigen NVARCHAR(MAX) NULL;
END
GO

IF OBJECT_ID(N'dbo.VentasConciliaciones', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.VentasConciliaciones', N'IdImportacionDetalle') IS NULL
        ALTER TABLE dbo.VentasConciliaciones ADD IdImportacionDetalle INT NULL;
    IF COL_LENGTH(N'dbo.VentasConciliaciones', N'IdImportacionSnapshot') IS NULL
        ALTER TABLE dbo.VentasConciliaciones ADD IdImportacionSnapshot INT NULL;
    IF COL_LENGTH(N'dbo.VentasConciliaciones', N'TotalDetalle') IS NULL
        ALTER TABLE dbo.VentasConciliaciones ADD TotalDetalle DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasConciliaciones', N'TotalSnapshot') IS NULL
        ALTER TABLE dbo.VentasConciliaciones ADD TotalSnapshot DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasConciliaciones', N'TotalCierreZ') IS NULL
        ALTER TABLE dbo.VentasConciliaciones ADD TotalCierreZ DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasConciliaciones', N'DiferenciaDetalleSnapshot') IS NULL
        ALTER TABLE dbo.VentasConciliaciones ADD DiferenciaDetalleSnapshot DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasConciliaciones', N'DiferenciaSnapshotZ') IS NULL
        ALTER TABLE dbo.VentasConciliaciones ADD DiferenciaSnapshotZ DECIMAL(18, 2) NULL;
    IF COL_LENGTH(N'dbo.VentasConciliaciones', N'DiferenciaDetalleZ') IS NULL
        ALTER TABLE dbo.VentasConciliaciones ADD DiferenciaDetalleZ DECIMAL(18, 2) NULL;
END
GO

IF OBJECT_ID(N'dbo.VentasPagos', N'U') IS NOT NULL
AND EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.VentasPagos')
      AND name = N'CK_VentasPagos_Importe')
    ALTER TABLE dbo.VentasPagos DROP CONSTRAINT CK_VentasPagos_Importe;
GO

IF OBJECT_ID(N'dbo.VentasImportaciones', N'U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.VentasImportaciones')
      AND name = N'CK_VentasImportaciones_TipoFuente')
AND NOT EXISTS (
    SELECT 1 FROM dbo.VentasImportaciones
    WHERE TipoFuente IS NOT NULL
      AND TipoFuente NOT IN ('FuenteDetalle', 'FuenteConsolidada'))
    ALTER TABLE dbo.VentasImportaciones WITH CHECK
        ADD CONSTRAINT CK_VentasImportaciones_TipoFuente
        CHECK (TipoFuente IS NULL OR TipoFuente IN ('FuenteDetalle', 'FuenteConsolidada'));
GO

IF OBJECT_ID(N'dbo.VentasAjustes', N'U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.VentasAjustes')
      AND name = N'CK_VentasAjustes_Estado')
AND NOT EXISTS (
    SELECT 1 FROM dbo.VentasAjustes
    WHERE Estado IS NOT NULL
      AND Estado NOT IN ('REVISAR', 'CLASIFICADO'))
    ALTER TABLE dbo.VentasAjustes WITH CHECK
        ADD CONSTRAINT CK_VentasAjustes_Estado
        CHECK (Estado IS NULL OR Estado IN ('REVISAR', 'CLASIFICADO'));
GO

/* ───────────────────── 3. Índices transaccionales ───────────────────── */

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasImportaciones') AND name = N'UX_VentasImportaciones_Lote')
    CREATE UNIQUE INDEX UX_VentasImportaciones_Lote ON dbo.VentasImportaciones (Lote);
IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasImportaciones') AND name = N'UX_VentasImportaciones_Local_Hash')
    DROP INDEX UX_VentasImportaciones_Local_Hash ON dbo.VentasImportaciones;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasImportaciones') AND name = N'UX_VentasImportaciones_Local_Fuente_Hash')
    CREATE UNIQUE INDEX UX_VentasImportaciones_Local_Fuente_Hash
        ON dbo.VentasImportaciones (IdLocal, TipoFuente, HashSHA256);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasImportaciones') AND name = N'IX_VentasImportaciones_Periodo')
    CREATE INDEX IX_VentasImportaciones_Periodo ON dbo.VentasImportaciones (IdLocal, PeriodoDesde, PeriodoHasta);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasOperaciones') AND name = N'UX_VentasOperaciones_Local_IdVenta')
    CREATE UNIQUE INDEX UX_VentasOperaciones_Local_IdVenta ON dbo.VentasOperaciones (IdLocal, IdVenta);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasOperaciones') AND name = N'IX_VentasOperaciones_Importacion')
    CREATE INDEX IX_VentasOperaciones_Importacion ON dbo.VentasOperaciones (IdImportacion);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasOperaciones') AND name = N'IX_VentasOperaciones_Local_Fecha')
    CREATE INDEX IX_VentasOperaciones_Local_Fecha ON dbo.VentasOperaciones (IdLocal, FechaNegocio) INCLUDE (Total, Anulada);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasOperaciones') AND name = N'IX_VentasOperaciones_Cliente')
    CREATE INDEX IX_VentasOperaciones_Cliente ON dbo.VentasOperaciones (IdLocal, IdCliente) WHERE IdCliente IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasOperaciones') AND name = N'IX_VentasOperaciones_Mozo')
    CREATE INDEX IX_VentasOperaciones_Mozo ON dbo.VentasOperaciones (IdLocal, IdMozo) WHERE IdMozo IS NOT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasMediosPagoDetectados') AND name = N'UX_VentasMediosPagoDetectados_Origen')
    CREATE UNIQUE INDEX UX_VentasMediosPagoDetectados_Origen
        ON dbo.VentasMediosPagoDetectados (NombreNormalizado, CodigoOrigen);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasPagos') AND name = N'IX_VentasPagos_Operacion')
    CREATE INDEX IX_VentasPagos_Operacion ON dbo.VentasPagos (IdOperacion);

/* Los snapshots persistidos pertenecen exclusivamente a FuenteConsolidada.
   Las filas derivadas históricas se eliminan; el fallback se calcula en consulta. */
DELETE s
FROM dbo.VentasSnapshotsDiarios s
LEFT JOIN dbo.VentasImportaciones i ON i.Id = s.IdImportacion
WHERE i.Id IS NULL OR i.TipoFuente <> 'FuenteConsolidada';

IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.VentasSnapshotsDiarios')
      AND name = N'IdImportacion' AND is_nullable = 1)
    ALTER TABLE dbo.VentasSnapshotsDiarios ALTER COLUMN IdImportacion INT NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasSnapshotsDiarios') AND name = N'UX_VentasSnapshotsDiarios_Local_Fecha')
    CREATE UNIQUE INDEX UX_VentasSnapshotsDiarios_Local_Fecha ON dbo.VentasSnapshotsDiarios (IdLocal, Fecha);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasSnapshotsDiarios') AND name = N'IX_VentasSnapshotsDiarios_Importacion')
    CREATE INDEX IX_VentasSnapshotsDiarios_Importacion ON dbo.VentasSnapshotsDiarios (IdImportacion) WHERE IdImportacion IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasAjustes') AND name = N'IX_VentasAjustes_Local_Fecha')
    CREATE INDEX IX_VentasAjustes_Local_Fecha ON dbo.VentasAjustes (IdLocal, Fecha);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasAjustes') AND name = N'IX_VentasAjustes_Importacion')
    CREATE INDEX IX_VentasAjustes_Importacion ON dbo.VentasAjustes (IdImportacion) WHERE IdImportacion IS NOT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasIncidencias') AND name = N'IX_VentasIncidencias_Estado')
    CREATE INDEX IX_VentasIncidencias_Estado ON dbo.VentasIncidencias (Estado, Severidad, FechaRegistra);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasConciliaciones') AND name = N'UX_VentasConciliaciones_Local_Periodo')
    CREATE UNIQUE INDEX UX_VentasConciliaciones_Local_Periodo ON dbo.VentasConciliaciones (IdLocal, PeriodoDesde, PeriodoHasta);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.VentasConciliaciones') AND name = N'IX_VentasConciliaciones_Importaciones')
    CREATE INDEX IX_VentasConciliaciones_Importaciones ON dbo.VentasConciliaciones (IdImportacionDetalle, IdImportacionSnapshot);
GO

/* ───────────────────── 4. FKs transaccionales ───────────────────── */

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasImportaciones_Locales')
    ALTER TABLE dbo.VentasImportaciones ADD CONSTRAINT FK_VentasImportaciones_Locales
        FOREIGN KEY (IdLocal) REFERENCES dbo.Locales (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasImportaciones_UnidadesNegocio')
    ALTER TABLE dbo.VentasImportaciones ADD CONSTRAINT FK_VentasImportaciones_UnidadesNegocio
        FOREIGN KEY (IdUnidadNegocio) REFERENCES dbo.Unidades_Negocio (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasImportaciones_Usuarios')
    ALTER TABLE dbo.VentasImportaciones ADD CONSTRAINT FK_VentasImportaciones_Usuarios
        FOREIGN KEY (IdUsuario) REFERENCES dbo.Usuarios (Id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasOperaciones_Importaciones')
    ALTER TABLE dbo.VentasOperaciones ADD CONSTRAINT FK_VentasOperaciones_Importaciones
        FOREIGN KEY (IdImportacion) REFERENCES dbo.VentasImportaciones (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasOperaciones_Locales')
    ALTER TABLE dbo.VentasOperaciones ADD CONSTRAINT FK_VentasOperaciones_Locales
        FOREIGN KEY (IdLocal) REFERENCES dbo.Locales (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasMediosPagoDetectados_MediosPago')
    ALTER TABLE dbo.VentasMediosPagoDetectados ADD CONSTRAINT FK_VentasMediosPagoDetectados_MediosPago
        FOREIGN KEY (IdMedioPago) REFERENCES dbo.MediosPago (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasPagos_Operaciones')
    ALTER TABLE dbo.VentasPagos ADD CONSTRAINT FK_VentasPagos_Operaciones
        FOREIGN KEY (IdOperacion) REFERENCES dbo.VentasOperaciones (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasPagos_MediosDetectados')
    ALTER TABLE dbo.VentasPagos ADD CONSTRAINT FK_VentasPagos_MediosDetectados
        FOREIGN KEY (IdMedioDetectado) REFERENCES dbo.VentasMediosPagoDetectados (Id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasSnapshotsDiarios_Locales')
    ALTER TABLE dbo.VentasSnapshotsDiarios ADD CONSTRAINT FK_VentasSnapshotsDiarios_Locales
        FOREIGN KEY (IdLocal) REFERENCES dbo.Locales (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasSnapshotsDiarios_Importaciones')
    ALTER TABLE dbo.VentasSnapshotsDiarios ADD CONSTRAINT FK_VentasSnapshotsDiarios_Importaciones
        FOREIGN KEY (IdImportacion) REFERENCES dbo.VentasImportaciones (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasAjustes_Operaciones')
    ALTER TABLE dbo.VentasAjustes ADD CONSTRAINT FK_VentasAjustes_Operaciones
        FOREIGN KEY (IdOperacion) REFERENCES dbo.VentasOperaciones (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasAjustes_Importaciones')
    ALTER TABLE dbo.VentasAjustes ADD CONSTRAINT FK_VentasAjustes_Importaciones
        FOREIGN KEY (IdImportacion) REFERENCES dbo.VentasImportaciones (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasAjustes_Locales')
    ALTER TABLE dbo.VentasAjustes ADD CONSTRAINT FK_VentasAjustes_Locales
        FOREIGN KEY (IdLocal) REFERENCES dbo.Locales (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasAjustes_Usuarios')
    ALTER TABLE dbo.VentasAjustes ADD CONSTRAINT FK_VentasAjustes_Usuarios
        FOREIGN KEY (IdUsuario) REFERENCES dbo.Usuarios (Id);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasIncidencias_Importaciones')
    ALTER TABLE dbo.VentasIncidencias ADD CONSTRAINT FK_VentasIncidencias_Importaciones
        FOREIGN KEY (IdImportacion) REFERENCES dbo.VentasImportaciones (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasIncidencias_Operaciones')
    ALTER TABLE dbo.VentasIncidencias ADD CONSTRAINT FK_VentasIncidencias_Operaciones
        FOREIGN KEY (IdOperacion) REFERENCES dbo.VentasOperaciones (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasIncidencias_UsuarioResuelve')
    ALTER TABLE dbo.VentasIncidencias ADD CONSTRAINT FK_VentasIncidencias_UsuarioResuelve
        FOREIGN KEY (IdUsuarioResuelve) REFERENCES dbo.Usuarios (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasConciliaciones_Locales')
    ALTER TABLE dbo.VentasConciliaciones ADD CONSTRAINT FK_VentasConciliaciones_Locales
        FOREIGN KEY (IdLocal) REFERENCES dbo.Locales (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasConciliaciones_ImportacionDetalle')
    ALTER TABLE dbo.VentasConciliaciones ADD CONSTRAINT FK_VentasConciliaciones_ImportacionDetalle
        FOREIGN KEY (IdImportacionDetalle) REFERENCES dbo.VentasImportaciones (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasConciliaciones_ImportacionSnapshot')
    ALTER TABLE dbo.VentasConciliaciones ADD CONSTRAINT FK_VentasConciliaciones_ImportacionSnapshot
        FOREIGN KEY (IdImportacionSnapshot) REFERENCES dbo.VentasImportaciones (Id);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_VentasConciliaciones_Usuarios')
    ALTER TABLE dbo.VentasConciliaciones ADD CONSTRAINT FK_VentasConciliaciones_Usuarios
        FOREIGN KEY (IdUsuario) REFERENCES dbo.Usuarios (Id);
GO

PRINT '026_Ventas_Ranking_Completo aplicado correctamente.';
GO
