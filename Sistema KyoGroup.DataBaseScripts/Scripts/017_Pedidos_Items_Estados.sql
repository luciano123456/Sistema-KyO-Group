/* ============================================================================
   017 — Pedidos: ítems de insumo, receta y subreceta, y catálogo de estados.
   Idempotente. Ejecutar sobre Sistema_KyoGroup después de 013.
   ============================================================================ */

SET NOCOUNT ON;
GO

IF OBJECT_ID('PedidosEstados') IS NULL
BEGIN
    CREATE TABLE PedidosEstados (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Nombre NVARCHAR(80) NOT NULL,
        CONSTRAINT UQ_PedidosEstados_Nombre UNIQUE (Nombre)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM PedidosEstados WHERE Nombre = N'Borrador')
    INSERT INTO PedidosEstados (Nombre) VALUES (N'Borrador');
IF NOT EXISTS (SELECT 1 FROM PedidosEstados WHERE Nombre = N'Confirmado')
    INSERT INTO PedidosEstados (Nombre) VALUES (N'Confirmado');
GO

IF OBJECT_ID('Pedidos') IS NOT NULL
   AND COL_LENGTH('Pedidos', 'Estado') IS NOT NULL
   AND (SELECT CHARACTER_MAXIMUM_LENGTH FROM INFORMATION_SCHEMA.COLUMNS
        WHERE TABLE_NAME = 'Pedidos' AND COLUMN_NAME = 'Estado') < 80
BEGIN
    IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_Pedidos_Estado')
        ALTER TABLE Pedidos DROP CONSTRAINT DF_Pedidos_Estado;

    ALTER TABLE Pedidos ALTER COLUMN Estado NVARCHAR(80) NOT NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = 'DF_Pedidos_Estado')
        ALTER TABLE Pedidos ADD CONSTRAINT DF_Pedidos_Estado DEFAULT ('Borrador') FOR Estado;
END
GO

IF OBJECT_ID('PedidosLineas') IS NOT NULL AND COL_LENGTH('PedidosLineas', 'TipoItem') IS NULL
    ALTER TABLE PedidosLineas ADD TipoItem VARCHAR(20) NOT NULL
        CONSTRAINT DF_PedLin_Tipo DEFAULT ('Insumo');
GO

IF OBJECT_ID('PedidosLineas') IS NOT NULL AND COL_LENGTH('PedidosLineas', 'IdReceta') IS NULL
    ALTER TABLE PedidosLineas ADD IdReceta INT NULL;
GO

IF OBJECT_ID('PedidosLineas') IS NOT NULL AND COL_LENGTH('PedidosLineas', 'IdSubReceta') IS NULL
    ALTER TABLE PedidosLineas ADD IdSubReceta INT NULL;
GO

IF OBJECT_ID('PedidosLineas') IS NOT NULL
   AND EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('PedidosLineas') AND name = 'IdInsumo' AND is_nullable = 0)
BEGIN
    DECLARE @fk sysname;
    SELECT @fk = fk.name
    FROM sys.foreign_keys fk
    JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
    JOIN sys.columns c ON c.object_id = fkc.parent_object_id AND c.column_id = fkc.parent_column_id
    WHERE fk.parent_object_id = OBJECT_ID('PedidosLineas') AND c.name = 'IdInsumo';

    IF @fk IS NOT NULL
        EXEC('ALTER TABLE PedidosLineas DROP CONSTRAINT [' + @fk + ']');

    ALTER TABLE PedidosLineas ALTER COLUMN IdInsumo INT NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_PedidosLineas_Insumos')
        ALTER TABLE PedidosLineas ADD CONSTRAINT FK_PedidosLineas_Insumos
            FOREIGN KEY (IdInsumo) REFERENCES Insumos(Id);
END
GO

IF OBJECT_ID('PedidosLineas') IS NOT NULL
   AND COL_LENGTH('PedidosLineas', 'IdReceta') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_PedidosLineas_Recetas')
    ALTER TABLE PedidosLineas ADD CONSTRAINT FK_PedidosLineas_Recetas
        FOREIGN KEY (IdReceta) REFERENCES Recetas(Id);
GO

IF OBJECT_ID('PedidosLineas') IS NOT NULL
   AND COL_LENGTH('PedidosLineas', 'IdSubReceta') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_PedidosLineas_SubRecetas')
    ALTER TABLE PedidosLineas ADD CONSTRAINT FK_PedidosLineas_SubRecetas
        FOREIGN KEY (IdSubReceta) REFERENCES SubRecetas(Id);
GO
