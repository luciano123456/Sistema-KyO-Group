/* ============================================================================
   014 — Catálogo operativo Sushi Club
   Locales, rubros de insumo, unidades, insumos, ficha (presentación/marca/
   día de entrega) y lista de precios del proveedor elegido.
   Sale de: rubro e insumos + hoja Proveedores de 01-Pedidos Enero SC.
   Idempotente (SKU SC-INS-*). Ejecutar después de 013.
   ============================================================================ */
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Ahora DATETIME = GETDATE();
DECLARE @IdUsuario INT = (SELECT TOP 1 Id FROM Usuarios ORDER BY Id);
IF @IdUsuario IS NULL
    THROW 50001, N'No hay usuarios. Creá uno antes de seedear.', 1;

DECLARE @IdUN INT = (SELECT TOP 1 Id FROM Unidades_Negocio ORDER BY Id);
IF @IdUN IS NULL
BEGIN
    INSERT INTO Unidades_Negocio (Nombre) VALUES (N'Sushi Club');
    SET @IdUN = SCOPE_IDENTITY();
END

IF NOT EXISTS (SELECT 1 FROM Locales WHERE Nombre LIKE N'%Charcas%')
    INSERT INTO Locales (Nombre, IdUnidadNegocio) VALUES (N'Charcas', @IdUN);
IF NOT EXISTS (SELECT 1 FROM Locales WHERE Nombre LIKE N'%Cañitas%' OR Nombre LIKE N'%Canitas%')
    INSERT INTO Locales (Nombre, IdUnidadNegocio) VALUES (N'Cañitas', @IdUN);
IF NOT EXISTS (SELECT 1 FROM Locales WHERE Nombre LIKE N'%Arcos%')
    INSERT INTO Locales (Nombre, IdUnidadNegocio) VALUES (N'Arcos', @IdUN);
IF NOT EXISTS (SELECT 1 FROM Locales WHERE Nombre LIKE N'%Migueletes%')
    INSERT INTO Locales (Nombre, IdUnidadNegocio) VALUES (N'Migueletes', @IdUN);

DECLARE @Cat TABLE (Nombre VARCHAR(150) NOT NULL PRIMARY KEY);
DECLARE @Um TABLE (Nombre VARCHAR(50) NOT NULL PRIMARY KEY);
DECLARE @Prov TABLE (Nombre VARCHAR(255) NOT NULL PRIMARY KEY);
DECLARE @Ins TABLE (
    Sku VARCHAR(100) NOT NULL PRIMARY KEY,
    Descripcion VARCHAR(150) NOT NULL,
    Categoria VARCHAR(150) NOT NULL,
    Um VARCHAR(50) NOT NULL,
    Presentacion NVARCHAR(150) NULL,
    Marca NVARCHAR(80) NULL,
    DiaEntrega NVARCHAR(40) NULL,
    Proveedor VARCHAR(255) NULL,
    Precio DECIMAL(18,4) NOT NULL
);

INSERT INTO @Cat (Nombre) VALUES
(N'Almacen'),
(N'Barrio Chino'),
(N'bebidas con alcohol'),
(N'bebidas sin alcohol'),
(N'Descartables'),
(N'General'),
(N'Limpieza'),
(N'Pescados'),
(N'Rubro cafeteria'),
(N'Rubro Carnes'),
(N'Rubro chocolate'),
(N'Rubro helados'),
(N'Rubro te'),
(N'Rubro varios'),
(N'Rubro Verdura');
INSERT INTO @Um (Nombre) VALUES
(N'Lt'),
(N'Kg'),
(N'Un'),
(N'Lata'),
(N'Caja'),
(N'X paq'),
(N'X pote'),
(N'X frasco'),
(N'Paquete'),
(N'X sobrecito'),
(N'Frasco'),
(N'X blister'),
(N'Cajón x 24'),
(N'Botella x 750 cm3'),
(N'6 x 750 ml'),
(N'12 x 600cc'),
(N'Rollo'),
(N'X rollo 1000'),
(N'0'),
(N'X rollo'),
(N'X capsula'),
(N'Docena');
INSERT INTO @Prov (Nombre) VALUES
(N'Lodiser'),
(N'El Emporio'),
(N'Mayorista Net'),
(N'Posta'),
(N'Gourmet'),
(N'Celiviandas'),
(N'Blanca Luna'),
(N'Alyser'),
(N'Serenisima'),
(N'Del parque'),
(N'Konbini'),
(N'Barrio Chino'),
(N'Ifisa'),
(N'Kometo'),
(N'Supermercado'),
(N'Horacio Castro'),
(N'Villares'),
(N'Bitarwan'),
(N'Romipack'),
(N'Franco'),
(N'WowEtiquetas'),
(N'Pilarica'),
(N'DL distribuidora'),
(N'Terus'),
(N'Pesce'),
(N'Nespresso'),
(N'Remate Garay'),
(N'Oti'),
(N'Rodriguez'),
(N'Inti'),
(N'update'),
(N'Caporale'),
(N'Multihongos'),
(N'Too Mach');
INSERT INTO @Ins (Sku, Descripcion, Categoria, Um, Presentacion, Marca, DiaEntrega, Proveedor, Precio) VALUES
(N'SC-INS-0001', N'Aceite de girasol', N'Almacen', N'Lt', N'bidón x 5 lts./ cja 20 ltrs', N'ALSAMAR', N'Miércoles', N'Lodiser', 1660),
(N'SC-INS-0002', N'Aceite de Oliva', N'Almacen', N'Lt', N'bidon 5 lt', NULL, NULL, NULL, 0),
(N'SC-INS-0003', N'Aceitunas negras Descarozada', N'Almacen', N'Kg', N'Balde x 8 kg', N'CHIRO', NULL, N'El Emporio', 3364.7250),
(N'SC-INS-0004', N'Aceitunas Verdes Descarozada', N'Almacen', N'Kg', N'Balde x 8 kg', NULL, NULL, NULL, 0),
(N'SC-INS-0005', N'Ajo Deshidratado', N'Almacen', N'Kg', N'x kg', N'MAYORESITANET', NULL, N'Mayorista Net', 6093.9175),
(N'SC-INS-0006', N'Almendras', N'Almacen', N'Kg', N'Bolsa x 1 kg.', NULL, NULL, NULL, 0),
(N'SC-INS-0007', N'Anana en almibar', N'Almacen', N'Un', N'Pack x 12 latas', N'CUMANA', NULL, N'Posta', 3656.27),
(N'SC-INS-0008', N'Arrolladitos', N'Almacen', N'Un', N'Caja x 36 und/ x 10 cj', NULL, NULL, NULL, 0),
(N'SC-INS-0009', N'Arrolladitos Veggie', N'Almacen', N'Un', N'Caja x 36 und/ 168 und', N'GOURMET', NULL, N'Gourmet', 1078.1400),
(N'SC-INS-0010', N'Arrollados de Jamon y Queso', N'Almacen', N'Un', N'Caja x 36 unidades', NULL, NULL, NULL, 0),
(N'SC-INS-0011', N'Arroz inflado', N'Almacen', N'Kg', N'paq x 500grs', NULL, NULL, NULL, 0),
(N'SC-INS-0012', N'Arvejas Congeladas', N'Almacen', N'Kg', N'Caja x 10 kg', N'MCCAIN', NULL, N'Posta', 3466.48),
(N'SC-INS-0013', N'Atun desmenuzado', N'Almacen', N'Lata', N'Lata x 170 grs', NULL, NULL, NULL, 0),
(N'SC-INS-0014', N'Azucar', N'Almacen', N'Kg', N'Pack 10 kg.', N'LEDESMA', N'Miércoles', N'Lodiser', 840),
(N'SC-INS-0015', N'Azucar Impalpable', N'Almacen', N'Kg', N'x kg.', NULL, NULL, NULL, 0),
(N'SC-INS-0016', N'Azucar sobres', N'Almacen', N'Caja', N'x caja', N'LEDESMA', NULL, N'El Emporio', 8957.3000),
(N'SC-INS-0017', N'Brocoli congelado', N'Almacen', N'Kg', N'Pack x 10 kg', NULL, NULL, NULL, 0),
(N'SC-INS-0018', N'Cacao amargo', N'Almacen', N'Kg', N'x kg', N'MAYANA', NULL, N'Posta', 7976.77),
(N'SC-INS-0019', N'Cafe instantaneo', N'Almacen', N'Kg', N'Pack x 2 Kg', NULL, NULL, NULL, 0),
(N'SC-INS-0020', N'Canela en Polvo', N'Almacen', N'Kg', N'x kg', N'MELAR', NULL, N'Posta', 7422.03),
(N'SC-INS-0021', N'Canela en Rama', N'Almacen', N'Kg', N'paq x 20gs', NULL, NULL, NULL, 0),
(N'SC-INS-0022', N'Caritas de Papa', N'Almacen', N'Kg', N'x Cja de 9 kg', N'MCCAIN', NULL, N'Mayorista Net', 4958.1387),
(N'SC-INS-0023', N'Cassis', N'Almacen', N'Kg', N'Pack x 2,5 kg', NULL, NULL, NULL, 0),
(N'SC-INS-0024', N'Celiviandas', N'Almacen', N'Un', N'Unidad', NULL, NULL, N'Celiviandas', 7200),
(N'SC-INS-0025', N'Cereales sin azucar', N'Almacen', N'Kg', N'x 3 kg', N'3 ARROYOS', NULL, N'Blanca Luna', 1997.1429),
(N'SC-INS-0026', N'Choclo Entero', N'Almacen', N'Lata', N'Pack x 12 latas', NULL, NULL, NULL, 0),
(N'SC-INS-0027', N'Comino', N'Almacen', N'Kg', N'x 1 kg', N'OMBU', NULL, N'Alyser', 8169),
(N'SC-INS-0028', N'Crema de Leche al 39%', N'Almacen', N'Lt', N'Balde de 5 lt', N'SERENISIMA', N'Miércoles', N'Serenisima', 5103.9000),
(N'SC-INS-0029', N'Dulce de leche repostero', N'Almacen', N'Kg', N'x balde 10 kg', NULL, NULL, NULL, 0),
(N'SC-INS-0030', N'Edulcorante sobres', N'Almacen', N'Caja', N'por caja', N'EQUALSWEET', NULL, N'El Emporio', 3674.5500),
(N'SC-INS-0031', N'Fecula de maiz', N'Almacen', N'Kg', N'bolsa x 10 kg.', NULL, NULL, NULL, 0),
(N'SC-INS-0032', N'Fideos Spaguetti', N'Almacen', N'Un', N'Pack x 20', N'LUCHETTI', NULL, N'El Emporio', 736.1),
(N'SC-INS-0033', N'Frambuesa', N'Almacen', N'Kg', N'x 2,5 kg', NULL, NULL, NULL, 0),
(N'SC-INS-0034', N'Galititas Celiacos', N'Almacen', N'X paq', N'x Paquete', NULL, NULL, NULL, 0),
(N'SC-INS-0035', N'Galletitas Chocolinas', N'Almacen', N'Un', N'caja x 25 paq', N'CHOCOLINAS', NULL, N'El Emporio', 948.1112),
(N'SC-INS-0036', N'Galletitas Lincoln', N'Almacen', N'X paq', N'caja x 60 paq', NULL, NULL, NULL, 0),
(N'SC-INS-0037', N'Galletitas Oreo', N'Almacen', N'Un', N'caja x 36 paq', N'OREO', NULL, N'Posta', 1119.6400),
(N'SC-INS-0038', N'Garbanzos', N'Almacen', N'Lata', N'Pack x 12 latas', NULL, NULL, NULL, 0),
(N'SC-INS-0039', N'Gelatina sin sabor', N'Almacen', N'Kg', N'x kg.', N'LESANSI', NULL, N'Mayorista Net', 12104.1875),
(N'SC-INS-0040', N'Glucosa', N'Almacen', N'Lt', N'x balde de 5,6 lts', NULL, NULL, NULL, 0),
(N'SC-INS-0041', N'Gyosas de Cerdo', N'Almacen', N'Un', N'Caja x 35 unidades', N'GOURMET', N'Viernes', N'Gourmet', 1078.1400),
(N'SC-INS-0042', N'Gyosas Veggie', N'Almacen', N'Un', N'Caja x 35 unidades', NULL, NULL, NULL, 0),
(N'SC-INS-0043', N'Harina 0000', N'Almacen', N'Kg', N'bolsa x 25kg.', N'CAÑUELAS', NULL, N'El Emporio', 543.1160),
(N'SC-INS-0044', N'Harina Leudante', N'Almacen', N'Kg', N'Pack 10 x 1 Kg', NULL, NULL, NULL, 0),
(N'SC-INS-0045', N'Jugo de Limon', N'Almacen', N'Lt', N'Bidon 5L', NULL, NULL, NULL, 0),
(N'SC-INS-0046', N'Jugo de Naranja', N'Almacen', N'Lt', N'Bidon 5L', NULL, NULL, NULL, 0),
(N'SC-INS-0047', N'Leche', N'Almacen', N'Lt', N'x lts', NULL, NULL, NULL, 0),
(N'SC-INS-0048', N'Levadura Fresca', N'Almacen', N'Kg', N'Pan x 500 grs.', N'CALSA', N'Miércoles', N'El Emporio', 6256),
(N'SC-INS-0049', N'Manteca', N'Almacen', N'Kg', N'Pilon x 5 kg.', NULL, NULL, NULL, 0),
(N'SC-INS-0050', N'Mate cocido (personal)', N'Almacen', N'Caja', N'Paq de 4cj x 100 und', N'NATURA EN SABORES', NULL, N'El Emporio', 4561.95),
(N'SC-INS-0051', N'Mayonesa liviana', N'Almacen', N'Kg', N'Cja de 3 und x 2,9 kg', NULL, NULL, NULL, 0),
(N'SC-INS-0052', N'Medialunas Personal', N'Almacen', N'Un', N'Bandeja 30 unidades', NULL, NULL, NULL, 0),
(N'SC-INS-0053', N'Miel', N'Almacen', N'Kg', N'balde x 5,6 kg.', N'EMETH', N'Miércoles', N'Posta', 2141.9183),
(N'SC-INS-0054', N'Mostaza', N'Almacen', N'Kg', N'Cj de 3 bolsas x 3 kg', NULL, NULL, NULL, 0),
(N'SC-INS-0055', N'Mouse de Chocolate', N'Almacen', N'Un', N'Caja x 6 unidades', N'GOURMET', NULL, N'Gourmet', 3081.6030),
(N'SC-INS-0056', N'Muzzarella', N'Almacen', N'Kg', N'3,5kg', NULL, NULL, NULL, 0),
(N'SC-INS-0057', N'Oregano', N'Almacen', N'Kg', N'x 1 kg', N'BEDIAL', NULL, N'Blanca Luna', 4388.5),
(N'SC-INS-0058', N'Palmitos', N'Almacen', N'Lata', N'pack x 12 unid.', NULL, NULL, NULL, 0),
(N'SC-INS-0059', N'Pan Lactal', N'Almacen', N'Kg', N'x paq', N'BIMBO', NULL, N'Blanca Luna', 4009.43),
(N'SC-INS-0060', N'Pan Rallado', N'Almacen', N'Kg', N'x 1 kg', NULL, NULL, NULL, 0),
(N'SC-INS-0061', N'Pimenton dulce', N'Almacen', N'Kg', N'x Kg', N'MAYORISTANET', NULL, N'Mayorista Net', 4313.5890),
(N'SC-INS-0062', N'Pimienta Blanca', N'Almacen', N'Kg', N'x kg.', NULL, NULL, NULL, 0),
(N'SC-INS-0063', N'Pimienta de cayena', N'Almacen', N'Kg', N'x 1 kg', N'ABRA', NULL, N'Blanca Luna', 6700),
(N'SC-INS-0064', N'Pimienta Negra', N'Almacen', N'Kg', N'bolsa x 1 kg.', NULL, NULL, NULL, 0),
(N'SC-INS-0065', N'Pimienta negra en granos', N'Almacen', N'Kg', N'x 1 kg', N'MELAR', NULL, N'Posta', 14552.45),
(N'SC-INS-0066', N'Pulpa de Mango', N'Almacen', N'Kg', N'bolsa x 1 kg.', NULL, NULL, NULL, 0),
(N'SC-INS-0067', N'Pulpa de Maracuya c/semilla', N'Almacen', N'Kg', N'bolsa x 1 kg.', N'DEL PARQUE', NULL, N'Del parque', 8200),
(N'SC-INS-0068', N'Pulpa de Maracuya s/semilla', N'Almacen', N'Kg', N'bolsa x 1 kg.', NULL, NULL, NULL, 0),
(N'SC-INS-0069', N'Pure de Tomate', N'Almacen', N'Lt', N'Caja x 12 x 1L', N'KNORR', NULL, N'Posta', 1835.0392),
(N'SC-INS-0070', N'Queso Camembert', N'Almacen', N'Un', N'x unidad x 200 grs', N'SERENISIMA', N'Miércoles', N'Serenisima', 4376),
(N'SC-INS-0071', N'Queso Casancrem', N'Almacen', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0072', N'Queso Cheddar', N'Almacen', N'Kg', N'Horma x 2,2 kg', NULL, NULL, NULL, 0),
(N'SC-INS-0073', N'Queso Cremoso', N'Almacen', N'Kg', N'Horma x 4,6 kg', N'PUNTA DE AGUA', NULL, N'El Emporio', 5417.05),
(N'SC-INS-0074', N'Queso Finlandia', N'Almacen', N'Kg', N'Manga x 2kg', N'FINLANDIA', NULL, N'Konbini', 6925),
(N'SC-INS-0075', N'Sal Fina', N'Almacen', N'Un', N'Pack x 30', NULL, NULL, NULL, 0),
(N'SC-INS-0076', N'Sal Gruesa', N'Almacen', N'Kg', N'x 5 kg', N'DOS ANCLAS', NULL, N'El Emporio', 830.11),
(N'SC-INS-0077', N'Semillas de Girasol', N'Almacen', N'Kg', N'x 1 kg', NULL, NULL, NULL, 0),
(N'SC-INS-0078', N'Sesamo Blanco o Integral', N'Almacen', N'Kg', N'bolsa x 25 kg.', N'KOMBINI', NULL, N'Konbini', 3800),
(N'SC-INS-0079', N'Sesamo tostado negro', N'Almacen', N'Kg', N'bolsa x 1 kg.', NULL, NULL, NULL, 0),
(N'SC-INS-0080', N'Te (personal)', N'Almacen', N'Caja', N'Cja x 9 cja x 100 und', N'GREEN HILLS', NULL, N'El Emporio', 1590.35),
(N'SC-INS-0081', N'Tomates Secos', N'Almacen', N'Kg', N'x 1 kg', NULL, NULL, NULL, 0),
(N'SC-INS-0082', N'Vinagre de Alcohol', N'Almacen', N'Lt', N'Cja x 20 ltrs/ Bid de 10 ltr', N'MENOYO', N'Martes', N'Konbini', 725),
(N'SC-INS-0083', N'Vinagre de Manzana', N'Almacen', N'Lt', N'x 5 Ltro', NULL, NULL, NULL, 0),
(N'SC-INS-0084', N'Vino blanco', N'Almacen', N'Lt', N'Caja x 12 un', N'EMPORIO', NULL, N'El Emporio', 1115.2),
(N'SC-INS-0085', N'Volcan de Cholcolate', N'Almacen', N'Un', N'Caja x 6 unidades', NULL, NULL, NULL, 0),
(N'SC-INS-0086', N'Yogurt  de Vainilla', N'Almacen', N'X pote', N'Pote x 200 grs', NULL, NULL, NULL, 0),
(N'SC-INS-0087', N'Aceite de Coco', N'Barrio Chino', N'X frasco', N'Frasco x 360 ml', NULL, NULL, NULL, 0),
(N'SC-INS-0088', N'Aceite de Sesamo', N'Barrio Chino', N'Lt', N'Botella x1 lt', N'SAMYANG', NULL, N'Barrio Chino', 15074.3802),
(N'SC-INS-0089', N'Agar Agar', N'Barrio Chino', N'Kg', N'Paquete x 100', NULL, NULL, NULL, 0),
(N'SC-INS-0090', N'Ajinomoto', N'Barrio Chino', N'Kg', N'x 1 kg.', NULL, N'Martes', N'Ifisa', 14510.86),
(N'SC-INS-0091', N'Alga Nori', N'Barrio Chino', N'X paq', N'Paquete x 100', NULL, NULL, NULL, 0),
(N'SC-INS-0092', N'Amarillin', N'Barrio Chino', N'Un', N'Paquete x 31 gr', N'SIBARILA', N'Miércoles', N'Barrio Chino', 780.9917),
(N'SC-INS-0093', N'Arroz crudo', N'Barrio Chino', N'Kg', N'bolsa 30 kg.', NULL, NULL, NULL, 0),
(N'SC-INS-0094', N'Arroz largo fino (cocina)', N'Barrio Chino', N'Kg', N'bolsa 30 kg.', NULL, NULL, N'Kometo', 1377.41),
(N'SC-INS-0095', N'Colorante Negro Pasta', N'Barrio Chino', N'X frasco', N'Frasco x 250 gr', NULL, NULL, NULL, 0),
(N'SC-INS-0096', N'Colorante Vegetal Rojo', N'Barrio Chino', N'Un', N'Frasco x 250 gr', NULL, NULL, N'Supermercado', 20000),
(N'SC-INS-0097', N'Curry Polvo', N'Barrio Chino', N'Kg', N'Paquete x 100', NULL, NULL, NULL, 0),
(N'SC-INS-0098', N'Extracto de Aji Panquita', N'Barrio Chino', N'Un', N'Paquete x 31 gr', N'SIBARILA', NULL, N'Barrio Chino', 780.9917),
(N'SC-INS-0099', N'Fideos de arroz fino', N'Barrio Chino', N'X paq', N'x paq 500grs', NULL, NULL, NULL, 0),
(N'SC-INS-0100', N'Fideos Trig. Gruesos', N'Barrio Chino', N'Kg', N'Paq x 1 kg', N'FU SHENG', N'Miércoles', N'Barrio Chino', 4663.6364),
(N'SC-INS-0101', N'Harina de Salvado', N'Barrio Chino', N'Kg', N'x kg.', NULL, NULL, NULL, 0),
(N'SC-INS-0102', N'Hondashi', N'Barrio Chino', N'Kg', N'X Kg', N'AJINOMOTO', NULL, N'Ifisa', 20892.82),
(N'SC-INS-0103', N'Jengibre Fileteado', N'Barrio Chino', N'Kg', N'Bolsa x 1,5 kg.', NULL, NULL, NULL, 0),
(N'SC-INS-0104', N'Katsobushi', N'Barrio Chino', N'Un', N'x Kg', NULL, NULL, N'Barrio Chino', 4016.5289),
(N'SC-INS-0105', N'Maiz Cancha', N'Barrio Chino', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0106', N'Mani Pelado', N'Barrio Chino', N'Kg', N'x kg', NULL, NULL, N'Barrio Chino', 3867.7686),
(N'SC-INS-0107', N'Merken', N'Barrio Chino', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0108', N'Misso azul', N'Barrio Chino', N'Kg', N'x paq 400 gr', NULL, NULL, N'Barrio Chino', 9669.4215),
(N'SC-INS-0109', N'Misso rojo', N'Barrio Chino', N'Kg', N'x paq 400 gr', NULL, NULL, NULL, 0),
(N'SC-INS-0110', N'Mostaza Dijon', N'Barrio Chino', N'Un', N'X Frasco  865 grs', N'ARITZA', NULL, N'El Emporio', 6060.5),
(N'SC-INS-0111', N'Palitos Descartables C/Fu', N'Barrio Chino', N'Un', N'Cajas de 3000 und', NULL, NULL, NULL, 0),
(N'SC-INS-0112', N'Palitos p/ Brochette', N'Barrio Chino', N'Paquete', N'Paq de 100 und', NULL, N'Viernes', N'Horacio Castro', 1032.26),
(N'SC-INS-0113', N'Panko', N'Barrio Chino', N'Kg', N'Bolsa x 10 kg', NULL, NULL, NULL, 0),
(N'SC-INS-0114', N'Pasta de Mani', N'Barrio Chino', N'Un', N'Frasco', NULL, N'Jueves', N'Villares', 2268),
(N'SC-INS-0115', N'Polvo de Locoto', N'Barrio Chino', N'X sobrecito', N'x sob 25 grs', NULL, NULL, NULL, 0),
(N'SC-INS-0116', N'Sal de Curry', N'Barrio Chino', N'Un', N'Frasco', NULL, NULL, N'Barrio Chino', 2082.6446),
(N'SC-INS-0117', N'Sal Marina', N'Barrio Chino', N'Frasco', N'Frasco', NULL, NULL, NULL, 0),
(N'SC-INS-0118', N'Salsa de Ostras', N'Barrio Chino', N'Lt', N'Bidon 2,27 lt', N'HADAY', N'Miércoles', N'Barrio Chino', 4423.4900),
(N'SC-INS-0119', N'Salsa de Soja', N'Barrio Chino', N'Lt', N'Bidón x 5 litros', NULL, NULL, NULL, 0),
(N'SC-INS-0120', N'Salsa de Soja Blister', N'Barrio Chino', N'Un', N'Caja x 169 unidad', N'bitarwan', N'Miércoles', N'Bitarwan', 195.2663),
(N'SC-INS-0121', N'Salsa de Soja Blister light', N'Barrio Chino', N'X blister', N'Caja x 169 unidad', NULL, NULL, NULL, 0),
(N'SC-INS-0122', N'Salsa de Soja Celiacos', N'Barrio Chino', N'Lt', N'Bidón x 5 litros', N'BITARWA', NULL, N'Barrio Chino', 2454.5455),
(N'SC-INS-0123', N'Salsa de Tabasco', N'Barrio Chino', N'Lt', N'X LT', NULL, NULL, NULL, 0),
(N'SC-INS-0124', N'Siracha', N'Barrio Chino', N'Lt', N'x Botella  740 cc', N'TABASCO', NULL, N'Ifisa', 20311.9316),
(N'SC-INS-0125', N'Tabasco Chipote', N'Barrio Chino', N'Lt', NULL, NULL, NULL, NULL, 0),
(N'SC-INS-0126', N'Tofu fresco', N'Barrio Chino', N'Kg', N'x kg.', NULL, NULL, N'Barrio Chino', 6657.0248),
(N'SC-INS-0127', N'Tofu frito', N'Barrio Chino', N'Kg', N'x kg.', NULL, NULL, NULL, 0),
(N'SC-INS-0128', N'Togarashi', N'Barrio Chino', N'Un', N'Paquete x 300 gra', NULL, NULL, N'Barrio Chino', 35950.4132),
(N'SC-INS-0129', N'Wasabi', N'Barrio Chino', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0130', N'cervezas', N'bebidas con alcohol', N'Cajón x 24', N'Andes Origen Negra Lata 473cc', NULL, NULL, NULL, 0),
(N'SC-INS-0131', N'champagne', N'bebidas con alcohol', N'Botella x 750 cm3', N'Barón B Extra Brut', NULL, NULL, NULL, 0),
(N'SC-INS-0132', N'esperituosas', N'bebidas con alcohol', N'Un', N'Aperol', NULL, NULL, NULL, 0),
(N'SC-INS-0133', N'vinos', N'bebidas con alcohol', N'6 x 750 ml', N'Altos del Plata Chardonnay', NULL, NULL, NULL, 0),
(N'SC-INS-0134', N'agua con gas', N'bebidas sin alcohol', N'Un', N'SmartWater con gas 500 ml.', NULL, NULL, NULL, 0),
(N'SC-INS-0135', N'aguas saborizadas', N'bebidas sin alcohol', N'12 x 600cc', N'Aquarius Pera', NULL, NULL, NULL, 0),
(N'SC-INS-0136', N'aguas sin agas', N'bebidas sin alcohol', N'Un', N'SmartWater sin gas 500 ml.', NULL, NULL, NULL, 0),
(N'SC-INS-0137', N'gaseosas', N'bebidas sin alcohol', N'Un', N'Coca-Cola Light 2,25L', NULL, NULL, NULL, 0),
(N'SC-INS-0138', N'Bolsa Bebidas c/manija', N'Descartables', N'Un', N'Paq de 100 und', NULL, NULL, NULL, 0),
(N'SC-INS-0139', N'Bolsa Carton Chica c/manija', N'Descartables', N'Un', N'Paq de 100 und', NULL, NULL, N'Romipack', 184.63),
(N'SC-INS-0140', N'Bolsa Carton Grande c/manija', N'Descartables', N'Un', N'Paq de 50 und', NULL, NULL, NULL, 0),
(N'SC-INS-0141', N'Bolsa Carton Mediana c/manija', N'Descartables', N'Un', N'Paq de 100 und', NULL, NULL, N'Romipack', 227.76),
(N'SC-INS-0142', N'Bolsas PeYa', N'Descartables', N'Un', N'Cjax 500', NULL, NULL, NULL, 0),
(N'SC-INS-0143', N'Caja 1/4 de porcion', N'Descartables', N'Un', N'Caja de 400 und', NULL, NULL, NULL, 0),
(N'SC-INS-0144', N'Caja media porción', N'Descartables', N'Un', N'Cja de 400 und', NULL, NULL, N'Franco', 413.32),
(N'SC-INS-0145', N'Caja porción', N'Descartables', N'Un', N'Cja de 300 und', NULL, NULL, NULL, 0),
(N'SC-INS-0146', N'Caja x 100 piezas', N'Descartables', N'Un', N'Cja de 10 und', NULL, NULL, N'Franco', 3835.85),
(N'SC-INS-0147', N'Caja x 15 piezas', N'Descartables', N'Un', N'Cja de 150 und', NULL, NULL, N'Franco', 923.77),
(N'SC-INS-0148', N'Caja x 30 piezas', N'Descartables', N'Un', N'Cja de 80 und', NULL, NULL, NULL, 0),
(N'SC-INS-0149', N'Cajas Wok', N'Descartables', N'Un', N'Paq de 100 und', NULL, NULL, NULL, 0),
(N'SC-INS-0150', N'Cierra B. Pan & Com.', N'Descartables', N'Rollo', N'Rollo x 1000', NULL, NULL, N'WowEtiquetas', 11000),
(N'SC-INS-0151', N'Cierra Bolsa Sobres', N'Descartables', N'X rollo 1000', N'Rollo x 1000', NULL, NULL, NULL, 0),
(N'SC-INS-0152', N'Copa Veneciana', N'Descartables', N'Un', N'Cja x 600 und', NULL, NULL, N'Pilarica', 191.22),
(N'SC-INS-0153', N'Etiqueta de Calidad', N'Descartables', N'X rollo 1000', N'Rollo x 1000', NULL, NULL, NULL, 0),
(N'SC-INS-0154', N'Etiqueta Salsa Agridulce', N'Descartables', N'Rollo', N'Rollo x 500', NULL, NULL, N'WowEtiquetas', 11265),
(N'SC-INS-0155', N'Etiqueta Salsa Buenos Aires', N'Descartables', N'Rollo', N'Rollo x 500', NULL, NULL, N'WowEtiquetas', 11265),
(N'SC-INS-0156', N'Etiquetas de rotulado', N'Descartables', N'Rollo', N'Rollo x 1000', NULL, NULL, N'WowEtiquetas', 22070),
(N'SC-INS-0157', N'Fundas de palitos', N'Descartables', N'Un', N'Caja x 5000', NULL, NULL, NULL, 0),
(N'SC-INS-0158', N'Papel parafinado', N'Descartables', N'Kg', N'Paq x Kg', NULL, NULL, NULL, 0),
(N'SC-INS-0159', N'Portion Cup 1 OZ', N'Descartables', N'Un', N'Cja x 2500 und', NULL, NULL, NULL, 0),
(N'SC-INS-0160', N'Pote salsa  s/cargo  1,5 OZ', N'Descartables', N'Un', N'Cja x 2000 und', NULL, NULL, N'Pilarica', 34.81),
(N'SC-INS-0161', N'Salsera c/cargo  EC-5', N'Descartables', N'Un', N'Cja x 1300', NULL, NULL, N'Pilarica', 35.97),
(N'SC-INS-0162', N'Sobre Chico (2 en altura)', N'Descartables', N'Un', N'Cja x 800 und', NULL, NULL, NULL, 0),
(N'SC-INS-0163', N'Sobre Comensales', N'Descartables', N'Un', N'Cja x 2000 und', NULL, NULL, NULL, 0),
(N'SC-INS-0164', N'Sobre Grande (3 en altura)', N'Descartables', N'Un', N'Cja x 700 und', NULL, NULL, N'Romipack', 85.41),
(N'SC-INS-0165', N'0', N'General', N'0', NULL, NULL, NULL, NULL, 0),
(N'SC-INS-0166', N'Alcohol en gel', N'Limpieza', N'Lt', N'Bidon x 5 lts', NULL, N'Viernes', N'Horacio Castro', 1833.0208),
(N'SC-INS-0167', N'Alcohol Fajinador', N'Limpieza', N'Lt', N'Bidon x 5 lts', NULL, NULL, NULL, 0),
(N'SC-INS-0168', N'Bobina de Arranque Ch', N'Limpieza', N'Rollo', N'x rollo', NULL, N'Miércoles', N'Posta', 918.9),
(N'SC-INS-0169', N'Bobinas de Arranque  Gdes.', N'Limpieza', N'Rollo', N'x rollo', NULL, NULL, NULL, 0),
(N'SC-INS-0170', N'Bolsas de Consorcio  Cristal', N'Limpieza', N'Un', N'Paq x 50 und', NULL, N'Miércoles', N'DL distribuidora', 165.98),
(N'SC-INS-0171', N'Bolsas de Consorcio Verdes', N'Limpieza', N'Un', N'Paq x 50 und', NULL, NULL, NULL, 0),
(N'SC-INS-0172', N'Bolsas residuo 45x60 negras', N'Limpieza', N'Un', N'Paq x 50 und', NULL, NULL, N'DL distribuidora', 29.98),
(N'SC-INS-0173', N'Cif Crema', N'Limpieza', N'Un', N'x unidad', NULL, NULL, NULL, 0),
(N'SC-INS-0174', N'Desengrasante en Gel', N'Limpieza', N'Lt', N'Bidon x 5 lts', NULL, N'Miércoles', N'DL distribuidora', 979.6),
(N'SC-INS-0175', N'Desodorante Marina', N'Limpieza', N'Lt', N'Bidon x 5 lts', NULL, NULL, NULL, 0),
(N'SC-INS-0176', N'Detergente', N'Limpieza', N'Lt', N'Bidon x 5 lts', NULL, N'Viernes', N'Horacio Castro', 1836.9879),
(N'SC-INS-0177', N'Escobillón plástico', N'Limpieza', N'Un', N'x unidad', NULL, NULL, NULL, 0),
(N'SC-INS-0178', N'Esponjas 3M', N'Limpieza', N'Un', N'x unidad', NULL, N'Miércoles', N'DL distribuidora', 389),
(N'SC-INS-0179', N'Esponjas doble cara', N'Limpieza', N'Un', N'x unidad', NULL, NULL, NULL, 0),
(N'SC-INS-0180', N'Guantes de látex med.', N'Limpieza', N'Caja', N'x caja de 100 und', NULL, N'Viernes', N'Horacio Castro', 3892.0000),
(N'SC-INS-0181', N'Jabon Liquido Antibacterial', N'Limpieza', N'Lt', N'Bidon x 5 lts', NULL, NULL, NULL, 0),
(N'SC-INS-0182', N'Jabon Liquido Perfumado', N'Limpieza', N'Lt', N'Bidon x 5 lts', NULL, NULL, N'Terus', 1019.0083),
(N'SC-INS-0183', N'Lavandina', N'Limpieza', N'Lt', N'Bidon x 5 lts', NULL, NULL, NULL, 0),
(N'SC-INS-0184', N'Mangas desc.  (N°6)', N'Limpieza', N'Rollo', N'x Rollo de 100 und', NULL, N'Miércoles', N'Terus', 24397.1777),
(N'SC-INS-0185', N'Papel Aluminio', N'Limpieza', N'X rollo', N'x rollo', NULL, NULL, NULL, 0),
(N'SC-INS-0186', N'Papel Film', N'Limpieza', N'Un', N'x rollo', NULL, N'Miércoles', N'Terus', 13983.4711),
(N'SC-INS-0187', N'Papel Film Azul', N'Limpieza', N'Kg', N'x bobina de 7kg', NULL, NULL, NULL, 0),
(N'SC-INS-0188', N'Papel Folex', N'Limpieza', N'Paquete', N'x paquete', NULL, N'Miércoles', N'Posta', 2919.09),
(N'SC-INS-0189', N'Papel Higiénico', N'Limpieza', N'X rollo', N'Pack x 2 rollos', NULL, NULL, NULL, 0),
(N'SC-INS-0190', N'Papel Manteca', N'Limpieza', N'Un', N'x rollo', NULL, NULL, N'Horacio Castro', 7840.2330),
(N'SC-INS-0191', N'Pulverizador con gatillo', N'Limpieza', N'Un', N'x unidad', NULL, NULL, NULL, 0),
(N'SC-INS-0192', N'Rollos de Cocina Súper', N'Limpieza', N'Rollo', N'Pack x 2 Bobinas', NULL, N'Miércoles', N'DL distribuidora', 5049.5),
(N'SC-INS-0193', N'Secador de Piso', N'Limpieza', N'Un', N'x unidad', NULL, NULL, NULL, 0),
(N'SC-INS-0194', N'Sorbetes', N'Limpieza', N'Paquete', N'x Paquete', NULL, NULL, N'Horacio Castro', 5085.9669),
(N'SC-INS-0195', N'Toallas Intercaladas', N'Limpieza', N'Paquete', N'Caja x 2500 unid (10 paq)', NULL, NULL, NULL, 0),
(N'SC-INS-0196', N'Trapo de Piso', N'Limpieza', N'Un', N'x unidad', NULL, NULL, N'Horacio Castro', 1287.3039),
(N'SC-INS-0197', N'Langostinos Desvenados', N'Pescados', N'Kg', N'X Kg', NULL, NULL, NULL, 0),
(N'SC-INS-0198', N'Pescado Blanco', N'Pescados', N'Kg', N'x kg', NULL, N'Miércoles', N'Pesce', 6800),
(N'SC-INS-0199', N'Salmon Ahumado Brick', N'Pescados', N'Kg', N'xkg', NULL, NULL, NULL, 0),
(N'SC-INS-0200', N'Salmon Ahumado Entero', N'Pescados', N'Kg', N'xkg', NULL, NULL, NULL, 0),
(N'SC-INS-0201', N'Salmon Rosado', N'Pescados', N'Kg', N'xkg', NULL, NULL, NULL, 0),
(N'SC-INS-0202', N'Tubo de Calamar', N'Pescados', N'Kg', N'x plancha de 5 kg', NULL, NULL, N'Pesce', 10800),
(N'SC-INS-0203', N'Nespresso Descafeinado', N'Rubro cafeteria', N'X capsula', N'Caja de 50', NULL, NULL, NULL, 0),
(N'SC-INS-0204', N'Nespresso Finezzo', N'Rubro cafeteria', N'X capsula', N'Caja de 50', NULL, NULL, NULL, 0),
(N'SC-INS-0205', N'Nespresso Forte', N'Rubro cafeteria', N'0', N'Caja de 50', NULL, NULL, N'Nespresso', 774.4),
(N'SC-INS-0206', N'Nespresso Ristretto', N'Rubro cafeteria', N'0', N'Caja de 50', NULL, NULL, N'Nespresso', 774.4),
(N'SC-INS-0207', N'Bondiola de Cerdo', N'Rubro Carnes', N'Kg', N'Kg', NULL, NULL, N'Remate Garay', 7411.76),
(N'SC-INS-0208', N'Cajon Pollo x 8 cab', N'Rubro Carnes', N'Kg', N'Cjon x 20 kg', NULL, NULL, NULL, 0),
(N'SC-INS-0209', N'Carne Picada intermedia', N'Rubro Carnes', N'Kg', N'Kg', NULL, N'Miércoles', N'Remate Garay', 5538.46),
(N'SC-INS-0210', N'Lomo Sin cordon', N'Rubro Carnes', N'Kg', N'Kg', NULL, NULL, NULL, 0),
(N'SC-INS-0211', N'Pechuga', N'Rubro Carnes', N'Kg', N'Kg', NULL, NULL, N'Oti', 5339.57),
(N'SC-INS-0212', N'Chocolate Nº 71', N'Rubro chocolate', N'Kg', N'barra x 2,5 kg', NULL, NULL, N'El Emporio', 26335.3800),
(N'SC-INS-0213', N'Chocolate Nº 86', N'Rubro chocolate', N'Kg', N'barra x 2,5 kg', NULL, NULL, NULL, 0),
(N'SC-INS-0214', N'Chocolate Nº 90', N'Rubro chocolate', N'Kg', N'barra x 2,5 kg', NULL, NULL, N'El Emporio', 24363.0400),
(N'SC-INS-0215', N'Chocolate Amargo', N'Rubro helados', N'Kg', N'Balde x 7 KG', NULL, NULL, NULL, 0),
(N'SC-INS-0216', N'Dulce de Leche Tentación', N'Rubro helados', N'Kg', N'Balde x 7 KG', NULL, NULL, N'Rodriguez', 8172.19),
(N'SC-INS-0217', N'Frutilla a la Crema', N'Rubro helados', N'Kg', N'Balde x 7 KG', NULL, NULL, NULL, 0),
(N'SC-INS-0218', N'Limon al Agua', N'Rubro helados', N'Kg', N'Balde x 7 KG', NULL, NULL, N'Rodriguez', 8172.19),
(N'SC-INS-0219', N'Mascarpone', N'Rubro helados', N'Kg', N'Balde x 7 KG', NULL, NULL, NULL, 0),
(N'SC-INS-0220', N'Mousse de Maracuya', N'Rubro helados', N'Kg', N'Balde x 7 KG', NULL, NULL, N'Rodriguez', 8172.19),
(N'SC-INS-0221', N'Te en saquitos Chaman Chai', N'Rubro te', N'Un', N'Caja x 15 unid', NULL, NULL, NULL, 0),
(N'SC-INS-0222', N'Te en saquitos Dulce Manzanilla', N'Rubro te', N'Un', N'Caja x 15 unid', NULL, NULL, N'Inti', 150.3160),
(N'SC-INS-0223', N'Te en saquitos Iluminé', N'Rubro te', N'Un', N'Caja x 50 unid', NULL, NULL, NULL, 0),
(N'SC-INS-0224', N'Te en saquitos Inti Grey', N'Rubro te', N'Un', N'Caja x 15 unid', NULL, NULL, N'Inti', 150.3160),
(N'SC-INS-0225', N'Te en saquitos Inti Matcha', N'Rubro te', N'Un', N'Caja x 15 unid', NULL, NULL, NULL, 0),
(N'SC-INS-0226', N'Te en saquitos Inti Yoga', N'Rubro te', N'Un', N'Caja x 15 unid', NULL, NULL, N'Inti', 150.3160),
(N'SC-INS-0227', N'Te en saquitos Patagónico Rooibos', N'Rubro te', N'Un', N'Caja x 15 unid', NULL, NULL, NULL, 0),
(N'SC-INS-0228', N'Te en saquitos Silencio Andino', N'Rubro te', N'Un', N'Caja x 15 unid', NULL, NULL, N'Inti', 150.3160),
(N'SC-INS-0229', N'Rollos Posnet', N'Rubro varios', N'Un', N'Pack x 10 unidades', NULL, NULL, NULL, 0),
(N'SC-INS-0230', N'Rollos Termicos', N'Rubro varios', N'Rollo', N'Pack x 20 unidades', NULL, NULL, N'update', 1730),
(N'SC-INS-0231', N'Acelga', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, N'Caporale', 900),
(N'SC-INS-0232', N'Aji Picante', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0233', N'Ajo', N'Rubro Verdura', N'Un', N'Riestra x 45 Cabezas', NULL, NULL, N'Caporale', 700),
(N'SC-INS-0234', N'Akusay', N'Rubro Verdura', N'Kg', N'x unidad', NULL, NULL, NULL, 0),
(N'SC-INS-0235', N'Albahaca', N'Rubro Verdura', N'Kg', N'x unidad', NULL, NULL, N'Caporale', 6000),
(N'SC-INS-0236', N'Anco', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0237', N'Apio', N'Rubro Verdura', N'Kg', N'x unidad', NULL, NULL, N'Caporale', 1000),
(N'SC-INS-0238', N'Batata', N'Rubro Verdura', N'Kg', N'xkg.', NULL, NULL, NULL, 0),
(N'SC-INS-0239', N'Brocoli', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, N'Caporale', 6000),
(N'SC-INS-0240', N'Brotes de Alfalfa', N'Rubro Verdura', N'Kg', N'x paq 200 grs', NULL, NULL, NULL, 0),
(N'SC-INS-0241', N'Brotes de Arveja', N'Rubro Verdura', N'Kg', N'x paq 200 grs', NULL, NULL, N'Caporale', 7600),
(N'SC-INS-0242', N'Brotes de Rabanitos', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0243', N'Brotes de Soja', N'Rubro Verdura', N'Kg', N'x paq 500 grs', NULL, NULL, N'Caporale', 3600),
(N'SC-INS-0244', N'Cebolla blanca', N'Rubro Verdura', N'Kg', N'xkg.', NULL, NULL, NULL, 0),
(N'SC-INS-0245', N'Cebolla morada', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, N'Caporale', 1500),
(N'SC-INS-0246', N'Ciboulette', N'Rubro Verdura', N'Kg', N'Atado x 100 grs.', NULL, NULL, NULL, 0),
(N'SC-INS-0247', N'Cilantro', N'Rubro Verdura', N'Kg', N'Atado x 100 grs.', NULL, NULL, N'Caporale', 8000),
(N'SC-INS-0248', N'Espinaca', N'Rubro Verdura', N'Kg', N'x paq', NULL, NULL, NULL, 0),
(N'SC-INS-0249', N'Flores Comestibles', N'Rubro Verdura', N'X paq', N'x paq', NULL, NULL, N'Caporale', 4500),
(N'SC-INS-0250', N'Frutilla', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0251', N'Hongos portobellos', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, N'Multihongos', 12400),
(N'SC-INS-0252', N'Huevo', N'Rubro Verdura', N'Docena', N'Docena', NULL, NULL, NULL, 0),
(N'SC-INS-0253', N'Jalapeño Rojo', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, N'Caporale', 12000),
(N'SC-INS-0254', N'Jengibre', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0255', N'Lima', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, N'Caporale', 3800),
(N'SC-INS-0256', N'Limon', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0257', N'Mango', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, N'Caporale', 4000),
(N'SC-INS-0258', N'Menta', N'Rubro Verdura', N'Kg', N'Atado x 100 grs.', NULL, NULL, NULL, 0),
(N'SC-INS-0259', N'Morron Amarillo', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, N'Caporale', 2500),
(N'SC-INS-0260', N'Morron Rojo', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0261', N'Nabo', N'Rubro Verdura', N'Kg', N'x uinidad', NULL, NULL, N'Caporale', 3000),
(N'SC-INS-0262', N'Naranja', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0263', N'Palta', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, N'Too Mach', 4300),
(N'SC-INS-0264', N'Papa', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0265', N'Papin Andino', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, N'Caporale', 6000),
(N'SC-INS-0266', N'Pepino Japones', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0267', N'Puerro', N'Rubro Verdura', N'Kg', N'x paq', NULL, NULL, N'Caporale', 2000),
(N'SC-INS-0268', N'Remolacha', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0269', N'Rocoto', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, N'Caporale', 12000),
(N'SC-INS-0270', N'Romero', N'Rubro Verdura', N'Kg', N'Atado x 100 grs.', NULL, NULL, NULL, 0),
(N'SC-INS-0271', N'Tomate Cherry', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, N'Caporale', 2600),
(N'SC-INS-0272', N'Tomate Perita', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, NULL, 0),
(N'SC-INS-0273', N'Tomillo', N'Rubro Verdura', N'Kg', N'Atado x 100 grs.', NULL, NULL, N'Caporale', 13000),
(N'SC-INS-0274', N'Verdeo', N'Rubro Verdura', N'Kg', N'x paq', NULL, NULL, NULL, 0),
(N'SC-INS-0275', N'Zanahoria', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, N'Caporale', 1300),
(N'SC-INS-0276', N'Zucchini', N'Rubro Verdura', N'Kg', N'x kg', NULL, NULL, NULL, 0);

INSERT INTO Insumos_Categorias (Nombre)
SELECT c.Nombre FROM @Cat c
WHERE NOT EXISTS (SELECT 1 FROM Insumos_Categorias x WHERE x.Nombre = c.Nombre);

INSERT INTO Unidades_Medida (Nombre)
SELECT u.Nombre FROM @Um u
WHERE NOT EXISTS (SELECT 1 FROM Unidades_Medida x WHERE x.Nombre = u.Nombre);

INSERT INTO Proveedores (Nombre, Apodo, IdUsuarioRegistra, FechaRegistra)
SELECT p.Nombre, N'SC', @IdUsuario, @Ahora FROM @Prov p
WHERE NOT EXISTS (SELECT 1 FROM Proveedores x WHERE x.Nombre = p.Nombre);

INSERT INTO Insumos (Sku, Descripcion, IdUnidadMedida, IdCategoria, FechaActualizacion, IdUsuarioRegistra, FechaRegistra)
SELECT i.Sku, i.Descripcion, um.Id, cat.Id, @Ahora, @IdUsuario, @Ahora
FROM @Ins i
INNER JOIN Unidades_Medida um ON um.Nombre = i.Um
INNER JOIN Insumos_Categorias cat ON cat.Nombre = i.Categoria
WHERE NOT EXISTS (SELECT 1 FROM Insumos x WHERE x.Sku = i.Sku);

INSERT INTO Insumos_UnidadesNegocio (IdInsumo, IdUnidadNegocio)
SELECT ins.Id, @IdUN
FROM Insumos ins
WHERE ins.Sku LIKE N'SC-INS-%'
AND NOT EXISTS (SELECT 1 FROM Insumos_UnidadesNegocio u WHERE u.IdInsumo = ins.Id AND u.IdUnidadNegocio = @IdUN);

MERGE Insumos_Ficha AS f
USING (
    SELECT ins.Id AS IdInsumo, i.Presentacion, i.Marca, i.DiaEntrega, i.Um
    FROM @Ins i
    INNER JOIN Insumos ins ON ins.Sku = i.Sku
) AS s ON f.IdInsumo = s.IdInsumo
WHEN MATCHED THEN UPDATE SET Presentacion = s.Presentacion, Marca = s.Marca, DiaEntrega = s.DiaEntrega, UnidadCompra = s.Um
WHEN NOT MATCHED THEN INSERT (IdInsumo, Presentacion, Marca, DiaEntrega, UnidadCompra)
    VALUES (s.IdInsumo, s.Presentacion, s.Marca, s.DiaEntrega, s.Um);

INSERT INTO Proveedores_Insumos_Listas
    (IdProveedor, Codigo, Descripcion, Costo, CostoUnitario, Cantidad, PorcDesc, FechaActualizacion, IdUsuarioRegistra, FechaRegistra)
SELECT p.Id, i.Sku, i.Descripcion, i.Precio, i.Precio, 1, 0, @Ahora, @IdUsuario, @Ahora
FROM @Ins i
INNER JOIN Proveedores p ON p.Nombre = i.Proveedor
WHERE i.Precio > 0
AND NOT EXISTS (
    SELECT 1 FROM Proveedores_Insumos_Listas l
    WHERE l.IdProveedor = p.Id AND l.Codigo = i.Sku
);

UPDATE l
SET Costo = i.Precio, CostoUnitario = i.Precio, FechaActualizacion = @Ahora
FROM Proveedores_Insumos_Listas l
INNER JOIN @Ins i ON i.Sku = l.Codigo
INNER JOIN Proveedores p ON p.Id = l.IdProveedor AND p.Nombre = i.Proveedor
WHERE i.Precio > 0 AND l.CostoUnitario <> i.Precio;

INSERT INTO Insumos_Proveedores (IdInsumo, IdProveedor, IdListaProveedor)
SELECT ins.Id, p.Id, l.Id
FROM @Ins i
INNER JOIN Insumos ins ON ins.Sku = i.Sku
INNER JOIN Proveedores p ON p.Nombre = i.Proveedor
INNER JOIN Proveedores_Insumos_Listas l ON l.IdProveedor = p.Id AND l.Codigo = i.Sku
WHERE i.Precio > 0
AND NOT EXISTS (
    SELECT 1 FROM Insumos_Proveedores ip WHERE ip.IdInsumo = ins.Id AND ip.IdProveedor = p.Id
);

PRINT N'Catálogo SC-INS listo.';

