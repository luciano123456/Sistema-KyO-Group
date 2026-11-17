/* ============================================================================
   023 — Condición de pago vuelve a texto libre.
   Si el 022 (o una corrida anterior) la pasó a catálogo, restaura
   Proveedores.CondicionPago varchar(80), copia los nombres y suelta el FK.
   La tabla de catálogo y su historial se borran solo si nada más los referencia.
   Siembra subrubros de proveedor únicamente cuando esa tabla está vacía.
   No inserta proveedores. Idempotente.
   ============================================================================ */

SET NOCOUNT ON;
GO

IF COL_LENGTH('dbo.Proveedores', 'CondicionPago') IS NULL
    ALTER TABLE dbo.Proveedores ADD CondicionPago varchar(80) NULL;
GO

IF COL_LENGTH('dbo.Proveedores', 'IdCondicionPago') IS NOT NULL
   AND OBJECT_ID('dbo.ProveedoresCondicionesPago', 'U') IS NOT NULL
   AND COL_LENGTH('dbo.Proveedores', 'CondicionPago') IS NOT NULL
BEGIN
    UPDATE p
       SET CondicionPago = LEFT(c.Nombre, 80)
      FROM dbo.Proveedores p
      INNER JOIN dbo.ProveedoresCondicionesPago c ON c.Id = p.IdCondicionPago
     WHERE p.IdCondicionPago IS NOT NULL
       AND (p.CondicionPago IS NULL OR LTRIM(RTRIM(p.CondicionPago)) = '');
END
GO

IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Proveedores_ProveedoresCondicionesPago')
    ALTER TABLE dbo.Proveedores DROP CONSTRAINT FK_Proveedores_ProveedoresCondicionesPago;
GO

IF COL_LENGTH('dbo.Proveedores', 'IdCondicionPago') IS NOT NULL
BEGIN
    DECLARE @drop nvarchar(max) = N'';

    SELECT @drop = @drop + N'ALTER TABLE dbo.Proveedores DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';'
    FROM sys.foreign_keys fk
    INNER JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
    INNER JOIN sys.columns c ON c.object_id = fkc.parent_object_id AND c.column_id = fkc.parent_column_id
    WHERE fk.parent_object_id = OBJECT_ID('dbo.Proveedores')
      AND c.name = 'IdCondicionPago';

    SELECT @drop = @drop + N'ALTER TABLE dbo.Proveedores DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';'
    FROM sys.default_constraints dc
    INNER JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID('dbo.Proveedores')
      AND c.name = 'IdCondicionPago';

    SELECT @drop = @drop + N'DROP INDEX ' + QUOTENAME(i.name) + N' ON dbo.Proveedores;'
    FROM sys.indexes i
    INNER JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
    INNER JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    WHERE i.object_id = OBJECT_ID('dbo.Proveedores')
      AND c.name = 'IdCondicionPago'
      AND i.is_primary_key = 0
      AND i.is_unique_constraint = 0
      AND i.name IS NOT NULL;

    IF LEN(@drop) > 0 EXEC sp_executesql @drop;

    ALTER TABLE dbo.Proveedores DROP COLUMN IdCondicionPago;
END
GO

IF OBJECT_ID('dbo.ProveedoresCondicionesPago', 'U') IS NOT NULL
   AND NOT EXISTS (
        SELECT 1
        FROM sys.foreign_keys
        WHERE referenced_object_id = OBJECT_ID('dbo.ProveedoresCondicionesPago')
   )
    DROP TABLE dbo.ProveedoresCondicionesPago;
GO

IF OBJECT_ID('dbo.ProveedoresCondicionesPago_Historial', 'U') IS NOT NULL
   AND OBJECT_ID('dbo.ProveedoresCondicionesPago', 'U') IS NULL
   AND NOT EXISTS (
        SELECT 1
        FROM sys.foreign_keys
        WHERE referenced_object_id = OBJECT_ID('dbo.ProveedoresCondicionesPago_Historial')
   )
    DROP TABLE dbo.ProveedoresCondicionesPago_Historial;
GO

IF OBJECT_ID('dbo.ProveedoresSubrubros', 'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.ProveedoresSubrubros)
BEGIN
    INSERT INTO dbo.ProveedoresSubrubros (Nombre) VALUES
    (N'ALMACEN'),
    (N'BAZAR'),
    (N'BEBIDAS'),
    (N'CARNICERIA'),
    (N'COCINA'),
    (N'DESCARTABLES'),
    (N'FARMACIA'),
    (N'LACTEOS'),
    (N'LANGOSTINOS'),
    (N'LIBRER' + NCHAR(205) + N'A'),
    (N'LIMPIEZA'),
    (N'MANTENIMIENTO'),
    (N'ORIENTALES'),
    (N'OTROS'),
    (N'OTROS DIRECTOS'),
    (N'OTROS INDIRECTOS'),
    (N'PALTA'),
    (N'PESCADO BLANCO'),
    (N'SALMON'),
    (N'SERVICIOS'),
    (N'UNIFORMES'),
    (N'VERDULERIA');
END
GO

PRINT '023_Proveedores_CondicionPago_Texto aplicado.';
GO
