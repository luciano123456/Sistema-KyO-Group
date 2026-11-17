/* ============================================================================
   022 — Fantasía y catálogos de proveedores.
   Subrubro y forma de pago pasan a tablas propias (Id + Nombre único),
   con FK nullable en Proveedores.
   Condición de pago queda como texto (varchar). Si una versión anterior
   de este script la pasó a catálogo, el 023 la revierte.
   No inserta proveedores ni rellena los FK de los existentes.
   Idempotente. Ejecutar sobre Sistema_KyoGroup.
   ============================================================================ */

SET NOCOUNT ON;
GO

IF COL_LENGTH('Proveedores', 'Fantasia') IS NULL
    ALTER TABLE Proveedores ADD Fantasia VARCHAR(255) NULL;
GO

/* ---------- Subrubros ---------- */
IF OBJECT_ID('ProveedoresSubrubros') IS NULL
BEGIN
    CREATE TABLE ProveedoresSubrubros (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Nombre VARCHAR(80) NOT NULL
    );
    CREATE UNIQUE INDEX UQ_ProveedoresSubrubros_Nombre ON ProveedoresSubrubros(Nombre);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ProveedoresSubrubros_Historial')
BEGIN
    CREATE TABLE [ProveedoresSubrubros_Historial] (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        IdEntidad INT NOT NULL,
        Accion VARCHAR(20) NOT NULL,
        Resumen NVARCHAR(500) NOT NULL,
        Detalle NVARCHAR(MAX) NULL,
        IdUsuario INT NOT NULL,
        UsuarioNombre NVARCHAR(150) NULL,
        Fecha DATETIME NOT NULL CONSTRAINT [DF_ProveedoresSubrubros_Historial_Fecha] DEFAULT GETDATE()
    );
    CREATE INDEX [IX_ProveedoresSubrubros_Historial_Entidad_Fecha]
        ON [ProveedoresSubrubros_Historial] (IdEntidad, Fecha DESC);
END
GO

IF NOT EXISTS (SELECT 1 FROM ProveedoresSubrubros)
BEGIN
    INSERT INTO ProveedoresSubrubros (Nombre) VALUES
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

/* ---------- Formas de pago ---------- */
IF OBJECT_ID('ProveedoresFormasPago') IS NULL
BEGIN
    CREATE TABLE ProveedoresFormasPago (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Nombre VARCHAR(80) NOT NULL
    );
    CREATE UNIQUE INDEX UQ_ProveedoresFormasPago_Nombre ON ProveedoresFormasPago(Nombre);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'ProveedoresFormasPago_Historial')
BEGIN
    CREATE TABLE [ProveedoresFormasPago_Historial] (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        IdEntidad INT NOT NULL,
        Accion VARCHAR(20) NOT NULL,
        Resumen NVARCHAR(500) NOT NULL,
        Detalle NVARCHAR(MAX) NULL,
        IdUsuario INT NOT NULL,
        UsuarioNombre NVARCHAR(150) NULL,
        Fecha DATETIME NOT NULL CONSTRAINT [DF_ProveedoresFormasPago_Historial_Fecha] DEFAULT GETDATE()
    );
    CREATE INDEX [IX_ProveedoresFormasPago_Historial_Entidad_Fecha]
        ON [ProveedoresFormasPago_Historial] (IdEntidad, Fecha DESC);
END
GO

IF NOT EXISTS (SELECT 1 FROM ProveedoresFormasPago)
BEGIN
    INSERT INTO ProveedoresFormasPago (Nombre) VALUES
    (N'ECHEQ A LA ORDEN'),
    (N'ECHEQ NO A LA ORDEN'),
    (N'TRANSFERENCIA'),
    (N'PAGO EN EFECTIVO');
END
GO

IF COL_LENGTH('Proveedores', 'IdSubrubro') IS NULL
    ALTER TABLE Proveedores ADD IdSubrubro INT NULL;
IF COL_LENGTH('Proveedores', 'IdFormaPago') IS NULL
    ALTER TABLE Proveedores ADD IdFormaPago INT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Proveedores_ProveedoresSubrubros')
AND COL_LENGTH('Proveedores', 'IdSubrubro') IS NOT NULL
BEGIN
    ALTER TABLE Proveedores WITH CHECK
        ADD CONSTRAINT FK_Proveedores_ProveedoresSubrubros
        FOREIGN KEY (IdSubrubro) REFERENCES ProveedoresSubrubros(Id);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Proveedores_ProveedoresFormasPago')
AND COL_LENGTH('Proveedores', 'IdFormaPago') IS NOT NULL
BEGIN
    ALTER TABLE Proveedores WITH CHECK
        ADD CONSTRAINT FK_Proveedores_ProveedoresFormasPago
        FOREIGN KEY (IdFormaPago) REFERENCES ProveedoresFormasPago(Id);
END
GO

IF COL_LENGTH('Proveedores', 'Subrubro') IS NOT NULL
    ALTER TABLE Proveedores DROP COLUMN Subrubro;
IF COL_LENGTH('Proveedores', 'FormaPago') IS NOT NULL
    ALTER TABLE Proveedores DROP COLUMN FormaPago;
GO

PRINT '022_Proveedores_Catalogos aplicado.';
GO
