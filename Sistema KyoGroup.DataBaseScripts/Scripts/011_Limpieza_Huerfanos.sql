/* ============================================================================
   011 — Limpieza de filas huérfanas (stock, detalle, cuentas, pagos, vínculos)

   Ejecutar en SSMS contra la base Sistema_KyoGroup.
   NO crea ni altera tablas. Solo DELETE/UPDATE de filas cuyo padre ya no existe
   (NOT EXISTS contra el catálogo vivo). Se puede correr varias veces.

   Conservador: no borra datos de negocio que todavía tienen padre
   (p. ej. no elimina recetas vacías, ni gastos: si el proveedor faltara,
   solo se desvincula IdProveedor). Las líneas de importación de ventas
   se desvinculan (IdReceta = NULL) pero no se borran.

   Si un DELETE falla por FK, el orden de este script ya borra hijos primero.
   Completar 010_Stock.sql antes si StockSaldos / StockMovimientos no existen.
   ============================================================================ */

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

BEGIN TRY
BEGIN TRAN;

/* ─────────────────────────── 1. Stock (Inventario) ─────────────────────────── */

IF OBJECT_ID(N'dbo.StockMovimientos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Insumos', N'U') IS NOT NULL
    DELETE m FROM dbo.StockMovimientos m
    WHERE m.TipoItem = 'INSUMO'
      AND NOT EXISTS (SELECT 1 FROM dbo.Insumos i WHERE i.Id = m.IdItem);

IF OBJECT_ID(N'dbo.StockMovimientos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Recetas', N'U') IS NOT NULL
    DELETE m FROM dbo.StockMovimientos m
    WHERE m.TipoItem = 'RECETA'
      AND NOT EXISTS (SELECT 1 FROM dbo.Recetas r WHERE r.Id = m.IdItem);

IF OBJECT_ID(N'dbo.StockMovimientos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.SubRecetas', N'U') IS NOT NULL
    DELETE m FROM dbo.StockMovimientos m
    WHERE m.TipoItem = 'SUBRECETA'
      AND NOT EXISTS (SELECT 1 FROM dbo.SubRecetas s WHERE s.Id = m.IdItem);

IF OBJECT_ID(N'dbo.StockSaldos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Insumos', N'U') IS NOT NULL
    DELETE s FROM dbo.StockSaldos s
    WHERE s.TipoItem = 'INSUMO'
      AND NOT EXISTS (SELECT 1 FROM dbo.Insumos i WHERE i.Id = s.IdItem);

IF OBJECT_ID(N'dbo.StockSaldos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Recetas', N'U') IS NOT NULL
    DELETE s FROM dbo.StockSaldos s
    WHERE s.TipoItem = 'RECETA'
      AND NOT EXISTS (SELECT 1 FROM dbo.Recetas r WHERE r.Id = s.IdItem);

IF OBJECT_ID(N'dbo.StockSaldos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.SubRecetas', N'U') IS NOT NULL
    DELETE s FROM dbo.StockSaldos s
    WHERE s.TipoItem = 'SUBRECETA'
      AND NOT EXISTS (SELECT 1 FROM dbo.SubRecetas sr WHERE sr.Id = s.IdItem);

/* ─────────────────────────── 2. Detalle de recetas / subrecetas / insumos ── */

IF OBJECT_ID(N'dbo.Recetas_Insumos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Recetas', N'U') IS NOT NULL
    DELETE x FROM dbo.Recetas_Insumos x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Recetas r WHERE r.Id = x.IdReceta);

IF OBJECT_ID(N'dbo.Recetas_Insumos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Insumos', N'U') IS NOT NULL
    DELETE x FROM dbo.Recetas_Insumos x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Insumos i WHERE i.Id = x.IdInsumo);

IF OBJECT_ID(N'dbo.Recetas_SubRecetas', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Recetas', N'U') IS NOT NULL
    DELETE x FROM dbo.Recetas_SubRecetas x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Recetas r WHERE r.Id = x.IdReceta);

IF OBJECT_ID(N'dbo.Recetas_SubRecetas', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.SubRecetas', N'U') IS NOT NULL
    DELETE x FROM dbo.Recetas_SubRecetas x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.SubRecetas s WHERE s.Id = x.IdSubReceta);

IF OBJECT_ID(N'dbo.Recetas_UnidadesNegocio', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Recetas', N'U') IS NOT NULL
    DELETE x FROM dbo.Recetas_UnidadesNegocio x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Recetas r WHERE r.Id = x.IdReceta);

IF OBJECT_ID(N'dbo.SubRecetas_Insumos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.SubRecetas', N'U') IS NOT NULL
    DELETE x FROM dbo.SubRecetas_Insumos x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.SubRecetas s WHERE s.Id = x.IdSubReceta);

IF OBJECT_ID(N'dbo.SubRecetas_Insumos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Insumos', N'U') IS NOT NULL
    DELETE x FROM dbo.SubRecetas_Insumos x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Insumos i WHERE i.Id = x.IdInsumo);

IF OBJECT_ID(N'dbo.SubRecetas_SubRecetas', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.SubRecetas', N'U') IS NOT NULL
    DELETE x FROM dbo.SubRecetas_SubRecetas x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.SubRecetas p WHERE p.Id = x.IdSubRecetaPadre)
       OR NOT EXISTS (SELECT 1 FROM dbo.SubRecetas h WHERE h.Id = x.IdSubRecetaHija);

IF OBJECT_ID(N'dbo.SubRecetas_UnidadesNegocio', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.SubRecetas', N'U') IS NOT NULL
    DELETE x FROM dbo.SubRecetas_UnidadesNegocio x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.SubRecetas s WHERE s.Id = x.IdSubReceta);

IF OBJECT_ID(N'dbo.Insumos_UnidadesNegocio', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Insumos', N'U') IS NOT NULL
    DELETE x FROM dbo.Insumos_UnidadesNegocio x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Insumos i WHERE i.Id = x.IdInsumo);

IF OBJECT_ID(N'dbo.Insumos_Proveedores', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Insumos', N'U') IS NOT NULL
    DELETE x FROM dbo.Insumos_Proveedores x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Insumos i WHERE i.Id = x.IdInsumo);

IF OBJECT_ID(N'dbo.Insumos_Proveedores', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Proveedores', N'U') IS NOT NULL
    DELETE x FROM dbo.Insumos_Proveedores x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Proveedores p WHERE p.Id = x.IdProveedor);

IF OBJECT_ID(N'dbo.Insumos_CostoHistorial', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Insumos', N'U') IS NOT NULL
    DELETE x FROM dbo.Insumos_CostoHistorial x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Insumos i WHERE i.Id = x.IdInsumo);

/* ─────────────────────────── 3. Compras / OC (líneas sin insumo o cabecera) ─ */

IF OBJECT_ID(N'dbo.ComprasInsumos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Insumos', N'U') IS NOT NULL
    DELETE x FROM dbo.ComprasInsumos x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Insumos i WHERE i.Id = x.IdInsumo);

IF OBJECT_ID(N'dbo.FacturasProveedoresInsumos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Insumos', N'U') IS NOT NULL
    EXEC(N'DELETE x FROM dbo.FacturasProveedoresInsumos x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Insumos i WHERE i.Id = x.IdInsumo);');

IF OBJECT_ID(N'dbo.OrdenesComprasInsumos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Insumos', N'U') IS NOT NULL
    DELETE x FROM dbo.OrdenesComprasInsumos x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Insumos i WHERE i.Id = x.IdInsumo);

IF OBJECT_ID(N'dbo.ComprasInsumos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Compras', N'U') IS NOT NULL
    DELETE x FROM dbo.ComprasInsumos x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Compras c WHERE c.Id = x.IdCompra);

IF OBJECT_ID(N'dbo.ComprasInsumos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Compras', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Proveedores', N'U') IS NOT NULL
    DELETE x FROM dbo.ComprasInsumos x
    INNER JOIN dbo.Compras c ON c.Id = x.IdCompra
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Proveedores p WHERE p.Id = c.IdProveedor);

IF OBJECT_ID(N'dbo.FacturasProveedoresInsumos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.FacturasProveedores', N'U') IS NOT NULL
    EXEC(N'DELETE x FROM dbo.FacturasProveedoresInsumos x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.FacturasProveedores c WHERE c.Id = x.IdCompra);');

IF OBJECT_ID(N'dbo.OrdenesComprasInsumos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.OrdenesCompras', N'U') IS NOT NULL
    DELETE x FROM dbo.OrdenesComprasInsumos x
    WHERE NOT EXISTS (SELECT 1 FROM dbo.OrdenesCompras o WHERE o.Id = x.IdOrdenCompra);

IF OBJECT_ID(N'dbo.OrdenesComprasInsumos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.OrdenesCompras', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Proveedores', N'U') IS NOT NULL
    DELETE x FROM dbo.OrdenesComprasInsumos x
    INNER JOIN dbo.OrdenesCompras o ON o.Id = x.IdOrdenCompra
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Proveedores p WHERE p.Id = o.IdProveedor);

IF OBJECT_ID(N'dbo.Compras', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Proveedores', N'U') IS NOT NULL
    DELETE c FROM dbo.Compras c
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Proveedores p WHERE p.Id = c.IdProveedor);

IF OBJECT_ID(N'dbo.FacturasProveedores', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Proveedores', N'U') IS NOT NULL
    EXEC(N'DELETE c FROM dbo.FacturasProveedores c
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Proveedores p WHERE p.Id = c.IdProveedor);');

IF OBJECT_ID(N'dbo.OrdenesCompras', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Proveedores', N'U') IS NOT NULL
    DELETE o FROM dbo.OrdenesCompras o
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Proveedores p WHERE p.Id = o.IdProveedor);

/* ─────────────────────────── 4. Listas de proveedor ───────────────────────── */

IF OBJECT_ID(N'dbo.Proveedores_Insumos_Listas_Historial', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Proveedores', N'U') IS NOT NULL
    DELETE h FROM dbo.Proveedores_Insumos_Listas_Historial h
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Proveedores p WHERE p.Id = h.IdProveedor);

IF OBJECT_ID(N'dbo.Proveedores_Insumos_Listas', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Proveedores', N'U') IS NOT NULL
    DELETE l FROM dbo.Proveedores_Insumos_Listas l
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Proveedores p WHERE p.Id = l.IdProveedor);

/* ─────────────────────────── 5. Pagos y cuenta corriente ──────────────────── */

IF OBJECT_ID(N'dbo.ChequesEmitidos', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.ChequesEmitidos', N'IdPago') IS NOT NULL
AND OBJECT_ID(N'dbo.ProveedoresPagos', N'U') IS NOT NULL
    UPDATE ch SET ch.IdPago = NULL
    FROM dbo.ChequesEmitidos ch
    WHERE ch.IdPago IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM dbo.ProveedoresPagos p WHERE p.Id = ch.IdPago);

IF OBJECT_ID(N'dbo.ProveedoresPagos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Proveedores', N'U') IS NOT NULL
    DELETE p FROM dbo.ProveedoresPagos p
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Proveedores v WHERE v.Id = p.IdProveedor);

IF OBJECT_ID(N'dbo.Proveedores_CuentaCorriente', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Proveedores', N'U') IS NOT NULL
    DELETE cc FROM dbo.Proveedores_CuentaCorriente cc
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Proveedores v WHERE v.Id = cc.IdProveedor);

/* ─────────────────────────── 6. Gastos: desvincular, no borrar ────────────── */

IF OBJECT_ID(N'dbo.Gastos', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Proveedores', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.Gastos', N'IdProveedor') IS NOT NULL
    UPDATE g SET g.IdProveedor = NULL
    FROM dbo.Gastos g
    WHERE g.IdProveedor IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM dbo.Proveedores p WHERE p.Id = g.IdProveedor);

/* ─────────────────────────── 7. Ventas: desvincular receta huérfana ───────── */

IF OBJECT_ID(N'dbo.ImportacionesRecetas', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Recetas', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.ImportacionesRecetas', N'IdReceta') IS NOT NULL
    UPDATE ir SET ir.IdReceta = NULL
    FROM dbo.ImportacionesRecetas ir
    WHERE ir.IdReceta IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM dbo.Recetas r WHERE r.Id = ir.IdReceta);

IF OBJECT_ID(N'dbo.VentasRecetas', N'U') IS NOT NULL
AND OBJECT_ID(N'dbo.Recetas', N'U') IS NOT NULL
AND COL_LENGTH(N'dbo.VentasRecetas', N'IdReceta') IS NOT NULL
    EXEC(N'UPDATE ir SET ir.IdReceta = NULL
    FROM dbo.VentasRecetas ir
    WHERE ir.IdReceta IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM dbo.Recetas r WHERE r.Id = ir.IdReceta);');

COMMIT TRAN;
PRINT N'011_Limpieza_Huerfanos aplicado. Recargá Inventario / Stock en la app.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRAN;
    DECLARE @Err NVARCHAR(4000) = ERROR_MESSAGE();
    RAISERROR(N'011_Limpieza_Huerfanos falló: %s', 16, 1, @Err);
END CATCH;
GO
