/* ============================================================================
   028 — Adjuntos de factura (PDF / imágenes) en Compras.
   Tabla dbo.ComprasAdjuntos. Idempotente.
   Ejecutar sobre Sistema_KyoGroup.
   ============================================================================ */

SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.ComprasAdjuntos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ComprasAdjuntos
    (
        Id                INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ComprasAdjuntos PRIMARY KEY,
        IdCompra          INT NOT NULL,
        NombreOriginal    VARCHAR(260) NOT NULL,
        RutaRelativa      VARCHAR(500) NOT NULL,
        ContentType       VARCHAR(120) NOT NULL CONSTRAINT DF_ComprasAdjuntos_ContentType DEFAULT (''),
        TamanoBytes       BIGINT NOT NULL CONSTRAINT DF_ComprasAdjuntos_Tamano DEFAULT (0),
        IdUsuarioRegistra INT NOT NULL,
        FechaRegistra     DATETIME NOT NULL CONSTRAINT DF_ComprasAdjuntos_Fecha DEFAULT (GETDATE()),
        CONSTRAINT FK_ComprasAdjuntos_Compras
            FOREIGN KEY (IdCompra) REFERENCES dbo.Compras (Id),
        CONSTRAINT FK_ComprasAdjuntos_Usuario
            FOREIGN KEY (IdUsuarioRegistra) REFERENCES dbo.Usuarios (Id)
    );
END
GO

IF OBJECT_ID(N'dbo.ComprasAdjuntos', N'U') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_ComprasAdjuntos_Compra'
      AND object_id = OBJECT_ID(N'dbo.ComprasAdjuntos'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_ComprasAdjuntos_Compra
        ON dbo.ComprasAdjuntos (IdCompra);
END
GO
