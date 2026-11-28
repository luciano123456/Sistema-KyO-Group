/* ============================================================================
   031 — Tipo de rendimiento del insumo.
   0 = Ninguno (factor 1)
   1 = Aprovechamiento / merma (0 < valor <= 1)
   2 = Conversion de unidad / rendimiento de proceso (cualquier factor > 0)
   Ideal a comprar = neto ÷ Rendimiento (igual en ambos casos con factor).
   Idempotente.
   ============================================================================ */

SET NOCOUNT ON;
GO

IF COL_LENGTH('dbo.Insumos', 'Rendimiento') IS NULL
BEGIN
    ALTER TABLE dbo.Insumos ADD Rendimiento DECIMAL(9, 4) NOT NULL
        CONSTRAINT DF_Insumos_Rendimiento DEFAULT (1);
END
GO

IF COL_LENGTH('dbo.Insumos', 'TipoRendimiento') IS NULL
BEGIN
    ALTER TABLE dbo.Insumos ADD TipoRendimiento TINYINT NOT NULL
        CONSTRAINT DF_Insumos_TipoRendimiento DEFAULT (0);
END
GO

-- Clasificar segun el valor actual (sin pisar si ya esta seteado distinto de 0
-- en una corrida previa: solo completa los que siguen en Ninguno).
UPDATE dbo.Insumos
SET TipoRendimiento = CASE
    WHEN Rendimiento > 0 AND Rendimiento < 1 THEN 1  -- Aprovechamiento
    WHEN Rendimiento > 1 THEN 2                      -- Conversion
    ELSE 0                                           -- Ninguno
END
WHERE TipoRendimiento = 0
  AND Rendimiento <> 1;
GO

-- Factores tipicos de conversion (si existen y aun estan en 1 / Ninguno)
;WITH Conv AS (
    SELECT * FROM (VALUES
        (N'Alga Nori', 100),
        (N'Huevo', 12),
        (N'Papel de Arroz', 300),
        (N'Flores Comestibles', 50),
        (N'Flores comestibles', 50)
    ) v(Nombre, Factor)
)
UPDATE i
SET i.Rendimiento = c.Factor,
    i.TipoRendimiento = 2
FROM dbo.Insumos i
INNER JOIN Conv c
    ON LTRIM(RTRIM(i.Descripcion)) = c.Nombre
    OR i.Descripcion LIKE c.Nombre + N' %'
WHERE i.TipoRendimiento = 0
  AND i.Rendimiento = 1;
GO

-- Asegurar: Ninguno => factor 1
UPDATE dbo.Insumos
SET Rendimiento = 1
WHERE TipoRendimiento = 0
  AND Rendimiento <> 1;
GO

PRINT '031_Insumos_TipoRendimiento aplicado.';
GO
