/* ============================================================================
   013 — Pedidos operativos (planilla semanal por local), ficha de compra
          del insumo, precio de carta y precisión de cantidades de receta.

   Idempotente. Ejecutar sobre Sistema_KyoGroup antes de 014 y 015.
   ============================================================================ */

SET NOCOUNT ON;
GO

IF OBJECT_ID('Pedidos') IS NULL
BEGIN
    CREATE TABLE Pedidos (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        IdLocal INT NOT NULL,
        IdUnidadNegocio INT NOT NULL,
        Fecha DATE NOT NULL,
        DiasCubiertos INT NOT NULL CONSTRAINT DF_Pedidos_Dias DEFAULT (7),
        Estado VARCHAR(20) NOT NULL CONSTRAINT DF_Pedidos_Estado DEFAULT ('Borrador'),
        Nota NVARCHAR(500) NULL,
        Total DECIMAL(18,2) NOT NULL CONSTRAINT DF_Pedidos_Total DEFAULT (0),
        IvaPorcentaje DECIMAL(5,2) NOT NULL CONSTRAINT DF_Pedidos_Iva DEFAULT (21),
        IdUsuarioRegistra INT NOT NULL,
        FechaRegistra DATETIME NOT NULL CONSTRAINT DF_Pedidos_FechaReg DEFAULT (GETDATE()),
        IdUsuarioModifica INT NULL,
        FechaModifica DATETIME NULL,
        CONSTRAINT FK_Pedidos_Locales FOREIGN KEY (IdLocal) REFERENCES Locales(Id),
        CONSTRAINT FK_Pedidos_UnidadesNegocio FOREIGN KEY (IdUnidadNegocio) REFERENCES Unidades_Negocio(Id)
    );
    CREATE INDEX IX_Pedidos_Local_Fecha ON Pedidos (IdLocal, Fecha DESC);
END
GO

IF OBJECT_ID('PedidosLineas') IS NULL
BEGIN
    CREATE TABLE PedidosLineas (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        IdPedido INT NOT NULL,
        IdInsumo INT NOT NULL,
        IdProveedor INT NULL,
        IdListaProveedor INT NULL,
        Marca NVARCHAR(80) NULL,
        Presentacion NVARCHAR(150) NULL,
        UnidadMedida NVARCHAR(30) NULL,
        PrecioUnitario DECIMAL(18,4) NOT NULL CONSTRAINT DF_PedLin_Precio DEFAULT (0),
        Cantidad DECIMAL(18,6) NOT NULL CONSTRAINT DF_PedLin_Cant DEFAULT (0),
        DiaEntrega NVARCHAR(40) NULL,
        EstadoLinea VARCHAR(20) NOT NULL CONSTRAINT DF_PedLin_Estado DEFAULT ('Pendiente'),
        Stock DECIMAL(18,4) NULL,
        ConsumoTeorico DECIMAL(18,6) NULL,
        Observaciones NVARCHAR(300) NULL,
        Orden INT NOT NULL CONSTRAINT DF_PedLin_Orden DEFAULT (0),
        CONSTRAINT FK_PedidosLineas_Pedidos FOREIGN KEY (IdPedido) REFERENCES Pedidos(Id) ON DELETE CASCADE,
        CONSTRAINT FK_PedidosLineas_Insumos FOREIGN KEY (IdInsumo) REFERENCES Insumos(Id),
        CONSTRAINT FK_PedidosLineas_Proveedores FOREIGN KEY (IdProveedor) REFERENCES Proveedores(Id),
        CONSTRAINT FK_PedidosLineas_Listas FOREIGN KEY (IdListaProveedor) REFERENCES Proveedores_Insumos_Listas(Id)
    );
    CREATE INDEX IX_PedidosLineas_Pedido ON PedidosLineas (IdPedido, Orden);
END
GO

IF OBJECT_ID('Insumos_Ficha') IS NULL
BEGIN
    CREATE TABLE Insumos_Ficha (
        IdInsumo INT NOT NULL PRIMARY KEY,
        Presentacion NVARCHAR(150) NULL,
        Marca NVARCHAR(80) NULL,
        DiaEntrega NVARCHAR(40) NULL,
        UnidadCompra NVARCHAR(30) NULL,
        CONSTRAINT FK_Insumos_Ficha_Insumos FOREIGN KEY (IdInsumo) REFERENCES Insumos(Id) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID('Recetas_PreciosVenta') IS NULL
BEGIN
    CREATE TABLE Recetas_PreciosVenta (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        IdReceta INT NOT NULL,
        Precio DECIMAL(18,2) NOT NULL,
        FechaActualizacion DATETIME NOT NULL CONSTRAINT DF_RecPrecio_Fecha DEFAULT (GETDATE()),
        CONSTRAINT UQ_Recetas_PreciosVenta_Receta UNIQUE (IdReceta),
        CONSTRAINT FK_Recetas_PreciosVenta_Recetas FOREIGN KEY (IdReceta) REFERENCES Recetas(Id) ON DELETE CASCADE
    );
END
GO

/* Las fórmulas reales usan milésimas de kilo. decimal(20,2) las redondeaba a cero. */
IF OBJECT_ID('Recetas_Insumos') IS NOT NULL
    ALTER TABLE Recetas_Insumos ALTER COLUMN Cantidad DECIMAL(20,6) NOT NULL;
GO
IF OBJECT_ID('SubRecetas_Insumos') IS NOT NULL
    ALTER TABLE SubRecetas_Insumos ALTER COLUMN Cantidad DECIMAL(20,6) NOT NULL;
GO
IF OBJECT_ID('Recetas_SubRecetas') IS NOT NULL
    ALTER TABLE Recetas_SubRecetas ALTER COLUMN Cantidad DECIMAL(20,6) NOT NULL;
GO
