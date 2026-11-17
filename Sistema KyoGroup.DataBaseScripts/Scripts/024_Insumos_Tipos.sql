/* ============================================================================
   024 — Catálogo de tipos de insumo.
   Tabla propia. Los textos que ya estaban en Insumos.Tipo pasan a IdTipo.
   Idempotente.
   ============================================================================ */

SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.Insumos_Tipos') IS NULL
BEGIN
    CREATE TABLE dbo.Insumos_Tipos (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Nombre VARCHAR(80) NOT NULL
    );
    CREATE UNIQUE INDEX UQ_Insumos_Tipos_Nombre ON dbo.Insumos_Tipos (Nombre);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'InsumosTipos_Historial')
BEGIN
    CREATE TABLE dbo.InsumosTipos_Historial (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        IdEntidad INT NOT NULL,
        Accion VARCHAR(20) NOT NULL,
        Resumen NVARCHAR(500) NOT NULL,
        Detalle NVARCHAR(MAX) NULL,
        IdUsuario INT NOT NULL,
        UsuarioNombre NVARCHAR(150) NULL,
        Fecha DATETIME NOT NULL CONSTRAINT DF_InsumosTipos_Historial_Fecha DEFAULT GETDATE()
    );
    CREATE INDEX IX_InsumosTipos_Historial_Entidad_Fecha
        ON dbo.InsumosTipos_Historial (IdEntidad, Fecha DESC);
END
GO

IF COL_LENGTH('dbo.Insumos', 'IdTipo') IS NULL
    ALTER TABLE dbo.Insumos ADD IdTipo INT NULL;
GO

IF COL_LENGTH('dbo.Insumos', 'Tipo') IS NOT NULL
BEGIN
    INSERT INTO dbo.Insumos_Tipos (Nombre)
    SELECT DISTINCT LEFT(LTRIM(RTRIM(i.Tipo)), 80)
    FROM dbo.Insumos i
    WHERE i.Tipo IS NOT NULL
      AND LTRIM(RTRIM(i.Tipo)) <> ''
      AND NOT EXISTS (
          SELECT 1 FROM dbo.Insumos_Tipos t
          WHERE t.Nombre = LEFT(LTRIM(RTRIM(i.Tipo)), 80)
      );

    UPDATE i
    SET IdTipo = t.Id
    FROM dbo.Insumos i
    INNER JOIN dbo.Insumos_Tipos t
        ON t.Nombre = LEFT(LTRIM(RTRIM(i.Tipo)), 80)
    WHERE i.IdTipo IS NULL
      AND i.Tipo IS NOT NULL
      AND LTRIM(RTRIM(i.Tipo)) <> '';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Insumos_Insumos_Tipos')
AND COL_LENGTH('dbo.Insumos', 'IdTipo') IS NOT NULL
BEGIN
    ALTER TABLE dbo.Insumos WITH CHECK
        ADD CONSTRAINT FK_Insumos_Insumos_Tipos
        FOREIGN KEY (IdTipo) REFERENCES dbo.Insumos_Tipos (Id);
END
GO

IF COL_LENGTH('dbo.Insumos', 'Tipo') IS NOT NULL
    ALTER TABLE dbo.Insumos DROP COLUMN Tipo;
GO

PRINT '024_Insumos_Tipos aplicado.';
GO
