/* ============================================================================
   010 — Stock: saldos por local y movimientos (compras, ventas, ajustes,
          transferencias entre locales)

   Espeja el esquema de Stock (saldos por local y movimientos).
   Todo el script es idempotente: se puede correr varias veces.

   Base: Sistema_KyoGroup
   ============================================================================ */

SET NOCOUNT ON;
GO

/* ─────────────────────────── 1. StockSaldos ─────────────────────────── */

IF OBJECT_ID('dbo.StockSaldos', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.StockSaldos (
        Id             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_StockSaldos PRIMARY KEY,
        TipoItem       VARCHAR(20) NOT NULL,
        IdItem         INT NOT NULL,
        IdLocal        INT NOT NULL CONSTRAINT DF_StockSaldos_IdLocal DEFAULT (0),
        StockActual    DECIMAL(18, 4) NOT NULL CONSTRAINT DF_StockSaldos_Stock DEFAULT (0),
        StockMinimo    DECIMAL(18, 4) NOT NULL CONSTRAINT DF_StockSaldos_Minimo DEFAULT (0),
        FechaActualiza DATETIME NOT NULL CONSTRAINT DF_StockSaldos_Fecha DEFAULT (GETDATE())
    );
END
GO

IF OBJECT_ID('dbo.StockSaldos', 'U') IS NOT NULL
AND COL_LENGTH('dbo.StockSaldos', 'IdLocal') IS NULL
BEGIN
    ALTER TABLE dbo.StockSaldos ADD IdLocal INT NOT NULL
        CONSTRAINT DF_StockSaldos_IdLocal DEFAULT (0);
END
GO

IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'UQ_StockSaldos_Item' AND object_id = OBJECT_ID('dbo.StockSaldos')
)
    DROP INDEX UQ_StockSaldos_Item ON dbo.StockSaldos;
GO

IF EXISTS (
    SELECT 1 FROM sys.key_constraints
    WHERE name = 'UQ_StockSaldos_Item' AND parent_object_id = OBJECT_ID('dbo.StockSaldos')
)
    ALTER TABLE dbo.StockSaldos DROP CONSTRAINT UQ_StockSaldos_Item;
GO

IF OBJECT_ID('dbo.StockSaldos', 'U') IS NOT NULL
AND COL_LENGTH('dbo.StockSaldos', 'IdLocal') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'UQ_StockSaldos_ItemLocal' AND object_id = OBJECT_ID('dbo.StockSaldos')
)
    CREATE UNIQUE INDEX UQ_StockSaldos_ItemLocal
        ON dbo.StockSaldos (TipoItem, IdItem, IdLocal);
GO

/* ───────────────────────── 2. StockMovimientos ──────────────────────── */

IF OBJECT_ID('dbo.StockMovimientos', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.StockMovimientos (
        Id                INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_StockMovimientos PRIMARY KEY,
        TipoItem          VARCHAR(20) NOT NULL,
        IdItem            INT NOT NULL,
        Fecha             DATETIME NOT NULL,
        Cantidad          DECIMAL(18, 4) NOT NULL,
        StockResultante   DECIMAL(18, 4) NOT NULL,
        TipoMov           VARCHAR(20) NOT NULL,
        Origen            VARCHAR(20) NULL,
        IdOrigen          INT NULL,
        IdLocal           INT NULL,
        IdUnidadNegocio   INT NULL,
        Concepto          VARCHAR(250) NOT NULL CONSTRAINT DF_StockMov_Concepto DEFAULT (''),
        Anulado           BIT NOT NULL CONSTRAINT DF_StockMov_Anulado DEFAULT (0),
        IdUsuarioRegistra INT NOT NULL,
        FechaRegistra     DATETIME NOT NULL CONSTRAINT DF_StockMov_FechaReg DEFAULT (GETDATE())
    );
END
GO

IF OBJECT_ID('dbo.StockMovimientos', 'U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_StockMov_ItemFecha' AND object_id = OBJECT_ID('dbo.StockMovimientos')
)
    CREATE INDEX IX_StockMov_ItemFecha
        ON dbo.StockMovimientos (TipoItem, IdItem, Fecha);
GO

IF OBJECT_ID('dbo.StockMovimientos', 'U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_StockMov_Origen' AND object_id = OBJECT_ID('dbo.StockMovimientos')
)
    CREATE INDEX IX_StockMov_Origen
        ON dbo.StockMovimientos (Origen, IdOrigen, Anulado);
GO

PRINT '010_Stock aplicado correctamente.';
GO
