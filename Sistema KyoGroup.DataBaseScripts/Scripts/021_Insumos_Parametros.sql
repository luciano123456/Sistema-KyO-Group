/* ============================================================================
   021 — Parámetros de insumos (hoja PARAMETROS de la lista de precios).
   Orden, tipo, activo, códigos, stock dely/salón e IVA.
   La presentación sigue en Insumos_Ficha. El rubro sigue siendo
   Insumos_Categorias (no se crea otra tabla ni se apunta a Rubros de ventas).
   Idempotente. No inserta insumos.
   ============================================================================ */

SET NOCOUNT ON;
GO

IF COL_LENGTH('dbo.Insumos', 'Orden') IS NULL
    ALTER TABLE dbo.Insumos ADD Orden INT NULL;
GO

IF COL_LENGTH('dbo.Insumos', 'Tipo') IS NULL
    ALTER TABLE dbo.Insumos ADD Tipo VARCHAR(30) NULL;
GO

IF COL_LENGTH('dbo.Insumos', 'Activo') IS NULL
    ALTER TABLE dbo.Insumos ADD Activo BIT NOT NULL
        CONSTRAINT DF_Insumos_Activo DEFAULT (1);
GO

IF COL_LENGTH('dbo.Insumos', 'CodRubro') IS NULL
    ALTER TABLE dbo.Insumos ADD CodRubro VARCHAR(20) NULL;
GO

IF COL_LENGTH('dbo.Insumos', 'CodProducto') IS NULL
    ALTER TABLE dbo.Insumos ADD CodProducto VARCHAR(40) NULL;
GO

IF COL_LENGTH('dbo.Insumos', 'StockDely') IS NULL
    ALTER TABLE dbo.Insumos ADD StockDely BIT NULL;
GO

IF COL_LENGTH('dbo.Insumos', 'StockSalon') IS NULL
    ALTER TABLE dbo.Insumos ADD StockSalon BIT NULL;
GO

IF COL_LENGTH('dbo.Insumos', 'IvaPorc') IS NULL
    ALTER TABLE dbo.Insumos ADD IvaPorc DECIMAL(9, 4) NULL;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_Insumos_Orden' AND object_id = OBJECT_ID('dbo.Insumos')
)
    CREATE INDEX IX_Insumos_Orden ON dbo.Insumos (Orden, Descripcion);
GO

PRINT '021_Insumos_Parametros aplicado.';
GO
