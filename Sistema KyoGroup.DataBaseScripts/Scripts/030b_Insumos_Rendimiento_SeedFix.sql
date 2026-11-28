/* ============================================================================
   030b — Corrige seed de rendimiento (evita falsos positivos tipo "mango" de utensilio).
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

-- Resetear valores del seed anterior (no toca cargas manuales distintas si se vuelve a correr
-- despues de ajustes manuales: solo resetea para reaplicar el catalogo tipico).
UPDATE dbo.Insumos SET Rendimiento = 1 WHERE Rendimiento <> 1;
GO

;WITH Seed AS (
    SELECT * FROM (VALUES
        (N'Salmon Rosado', 0.60),
        (N'Salmón Rosado', 0.60),
        (N'Langostinos Desvenados', 0.60),
        (N'Pescado Blanco', 0.90),
        (N'Tubo de Calamar', 0.80),
        (N'Cola de Lang. N°1 Cocina', 0.68),
        (N'Cola de Lang', 0.68),
        (N'Palta Hass', 0.70),
        (N'Palta', 0.70),
        (N'Cebolla blanca', 0.73),
        (N'Cebolla morada', 0.56),
        (N'Cilantro', 0.59),
        (N'Morron Amarillo', 0.83),
        (N'Morrón Amarillo', 0.83),
        (N'Morron Rojo', 0.64),
        (N'Morrón Rojo', 0.64),
        (N'Limon', 0.68),
        (N'Limón', 0.68),
        (N'Jugo de Lima', 0.58),
        (N'Lima', 0.58),
        (N'Pulpa de Mango cubeteado', 0.50),
        (N'Pulpa de Mango', 0.50),
        (N'Mango', 0.50),
        (N'Zanahoria', 0.60),
        (N'Papa', 0.80),
        (N'Batata', 0.63),
        (N'Zucchini', 0.28),
        (N'Jengibre', 0.75),
        (N'Espinaca', 0.85),
        (N'Verdeo', 0.83),
        (N'Hongos portobellos', 0.49),
        (N'Brotes de Soja', 0.50),
        (N'Rucula', 0.50),
        (N'Rúcula', 0.50),
        (N'Naranja', 0.63),
        (N'Tomate Perita', 0.90),
        (N'Rocoto', 0.78),
        (N'Pepino Japones', 0.64),
        (N'Pepino Japonés', 0.64),
        (N'Frutilla', 0.83),
        (N'Akusay', 0.90),
        (N'Pechuga', 0.80),
        (N'Bondiola de Cerdo', 0.65),
        (N'Lomo Sin cordon', 0.86),
        (N'Lomo Sin cordón', 0.86),
        (N'Palmitos', 0.50),
        (N'Aceite de Coco', 0.80),
        (N'Queso Camembert', 0.20)
    ) v(Nombre, Rend)
)
UPDATE i
SET i.Rendimiento = s.Rend
FROM dbo.Insumos i
INNER JOIN Seed s
    ON LTRIM(RTRIM(i.Descripcion)) = s.Nombre
    OR i.Descripcion LIKE s.Nombre + N' %'
WHERE s.Rend > 0 AND s.Rend < 1
  AND i.Descripcion NOT LIKE N'%mango de%'
  AND i.Descripcion NOT LIKE N'%con mango%'
  AND i.Descripcion NOT LIKE N'%Vodka%'
  AND i.Descripcion NOT LIKE N'%cuchillo%'
  AND i.Descripcion NOT LIKE N'%cuchara%'
  AND i.Descripcion NOT LIKE N'%tenedor%'
  AND i.Descripcion NOT LIKE N'%cacerola%';
GO

PRINT '030b_Insumos_Rendimiento_SeedFix aplicado.';
GO
