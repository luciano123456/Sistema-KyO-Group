/* ============================================================================
   020 — Catálogo de rubros de proveedores.
   Tabla propia (no reutiliza Rubros de ventas). IdRubro nullable en Proveedores.
   No toca filas de proveedores: los 37 existentes quedan con IdRubro NULL.
   Idempotente. Ejecutar sobre Sistema_KyoGroup.
   ============================================================================ */

SET NOCOUNT ON;
GO

IF OBJECT_ID('ProveedoresRubros') IS NULL
BEGIN
    CREATE TABLE ProveedoresRubros (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Nombre VARCHAR(80) NOT NULL
    );
    CREATE UNIQUE INDEX UQ_ProveedoresRubros_Nombre ON ProveedoresRubros(Nombre);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ProveedoresRubros_Historial')
BEGIN
    CREATE TABLE [ProveedoresRubros_Historial] (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        IdEntidad INT NOT NULL,
        Accion VARCHAR(20) NOT NULL,
        Resumen NVARCHAR(500) NOT NULL,
        Detalle NVARCHAR(MAX) NULL,
        IdUsuario INT NOT NULL,
        UsuarioNombre NVARCHAR(150) NULL,
        Fecha DATETIME NOT NULL CONSTRAINT [DF_ProveedoresRubros_Historial_Fecha] DEFAULT GETDATE()
    );
    CREATE INDEX [IX_ProveedoresRubros_Historial_Entidad_Fecha]
        ON [ProveedoresRubros_Historial] (IdEntidad, Fecha DESC);
END
GO

IF NOT EXISTS (SELECT 1 FROM ProveedoresRubros)
BEGIN
    INSERT INTO ProveedoresRubros (Nombre) VALUES
    (N'COMESTIBLE'),
    (N'NO COMESTIBLE'),
    (N'NO INSUMO'),
    (N'ENTRE LOCALES');
END
GO

IF COL_LENGTH('Proveedores', 'IdRubro') IS NULL
    ALTER TABLE Proveedores ADD IdRubro INT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Proveedores_ProveedoresRubros')
AND COL_LENGTH('Proveedores', 'IdRubro') IS NOT NULL
BEGIN
    ALTER TABLE Proveedores WITH CHECK
        ADD CONSTRAINT FK_Proveedores_ProveedoresRubros
        FOREIGN KEY (IdRubro) REFERENCES ProveedoresRubros(Id);
END
GO

IF COL_LENGTH('Proveedores', 'Rubro') IS NOT NULL
    ALTER TABLE Proveedores DROP COLUMN Rubro;
GO
