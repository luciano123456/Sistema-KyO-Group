/* ============================================================================
   027 — Datos de factura en Compras (relación con Cuenta Corriente).
   TipoFactura + NroFactura en dbo.Compras. Idempotente.
   Ejecutar sobre Sistema_KyoGroup.
   ============================================================================ */

SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.Compras', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'dbo.Compras', N'TipoFactura') IS NULL
        ALTER TABLE dbo.Compras ADD TipoFactura VARCHAR(40) NULL;

    IF COL_LENGTH(N'dbo.Compras', N'NroFactura') IS NULL
        ALTER TABLE dbo.Compras ADD NroFactura VARCHAR(50) NULL;
END
GO

IF OBJECT_ID(N'dbo.Compras', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.Compras', N'NroFactura') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Compras_Proveedor_NroFactura'
      AND object_id = OBJECT_ID(N'dbo.Compras'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_Compras_Proveedor_NroFactura
        ON dbo.Compras (IdProveedor, NroFactura)
        WHERE NroFactura IS NOT NULL AND NroFactura <> '';
END
GO
