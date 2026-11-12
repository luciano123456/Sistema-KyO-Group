/* ============================================================================
   004 — Ventas / Importaciones: columnas de ranking MaxiRest, índices,
          tipo de importación y catálogo Rubros.

   Idempotente. Cubre lo que VentasSchemaHelper aplicaba al arrancar.
   Base: Sistema_KyoGroup
   ============================================================================ */

SET NOCOUNT ON;
GO

/* ─────────────────────────── 1. Rubros ─────────────────────────── */

IF OBJECT_ID('Rubros') IS NULL
BEGIN
    CREATE TABLE Rubros (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Nombre VARCHAR(100) NOT NULL
    );
    CREATE UNIQUE INDEX UQ_Rubros_Nombre ON Rubros(Nombre);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'Rubros_Historial')
BEGIN
    CREATE TABLE [Rubros_Historial] (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        IdEntidad INT NOT NULL,
        Accion VARCHAR(20) NOT NULL,
        Resumen NVARCHAR(500) NOT NULL,
        Detalle NVARCHAR(MAX) NULL,
        IdUsuario INT NOT NULL,
        UsuarioNombre NVARCHAR(150) NULL,
        Fecha DATETIME NOT NULL CONSTRAINT [DF_Rubros_Historial_Fecha] DEFAULT GETDATE()
    );
    CREATE INDEX [IX_Rubros_Historial_Entidad_Fecha]
        ON [Rubros_Historial] (IdEntidad, Fecha DESC);
END
GO

/* ─────────────────── 2. Columnas ImportacionesRecetas ─────────────────── */

IF OBJECT_ID('ImportacionesRecetas') IS NOT NULL AND COL_LENGTH('ImportacionesRecetas', 'Rubro') IS NULL
    ALTER TABLE ImportacionesRecetas ADD Rubro VARCHAR(100) NULL;
GO

IF OBJECT_ID('ImportacionesRecetas') IS NOT NULL AND COL_LENGTH('ImportacionesRecetas', 'RubroCodigo') IS NULL
    ALTER TABLE ImportacionesRecetas ADD RubroCodigo INT NULL;
GO

IF OBJECT_ID('ImportacionesRecetas') IS NOT NULL AND COL_LENGTH('ImportacionesRecetas', 'Matched') IS NULL
    ALTER TABLE ImportacionesRecetas ADD Matched BIT NOT NULL CONSTRAINT DF_ImportacionesRecetas_Matched DEFAULT (0);
GO

IF OBJECT_ID('ImportacionesRecetas') IS NOT NULL AND COL_LENGTH('ImportacionesRecetas', 'IdInsumo') IS NULL
    ALTER TABLE ImportacionesRecetas ADD IdInsumo INT NULL;
GO

IF OBJECT_ID('ImportacionesRecetas') IS NOT NULL AND COL_LENGTH('ImportacionesRecetas', 'TipoVinculo') IS NULL
    ALTER TABLE ImportacionesRecetas ADD TipoVinculo VARCHAR(20) NULL;
GO

IF EXISTS (
    SELECT 1 FROM sys.columns c
    JOIN sys.types t ON c.user_type_id = t.user_type_id
    WHERE c.object_id = OBJECT_ID('ImportacionesRecetas') AND c.name = 'Cantidad'
      AND t.name IN ('int', 'bigint', 'smallint')
)
    ALTER TABLE ImportacionesRecetas ALTER COLUMN Cantidad DECIMAL(18, 2) NOT NULL;
GO

IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('ImportacionesRecetas') AND name = 'Descripcion'
      AND max_length > 0 AND max_length < 250
)
    ALTER TABLE ImportacionesRecetas ALTER COLUMN Descripcion VARCHAR(250) NOT NULL;
GO

/* ─────────────── 3. INT NULL en FKs de movimiento / receta ─────────────── */

DECLARE @cols TABLE (Tabla SYSNAME, Columna SYSNAME);
INSERT INTO @cols (Tabla, Columna) VALUES
    ('ImportacionesRecetas', 'IdReceta'),
    ('ImportacionesRecetas', 'IdMovInventario'),
    ('ImportacionesInsumos', 'IdMovInventario'),
    ('ImportacionesSubRecetas', 'IdMovInventario');

DECLARE @tabla SYSNAME, @columna SYSNAME, @sql NVARCHAR(MAX);
DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT Tabla, Columna FROM @cols;
OPEN c;
FETCH NEXT FROM c INTO @tabla, @columna;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF OBJECT_ID(@tabla) IS NOT NULL AND COL_LENGTH(@tabla, @columna) IS NOT NULL
    BEGIN
        SET @sql = N'';

        SELECT @sql = @sql + N'ALTER TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(fk.parent_object_id))
            + N'.' + QUOTENAME(OBJECT_NAME(fk.parent_object_id))
            + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';'
        FROM sys.foreign_keys fk
        INNER JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
        INNER JOIN sys.columns col ON col.object_id = fkc.parent_object_id AND col.column_id = fkc.parent_column_id
        WHERE fkc.parent_object_id = OBJECT_ID(@tabla) AND col.name = @columna;

        SELECT @sql = @sql + N'ALTER TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(dc.parent_object_id))
            + N'.' + QUOTENAME(OBJECT_NAME(dc.parent_object_id))
            + N' DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';'
        FROM sys.default_constraints dc
        WHERE dc.parent_object_id = OBJECT_ID(@tabla)
          AND COL_NAME(dc.parent_object_id, dc.parent_column_id) = @columna;

        SELECT @sql = @sql + N'ALTER TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(cc.parent_object_id))
            + N'.' + QUOTENAME(OBJECT_NAME(cc.parent_object_id))
            + N' DROP CONSTRAINT ' + QUOTENAME(cc.name) + N';'
        FROM sys.check_constraints cc
        WHERE cc.parent_object_id = OBJECT_ID(@tabla)
          AND cc.parent_column_id IS NOT NULL
          AND COL_NAME(cc.parent_object_id, cc.parent_column_id) = @columna;

        IF LEN(@sql) > 0 EXEC sp_executesql @sql;

        IF EXISTS (
            SELECT 1 FROM sys.columns
            WHERE object_id = OBJECT_ID(@tabla) AND name = @columna AND is_nullable = 0
        )
        BEGIN
            SET @sql = N'ALTER TABLE ' + QUOTENAME(@tabla) + N' ALTER COLUMN ' + QUOTENAME(@columna) + N' INT NULL;';
            EXEC sp_executesql @sql;
        END
    END

    FETCH NEXT FROM c INTO @tabla, @columna;
END
CLOSE c; DEALLOCATE c;
GO

/* ─────────────────── 4. Índice único local+fecha ─────────────────── */

IF OBJECT_ID('Importaciones') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Importaciones_Local_Fecha' AND object_id = OBJECT_ID('Importaciones'))
AND NOT EXISTS (SELECT 1 FROM Importaciones GROUP BY IdLocal, Fecha HAVING COUNT(*) > 1)
    CREATE UNIQUE INDEX UX_Importaciones_Local_Fecha ON Importaciones (IdLocal, Fecha);
GO

/* ─────────────────── 5. Tipo MaxiRest RankingVentas ─────────────────── */

IF OBJECT_ID('ImportacionesTipos') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM ImportacionesTipos WHERE Nombre = N'MaxiRest RankingVentas')
    INSERT INTO ImportacionesTipos (Nombre) VALUES (N'MaxiRest RankingVentas');
GO

PRINT '004_Ventas_Importaciones aplicado correctamente.';
GO
