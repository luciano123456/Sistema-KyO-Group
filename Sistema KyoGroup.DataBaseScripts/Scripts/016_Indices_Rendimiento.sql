/* ============================================================================
   016 — Índices de lectura para ventas, pedidos, compras y stock.

   Idempotente. No cambia datos. Acelera análisis, sugerencia de pedidos
   y listados que filtran por fecha o por cabecera.
   Base: Sistema_KyoGroup
   ============================================================================ */

SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.ImportacionesRecetas') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_ImportacionesRecetas_Importacion' AND object_id = OBJECT_ID('dbo.ImportacionesRecetas')
)
    CREATE INDEX IX_ImportacionesRecetas_Importacion
        ON dbo.ImportacionesRecetas (IdImportacion)
        INCLUDE (Subtotal, SubtotalCosto, Ganancia, Cantidad, Matched, Codigo, Descripcion, Rubro);
GO

IF OBJECT_ID('dbo.Recetas_Insumos') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_Recetas_Insumos_Receta' AND object_id = OBJECT_ID('dbo.Recetas_Insumos')
)
    CREATE INDEX IX_Recetas_Insumos_Receta
        ON dbo.Recetas_Insumos (IdReceta)
        INCLUDE (IdInsumo, Cantidad);
GO

IF OBJECT_ID('dbo.Recetas_SubRecetas') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_Recetas_SubRecetas_Receta' AND object_id = OBJECT_ID('dbo.Recetas_SubRecetas')
)
    CREATE INDEX IX_Recetas_SubRecetas_Receta
        ON dbo.Recetas_SubRecetas (IdReceta)
        INCLUDE (IdSubReceta, Cantidad);
GO

IF OBJECT_ID('dbo.SubRecetas_Insumos') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_SubRecetas_Insumos_Sub' AND object_id = OBJECT_ID('dbo.SubRecetas_Insumos')
)
    CREATE INDEX IX_SubRecetas_Insumos_Sub
        ON dbo.SubRecetas_Insumos (IdSubReceta)
        INCLUDE (IdInsumo, Cantidad);
GO

IF OBJECT_ID('dbo.Insumos_Proveedores') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_Insumos_Proveedores_Insumo' AND object_id = OBJECT_ID('dbo.Insumos_Proveedores')
)
    CREATE INDEX IX_Insumos_Proveedores_Insumo
        ON dbo.Insumos_Proveedores (IdInsumo);
GO

IF OBJECT_ID('dbo.Compras') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_Compras_Fecha' AND object_id = OBJECT_ID('dbo.Compras')
)
    CREATE INDEX IX_Compras_Fecha
        ON dbo.Compras (Fecha)
        INCLUDE (IdProveedor, IdUnidadNegocio, IdLocal, SubtotalFinal);
GO

IF OBJECT_ID('dbo.ComprasInsumos') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_ComprasInsumos_Compra' AND object_id = OBJECT_ID('dbo.ComprasInsumos')
)
    CREATE INDEX IX_ComprasInsumos_Compra
        ON dbo.ComprasInsumos (IdCompra)
        INCLUDE (IdInsumo, Cantidad, SubtotalFinal, PrecioFinal, PrecioFactura, PrecioLista);
GO

IF OBJECT_ID('dbo.Proveedores_CuentaCorriente') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_ProveedoresCc_Fecha' AND object_id = OBJECT_ID('dbo.Proveedores_CuentaCorriente')
)
    CREATE INDEX IX_ProveedoresCc_Fecha
        ON dbo.Proveedores_CuentaCorriente (Fecha)
        INCLUDE (IdProveedor, Debe, Haber);
GO

IF OBJECT_ID('dbo.OrdenesCompras') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_OrdenesCompras_FechaEmision' AND object_id = OBJECT_ID('dbo.OrdenesCompras')
)
    CREATE INDEX IX_OrdenesCompras_FechaEmision
        ON dbo.OrdenesCompras (FechaEmision)
        INCLUDE (IdEstado, IdProveedor, IdUnidadNegocio, IdLocal, CostoTotal);
GO

IF OBJECT_ID('dbo.StockMovimientos') IS NOT NULL
AND NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_StockMov_FechaLocal' AND object_id = OBJECT_ID('dbo.StockMovimientos')
)
    CREATE INDEX IX_StockMov_FechaLocal
        ON dbo.StockMovimientos (Fecha, IdLocal)
        INCLUDE (Cantidad, TipoItem, IdItem, Anulado, Origen);
GO

PRINT '016_Indices_Rendimiento aplicado correctamente.';
GO
