/* ============================================================================
   029 — Pedidos: cantidad pedida por el local + motivo de ajuste de Compras.
   Estados de circuito: SolicitudLocal / RevisionCompras.
   Idempotente. Ejecutar sobre Sistema_KyoGroup después de 017.
   ============================================================================ */

SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.PedidosLineas', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.PedidosLineas', N'CantidadPedidoLocal') IS NULL
BEGIN
    ALTER TABLE dbo.PedidosLineas
        ADD CantidadPedidoLocal DECIMAL(18, 6) NULL;
END
GO

IF OBJECT_ID(N'dbo.PedidosLineas', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.PedidosLineas', N'MotivoAjuste') IS NULL
BEGIN
    ALTER TABLE dbo.PedidosLineas
        ADD MotivoAjuste NVARCHAR(300) NULL;
END
GO

IF OBJECT_ID(N'dbo.PedidosEstados', N'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.PedidosEstados WHERE Nombre = N'SolicitudLocal')
        INSERT INTO dbo.PedidosEstados (Nombre) VALUES (N'SolicitudLocal');

    IF NOT EXISTS (SELECT 1 FROM dbo.PedidosEstados WHERE Nombre = N'RevisionCompras')
        INSERT INTO dbo.PedidosEstados (Nombre) VALUES (N'RevisionCompras');
END
GO

PRINT '029_Pedidos_PedidoLocal_Motivo aplicado correctamente.';
GO
