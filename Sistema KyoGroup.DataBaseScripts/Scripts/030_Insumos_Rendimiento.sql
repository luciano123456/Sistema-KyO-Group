/* ============================================================================
   030 — Rendimiento / aprovechamiento del insumo (merma).
   Ideal a comprar = cantidad neta de receta ÷ Rendimiento.
   Default 1 = sin merma. Idempotente.
   El seed tipico esta en 030b (match preciso para evitar falsos positivos).
   ============================================================================ */

SET NOCOUNT ON;
GO

IF COL_LENGTH('dbo.Insumos', 'Rendimiento') IS NULL
BEGIN
    ALTER TABLE dbo.Insumos ADD Rendimiento DECIMAL(9, 4) NOT NULL
        CONSTRAINT DF_Insumos_Rendimiento DEFAULT (1);
END
GO

PRINT '030_Insumos_Rendimiento aplicado (columna). Ejecutar tambien 030b para seed tipico.';
GO
