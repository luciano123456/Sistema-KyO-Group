/* ============================================================================
   025 — Aplicación de pagos de proveedor a compras.
   Un pago puede cancelar una o varias compras, total o parcialmente.
   Idempotente. Ejecutar sobre Sistema_KyoGroup.
   ============================================================================ */

SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.ProveedoresPagosCompras', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ProveedoresPagosCompras (
        Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ProveedoresPagosCompras PRIMARY KEY,
        IdPago    INT NOT NULL,
        IdCompra  INT NOT NULL,
        Importe   DECIMAL(18, 2) NOT NULL,
        CONSTRAINT FK_ProveedoresPagosCompras_Pago
            FOREIGN KEY (IdPago) REFERENCES dbo.ProveedoresPagos (Id),
        CONSTRAINT FK_ProveedoresPagosCompras_Compra
            FOREIGN KEY (IdCompra) REFERENCES dbo.Compras (Id),
        CONSTRAINT CK_ProveedoresPagosCompras_Importe CHECK (Importe > 0)
    );
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_ProveedoresPagosCompras_Compra'
      AND object_id = OBJECT_ID(N'dbo.ProveedoresPagosCompras'))
    CREATE INDEX IX_ProveedoresPagosCompras_Compra
        ON dbo.ProveedoresPagosCompras (IdCompra);
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_ProveedoresPagosCompras_Pago'
      AND object_id = OBJECT_ID(N'dbo.ProveedoresPagosCompras'))
    CREATE INDEX IX_ProveedoresPagosCompras_Pago
        ON dbo.ProveedoresPagosCompras (IdPago);
GO
